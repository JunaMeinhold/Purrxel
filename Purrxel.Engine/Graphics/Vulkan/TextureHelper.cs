namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.DirectXTex;
    using Hexa.NET.Vulkan;
    using HexaGen.Runtime;
    using Purrxel.Engine.IO;
    using System.Runtime.InteropServices;

    public static unsafe class TextureHelper
    {
        public static int ComputeMipLevels(int width, int height)
        {
            return (int)MathF.Log2(MathF.Max(width, height));
        }

        public static bool GenerateMipMaps { get; set; } = true;

        internal static GpuImage LoadTexture1DFile(string path, VkImageUsageFlags usage, bool postProcess = true)
        {
            return LoadTexture(VkImageType.Type1D, path, usage, postProcess);
        }

        internal static GpuImage LoadTexture2DFile(string path, VkImageUsageFlags usage, bool postProcess = true)
        {
            return LoadTexture(VkImageType.Type2D, path, usage, postProcess);
        }

        internal static GpuImage LoadTexture3DFile(string path, VkImageUsageFlags usage, bool postProcess = true)
        {
            return LoadTexture(VkImageType.Type3D, path, usage, postProcess);
        }

        private static GpuImage LoadTexture(VkImageType type, string path, VkImageUsageFlags usage, bool postProcess)
        {
            ScratchImage scratchImage = LoadFromFile(path);
            if (postProcess)
                ProcessTexture(ref scratchImage);

            TexMetadata metadata = scratchImage.GetMetadata();
            bool cube = ((uint)metadata.MiscFlags & (uint)ResourceMiscFlag.Texturecube) != 0;
            GpuImage image = new(type, ConvertFormat((int)metadata.Format), (int)metadata.Width, (int)metadata.Height, (int)metadata.Depth, (int)metadata.ArraySize, (int)metadata.MipLevels, usage, cube);

            for (int item = 0; item < image.ArraySize; item++)
            {
                for (int mip = 0; mip < image.MipLevels; mip++)
                {
                    Image* img = scratchImage.GetImage((nuint)mip, (nuint)item, 0);
                    // The depth slices of a volume follow each other in memory.
                    ulong size = img->SlicePitch * (ulong)Math.Max(image.Depth >> mip, 1);
                    VulkanDeviceManager.GraphicsContext.UploadImage(image, mip, item, img->Pixels, size);
                }
            }

            scratchImage.Release();
            return image;
        }

        private static void SwapTexture(ref ScratchImage target, ScratchImage newTex)
        {
            target.Release();
            target = newTex;
        }

        private static void ProcessTexture(ref ScratchImage image)
        {
            TexMetadata metadata = image.GetMetadata();
            HResult result;

            if (GenerateMipMaps && metadata.MipLevels == 1)
            {
                ScratchImage image1 = DirectXTex.CreateScratchImage();
                result = DirectXTex.GenerateMipMaps2(image.GetImages(), image.GetImageCount(), &metadata, TexFilterFlags.Default, (nuint)ComputeMipLevels((int)metadata.Width, (int)metadata.Height), &image1);
                if (!result.IsSuccess)
                    result.Throw();

                SwapTexture(ref image, image1);
            }
        }

        internal static GpuImage LoadFromFiles(string[] paths, VkImageUsageFlags usage)
        {
            ScratchImage[] textures = new ScratchImage[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                textures[i] = LoadFromFile(Paths.CurrentTexturePath + paths[i]);
            }

            TexMetadata meta = textures[0].GetMetadata();
            GpuImage image = new(VkImageType.Type2D, ConvertFormat((int)meta.Format), (int)meta.Width, (int)meta.Height, 1, paths.Length, (int)meta.MipLevels, usage);

            for (int i = 0; i < textures.Length; i++)
            {
                for (int j = 0; j < image.MipLevels; j++)
                {
                    Image* img = textures[i].GetImage((nuint)j, 0, 0);
                    VulkanDeviceManager.GraphicsContext.UploadImage(image, j, i, img->Pixels, img->SlicePitch);
                }
            }

            for (int i = 0; i < textures.Length; i++)
            {
                textures[i].Release();
            }

            return image;
        }

        /// <summary>Uploads initial data laid out as D3D expects it: one entry per mip level, layer after layer.</summary>
        internal static void Upload(GpuImage image, ReadOnlySpan<SubresourceData> subresources)
        {
            int bytesPerPixel = GraphicsContext.BytesPerPixel((Format)image.Format);
            for (int i = 0; i < subresources.Length; i++)
            {
                SubresourceData data = subresources[i];
                int mip = i % image.MipLevels;
                int layer = i / image.MipLevels;
                int rowSize = Math.Max(image.Width >> mip, 1) * bytesPerPixel;
                int rows = Math.Max(image.Height >> mip, 1);
                int depth = Math.Max(image.Depth >> mip, 1);
                long rowPitch = data.SysMemPitch != 0 ? data.SysMemPitch : rowSize;
                long slicePitch = data.SysMemSlicePitch != 0 ? data.SysMemSlicePitch : rowPitch * rows;

                // Copies expect tightly packed rows.
                byte[] packed = new byte[(long)rowSize * rows * depth];
                for (int z = 0; z < depth; z++)
                {
                    for (int y = 0; y < rows; y++)
                    {
                        byte* source = (byte*)data.PSysMem + z * slicePitch + y * rowPitch;
                        new ReadOnlySpan<byte>(source, rowSize).CopyTo(packed.AsSpan((z * rows + y) * rowSize));
                    }
                }

                fixed (byte* pData = packed)
                {
                    VulkanDeviceManager.GraphicsContext.UploadImage(image, mip, layer, pData, (ulong)packed.Length);
                }
            }
        }

        public static ScratchImage LoadFromFile(string path)
        {
            string extension = Path.GetExtension(path);
            return extension switch
            {
                ".dds" => LoadFromDDSFile(path),
                ".tga" => LoadFromTGAFile(path),
                ".hdr" => LoadFromHDRFile(path),
                _ => LoadFromWICFile(path),
            };
        }

        public static ScratchImage LoadFromWICFile(string path)
        {
            VirtualStream fs = FileSystem.Open(path);
            nint ptr = fs.GetIntPtr(out _);
            ScratchImage image = DirectXTex.CreateScratchImage();
            DirectXTex.LoadFromWICMemory((void*)ptr, (nuint)fs.Length, WICFlags.None, null, &image, default);
            Marshal.FreeHGlobal(ptr);
            return image;
        }

        public static ScratchImage LoadFromDDSFile(string path)
        {
            VirtualStream fs = FileSystem.Open(path);
            nint ptr = fs.GetIntPtr(out _);
            ScratchImage image = DirectXTex.CreateScratchImage();
            DirectXTex.LoadFromDDSMemory((void*)ptr, (nuint)fs.Length, DDSFlags.None, null, &image);
            Marshal.FreeHGlobal(ptr);
            return image;
        }

        public static ScratchImage LoadFromTGAFile(string path)
        {
            VirtualStream fs = FileSystem.Open(path);
            nint ptr = fs.GetIntPtr(out _);
            ScratchImage image = DirectXTex.CreateScratchImage();
            DirectXTex.LoadFromTGAMemory((void*)ptr, (nuint)fs.Length, TGAFlags.None, null, &image);
            Marshal.FreeHGlobal(ptr);
            return image;
        }

        public static ScratchImage LoadFromHDRFile(string path)
        {
            VirtualStream fs = FileSystem.Open(path);
            nint ptr = fs.GetIntPtr(out _);
            ScratchImage image = DirectXTex.CreateScratchImage();
            DirectXTex.LoadFromHDRMemory((void*)ptr, (nuint)fs.Length, null, &image);
            Marshal.FreeHGlobal(ptr);
            return image;
        }

        public static VkImageUsageFlags ConvertToUB(CpuAccessFlags cpuAccessFlags, GpuAccessFlags gpuAccessFlags)
        {
            if ((cpuAccessFlags & CpuAccessFlags.Read) != 0 && (gpuAccessFlags & GpuAccessFlags.Read) != 0)
                throw new ArgumentException("Cpu and Gpu cannot read at the same time");

            if ((cpuAccessFlags & CpuAccessFlags.Write) != 0 && (gpuAccessFlags & GpuAccessFlags.Write) != 0)
                throw new ArgumentException("Cpu and Gpu cannot write at the same time");

            if (cpuAccessFlags != 0 && (gpuAccessFlags & GpuAccessFlags.UA) != 0)
                throw new ArgumentException("Cpu and Gpu cannot use rw with uva at the same time");

            VkImageUsageFlags usage = 0;
            if ((gpuAccessFlags & GpuAccessFlags.Read) != 0) usage |= VkImageUsageFlags.SampledBit;
            if ((gpuAccessFlags & GpuAccessFlags.Write) != 0) usage |= VkImageUsageFlags.ColorAttachmentBit;
            if ((gpuAccessFlags & GpuAccessFlags.UA) != 0) usage |= VkImageUsageFlags.StorageBit;
            if ((cpuAccessFlags & CpuAccessFlags.Write) != 0) usage = VkImageUsageFlags.SampledBit;
            if ((cpuAccessFlags & CpuAccessFlags.Read) != 0) usage = 0;

            return usage;
        }

        /// <summary>Translates the DXGI formats DirectXTex reports.</summary>
        private static Format ConvertFormat(int dxgiFormat) => (Format)(dxgiFormat switch
        {
            2 => 109,   // R32G32B32A32 float
            10 => 97,   // R16G16B16A16 float
            11 => 91,   // R16G16B16A16 unorm
            28 => 37,   // R8G8B8A8 unorm
            29 => 43,   // R8G8B8A8 sRGB
            41 => 100,  // R32 float
            49 => 16,   // R8G8 unorm
            56 => 70,   // R16 unorm
            61 => 9,    // R8 unorm
            87 or 88 => 44, // B8G8R8A8 unorm
            91 or 93 => 50, // B8G8R8A8 sRGB
            71 => 133, 72 => 134, // BC1
            74 => 135, 75 => 136, // BC2
            77 => 137, 78 => 138, // BC3
            80 => 139,  // BC4
            83 => 141,  // BC5
            95 => 143,  // BC6H
            98 => 145, 99 => 146, // BC7
            _ => throw new NotSupportedException($"Unsupported texture format (DXGI {dxgiFormat})."),
        });
    }
}
