namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    public unsafe struct Allocation
    {
        public VkDeviceMemory Memory;
        public ulong Offset;
        public ulong Size;
        internal VulkanMemory.Block Block;
    }

    /// <summary>
    /// Sub-allocates device memory. Vulkan caps the number of allocations, and a streamed world owns far more buffers than that.
    /// </summary>
    public static unsafe class VulkanMemory
    {
        private const ulong BlockSize = 64 * 1024 * 1024;

        private static readonly List<Block> blocks = [];
        private static readonly Lock _lock = new();

        internal class Block
        {
            public VkDeviceMemory Memory;
            public ulong Size;
            public uint Type;
            public bool ForImages;
            public readonly List<(ulong Offset, ulong Size)> Free = [];
        }

        public static Allocation Allocate(VkMemoryRequirements requirements, bool forImage)
        {
            uint type = VulkanDeviceManager.FindMemoryType(requirements.MemoryTypeBits, VkMemoryPropertyFlags.DeviceLocalBit);
            ulong alignment = Math.Max(requirements.Alignment.Value, 256);
            ulong size = Align(requirements.Size.Value, 256);

            lock (_lock)
            {
                foreach (var block in blocks)
                {
                    if (block.Type == type && block.ForImages == forImage && TryAllocate(block, size, alignment, out var result))
                    {
                        return result;
                    }
                }

                var newBlock = new Block { Size = Math.Max(BlockSize, size), Type = type, ForImages = forImage };
                VkMemoryAllocateInfo info = new()
                {
                    SType = VkStructureType.MemoryAllocateInfo,
                    AllocationSize = newBlock.Size.ToDeviceSize(),
                    MemoryTypeIndex = type,
                };
                VkDeviceMemory memory;
                VulkanDeviceManager.Api.AllocateMemory(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &memory).Check();
                newBlock.Memory = memory;
                newBlock.Free.Add((0, newBlock.Size));
                blocks.Add(newBlock);
                TryAllocate(newBlock, size, alignment, out var allocation);
                return allocation;
            }
        }

        private static bool TryAllocate(Block block, ulong size, ulong alignment, out Allocation allocation)
        {
            for (int i = 0; i < block.Free.Count; i++)
            {
                var (offset, length) = block.Free[i];
                ulong aligned = Align(offset, alignment);
                ulong padding = aligned - offset;
                if (length < padding + size) continue;

                block.Free.RemoveAt(i);
                ulong rest = length - padding - size;
                if (rest > 0) block.Free.Insert(i, (aligned + size, rest));
                if (padding > 0) block.Free.Insert(i, (offset, padding));

                allocation = new() { Memory = block.Memory, Offset = aligned, Size = size, Block = block };
                return true;
            }

            allocation = default;
            return false;
        }

        public static void Free(Allocation allocation)
        {
            var block = allocation.Block;
            if (block == null) return;

            lock (_lock)
            {
                int i = 0;
                while (i < block.Free.Count && block.Free[i].Offset < allocation.Offset) i++;
                block.Free.Insert(i, (allocation.Offset, allocation.Size));

                if (i + 1 < block.Free.Count && block.Free[i].Offset + block.Free[i].Size == block.Free[i + 1].Offset)
                {
                    block.Free[i] = (block.Free[i].Offset, block.Free[i].Size + block.Free[i + 1].Size);
                    block.Free.RemoveAt(i + 1);
                }

                if (i > 0 && block.Free[i - 1].Offset + block.Free[i - 1].Size == block.Free[i].Offset)
                {
                    block.Free[i - 1] = (block.Free[i - 1].Offset, block.Free[i - 1].Size + block.Free[i].Size);
                    block.Free.RemoveAt(i);
                }
            }
        }

        public static ulong Align(ulong value, ulong alignment) => (value + alignment - 1) / alignment * alignment;

        public static void Dispose()
        {
            foreach (var block in blocks)
            {
                VulkanDeviceManager.Api.FreeMemory(VulkanDeviceManager.Handle, block.Memory, (VkAllocationCallbacks*)null);
            }
            blocks.Clear();
        }
    }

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
