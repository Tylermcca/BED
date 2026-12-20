using Brutal.ImGuiApi;
using Brutal.Numerics;
using Im = Brutal.ImGuiApi.ImGui;

namespace Bed.Editor.ImGui;

public static partial class Ui
{
    /// <summary>Registers a passive, keyboard-focusable rectangle for content the caller draws.</summary>
    /// <param name="label">The accessible name and optional ImGui ID suffix (using the normal ### convention).</param>
    /// <param name="size">The positive width and height of the content, at the current cursor position.</param>
    public static void FocusOnly(ImString label, in float2 size)
    {
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0
            || Im.Internal.GetCurrentWindow().SkipItems) return;

        var at = Im.GetCursorScreenPos();
        var bounds = new floatRect { Min = at, Max = at + size };
        var id = Im.GetID(label);
        BeforeAction(UiRole.Text, id.Value, label, UiActions.Focus);
        Im.Internal.ItemSize(size);
        if (!Im.Internal.ItemAdd(bounds, id)) return;

        // The native item participates in navigation without button or text-input behavior.
        Im.Internal.RenderNavCursor(bounds, id);
        Item(UiRole.Text, ActionLabel(id.Value, label), id.Value, UiActions.Focus);
    }
}
