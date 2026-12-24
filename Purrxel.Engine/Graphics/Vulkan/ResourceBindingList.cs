namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using static Hexa.NET.Utilities.Utils;

    /// <summary>
    /// Resources bound by shader variable name. The table is built when the pipeline compiles, so a draw does no lookups.
    /// </summary>
    public sealed unsafe class ResourceBindingList : IDisposable
    {
        private PipelineBindings? layout;
        private BindingSlot[] slots = [];
        private BindingName* buckets;
        private int bucketCount;
        private VkWriteDescriptorSet* writes;
        private VkDescriptorImageInfo* images;
        private VkDescriptorBufferInfo* buffers;

        public void SetSRV(string name, IShaderResourceView? srv) => Set(name, srv);

        public void SetUAV(string name, IUnorderedAccessView? uav) => Set(name, uav);

        public void SetCBV(string name, IBuffer? cbv) => Set(name, cbv);

        public void SetSampler(string name, ISamplerState? sampler) => Set(name, sampler);

        private void Set(string name, object? value)
        {
            for (int i = FindHead(name); i >= 0; i = slots[i].Next)
            {
                Write(i, value);
            }
        }

        internal void GlobalChanged(string name, object? oldValue, object? value)
        {
            for (int i = FindHead(name); i >= 0; i = slots[i].Next)
            {
                // A slot holding something else was overwritten locally.
                if (slots[i].Value == oldValue)
                {
                    Write(i, value);
                }
            }
        }

        private int FindHead(string name)
        {
            if (bucketCount == 0) return -1;

            fixed (char* pName = name)
            {
                var entry = Find(pName, name.Length, (uint)name.GetHashCode());
                return entry != null && entry->Name != null ? entry->Head : -1;
            }
        }

        /// <summary>The bucket holding the name, else the empty bucket it belongs in, else null when full.</summary>
        private BindingName* Find(char* name, int length, uint hash)
        {
            int index = (int)(hash % (uint)bucketCount);
            for (int i = 0; i < bucketCount; i++)
            {
                var entry = &buckets[index];
                if (entry->Name == null) return entry;
                if (entry->Hash == hash && new ReadOnlySpan<char>(entry->Name, entry->Length).SequenceEqual(new ReadOnlySpan<char>(name, length))) return entry;

                index++;
                if (index == bucketCount)
                {
                    index = 0;
                }
            }

            return null;
        }

        private void Write(int index, object? value)
        {
            ref var slot = ref slots[index];
            slot.Value = value;
            slot.Image = null;
            images[index] = new() { ImageLayout = VkImageLayout.General };
            buffers[index] = new() { Range = ulong.MaxValue.ToDeviceSize() };

            if (slot.Binding.Type == VkDescriptorType.Sampler)
            {
                var sampler = value as ISamplerState ?? SamplerState.Default;
                images[index].Sampler = new VkSampler((nint)sampler.Handle);
            }
        }

        /// <summary>Builds the slot table for a newly compiled pipeline.</summary>
        internal void Build(PipelineBindings target)
        {
            Release();
            layout = target;

            var bindings = target.Bindings;
            int count = bindings.Length;
            slots = new BindingSlot[count];
            writes = AllocT<VkWriteDescriptorSet>(count);
            images = AllocT<VkDescriptorImageInfo>(count);
            buffers = AllocT<VkDescriptorBufferInfo>(count);
            bucketCount = count;
            buckets = AllocT<BindingName>(count);
            ZeroMemoryT(buckets, count);

            for (int i = 0; i < count; i++)
            {
                var binding = bindings[i];
                slots[i].Binding = binding;
                Insert(binding.Name, i);

                writes[i] = new()
                {
                    SType = VkStructureType.WriteDescriptorSet,
                    DstBinding = binding.Binding,
                    DescriptorCount = 1,
                    DescriptorType = binding.Type,
                };

                switch (binding.Type)
                {
                    case VkDescriptorType.UniformBuffer:
                    case VkDescriptorType.StorageBuffer:
                        writes[i].PBufferInfo = &buffers[i];
                        break;

                    default:
                        writes[i].PImageInfo = &images[i];
                        break;
                }

                Write(i, null);
            }

            GlobalResourceList.Attach(this);
        }

        private void Insert(string name, int slot)
        {
            uint hash = (uint)name.GetHashCode();
            fixed (char* pName = name)
            {
                var entry = Find(pName, name.Length, hash);
                if (entry->Name == null)
                {
                    entry->Name = AllocT<char>(name.Length);
                    name.CopyTo(new Span<char>(entry->Name, name.Length));
                    entry->Length = name.Length;
                    entry->Hash = hash;
                    entry->Head = -1;
                }

                slots[slot].Next = entry->Head;
                entry->Head = slot;
            }
        }

        /// <summary>Tells the context which images the next draw or dispatch touches.</summary>
        internal void Declare(GraphicsContext context, PipelineBindings target, bool graphics)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                ref var slot = ref slots[i];
                bool storage = slot.Binding.Type == VkDescriptorType.StorageImage;
                if (!storage && slot.Binding.Type != VkDescriptorType.SampledImage) continue;

                var image = Alive(storage ? (slot.Value as IUnorderedAccessView)?.UAV.Image : (slot.Value as IShaderResourceView)?.SRV.Image);
                // Reading a bound attachment (depth) is a feedback loop, not a dependency between passes.
                if (image is null || (graphics && context.IsAttachment(image))) continue;

                // Draws within one pass may overlap their storage writes, as UAV writes do in D3D.
                bool writes = storage && !(graphics && image.ReadStages == 0 && image.WriteStages == Stages(slot.Binding.Stages));
                ulong access = storage ? (ulong)VkAccessFlagBits2.Access2ShaderReadBit | (ulong)VkAccessFlagBits2.Access2ShaderWriteBit : (ulong)VkAccessFlagBits2.Access2ShaderReadBit;
                context.Use(image, Stages(slot.Binding.Stages), access, writes);
            }
        }

        private static ulong Stages(VkShaderStageFlags stages)
        {
            ulong result = 0;
            if ((stages & VkShaderStageFlags.VertexBit) != 0) result |= (ulong)VkPipelineStageFlagBits2.Stage2VertexShaderBit;
            if ((stages & VkShaderStageFlags.TessellationControlBit) != 0) result |= (ulong)VkPipelineStageFlagBits2.Stage2TessellationControlShaderBit;
            if ((stages & VkShaderStageFlags.TessellationEvaluationBit) != 0) result |= (ulong)VkPipelineStageFlagBits2.Stage2TessellationEvaluationShaderBit;
            if ((stages & VkShaderStageFlags.GeometryBit) != 0) result |= (ulong)VkPipelineStageFlagBits2.Stage2GeometryShaderBit;
            if ((stages & VkShaderStageFlags.FragmentBit) != 0) result |= (ulong)VkPipelineStageFlagBits2.Stage2FragmentShaderBit;
            if ((stages & VkShaderStageFlags.ComputeBit) != 0) result |= (ulong)VkPipelineStageFlagBits2.Stage2ComputeShaderBit;
            return result;
        }

        internal void Push(VkCommandBuffer commandBuffer, VkPipelineBindPoint bindPoint, PipelineBindings target)
        {
            int count = slots.Length;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                ref var slot = ref slots[i];
                switch (slot.Binding.Type)
                {
                    case VkDescriptorType.SampledImage:
                        var srv = (slot.Value as IShaderResourceView)?.SRV;
                        var sampled = Alive(srv?.Image);
                        if (sampled != slot.Image)
                        {
                            slot.Image = sampled;
                            int layers = slot.Binding.ViewType switch
                            {
                                VkImageViewType.Type2DArray or VkImageViewType.Type1DArray or VkImageViewType.CubeArray => srv?.LayerCount ?? 1,
                                VkImageViewType.Cube => 6,
                                _ => 1,
                            };
                            images[i].ImageView = sampled is null ? default : sampled.GetView(slot.Binding.ViewType, srv!.BaseLayer, layers);
                        }
                        break;

                    case VkDescriptorType.StorageImage:
                        var uav = (slot.Value as IUnorderedAccessView)?.UAV;
                        var storage = Alive(uav?.Image);
                        if (storage != slot.Image)
                        {
                            slot.Image = storage;
                            int layers = slot.Binding.ViewType == VkImageViewType.Type2DArray ? uav?.LayerCount ?? 1 : 1;
                            images[i].ImageView = storage is null ? default : storage.GetView(slot.Binding.ViewType, uav!.BaseLayer, layers);
                        }
                        break;

                    case VkDescriptorType.UniformBuffer:
                    case VkDescriptorType.StorageBuffer:
                        // Constant buffers move to a new place in the upload ring every frame.
                        var buffer = slot.Value as IBuffer ?? (slot.Value as IShaderResourceView)?.SRV.Buffer;
                        if (buffer is not null)
                        {
                            var range = buffer.GetRange(slot.Binding.BlockSize);
                            buffers[i] = new() { Buffer = new VkBuffer((nint)range.Buffer), Offset = range.Offset.ToDeviceSize(), Range = range.Size.ToDeviceSize() };
                        }
                        break;
                }
            }

            VulkanDeviceManager.PushDescriptorApi.CmdPushDescriptorSetKHR(commandBuffer, bindPoint, target.Layout, 0, (uint)count, writes);
        }

        private static GpuImage? Alive(GpuImage? image) => image is not null && image.Handle.Handle != 0 ? image : null;

        private void Release()
        {
            for (int i = 0; i < bucketCount; i++)
            {
                if (buckets[i].Name != null) Free(buckets[i].Name);
            }
            if (buckets != null) Free(buckets);
            buckets = null;
            bucketCount = 0;
            slots = [];
            layout = null;
            if (writes is null) return;

            Free(writes);
            Free(images);
            Free(buffers);
            writes = null;
        }

        public void Dispose()
        {
            GlobalResourceList.Detach(this);
            Release();
        }
    }
}
