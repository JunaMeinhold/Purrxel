namespace Purrxel.Engine.UI
{
    using Hexa.NET.ImGui;
    using Hexa.NET.ImGui.Backends.SDL2;
    using Hexa.NET.ImGui.Utilities;
    using Hexa.NET.ImGuizmo;
    using Hexa.NET.ImNodes;
    using Hexa.NET.ImPlot;
    using Purrxel.Engine.Core;
    using Purrxel.Engine.Core.Windows;
    using Purrxel.Engine.Graphics.Vulkan;
    using System.Numerics;
    using Backend = Hexa.NET.ImGui.Backends.Vulkan;
    using SDLEvent = Hexa.NET.SDL2.SDLEvent;
    using SDLWindow = Hexa.NET.SDL2.SDLWindow;
    using VkImageLayout = Hexa.NET.Vulkan.VkImageLayout;
    using VkImageView = Hexa.NET.Vulkan.VkImageView;
    using VkStructureType = Hexa.NET.Vulkan.VkStructureType;

    public class ImGuiManager
    {
        private ImGuiContextPtr guiContext;
        private ImNodesContextPtr nodesContext;
        private ImPlotContextPtr plotContext;

        private static bool backendAlive;
        private bool disposedValue;

        public unsafe ImGuiManager(CoreWindow window, ImGuiConfigFlags flags = ImGuiConfigFlags.NavEnableKeyboard | ImGuiConfigFlags.NavEnableGamepad | ImGuiConfigFlags.DockingEnable | ImGuiConfigFlags.ViewportsEnable)
        {
            guiContext = ImGui.CreateContext(null);
            ImGui.SetCurrentContext(guiContext);

            ImGuizmo.SetImGuiContext(guiContext);
            ImPlot.SetImGuiContext(guiContext);
            ImNodes.SetImGuiContext(guiContext);

            nodesContext = ImNodes.CreateContext();
            ImNodes.SetCurrentContext(nodesContext);
            ImNodes.StyleColorsDark(ImNodes.GetStyle());

            plotContext = ImPlot.CreateContext();
            ImPlot.SetCurrentContext(plotContext);
            ImPlot.StyleColorsDark(ImPlot.GetStyle());

            var io = ImGui.GetIO();
            io.ConfigFlags |= flags;
            io.ConfigViewportsNoAutoMerge = false;
            io.ConfigViewportsNoTaskBarIcon = false;
            io.ConfigErrorRecoveryEnableAssert = false;
            io.ConfigErrorRecoveryEnableTooltip = true;

            uint[] range = [0xE700, 0xF800, 0];

            ImGuiFontBuilder builder = new();
            builder.AddDefaultFont();
            builder.SetOption(config => { config.GlyphMinAdvanceX = 18; config.GlyphOffset = new(0, 4); });
            builder.AddFontFromFileTTF("C:\\windows\\fonts\\SegoeIcons.ttf", 14, range);

            SDLWindow* windowPtr = window.GetWindow();

            ImGuiImplSDL2.SetCurrentContext(guiContext);
            ImGuiImplSDL2.InitForVulkan((Hexa.NET.ImGui.Backends.SDL2.SDLWindow*)windowPtr);

            Backend.ImGuiImplVulkan.SetCurrentContext(guiContext);

            // Matches the swap chain back buffer and what the backend picks for secondary viewports.
            uint colorFormat = (uint)Graphics.Vulkan.Format.B8G8R8A8Unorm;
            Backend.ImGuiImplVulkanInitInfo info = new()
            {
                ApiVersion = Hexa.NET.Vulkan.Vulkan.MakeApiVersion(0, 1, 3, 0),
                Instance = new((nint)VulkanInstanceManager.InstanceHandle.Handle),
                PhysicalDevice = new((nint)VulkanInstanceManager.Adapter.Handle),
                Device = new((nint)VulkanDeviceManager.Handle.Handle),
                QueueFamily = VulkanInstanceManager.QueueFamily,
                Queue = new((nint)VulkanDeviceManager.Queue.Handle),
                DescriptorPoolSize = 1024,
                MinImageCount = 2,
                ImageCount = 3,
                MSAASamples = 1,
                UseDynamicRendering = 1,
                PipelineRenderingCreateInfo = new()
                {
                    SType = (uint)VkStructureType.PipelineRenderingCreateInfo,
                    ColorAttachmentCount = 1,
                    PColorAttachmentFormats = &colorFormat,
                },
            };
            if (!Backend.ImGuiImplVulkan.Init(ref info))
            {
                throw new InvalidOperationException("Failed to initialize the ImGui Vulkan backend.");
            }
            backendAlive = true;

            Application.RegisterHook(MessageHook);
        }

        /// <summary>Makes an image view usable as an ImGui texture id.</summary>
        public static nint RegisterTexture(VkImageView view)
        {
            var set = Backend.ImGuiImplVulkan.AddTexture(
                new((nint)SamplerState.Default.Handle),
                new((nint)view.Handle),
                new((nint)VkImageLayout.General));
            return set.Handle;
        }

        public static void UnregisterTexture(nint id)
        {
            VulkanDeviceManager.Defer(new(DeletionKind.ImGuiTexture, (ulong)id));
        }

        internal static void RemoveTexture(nint id)
        {
            if (backendAlive) Backend.ImGuiImplVulkan.RemoveTexture(new(id));
        }

        private static unsafe bool MessageHook(SDLEvent @event)
        {
            return ImGuiImplSDL2.ProcessEvent((Hexa.NET.ImGui.Backends.SDL2.SDLEvent*)&@event);
        }

        public unsafe void NewFrame()
        {
            ImGui.SetCurrentContext(guiContext);
            ImGuizmo.SetImGuiContext(guiContext);
            ImPlot.SetImGuiContext(guiContext);
            ImNodes.SetImGuiContext(guiContext);

            ImNodes.SetCurrentContext(nodesContext);
            ImPlot.SetCurrentContext(plotContext);

            ImGuiImplSDL2.NewFrame();
            Backend.ImGuiImplVulkan.NewFrame();
            ImGui.NewFrame();
            ImGuizmo.BeginFrame();

            ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
            DockSpaceId = ImGui.DockSpaceOverViewport(null, ImGuiDockNodeFlags.PassthruCentralNode, null);
            ImGui.PopStyleColor(1);
        }

        public static uint DockSpaceId { get; private set; }

        /// <summary>Draws into the render target currently set on the graphics context.</summary>
        public unsafe void EndFrame()
        {
            var io = ImGui.GetIO();
            ImGui.Render();
            ImGui.EndFrame();

            var context = VulkanDeviceManager.GraphicsContext;
            context.RecordInRendering(commandBuffer => Backend.ImGuiImplVulkan.RenderDrawData(ImGui.GetDrawData(), new((nint)commandBuffer.Handle), default));
            context.EndRendering();

            if ((io.ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0)
            {
                ImGui.UpdatePlatformWindows();
                ImGui.RenderPlatformWindowsDefault();
            }
        }

        public void Dispose()
        {
            if (disposedValue)
            {
                return;
            }

            Application.UnregisterHook(MessageHook);

            VulkanDeviceManager.WaitIdle();
            backendAlive = false;
            Backend.ImGuiImplVulkan.Shutdown();
            ImGuiImplSDL2.Shutdown();

            ImGuiImplSDL2.SetCurrentContext(null);
            Backend.ImGuiImplVulkan.SetCurrentContext(null);

            ImNodes.DestroyContext(nodesContext);
            ImNodes.SetCurrentContext(null);
            ImPlot.DestroyContext(plotContext);
            ImPlot.SetCurrentContext(null);

            ImGuizmo.SetImGuiContext(null);
            ImPlot.SetImGuiContext(null);
            ImNodes.SetImGuiContext(null);

            ImGui.DestroyContext(guiContext);

            ImGui.SetCurrentContext(null);
            disposedValue = true;
        }
    }
}
