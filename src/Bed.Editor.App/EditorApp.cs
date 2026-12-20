using Brutal.GlfwApi;
using Brutal.GlfwApi.Win32;
using Bed.Editor.ImGui;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.Numerics;
using Brutal.OpenGlApi;
using System.Runtime.InteropServices;

namespace Bed.Editor.App;

using ImGui = Brutal.ImGuiApi.ImGui;

/// <summary>How the editor's window opens.</summary>
/// <param name="Title">The window's title.</param>
/// <param name="Width">The window's width in screen pixels.</param>
/// <param name="Height">The window's height in screen pixels.</param>
/// <param name="LayoutPath">Optional app-owned docking settings path; null uses local app data.</param>
/// <param name="PopOutWindows">Let panels be dragged out into windows of their own (on for the editor). A game that draws one full-window page turns it off, so the page stays inside its window and keeps the title bar.</param>
/// <param name="Validation">Turn on Vulkan's validation layers (when installed), for finding rendering mistakes.</param>
public sealed record EditorAppOptions(string Title = "BED", int Width = 1600, int Height = 900, bool Validation = false, bool OpenGl = false, string? LayoutPath = null, bool PopOutWindows = true)
{
    internal bool FitStartupWorkArea { get; init; }

    /// <summary>A game's window opens without screen-reader support when it can't start (Proton on a Steam Deck or Linux, where
    /// Windows' UI Automation may be missing), the reason in <see cref="EditorApp.AccessibilityFailure"/>; BED's own window refuses to
    /// open, as before.</summary>
    public bool AccessibilityOptional { get; init; }

    /// <summary>Open the window with no screen-reader support at all, never loading accesskit (a game under Proton/Wine, where the
    /// library loads but the window crashed on the first touch, press or click: a game on a Steam Deck, 2026-11-27).</summary>
    public bool WithoutAccessibility { get; init; }

    /// <summary>Drop a press that comes within a few milliseconds of the same button's release, and its release: a touch screen under
    /// Proton/Wine (a Steam Deck) sends every tap twice, which no hand can do with a mouse.</summary>
    public bool DropEchoedClicks { get; init; }

    /// <summary>The app's "nothing to draw": read before each frame, how many seconds the window may sleep (0 or less: draw now). While it
    /// allows, the loop waits on the OS's events with that timeout instead of polling and presenting every frame; any input, a resize or
    /// the timeout wakes it, and a frame is drawn. Null (the default) draws every frame, as always. See <see cref="FramePacer"/>.</summary>
    public Func<double>? IdleWait { get; init; }

    /// <summary>The most frames a second when the drawing is done in software (a Vulkan device of type CPU, such as Mesa's llvmpipe on a
    /// Raspberry Pi): 0 (the default) for no cap. A graphics card is never capped.</summary>
    public int SoftwareFrameRate { get; init; }

    /// <summary>The most frames a second, asked once the window knows how it draws (<see cref="EditorApp.Renderer"/>,
    /// <see cref="EditorApp.SoftwareRenderer"/>): a game caps a weak GPU's frames so they come evenly. 0 for no cap. Null (the default)
    /// keeps <see cref="SoftwareFrameRate"/>'s cap for software drawing only.</summary>
    public Func<int>? FrameRate { get; init; }

    /// <summary>Read before each frame is drawn: while true, a frame the same as the one on the screen isn't drawn or presented
    /// (<see cref="StillFrames"/>). Null (the default) draws every frame, as always.</summary>
    public Func<bool>? SkipStillFrames { get; init; }
    /// <summary>With OpenGL, skip 4.1 core and draw on a 2.1 context with BED's own renderer, as a GPU with nothing newer does (the
    /// Raspberry Pi 3). The environment variable <c>BED_OPENGL=2.1</c> does the same without a rebuild.</summary>
    public bool OpenGl21 { get; init; }
}

