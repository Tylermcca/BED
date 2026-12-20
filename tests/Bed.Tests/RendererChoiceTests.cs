using Bed.Editor.App;
using Brutal.VulkanApi;
using Xunit;

namespace Bed.Tests;

// Which API the window draws with (a Raspberry Pi 3, 2026-12-06: Vulkan only on llvmpipe, OpenGL 2.1 on its GPU).
public sealed class RendererChoiceTests
{
    [Fact]
    public void A_CPU_only_Vulkan_device_leads_to_OpenGL_off_Windows()
    {
        Assert.True(RendererChoice.PreferOpenGl([VkPhysicalDeviceType.Cpu], windows: false));
        Assert.True(RendererChoice.PreferOpenGl([VkPhysicalDeviceType.Cpu, VkPhysicalDeviceType.Cpu], windows: false));
    }

    [Fact]
    public void A_real_GPU_beside_a_CPU_device_keeps_Vulkan()
    {
        Assert.False(RendererChoice.PreferOpenGl([VkPhysicalDeviceType.Cpu, VkPhysicalDeviceType.IntegratedGpu], windows: false));
        Assert.False(RendererChoice.PreferOpenGl([VkPhysicalDeviceType.DiscreteGpu], windows: false));
        Assert.False(RendererChoice.PreferOpenGl([VkPhysicalDeviceType.VirtualGpu], windows: false));
    }

    [Fact]
    public void Windows_keeps_Vulkan_first_even_on_a_CPU_device()
    {
        Assert.False(RendererChoice.PreferOpenGl([VkPhysicalDeviceType.Cpu], windows: true));
    }

    [Fact]
    public void No_usable_device_is_left_to_Vulkans_own_failure()
    {
        Assert.False(RendererChoice.PreferOpenGl([], windows: false));
    }

    [Theory]
    [InlineData("2.1", true)]
    [InlineData(" 2.1 ", true)]
    [InlineData("2", true)]
    [InlineData("4.1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void BED_OPENGL_asks_for_2_1(string? value, bool forced) =>
        Assert.Equal(forced, RendererChoice.ForcesOpenGl21(value));

    [Fact]
    public void A_software_Vulkan_failure_names_the_device_for_the_log() =>
        Assert.Contains("llvmpipe", new SoftwareVulkanException("llvmpipe (LLVM 19.1.7, 128 bits)").Message);
}
