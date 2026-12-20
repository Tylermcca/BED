using Bed.Editor.App;
using Xunit;

// L-149: the GL 2.1 window draws on a render thread, except with pop-out windows or BED_RENDER_THREAD=0.
public sealed class GlRenderThreadTests
{
    [Theory]
    [InlineData(false, null, true)]
    [InlineData(false, "", true)]
    [InlineData(false, "1", true)]
    [InlineData(false, "0", false)]
    [InlineData(false, " 0 ", false)]
    [InlineData(true, null, false)]
    public void The_render_thread_is_on_unless_pop_outs_or_the_setting_turn_it_off(bool popOuts, string? setting, bool wanted) =>
        Assert.Equal(wanted, GlRenderThread.Wanted(popOuts, setting));
}
