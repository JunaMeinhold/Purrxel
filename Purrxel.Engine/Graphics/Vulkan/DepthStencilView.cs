namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    public sealed class DepthStencilView(GpuImage image) : ResourceView(image, 0, image.ArraySize), IDepthStencilView
    {
        DepthStencilView IDepthStencilView.DSV => this;
    }
}
