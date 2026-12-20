using Bed.Editor.App;
using Xunit;

namespace Bed.Tests;

// L-186: one draw call of 127,854 indices reset the Raspberry Pi 3's VC4 at every start; the GL 2.1 renderer draws a big command
// in runs of whole triangles instead, the same triangles in the same order.
public sealed class Gl21DrawChunkTests
{
    [Fact]
    public void A_big_command_is_drawn_in_runs_of_whole_triangles_covering_it_once_in_order()
    {
        var runs = OpenGl2Backend.Chunks(300, 127_854, 24_576).ToList();
        Assert.Equal(6, runs.Count);
        var next = 300u;
        foreach (var (first, count) in runs)
        {
            Assert.Equal(next, first);
            Assert.Equal(0u, count % 3);
            Assert.True(count <= 24_576);
            next += count;
        }
        Assert.Equal(300u + 127_854, next);
        Assert.Equal([(7u, 90u)], OpenGl2Backend.Chunks(7, 90, 24_576));
        Assert.Empty(OpenGl2Backend.Chunks(7, 0, 24_576));
    }

    [Fact]
    public void The_limit_is_24576_by_default_a_whole_number_of_triangles_and_0_turns_it_off()
    {
        Assert.Equal(24_576u, OpenGl2Backend.MaxIndices(null));
        Assert.Equal(9_999u, OpenGl2Backend.MaxIndices("10000"));
        Assert.Equal(uint.MaxValue, OpenGl2Backend.MaxIndices("0"));
        Assert.Equal(24_576u, OpenGl2Backend.MaxIndices("lots"));
        Assert.Equal([(5u, 1_000_000u)], OpenGl2Backend.Chunks(5, 1_000_000, uint.MaxValue));
    }
}

// L-189: new textures can be capped per frame on GL 2.1 (BED_GL21_UPLOAD_KB), the first in a frame always going; no cap by default (L-200).
public sealed class Gl21UploadCapTests
{
    [Fact]
    public void New_textures_wait_for_the_next_frame_past_the_cap_but_the_first_always_goes()
    {
        const long most = 1024 * 1024;
        Assert.True(OpenGl2Backend.UploadNow(0, 8 * most, most));   // the first in a frame, however big
        Assert.True(OpenGl2Backend.UploadNow(most / 2, most / 2, most));
        Assert.False(OpenGl2Backend.UploadNow(most / 2, most / 2 + 1, most));
        Assert.True(OpenGl2Backend.UploadNow(5 * most, most, 0));   // no limit
        Assert.True(OpenGl2Backend.FinishBeforeTextureChanges);
        Assert.Equal(3, OpenGl2Backend.DeleteAfterFrames);
        Assert.Equal(0, OpenGl2Backend.UploadBytesPerFrame);   // no limit by default since L-200
    }
}

// L-197: the GL 2.1 path's swap interval from BED_SWAP_INTERVAL; elsewhere always 1.
public sealed class Gl21SwapIntervalTests
{
    [Fact]
    public void Only_the_GL21_path_takes_the_switch_and_only_0_to_4()
    {
        Assert.Equal(1, EditorApp.SwapIntervalFor(true, null));
        Assert.Equal(0, EditorApp.SwapIntervalFor(true, "0"));
        Assert.Equal(2, EditorApp.SwapIntervalFor(true, "2"));
        Assert.Equal(1, EditorApp.SwapIntervalFor(true, "9"));
        Assert.Equal(1, EditorApp.SwapIntervalFor(true, "off"));
        Assert.Equal(1, EditorApp.SwapIntervalFor(false, "0"));
    }
}
