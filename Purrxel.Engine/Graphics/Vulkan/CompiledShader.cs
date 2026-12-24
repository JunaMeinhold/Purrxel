namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;

    public sealed class CompiledShader
    {
        public required byte[] SpirV;
        public required ShaderStage Stage;
        public required string EntryPoint;
        public readonly List<ShaderBinding> Bindings = [];
        public readonly List<ShaderInput> Inputs = [];

        public VkShaderStageFlags VkStage => Stage switch
        {
            ShaderStage.Vertex => VkShaderStageFlags.VertexBit,
            ShaderStage.Hull => VkShaderStageFlags.TessellationControlBit,
            ShaderStage.Domain => VkShaderStageFlags.TessellationEvaluationBit,
            ShaderStage.Geometry => VkShaderStageFlags.GeometryBit,
            ShaderStage.Pixel => VkShaderStageFlags.FragmentBit,
            _ => VkShaderStageFlags.ComputeBit,
        };
    }
}
