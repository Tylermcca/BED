using System.Numerics;
using System.Runtime.InteropServices;
using Brutal.ImGuiApi;

namespace Bed.Editor.ImGui;

using ImGui = Brutal.ImGuiApi.ImGui;

/// <summary>
/// One fast hash of a draw list's vertices and indices, taken once a frame (PERF-1: on the TV Pi's idle front page, HashCode.AddBytes
/// was 14% of the main thread, the same vertices hashed twice a frame, once by the app's still check and once by
/// <c>StillFrames.Fingerprint</c>). The hash reads 8 bytes a step on four lanes; a list asked about again in the same frame, with
/// the same buffers and counts, gives back the hash already taken. It is used only to tell whether a frame is the same as the last
/// one, never for security. INVENTED.
/// </summary>
public static unsafe class DrawListHash
{
    private const ulong P1 = 0x9E3779B185EBCA87, P2 = 0xC2B2AE3D27D4EB4F, P3 = 0x165667B19E3779F9;

    private readonly record struct Seen(nint Vertices, int VertexCount, nint Indices, int IndexCount, int Frame);
    private static readonly Dictionary<nint, (Seen Seen, ulong Hash)> taken = [];
    private static readonly Lock gate = new();
    private static int takenFrame = int.MinValue;

    /// <summary>Lists hashed.</summary>
    public static long Hashed { get; private set; }

    /// <summary>Lists answered from this frame's hash already taken.</summary>
    public static long Reused { get; private set; }

    /// <summary>The hash of <paramref name="list"/>'s vertex and index bytes, and their counts.</summary>
    public static ulong Of(ImDrawListPtr list)
    {
        var (vtx, idx) = (list.VtxBuffer, list.IdxBuffer);
        var seen = new Seen((nint)vtx.Data.Pointer, vtx.Count, (nint)idx.Data.Pointer, idx.Count, ImGui.GetFrameCount());
        var key = seen.Vertices;   // each list owns its vertex buffer
        lock (gate)
        {
            if (takenFrame != seen.Frame) { taken.Clear(); takenFrame = seen.Frame; }
            if (taken.TryGetValue(key, out var was) && was.Seen == seen) { Reused++; return was.Hash; }
        }
        var hash = Bytes(new ReadOnlySpan<byte>((void*)seen.Vertices, seen.VertexCount * sizeof(ImDrawVert)), (ulong)seen.VertexCount);
        hash = Bytes(new ReadOnlySpan<byte>((void*)seen.Indices, seen.IndexCount * sizeof(ushort)), hash ^ (ulong)seen.IndexCount * P3);
        lock (gate) { taken[key] = (seen, hash); Hashed++; }
        return hash;
    }

    /// <summary>A 64-bit hash of <paramref name="bytes"/>, 8 bytes a step on four lanes, then the tail.</summary>
    public static ulong Bytes(ReadOnlySpan<byte> bytes, ulong seed = 0)
    {
        ulong a = seed + P1, b = seed ^ P2, c = seed - P1, d = ~seed;
        var words = MemoryMarshal.Cast<byte, ulong>(bytes);
        var i = 0;
        for (; i + 4 <= words.Length; i += 4)
        {
            a = BitOperations.RotateLeft(a + words[i] * P2, 31) * P1;
            b = BitOperations.RotateLeft(b + words[i + 1] * P2, 31) * P1;
            c = BitOperations.RotateLeft(c + words[i + 2] * P2, 31) * P1;
            d = BitOperations.RotateLeft(d + words[i + 3] * P2, 31) * P1;
        }
        var h = BitOperations.RotateLeft(a, 1) + BitOperations.RotateLeft(b, 7) + BitOperations.RotateLeft(c, 12) + BitOperations.RotateLeft(d, 18);
        for (; i < words.Length; i++) h = BitOperations.RotateLeft(h ^ words[i] * P2, 27) * P1 + P3;
        foreach (var t in bytes[(words.Length * 8)..]) h = BitOperations.RotateLeft(h ^ t * P3, 11) * P1;
        h ^= (ulong)bytes.Length;
        h ^= h >> 33; h *= P2; h ^= h >> 29; h *= P3; h ^= h >> 32;
        return h;
    }
}
