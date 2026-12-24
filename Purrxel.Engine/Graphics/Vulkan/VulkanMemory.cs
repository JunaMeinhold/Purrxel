namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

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
            if (block is null) return;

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
}
