namespace Purrxel.Engine.Graphics.Vulkan
{
    using Purrxel.Engine.Debugging;

    /// <summary>A compiled compute shader.</summary>
    public class ComputePipeline : DisposableRefBase, IPipeline, IDisposable
    {
        private readonly ComputePipelineDesc desc;
        private CompiledShader? shader;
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

        public bool IsValid => shader is not null;

        internal CompiledShader? Shader => shader;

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
            Compile(true);
            initialized = true;
        }

        private void Compile(bool bypassCache = false)
        {
            shader = ShaderCompiler.GetShaderOrCompileFile(desc.ShaderEntry, desc.Path, ShaderStage.Compute, desc.Macros ?? [], bypassCache);
            OnCompile?.Invoke(this); // also on failure, so states drop their objects.
        }

        protected override void DisposeCore()
        {
            Reload -= OnReload;
        }
    }
}
