namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using System.Numerics;
    using Purrxel.Engine.Debugging;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    /// <summary>The compiled shaders of a graphics pipeline and their binding layout.</summary>
    public class GraphicsPipeline : DisposableRefBase, IPipeline, IDisposable
    {
        private readonly GraphicsPipelineDesc desc;
        private readonly List<CompiledShader> shaders = [];
        private PipelineBindings? layout;
        private volatile bool initialized;

        public GraphicsPipeline(GraphicsPipelineDesc desc, string? dbgName = null)
        {
            this.desc = desc;
            DebugName = dbgName;
            Compile();
            initialized = true;
            Reload += OnReload;
        }

        public string? DebugName { get; }

        public GraphicsPipelineDesc Description => desc;

        public ShaderMacro[]? Macros => desc.Macros;

        public bool IsValid => layout != null;

        public bool IsInitialized => initialized;

        internal IReadOnlyList<CompiledShader> Shaders => shaders;

        internal PipelineBindings Layout => layout!;

        public static event EventHandler? Reload;

        public event Action<IPipeline>? OnCompile;

        public static void ReloadShaders()
        {
            ImGuiConsole.Log(ConsoleMessageType.Info, "recompiling shaders ...");
            Reload?.Invoke(null, EventArgs.Empty);
            ImGuiConsole.Log(ConsoleMessageType.Info, "recompiling shaders ... done!");
        }

        protected virtual ShaderMacro[] GetShaderMacros()
        {
            return desc.Macros ?? [];
        }

        protected virtual void OnReload(object? sender, EventArgs args)
        {
            initialized = false;
            layout?.Dispose();
            layout = null;
            Compile(true);
            initialized = true;
        }

        private void Compile(bool bypassCache = false)
        {
            var macros = GetShaderMacros();
            (string? Path, string Entry, ShaderStage Stage)[] stages =
            [
                (desc.VertexShader, desc.VertexShaderEntrypoint, ShaderStage.Vertex),
                (desc.HullShader, desc.HullShaderEntrypoint, ShaderStage.Hull),
                (desc.DomainShader, desc.DomainShaderEntrypoint, ShaderStage.Domain),
                (desc.GeometryShader, desc.GeometryShaderEntrypoint, ShaderStage.Geometry),
                (desc.PixelShader, desc.PixelShaderEntrypoint, ShaderStage.Pixel),
            ];

            shaders.Clear();
            foreach (var (path, entry, stage) in stages)
            {
                if (path == null) continue;
                var shader = ShaderCompiler.GetShaderOrCompileFile(entry, path, stage, macros, bypassCache);
                if (shader == null)
                {
                    OnCompile?.Invoke(this); // errors are already logged; states drop their objects.
                    return;
                }
                shaders.Add(shader);
            }

            layout = new(shaders);
            OnCompile?.Invoke(this);
        }

        protected override void DisposeCore()
        {
            Reload -= OnReload;
            layout?.Dispose();
            layout = null;
        }
    }
}
