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
}
