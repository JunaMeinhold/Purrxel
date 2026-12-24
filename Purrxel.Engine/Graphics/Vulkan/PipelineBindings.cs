namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    /// <summary>The push descriptor set layout of one pipeline.</summary>
    internal sealed unsafe class PipelineBindings : IDisposable
    {
        private VkDescriptorSetLayout setLayout;

        public ShaderBinding[] Bindings { get; }

        public VkPipelineLayout Layout { get; private set; }

        public PipelineBindings(IReadOnlyList<CompiledShader> shaders)
        {
            int count = 0;
            for (int i = 0; i < shaders.Count; i++)
            {
                count += shaders[i].Bindings.Count;
            }

            Bindings = new ShaderBinding[count];
            for (int i = 0, offset = 0; i < shaders.Count; i++)
            {
                shaders[i].Bindings.CopyTo(Bindings, offset);
                offset += shaders[i].Bindings.Count;
            }

            var api = VulkanDeviceManager.Api;
            var layoutBindings = stackalloc VkDescriptorSetLayoutBinding[count];
            for (int i = 0; i < count; i++)
            {
                layoutBindings[i] = new()
                {
                    Binding = Bindings[i].Binding,
                    DescriptorType = Bindings[i].Type,
                    DescriptorCount = 1,
                    StageFlags = Bindings[i].Stages,
                };
            }

            VkDescriptorSetLayoutCreateInfo setInfo = new()
            {
                SType = VkStructureType.DescriptorSetLayoutCreateInfo,
                Flags = VkDescriptorSetLayoutCreateFlags.PushDescriptorBit,
                BindingCount = (uint)count,
                PBindings = layoutBindings,
            };
            VkDescriptorSetLayout set;
            api.CreateDescriptorSetLayout(VulkanDeviceManager.Handle, &setInfo, (VkAllocationCallbacks*)null, &set).Check();
            setLayout = set;

            VkPipelineLayoutCreateInfo layoutInfo = new()
            {
                SType = VkStructureType.PipelineLayoutCreateInfo,
                SetLayoutCount = 1,
                PSetLayouts = &set,
            };
            VkPipelineLayout layout;
            api.CreatePipelineLayout(VulkanDeviceManager.Handle, &layoutInfo, (VkAllocationCallbacks*)null, &layout).Check();
            Layout = layout;
        }

        public void Dispose()
        {
            VulkanDeviceManager.Defer(new(DeletionKind.PipelineLayout, (ulong)Layout.Handle));
            VulkanDeviceManager.Defer(new(DeletionKind.DescriptorSetLayout, (ulong)setLayout.Handle));
        }
    }
}
