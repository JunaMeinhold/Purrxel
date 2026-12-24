namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using Purrxel.Engine.IO;
    using System.Runtime.CompilerServices;
    using Viewport = Hexa.NET.Mathematics.Viewport;

    public unsafe class Texture2D : DisposableRefBase, IShaderResourceView, IUnorderedAccessView, IRenderTargetView, IResource
    {
        private readonly string dbgName;
        private GpuImage image = null!;
        private VkImageUsageFlags usage;
        private CpuAccessFlags cpuAccessFlags;
        private GpuAccessFlags gpuAccessFlags;
        private ResourceMiscFlag miscFlags;
        private ShaderResourceView? srv;
        private UnorderedAccessView? uav;
        private RenderTargetView? rtv;
        private RenderTargetView[]? rtvSlices;
        private ShaderResourceView[]? srvSlices;
        private UnorderedAccessView[]? uavSlices;

        public Texture2D(string[] paths, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.Read, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            this.gpuAccessFlags = gpuAccessFlags;
            usage = VkImageUsageFlags.SampledBit;
            image = TextureHelper.LoadFromFiles(paths, usage);
            image.DebugName = $"{dbgName}.{nameof(Texture2D)}";
            CreateViews();
        }

        public Texture2D(string path, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.Read, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            this.cpuAccessFlags = cpuAccessFlags;
            this.gpuAccessFlags = gpuAccessFlags;
            usage = TextureHelper.ConvertToUB(cpuAccessFlags, gpuAccessFlags);
            image = TextureHelper.LoadTexture2DFile(Paths.CurrentTexturePath + path, usage);
            image.DebugName = $"{dbgName}.{nameof(Texture2D)}";
            CreateViews();
        }

        public Texture2D(Texture2DDescription desc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(desc.Format, desc.Width, desc.Height, desc.ArraySize, desc.MipLevels, desc.CpuAccessFlags, desc.GpuAccessFlags, desc.MiscFlags, desc.SampleDesc);
        }

        public Texture2D(Format format, int width, int height, int arraySize = 1, int mipLevels = 1, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.None, ResourceMiscFlag miscFlags = 0, SampleDesc? sampleDesc = default, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(format, width, height, arraySize, mipLevels, cpuAccessFlags, gpuAccessFlags, miscFlags, sampleDesc);
        }

        public Texture2D(SubresourceData subresourceData, Format format, int width, int height, int arraySize = 1, int mipLevels = 1, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.None, ResourceMiscFlag miscFlags = 0, SampleDesc? sampleDesc = default, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(format, width, height, arraySize, mipLevels, cpuAccessFlags, gpuAccessFlags, miscFlags, sampleDesc);
            TextureHelper.Upload(image, [subresourceData]);
        }

        public Texture2D(SubresourceData[] subresourceData, Format format, int width, int height, int arraySize = 1, int mipLevels = 1, CpuAccessFlags cpuAccessFlags = 0, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.None, ResourceMiscFlag miscFlags = 0, SampleDesc? sampleDesc = default, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            dbgName = $"{file}, {line}";
            Create(format, width, height, arraySize, mipLevels, cpuAccessFlags, gpuAccessFlags, miscFlags, sampleDesc);
            TextureHelper.Upload(image, subresourceData);
        }

        private void Create(Format format, int width, int height, int arraySize, int mipLevels, CpuAccessFlags cpuAccessFlags, GpuAccessFlags gpuAccessFlags, ResourceMiscFlag miscFlags, SampleDesc? sampleDesc)
        {
            if (sampleDesc is { Count: > 1 }) throw new NotSupportedException("Multisampled textures are not implemented.");
            this.cpuAccessFlags = cpuAccessFlags;
            this.gpuAccessFlags = gpuAccessFlags;
            this.miscFlags = miscFlags;
            usage = TextureHelper.ConvertToUB(cpuAccessFlags, gpuAccessFlags);
            image = new(VkImageType.Type2D, format, width, height, 1, arraySize, mipLevels, usage, (miscFlags & ResourceMiscFlag.Texturecube) != 0);
            image.DebugName = $"{dbgName}.{nameof(Texture2D)}";
            CreateViews();
        }

        public ShaderResourceView SRV => srv!;

        public RenderTargetView RTV => rtv!;

        public UnorderedAccessView UAV => uav!;

        public RenderTargetView[]? RTVArraySlices => rtvSlices;

        public ShaderResourceView[]? SRVArraySlices => srvSlices;

        public UnorderedAccessView[]? UAVArraySlices => uavSlices;

        public GpuImage Image => image;

        public Format Format => (Format)image.Format;

        public int Width => image.Width;

        public int Height => image.Height;

        public int ArraySize => image.ArraySize;

        public Viewport Viewport => new(image.Width, image.Height);

        public void Resize(int width, int height)
        {
            Resize(Format, width, height, image.ArraySize, image.MipLevels, cpuAccessFlags, gpuAccessFlags, miscFlags);
        }

        public void Resize(int width, int height, int arraySize, int mipLevels)
        {
            Resize(Format, width, height, arraySize, mipLevels, cpuAccessFlags, gpuAccessFlags, miscFlags);
        }

        public void Resize(Format format, int width, int height, int arraySize, int mipLevels)
        {
            Resize(format, width, height, arraySize, mipLevels, cpuAccessFlags, gpuAccessFlags, miscFlags);
        }

        public void Resize(Format format, int width, int height, int arraySize, int mipLevels, CpuAccessFlags cpuAccessFlags, GpuAccessFlags gpuAccessFlags = GpuAccessFlags.Read, ResourceMiscFlag miscFlag = 0)
        {
            DisposeCore();
            // The original passes arraySize and mipLevels to the D3D description in swapped order; kept as is.
            Create(format, width, height, mipLevels, arraySize, cpuAccessFlags, gpuAccessFlags, miscFlag, null);
        }

        private void CreateViews()
        {
            srv = (usage & VkImageUsageFlags.SampledBit) != 0 ? new(image) : null;
            rtv = (usage & VkImageUsageFlags.ColorAttachmentBit) != 0 ? new(image) : null;
            uav = (usage & VkImageUsageFlags.StorageBit) != 0 ? new(image) : null;
        }

        public void CreateArraySlices()
        {
            int arraySize = image.ArraySize;
            if (arraySize == 1)
            {
                if (uav is not null) uavSlices = [uav];
                if (srv is not null) srvSlices = [srv];
                if (rtv is not null) rtvSlices = [rtv];
                return;
            }

            if (uav is not null)
            {
                uavSlices = new UnorderedAccessView[arraySize];
                for (int i = 0; i < arraySize; i++) uavSlices[i] = new(image, i, 1);
            }
            if (srv is not null)
            {
                srvSlices = new ShaderResourceView[arraySize];
                for (int i = 0; i < arraySize; i++) srvSlices[i] = new(image, i, 1);
            }
            if (rtv is not null)
            {
                rtvSlices = new RenderTargetView[arraySize];
                for (int i = 0; i < arraySize; i++) rtvSlices[i] = new(image, i, 1);
            }
        }

        protected override void DisposeCore()
        {
            image.Dispose();
            srv = null;
            rtv = null;
            uav = null;
            srvSlices = null;
            rtvSlices = null;
            uavSlices = null;
        }
    }
}
