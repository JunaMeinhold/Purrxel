namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    public sealed class RenderTargetView(GpuImage image, int baseLayer = 0, int layerCount = -1) : ResourceView(image, baseLayer, layerCount < 0 ? image.ArraySize - baseLayer : layerCount), IRenderTargetView
    {
        RenderTargetView IRenderTargetView.RTV => this;
    }
}
