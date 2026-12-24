namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    public sealed class ShaderResourceView : ResourceView, IShaderResourceView
    {
        private nint imGuiId;
        private VkImage imGuiImage;

        public ShaderResourceView(GpuImage image, int baseLayer = 0, int layerCount = -1) : base(image, baseLayer, layerCount < 0 ? image.ArraySize - baseLayer : layerCount)
        {
        }

        public ShaderResourceView(IBuffer buffer) : base(null, 0, 1)
        {
            Buffer = buffer;
        }

        public IBuffer? Buffer { get; }

        ShaderResourceView IShaderResourceView.SRV => this;

        /// <summary>Texture id for <c>ImGui.Image</c>.</summary>
        public nint ImGuiId
        {
            get
            {
                if (imGuiId == 0 || imGuiImage != Image!.Handle)
                {
                    if (imGuiId != 0) UI.ImGuiManager.UnregisterTexture(imGuiId);
                    imGuiImage = Image!.Handle;
                    imGuiId = UI.ImGuiManager.RegisterTexture(Image.GetView(VkImageViewType.Type2D, BaseLayer, 1));
                }
                return imGuiId;
            }
        }
    }
}
