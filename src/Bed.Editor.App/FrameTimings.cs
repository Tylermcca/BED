using System.Diagnostics;
using Brutal.ImGuiApi;

namespace Bed.Editor.App;

/// <summary>Running totals of the time the window spends drawing and showing frames, and the triangles it draws (<see cref="EditorApp.Timings"/>).
/// An app reads them now and again and takes the difference. INVENTED.</summary>
public sealed class FrameTimings
{
    private long renderTicks, swapTicks;

    /// <summary>Seconds in the renderer's RenderDrawData (with Vulkan, also acquiring and presenting), since the window opened.</summary>
    public double RenderSeconds => (double)Volatile.Read(ref renderTicks) / Stopwatch.Frequency;

    /// <summary>Seconds in OpenGL's SwapBuffers, since the window opened (0 with Vulkan, whose present is in <see cref="RenderSeconds"/>).</summary>
    public double SwapSeconds => (double)Volatile.Read(ref swapTicks) / Stopwatch.Frequency;

    /// <summary>Frames rendered since the window opened.</summary>
    public long Frames { get; private set; }
    /// <summary>Vertices in the frames rendered since the window opened.</summary>
    public long Vertices { get; private set; }
    /// <summary>Draw commands in the frames rendered since the window opened.</summary>
    public long Commands { get; private set; }

    /// <summary>The last frame rendered: its vertices and indices, its draw lists and commands, and the biggest list (vertices) and
    /// single command (indices) in it. Read from any thread (a log line when the graphics chip resets).</summary>
    /// <summary>And the textures it sent the GPU (new ones and changed parts, L-187), with their bytes.</summary>
    public readonly record struct Drawn(int Vertices, int Indices, int Lists, int Commands, int BiggestListVertices, int BiggestCommandIndices,
        int Uploads = 0, long UploadBytes = 0);

    /// <summary>What the last frame rendered drew (<see cref="Drawn"/>); read from another thread it may mix two frames, which a log
    /// line can bear.</summary>
    public Drawn LastFrame { get; private set; }

    /// <summary>The last four frames rendered, newest first (<see cref="Drawn"/>); read from another thread it may mix frames.</summary>
    public Drawn[] Recent
    {
        get { lock (recent) return [.. Enumerable.Range(0, Math.Min(recentCount, recent.Length)).Select(i => recent[(recentCount - 1 - i) % recent.Length])]; }
    }
    private readonly Drawn[] recent = new Drawn[4];
    private int recentCount, uploads;
    private long uploadBytes;

    /// <summary>The last frame's time in the renderer and in OpenGL's swap, in milliseconds (the renderer's here; L-188: a Pi whose frames each waited
    /// a second in the swap before the whole machine hung), and how many swaps there have been.</summary>
    public double LastRenderMs { get; private set; }
    /// <summary>The last swap's time in milliseconds.</summary>
    public double LastSwapMs { get; private set; }
    /// <summary>Swaps since the window opened.</summary>
    public long Swaps { get; private set; }

    /// <summary>The GPU's own time on a sampled frame, in milliseconds: on the GL 2.1 path one rendered frame in 60 waits (glFinish) for
    /// the chip to finish what it was sent, so its fill cost shows apart from the swap's wait (L-219); 0 until the first sample.</summary>
    public double GpuMs { get; private set; }

    /// <summary>How many frames have been sampled for <see cref="GpuMs"/>.</summary>
    public long GpuSamples { get; private set; }

    private long sampleCounter;
    internal bool SampleGpuNow() => ++sampleCounter % 60 == 0;
    internal void GpuSampled(double ms) { GpuMs = ms; GpuSamples++; }

    /// <summary>A texture, or part of one, sent to the GPU while the frame renders (the GL 2.1 renderer tells it).</summary>
    internal void Uploaded(long bytes) { uploads++; uploadBytes += bytes; }

    internal Timed Render() => new(this, true);
    internal Timed Swap() => new(this, false);

    /// <summary>The render time alone, for a frame drawn on the render thread (GlRenderThread), where ImGui's draw data isn't read: the
    /// main thread counts the frame with <see cref="Count"/> when it hands it over.</summary>
    internal Timed RenderOnly() => new(this, true, count: false);

    internal void Count(Drawn drawn) { Frames++; Vertices += drawn.Vertices; Commands += drawn.Commands; LastFrame = drawn; }

    internal readonly struct Timed : IDisposable
    {
        private readonly FrameTimings owner;
        private readonly bool render;
        private readonly long start;

        internal Timed(FrameTimings owner, bool render, bool count = true)
        {
            (this.owner, this.render, start) = (owner, render, Stopwatch.GetTimestamp());
            if (!render || !count) return;
            var data = Brutal.ImGuiApi.ImGui.GetDrawData();
            if (data.IsNull()) return;
            owner.Frames++;
            owner.Vertices += data.TotalVtxCount;
            var (commands, lists, biggestList, biggestCommand) = (0, 0, 0, 0);
            foreach (var list in data.CmdLists)
            {
                lists++;
                commands += list.CmdBuffer.Count;
                biggestList = Math.Max(biggestList, list.VtxBuffer.Count);
                for (var c = 0; c < list.CmdBuffer.Count; c++) biggestCommand = Math.Max(biggestCommand, (int)list.CmdBuffer[c].ElemCount);
            }
            owner.Commands += commands;
            owner.LastFrame = new Drawn(data.TotalVtxCount, data.TotalIdxCount, lists, commands, biggestList, biggestCommand);
        }

        public void Dispose()
        {
            if (render)
            {
                var frame = owner.LastFrame with { Uploads = owner.uploads, UploadBytes = owner.uploadBytes };
                (owner.LastFrame, owner.uploads, owner.uploadBytes) = (frame, 0, 0);
                lock (owner.recent) owner.recent[owner.recentCount++ % owner.recent.Length] = frame;
            }
            var took = Stopwatch.GetTimestamp() - start;
            if (render) owner.LastRenderMs = took * 1000.0 / Stopwatch.Frequency;
            else { owner.LastSwapMs = took * 1000.0 / Stopwatch.Frequency; owner.Swaps++; }
            if (render) Interlocked.Add(ref owner.renderTicks, took); else Interlocked.Add(ref owner.swapTicks, took);
        }
    }
}