/// <summary>
/// Runs an ImGui editor in a real window: GLFW for the window and input, Vulkan to draw, and BRUTAL's ImGui backends
/// (GLFW platform, Vulkan renderer) in between. This is the interactive counterpart of the headless host the tests use.
/// BORROWED from the author's own BRUTAL game client: its window setup, its renderer's Vulkan setup and frame loop
/// and its tools overlay's ImGui wiring.
/// </summary>
public static class EditorApp
{
    /// <summary>
    /// Opens a window, sets up Vulkan and ImGui, and lets <paramref name="configure"/> set ImGui up (for an editor
    /// window, pass <c>io =&gt; EditorWindow&lt;T&gt;.Configure(io)</c>). Then, each frame, it reads input, starts an ImGui
    /// frame, calls <paramref name="draw"/>, and draws the result. It returns when the window is closed, having freed
    /// everything in reverse order. Layout settings are persisted to the app-owned path, never next to the program. Only one may run at a
    /// time: ImGui's current context is process-wide.
    /// </summary>
    /// <param name="options">The window's title, size and whether to validate.</param>
    /// <param name="configure">Called once, after ImGui and its backends are set up, before the first frame.</param>
    /// <param name="draw">Called every frame between <c>ImGui.NewFrame</c> and <c>ImGui.Render</c>.</param>
    /// <param name="fileDialogs">Optional host service receiver: set after setup; cleared before window disposal. Dialogs are modal and pause drawing.</param>
    /// <param name="close">Optional host close decision, called once per loop with the OS request after clearing it. Return true only when closing is accepted; false keeps the editor running.</param>
    /// <param name="title">Optional current title, read after drawing; the native title is updated only when its text changes.</param>
    /// <param name="drop">Queued drop receiver with captured cursor and last completed UI frame; called after polling, before drawing.</param>
    public static void Run(EditorAppOptions options, Action<ImGuiIOPtr> configure, Action draw, Action<IFileDialogs?>? fileDialogs = null, Func<bool, bool>? close = null, Func<string>? title = null, Action<WindowDrop, UiSnapshot>? drop = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(draw);
        SoftwareRenderer = false;

        // Vulkan where there is one; OpenGL where there isn't, or where Vulkan won't start (found on the user's laptop, 2026-11-03:
        // no vulkan-1.dll). Asking for OpenGL in the options skips Vulkan.
        if (options.OpenGl || !VulkanPresent()) { Renderer = "OpenGL"; RunOpenGl(options, configure, draw, fileDialogs, close, title, drop); return; }
        Renderer = "Vulkan";

        // The window: no OpenGL context, since Vulkan draws into it.
        if (!Glfw.Init()) throw new InvalidOperationException("Couldn't start GLFW (no display?).");
        try
        {
            Glfw.WindowHint(GlfwWindowHint.ClientApi, 0);
            var window = CreateHostWindow(options);
            if (window.IsNull()) throw new InvalidOperationException("GLFW could not create the editor window.");
            AccessKitWindowBridge? accessibility;
            try { accessibility = AttachAccessibility(window, options); }
            catch { window.Dispose(); throw; }
            WindowRenderer renderer;
            try { renderer = new WindowRenderer(window, options.Validation); GraphicsCard = renderer.DeviceName; SoftwareRenderer = renderer.Software; }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // Vulkan is there but won't draw here (an old driver, no suitable GPU): OpenGL instead, in a fresh window.
                accessibility?.Dispose();
                window.Dispose();
                Glfw.Terminate();
                VulkanFailure = e.Message;
                ProblemReportLog.Record(ReportEvent.VulkanFallback);
                Renderer = "OpenGL";
                RunOpenGl(options, configure, draw, fileDialogs, close, title, drop);
                return;
            }
            catch
            {
                // Non-fallback failures (including allocation failure) still detach before GLFW destroys the HWND.
                try { accessibility?.Dispose(); }
                finally { window.Dispose(); }
                throw;
            }
            try
            {
                using (renderer) Loop(window, renderer, configure, draw, fileDialogs, close, title, options.Title, accessibility, drop, options.LayoutPath, options.PopOutWindows, Pacer(options, window), options.SkipStillFrames);
            }
            finally
            {
                try { accessibility?.Dispose(); }
                finally { window.Dispose(); }
            }
        }
        finally
        {
            Glfw.Terminate();
        }
    }

    /// <summary>What the last <see cref="Run"/> drew with: "Vulkan", "OpenGL" (4.1 core) or "OpenGL 2.1".</summary>
    public static string Renderer { get; private set; } = "";

    /// <summary>The graphics card Vulkan or OpenGL 2.1 draws with (its driver's name for it); null with OpenGL 4.1.</summary>
    public static string? GraphicsCard { get; private set; }

    /// <summary>Whether the last <see cref="Run"/> draws in software: its Vulkan device is a CPU (Mesa's llvmpipe). False with OpenGL,
    /// whose renderer isn't asked.</summary>
    public static bool SoftwareRenderer { get; private set; }

    /// <summary>Times the window's loop slept because the app had nothing to draw (<see cref="EditorAppOptions.IdleWait"/>), since it opened.</summary>
    public static long IdleSleeps => pacer?.IdleSleeps ?? 0;

    /// <summary>The time spent drawing frames' triangles and showing them, and what they held, since the window opened (L-138: on a
    /// Raspberry Pi much of a frame's time was outside the app's own work). Render: the renderer's RenderDrawData (with Vulkan, also
    /// acquiring and presenting the image); Swap: OpenGL's SwapBuffers. Vertices and Commands are the draw data's totals.</summary>
    public static FrameTimings Timings { get; } = new();

    /// <summary>What the OpenGL 2.1 renderer holds on the GPU (F-145): its textures and their bytes, the vertex and index buffer storage
    /// the last frame drew from, and how many GPU allocations have failed. Zeros on another renderer. Any thread.</summary>
    public static (int Textures, long TextureBytes, long BufferBytes, long OutOfMemory) GpuHeld => OpenGl2Backend.Held;

    /// <summary>Raised on the rendering thread when the OpenGL 2.1 renderer found the GPU out of memory: what it was making and its bytes.
    /// The texture is made again on a later frame, a list without a buffer isn't drawn that frame. A handler must not touch ImGui.</summary>
    public static event Action<string, long>? GpuOutOfMemory
    {
        add => OpenGl2Backend.OutOfMemory += value;
        remove => OpenGl2Backend.OutOfMemory -= value;
    }

    /// <summary>Whether the window draws on a render thread of its own (GL 2.1, L-149); BED_RENDER_THREAD=0 turns it off.</summary>
    public static bool RenderThread { get; private set; }

    /// <summary>Seconds the window's loop slept because the app had nothing to draw, since it opened.</summary>
    public static double IdleSeconds => pacer?.IdleSeconds ?? 0;

    private static FramePacer? pacer;

    /// <summary>Frames not drawn because they were the same as the one on the screen (<see cref="StillFrames"/>), since the window opened.</summary>
    public static long StillFramesSkipped => stillFrames?.Skipped ?? 0;

    private static StillFrames? stillFrames;

    // How long a skipped frame waits on the window's events, in place of the swap's vsync wait.
    private const double StillFrameWait = 1.0 / 60;

    private static double Now => System.Diagnostics.Stopwatch.GetElapsedTime(0).TotalSeconds;

    // Still frames are skipped only where the app asks (SkipStillFrames): elsewhere every frame is drawn, as always. The window
    // system's own reasons to draw (exposed, refocused, restored, shown) draw the next frame whatever it holds.
    private static StillFrames? StillFor(bool on, GlfwWindow window)
    {
        stillFrames = on ? new StillFrames() : null;
        if (stillFrames is { } still)
        {
            window.OnRefresh += _ => still.Invalidate();
            window.OnFocus += (_, _) => still.Invalidate();
            window.OnIconify += (_, _) => still.Invalidate();
        }
        return stillFrames;
    }

    private static FramePacer Pacer(EditorAppOptions options, GlfwWindow window) => pacer = new FramePacer(options.IdleWait,
        options.FrameRate?.Invoke() ?? (SoftwareRenderer ? options.SoftwareFrameRate : 0), () => System.Diagnostics.Stopwatch.GetElapsedTime(0).TotalSeconds,
        Glfw.WaitEventsTimeout, Glfw.PollEvents, options.IdleWait is null ? null : RealInput.On(window));

    /// <summary>Counts the window's events that should wake an idle wait: keys pressed and let go (never a key's repeat or an unknown
    /// key), the mouse, scrolling, a resize, focus, refresh, iconify and drops. Text (char) events come with their key's press.
    /// INVENTED.</summary>
    internal static class RealInput
    {
        private static long count;
        private static GlfwWindow? hooked;

        internal static long Count => Interlocked.Read(ref count);

        /// <summary>Whether a key event is real input: a press or release of a known key.</summary>
        internal static bool Counts(GlfwKey key, GlfwKeyAction action) => key != GlfwKey.Unknown && action != GlfwKeyAction.Repeat;

        internal static Func<long> On(GlfwWindow window)
        {
            if (!ReferenceEquals(hooked, window))
            {
                hooked = window;
                window.OnKey += (_, key, _, action, _) => { if (Counts(key, action)) Interlocked.Increment(ref count); };
                window.OnMouseButton += (_, _, _, _) => Interlocked.Increment(ref count);
                window.OnCursorPos += (_, _) => Interlocked.Increment(ref count);
                window.OnCursorEnter += (_, _) => Interlocked.Increment(ref count);
                window.OnScroll += (_, _) => Interlocked.Increment(ref count);
                window.OnSize += (_, _) => Interlocked.Increment(ref count);
                window.OnFramebufferSize += (_, _) => Interlocked.Increment(ref count);
                window.OnFocus += (_, _) => Interlocked.Increment(ref count);
                window.OnRefresh += _ => Interlocked.Increment(ref count);
                window.OnIconify += (_, _) => Interlocked.Increment(ref count);
                window.OnMaximize += (_, _) => Interlocked.Increment(ref count);
                window.OnContentScale += (_, _) => Interlocked.Increment(ref count);
                window.OnClose += _ => Interlocked.Increment(ref count);
                window.OnDrop += (_, _, _) => Interlocked.Increment(ref count);
            }
            return () => Count;
        }
    }
    /// <summary>Why OpenGL 4.1 core wasn't used, when the window fell back to 2.1; null otherwise.</summary>
    public static string? OpenGlCoreFailure { get; private set; }

    /// <summary>With OpenGL 2.1: the driver's version and which extensions the renderer uses, for the log; null otherwise.</summary>
    public static string? OpenGlDetails { get; private set; }

    /// <summary>The swap interval: 1 (wait for the screen's refresh), or on the GL 2.1 path what BED_SWAP_INTERVAL says, 0 to 4 (
    /// L-197: on the Pi every swap sometimes took about 980 ms, as if each refresh wait timed out after a second; with 0 the app's own
    /// frame cap paces the frames).</summary>
    internal static int SwapIntervalFor(bool gl21, string? setting) =>
        gl21 && int.TryParse(setting, out var interval) && interval is >= 0 and <= 4 ? interval : 1;

    /// <summary>Why Vulkan wasn't used, when it was there but wouldn't start; null otherwise.</summary>
    public static string? VulkanFailure { get; private set; }

    /// <summary>Whether this PC has a Vulkan loader at all. Without one, the window draws with OpenGL.</summary>
    public static bool VulkanPresent()
    {
        var name = OperatingSystem.IsWindows() ? "vulkan-1.dll" : OperatingSystem.IsMacOS() ? "libvulkan.1.dylib" : "libvulkan.so.1";
        if (!NativeLibrary.TryLoad(name, typeof(EditorApp).Assembly, DllImportSearchPath.System32 | DllImportSearchPath.SafeDirectories, out var handle)) return false;
        NativeLibrary.Free(handle);
        return true;
    }

    private static void DeliverDrops(WindowDropQueue queue, Action<WindowDrop, UiSnapshot>? receive)
    {
        while (queue.TryTakeDrop(out var drop)) receive?.Invoke(drop!, Ui.Snapshot());
    }

    // Called only after the host window/backends exist; never on headless hosts.
    private static unsafe WindowsFileDialogs? CreateDialogs(GlfwWindow window) =>
        OperatingSystem.IsWindows() ? new WindowsFileDialogs((nint)window.GetWin32Window()) : null;

    // GLFW's visibility hint is read at creation. AccessKit's subclass constructor must run before first show/focus.
    private static GlfwWindow CreateHostWindow(EditorAppOptions options)
    {
        var hidden = OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64;
        if (hidden) Glfw.WindowHint(GlfwWindowHint.Visible, 0);
        try
        {
            var size = new int2(options.Width, options.Height);
            var area = default(int2);
            var origin = default(int2);
            if (options.FitStartupWorkArea)
            {
                var monitor = Glfw.PrimaryMonitor;
                if (!monitor.Equals(GlfwMonitor.Null)) monitor.GetMonitorWorkArea(out origin, out area);
                if (area.X > 0 && area.Y > 0)
                    size = new int2(Math.Max(1, (int)(area.X * .84f)), Math.Max(1, (int)(area.Y * .84f)));
            }
            var window = Glfw.CreateWindow(new GlfwWindow.CreateInfo { Title = options.Title, Size = size });
            if (!window.IsNull() && area.X > 0 && area.Y > 0)
            {
                window.GetWindowFrameSize(out var left, out var top, out var right, out var bottom);
                window.Size = size = new int2(Math.Min(size.X, Math.Max(1, area.X - left - right)),
                    Math.Min(size.Y, Math.Max(1, area.Y - top - bottom)));
                window.Position = origin + new int2(left + (area.X - size.X - left - right) / 2,
                    top + (area.Y - size.Y - top - bottom) / 2);
            }
            if (options.DropEchoedClicks && !window.IsNull()) EchoedClicks.Install(window);
            return window;
        }
        finally { if (hidden) Glfw.WindowHint(GlfwWindowHint.Visible, 1); }
    }

    /// <summary>Sits in front of the window's own mouse-button callback and drops a press that follows the same button's release by
    /// under <see cref="Gap"/>, with the release that ends it (<see cref="EditorAppOptions.DropEchoedClicks"/>). INVENTED.</summary>
    private static unsafe class EchoedClicks
    {
        internal static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(45);
        private static GlfwMouseButtonUnmanagedCallback? next, filter;   // kept alive for as long as the window
        private static readonly long[] releasedAt = new long[8];
        private static readonly bool[] dropping = new bool[8];

        internal static void Install(GlfwWindow window)
        {
            filter = OnButton;
            next = Glfw.PInvoke.SetMouseButtonCallback(window, filter);
        }

        private static void OnButton(GlfwWindowHandle* window, int button, int action, int mods)
        {
            var b = button is >= 0 and < 8 ? button : -1;
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (b >= 0)
            {
                if (action == (int)GlfwButtonAction.Press && releasedAt[b] != 0 && System.Diagnostics.Stopwatch.GetElapsedTime(releasedAt[b], now) < Gap)
                { dropping[b] = true; return; }
                if (action == (int)GlfwButtonAction.Release)
                {
                    if (dropping[b]) { dropping[b] = false; return; }
                    releasedAt[b] = now;
                }
            }
            next?.Invoke(window, button, action, mods);
        }
    }

    /// <summary>Why screen-reader support didn't start, for a window that opened without it; null otherwise.</summary>
    public static string? AccessibilityFailure { get; private set; }

    private static bool accessibilityOptional, accessibilityStopped;

    private static AccessKitWindowBridge? AttachAccessibility(GlfwWindow window, EditorAppOptions options)
    {
        (accessibilityOptional, accessibilityStopped) = (options.AccessibilityOptional, false);
        if (options.WithoutAccessibility) { AccessibilityFailure = "turned off for this window"; return null; }
        try { return AttachAccessibility(window, options.Title); }
        catch (Exception e) when (options.AccessibilityOptional && e is not OutOfMemoryException)
        {
            AccessibilityFailure = (e.InnerException ?? e).Message;
            return null;
        }
    }

    private static unsafe AccessKitWindowBridge? AttachAccessibility(GlfwWindow window, string title)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64) return null;
        if (window.Visible) throw new InvalidOperationException("Screen-reader support must attach before the editor window is first shown.");
        try { return AccessKitWindowBridge.Attach((nint)window.GetWin32Window(), title); }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new InvalidOperationException("BED screen-reader support could not load the packaged Windows x64 accesskit.dll. Repair the BED folder and check the Visual C++ x64 prerequisite.", error);
        }
    }

    private static void PublishAccessibility(AccessKitWindowBridge? accessibility, ImGuiIOPtr io, string title)
    {
        if (accessibility is null || accessibilityStopped) return;
        var viewport = ImGui.GetMainViewport();
        try
        {
            accessibility.Publish(Bed.Editor.ImGui.Ui.Snapshot(0), title,
                new UiBounds(viewport.Pos.X, viewport.Pos.Y, viewport.Size.X, viewport.Size.Y),
                io.DisplayFramebufferScale.X, io.DisplayFramebufferScale.Y);
        }
        catch (Exception e) when (accessibilityOptional && e is not OutOfMemoryException)
        {
            // A game's window plays on without the screen reader once it fails (Proton), rather than stopping mid-game.
            (accessibilityStopped, AccessibilityFailure) = (true, e.Message);
        }
    }

    private static void RenderSecondaryWindows(AccessKitPlatformWindows? accessibility, bool openGl, GlfwWindow window)
    {
        if (!ImGui.GetIO().ConfigFlags.HasFlag(ImGuiConfigFlags.ViewportsEnable)) return;
        try
        {
            EditorFrame.RenderSecondary(accessibility);
        }
        finally
        {
            // GLFW's secondary rendering selects shared contexts; the next main frame and swap use this one.
            if (openGl) Glfw.PInvoke.MakeContextCurrent(window);
        }
    }

    // An entry point of the current OpenGL context, by name; 0 when the driver doesn't have it.
    private static unsafe nint GlProc(string name)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* b = bytes) return (nint)Glfw.PInvoke.GetProcAddress(b);
    }

    private static GlGetProcAddressFunc? glLoader;   // kept rooted: GLAD keeps the pointer (BRUTAL T35)

    // The same editor frame drawn with OpenGL 4.1 core, BRUTAL's run-verified recipe 7.21 (GLFW, GLAD, its OpenGlBackend).
    private static unsafe void RunOpenGl(EditorAppOptions options, Action<ImGuiIOPtr> configure, Action draw, Action<IFileDialogs?>? fileDialogs, Func<bool, bool>? close, Func<string>? title, Action<WindowDrop, UiSnapshot>? drop)
    {
        if (!Glfw.Init()) throw new InvalidOperationException("Couldn't start GLFW (no display?).");
        try
        {
            Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_OPENGL_API);
            // OpenGL 4.1 core first, for BRUTAL's backend (BRUTAL T22). Where there's none (a Raspberry Pi 3's VC4 has 2.1 and no core
            // profile, 2026-12-06), or BED_OPENGL=2.1 asks for it, a 2.1 compatibility context and BED's own OpenGl2Backend.
            var gl21 = options.OpenGl21 || RendererChoice.ForcesOpenGl21(Environment.GetEnvironmentVariable(RendererChoice.ForceVariable));
            GlfwWindow? core = null;
            if (!gl21)
            {
                Glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 4);
                Glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 1);
                Glfw.WindowHint(GlfwWindowHint.OpenGlProfile, Glfw.Constants.GLFW_OPENGL_CORE_PROFILE);
                try { core = CreateHostWindow(options); }
                catch (Exception e) when (e is not OutOfMemoryException) { OpenGlCoreFailure = e.Message; core = null; }
                if (core is null || core.IsNull()) { gl21 = true; OpenGlCoreFailure ??= "no OpenGL 4.1 core context"; }
            }
            if (gl21)
            {
                Glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 2);
                Glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 1);
                Glfw.WindowHint(GlfwWindowHint.OpenGlProfile, Glfw.Constants.GLFW_OPENGL_ANY_PROFILE);
            }
            var window = gl21 ? CreateHostWindow(options) : core!;
            if (window.IsNull()) throw new InvalidOperationException("This PC has neither Vulkan nor OpenGL 2.1, so there's nothing to draw with. Updating the graphics driver usually adds one.");
            Renderer = gl21 ? "OpenGL 2.1" : "OpenGL";
            try
            {
                using var accessibility = AttachAccessibility(window, options);
                using var themeNotifications = WindowsThemeNotifications.Attach(window);
                Glfw.PInvoke.MakeContextCurrent(window);
                var swapInterval = SwapIntervalFor(gl21, Environment.GetEnvironmentVariable("BED_SWAP_INTERVAL"));
                Glfw.PInvoke.SwapInterval(swapInterval);
                glLoader = name => Glfw.PInvoke.GetProcAddress(name);
                // GLAD (generated for 4.6 core) on a 2.1 context loads what 2.1 has, for anyone else's GL calls; BED's 2.1 renderer
                // loads its own entry points, so a refusal there isn't fatal.
                if (!Glad.Initialize(glLoader) && !gl21) throw new InvalidOperationException("OpenGL wouldn't load (GLAD).");
                var context = ImGui.CreateContext();
                try
                {
                    var io = ImGui.GetIO();
                    io.IniFilename = default;
                    io.LogFilename = default;
                    Bed.Editor.ImGui.EditorStyle.Apply();
                    EditorFonts.Load(io.Fonts);   // Windows' interface font, or ImGui's built-in one
                    using var platform = new GlfwBackend(window, GlfwBackend.ClientApi.OpenGL);
                    var renderer = gl21 ? null : new OpenGlBackend();
                    var renderer21 = gl21 ? new OpenGl2Backend(GlProc) : null;
                    if (renderer21 is not null)
                    {
                        GraphicsCard = renderer21.Device;
                        OpenGlDetails = $"OpenGL {renderer21.Version}; vertex arrays {(renderer21.HasVertexArrays ? "yes" : "no")}, base vertex {(renderer21.HasBaseVertex ? "yes" : "no")}, largest texture {renderer21.MaxTextureSize}, swap interval {swapInterval}";
                    }
                    using var drops = new WindowDropQueue();
                    if (drop is not null) window.OnDrop += drops.Callback;
                    WindowsFileDialogs? dialogs = null;
                    AccessKitPlatformWindows? secondary = null;
                    GlRenderThread? drawing = null;
                    var copy = new FrameCopy();
                    try
                    {
                        // On GL 2.1 (the Pi 3) the drawing and the swap run on a thread of their own, beside the next frame's work (L-149).
                        if (renderer21 is not null && GlRenderThread.Wanted(options.PopOutWindows, Environment.GetEnvironmentVariable(GlRenderThread.Variable)))
                            drawing = new GlRenderThread(window);
                        RenderThread = drawing is not null;
                        var windowTitle = new WindowTitle(options.Title);
                        configure(io);
                        if (options.PopOutWindows) io.ConfigFlags |= ImGuiConfigFlags.ViewportsEnable;
                        var layout = new EditorLayoutStore(options.LayoutPath);
                        layout.LoadCurrent();
                        if (accessibility is not null) secondary = new AccessKitPlatformWindows(options.Title);
                        var dpi = new DpiScale {TextScaleReader=WindowsTextScale.Read};
                        if (fileDialogs is not null) { dialogs = CreateDialogs(window); fileDialogs(dialogs); }
                        var currentTitle = options.Title;
                        var framebuffer = window.FramebufferSize;
                        var still = StillFor(options.SkipStillFrames is not null, window);
                        var drew = true;
                        var frame = new EditorFrame(draw,
                            () => { currentTitle = title?.Invoke() ?? options.Title; if (title is not null) windowTitle.Update(currentTitle, value => window.Title = value); },
                            () => PublishAccessibility(accessibility, io, currentTitle),
                            () => { if (io.WantSaveIniSettings) { layout.SaveCurrent(); io.WantSaveIniSettings = false; } },
                            () => {
                                // A frame the same as the one on the screen isn't drawn or swapped (StillFrames).
                                drew = still?.ShouldDraw(ImGui.GetDrawData(), framebuffer, Now, options.SkipStillFrames!()) ?? true;
                                if (!drew) return;
                                if (drawing is not null)
                                {
                                    var data = ImGui.GetDrawData();
                                    // ImGui's textures are the main thread's: they're brought up to date with this thread waiting.
                                    drawing.WaitIdle();
                                    if (OpenGl2Backend.TexturesWaiting(data) || renderer21!.DeletesWaiting) drawing.Invoke(() => renderer21!.UpdateTextures(data));
                                    copy.Capture(data);
                                    Timings.Count(copy.Drawn);
                                    var size = framebuffer;
                                    drawing.Post(() =>
                                    {
                                        using (Timings.RenderOnly())
                                        {
                                            renderer21!.Clear(size.X, size.Y, 0.12f, 0.13f, 0.16f);
                                            renderer21.RenderCopy(copy);
                                            // One frame in 60 waits for the chip, for its own time (L-219), here on the thread that drew it.
                                            if (Timings.SampleGpuNow())
                                            {
                                                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                                                renderer21.Finish();
                                                Timings.GpuSampled(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                                            }
                                        }
                                        using (Timings.Swap()) Glfw.PInvoke.SwapBuffers(window);
                                    });
                                    return;
                                }
                                using var timed = Timings.Render();
                                if (renderer21 is not null)
                                {
                                    renderer21.Clear(framebuffer.X, framebuffer.Y, 0.12f, 0.13f, 0.16f);
                                    renderer21.RenderDrawData(ImGui.GetDrawData());
                                    if (Timings.SampleGpuNow())
                                    {
                                        var started = System.Diagnostics.Stopwatch.GetTimestamp();
                                        renderer21.Finish();
                                        Timings.GpuSampled(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                                    }
                                    return;
                                }
                                OpenGl.Native.glViewport(0, 0, framebuffer.X, framebuffer.Y);
                                OpenGl.Native.glClearColor(0.12f, 0.13f, 0.16f, 1f);
                                OpenGl.Native.glClear(OpenGl.GL_COLOR_BUFFER_BIT);
                                renderer!.RenderDrawData(ImGui.GetDrawData());
                            },
                            () => RenderSecondaryWindows(secondary, true, window));
                        ProblemReportHost.Capture=WindowsReportPicture.Capture;
                        window.Visible = true;
                        var pace = Pacer(options, window);
                        while (true)
                        {
                            pace.BeforeEvents();   // polls, or sleeps while the app has nothing to draw
                            DeliverDrops(drops, drop);
                            if (ShellClose.Decide(window.ShouldClose, () => window.ShouldClose = false, close)) { layout.SaveCurrent(); break; }
                            framebuffer = window.FramebufferSize;
                            if (framebuffer.X <= 0 || framebuffer.Y <= 0) { Glfw.WaitEvents(); continue; }   // minimised
                            // Use the vertical content scale for text and uniform logical dimensions.
                            accessibility?.DrainRequests();
                            secondary?.DrainRequests();
                            dpi.Apply(window.ContentScale.Y);
                            renderer?.NewFrame();
                            platform.NewFrame();
                            frame.Run();
                            // Not swapped, the vsync wait doesn't come either: wait out a frame's time on the events instead.
                            if (drew && drawing is null) using (Timings.Swap()) Glfw.PInvoke.SwapBuffers(window);
                            else if (!drew) Glfw.WaitEventsTimeout(StillFrameWait);
                        }
                    }
                    finally
                    {
                        try { drawing?.Dispose(); if (drop is not null) window.OnDrop -= drops.Callback; fileDialogs?.Invoke(null); }
                        finally
                        {
                            try { dialogs?.Dispose(); }
                            finally
                            {
                                try { secondary?.Dispose(); }
                                finally
                                {
                                    // Secondary destruction may have selected another GL context.
                                    Glfw.PInvoke.MakeContextCurrent(window);
                                    renderer?.Dispose();
                                    renderer21?.Dispose();
                                }
                            }
                        }
                    }
                }
                finally { ProblemReportHost.Capture=null;
                    ImGui.DestroyContext(context); }
            }
            finally { window.Dispose(); }
        }
        finally { Glfw.Terminate(); }
    }

    // ImGui's context and backends live inside the renderer's lifetime and are freed before it.
    private static void Loop(GlfwWindow window, WindowRenderer renderer, Action<ImGuiIOPtr> configure, Action draw, Action<IFileDialogs?>? fileDialogs, Func<bool, bool>? close, Func<string>? title, string initialTitle, AccessKitWindowBridge? accessibility, Action<WindowDrop, UiSnapshot>? drop, string? layoutPath, bool popOutWindows, FramePacer pace, Func<bool>? skipStill)
    {
        using var themeNotifications = WindowsThemeNotifications.Attach(window);
        var context = ImGui.CreateContext();
        try
        {
            var io = ImGui.GetIO();
            io.IniFilename = default;   // no imgui.ini written wherever the program runs
            io.LogFilename = default;
            Bed.Editor.ImGui.EditorStyle.Apply();
            EditorFonts.Load(io.Fonts);   // Windows' interface font, or ImGui's built-in one
            using var platform = new GlfwBackend(window, GlfwBackend.ClientApi.Vulkan);
            using var vulkan = renderer.CreateImGuiRenderer();
            using var drops = new WindowDropQueue();
            if (drop is not null) window.OnDrop += drops.Callback;
            WindowsFileDialogs? dialogs = null;
            AccessKitPlatformWindows? secondary = null;
            ScenePresentation? scenePresentation = null;
            try
            {
                var windowTitle = new WindowTitle(initialTitle);
                scenePresentation = ScenePresentation.BindMaterials((view,request,current,catalog) =>
                {
                    var target=renderer.SceneOwner.Target(view,request,current,catalog);
                    return target.TryTexture(request,out var texture)
                        ? new SceneImage(request,texture,()=>target.TryTexture(request,out _)){Status=target.MaterialStatus} : null;
                },renderer.SceneOwner.RetainViews).WithSprites((view,catalog,selection,filter)=>
                {
                    var image=renderer.SceneOwner.Sprite(view,catalog,selection,filter);
                    return new SpriteImage(selection,filter,image.Resource.Texture,()=>renderer.SceneOwner.SpriteCurrent(image,filter));
                });
                configure(io);
                if (popOutWindows) io.ConfigFlags |= ImGuiConfigFlags.ViewportsEnable;
                var layout = new EditorLayoutStore(layoutPath);
                layout.LoadCurrent();
                if (accessibility is not null) secondary = new AccessKitPlatformWindows(initialTitle);
                var dpi = new DpiScale {TextScaleReader=WindowsTextScale.Read};
                if (fileDialogs is not null) { dialogs = CreateDialogs(window); fileDialogs(dialogs); }
                var currentTitle = initialTitle;
                var still = StillFor(skipStill is not null, window);
                var drew = true;
                var frame = new EditorFrame(draw,
                    () => { scenePresentation.CompleteFrame(); currentTitle = title?.Invoke() ?? initialTitle; if (title is not null) windowTitle.Update(currentTitle, value => window.Title = value); },
                    () => PublishAccessibility(accessibility, io, currentTitle),
                    () => { if (io.WantSaveIniSettings) { layout.SaveCurrent(); io.WantSaveIniSettings = false; } },
                    () =>
                    {
                        // A frame the same as the one on the screen isn't acquired, drawn or presented (StillFrames).
                        drew = still?.ShouldDraw(ImGui.GetDrawData(), window.FramebufferSize, Now, skipStill!()) ?? true;
                        if (drew) { using var timed = Timings.Render(); renderer.Draw(cb => vulkan.RenderDrawData(ImGui.GetDrawData(), cb)); }
                    },
                    () => RenderSecondaryWindows(secondary, false, window));
                ProblemReportHost.Capture=WindowsReportPicture.Capture;
                window.Visible = true;
                while (true)
                {
                    pace.BeforeEvents();   // polls, or sleeps while the app has nothing to draw
                    DeliverDrops(drops, drop);
                    if (ShellClose.Decide(window.ShouldClose, () => window.ShouldClose = false, close)) { layout.SaveCurrent(); break; }
                    if (renderer.Minimised)
                    {
                        Glfw.WaitEvents();   // nothing to draw into: sleep until something happens
                        continue;
                    }
                    accessibility?.DrainRequests();
                    secondary?.DrainRequests();
                    dpi.Apply(window.ContentScale.Y);
                    // Retire the slot's previous GPU work before UI collection can request its textures.
                    if (renderer.PrepareSceneFrame() is null) continue;
                    scenePresentation.BeginFrame();
                    platform.NewFrame();
                    vulkan.NewFrame();
                    frame.Run();
                    if (!drew) Glfw.WaitEventsTimeout(StillFrameWait);   // no present, so no vsync wait: a frame's time on the events
                }
            }
            finally
            {
                try { if (drop is not null) window.OnDrop -= drops.Callback; fileDialogs?.Invoke(null); }
                finally
                {
                    try { dialogs?.Dispose(); }
                    finally
                    {
                        // Waits for the GPU, then frees scene descriptors while the ImGui backend still exists.
                        try { scenePresentation?.Dispose(); }
                        finally
                        {
                            try { renderer.ShutdownScenes(); }
                            finally { secondary?.Dispose(); }
                        }
                    }
                }
            }
        }
        finally
        {
            ProblemReportHost.Capture=null;
            ImGui.DestroyContext(context);
        }
    }
}
