using System.Runtime.InteropServices;
using System.Text;
using Brutal.ImGuiApi;
using Brutal.Numerics;

namespace Bed.Editor.App;

using ImGui = Brutal.ImGuiApi.ImGui;

/// <summary>
/// Dear ImGui's renderer for an OpenGL 2.1 (compatibility profile) context: GLSL 1.20 shaders, vertex array objects and
/// draw-with-base-vertex used only where the driver offers them as extensions, and ImGui 1.92's textures (the font atlas and
/// pictures) created, updated and destroyed as ImGui asks. For GPUs with no OpenGL 3 or core profile, such as the Raspberry Pi 3's VC4,
/// where BRUTAL's own OpenGL backend (4.1 core only) can't start.
/// ADAPTED from Dear ImGui's imgui_impl_opengl3.cpp (MIT, Copyright (c) 2014-2025 Omar Cornut): its GL 2.x branches (GLSL 120
/// shaders, the attribute and VAO setup, the render state, the clip rectangles, base vertex, the texture updates), translated to C#.
/// It loads its own entry points through <c>glfwGetProcAddress</c>, since BRUTAL's GLAD is generated for 4.6 core.
/// </summary>
internal sealed unsafe class OpenGl2Backend : IDisposable
{
    /// <summary>The most indices one draw call takes (a whole number of triangles); a command with more is drawn in several calls.
    /// BED_GL21_MAX_INDICES sets it, 0 for no limit.</summary>
    internal static readonly uint MaxIndicesPerDraw = MaxIndices(Environment.GetEnvironmentVariable("BED_GL21_MAX_INDICES"));

    // L-189: every reset of the Pi 3's VC4 came right after a frame that sent a burst of textures at a change of scene (up to 58
    // uploads, 4.8 MB), the swap then waiting 1.3-2.1 s. Each of these three can be turned off for an A/B.
    /// <summary>A glFinish before a frame's textures are made or deleted, so none is changed while the GPU still reads the frame before
    /// (BED_GL21_FINISH=0 turns it off).</summary>
    internal static readonly bool FinishBeforeTextureChanges = Environment.GetEnvironmentVariable("BED_GL21_FINISH") != "0";

    /// <summary>How many frames after ImGui lets a texture go it's deleted (BED_GL21_DELETE_FRAMES, 0 at once).</summary>
    internal static readonly int DeleteAfterFrames = Setting("BED_GL21_DELETE_FRAMES", 3);

    /// <summary>The most bytes of new textures sent in a frame (BED_GL21_UPLOAD_KB, 0 for no limit, the default since L-200: with the
    /// patched vc4 driver the bursts no longer reset the GPU, and a picture skipped until it was sent showed as a glitch); the rest wait
    /// for the next frames, and what uses them isn't drawn until they're made. The first in a frame always goes.</summary>
    internal static readonly long UploadBytesPerFrame = Setting("BED_GL21_UPLOAD_KB", 0) * 1024L;

    // F-145: the TV Pi's GPU ran out of memory (8 crashes in 18 h, "Failed to allocate from GEM DMA helper"). What this renderer holds
    // is counted, a failed allocation is caught rather than drawn from, and vertex and index buffers come in a few fixed sizes the driver's
    // buffer cache can reuse, not a new size every list every frame.
    private static long textureBytes, bufferBytes, outOfMemory;
    private static int textureCount;
    private readonly Dictionary<uint, long> textureSizes = [];
    private long sentThisFrame;

    /// <summary>The textures this renderer has made and not yet deleted (the font atlas and pictures), their bytes, the vertex and index
    /// buffer storage the last frame drew from, and how many GPU allocations failed (GL_OUT_OF_MEMORY) since the program started. Any thread.</summary>
    public static (int Textures, long TextureBytes, long BufferBytes, long OutOfMemory) Held =>
        (Volatile.Read(ref textureCount), Interlocked.Read(ref textureBytes), Interlocked.Read(ref bufferBytes), Interlocked.Read(ref outOfMemory));

    /// <summary>Raised on the rendering thread when the GPU had no memory for a texture (its bytes) or a buffer: the texture is made again
    /// on a later frame and the buffer's list isn't drawn this frame. A handler lets caches go; it must not touch ImGui.</summary>
    public static event Action<string, long>? OutOfMemory;

    private const uint GL_OUT_OF_MEMORY = 0x0505;

    // Clears errors left from earlier calls, so the next check reads only what follows.
    private void ClearErrors() { for (var i = 0; i < 8 && glGetError() != 0; i++) { } }

    // Whether the calls since ClearErrors ran the GPU out of memory (other errors are left as they were: only this one is handled).
    private bool RanOut(string what, long bytes)
    {
        var failed = false;
        for (var i = 0; i < 8; i++)
        {
            var error = glGetError();
            if (error == 0) break;
            if (error == GL_OUT_OF_MEMORY) failed = true;
        }
        if (!failed) return false;
        Interlocked.Increment(ref outOfMemory);
        OutOfMemory?.Invoke(what, bytes);
        return true;
    }

