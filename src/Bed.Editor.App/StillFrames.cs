using Brutal.ImGuiApi;
using Brutal.Numerics;

namespace Bed.Editor.App;

/// <summary>
/// Skips the GPU's work on a frame whose picture is the one already on the screen (L-137, a game on a Raspberry Pi: a still page woke
/// every quarter second, was rebuilt the same, and was still drawn and swapped). Each frame's draw lists are fingerprinted (every vertex,
/// index and command, the display's size and scale); when the fingerprint, the framebuffer's size and every texture are as they were,
/// the frame isn't drawn or presented and the screen keeps the last one. It's drawn anyway when ImGui has a texture to make, change or
/// free, when the window was exposed, refocused or restored (<see cref="Invalidate"/>), and at least every <see cref="MaxAge"/> seconds
/// in case a redraw the window system wanted was missed. Only while the app asks for it (EditorAppOptions.SkipStillFrames). INVENTED.
/// </summary>
internal sealed class StillFrames
{
    /// <summary>The longest the screen goes without a real draw, in seconds.</summary>
    internal const double MaxAge = 2.0;

    private Key last;
    private bool have, dirty = true;
    private int2 size;
    private double drawnAt = double.NegativeInfinity;

    /// <summary>Frames not drawn because nothing had changed, since the window opened.</summary>
    internal long Skipped { get; private set; }

    /// <summary>Has the next frame drawn whatever it holds: the window system lost or wants the picture (expose, focus, restore).</summary>
    internal void Invalidate() => dirty = true;

    /// <summary>Whether the frame <paramref name="data"/> must be drawn and presented into a <paramref name="framebuffer"/>-sized window at
    /// <paramref name="now"/> seconds. While <paramref name="on"/> is false every frame is drawn, and the first frame after it turns on too.</summary>
    internal bool ShouldDraw(ImDrawDataPtr data, int2 framebuffer, double now, bool on = true)
    {
        // A texture still to be made has no ID yet (ImGui throws if asked), and the frame must draw anyway to make it: draw, and leave the
        // fingerprint to the next frame.
        if (!on || TexturesPending(data)) { dirty = true; drawnAt = now; return true; }
        return Decide(Fingerprint(data), false, framebuffer, now);
    }

    /// <summary>The decision itself, for a frame with fingerprint <paramref name="key"/>.</summary>
    internal bool Decide(Key key, bool texturesPending, int2 framebuffer, double now)
    {
        var draw = dirty || texturesPending || !have || key != last || framebuffer.X != size.X || framebuffer.Y != size.Y || now - drawnAt >= MaxAge;
        (last, have, size) = (key, true, framebuffer);
        if (draw) { dirty = false; drawnAt = now; }
        else Skipped++;
        return draw;
    }

    /// <summary>A frame's fingerprint: a hash of everything it draws, with its counts beside it so a collision also needs equal counts.</summary>
    internal readonly record struct Key(int Hash, int Vertices, int Indices, int Commands);

    internal static unsafe Key Fingerprint(ImDrawDataPtr data)
    {
        var hash = new HashCode();
        hash.Add(data.DisplayPos.X); hash.Add(data.DisplayPos.Y);
        hash.Add(data.DisplaySize.X); hash.Add(data.DisplaySize.Y);
        hash.Add(data.FramebufferScale.X); hash.Add(data.FramebufferScale.Y);
        int vertices = 0, indices = 0, commands = 0;
        for (var l = 0; l < data.CmdListsCount; l++)
        {
            var list = data.CmdLists[l];
            // The vertices and indices by the one fast hash, taken once a frame: the app's own still check may have taken it already.
            hash.Add(Bed.Editor.ImGui.DrawListHash.Of(list));
            vertices += list.VtxBuffer.Count; indices += list.IdxBuffer.Count;
            for (var c = 0; c < list.CmdBuffer.Count; c++)
            {
                var cmd = list.CmdBuffer[c];
                hash.Add(cmd.ClipRect.X); hash.Add(cmd.ClipRect.Y); hash.Add(cmd.ClipRect.Z); hash.Add(cmd.ClipRect.W);
                hash.Add(OpenGl2Backend.TextureId(cmd));   // not GetTexID: a texture still waiting to be sent (GL 2.1) has none yet
                hash.Add(cmd.ElemCount); hash.Add(cmd.IdxOffset); hash.Add(cmd.VtxOffset); hash.Add(cmd.UserCallback);
                commands++;
            }
            hash.Add(-1);   // a list boundary
        }
        return new Key(hash.ToHashCode(), vertices, indices, commands);
    }

    // A texture ImGui wants made, changed or freed is done only in a drawn frame (the renderer handles it there).
    private static unsafe bool TexturesPending(ImDrawDataPtr data)
    {
        if (data.Textures.IsNull()) return false;
        ref var list = ref data.Textures.Value;
        for (var i = 0; i < list.Count; i++)
            if (list[i].Ptr->Status is not (ImTextureStatus.OK or ImTextureStatus.Destroyed)) return true;
        return false;
    }
}
