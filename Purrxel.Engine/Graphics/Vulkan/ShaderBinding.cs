namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    public struct ShaderBinding
    {
        public string Name;
        public uint Binding;
        public VkDescriptorType Type;
        public VkShaderStageFlags Stages;
        public VkImageViewType ViewType;
        public uint BlockSize;

        public ShaderBinding(string name, uint binding, VkDescriptorType type, VkShaderStageFlags stages, VkImageViewType viewType, uint blockSize)
        {
            Name = name;
            Binding = binding;
            Type = type;
            Stages = stages;
            ViewType = viewType;
            BlockSize = blockSize;
        }
    }
}
