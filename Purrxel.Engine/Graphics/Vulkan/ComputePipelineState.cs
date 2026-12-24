namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using static Hexa.NET.Utilities.Utils;
    using System.Text;
    using System.Numerics;
    using Purrxel.Engine.Debugging;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    public class ComputePipelineState : VulkanPipelineState
    {
        private readonly ComputePipeline pipeline;
        private readonly string dbgName;
        private PipelineBindings? layout;

        public static ComputePipelineState Create(ComputePipelineDesc desc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            string dbgName = $"{file}, {line}";
            ComputePipeline pipeline = new(desc, dbgName);
            ComputePipelineState state = new(pipeline, dbgName);
            pipeline.Dispose();
            return state;
        }

        public ComputePipelineState(ComputePipeline pipeline, string dbgName = "")
        {
            pipeline.AddRef();
            this.pipeline = pipeline;
            this.dbgName = dbgName;
            pipeline.OnCompile += OnPipelineCompile;
            CreatePipeline();
        }

        internal VkPipeline Handle { get; private set; }

        internal PipelineBindings Layout => layout!;

        private void OnPipelineCompile(IPipeline pipe)
        {
            Release();
            CreatePipeline();
        }

        private unsafe void CreatePipeline()
        {
            var shader = pipeline.Shader;
            if (shader is null) return;

            layout = new([shader]);
            Bindings.Build(layout);
            var module = ShaderModules.Create(shader);
            int nameSize = Encoding.UTF8.GetByteCount(shader.EntryPoint) + 1;
            byte* name;
            if (nameSize > StackAllocLimit)
            {
                name = AllocT<byte>(nameSize);
            }
            else
            {
                byte* stackName = stackalloc byte[nameSize];
                name = stackName;
            }
            name[Encoding.UTF8.GetBytes(shader.EntryPoint, new Span<byte>(name, nameSize))] = 0;
            VkComputePipelineCreateInfo info = new()
            {
                SType = VkStructureType.ComputePipelineCreateInfo,
                Stage = new()
                {
                    SType = VkStructureType.PipelineShaderStageCreateInfo,
                    Stage = VkShaderStageFlags.ComputeBit,
                    Module = module,
                    PName = name,
                },
                Layout = layout.Layout,
            };
            VkPipeline handle;
            VulkanDeviceManager.Api.CreateComputePipelines(VulkanDeviceManager.Handle, default, 1, &info, (VkAllocationCallbacks*)null, &handle).Check();
            Handle = handle;
            if (nameSize > StackAllocLimit) Free(name);
            VulkanDeviceManager.Api.DestroyShaderModule(VulkanDeviceManager.Handle, module, (VkAllocationCallbacks*)null);
        }

        private void Release()
        {
            var handle = Handle;
            Handle = default;
            layout?.Dispose();
            layout = null;
            VulkanDeviceManager.Defer(new(DeletionKind.Pipeline, (ulong)handle.Handle));
        }

        public ComputePipeline Pipeline => pipeline;

        public ResourceBindingList Bindings { get; } = new();

        public bool IsValid => pipeline.IsValid;

        public bool IsInitialized => pipeline.IsInitialized;

        public string DebugName => dbgName;

        public void Begin(GraphicsContext context) => SetState(context);

        public void End(GraphicsContext context) => UnsetState(context);

        internal override void SetState(GraphicsContext context) => context.ComputeState = this;

        internal override void UnsetState(GraphicsContext context) => context.ComputeState = null;

        protected override void DisposeCore()
        {
            pipeline.OnCompile -= OnPipelineCompile;
            Bindings.Dispose();
            Release();
            pipeline.Dispose();
        }
    }
}
