using System.Runtime.InteropServices;
using Brutal.GlfwApi;
using Brutal.ImGuiApi;
using Brutal.Numerics;

namespace Bed.Editor.App;

/// <summary>A frame of ImGui's draw data copied out (vertices, indices and commands, each command's texture already named), so the
/// render thread can draw it while the main thread builds the next frame into ImGui's own lists. Reused frame to frame. INVENTED.</summary>
internal sealed unsafe class FrameCopy
{
    internal readonly record struct List(int VertexStart, int VertexBytes, int IndexStart, int IndexBytes, int FirstCommand, int CommandCount);
    internal readonly record struct Command(float4 Clip, uint Texture, uint Elements, uint IndexOffset, uint VertexOffset);

    internal byte[] Vertices = new byte[1 << 16];
    internal byte[] Indices = new byte[1 << 15];
    internal readonly List<List> Lists = [];
    internal Command[] Commands = new Command[256];
    internal int CommandCount;
    internal float2 DisplayPos, DisplaySize, FramebufferScale;
    internal int IndexSize = sizeof(ushort);
    internal int TotalVertices;
    /// <summary>What the frame draws, for FrameTimings' LastFrame and Recent (the log line when the chip resets).</summary>
    internal FrameTimings.Drawn Drawn;

    /// <summary>Copies <paramref name="data"/>. Its textures must be up to date first: each command's texture is named here.</summary>
    internal void Capture(ImDrawDataPtr data)
    {
        Lists.Clear();
        CommandCount = 0;
        (DisplayPos, DisplaySize, FramebufferScale, TotalVertices) = (data.DisplayPos, data.DisplaySize, data.FramebufferScale, data.TotalVtxCount);
        int vertexBytes = 0, indexBytes = 0;
        for (var l = 0; l < data.CmdListsCount; l++)
        {
            var list = data.CmdLists[l];
            vertexBytes += list.VtxBuffer.Count * sizeof(ImDrawVert);
            indexBytes += list.IdxBuffer.Count * sizeof(ushort);
        }
        if (Vertices.Length < vertexBytes) Vertices = new byte[Math.Max(vertexBytes, Vertices.Length * 2)];
        if (Indices.Length < indexBytes) Indices = new byte[Math.Max(indexBytes, Indices.Length * 2)];
        int v = 0, i = 0, biggestList = 0, biggestCommand = 0, allCommands = 0;
        fixed (byte* vertices = Vertices)
        fixed (byte* indices = Indices)
        {
            for (var l = 0; l < data.CmdListsCount; l++)
            {
                var list = data.CmdLists[l];
                var vb = list.VtxBuffer.Count * sizeof(ImDrawVert);
                var ib = list.IdxBuffer.Count * sizeof(ushort);
                NativeMemory.Copy((void*)list.VtxBuffer.Data, vertices + v, (nuint)vb);
                NativeMemory.Copy((void*)list.IdxBuffer.Data, indices + i, (nuint)ib);
                var first = CommandCount;
                biggestList = Math.Max(biggestList, list.VtxBuffer.Count);
                allCommands += list.CmdBuffer.Count;
                for (var c = 0; c < list.CmdBuffer.Count; c++)
                {
                    var cmd = list.CmdBuffer[c];
                    biggestCommand = Math.Max(biggestCommand, (int)cmd.ElemCount);
                    if (cmd.UserCallback != 0) continue;   // not used by BED, as in RenderDrawData
                    // A texture not sent yet (the upload cap) has no name, and GetTexID throws for it: its command waits to be drawn.
                    var texture = (uint)OpenGl2Backend.TextureId(cmd);
                    if (texture == 0) continue;
                    if (CommandCount == Commands.Length) Array.Resize(ref Commands, Commands.Length * 2);
                    Commands[CommandCount++] = new(cmd.ClipRect, texture, cmd.ElemCount, cmd.IdxOffset, cmd.VtxOffset);
                }
                Lists.Add(new(v, vb, i, ib, first, CommandCount - first));
                v += vb;
                i += ib;
            }
        }
        Drawn = new(data.TotalVtxCount, data.TotalIdxCount, data.CmdListsCount, allCommands, biggestList, biggestCommand);
    }
}

/// <summary>The OpenGL 2.1 renderer on a thread of its own (L-149, the Pi 3's four cores): the main thread builds frame N+1 with ImGui
/// while this thread draws and swaps frame N. The context is current here only. Textures are brought up to date here too, but with the
/// main thread waiting, since ImGui's texture list is the main thread's: only the copied frame is drawn concurrently. INVENTED.</summary>
internal sealed class GlRenderThread : IDisposable
{
    private readonly GlfwWindow window;
    private readonly Thread thread;
    private readonly SemaphoreSlim work = new(0), idle = new(0);
    private Action? job;
    private bool stopping;
    private Exception? failed;
    private bool busy;

    internal GlRenderThread(GlfwWindow window)
    {
        this.window = window;
        ReleaseContext();   // the context moves to the render thread
        thread = new Thread(Run) { Name = "BED render", IsBackground = true };
        thread.Start();
    }

    /// <summary>Whether the frame loop should draw on a thread: off with pop-out windows (their contexts are switched on the main thread)
    /// and when BED_RENDER_THREAD=0.</summary>
    internal static bool Wanted(bool popOutWindows, string? setting) => !popOutWindows && setting?.Trim() != "0";

    internal const string Variable = "BED_RENDER_THREAD";

    private void Run()
    {
        Glfw.PInvoke.MakeContextCurrent(window);
        try
        {
            while (true)
            {
                work.Wait();
                if (stopping) return;
                try { job!(); }
                catch (Exception e) { failed ??= e; }
                finally { job = null; idle.Release(); }
            }
        }
        finally { ReleaseContext(); }
    }

    /// <summary>Starts <paramref name="action"/> on the render thread and returns at once; the next <see cref="WaitIdle"/> or
    /// <see cref="Invoke"/> waits for it.</summary>
    internal void Post(Action action)
    {
        WaitIdle();
        (job, busy) = (action, true);
        work.Release();
    }

    /// <summary>Runs <paramref name="action"/> on the render thread and waits for it.</summary>
    internal void Invoke(Action action)
    {
        Post(action);
        WaitIdle();
    }

    /// <summary>Waits until the render thread has finished what it was given; its failure, if any, is thrown here.</summary>
    internal void WaitIdle()
    {
        if (busy) { idle.Wait(); busy = false; }
        if (failed is { } e) { failed = null; throw new InvalidOperationException("The render thread failed: " + e.Message, e); }
    }

    // glfwMakeContextCurrent(NULL) on this thread. The binding takes a window object, so GLFW's own export is called for "none": the
    // library is the one the binding already loaded, found by its names on Windows and Linux.
    private static unsafe void ReleaseContext()
    {
        foreach (var name in new[] { "glfw3", "glfw", "libglfw.so.3", "libglfw.so" })
        {
            if (!NativeLibrary.TryLoad(name, typeof(Glfw).Assembly, null, out var library)) continue;
            if (!NativeLibrary.TryGetExport(library, "glfwMakeContextCurrent", out var make)) continue;
            ((delegate* unmanaged<nint, void>)make)(0);
            return;
        }
        throw new InvalidOperationException("Couldn't find GLFW to hand the OpenGL context to the render thread.");
    }

    /// <summary>Stops the thread and gives the context back to the calling thread.</summary>
    public void Dispose()
    {
        try { WaitIdle(); }
        finally
        {
            stopping = true;
            work.Release();
            thread.Join();
            Glfw.PInvoke.MakeContextCurrent(window);
        }
    }
}