    // Sends a list's vertices or indices. The buffer's storage is made anew each time (so the GPU never waits on what the last draw still
    // reads), at the list's size rounded up to a power of two from 64 KB: a few sizes in all, which the driver's buffer cache hands back,
    // where exact sizes were a new one nearly every list and frame. False when the GPU had no memory for it.
    private bool Send(uint target, nint bytes, void* data)
    {
        nint size = 64 * 1024;
        while (size < bytes) size *= 2;
        sentThisFrame += size;
        ClearErrors();
        glBufferData(target, size, null, GL_STREAM_DRAW);
        if (bytes > 0) glBufferSubData(target, 0, bytes, data);
        return !RanOut(target == GL_ARRAY_BUFFER ? "vertices" : "indices", size);
    }

    private static int Setting(string name, int otherwise) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value >= 0 ? value : otherwise;

    /// <summary>Whether a new texture of <paramref name="bytes"/> goes this frame, <paramref name="sent"/> bytes already sent in it.</summary>
    internal static bool UploadNow(long sent, long bytes, long most) => most <= 0 || sent == 0 || sent + bytes <= most;

    /// <summary>The renderer's id for a command's texture, 0 for one not made yet; ImDrawCmd.GetTexID throws for that.</summary>
    internal static nint TextureId(ImDrawCmd cmd) =>
        !cmd.TexRef._TexData.IsNull() ? (nint)cmd.TexRef._TexData.Ptr->TexID.Value : (nint)cmd.TexRef._TexID.Value;

    /// <summary>Waits for the GPU to finish everything sent (a sampled frame's fill time, L-219).</summary>
    internal void Finish() => glFinish();

    internal static uint MaxIndices(string? setting) =>
        setting is null ? 24_576 : uint.TryParse(setting, out var most) ? most == 0 ? uint.MaxValue : Math.Max(3, most / 3 * 3) : 24_576;

    /// <summary>A command's indices from <paramref name="first"/>, <paramref name="count"/> of them, as runs of at most
    /// <paramref name="most"/> (a multiple of 3), in order.</summary>
    internal static IEnumerable<(uint First, uint Count)> Chunks(uint first, uint count, uint most)
    {
        for (var done = 0u; done < count; done += most) yield return (first + done, Math.Min(most, count - done));
    }

    // ---- GL enums used here (all GL 1.x / 2.0 values) ----
    private const uint GL_TRIANGLES = 0x0004, GL_UNSIGNED_SHORT = 0x1403, GL_UNSIGNED_INT = 0x1405, GL_UNSIGNED_BYTE = 0x1401, GL_FLOAT = 0x1406;
    private const uint GL_BLEND = 0x0BE2, GL_CULL_FACE = 0x0B44, GL_DEPTH_TEST = 0x0B71, GL_STENCIL_TEST = 0x0B90, GL_SCISSOR_TEST = 0x0C11;
    private const uint GL_FUNC_ADD = 0x8006, GL_SRC_ALPHA = 0x0302, GL_ONE_MINUS_SRC_ALPHA = 0x0303, GL_ONE = 1;
    private const uint GL_ARRAY_BUFFER = 0x8892, GL_ELEMENT_ARRAY_BUFFER = 0x8893, GL_STREAM_DRAW = 0x88E0;
    private const uint GL_TEXTURE_2D = 0x0DE1, GL_TEXTURE0 = 0x84C0, GL_TEXTURE_MIN_FILTER = 0x2801, GL_TEXTURE_MAG_FILTER = 0x2800;
    private const uint GL_TEXTURE_WRAP_S = 0x2802, GL_TEXTURE_WRAP_T = 0x2803, GL_LINEAR = 0x2601, GL_CLAMP_TO_EDGE = 0x812F;
    private const uint GL_RGBA = 0x1908, GL_UNPACK_ALIGNMENT = 0x0CF5, GL_UNPACK_ROW_LENGTH = 0x0CF2, GL_UNPACK_SKIP_PIXELS = 0x0CF4, GL_UNPACK_SKIP_ROWS = 0x0CF3;
    private const uint GL_VERTEX_SHADER = 0x8B31, GL_FRAGMENT_SHADER = 0x8B30, GL_COMPILE_STATUS = 0x8B81, GL_LINK_STATUS = 0x8B82, GL_INFO_LOG_LENGTH = 0x8B84;
    private const uint GL_VERSION = 0x1F02, GL_RENDERER = 0x1F01, GL_EXTENSIONS = 0x1F03, GL_MAX_TEXTURE_SIZE = 0x0D33, GL_COLOR_BUFFER_BIT = 0x4000;

