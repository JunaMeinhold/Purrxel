namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public struct ComputePipelineDesc
    {
        public string Path;
        public string ShaderEntry = "main";
        public ShaderMacro[]? Macros;

        public ComputePipelineDesc()
        {
        }
    }
}
