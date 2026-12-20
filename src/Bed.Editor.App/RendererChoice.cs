using Brutal.VulkanApi;

namespace Bed.Editor.App;

/// <summary>Which graphics API the window draws with, and which OpenGL it asks for. INVENTED (a Raspberry Pi 3, 2026-12-06: Mesa
/// offers Vulkan there only on llvmpipe, a CPU rasteriser at about 170% CPU, while its GPU, VC4, has OpenGL 2.1 and no core profile).</summary>
internal static class RendererChoice
{
    /// <summary>Whether to leave Vulkan for OpenGL because every Vulkan device that could draw here is a CPU one (llvmpipe, lavapipe,
    /// SwiftShader). Off Windows only: Windows keeps Vulkan first, exactly as before. No devices at all is Vulkan's own failure.</summary>
    internal static bool PreferOpenGl(IReadOnlyCollection<VkPhysicalDeviceType> usable, bool windows) =>
        !windows && usable.Count > 0 && usable.All(type => type == VkPhysicalDeviceType.Cpu);

    /// <summary>The environment switch that skips OpenGL 4.1 and asks for 2.1 straight away: <c>BED_OPENGL=2.1</c>.</summary>
    internal const string ForceVariable = "BED_OPENGL";

    /// <summary>Whether <paramref name="value"/> (the switch's value) asks for OpenGL 2.1.</summary>
    internal static bool ForcesOpenGl21(string? value) => value?.Trim() is "2.1" or "2" or "21";
}

/// <summary>Vulkan could start, but only on a CPU device: the window draws with OpenGL instead (<see cref="RendererChoice.PreferOpenGl"/>).</summary>
internal sealed class SoftwareVulkanException(string device)
    : InvalidOperationException($"Vulkan here runs only in software ({device}), so the window draws with OpenGL on the GPU instead.");
