namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using System.Numerics;
    using Purrxel.Engine.Debugging;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    public class ComputePipelineState : VulkanPipelineState
    {
        private readonly ComputePipeline pipeline;
        private readonly string dbgName;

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

        protected override void DisposeCore() => pipeline.Dispose();
    }
}
