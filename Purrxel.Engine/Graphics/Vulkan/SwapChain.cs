namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using Hexa.NET.Vulkan.KHR;
    using System.Numerics;
    using Viewport = Hexa.NET.Mathematics.Viewport;

    /// <summary>
    /// Everything renders into an offscreen back buffer which is blitted to the acquired image on present.
    /// </summary>
    public unsafe class SwapChain : IDisposable
    {
        private VkSwapchainKHR swapchain;
        private VkImage[] images = [];
        private VkSemaphore[] renderFinished = [];
        private VkExtent2D extent;
        private bool vsync = true;
        private Texture2D backBuffer;
        private readonly DepthStencil depthStencil;

        public SwapChain(int width, int height)
        {
            backBuffer = CreateBackBuffer(width, height);
            depthStencil = new(width, height);
            Viewport = new(width, height);
            Create(width, height);
        }

        public RenderTargetView RTV => backBuffer.RTV;

        public DepthStencil DepthStencil => depthStencil;

        public DepthStencilView DSV => depthStencil.DSV;

        public Viewport Viewport { get; private set; }

        private static Texture2D CreateBackBuffer(int width, int height) => new(Format.B8G8R8A8Unorm, width, height, 1, 1, 0, GpuAccessFlags.RW);

        private void Create(int width, int height)
        {
            var surfaceApi = VulkanInstanceManager.SurfaceApi;
            VkSurfaceCapabilitiesKHR caps;
            surfaceApi.GetPhysicalDeviceSurfaceCapabilitiesKHR(VulkanInstanceManager.Adapter, VulkanInstanceManager.Surface, &caps).Check();

            extent = caps.CurrentExtent.Width != uint.MaxValue ? caps.CurrentExtent : new()
            {
                Width = Math.Clamp((uint)width, caps.MinImageExtent.Width, caps.MaxImageExtent.Width),
                Height = Math.Clamp((uint)height, caps.MinImageExtent.Height, caps.MaxImageExtent.Height),
            };
            if (extent.Width == 0 || extent.Height == 0) return; // minimized

            uint count = 0;
            surfaceApi.GetPhysicalDeviceSurfaceFormatsKHR(VulkanInstanceManager.Adapter, VulkanInstanceManager.Surface, &count, (VkSurfaceFormatKHR*)null);
            var formats = stackalloc VkSurfaceFormatKHR[(int)count];
            surfaceApi.GetPhysicalDeviceSurfaceFormatsKHR(VulkanInstanceManager.Adapter, VulkanInstanceManager.Surface, &count, formats);
            VkSurfaceFormatKHR format = formats[0];
            for (int i = 0; i < count; i++)
            {
                if (formats[i].Format is VkFormat.B8G8R8A8Unorm or VkFormat.R8G8B8A8Unorm)
                {
                    format = formats[i];
                    break;
                }
            }

            VkPresentModeKHR presentMode = VkPresentModeKHR.FifoKhr;
            if (!vsync)
            {
                uint modeCount = 0;
                surfaceApi.GetPhysicalDeviceSurfacePresentModesKHR(VulkanInstanceManager.Adapter, VulkanInstanceManager.Surface, &modeCount, (VkPresentModeKHR*)null);
                var modes = stackalloc VkPresentModeKHR[(int)modeCount];
                surfaceApi.GetPhysicalDeviceSurfacePresentModesKHR(VulkanInstanceManager.Adapter, VulkanInstanceManager.Surface, &modeCount, modes);
                for (int i = 0; i < modeCount; i++)
                {
                    if (modes[i] is VkPresentModeKHR.ImmediateKhr or VkPresentModeKHR.MailboxKhr) presentMode = modes[i];
                }
            }

            uint imageCount = Math.Max(caps.MinImageCount + 1, 3);
            if (caps.MaxImageCount != 0) imageCount = Math.Min(imageCount, caps.MaxImageCount);

            var old = swapchain;
            VkSwapchainCreateInfoKHR info = new()
            {
                SType = VkStructureType.SwapchainCreateInfoKhr,
                Surface = VulkanInstanceManager.Surface,
                MinImageCount = imageCount,
                ImageFormat = format.Format,
                ImageColorSpace = format.ColorSpace,
                ImageExtent = extent,
                ImageArrayLayers = 1,
                ImageUsage = VkImageUsageFlags.TransferDstBit,
                ImageSharingMode = VkSharingMode.Exclusive,
                PreTransform = caps.CurrentTransform,
                CompositeAlpha = VkCompositeAlphaFlagsKHR.OpaqueBitKhr,
                PresentMode = presentMode,
                Clipped = true,
                OldSwapchain = old,
            };
            VkSwapchainKHR created;
            VulkanDeviceManager.SwapchainApi.CreateSwapchainKHR(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &created).Check();
            DestroySwapchain();
            swapchain = created;

            VulkanDeviceManager.SwapchainApi.GetSwapchainImagesKHR(VulkanDeviceManager.Handle, swapchain, &count, (VkImage*)null);
            images = new VkImage[count];
            fixed (VkImage* pImages = images)
            {
                VulkanDeviceManager.SwapchainApi.GetSwapchainImagesKHR(VulkanDeviceManager.Handle, swapchain, &count, pImages);
            }

            renderFinished = new VkSemaphore[count];
            for (int i = 0; i < count; i++) renderFinished[i] = VulkanDeviceManager.CreateSemaphore();
        }

        private void DestroySwapchain()
        {
            foreach (var semaphore in renderFinished)
            {
                VulkanDeviceManager.Api.DestroySemaphore(VulkanDeviceManager.Handle, semaphore, (VkAllocationCallbacks*)null);
            }
            renderFinished = [];
            if (swapchain.Handle != 0)
            {
                VulkanDeviceManager.SwapchainApi.DestroySwapchainKHR(VulkanDeviceManager.Handle, swapchain, (VkAllocationCallbacks*)null);
                swapchain = default;
            }
        }

        private void Recreate(int width, int height)
        {
            VulkanDeviceManager.WaitIdle();
            Create(width, height);
        }

        public void Resize(int width, int height)
        {
            if (width <= 0 || height <= 0) return;
            Viewport = new(width, height);
            VulkanDeviceManager.ResizeBegin();
            backBuffer.Dispose();
            backBuffer = CreateBackBuffer(width, height);
            depthStencil.Resize(width, height);
            Recreate(width, height);
            VulkanDeviceManager.ResizeEnd();
        }

        /// <summary>The image count and format of the swap chain follow the surface, only the size is taken from here.</summary>
        public void ResizeBuffers(int bufferCount, int width, int height, Format format, uint flags)
        {
            Resize(width, height);
        }

        public void Present(uint sync)
        {
            var context = VulkanDeviceManager.GraphicsContext;
            context.ClearState();

            int width = backBuffer.Width, height = backBuffer.Height;
            if (vsync != (sync != 0))
            {
                vsync = sync != 0;
                Recreate(width, height);
            }

            if (swapchain.Handle == 0)
            {
                Create(width, height);
            }

            if (swapchain.Handle == 0)
            {
                VulkanDeviceManager.Submit(default, default);
                return;
            }

            uint index = 0;
            VkSemaphore acquire = VulkanDeviceManager.AcquireSemaphore;
            VkResult result = VulkanDeviceManager.SwapchainApi.AcquireNextImageKHR(VulkanDeviceManager.Handle, swapchain, ulong.MaxValue, acquire, default, &index);
            if (result == VkResult.ErrorOutOfDateKhr)
            {
                VulkanDeviceManager.Submit(default, default);
                Recreate(width, height);
                return;
            }
            if (result != VkResult.SuboptimalKhr) result.Check();

            VkImage target = images[index];
            VkImageSubresourceRange range = new() { AspectMask = VkImageAspectFlags.ColorBit, LevelCount = 1, LayerCount = 1 };
            // The back buffer is only read, after whatever last drew to it.
            context.BeginTransfer(backBuffer.Image);
            // The transfer stage chains with the acquire semaphore's wait.
            ulong transfer = (ulong)VkPipelineStageFlagBits2.Stage2AllTransferBit;
            ulong write = (ulong)VkAccessFlagBits2.Access2TransferWriteBit;
            GraphicsContext.TransitionImage(target, range, VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal, transfer, 0, transfer, write);

            VkImageBlit blit = new()
            {
                SrcSubresource = new() { AspectMask = VkImageAspectFlags.ColorBit, LayerCount = 1 },
                DstSubresource = new() { AspectMask = VkImageAspectFlags.ColorBit, LayerCount = 1 },
            };
            blit.SrcOffsets_1 = new() { X = width, Y = height, Z = 1 };
            blit.DstOffsets_1 = new() { X = (int)extent.Width, Y = (int)extent.Height, Z = 1 };
            VulkanDeviceManager.Api.CmdBlitImage(context.NativeContext, backBuffer.Image.Handle, VkImageLayout.General, target, VkImageLayout.TransferDstOptimal, 1, &blit, VkFilter.Linear);

            GraphicsContext.TransitionImage(target, range, VkImageLayout.TransferDstOptimal, VkImageLayout.PresentSrcKhr, transfer, write, 0, 0);

            VkSemaphore finished = renderFinished[index];
            VulkanDeviceManager.Submit(acquire, finished);

            VkSwapchainKHR handle = swapchain;
            VkPresentInfoKHR present = new()
            {
                SType = VkStructureType.PresentInfoKhr,
                WaitSemaphoreCount = 1,
                PWaitSemaphores = &finished,
                SwapchainCount = 1,
                PSwapchains = &handle,
                PImageIndices = &index,
            };
            result = VulkanDeviceManager.SwapchainApi.QueuePresentKHR(VulkanDeviceManager.Queue, &present);
            if (result is VkResult.ErrorOutOfDateKhr or VkResult.SuboptimalKhr)
            {
                Recreate(width, height);
            }
            else
            {
                result.Check();
            }
        }

        public void SetTarget(GraphicsContext context, bool depth)
        {
            context.SetRenderTarget(RTV, depth ? depthStencil : null);
        }

        public void SetTarget(GraphicsContext context, IDepthStencilView depthStencilView)
        {
            context.SetRenderTarget(RTV, depthStencilView);
        }

        public void ClearTarget(GraphicsContext context, Vector4 color, ClearFlag flag = ClearFlag.Depth | ClearFlag.Stencil, float depth = 1, byte stencil = 0)
        {
            context.ClearRenderTargetView(RTV, color);
            context.ClearDepthStencilView(depthStencil, flag, depth, stencil);
        }

        public void Dispose()
        {
            VulkanDeviceManager.WaitIdle();
            DestroySwapchain();
            backBuffer.Dispose();
            depthStencil.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
