namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    /// <summary>Host visible memory that lives for one frame: uniforms and staging data.</summary>
    public unsafe class UploadRing : IDisposable
    {
        private const ulong ChunkSize = 16 * 1024 * 1024;

        private readonly List<Chunk> chunks = [];
        private int current;
        private ulong offset;

        private struct Chunk
        {
            public VkBuffer Buffer;
            public VkDeviceMemory Memory;
            public byte* Mapped;
            public ulong Size;
        }

        public struct Slice
        {
            public VkBuffer Buffer;
            public ulong Offset;
            public byte* Data;
        }

        public Slice Allocate(ulong size, ulong alignment)
        {
            while (current < chunks.Count)
            {
                ulong aligned = VulkanMemory.Align(offset, alignment);
                if (aligned + size <= chunks[current].Size)
                {
                    offset = aligned + size;
                    return new() { Buffer = chunks[current].Buffer, Offset = aligned, Data = chunks[current].Mapped + aligned };
                }

                current++;
                offset = 0;
            }

            chunks.Add(CreateChunk(Math.Max(ChunkSize, size)));
            offset = size;
            return new() { Buffer = chunks[current].Buffer, Offset = 0, Data = chunks[current].Mapped };
        }

        private static Chunk CreateChunk(ulong size)
        {
            var api = VulkanDeviceManager.Api;
            VkBufferCreateInfo info = new()
            {
                SType = VkStructureType.BufferCreateInfo,
                Size = size.ToDeviceSize(),
                Usage = VkBufferUsageFlags.TransferSrcBit | VkBufferUsageFlags.UniformBufferBit,
                SharingMode = VkSharingMode.Exclusive,
            };
            VkBuffer buffer;
            api.CreateBuffer(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &buffer).Check();

            VkMemoryRequirements requirements;
            api.GetBufferMemoryRequirements(VulkanDeviceManager.Handle, buffer, &requirements);
            VkMemoryAllocateInfo allocate = new()
            {
                SType = VkStructureType.MemoryAllocateInfo,
                AllocationSize = requirements.Size,
                MemoryTypeIndex = VulkanDeviceManager.FindMemoryType(requirements.MemoryTypeBits, VkMemoryPropertyFlags.HostVisibleBit | VkMemoryPropertyFlags.HostCoherentBit),
            };
            VkDeviceMemory memory;
            api.AllocateMemory(VulkanDeviceManager.Handle, &allocate, (VkAllocationCallbacks*)null, &memory).Check();
            api.BindBufferMemory(VulkanDeviceManager.Handle, buffer, memory, default).Check();

            void* mapped;
            api.MapMemory(VulkanDeviceManager.Handle, memory, default, size.ToDeviceSize(), 0, &mapped).Check();
            return new() { Buffer = buffer, Memory = memory, Mapped = (byte*)mapped, Size = size };
        }

        public void Reset()
        {
            current = 0;
            offset = 0;
        }

        public void Dispose()
        {
            foreach (var chunk in chunks)
            {
                VulkanDeviceManager.Api.DestroyBuffer(VulkanDeviceManager.Handle, chunk.Buffer, (VkAllocationCallbacks*)null);
                VulkanDeviceManager.Api.FreeMemory(VulkanDeviceManager.Handle, chunk.Memory, (VkAllocationCallbacks*)null);
            }
            chunks.Clear();
        }
    }
}
