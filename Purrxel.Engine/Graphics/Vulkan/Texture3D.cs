namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using Purrxel.Engine.IO;
    using System.Runtime.CompilerServices;
    using Viewport = Hexa.NET.Mathematics.Viewport;

    public unsafe class Texture3D : DisposableRefBase, IShaderResourceView, IUnorderedAccessView, IRenderTargetView, IResource
    {
        private readonly string dbgName = string.Empty;
        private GpuImage image = null!;
        private VkImageUsageFlags usage;
        private GpuAccessFlags gpuAccessFlags;
        private ShaderResourceView? srv;
        private UnorderedAccessView? uav;
        private RenderTargetView? rtv;
        private SamplerState? sampler;

        public Texture3D()
        {
        }

        public Texture3D(string path, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.Read, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            this.gpuAccessFlags = gpuAccessFlags;
            usage = TextureHelper.ConvertToUB(cpuAccessFlags, gpuAccessFlags);
            image = TextureHelper.LoadTexture3DFile(Paths.CurrentTexturePath + path, usage);
            image.DebugName = $"{dbgName}.{nameof(Texture3D)}";
            CreateViews();
        }

        public Texture3D(Format format, int width, int height, int depth = 1, int mipLevels = 0, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.None, ResourceMiscFlag miscFlags = 0, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(format, width, height, depth, mipLevels, cpuAccessFlags, gpuAccessFlags);
        }

        public Texture3D(Texture3DDescription desc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(desc.Format, desc.Width, desc.Height, desc.Depth, desc.MipLevels, desc.CpuAccessFlags, desc.GpuAccessFlags);
        }

        public Texture3D(SubresourceData subresourceData, Format format, int width, int height, int depth = 1, int mipLevels = 0, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.None, ResourceMiscFlag miscFlags = 0, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(format, width, height, depth, mipLevels, cpuAccessFlags, gpuAccessFlags);
            TextureHelper.Upload(image, [subresourceData]);
        }

        public Texture3D(SubresourceData[] subresourceData, Format format, int width, int height, int depth = 1, int mipLevels = 0, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.None, ResourceMiscFlag miscFlags = 0, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(format, width, height, depth, mipLevels, cpuAccessFlags, gpuAccessFlags);
            TextureHelper.Upload(image, subresourceData);
        }

        private void Create(Format format, int width, int height, int depth, int mipLevels, CpuAccessFlags cpuAccessFlags, GpuAccessFlags gpuAccessFlags)
        {
            this.gpuAccessFlags = gpuAccessFlags;
            usage = TextureHelper.ConvertToUB(cpuAccessFlags, gpuAccessFlags);
            image = new(VkImageType.Type3D, format, width, height, depth, 1, mipLevels, usage);
            image.DebugName = $"{dbgName}.{nameof(Texture3D)}";
            CreateViews();
        }

        private void CreateViews()
        {
            srv = (usage & VkImageUsageFlags.SampledBit) != 0 ? new(image) : null;
            rtv = (usage & VkImageUsageFlags.ColorAttachmentBit) != 0 ? new(image) : null;
            uav = (usage & VkImageUsageFlags.StorageBit) != 0 ? new(image) : null;
        }

        public ShaderResourceView SRV => srv!;

        public RenderTargetView RTV => rtv!;

        public UnorderedAccessView UAV => uav!;

        internal GpuImage Image => image;

        public SamplerState? Sampler
        {
            get => sampler;
            set
            {
                sampler?.Dispose();
                sampler = value;
                value?.AddRef();
            }
        }

        public void Resize(Format format, int width, int height, int depth, int mipLevels, CpuAccessFlags cpuAccessFlags, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.Read, ResourceMiscFlag miscFlag = 0)
        {
            DisposeCore();
            Create(format, width, height, depth, mipLevels, cpuAccessFlags, gpuAccessFlags);
        }

        protected override void DisposeCore()
        {
            image?.Dispose();
            srv = null;
            rtv = null;
            uav = null;
            sampler?.Dispose();
            sampler = null;
        }
    }
}
