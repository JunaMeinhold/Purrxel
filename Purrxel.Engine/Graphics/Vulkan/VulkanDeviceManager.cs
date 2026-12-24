namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using Hexa.NET.Vulkan.EXT;
    using Hexa.NET.Vulkan.KHR;
    using System.Runtime.InteropServices;

    public static unsafe class VulkanDeviceManager
    {
        public const int FramesInFlight = 2;

        public static Device Api { get; private set; } = null!;

        public static VkDevice Handle { get; private set; }

        public static VkQueue Queue { get; private set; }

        public static VKKHRSwapchain SwapchainApi { get; private set; } = null!;

        public static VKKHRPushDescriptor PushDescriptorApi { get; private set; } = null!;

        public static GraphicsContext GraphicsContext { get; private set; } = null!;

        public static float MaxAnisotropy { get; private set; }

        public static ulong UniformAlignment { get; private set; }

        public static ulong StorageAlignment { get; private set; }

        private static VkPhysicalDeviceMemoryProperties memoryProperties;
        private static VkCommandPool commandPool;
        private static readonly Frame[] frames = new Frame[FramesInFlight];
        private static int frameIndex;
        private static readonly Lock deletionLock = new();

        /// <summary>Increments every time a command buffer is submitted; transient allocations expire with it.</summary>
        public static ulong FrameNumber { get; private set; } = 1;

        public static VkCommandBuffer CommandBuffer => frames[frameIndex].CommandBuffer;

        public static VkSemaphore AcquireSemaphore => frames[frameIndex].AcquireSemaphore;

        public static UploadRing Ring => frames[frameIndex].Ring;

        private class Frame
        {
            public VkCommandBuffer CommandBuffer;
            public VkFence Fence;
            public VkSemaphore AcquireSemaphore;
            public readonly UploadRing Ring = new();
            public readonly List<Deletion> Deletions = new(1024);
        }

        public static void InitializeDevice(VkPhysicalDevice adapter)
        {
            CreateDevice(adapter);
            CreateFrames();
            GraphicsContext = new();
            BeginFrame();
        }

        public static void ResizeBegin()
        {
            // Delete all references to SwapChainBuffers.
            GraphicsContext.ClearState();
            WaitIdle();
        }

        public static void ResizeEnd()
        {
        }

        public static void Initialize()
        {
        }

        private static void CreateDevice(VkPhysicalDevice adapter)
        {
            VkPhysicalDeviceProperties props;
            VulkanInstanceManager.Instance.GetPhysicalDeviceProperties(adapter, &props);
            MaxAnisotropy = props.Limits.MaxSamplerAnisotropy;
            UniformAlignment = Math.Max(props.Limits.MinUniformBufferOffsetAlignment.Value, 16);
            StorageAlignment = Math.Max(props.Limits.MinStorageBufferOffsetAlignment.Value, 16);

            VkPhysicalDeviceMemoryProperties memory;
            VulkanInstanceManager.Instance.GetPhysicalDeviceMemoryProperties(adapter, &memory);
            memoryProperties = memory;

            float priority = 1;
            VkDeviceQueueCreateInfo queueInfo = new()
            {
                SType = VkStructureType.DeviceQueueCreateInfo,
                QueueFamilyIndex = VulkanInstanceManager.QueueFamily,
                QueueCount = 1,
                PQueuePriorities = &priority,
            };

            VkPhysicalDeviceRobustness2FeaturesEXT robustness = new()
            {
                SType = VkStructureType.PhysicalDeviceRobustness2FeaturesExt,
                NullDescriptor = true,
            };
            VkPhysicalDeviceVulkan13Features features13 = new()
            {
                SType = VkStructureType.PhysicalDeviceVulkan13Features,
                PNext = &robustness,
                DynamicRendering = true,
                Synchronization2 = true,
                ShaderDemoteToHelperInvocation = true,
            };
            VkPhysicalDeviceVulkan12Features features12 = new()
            {
                SType = VkStructureType.PhysicalDeviceVulkan12Features,
                PNext = &features13,
                ScalarBlockLayout = true, // structured buffers keep the D3D packing
            };
            VkPhysicalDeviceVulkan11Features features11 = new()
            {
                SType = VkStructureType.PhysicalDeviceVulkan11Features,
                PNext = &features12,
                ShaderDrawParameters = true,
            };
            VkPhysicalDeviceFeatures2 features = new()
            {
                SType = VkStructureType.PhysicalDeviceFeatures2,
                PNext = &features11,
                Features = new()
                {
                    GeometryShader = true,
                    DepthClamp = true,
                    DepthBiasClamp = true,
                    DualSrcBlend = true,
                    TessellationShader = true,
                    SamplerAnisotropy = true,
                    FillModeNonSolid = true,
                    IndependentBlend = true,
                    ImageCubeArray = true,
                    ShaderStorageImageReadWithoutFormat = true,
                    ShaderStorageImageWriteWithoutFormat = true,
                },
            };

            // u8 literals live in static data, so the pointers outlive the fixed blocks.
            byte** extensions = stackalloc byte*[3];
            fixed (byte* swapchain = "VK_KHR_swapchain"u8) extensions[0] = swapchain;
            fixed (byte* pushDescriptor = "VK_KHR_push_descriptor"u8) extensions[1] = pushDescriptor;
            fixed (byte* robustness2Name = "VK_EXT_robustness2"u8) extensions[2] = robustness2Name;

            VkDeviceCreateInfo info = new()
            {
                SType = VkStructureType.DeviceCreateInfo,
                PNext = &features,
                QueueCreateInfoCount = 1,
                PQueueCreateInfos = &queueInfo,
                EnabledExtensionCount = 3,
                PpEnabledExtensionNames = extensions,
            };

            VkDevice device;
            VulkanInstanceManager.Instance.CreateDevice(adapter, &info, (VkAllocationCallbacks*)null, &device).Check();
            Handle = device;
            Api = new(device, null, true, VulkanInstanceManager.InstanceHandle);

            SwapchainApi = Api.GetExtension<VKKHRSwapchain>();
            PushDescriptorApi = Api.GetExtension<VKKHRPushDescriptor>();

            VkQueue queue;
            Api.GetDeviceQueue(Handle, VulkanInstanceManager.QueueFamily, 0, &queue);
            Queue = queue;
        }

        private static void CreateFrames()
        {
            VkCommandPoolCreateInfo poolInfo = new()
            {
                SType = VkStructureType.CommandPoolCreateInfo,
                Flags = VkCommandPoolCreateFlags.ResetCommandBufferBit,
                QueueFamilyIndex = VulkanInstanceManager.QueueFamily,
            };
            VkCommandPool pool;
            Api.CreateCommandPool(Handle, &poolInfo, (VkAllocationCallbacks*)null, &pool).Check();
            commandPool = pool;

            for (int i = 0; i < FramesInFlight; i++)
            {
                Frame frame = new();
                VkCommandBufferAllocateInfo allocate = new()
                {
                    SType = VkStructureType.CommandBufferAllocateInfo,
                    CommandPool = commandPool,
                    Level = VkCommandBufferLevel.Primary,
                    CommandBufferCount = 1,
                };
                VkCommandBuffer commandBuffer;
                Api.AllocateCommandBuffers(Handle, &allocate, &commandBuffer).Check();
                frame.CommandBuffer = commandBuffer;

                VkFenceCreateInfo fenceInfo = new() { SType = VkStructureType.FenceCreateInfo, Flags = VkFenceCreateFlags.SignaledBit };
                VkFence fence;
                Api.CreateFence(Handle, &fenceInfo, (VkAllocationCallbacks*)null, &fence).Check();
                frame.Fence = fence;
                frame.AcquireSemaphore = CreateSemaphore();
                frames[i] = frame;
            }
        }

        public static VkSemaphore CreateSemaphore()
        {
            VkSemaphoreCreateInfo info = new() { SType = VkStructureType.SemaphoreCreateInfo };
            VkSemaphore semaphore;
            Api.CreateSemaphore(Handle, &info, (VkAllocationCallbacks*)null, &semaphore).Check();
            return semaphore;
        }

        private static void BeginFrame()
        {
            var frame = frames[frameIndex];
            VkFence fence = frame.Fence;
            Api.WaitForFences(Handle, 1, &fence, true, ulong.MaxValue).Check();
            RunDeletions(frame);
            frame.Ring.Reset();

            Api.ResetCommandBuffer(frame.CommandBuffer, 0).Check();
            VkCommandBufferBeginInfo begin = new()
            {
                SType = VkStructureType.CommandBufferBeginInfo,
                Flags = VkCommandBufferUsageFlags.OneTimeSubmitBit,
            };
            Api.BeginCommandBuffer(frame.CommandBuffer, &begin).Check();
        }

        /// <summary>Submits the recorded frame and starts recording the next one.</summary>
        public static void Submit(VkSemaphore wait, VkSemaphore signal)
        {
            var frame = frames[frameIndex];
            GraphicsContext.EndRendering();
            GraphicsContext.EndTransfer();
            Api.EndCommandBuffer(frame.CommandBuffer).Check();

            VkFence fence = frame.Fence;
            Api.ResetFences(Handle, 1, &fence).Check();

            VkPipelineStageFlags stage = VkPipelineStageFlags.AllCommandsBit;
            VkCommandBuffer commandBuffer = frame.CommandBuffer;
            VkSubmitInfo submit = new()
            {
                SType = VkStructureType.SubmitInfo,
                WaitSemaphoreCount = wait.Handle == 0 ? 0u : 1u,
                PWaitSemaphores = &wait,
                PWaitDstStageMask = &stage,
                CommandBufferCount = 1,
                PCommandBuffers = &commandBuffer,
                SignalSemaphoreCount = signal.Handle == 0 ? 0u : 1u,
                PSignalSemaphores = &signal,
            };
            Api.QueueSubmit(Queue, 1, &submit, fence).Check();

            frameIndex = (frameIndex + 1) % FramesInFlight;
            FrameNumber++;
            GraphicsContext.ResetState();
            BeginFrame();
        }

        /// <summary>Destroys a GPU object once no frame in flight can still be using it.</summary>
        internal static void Defer(Deletion deletion)
        {
            lock (deletionLock)
            {
                if (Handle.Handle == 0) return;
                frames[frameIndex].Deletions.Add(deletion);
            }
        }

        private static void RunDeletions(Frame frame)
        {
            lock (deletionLock)
            {
                foreach (ref readonly var deletion in CollectionsMarshal.AsSpan(frame.Deletions))
                {
                    Destroy(deletion);
                }
                frame.Deletions.Clear();
            }
        }

        private static void Destroy(in Deletion deletion)
        {
            var allocator = (VkAllocationCallbacks*)null;
            nint handle = (nint)deletion.Handle;
            switch (deletion.Kind)
            {
                case DeletionKind.Buffer:
                    Api.DestroyBuffer(Handle, new VkBuffer(handle), allocator);
                    VulkanMemory.Free(deletion.Memory);
                    break;

                case DeletionKind.Image:
                    Api.DestroyImage(Handle, new VkImage(handle), allocator);
                    VulkanMemory.Free(deletion.Memory);
                    break;

                case DeletionKind.ImageView:
                    Api.DestroyImageView(Handle, new VkImageView(handle), allocator);
                    break;

                case DeletionKind.Sampler:
                    Api.DestroySampler(Handle, new VkSampler(handle), allocator);
                    break;

                case DeletionKind.Pipeline:
                    Api.DestroyPipeline(Handle, new VkPipeline(handle), allocator);
                    break;

                case DeletionKind.PipelineLayout:
                    Api.DestroyPipelineLayout(Handle, new VkPipelineLayout(handle), allocator);
                    break;

                case DeletionKind.DescriptorSetLayout:
                    Api.DestroyDescriptorSetLayout(Handle, new VkDescriptorSetLayout(handle), allocator);
                    break;

                case DeletionKind.ImGuiTexture:
                    UI.ImGuiManager.RemoveTexture(handle);
                    break;
            }
        }

        public static void WaitIdle()
        {
            Api.DeviceWaitIdle(Handle).Check();
        }

        public static uint FindMemoryType(uint typeBits, VkMemoryPropertyFlags flags)
        {
            var memory = memoryProperties;
            var types = &memory.MemoryTypes_0;
            for (int i = 0; i < memory.MemoryTypeCount; i++)
            {
                if ((typeBits & (1u << i)) != 0 && (types[i].PropertyFlags & flags) == flags)
                {
                    return (uint)i;
                }
            }

            throw new InvalidOperationException($"No memory type with {flags}.");
        }

        public static void Dispose()
        {
            WaitIdle();
            foreach (var frame in frames) RunDeletions(frame);
            SamplerState.DisposeDefault();
            foreach (var frame in frames)
            {
                frame.Ring.Dispose();
                Api.DestroyFence(Handle, frame.Fence, (VkAllocationCallbacks*)null);
                Api.DestroySemaphore(Handle, frame.AcquireSemaphore, (VkAllocationCallbacks*)null);
            }
            VulkanMemory.Dispose();
            Api.DestroyCommandPool(Handle, commandPool, (VkAllocationCallbacks*)null);
            Hexa.NET.Vulkan.Vulkan.DestroyDevice(Handle, (VkAllocationCallbacks*)null);
            Handle = default;
        }

        public static void DisposeLate()
        {
        }
    }
}
