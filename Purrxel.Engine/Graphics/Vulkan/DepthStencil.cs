namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using Purrxel.Engine.Resources;
    using System.Runtime.CompilerServices;
    using Viewport = Hexa.NET.Mathematics.Viewport;

    public class DepthStencil : Resource, IDepthStencilView, IShaderResourceView
    {
        private readonly string dbgName;
        private GpuImage image;
        private DepthStencilView depthStencilView;
        private ShaderResourceView shaderResourceView;
        private Format format;
        private int width;
        private int height;
        private int arraySize;

        public Viewport Viewport => new(width, height);

        public DepthStencil(DepthStencilBufferDescription desc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(desc.Format, desc.Width, desc.Height, desc.ArraySize, file, line)
        {
        }

        public DepthStencil(int width, int height, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(Format.D32Float, width, height, 1, file, line)
        {
        }

        public DepthStencil(int width, int height, int arraySize, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(Format.D32Float, width, height, arraySize, file, line)
        {
        }

        public DepthStencil(Format format, int width, int height, int arraySize, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            this.format = format;
            this.width = width;
            this.height = height;
            this.arraySize = arraySize;
            Create();
        }

        private void Create()
        {
            image = new(VkImageType.Type2D, format, width, height, 1, arraySize, 1, VkImageUsageFlags.SampledBit | VkImageUsageFlags.DepthStencilAttachmentBit);
            image.DebugName = $"{dbgName}.{nameof(Texture2D)}";
            depthStencilView = new(image);
            shaderResourceView = new(image);
        }

        public DepthStencilView DSV => depthStencilView;

        public ShaderResourceView SRV => shaderResourceView;

        public void Resize(int width, int height)
        {
            Resize(width, height, arraySize, format);
        }

        public void Resize(int width, int height, int arraySize)
        {
            Resize(width, height, arraySize, format);
        }

        public void Resize(int width, int height, int arraySize, Format format)
        {
            this.format = format;
            this.width = width;
            this.height = height;
            this.arraySize = arraySize;
            image.Dispose();
            Create();
        }

        public void Clear(GraphicsContext context, ClearFlag clearFlags, float depth, byte stencil)
        {
            context.ClearDepthStencilView(this, clearFlags, depth, stencil);
        }

        protected override void DisposeCore()
        {
            image.Dispose();
        }
    }
}