    // ---- entry points ----
    private readonly delegate* unmanaged<uint, void> glEnable, glDisable, glUseProgram, glActiveTexture, glBlendEquation, glDeleteShader, glDeleteProgram,
        glCompileShader, glLinkProgram, glEnableVertexAttribArray, glClear;
    private readonly delegate* unmanaged<uint, uint, uint, uint, void> glBlendFuncSeparate;
    private readonly delegate* unmanaged<int, int, int, int, void> glViewport, glScissor;
    private readonly delegate* unmanaged<float, float, float, float, void> glClearColor;
    private readonly delegate* unmanaged<uint, uint, void> glBindBuffer, glBindTexture, glAttachShader;
    private readonly delegate* unmanaged<int, uint*, void> glGenBuffers, glGenTextures, glGenVertexArrays;
    private readonly delegate* unmanaged<int, uint*, void> glDeleteBuffers, glDeleteTextures, glDeleteVertexArrays;
    private readonly delegate* unmanaged<uint, void> glBindVertexArray;
    private readonly delegate* unmanaged<uint, nint, void*, uint, void> glBufferData;
    private readonly delegate* unmanaged<uint, nint, nint, void*, void> glBufferSubData;
    private readonly delegate* unmanaged<uint> glGetError;
    private readonly delegate* unmanaged<uint, int, uint, byte, int, void*, void> glVertexAttribPointer;
    private readonly delegate* unmanaged<uint, int, uint, void*, void> glDrawElements;
    private readonly delegate* unmanaged<uint, int, uint, void*, int, void> glDrawElementsBaseVertex;
    private readonly delegate* unmanaged<uint, uint, int, void> glTexParameteri;
    private readonly delegate* unmanaged<uint, int, void> glPixelStorei;
    private readonly delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void> glTexImage2D;
    private readonly delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void> glTexSubImage2D;
    private readonly delegate* unmanaged<uint, uint> glCreateShader;
    private readonly delegate* unmanaged<uint> glCreateProgram;
    private readonly delegate* unmanaged<uint, int, byte**, int*, void> glShaderSource;
    private readonly delegate* unmanaged<uint, uint, int*, void> glGetShaderiv, glGetProgramiv;
    private readonly delegate* unmanaged<uint, int, int*, byte*, void> glGetShaderInfoLog, glGetProgramInfoLog;
    private readonly delegate* unmanaged<uint, byte*, int> glGetUniformLocation, glGetAttribLocation;
    private readonly delegate* unmanaged<int, int, void> glUniform1i;
    private readonly delegate* unmanaged<int, int, byte, float*, void> glUniformMatrix4fv;
    private readonly delegate* unmanaged<uint, int*, void> glGetIntegerv;
    private readonly delegate* unmanaged<uint, byte*> glGetString;

    private readonly uint program, vertexBuffer, indexBuffer;
    private readonly int textureLocation, projectionLocation;
    private readonly uint positionAttribute, uvAttribute, colorAttribute;
    private readonly Dictionary<nint, uint> textures = [];   // ImTextureData* -> GL texture name
    private readonly List<(uint Name, long Frame)> toDelete = [];   // let go by ImGui, deleted DeleteAfterFrames frames later
    private long frame;
    private bool disposing;
    private readonly delegate* unmanaged<void> glFinish;

    /// <summary>The context's version string, as the driver gives it (for the log).</summary>
    public string Version { get; }

    /// <summary>The GPU's name, as the driver gives it (for the log).</summary>
    public string Device { get; }

    /// <summary>Whether vertex array objects are used (GL 3.0, or GL_ARB_vertex_array_object).</summary>
    public bool HasVertexArrays { get; }

    /// <summary>Whether draws carry a base vertex (GL 3.2, or GL_ARB/EXT_draw_elements_base_vertex), so ImGui can use 16-bit indices
    /// on big draw lists.</summary>
    public bool HasBaseVertex { get; }

    /// <summary>The largest texture the GPU takes (2048 on VC4).</summary>
    public int MaxTextureSize { get; }

