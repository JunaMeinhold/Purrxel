namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using System.Numerics;
    using Purrxel.Engine.Debugging;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    /// <summary>A compiled compute shader and its binding layout.</summary>
    public unsafe class ComputePipeline : DisposableRefBase, IPipeline, IDisposable
    {
        private readonly ComputePipelineDesc desc;
        private PipelineBindings? layout;
        private volatile bool initialized;

        public ComputePipeline(ComputePipelineDesc desc, string dbgName = "")
        {
            this.desc = desc;
            DebugName = dbgName;
            Compile();
            initialized = true;
        }

        public string DebugName { get; }

        public ComputePipelineDesc Description => desc;

        public ShaderMacro[]? Macros => desc.Macros;

        public bool IsInitialized => initialized;

        public bool IsValid => layout != null;

        internal VkPipeline Handle { get; private set; }

        internal PipelineBindings Layout => layout!;

        public static event EventHandler? Reload;

        public event Action<IPipeline>? OnCompile;

        public static void ReloadShaders()
        {
            ImGuiConsole.Log(ConsoleMessageType.Info, "recompiling shaders ...");
            Reload?.Invoke(null, EventArgs.Empty);
            ImGuiConsole.Log(ConsoleMessageType.Info, "recompiling shaders ... done!");
        }

        protected virtual void OnReload(object? sender, EventArgs args)
        {
            initialized = false;
            Release();
            Compile(true);
            initialized = true;
        }

        private void Compile(bool bypassCache = false)
        {
            var shader = ShaderCompiler.GetShaderOrCompileFile(desc.ShaderEntry, desc.Path, ShaderStage.Compute, desc.Macros ?? [], bypassCache);
            if (shader == null) return;

            layout = new([shader]);
            var module = ShaderModules.Create(shader);
            nint name = Marshal.StringToHGlobalAnsi(shader.EntryPoint);
            VkComputePipelineCreateInfo info = new()
            {
                SType = VkStructureType.ComputePipelineCreateInfo,
                Stage = new()
                {
                    SType = VkStructureType.PipelineShaderStageCreateInfo,
                    Stage = VkShaderStageFlags.ComputeBit,
                    Module = module,
                    PName = (byte*)name,
                },
                Layout = layout.Layout,
            };
            VkPipeline pipeline;
            VulkanDeviceManager.Api.CreateComputePipelines(VulkanDeviceManager.Handle, default, 1, &info, (VkAllocationCallbacks*)null, &pipeline).Check();
            Handle = pipeline;
            Marshal.FreeHGlobal(name);
            VulkanDeviceManager.Api.DestroyShaderModule(VulkanDeviceManager.Handle, module, (VkAllocationCallbacks*)null);

            OnCompile?.Invoke(this);
        }

        private void Release()
        {
            var pipeline = Handle;
            Handle = default;
            layout?.Dispose();
            layout = null;
            VulkanDeviceManager.Defer(() => VulkanDeviceManager.Api.DestroyPipeline(VulkanDeviceManager.Handle, pipeline, (VkAllocationCallbacks*)null));
        }

        protected override void DisposeCore()
        {
            Reload -= OnReload;
            Release();
        }
    }
}
