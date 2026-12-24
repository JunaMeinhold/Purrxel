namespace Purrxel.Engine.Graphics
{
    using Hexa.NET.Vulkan;
    using Purrxel.Engine.Graphics.Vulkan;
    using System.Numerics;
    using Viewport = Hexa.NET.Mathematics.Viewport;

    /// <summary>
    /// Immediate style recording into the current frame's command buffer. Rendering scopes are opened on the first
    /// draw and closed by anything that is not allowed inside one.
    /// </summary>
    public unsafe class GraphicsContext
    {
        private const int MaxTargets = 4;
        private const int MaxVertexBuffers = 8;

        private readonly RenderTargetView?[] targets = new RenderTargetView?[MaxTargets];
        private int targetCount;
        private DepthStencilView? depthTarget;
        private bool rendering;
        private VkRect2D renderArea;

        private Viewport viewport;
        private VkRect2D scissor;
        private VulkanPipelineState? lastState;

        private readonly (IBuffer? Buffer, uint Stride, uint Offset)[] vertexBuffers = new (IBuffer?, uint, uint)[MaxVertexBuffers];
        private IBuffer? indexBuffer;
        private Format indexFormat;
        private int indexOffset;

        private readonly Dictionary<IResource, UploadRing.Slice> mapped = [];
        private readonly Dictionary<IResource, ulong> mappedSizes = [];

        private static VkCommandBuffer Cmd => VulkanDeviceManager.CommandBuffer;

        private static Device Api => VulkanDeviceManager.Api;

        internal GraphicsPipelineState? GraphicsState { get; set; }

        internal ComputePipelineState? ComputeState { get; set; }

        public VkCommandBuffer NativeContext => Cmd;

        internal void ResetState()
        {
            rendering = false;
            transferring = false;
        }

        #region Synchronization

        private const ulong TransferStage = (ulong)VkPipelineStageFlagBits2.Stage2AllTransferBit;
        private const ulong TransferAccess = (ulong)VkAccessFlagBits2.Access2TransferReadBit | (ulong)VkAccessFlagBits2.Access2TransferWriteBit;
        private const ulong ShaderStages = (ulong)VkPipelineStageFlagBits2.Stage2VertexShaderBit | (ulong)VkPipelineStageFlagBits2.Stage2TessellationControlShaderBit | (ulong)VkPipelineStageFlagBits2.Stage2TessellationEvaluationShaderBit | (ulong)VkPipelineStageFlagBits2.Stage2GeometryShaderBit | (ulong)VkPipelineStageFlagBits2.Stage2FragmentShaderBit | (ulong)VkPipelineStageFlagBits2.Stage2ComputeShaderBit;
        private const ulong InputStages = (ulong)VkPipelineStageFlagBits2.Stage2DrawIndirectBit | (ulong)VkPipelineStageFlagBits2.Stage2VertexInputBit;
        private const ulong InputAccess = (ulong)VkAccessFlagBits2.Access2IndirectCommandReadBit | (ulong)VkAccessFlagBits2.Access2VertexAttributeReadBit | (ulong)VkAccessFlagBits2.Access2IndexReadBit;
        private const ulong ShaderReadAccess = (ulong)VkAccessFlagBits2.Access2UniformReadBit | (ulong)VkAccessFlagBits2.Access2ShaderReadBit;
        private const ulong AttachmentStages = (ulong)VkPipelineStageFlagBits2.Stage2EarlyFragmentTestsBit | (ulong)VkPipelineStageFlagBits2.Stage2LateFragmentTestsBit | (ulong)VkPipelineStageFlagBits2.Stage2ColorAttachmentOutputBit;
        private const ulong AttachmentWrite = (ulong)VkAccessFlagBits2.Access2ColorAttachmentWriteBit | (ulong)VkAccessFlagBits2.Access2DepthStencilAttachmentWriteBit;
        private const ulong AttachmentAccess = AttachmentWrite | (ulong)VkAccessFlagBits2.Access2ColorAttachmentReadBit | (ulong)VkAccessFlagBits2.Access2DepthStencilAttachmentReadBit;
        private const ulong StorageWrite = (ulong)VkAccessFlagBits2.Access2ShaderWriteBit;

        /// <summary>Resources written since the open transfer batch's last barrier.</summary>
        private readonly ulong[] transferWrites = new ulong[64];
        private int transferWriteCount;
        private bool transferring;

        private readonly VkImageMemoryBarrier2[] imageBarriers = new VkImageMemoryBarrier2[32];
        private int imageBarrierCount;

        private static void Barrier(ulong srcStages, ulong srcAccess, ulong dstStages, ulong dstAccess)
        {
            VkMemoryBarrier2 memory = new()
            {
                SType = VkStructureType.MemoryBarrier2,
                SrcStageMask = srcStages,
                SrcAccessMask = srcAccess,
                DstStageMask = dstStages,
                DstAccessMask = dstAccess,
            };
            VkDependencyInfo dependency = new()
            {
                SType = VkStructureType.DependencyInfo,
                MemoryBarrierCount = 1,
                PMemoryBarriers = &memory,
            };
            Api.CmdPipelineBarrier2(Cmd, &dependency);
        }

        /// <summary>Declares a use of an image and queues the barrier it needs, if any.</summary>
        internal void Use(GpuImage image, ulong stages, ulong access, bool writes)
        {
            ulong source = (stages & ~image.VisibleStages) != 0 ? image.WriteStages : 0;
            if (writes) source |= image.WriteStages | image.ReadStages;
            if (source != 0) QueueBarrier(image, source, image.WriteAccess, stages, access);

            if (writes)
            {
                image.WriteStages = stages;
                image.WriteAccess = access & (AttachmentWrite | StorageWrite);
                image.ReadStages = 0;
                image.VisibleStages = 0;
            }
            else
            {
                image.ReadStages |= stages;
                image.VisibleStages |= stages;
            }
        }

        private void QueueBarrier(GpuImage image, ulong srcStages, ulong srcAccess, ulong dstStages, ulong dstAccess)
        {
            if (imageBarrierCount == imageBarriers.Length)
            {
                EndRendering();
                FlushBarriers();
            }

            imageBarriers[imageBarrierCount++] = new()
            {
                SType = VkStructureType.ImageMemoryBarrier2,
                SrcStageMask = srcStages,
                SrcAccessMask = srcAccess,
                DstStageMask = dstStages,
                DstAccessMask = dstAccess,
                OldLayout = VkImageLayout.General,
                NewLayout = VkImageLayout.General,
                SrcQueueFamilyIndex = Hexa.NET.Vulkan.Vulkan.VK_QUEUE_FAMILY_IGNORED,
                DstQueueFamilyIndex = Hexa.NET.Vulkan.Vulkan.VK_QUEUE_FAMILY_IGNORED,
                Image = image.Handle,
                SubresourceRange = image.Range(),
            };
        }

        /// <summary>Records the queued barriers. Must be called outside a rendering pass.</summary>
        private void FlushBarriers()
        {
            if (imageBarrierCount == 0) return;

            fixed (VkImageMemoryBarrier2* barriers = imageBarriers)
            {
                VkDependencyInfo dependency = new()
                {
                    SType = VkStructureType.DependencyInfo,
                    ImageMemoryBarrierCount = (uint)imageBarrierCount,
                    PImageMemoryBarriers = barriers,
                };
                Api.CmdPipelineBarrier2(Cmd, &dependency);
            }
            imageBarrierCount = 0;
        }

        internal bool IsAttachment(GpuImage image)
        {
            for (int i = 0; i < targetCount; i++)
            {
                if (targets[i]!.Image == image) return true;
            }
            return depthTarget?.Image == image;
        }

        /// <summary>Call before a transfer that writes the image.</summary>
        internal void BeginTransfer(GpuImage image)
        {
            EndRendering();
            Use(image, TransferStage, TransferAccess, true);
            FlushBarriers();
            BeginTransfer((ulong)image.Handle.Handle);

            // EndTransfer makes transfer writes visible to every consumer.
            image.WriteStages = image.WriteAccess = image.ReadStages = image.VisibleStages = 0;
        }

        /// <summary>
        /// Call before a copy, clear or blit that writes <paramref name="target"/>. Consecutive transfers share one pair of barriers and may overlap.
        /// </summary>
        internal void BeginTransfer(ulong target)
        {
            EndRendering();

            if (!transferring)
            {
                Barrier(InputStages | ShaderStages | TransferStage, TransferAccess, TransferStage, TransferAccess);
                transferring = true;
                transferWriteCount = 0;
            }
            else if (transferWriteCount == transferWrites.Length || Array.IndexOf(transferWrites, target, 0, transferWriteCount) >= 0)
            {
                Barrier(TransferStage, TransferAccess, TransferStage, TransferAccess);
                transferWriteCount = 0;
            }

            transferWrites[transferWriteCount++] = target;
        }

        /// <summary>Makes the open transfer batch visible to whatever comes next.</summary>
        internal void EndTransfer()
        {
            if (!transferring) return;
            Barrier(TransferStage, TransferAccess, InputStages | ShaderStages | AttachmentStages, InputAccess | ShaderReadAccess | StorageWrite | AttachmentAccess);
            transferring = false;
        }

        internal static void TransitionImage(VkImage image, VkImageSubresourceRange range, VkImageLayout oldLayout, VkImageLayout newLayout, ulong srcStages, ulong srcAccess, ulong dstStages, ulong dstAccess)
        {
            VkImageMemoryBarrier2 barrier = new()
            {
                SType = VkStructureType.ImageMemoryBarrier2,
                SrcStageMask = srcStages,
                SrcAccessMask = srcAccess,
                DstStageMask = dstStages,
                DstAccessMask = dstAccess,
                OldLayout = oldLayout,
                NewLayout = newLayout,
                SrcQueueFamilyIndex = Hexa.NET.Vulkan.Vulkan.VK_QUEUE_FAMILY_IGNORED,
                DstQueueFamilyIndex = Hexa.NET.Vulkan.Vulkan.VK_QUEUE_FAMILY_IGNORED,
                Image = image,
                SubresourceRange = range,
            };
            VkDependencyInfo dependency = new()
            {
                SType = VkStructureType.DependencyInfo,
                ImageMemoryBarrierCount = 1,
                PImageMemoryBarriers = &barrier,
            };
            Api.CmdPipelineBarrier2(Cmd, &dependency);
        }

        /// <summary>Moves a new image to the general layout and zeroes it, as D3D does.</summary>
        internal void InitializeImage(GpuImage image)
        {
            BeginTransfer(image);
            TransitionImage(image.Handle, image.Range(), VkImageLayout.Undefined, VkImageLayout.General, TransferStage, 0, TransferStage, TransferAccess);
            var range = image.Range();
            if (image.IsDepth)
            {
                VkClearDepthStencilValue value = new() { Depth = 1 };
                Api.CmdClearDepthStencilImage(Cmd, image.Handle, VkImageLayout.General, &value, 1, &range);
            }
            else if ((int)image.Format < 131) // block compressed images cannot be cleared
            {
                VkClearColorValue value = default;
                Api.CmdClearColorImage(Cmd, image.Handle, VkImageLayout.General, &value, 1, &range);
            }
        }

        #endregion Synchronization

        #region Uploads

        internal void UploadBuffer(GpuBuffer target, ulong offset, void* data, ulong size)
        {
            if (size == 0) return;
            var slice = VulkanDeviceManager.Ring.Allocate(size, 16);
            System.Buffer.MemoryCopy(data, slice.Data, size, size);
            CopyToBuffer(slice, target, offset, size);
        }

        private void CopyToBuffer(UploadRing.Slice slice, GpuBuffer target, ulong offset, ulong size)
        {
            BeginTransfer((ulong)target.Handle.Handle);
            VkBufferCopy region = new() { SrcOffset = slice.Offset.ToDeviceSize(), DstOffset = offset.ToDeviceSize(), Size = size.ToDeviceSize() };
            Api.CmdCopyBuffer(Cmd, slice.Buffer, target.Handle, 1, &region);
        }

        internal void UploadImage(GpuImage target, int mip, int layer, void* data, ulong size)
        {
            var slice = VulkanDeviceManager.Ring.Allocate(size, 16);
            System.Buffer.MemoryCopy(data, slice.Data, size, size);
            CopyToImage(slice, target, mip, layer);
        }

        private void CopyToImage(UploadRing.Slice slice, GpuImage target, int mip, int layer, Box? region = null)
        {
            BeginTransfer(target);
            VkBufferImageCopy copy = new()
            {
                BufferOffset = slice.Offset.ToDeviceSize(),
                ImageSubresource = new()
                {
                    AspectMask = target.Aspect,
                    MipLevel = (uint)mip,
                    BaseArrayLayer = (uint)layer,
                    LayerCount = 1,
                },
                ImageExtent = new()
                {
                    Width = (uint)Math.Max(target.Width >> mip, 1),
                    Height = (uint)Math.Max(target.Height >> mip, 1),
                    Depth = (uint)Math.Max(target.Depth >> mip, 1),
                },
            };
            if (region is { } box)
            {
                copy.ImageOffset = new() { X = (int)box.Left, Y = (int)box.Top, Z = (int)box.Front };
                copy.ImageExtent = new() { Width = box.Right - box.Left, Height = box.Bottom - box.Top, Depth = box.Back - box.Front };
            }
            Api.CmdCopyBufferToImage(Cmd, slice.Buffer, target.Handle, VkImageLayout.General, 1, &copy);
        }

        /// <summary>Returns memory to write the new contents into; they are copied to the resource by <see cref="Unmap"/>.</summary>
        public MappedSubresource Map(IResource resource, int subresourceIndex, Map mode)
        {
            ulong size;
            uint rowPitch;
            switch (resource)
            {
                case Texture2D texture:
                    rowPitch = (uint)(texture.Width * BytesPerPixel(texture.Format));
                    size = (ulong)rowPitch * (ulong)texture.Height;
                    break;

                case IDeviceBuffer buffer:
                    size = buffer.Buffer.Size;
                    rowPitch = (uint)size;
                    break;

                default:
                    throw new NotSupportedException($"Cannot map {resource.GetType().Name}.");
            }

            var slice = VulkanDeviceManager.Ring.Allocate(size, 16);
            mapped.Add(resource, slice);
            mappedSizes.Add(resource, size);
            return new() { PData = slice.Data, RowPitch = rowPitch, DepthPitch = (uint)size };
        }

        public void Unmap(IResource resource, int subresourceIndex) => Unmap(resource, subresourceIndex, ulong.MaxValue);

        /// <param name="writtenBytes">Only this many bytes from the start are copied.</param>
        public void Unmap(IResource resource, int subresourceIndex, ulong writtenBytes)
        {
            if (!mapped.Remove(resource, out var slice) || !mappedSizes.Remove(resource, out var size)) return;

            if (resource is Texture2D texture)
            {
                CopyToImage(slice, texture.Image, 0, subresourceIndex);
            }
            else if (Math.Min(size, writtenBytes) != 0)
            {
                CopyToBuffer(slice, ((IDeviceBuffer)resource).Buffer, 0, Math.Min(size, writtenBytes));
            }
        }

        public void UpdateSubresource(IResource buffer, uint dstSubresource, Box* box, void* srcData, uint srcRowPitch, uint srcDepthPitch)
        {
            if (buffer is IDeviceBuffer device)
            {
                ulong start = box is not null ? box->Left : 0;
                ulong length = box is not null ? box->Right - box->Left : device.Buffer.Size;
                UploadBuffer(device.Buffer, start, srcData, length);
                return;
            }

            GpuImage image = buffer switch
            {
                Texture1D texture => texture.Image,
                Texture2D texture => texture.Image,
                Texture3D texture => texture.Image,
                _ => throw new NotSupportedException($"Cannot update {buffer.GetType().Name}."),
            };
            int mip = (int)dstSubresource % image.MipLevels;
            int layer = (int)dstSubresource / image.MipLevels;
            Box region = box is not null ? *box : new(0, 0, 0, (uint)Math.Max(image.Width >> mip, 1), (uint)Math.Max(image.Height >> mip, 1), (uint)Math.Max(image.Depth >> mip, 1));

            int rowSize = (int)(region.Right - region.Left) * BytesPerPixel((Format)image.Format);
            int rows = (int)(region.Bottom - region.Top);
            int depth = (int)(region.Back - region.Front);
            if (rowSize <= 0 || rows <= 0 || depth <= 0) return;

            var slice = VulkanDeviceManager.Ring.Allocate((ulong)rowSize * (ulong)rows * (ulong)depth, 16);
            for (int z = 0; z < depth; z++)
            {
                for (int y = 0; y < rows; y++)
                {
                    byte* source = (byte*)srcData + (long)z * srcDepthPitch + (long)y * srcRowPitch;
                    System.Buffer.MemoryCopy(source, (byte*)slice.Data + (z * rows + y) * rowSize, rowSize, rowSize);
                }
            }
            CopyToImage(slice, image, mip, layer, region);
        }

        public void Write(IBuffer buffer, void* value, int size) => Write(buffer, value, size, Vulkan.Map.WriteDiscard);

        public void Write(IBuffer buffer, void* value, int size, Map flags)
        {
            UploadBuffer(((IDeviceBuffer)buffer).Buffer, 0, value, (ulong)size);
        }

        public void Write<T>(IBuffer buffer, T value) where T : unmanaged => Write(buffer, &value, sizeof(T));

        public void Write<T>(IBuffer buffer, T* value, int size) where T : unmanaged => Write(buffer, (void*)value, size * sizeof(T));

        public void Write<T>(IBuffer buffer, T* value, int size, Map flags) where T : unmanaged => Write(buffer, (void*)value, size * sizeof(T), flags);

        internal static int BytesPerPixel(Format format) => format switch
        {
            Format.R32G32B32A32Float or Format.R32G32B32A32Uint or Format.R32G32B32A32Sint => 16,
            Format.R16G16B16A16Float or Format.R32G32Float or Format.R32G32Uint or Format.R32G32Sint => 8,
            Format.R8Unorm => 1,
            Format.R16Uint or Format.R16Float => 2,
            Format.R32G32B32Float or Format.R32G32B32Uint or Format.R32G32B32Sint => 12,
            _ => 4,
        };

        #endregion Uploads

        #region Targets

        public void ClearRenderTargetView(IRenderTargetView renderTargetView, Vector4 value)
        {
            var view = renderTargetView.RTV;
            BeginTransfer(view.Image!);
            VkClearColorValue color = default;
            *(Vector4*)&color = value;
            var range = view.Image!.Range(view.BaseLayer, view.LayerCount);
            Api.CmdClearColorImage(Cmd, view.Image.Handle, VkImageLayout.General, &color, 1, &range);
        }

        public void ClearDepthStencilView(IDepthStencilView depthStencilView, ClearFlag flags, float depth, byte stencil)
        {
            var view = depthStencilView.DSV;
            BeginTransfer(view.Image!);
            VkClearDepthStencilValue value = new() { Depth = depth, Stencil = stencil };
            var range = view.Image!.Range();
            Api.CmdClearDepthStencilImage(Cmd, view.Image.Handle, VkImageLayout.General, &value, 1, &range);
        }

        public void SetRenderTarget(IRenderTargetView? rtv, IDepthStencilView? dsv = null)
        {
            EndRendering();
            targetCount = rtv is null ? 0 : 1;
            targets[0] = rtv?.RTV;
            depthTarget = dsv?.DSV;
        }

        public void SetRenderTargets<T>(Span<T> rtvs, IDepthStencilView? dsv = null) where T : IRenderTargetView
        {
            EndRendering();
            targetCount = rtvs.Length;
            for (int i = 0; i < rtvs.Length; i++)
            {
                targets[i] = rtvs[i].RTV;
            }
            depthTarget = dsv?.DSV;
        }

        private void BeginRendering()
        {
            if (rendering) return;

            EndTransfer();
            for (int i = 0; i < targetCount; i++)
            {
                Use(targets[i]!.Image!, AttachmentStages, AttachmentAccess, true);
            }
            if (depthTarget is not null) Use(depthTarget.Image!, AttachmentStages, AttachmentAccess, true);
            FlushBarriers();

            uint width = uint.MaxValue, height = uint.MaxValue, layers = uint.MaxValue;
            var attachments = stackalloc VkRenderingAttachmentInfo[MaxTargets];
            for (int i = 0; i < targetCount; i++)
            {
                var view = targets[i]!;
                attachments[i] = Attachment(view);
                width = Math.Min(width, (uint)view.Width);
                height = Math.Min(height, (uint)view.Height);
                layers = Math.Min(layers, (uint)view.LayerCount);
            }

            VkRenderingAttachmentInfo depth = default;
            if (depthTarget is not null)
            {
                depth = Attachment(depthTarget);
                width = Math.Min(width, (uint)depthTarget.Width);
                height = Math.Min(height, (uint)depthTarget.Height);
                layers = Math.Min(layers, (uint)depthTarget.LayerCount);
            }

            renderArea = new() { Extent = new() { Width = width, Height = height } };
            VkRenderingInfo info = new()
            {
                SType = VkStructureType.RenderingInfo,
                RenderArea = renderArea,
                LayerCount = layers,
                ColorAttachmentCount = (uint)targetCount,
                PColorAttachments = attachments,
                PDepthAttachment = depthTarget is not null ? &depth : null,
            };
            Api.CmdBeginRendering(Cmd, &info);
            rendering = true;
        }

        private static VkRenderingAttachmentInfo Attachment(ResourceView view) => new()
        {
            SType = VkStructureType.RenderingAttachmentInfo,
            ImageView = view.AttachmentView,
            ImageLayout = VkImageLayout.General,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };

        public void EndRendering()
        {
            if (!rendering) return;
            Api.CmdEndRendering(Cmd);
            rendering = false;
        }

        #endregion Targets

        #region State

        public void SetViewport(Viewport viewport) => this.viewport = viewport;

        public void SetViewports(uint count, Viewport* viewports)
        {
            if (count > 1) throw new NotSupportedException("Only a single viewport is implemented.");
            viewport = count == 0 ? default : viewports[0];
        }

        public void SetScissorRect(int left, int top, int right, int bottom)
        {
            scissor = new()
            {
                Offset = new() { X = left, Y = top },
                Extent = new() { Width = (uint)Math.Max(right - left, 0), Height = (uint)Math.Max(bottom - top, 0) },
            };
        }

        public void SetPipelineState(VulkanPipelineState? state)
        {
            if (lastState == state) return;
            lastState?.UnsetState(this);
            state?.SetState(this);
            lastState = state;
        }

        public void SetGraphicsPipelineState(GraphicsPipelineState? pso) => SetPipelineState(pso);

        public void SetComputePipelineState(ComputePipelineState? pso) => SetPipelineState(pso);

        public void SetVertexBuffer(IBuffer? vertexBuffer, uint stride) => SetVertexBuffer(0, vertexBuffer, stride, 0);

        public void SetVertexBuffer(uint slot, IBuffer? vertexBuffer, uint stride) => SetVertexBuffer(slot, vertexBuffer, stride, 0);

        public void SetVertexBuffer(uint slot, IBuffer? vertexBuffer, uint stride, uint offset)
        {
            vertexBuffers[slot] = (vertexBuffer, stride, offset);
        }

        public void SetVertexBuffer(IBuffer? vertexBuffer, uint stride, uint offset) => SetVertexBuffer(0, vertexBuffer, stride, offset);

        public void SetVertexBuffers<T>(uint slot, Span<T> vertexBuffers, uint stride, uint offset) where T : IBuffer
        {
            for (int i = 0; i < vertexBuffers.Length; i++)
            {
                SetVertexBuffer(slot + (uint)i, vertexBuffers[i], stride, offset);
            }
        }

        public void SetIndexBuffer(IBuffer? indexBuffer, Format format, int offset)
        {
            this.indexBuffer = indexBuffer;
            indexFormat = format;
            indexOffset = offset;
        }

        public void ClearState()
        {
            EndRendering();
            targetCount = 0;
            depthTarget = null;
            lastState = null;
            GraphicsState = null;
            ComputeState = null;
            indexBuffer = null;
            Array.Clear(vertexBuffers);
        }

        #endregion State

        #region Draw

        private bool PrepareDraw()
        {
            var state = GraphicsState;
            if (state is null || !state.IsValid || (targetCount == 0 && depthTarget is null)) return false;
            if (viewport.Width <= 0 || viewport.Height <= 0) return false;

            state.Bindings.Declare(this, state.Layout, true);
            // A barrier cannot be recorded inside a pass.
            if (imageBarrierCount != 0) EndRendering();
            EndTransfer();
            FlushBarriers();
            BeginRendering();

            GraphicsPipelineState.TargetFormats formats = default;
            formats.Count = targetCount;
            if (targetCount > 0) formats.C0 = targets[0]!.Image!.Format;
            if (targetCount > 1) formats.C1 = targets[1]!.Image!.Format;
            if (targetCount > 2) formats.C2 = targets[2]!.Image!.Format;
            if (targetCount > 3) formats.C3 = targets[3]!.Image!.Format;
            formats.Depth = depthTarget?.Image!.Format ?? VkFormat.Undefined;

            var cmd = Cmd;
            Api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, state.GetPipeline(formats));

            // Negative height gives D3D's y-up clip space.
            VkViewport vp = new()
            {
                X = viewport.X,
                Y = viewport.Y + viewport.Height,
                Width = viewport.Width,
                Height = -viewport.Height,
                MinDepth = viewport.MinDepth,
                MaxDepth = viewport.MaxDepth,
            };
            Api.CmdSetViewport(cmd, 0, 1, &vp);
            VkRect2D rect = state.Description.Rasterizer.ScissorEnable ? scissor : renderArea;
            Api.CmdSetScissor(cmd, 0, 1, &rect);

            var blendFactor = state.BlendFactor;
            Api.CmdSetBlendConstants(cmd, &blendFactor);
            Api.CmdSetStencilReference(cmd, VkStencilFaceFlags.FrontAndBack, state.StencilRef);

            for (int i = 0; state.HasVertexInput && i < MaxVertexBuffers; i++)
            {
                var (buffer, stride, offset) = vertexBuffers[i];
                if (buffer is null) continue;
                var range = buffer.GetRange(0);
                VkBuffer handle = new((nint)range.Buffer);
                VkDeviceSize bufferOffset = (range.Offset + offset).ToDeviceSize();
                VkDeviceSize bufferStride = ((ulong)stride).ToDeviceSize();
                Api.CmdBindVertexBuffers2(cmd, (uint)i, 1, &handle, &bufferOffset, (VkDeviceSize*)null, &bufferStride);
            }

            state.Bindings.Push(cmd, VkPipelineBindPoint.Graphics, state.Layout);
            return true;
        }

        private bool BindIndexBuffer()
        {
            if (indexBuffer is null) return false;
            var range = indexBuffer.GetRange(0);
            Api.CmdBindIndexBuffer(Cmd, new VkBuffer((nint)range.Buffer), (range.Offset + (ulong)indexOffset).ToDeviceSize(), indexFormat == Format.R16Uint ? VkIndexType.Uint16 : VkIndexType.Uint32);
            return true;
        }

        public void DrawInstanced(uint vertexCount, uint instanceCount, uint vertexOffset, uint instanceOffset)
        {
            if (!PrepareDraw()) return;
            Api.CmdDraw(Cmd, vertexCount, instanceCount, vertexOffset, instanceOffset);
        }

        public void DrawIndexedInstanced(uint indexCount, uint instanceCount, uint indexOffset, int vertexOffset, uint instanceOffset)
        {
            if (!PrepareDraw() || !BindIndexBuffer()) return;
            Api.CmdDrawIndexed(Cmd, indexCount, instanceCount, indexOffset, vertexOffset, instanceOffset);
        }

        public void Dispatch(uint threadGroupCountX, uint threadGroupCountY, uint threadGroupCountZ)
        {
            if (!PrepareDispatch()) return;
            Api.CmdDispatch(Cmd, threadGroupCountX, threadGroupCountY, threadGroupCountZ);
        }

        private static VkBuffer Handle(IBuffer buffer, out ulong offset)
        {
            var range = buffer.GetRange(0);
            offset = range.Offset;
            return new((nint)range.Buffer);
        }

        public void DrawInstancedIndirect(IBuffer bufferForArgs, uint alignedByteOffsetForArgs)
        {
            if (!PrepareDraw()) return;
            var buffer = Handle(bufferForArgs, out var offset);
            Api.CmdDrawIndirect(Cmd, buffer, (offset + alignedByteOffsetForArgs).ToDeviceSize(), 1, 16);
        }

        /// <param name="bufferForArgs">A <c>VkBuffer</c> handle.</param>
        public void DrawInstancedIndirect(void* bufferForArgs, uint alignedByteOffsetForArgs)
        {
            if (!PrepareDraw()) return;
            Api.CmdDrawIndirect(Cmd, new VkBuffer((nint)bufferForArgs), ((ulong)alignedByteOffsetForArgs).ToDeviceSize(), 1, 16);
        }

        public void DrawIndexedInstancedIndirect(IBuffer bufferForArgs, uint alignedByteOffsetForArgs)
        {
            if (!PrepareDraw() || !BindIndexBuffer()) return;
            var buffer = Handle(bufferForArgs, out var offset);
            Api.CmdDrawIndexedIndirect(Cmd, buffer, (offset + alignedByteOffsetForArgs).ToDeviceSize(), 1, 20);
        }

        /// <param name="bufferForArgs">A <c>VkBuffer</c> handle.</param>
        public void DrawIndexedInstancedIndirect(void* bufferForArgs, uint alignedByteOffsetForArgs)
        {
            if (!PrepareDraw() || !BindIndexBuffer()) return;
            Api.CmdDrawIndexedIndirect(Cmd, new VkBuffer((nint)bufferForArgs), ((ulong)alignedByteOffsetForArgs).ToDeviceSize(), 1, 20);
        }

        private bool PrepareDispatch()
        {
            var state = ComputeState;
            if (state is null || !state.IsValid) return false;
            EndRendering();
            EndTransfer();
            state.Bindings.Declare(this, state.Layout, false);
            FlushBarriers();
            Api.CmdBindPipeline(Cmd, VkPipelineBindPoint.Compute, state.Handle);
            state.Bindings.Push(Cmd, VkPipelineBindPoint.Compute, state.Layout);
            return true;
        }

        public void DispatchIndirect(IBuffer dispatchArgs, uint offset)
        {
            if (!PrepareDispatch()) return;
            var buffer = Handle(dispatchArgs, out var start);
            Api.CmdDispatchIndirect(Cmd, buffer, (start + offset).ToDeviceSize());
        }

        /// <summary>Renders something that records its own commands (ImGui) into the current targets.</summary>
        public void RecordInRendering(Action<VkCommandBuffer> record)
        {
            if (targetCount == 0) return;
            // What it samples is unknown here, so every earlier GPU write is made visible to fragment shaders.
            EndRendering();
            EndTransfer();
            Barrier(AttachmentStages | (ulong)VkPipelineStageFlagBits2.Stage2ComputeShaderBit, AttachmentWrite | StorageWrite, (ulong)VkPipelineStageFlagBits2.Stage2FragmentShaderBit, ShaderReadAccess);
            BeginRendering();
            record(Cmd);
        }

        #endregion Draw
    }
}
