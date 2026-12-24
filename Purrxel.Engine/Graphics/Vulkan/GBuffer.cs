namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using Purrxel.Engine.Resources;
    using System.Numerics;
    using System.Runtime.CompilerServices;
    using Viewport = Hexa.NET.Mathematics.Viewport;

    public class GBuffer : Resource
    {
        private readonly string dbgName;
        private GpuImage[] images;
        private ShaderResourceView[] srvs;
        private RenderTargetView[] rtvs;
        private Format[] formats;

        public int Width { get; private set; }

        public int Height { get; private set; }

        public int Count { get; private set; }

        public Format[] Formats => formats;

        public Viewport Viewport { get; private set; }

        public GBuffer(GBufferDescription description, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(description.Width, description.Height, description.Formats, file, line)
        {
        }

        public GBuffer(int width, int height, Format[] formats, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            this.formats = formats;
            Create(width, height);
        }

        private void Create(int width, int height)
        {
            Viewport = new(width, height);
            Count = formats.Length;
            Width = width;
            Height = height;

            images = new GpuImage[formats.Length];
            srvs = new ShaderResourceView[formats.Length];
            rtvs = new RenderTargetView[formats.Length];

            for (int i = 0; i < formats.Length; i++)
            {
                images[i] = new(VkImageType.Type2D, formats[i], width, height, 1, 1, 1, VkImageUsageFlags.SampledBit | VkImageUsageFlags.ColorAttachmentBit);
                images[i].DebugName = $"{dbgName}.{nameof(Texture2D)}.{i}";
                srvs[i] = new(images[i]);
                rtvs[i] = new(images[i]);
            }
        }

        public ShaderResourceView[] SRVs => srvs;

        public RenderTargetView[] RTVs => rtvs;

        public void Resize(int width, int height, params Format[] formats)
        {
            if (formats is not null && formats.Length != 0)
                this.formats = formats;

            foreach (var image in images) image.Dispose();
            Create(width, height);
        }

        public void SetTarget(GraphicsContext context, IDepthStencilView? depthStencilView = null)
        {
            context.SetRenderTargets(rtvs.AsSpan(), depthStencilView);
        }

        public void Clear(GraphicsContext context, Vector4 color)
        {
            for (int i = 0; i < rtvs.Length; i++)
            {
                context.ClearRenderTargetView(rtvs[i], color);
            }
        }

        public static implicit operator ShaderResourceView[](GBuffer array)
        {
            return array.srvs;
        }

        public static implicit operator RenderTargetView[](GBuffer array)
        {
            return array.rtvs;
        }

        protected override void DisposeCore()
        {
            foreach (var image in images) image.Dispose();
        }
    }
}
