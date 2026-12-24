namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.SDL2;
    using Hexa.NET.Vulkan;
    using static Hexa.NET.Utilities.Utils;
    using System.Text;
    using Hexa.NET.Vulkan.EXT;
    using Hexa.NET.Vulkan.KHR;
    using Purrxel.Engine.Core.Windows;
    using System.Diagnostics;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using VkInstance = Hexa.NET.Vulkan.VkInstance;
    using VkSurfaceKHR = Hexa.NET.Vulkan.KHR.VkSurfaceKHR;

    public static unsafe class VulkanInstanceManager
    {
        public static Instance Instance { get; private set; } = null!;

        public static VkInstance InstanceHandle { get; private set; }

        public static VKKHRSurface SurfaceApi { get; private set; } = null!;

        public static VkSurfaceKHR Surface { get; private set; }

        /// <summary>The selected adapter.</summary>
        public static VkPhysicalDevice Adapter { get; private set; }

        /// <summary>Queue family of the adapter that can render and present.</summary>
        public static uint QueueFamily { get; private set; }

#if DEBUG
        private static VKEXTDebugUtils? debugUtils;
        private static VkDebugUtilsMessengerEXT messenger;
#endif

        /// <summary>Unlike DXGI, the instance needs the window up front to create the surface the adapter must support.</summary>
        public static void Initialize(CoreWindow window)
        {
            Hexa.NET.Vulkan.Vulkan.InitApi();
            SDLWindow* sdlWindow = window.GetWindow();
            CreateInstance(sdlWindow);
            CreateSurface(sdlWindow);
            Adapter = GetHardwareAdapter();
            VulkanDeviceManager.InitializeDevice(Adapter);
        }

        public static SwapChain CreateSwapChain(CoreWindow window)
        {
            return new(window.Width, window.Height);
        }

        public static void Dispose()
        {
            // The device has to be destroyed before the instance it was created from.
            VulkanDeviceManager.Dispose();
            SurfaceApi.DestroySurfaceKHR(InstanceHandle, Surface, (VkAllocationCallbacks*)null);
#if DEBUG
            debugUtils?.DestroyDebugUtilsMessengerEXT(InstanceHandle, messenger, (VkAllocationCallbacks*)null);
#endif
            Hexa.NET.Vulkan.Vulkan.DestroyInstance(InstanceHandle, (VkAllocationCallbacks*)null);
        }

        private static void CreateInstance(SDLWindow* window)
        {
            uint count = 0;
            SDL.VulkanGetInstanceExtensions(window, &count, (byte**)null);
            byte** sdlExtensions = stackalloc byte*[(int)count];
            SDL.VulkanGetInstanceExtensions(window, &count, sdlExtensions);

            List<nint> extensions = [];
            for (int i = 0; i < count; i++) extensions.Add((nint)sdlExtensions[i]);

            List<nint> layers = [];
#if DEBUG
            const string validation = "VK_LAYER_KHRONOS_validation";
            if (HasLayer(validation))
            {
                fixed (byte* layer = "VK_LAYER_KHRONOS_validation"u8) layers.Add((nint)layer);
            }
            else
            {
                Trace.WriteLine("Vulkan validation layer not available.");
            }
            fixed (byte* debugExtension = "VK_EXT_debug_utils"u8) extensions.Add((nint)debugExtension);
#endif

            byte* name;
            fixed (byte* literal = "Purrxel"u8) name = literal;
            VkApplicationInfo appInfo = new()
            {
                SType = VkStructureType.ApplicationInfo,
                PApplicationName = name,
                PEngineName = name,
                ApiVersion = Hexa.NET.Vulkan.Vulkan.MakeApiVersion(0, 1, 3, 0),
            };

            fixed (nint* pExtensions = CollectionsMarshal.AsSpan(extensions))
            fixed (nint* pLayers = CollectionsMarshal.AsSpan(layers))
            {
                VkInstanceCreateInfo info = new()
                {
                    SType = VkStructureType.InstanceCreateInfo,
                    PApplicationInfo = &appInfo,
                    EnabledExtensionCount = (uint)extensions.Count,
                    PpEnabledExtensionNames = (byte**)pExtensions,
                    EnabledLayerCount = (uint)layers.Count,
                    PpEnabledLayerNames = (byte**)pLayers,
                };

                VkInstance instance;
                Hexa.NET.Vulkan.Vulkan.CreateInstance(&info, (VkAllocationCallbacks*)null, &instance).Check();
                InstanceHandle = instance;
                Instance = new(instance, null, true);
            }

            SurfaceApi = Instance.GetExtension<VKKHRSurface>();
#if DEBUG
            CreateDebugMessenger();
#endif
        }

#if DEBUG
        private static void CreateDebugMessenger()
        {
            debugUtils = Instance.GetExtension<VKEXTDebugUtils>();
            VkDebugUtilsMessengerCreateInfoEXT info = new()
            {
                SType = VkStructureType.DebugUtilsMessengerCreateInfoExt,
                MessageSeverity = VkDebugUtilsMessageSeverityFlagsEXT.WarningBitExt | VkDebugUtilsMessageSeverityFlagsEXT.ErrorBitExt,
                MessageType = VkDebugUtilsMessageTypeFlagsEXT.GeneralBitExt | VkDebugUtilsMessageTypeFlagsEXT.ValidationBitExt,
                PfnUserCallback = &OnDebugMessage,
            };
            VkDebugUtilsMessengerEXT result;
            debugUtils.CreateDebugUtilsMessengerEXT(InstanceHandle, &info, (VkAllocationCallbacks*)null, &result).Check();
            messenger = result;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static VkBool32 OnDebugMessage(VkDebugUtilsMessageSeverityFlagsEXT severity, VkDebugUtilsMessageTypeFlagsEXT type, VkDebugUtilsMessengerCallbackDataEXT* data, void* userData)
        {
            string message = $"Vulkan {severity}: {Marshal.PtrToStringUTF8((nint)data->PMessage)}";
            Trace.WriteLine(message);
            return default;
        }
#endif

        internal static void SetDebugName(VkObjectType type, ulong handle, string name)
        {
#if DEBUG
            if (debugUtils is null) return;
            int size = Encoding.UTF8.GetByteCount(name) + 1;
            byte* utf8;
            if (size > StackAllocLimit)
            {
                utf8 = AllocT<byte>(size);
            }
            else
            {
                byte* stackUtf8 = stackalloc byte[size];
                utf8 = stackUtf8;
            }
            utf8[Encoding.UTF8.GetBytes(name, new Span<byte>(utf8, size))] = 0;
            VkDebugUtilsObjectNameInfoEXT info = new()
            {
                SType = VkStructureType.DebugUtilsObjectNameInfoExt,
                ObjectType = type,
                ObjectHandle = handle,
                PObjectName = utf8,
            };
            debugUtils.SetDebugUtilsObjectNameEXT(VulkanDeviceManager.Handle, &info);
            if (size > StackAllocLimit) Free(utf8);
#endif
        }

        private static bool HasLayer(string name)
        {
            uint count = 0;
            Hexa.NET.Vulkan.Vulkan.EnumerateInstanceLayerProperties(&count, (VkLayerProperties*)null);
            var layers = new VkLayerProperties[count];
            fixed (VkLayerProperties* pLayers = layers)
            {
                Hexa.NET.Vulkan.Vulkan.EnumerateInstanceLayerProperties(&count, pLayers);
                for (int i = 0; i < count; i++)
                {
                    if (Marshal.PtrToStringAnsi((nint)(&pLayers[i])) == name) return true;
                }
            }
            return false;
        }

        private static void CreateSurface(SDLWindow* window)
        {
            Hexa.NET.SDL2.VkSurfaceKHR surface;
            if (SDL.VulkanCreateSurface(window, new Hexa.NET.SDL2.VkInstance(InstanceHandle.Handle), &surface) != SDLBool.True)
            {
                throw new InvalidOperationException($"SDL_Vulkan_CreateSurface failed: {SDL.GetErrorS()}");
            }
            Surface = new VkSurfaceKHR(surface.Handle);
        }

        private static VkPhysicalDevice GetHardwareAdapter()
        {
            uint count = 0;
            Instance.EnumeratePhysicalDevices(InstanceHandle, &count, (VkPhysicalDevice*)null);
            var devices = new VkPhysicalDevice[count];
            fixed (VkPhysicalDevice* pDevices = devices)
            {
                Instance.EnumeratePhysicalDevices(InstanceHandle, &count, pDevices);
            }

            int bestScore = -1;
            VkPhysicalDevice selected = default;
            foreach (var candidate in devices)
            {
                VkPhysicalDeviceProperties props;
                Instance.GetPhysicalDeviceProperties(candidate, &props);
                if (props.ApiVersion < Hexa.NET.Vulkan.Vulkan.MakeApiVersion(0, 1, 3, 0)) continue;

                uint familyCount = 0;
                Instance.GetPhysicalDeviceQueueFamilyProperties(candidate, &familyCount, (VkQueueFamilyProperties*)null);
                var families = stackalloc VkQueueFamilyProperties[(int)familyCount];
                Instance.GetPhysicalDeviceQueueFamilyProperties(candidate, &familyCount, families);
                for (uint i = 0; i < familyCount; i++)
                {
                    VkBool32 present = default;
                    SurfaceApi.GetPhysicalDeviceSurfaceSupportKHR(candidate, i, Surface, &present);
                    if ((families[i].QueueFlags & VkQueueFlags.GraphicsBit) == 0 || present == default(VkBool32)) continue;

                    int score = props.DeviceType switch
                    {
                        VkPhysicalDeviceType.DiscreteGpu => 2,
                        VkPhysicalDeviceType.IntegratedGpu => 1,
                        _ => 0,
                    };
                    if (score > bestScore)
                    {
                        bestScore = score;
                        selected = candidate;
                        QueueFamily = i;
                    }
                    break;
                }
            }

            if (bestScore < 0)
            {
                throw new PlatformNotSupportedException("No GPU with Vulkan 1.3 and presentation support found.");
            }

            VkPhysicalDeviceProperties used;
            Instance.GetPhysicalDeviceProperties(selected, &used);
            Trace.WriteLine($"Using {Marshal.PtrToStringAnsi((nint)used.DeviceName)}");
            return selected;
        }
    }
}