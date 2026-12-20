using Bed.Editor.App;
using Xunit;
namespace Bed.Tests;

/// <summary>The window's loop sleeping while the app has nothing to draw (FramePacer, a Raspberry Pi, 2026-12-06), on a fake clock: it polls
/// as before unless told it may sleep, sleeps in the event wait for as long as it's allowed, wakes on input and then stays awake for a
/// few frames, and caps software drawing at its frame rate.</summary>
public sealed class FramePacerTests
{
    private sealed class World
    {
        public double Now;
        public double? InputAt;   // when the next input arrives during a wait
        public readonly List<string> Calls = [];
        public void Wait(double timeout)
        {
            Calls.Add($"wait {timeout:0.###}");
            if (InputAt is { } at && at < Now + timeout) { Now = Math.Max(Now, at); InputAt = null; }
            else Now += timeout;
        }
        public void Poll() => Calls.Add("poll");
    }

    [Fact]
    public void Without_an_idle_hook_or_a_cap_it_polls_every_frame_as_always()
    {
        var w = new World();
        var pace = new FramePacer(null, 0, () => w.Now, w.Wait, w.Poll);
        for (var i = 0; i < 5; i++) { pace.BeforeEvents(); w.Now += 1 / 60.0; }
        Assert.All(w.Calls, c => Assert.Equal("poll", c));
        Assert.Equal(0, pace.IdleSleeps);
    }

    [Fact]
    public void A_busy_app_is_polled_and_a_still_one_sleeps_until_its_timeout()
    {
        var w = new World();
        var still = false;
        var pace = new FramePacer(() => still ? 0.25 : 0, 0, () => w.Now, w.Wait, w.Poll);
        pace.BeforeEvents();
        Assert.Equal("poll", w.Calls[^1]);
        still = true;
        pace.BeforeEvents();
        Assert.Equal("wait 0.25", w.Calls[^1]);
        Assert.Equal(0.25, w.Now, 6);
        Assert.Equal(1, pace.IdleSleeps);
        pace.BeforeEvents();   // a wait that ran to its timeout: it may sleep again at once
        Assert.Equal("wait 0.25", w.Calls[^1]);
        Assert.Equal(0.5, pace.IdleSeconds, 6);
    }

    [Fact]
    public void Input_wakes_the_idle_wait_and_the_next_frames_are_drawn_awake()
    {
        var w = new World();
        var pace = new FramePacer(() => 0.25, 0, () => w.Now, w.Wait, w.Poll);
        w.InputAt = 0.05;   // a key pressed 50 ms into the sleep
        pace.BeforeEvents();
        Assert.Equal("wait 0.25", w.Calls[^1]);
        Assert.Equal(0.05, w.Now, 6);   // woken by the input, not the timeout
        // A press, its release and the hover after it: the next frames poll before it may sleep again.
        for (var i = 1; i < FramePacer.AwakeFrames; i++) { pace.BeforeEvents(); Assert.Equal("poll", w.Calls[^1]); }
        pace.BeforeEvents();
        Assert.Equal("wait 0.25", w.Calls[^1]);
    }

    [Fact]
    public void Software_drawing_is_capped_at_its_frame_rate_and_the_idle_sleep_still_wins()
    {
        var w = new World();
        var still = false;
        var pace = new FramePacer(() => still ? 0.25 : 0, 30, () => w.Now, w.Wait, w.Poll);
        pace.BeforeEvents();               // the first frame: nothing to wait out
        Assert.Equal("poll", w.Calls[^1]);
        w.Now += 0.010;                    // drawing took 10 ms
        pace.BeforeEvents();
        Assert.Equal("wait 0.023", w.Calls[^1]);   // the rest of the 1/30 s
        Assert.Equal(1 / 30.0, w.Now, 6);
        w.Now += 0.040;                    // a slow frame: nothing left to wait
        pace.BeforeEvents();
        Assert.Equal("poll", w.Calls[^1]);
        still = true;
        pace.BeforeEvents();
        Assert.Equal("wait 0.25", w.Calls[^1]);
    }

    // Wakes during a wait at these times; each either carries real input (counted) or not (a key's repeat).
    private sealed class Noisy
    {
        public double Now;
        public long Input;
        public readonly Queue<(double At, bool Real)> Wakes = new();
        public int Waits;
        public void Wait(double timeout)
        {
            Waits++;
            if (Wakes.TryPeek(out var w) && w.At < Now + timeout) { Wakes.Dequeue(); Now = Math.Max(Now, w.At); if (w.Real) Input++; }
            else Now += timeout;
        }
    }

    [Fact]
    public void A_keys_repeat_wakes_the_wait_but_is_slept_through()
    {
        var w = new Noisy();
        var pace = new FramePacer(() => 0.25, 0, () => w.Now, w.Wait, () => { }, () => w.Input);
        for (var i = 1; i <= 5; i++) w.Wakes.Enqueue((i * 0.04, false));   // 25 a second, as the TV Pi's mouse repeated its key
        pace.BeforeEvents();
        Assert.Equal(0.25, w.Now, 6);   // slept to the timeout
        Assert.Equal(5, pace.IgnoredWakes);
        pace.BeforeEvents();            // and may sleep again at once: no frames drawn awake
        Assert.Equal(0.5, w.Now, 6);
        Assert.Equal(2, pace.IdleSleeps);
    }

    [Fact]
    public void Real_input_among_repeats_still_wakes_the_wait()
    {
        var w = new Noisy();
        var allowed = 0;
        var pace = new FramePacer(() => { allowed++; return 0.25; }, 0, () => w.Now, w.Wait, () => { }, () => w.Input);
        w.Wakes.Enqueue((0.04, false));
        w.Wakes.Enqueue((0.08, true));   // a real press
        pace.BeforeEvents();
        Assert.Equal(0.08, w.Now, 6);
        Assert.Equal(1, pace.IgnoredWakes);
        var asked = allowed;
        pace.BeforeEvents();             // awake: drawn without asking to sleep
        Assert.Equal(asked, allowed);
    }

    [Fact]
    public void Only_a_known_keys_press_or_release_is_real_input()
    {
        Assert.True(EditorApp.RealInput.Counts(Brutal.GlfwApi.GlfwKey.A, Brutal.GlfwApi.GlfwKeyAction.Press));
        Assert.True(EditorApp.RealInput.Counts(Brutal.GlfwApi.GlfwKey.A, Brutal.GlfwApi.GlfwKeyAction.Release));
        Assert.False(EditorApp.RealInput.Counts(Brutal.GlfwApi.GlfwKey.A, Brutal.GlfwApi.GlfwKeyAction.Repeat));
        Assert.False(EditorApp.RealInput.Counts(Brutal.GlfwApi.GlfwKey.Unknown, Brutal.GlfwApi.GlfwKeyAction.Press));
    }
}
