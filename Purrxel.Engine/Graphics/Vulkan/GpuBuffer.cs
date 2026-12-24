namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    /// <summary>A device local buffer. Written through staging copies.</summary>
    public sealed unsafe class GpuBuffer : IDisposable
    {
        private Allocation allocation;

        public VkBuffer Handle { get; private set; }

        public ulong Size { get; }

        public GpuBuffer(ulong size, VkBufferUsageFlags usage)
        {
            Size = Math.Max(size, 16);
            var api = VulkanDeviceManager.Api;
            VkBufferCreateInfo info = new()
            {
                SType = VkStructureType.BufferCreateInfo,
                Size = Size.ToDeviceSize(),
                Usage = usage | VkBufferUsageFlags.TransferDstBit,
                SharingMode = VkSharingMode.Exclusive,
            };
            VkBuffer buffer;
            api.CreateBuffer(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &buffer).Check();
            VkMemoryRequirements requirements;
            api.GetBufferMemoryRequirements(VulkanDeviceManager.Handle, buffer, &requirements);
            allocation = VulkanMemory.Allocate(requirements, false);
            api.BindBufferMemory(VulkanDeviceManager.Handle, buffer, allocation.Memory, allocation.Offset.ToDeviceSize()).Check();
            Handle = buffer;
        }

        public void Dispose()
        {
            if (Handle.Handle == 0) return;
            var buffer = Handle;
            var memory = allocation;
            Handle = default;
            VulkanDeviceManager.Defer(() =>
            {
                VulkanDeviceManager.Api.DestroyBuffer(VulkanDeviceManager.Handle, buffer, (VkAllocationCallbacks*)null);
                VulkanMemory.Free(memory);
            });
        }
    }
}
