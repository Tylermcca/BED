namespace Bed.Editor.App;

/// <summary>
/// How the window's loop waits between frames (a game on a Raspberry Pi, 2026-12-06: drawing a still page sixty times a second in software
/// took 375% of its CPU). Each pass of the loop calls <see cref="BeforeEvents"/> in place of polling: it polls, as before, unless the app
/// says it has nothing to draw (<see cref="EditorAppOptions.IdleWait"/>), then it sleeps in the OS's event wait for as long as the app
/// allows, and any input, a resize or the timer wakes it. A frame cap (software drawing, <see cref="EditorAppOptions.SoftwareFrameRate"/>)
/// also waits out the rest of the frame's time, in the same event wait. With neither, it polls exactly as the loops always did.
/// After a wake that came early (input, most likely) a few frames are drawn before it may sleep again, so a press, its release and the
/// hover that follows all reach the page. The clock and the waits are passed in, so tests drive it without a window. INVENTED.
/// Only real input counts as a wake (PERF-1, the TV Pi: a mouse's keyboard part repeating a key 25 times a second drew the idle
/// front page at 26 fps): with an input count, a wake that brought none (a key's repeat, an unknown key) sleeps out the rest of the wait.
/// </summary>
internal sealed class FramePacer
{
    /// <summary>Frames drawn after an early wake before the loop may sleep again.</summary>
    internal const int AwakeFrames = 3;

    private readonly Func<double>? idleWait;
    private readonly double frameSeconds;
    private readonly Func<double> clock;
    private readonly Action<double> waitEvents;
    private readonly Action pollEvents;
    private readonly Func<long>? input;
    private double lastFrame = double.NegativeInfinity;
    private int awake = AwakeFrames;

    /// <param name="idleWait">The app's answer, read before each frame: how many seconds it may sleep (0 or less: draw now). Null never sleeps.</param>
    /// <param name="frameRate">The most frames a second (0: no cap).</param>
    /// <param name="clock">Seconds, rising.</param>
    /// <param name="waitEvents">Waits for an event or the timeout in seconds (glfwWaitEventsTimeout), then handles what came.</param>
    /// <param name="pollEvents">Handles what came, without waiting (glfwPollEvents).</param>
    /// <param name="input">Real input and window changes so far (<see cref="EditorApp.RealInput"/>); null: every early wake counts.</param>
    internal FramePacer(Func<double>? idleWait, int frameRate, Func<double> clock, Action<double> waitEvents, Action pollEvents, Func<long>? input = null)
    {
        this.input = input;
        this.idleWait = idleWait;
        frameSeconds = frameRate > 0 ? 1.0 / frameRate : 0;
        this.clock = clock;
        this.waitEvents = waitEvents;
        this.pollEvents = pollEvents;
    }

    /// <summary>Times the loop slept because the app had nothing to draw.</summary>
    internal long IdleSleeps { get; private set; }

    /// <summary>Seconds slept because the app had nothing to draw.</summary>
    internal double IdleSeconds { get; private set; }

    /// <summary>Early wakes that brought no real input, slept through.</summary>
    internal long IgnoredWakes { get; private set; }

    /// <summary>Waits as the app and the cap allow, then takes the window's events. The frame after it is drawn.</summary>
    internal void BeforeEvents()
    {
        var now = clock();
        var sleep = awake >= AwakeFrames && idleWait?.Invoke() is { } allowed && allowed > 0 ? allowed : 0;
        if (sleep > 0)
        {
            var seen = input?.Invoke();
            waitEvents(sleep);
            var slept = clock() - now;
            // Woken early with nothing the app reads: sleep out the rest (each repeat wakes the wait again; the timeout still ends it).
            while (input is not null && slept < sleep * 0.9 && input() == seen)
            {
                IgnoredWakes++;
                waitEvents(sleep - slept);
                slept = clock() - now;
            }
            IdleSleeps++;
            IdleSeconds += slept;
            // Woken well before the timeout: an event, most likely input. Draw a few frames before sleeping again.
            awake = slept < sleep * 0.9 ? 0 : AwakeFrames;
            now = clock();
        }
        else if (frameSeconds > 0 && now - lastFrame < frameSeconds)
        {
            waitEvents(frameSeconds - (now - lastFrame));
            now = clock();
        }
        else pollEvents();
        if (awake < AwakeFrames) awake++;
        lastFrame = now;
    }
}
