using Bed.Editor.App;
using Brutal.Numerics;
using Xunit;

namespace Bed.Tests;

// A frame the same as the one on the screen isn't drawn or presented; anything that could leave the screen blank or stale draws (L-137).
public sealed class StillFramesTests
{
    private static readonly StillFrames.Key A = new(11, 400, 600, 3), B = new(12, 400, 600, 3);
    private static readonly int2 Size = new(1920, 1080);

    [Fact]
    public void The_first_frame_draws_and_an_unchanged_one_after_it_does_not()
    {
        var still = new StillFrames();
        Assert.True(still.Decide(A, false, Size, 0));
        Assert.False(still.Decide(A, false, Size, 0.25));
        Assert.False(still.Decide(A, false, Size, 0.5));
        Assert.Equal(2, still.Skipped);
    }

    [Fact]
    public void A_changed_frame_draws()
    {
        var still = new StillFrames();
        still.Decide(A, false, Size, 0);
        Assert.True(still.Decide(B, false, Size, 0.1));
        Assert.True(still.Decide(A with { Vertices = 401 }, false, Size, 0.2));   // same hash, other counts
    }

    [Fact]
    public void A_resize_draws_even_when_the_lists_match()
    {
        var still = new StillFrames();
        still.Decide(A, false, Size, 0);
        Assert.True(still.Decide(A, false, new int2(1280, 800), 0.1));
        Assert.False(still.Decide(A, false, new int2(1280, 800), 0.2));
    }

    [Fact]
    public void An_expose_focus_or_restore_draws_the_next_frame()
    {
        var still = new StillFrames();
        still.Decide(A, false, Size, 0);
        still.Invalidate();
        Assert.True(still.Decide(A, false, Size, 0.1));
        Assert.False(still.Decide(A, false, Size, 0.2));
    }

    [Fact]
    public void A_texture_ImGui_wants_made_or_changed_draws()
    {
        var still = new StillFrames();
        still.Decide(A, false, Size, 0);
        Assert.True(still.Decide(A, true, Size, 0.1));
    }

    [Fact]
    public void The_screen_is_redrawn_at_least_every_MaxAge_seconds()
    {
        var still = new StillFrames();
        still.Decide(A, false, Size, 0);
        Assert.False(still.Decide(A, false, Size, StillFrames.MaxAge - 0.01));
        Assert.True(still.Decide(A, false, Size, StillFrames.MaxAge));
        Assert.False(still.Decide(A, false, Size, StillFrames.MaxAge + 0.25));
    }
}
