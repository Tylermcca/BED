using Bed.Editor.ImGui;
using Xunit;
namespace Bed.Tests;

/// <summary>The one fast frame hash (PERF-1): the same bytes give the same hash, and any one byte changed, anywhere (the four
/// lanes, the last words, the tail) or a different length gives another.</summary>
public sealed class DrawListHashTests
{
    [Fact]
    public void Any_byte_changed_changes_the_hash()
    {
        var bytes = new byte[20 * 52 + 3];   // a few hundred vertices' worth, with a tail of 3
        new Random(7).NextBytes(bytes);
        var first = DrawListHash.Bytes(bytes);
        Assert.Equal(first, DrawListHash.Bytes(bytes.ToArray()));
        var seen = new HashSet<ulong> { first };
        for (var i = 0; i < bytes.Length; i++)
        {
            var changed = bytes.ToArray();
            changed[i] ^= 1;
            Assert.True(seen.Add(DrawListHash.Bytes(changed)), $"byte {i}");
        }
        Assert.NotEqual(first, DrawListHash.Bytes(bytes.AsSpan(0, bytes.Length - 1)));
        Assert.NotEqual(DrawListHash.Bytes(new byte[16]), DrawListHash.Bytes(new byte[24]));   // zeros of another length
        Assert.NotEqual(first, DrawListHash.Bytes(bytes, seed: 1));
    }
}
