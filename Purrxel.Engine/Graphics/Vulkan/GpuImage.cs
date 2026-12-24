namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    /// <summary>An image. Always kept in <see cref="VkImageLayout.General"/>.</summary>
    public sealed unsafe class GpuImage : IDisposable
    {
        private Allocation allocation;
        private string? debugName;
        private readonly Dictionary<(VkImageViewType, int, int), VkImageView> views = [];

        public VkImage Handle { get; private set; }

        public VkFormat Format { get; }

        public int Width { get; }

        public int Height { get; }

        public int Depth { get; }

        public int ArraySize { get; }

        public int MipLevels { get; }

        public VkImageType Type { get; }

        public bool IsDepth => Format == VkFormat.D32Sfloat;

        public VkImageAspectFlags Aspect => IsDepth ? VkImageAspectFlags.DepthBit : VkImageAspectFlags.ColorBit;

        /// <summary>Name given at creation, for diagnostics.</summary>
        public string? DebugName
        {
            get => debugName;
            set
            {
                debugName = value;
                if (value != null) VulkanInstanceManager.SetDebugName(VkObjectType.Image, (ulong)Handle.Handle, value);
            }
        }

        public GpuImage(VkImageType type, Format format, int width, int height, int depth, int arraySize, int mipLevels, VkImageUsageFlags usage, bool cube = false)
        {
            Type = type;
            Format = (VkFormat)format;
            Width = width;
            Height = height;
            Depth = depth;
            ArraySize = arraySize;
            // Zero asks for the full chain, as in D3D.
            MipLevels = mipLevels > 0 ? mipLevels : 1 + (int)MathF.Log2(MathF.Max(MathF.Max(width, height), depth));

            var api = VulkanDeviceManager.Api;
            VkImageCreateInfo info = new()
            {
                SType = VkStructureType.ImageCreateInfo,
                Flags = cube ? VkImageCreateFlags.CubeCompatibleBit : 0,
                ImageType = type,
                Format = Format,
                Extent = new() { Width = (uint)width, Height = (uint)height, Depth = (uint)depth },
                MipLevels = (uint)MipLevels,
                ArrayLayers = (uint)arraySize,
                Samples = VkSampleCountFlags.Count1Bit,
                Tiling = VkImageTiling.Optimal,
                Usage = usage | VkImageUsageFlags.TransferDstBit | VkImageUsageFlags.TransferSrcBit,
                SharingMode = VkSharingMode.Exclusive,
                InitialLayout = VkImageLayout.Undefined,
            };
            VkImage image;
            api.CreateImage(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &image).Check();
            VkMemoryRequirements requirements;
            api.GetImageMemoryRequirements(VulkanDeviceManager.Handle, image, &requirements);
            allocation = VulkanMemory.Allocate(requirements, true);
            api.BindImageMemory(VulkanDeviceManager.Handle, image, allocation.Memory, allocation.Offset.ToDeviceSize()).Check();
            Handle = image;

            VulkanDeviceManager.GraphicsContext.InitializeImage(this);
        }

        public VkImageSubresourceRange Range(int baseLayer = 0, int layerCount = -1) => new()
        {
            AspectMask = Aspect,
            BaseMipLevel = 0,
            LevelCount = (uint)MipLevels,
            BaseArrayLayer = (uint)baseLayer,
            LayerCount = (uint)(layerCount < 0 ? ArraySize - baseLayer : layerCount),
        };

        public VkImageView GetView(VkImageViewType type, int baseLayer, int layerCount)
        {
            var key = (type, baseLayer, layerCount);
            if (views.TryGetValue(key, out var view)) return view;

            VkImageSubresourceRange range = Range(baseLayer, layerCount);
            VkImageViewCreateInfo info = new()
            {
                SType = VkStructureType.ImageViewCreateInfo,
                Image = Handle,
                ViewType = type,
                Format = Format,
                SubresourceRange = range,
            };
            VulkanDeviceManager.Api.CreateImageView(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &view).Check();
            views.Add(key, view);
            return view;
        }

        public void Dispose()
        {
            if (Handle.Handle == 0) return;
            var image = Handle;
            var memory = allocation;
            VkImageView[] oldViews = [.. views.Values];
            views.Clear();
            Handle = default;
            VulkanDeviceManager.Defer(() =>
            {
                foreach (var view in oldViews)
                {
                    VulkanDeviceManager.Api.DestroyImageView(VulkanDeviceManager.Handle, view, (VkAllocationCallbacks*)null);
                }
                VulkanDeviceManager.Api.DestroyImage(VulkanDeviceManager.Handle, image, (VkAllocationCallbacks*)null);
                VulkanMemory.Free(memory);
            });
        }
    }
}
