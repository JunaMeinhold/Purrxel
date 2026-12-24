namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    /// <summary>A range of layers of an image, or a whole structured buffer. Views do not own the resource.</summary>
    public abstract class ResourceView(GpuImage? image, int baseLayer, int layerCount)
    {
        public GpuImage? Image { get; } = image;

        public int BaseLayer { get; } = baseLayer;

        public int LayerCount { get; } = layerCount;

        public int Width => Image!.Width;

        public int Height => Image!.Height;

        /// <summary>The view for binding as an attachment.</summary>
        public VkImageView AttachmentView => Image!.GetView(LayerCount > 1 ? VkImageViewType.Type2DArray : VkImageViewType.Type2D, BaseLayer, LayerCount);
    }
}
