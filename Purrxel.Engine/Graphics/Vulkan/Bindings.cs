namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    /// <summary>Resources bound by shader variable name.</summary>
    public class ResourceBindingList
    {
        private readonly Dictionary<string, object> values = [];

        public void SetSRV(string name, IShaderResourceView? srv) => Set(name, srv);

        public void SetUAV(string name, IUnorderedAccessView? uav) => Set(name, uav);

        public void SetCBV(string name, IBuffer? cbv) => Set(name, cbv);

        public void SetSampler(string name, ISamplerState? sampler) => Set(name, sampler);

        private void Set(string name, object? value)
        {
            if (value == null)
            {
                values.Remove(name);
            }
            else
            {
                values[name] = value;
            }
        }

        internal object? Find(string name) => values.GetValueOrDefault(name) ?? GlobalResourceList.Find(name);
    }

    /// <summary>Bindings shared by every pipeline. A pipeline's own bindings take precedence.</summary>
    public static class GlobalResourceList
    {
        private static readonly ResourceMap values = new();

        public static void SetSRV(string name, IShaderResourceView? srv) => values.Set(name, srv);

        public static void SetUAV(string name, IUnorderedAccessView? uav) => values.Set(name, uav);

        public static void SetCBV(string name, IBuffer? cbv) => values.Set(name, cbv);

        public static void SetSampler(string name, ISamplerState? sampler) => values.Set(name, sampler);

        internal static object? Find(string name) => values.Get(name);

        private class ResourceMap
        {
            private readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> map = [];

            public void Set(string name, object? value)
            {
                if (value == null)
                {
                    map.TryRemove(name, out _);
                }
                else
                {
                    map[name] = value;
                }
            }

            public object? Get(string name) => map.GetValueOrDefault(name);
        }
    }

    /// <summary>The push descriptor set layout of one pipeline.</summary>
    internal sealed unsafe class PipelineBindings : IDisposable
    {
        private readonly ShaderBinding[] bindings;
        private VkDescriptorSetLayout setLayout;

        public VkPipelineLayout Layout { get; private set; }

        public PipelineBindings(IEnumerable<CompiledShader> shaders)
        {
            bindings = [.. shaders.SelectMany(s => s.Bindings)];
            var api = VulkanDeviceManager.Api;

            var layoutBindings = stackalloc VkDescriptorSetLayoutBinding[bindings.Length];
            for (int i = 0; i < bindings.Length; i++)
            {
                layoutBindings[i] = new()
                {
                    Binding = bindings[i].Binding,
                    DescriptorType = bindings[i].Type,
                    DescriptorCount = 1,
                    StageFlags = bindings[i].Stages,
                };
            }

            VkDescriptorSetLayoutCreateInfo setInfo = new()
            {
                SType = VkStructureType.DescriptorSetLayoutCreateInfo,
                Flags = VkDescriptorSetLayoutCreateFlags.PushDescriptorBit,
                BindingCount = (uint)bindings.Length,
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

        public void Push(VkCommandBuffer commandBuffer, VkPipelineBindPoint bindPoint, ResourceBindingList list)
        {
            int count = bindings.Length;
            if (count == 0) return;

            var writes = stackalloc VkWriteDescriptorSet[count];
            var images = stackalloc VkDescriptorImageInfo[count];
            var buffers = stackalloc VkDescriptorBufferInfo[count];

            for (int i = 0; i < count; i++)
            {
                var binding = bindings[i];
                object? value = list.Find(binding.Name);
                images[i] = default;
                buffers[i] = new() { Range = ulong.MaxValue.ToDeviceSize() };
                writes[i] = new()
                {
                    SType = VkStructureType.WriteDescriptorSet,
                    DstBinding = binding.Binding,
                    DescriptorCount = 1,
                    DescriptorType = binding.Type,
                };

                switch (binding.Type)
                {
                    case VkDescriptorType.Sampler:
                        var sampler = value as ISamplerState ?? SamplerState.Default;
                        images[i].Sampler = new VkSampler((nint)sampler.Handle);
                        writes[i].PImageInfo = &images[i];
                        break;

                    case VkDescriptorType.SampledImage:
                        var srv = (value as IShaderResourceView)?.SRV;
                        images[i].ImageLayout = VkImageLayout.General;
                        if (srv?.Image != null && srv.Image.Handle.Handle != 0)
                        {
                            int layers = binding.ViewType switch
                            {
                                VkImageViewType.Type2DArray or VkImageViewType.Type1DArray or VkImageViewType.CubeArray => srv.LayerCount,
                                VkImageViewType.Cube => 6,
                                _ => 1,
                            };
                            images[i].ImageView = srv.Image.GetView(binding.ViewType, srv.BaseLayer, layers);
                        }
                        writes[i].PImageInfo = &images[i];
                        break;

                    case VkDescriptorType.StorageImage:
                        var uav = (value as IUnorderedAccessView)?.UAV;
                        images[i].ImageLayout = VkImageLayout.General;
                        if (uav?.Image != null && uav.Image.Handle.Handle != 0)
                        {
                            int layers = binding.ViewType == VkImageViewType.Type2DArray ? uav.LayerCount : 1;
                            images[i].ImageView = uav.Image.GetView(binding.ViewType, uav.BaseLayer, layers);
                        }
                        writes[i].PImageInfo = &images[i];
                        break;

                    case VkDescriptorType.UniformBuffer:
                    case VkDescriptorType.StorageBuffer:
                        var buffer = value as IBuffer ?? (value as IShaderResourceView)?.SRV.Buffer;
                        if (buffer != null)
                        {
                            var range = buffer.GetRange(binding.BlockSize);
                            buffers[i] = new() { Buffer = new VkBuffer((nint)range.Buffer), Offset = range.Offset.ToDeviceSize(), Range = range.Size.ToDeviceSize() };
                        }
                        writes[i].PBufferInfo = &buffers[i];
                        break;

                    default:
                        throw new NotSupportedException($"Descriptor type {binding.Type} of {binding.Name} is not supported.");
                }
            }

            VulkanDeviceManager.PushDescriptorApi.CmdPushDescriptorSetKHR(commandBuffer, bindPoint, Layout, 0, (uint)count, writes);
        }

        public void Dispose()
        {
            var layout = Layout;
            var set = setLayout;
            VulkanDeviceManager.Defer(() =>
            {
                VulkanDeviceManager.Api.DestroyPipelineLayout(VulkanDeviceManager.Handle, layout, (VkAllocationCallbacks*)null);
                VulkanDeviceManager.Api.DestroyDescriptorSetLayout(VulkanDeviceManager.Handle, set, (VkAllocationCallbacks*)null);
            });
        }
    }
}