    /// <summary>Loads the entry points with <paramref name="load"/> (the context must be current), checks the extensions, builds the
    /// shaders and tells ImGui what this renderer does.</summary>
    public OpenGl2Backend(Func<string, nint> load)
    {
        nint Need(string name) => load(name) is var p and not 0 ? p : throw new InvalidOperationException($"OpenGL is missing {name}.");
        glGetString = (delegate* unmanaged<uint, byte*>)Need("glGetString");
        Version = Text(glGetString(GL_VERSION));
        Device = Text(glGetString(GL_RENDERER));
        var extensions = new HashSet<string>(Text(glGetString(GL_EXTENSIONS)).Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        var major = Version.Length > 0 && char.IsDigit(Version[0]) ? Version[0] - '0' : 2;
        var minor = Version.Length > 2 && char.IsDigit(Version[2]) ? Version[2] - '0' : 1;

        glEnable = (delegate* unmanaged<uint, void>)Need("glEnable");
        glDisable = (delegate* unmanaged<uint, void>)Need("glDisable");
        glUseProgram = (delegate* unmanaged<uint, void>)Need("glUseProgram");
        glActiveTexture = (delegate* unmanaged<uint, void>)Need("glActiveTexture");
        glBlendEquation = (delegate* unmanaged<uint, void>)Need("glBlendEquation");
        glBlendFuncSeparate = (delegate* unmanaged<uint, uint, uint, uint, void>)Need("glBlendFuncSeparate");
        glDeleteShader = (delegate* unmanaged<uint, void>)Need("glDeleteShader");
        glDeleteProgram = (delegate* unmanaged<uint, void>)Need("glDeleteProgram");
        glCompileShader = (delegate* unmanaged<uint, void>)Need("glCompileShader");
        glLinkProgram = (delegate* unmanaged<uint, void>)Need("glLinkProgram");
        glEnableVertexAttribArray = (delegate* unmanaged<uint, void>)Need("glEnableVertexAttribArray");
        glClear = (delegate* unmanaged<uint, void>)Need("glClear");
        glViewport = (delegate* unmanaged<int, int, int, int, void>)Need("glViewport");
        glScissor = (delegate* unmanaged<int, int, int, int, void>)Need("glScissor");
        glClearColor = (delegate* unmanaged<float, float, float, float, void>)Need("glClearColor");
        glBindBuffer = (delegate* unmanaged<uint, uint, void>)Need("glBindBuffer");
        glBindTexture = (delegate* unmanaged<uint, uint, void>)Need("glBindTexture");
        glAttachShader = (delegate* unmanaged<uint, uint, void>)Need("glAttachShader");
        glGenBuffers = (delegate* unmanaged<int, uint*, void>)Need("glGenBuffers");
        glGenTextures = (delegate* unmanaged<int, uint*, void>)Need("glGenTextures");
        glDeleteBuffers = (delegate* unmanaged<int, uint*, void>)Need("glDeleteBuffers");
        glDeleteTextures = (delegate* unmanaged<int, uint*, void>)Need("glDeleteTextures");
        glFinish = (delegate* unmanaged<void>)Need("glFinish");
        glBufferData = (delegate* unmanaged<uint, nint, void*, uint, void>)Need("glBufferData");
        glBufferSubData = (delegate* unmanaged<uint, nint, nint, void*, void>)Need("glBufferSubData");
        glGetError = (delegate* unmanaged<uint>)Need("glGetError");
        glVertexAttribPointer = (delegate* unmanaged<uint, int, uint, byte, int, void*, void>)Need("glVertexAttribPointer");
        glDrawElements = (delegate* unmanaged<uint, int, uint, void*, void>)Need("glDrawElements");
        glTexParameteri = (delegate* unmanaged<uint, uint, int, void>)Need("glTexParameteri");
        glPixelStorei = (delegate* unmanaged<uint, int, void>)Need("glPixelStorei");
        glTexImage2D = (delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)Need("glTexImage2D");
        glTexSubImage2D = (delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)Need("glTexSubImage2D");
        glCreateShader = (delegate* unmanaged<uint, uint>)Need("glCreateShader");
        glCreateProgram = (delegate* unmanaged<uint>)Need("glCreateProgram");
        glShaderSource = (delegate* unmanaged<uint, int, byte**, int*, void>)Need("glShaderSource");
        glGetShaderiv = (delegate* unmanaged<uint, uint, int*, void>)Need("glGetShaderiv");
        glGetProgramiv = (delegate* unmanaged<uint, uint, int*, void>)Need("glGetProgramiv");
        glGetShaderInfoLog = (delegate* unmanaged<uint, int, int*, byte*, void>)Need("glGetShaderInfoLog");
        glGetProgramInfoLog = (delegate* unmanaged<uint, int, int*, byte*, void>)Need("glGetProgramInfoLog");
        glGetUniformLocation = (delegate* unmanaged<uint, byte*, int>)Need("glGetUniformLocation");
        glGetAttribLocation = (delegate* unmanaged<uint, byte*, int>)Need("glGetAttribLocation");
        glUniform1i = (delegate* unmanaged<int, int, void>)Need("glUniform1i");
        glUniformMatrix4fv = (delegate* unmanaged<int, int, byte, float*, void>)Need("glUniformMatrix4fv");
        glGetIntegerv = (delegate* unmanaged<uint, int*, void>)Need("glGetIntegerv");

        // Vertex array objects: core in 3.0 (and a 3.x+ core profile needs one bound); an extension with the same names on 2.1.
        if (major >= 3 || extensions.Contains("GL_ARB_vertex_array_object"))
        {
            nint gen = load("glGenVertexArrays"), bind = load("glBindVertexArray"), del = load("glDeleteVertexArrays");
            if (gen != 0 && bind != 0 && del != 0)
            {
                glGenVertexArrays = (delegate* unmanaged<int, uint*, void>)gen;
                glBindVertexArray = (delegate* unmanaged<uint, void>)bind;
                glDeleteVertexArrays = (delegate* unmanaged<int, uint*, void>)del;
                HasVertexArrays = true;
            }
        }
        // Base vertex: core in 3.2; GL_ARB_draw_elements_base_vertex (same name) or GL_EXT_draw_elements_base_vertex (EXT suffix).
        var baseVertex = major > 3 || major == 3 && minor >= 2 || extensions.Contains("GL_ARB_draw_elements_base_vertex") ? load("glDrawElementsBaseVertex") : 0;
        if (baseVertex == 0 && extensions.Contains("GL_EXT_draw_elements_base_vertex")) baseVertex = load("glDrawElementsBaseVertexEXT");
        if (baseVertex != 0) { glDrawElementsBaseVertex = (delegate* unmanaged<uint, int, uint, void*, int, void>)baseVertex; HasBaseVertex = true; }

        int max;
        glGetIntegerv(GL_MAX_TEXTURE_SIZE, &max);
        MaxTextureSize = max;

        program = BuildProgram();
        textureLocation = Location(glGetUniformLocation, "Texture");
        projectionLocation = Location(glGetUniformLocation, "ProjMtx");
        positionAttribute = (uint)Location(glGetAttribLocation, "Position");
        uvAttribute = (uint)Location(glGetAttribLocation, "UV");
        colorAttribute = (uint)Location(glGetAttribLocation, "Color");
        uint buffer;
        glGenBuffers(1, &buffer); vertexBuffer = buffer;
        glGenBuffers(1, &buffer); indexBuffer = buffer;

        var io = ImGui.GetIO();
        io.BackendFlags |= ImGuiBackendFlags.RendererHasTextures;
        if (HasBaseVertex) io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
    }

    /// <summary>Clears the window to <paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/> over <paramref name="width"/> by <paramref name="height"/> pixels.</summary>
    public void Clear(int width, int height, float r, float g, float b)
    {
        glDisable(GL_SCISSOR_TEST);
        glViewport(0, 0, width, height);
        glClearColor(r, g, b, 1f);
        glClear(GL_COLOR_BUFFER_BIT);
    }

    /// <summary>Brings the GPU's textures up to date with ImGui's, then draws <paramref name="data"/> into the window.</summary>
    public void RenderDrawData(ImDrawDataPtr data)
    {
        var width = (int)(data.DisplaySize.X * data.FramebufferScale.X);
        var height = (int)(data.DisplaySize.Y * data.FramebufferScale.Y);
        if (width <= 0 || height <= 0) return;
        UpdateTextures(data);

        uint vao = 0;
        if (HasVertexArrays) { glGenVertexArrays(1, &vao); }
        SetupRenderState(data.DisplayPos, data.DisplaySize, width, height, vao);
        var origin = data.DisplayPos;
        var scale = data.FramebufferScale;
        var indexSize = sizeof(ushort);
        for (var l = 0; l < data.CmdListsCount; l++)
        {
            var list = data.CmdLists[l];
            var vtx = list.VtxBuffer;
            var idx = list.IdxBuffer;
            indexSize = IndexSize(idx);
            if (!Send(GL_ARRAY_BUFFER, (nint)vtx.Count * sizeof(ImDrawVert), (void*)vtx.Data)
                || !Send(GL_ELEMENT_ARRAY_BUFFER, (nint)idx.Count * indexSize, (void*)idx.Data)) continue;   // no memory: not drawn
            var indexType = indexSize == 2 ? GL_UNSIGNED_SHORT : GL_UNSIGNED_INT;
            for (var c = 0; c < list.CmdBuffer.Count; c++)
            {
                var cmd = list.CmdBuffer[c];
                if (cmd.UserCallback != 0) continue;   // ImGui's own callbacks (reset render state) aren't used by BED
                float x0 = (cmd.ClipRect.X - origin.X) * scale.X, y0 = (cmd.ClipRect.Y - origin.Y) * scale.Y;
                float x1 = (cmd.ClipRect.Z - origin.X) * scale.X, y1 = (cmd.ClipRect.W - origin.Y) * scale.Y;
                if (x1 <= x0 || y1 <= y0) continue;
                // GL's scissor box starts at the bottom left.
                glScissor((int)x0, (int)(height - y1), (int)(x1 - x0), (int)(y1 - y0));
                var textureName = (uint)TextureId(cmd);
                if (textureName == 0) continue;   // a texture still waiting to be sent (UploadBytesPerFrame): drawn once it's made
                glBindTexture(GL_TEXTURE_2D, textureName);
                // A big command goes as several draws of at most MaxIndicesPerDraw indices each, the same triangles in the same order
                // (L-186: one draw of 127,854 indices reset the Pi 3's VC4 at every start).
                foreach (var (first, count) in Chunks(cmd.IdxOffset, cmd.ElemCount, MaxIndicesPerDraw))
                {
                    var offset = (void*)((nint)first * indexSize);
                    if (HasBaseVertex) glDrawElementsBaseVertex(GL_TRIANGLES, (int)count, indexType, offset, (int)cmd.VtxOffset);
                    else glDrawElements(GL_TRIANGLES, (int)count, indexType, offset);
                }
            }
        }
        if (HasVertexArrays) { glBindVertexArray(0); glDeleteVertexArrays(1, &vao); }
        glDisable(GL_SCISSOR_TEST);
        Interlocked.Exchange(ref bufferBytes, sentThisFrame);
        sentThisFrame = 0;
    }

    private void SetupRenderState(float2 position, float2 size, int width, int height, uint vao)
    {
        glEnable(GL_BLEND);
        glBlendEquation(GL_FUNC_ADD);
        glBlendFuncSeparate(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA, GL_ONE, GL_ONE_MINUS_SRC_ALPHA);
        glDisable(GL_CULL_FACE);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_STENCIL_TEST);
        glEnable(GL_SCISSOR_TEST);
        glViewport(0, 0, width, height);
        float l = position.X, r = position.X + size.X;
        float t = position.Y, b = position.Y + size.Y;
        var ortho = stackalloc float[16]
        {
            2f / (r - l), 0, 0, 0,
            0, 2f / (t - b), 0, 0,
            0, 0, -1f, 0,
            (r + l) / (l - r), (t + b) / (b - t), 0, 1f,
        };
        glUseProgram(program);
        glUniform1i(textureLocation, 0);
        glUniformMatrix4fv(projectionLocation, 1, 0, ortho);
        glActiveTexture(GL_TEXTURE0);
        if (HasVertexArrays) glBindVertexArray(vao);
        glBindBuffer(GL_ARRAY_BUFFER, vertexBuffer);
        glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, indexBuffer);
        glEnableVertexAttribArray(positionAttribute);
        glEnableVertexAttribArray(uvAttribute);
        glEnableVertexAttribArray(colorAttribute);
        var stride = sizeof(ImDrawVert);
        glVertexAttribPointer(positionAttribute, 2, GL_FLOAT, 0, stride, (void*)0);
        glVertexAttribPointer(uvAttribute, 2, GL_FLOAT, 0, stride, (void*)8);
        glVertexAttribPointer(colorAttribute, 4, GL_UNSIGNED_BYTE, 1, stride, (void*)16);
    }

    /// <summary>Whether any of ImGui's textures waits on this renderer: one to create, update or destroy.</summary>
    internal static bool TexturesWaiting(ImDrawDataPtr data)
    {
        if (data.Textures.IsNull()) return false;
        ref var list = ref data.Textures.Value;
        for (var i = 0; i < list.Count; i++)
        {
            var status = list[i].Ptr->Status;
            if (status is ImTextureStatus.WantCreate or ImTextureStatus.WantUpdates || status == ImTextureStatus.WantDestroy && list[i].Ptr->UnusedFrames > 0)
                return true;
        }
        return false;
    }

    /// <summary>Draws a frame copied off ImGui's draw data (<see cref="FrameCopy"/>), on the thread that holds the context, after
    /// <see cref="UpdateTextures"/> has run for it. The same drawing as <see cref="RenderDrawData"/>.</summary>
    internal void RenderCopy(FrameCopy frame)
    {
        var width = (int)(frame.DisplaySize.X * frame.FramebufferScale.X);
        var height = (int)(frame.DisplaySize.Y * frame.FramebufferScale.Y);
        if (width <= 0 || height <= 0) return;
        uint vao = 0;
        if (HasVertexArrays) { glGenVertexArrays(1, &vao); }
        SetupRenderState(frame.DisplayPos, frame.DisplaySize, width, height, vao);
        var origin = frame.DisplayPos;
        var scale = frame.FramebufferScale;
        var indexSize = frame.IndexSize;
        var indexType = indexSize == 2 ? GL_UNSIGNED_SHORT : GL_UNSIGNED_INT;
        fixed (byte* vertices = frame.Vertices)
        fixed (byte* indices = frame.Indices)
        {
            var commands = frame.Commands;
            foreach (var list in frame.Lists)
            {
                if (!Send(GL_ARRAY_BUFFER, list.VertexBytes, vertices + list.VertexStart)
                    || !Send(GL_ELEMENT_ARRAY_BUFFER, list.IndexBytes, indices + list.IndexStart)) continue;   // no memory: not drawn
                for (var c = list.FirstCommand; c < list.FirstCommand + list.CommandCount; c++)
                {
                    var cmd = commands[c];
                    float x0 = (cmd.Clip.X - origin.X) * scale.X, y0 = (cmd.Clip.Y - origin.Y) * scale.Y;
                    float x1 = (cmd.Clip.Z - origin.X) * scale.X, y1 = (cmd.Clip.W - origin.Y) * scale.Y;
                    if (x1 <= x0 || y1 <= y0) continue;
                    glScissor((int)x0, (int)(height - y1), (int)(x1 - x0), (int)(y1 - y0));
                    glBindTexture(GL_TEXTURE_2D, cmd.Texture);
                    // Split as RenderDrawData splits (L-186).
                    foreach (var (first, count) in Chunks(cmd.IndexOffset, cmd.Elements, MaxIndicesPerDraw))
                    {
                        var offset = (void*)((nint)first * indexSize);
                        if (HasBaseVertex) glDrawElementsBaseVertex(GL_TRIANGLES, (int)count, indexType, offset, (int)cmd.VertexOffset);
                        else glDrawElements(GL_TRIANGLES, (int)count, indexType, offset);
                    }
                }
            }
        }
        if (HasVertexArrays) { glBindVertexArray(0); glDeleteVertexArrays(1, &vao); }
        glDisable(GL_SCISSOR_TEST);
        Interlocked.Exchange(ref bufferBytes, sentThisFrame);
        sentThisFrame = 0;
    }

    /// <summary>Whether textures let go earlier still wait to be deleted (asked with the render thread idle): UpdateTextures deletes them.</summary>
    internal bool DeletesWaiting => toDelete.Count > 0;

    // ImGui asks the renderer to create, update and destroy its textures (ImGui 1.92): the font atlas, and pictures (PictureTexture).
    internal void UpdateTextures(ImDrawDataPtr data)
    {
        frame++;
        var finished = !FinishBeforeTextureChanges;
        void Finish() { if (!finished) { glFinish(); finished = true; } }
        // Textures let go some frames ago are deleted now.
        if (toDelete.Count > 0 && toDelete[0].Frame + DeleteAfterFrames <= frame)
        {
            Finish();
            while (toDelete.Count > 0 && toDelete[0].Frame + DeleteAfterFrames <= frame)
            {
                DeleteTexture(toDelete[0].Name);
                toDelete.RemoveAt(0);
            }
        }
        if (data.Textures.IsNull()) return;
        ref var list = ref data.Textures.Value;
        long sent = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var t = list[i].Ptr;
            switch (t->Status)
            {
                case ImTextureStatus.WantCreate:
                {
                    var bytes = (long)t->Width * t->Height * 4;
                    if (!UploadNow(sent, bytes, UploadBytesPerFrame)) break;   // next frame
                    sent += bytes;
                    Finish();
                    uint name;
                    glGenTextures(1, &name);
                    glBindTexture(GL_TEXTURE_2D, name);
                    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, (int)GL_LINEAR);
                    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, (int)GL_LINEAR);
                    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, (int)GL_CLAMP_TO_EDGE);
                    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, (int)GL_CLAMP_TO_EDGE);
                    Unpack(0, 0, 0);
                    var rgba = Rgba(t, out var owned);
                    EditorApp.Timings.Uploaded(bytes);
                    ClearErrors();
                    try { glTexImage2D(GL_TEXTURE_2D, 0, (int)GL_RGBA, t->Width, t->Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, rgba); }
                    finally { if (owned) NativeMemory.Free(rgba); }
                    if (RanOut("a texture", bytes))
                    {
                        glDeleteTextures(1, &name);   // nothing made: asked again next frame, once caches have let go
                        break;
                    }
                    textureSizes[name] = bytes;
                    Interlocked.Increment(ref textureCount);
                    Interlocked.Add(ref textureBytes, bytes);
                    textures[(nint)t] = name;
                    t->TexID = new ImTextureID((nint)name);
                    t->Status = ImTextureStatus.OK;
                    break;
                }
                case ImTextureStatus.WantUpdates:
                {
                    Finish();   // its pixels changed while the frame before may still read them
                    glBindTexture(GL_TEXTURE_2D, (uint)(nint)t->TexID.Value);
                    var r = t->UpdateRect;
                    var rgba = Rgba(t, out var owned);
                    try
                    {
                        // Only the changed rectangle, read in place from ImGui's copy (GL_UNPACK_ROW_LENGTH is core on desktop GL 2.1).
                        Unpack(t->Width, r.x, r.y);
                        sent += (long)r.w * r.h * 4;
                        EditorApp.Timings.Uploaded((long)r.w * r.h * 4);
                        glTexSubImage2D(GL_TEXTURE_2D, 0, r.x, r.y, r.w, r.h, GL_RGBA, GL_UNSIGNED_BYTE, rgba);
                        Unpack(0, 0, 0);
                    }
                    finally { if (owned) NativeMemory.Free(rgba); }
                    t->Status = ImTextureStatus.OK;
                    break;
                }
                case ImTextureStatus.WantDestroy when t->UnusedFrames > 0:
                    Destroy(t);
                    break;
            }
        }
    }

    // Deletes a made texture and takes it off the counts.
    private void DeleteTexture(uint name)
    {
        glDeleteTextures(1, &name);
        if (!textureSizes.Remove(name, out var bytes)) return;
        Interlocked.Decrement(ref textureCount);
        Interlocked.Add(ref textureBytes, -bytes);
    }

    private void Unpack(int rowLength, int skipPixels, int skipRows)
    {
        glPixelStorei(GL_UNPACK_ALIGNMENT, 1);
        glPixelStorei(GL_UNPACK_ROW_LENGTH, rowLength);
        glPixelStorei(GL_UNPACK_SKIP_PIXELS, skipPixels);
        glPixelStorei(GL_UNPACK_SKIP_ROWS, skipRows);
    }

    // ImGui's pixels as RGBA: its own buffer when it's RGBA32 already, else an Alpha8 atlas widened to white with that alpha.
    private static byte* Rgba(ImTextureData* t, out bool owned)
    {
        var src = (byte*)t->Pixels.Pointer;
        if (t->Format == ImTextureFormat.RGBA32) { owned = false; return src; }
        var n = t->Width * t->Height;
        var rgba = (byte*)NativeMemory.Alloc((nuint)n * 4);
        for (var i = 0; i < n; i++) { rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = 255; rgba[i * 4 + 3] = src[i]; }
        owned = true;
        return rgba;
    }

    private void Destroy(ImTextureData* t)
    {
        var name = (uint)(nint)t->TexID.Value;
        if (name != 0)
        {
            if (DeleteAfterFrames > 0 && !disposing) toDelete.Add((name, frame));
            else DeleteTexture(name);
        }
        textures.Remove((nint)t);
        t->TexID = default;
        t->Status = ImTextureStatus.Destroyed;
    }

    private uint BuildProgram()
    {
        // imgui_impl_opengl3.cpp's vertex_shader_glsl_120 and fragment_shader_glsl_120.
        const string vertex = """
            #version 120
            uniform mat4 ProjMtx;
            attribute vec2 Position;
            attribute vec2 UV;
            attribute vec4 Color;
            varying vec2 Frag_UV;
            varying vec4 Frag_Color;
            void main()
            {
                Frag_UV = UV;
                Frag_Color = Color;
                gl_Position = ProjMtx * vec4(Position.xy, 0, 1);
            }
            """;
        const string fragment = """
            #version 120
            #ifdef GL_ES
                precision mediump float;
            #endif
            uniform sampler2D Texture;
            varying vec2 Frag_UV;
            varying vec4 Frag_Color;
            void main()
            {
                gl_FragColor = Frag_Color * texture2D(Texture, Frag_UV.st);
            }
            """;
        var vs = Compile(GL_VERTEX_SHADER, vertex);
        var fs = Compile(GL_FRAGMENT_SHADER, fragment);
        var p = glCreateProgram();
        glAttachShader(p, vs);
        glAttachShader(p, fs);
        glLinkProgram(p);
        glDeleteShader(vs);
        glDeleteShader(fs);
        int ok;
        glGetProgramiv(p, GL_LINK_STATUS, &ok);
        if (ok == 0) throw new InvalidOperationException("The OpenGL 2.1 ImGui shaders wouldn't link: " + Log(p, glGetProgramiv, glGetProgramInfoLog));
        return p;
    }

    private uint Compile(uint kind, string source)
    {
        var shader = glCreateShader(kind);
        var bytes = Encoding.UTF8.GetBytes(source + "\n\0");
        fixed (byte* p = bytes)
        {
            var text = p;
            glShaderSource(shader, 1, &text, null);
        }
        glCompileShader(shader);
        int ok;
        glGetShaderiv(shader, GL_COMPILE_STATUS, &ok);
        if (ok == 0) throw new InvalidOperationException("An OpenGL 2.1 ImGui shader wouldn't compile: " + Log(shader, glGetShaderiv, glGetShaderInfoLog));
        return shader;
    }

    private static string Log(uint name, delegate* unmanaged<uint, uint, int*, void> get, delegate* unmanaged<uint, int, int*, byte*, void> read)
    {
        int length;
        get(name, GL_INFO_LOG_LENGTH, &length);
        if (length <= 1) return "(no log)";
        var buffer = new byte[length];
        fixed (byte* b = buffer) read(name, length, null, b);
        return Encoding.UTF8.GetString(buffer).TrimEnd('\0', '\n');
    }

    private int Location(delegate* unmanaged<uint, byte*, int> find, string name)
    {
        var bytes = Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* b = bytes)
        {
            var location = find(program, b);
            return location >= 0 ? location : throw new InvalidOperationException($"The OpenGL 2.1 ImGui shaders have no '{name}'.");
        }
    }

    private static string Text(byte* s) => s is null ? "" : Marshal.PtrToStringUTF8((nint)s) ?? "";

    private static int IndexSize<T>(ImVector<T> _) where T : unmanaged => sizeof(T);

    /// <summary>Frees every texture ImGui still has from this renderer, the buffers and the shaders (the context must be current).</summary>
    public void Dispose()
    {
        disposing = true;
        foreach (var t in textures.Keys.ToArray()) Destroy((ImTextureData*)t);
        foreach (var (old, _) in toDelete) DeleteTexture(old);
        toDelete.Clear();
        Interlocked.Exchange(ref bufferBytes, 0);
        uint buffer = vertexBuffer;
        glDeleteBuffers(1, &buffer);
        buffer = indexBuffer;
        glDeleteBuffers(1, &buffer);
        glDeleteProgram(program);
        var io = ImGui.GetIO();
        io.BackendFlags &= ~(ImGuiBackendFlags.RendererHasTextures | ImGuiBackendFlags.RendererHasVtxOffset);
    }
}
