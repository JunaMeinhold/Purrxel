namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public record struct ShaderMacro(string Name, string Definition)
    {
        public ShaderMacro(string name, object definition) : this(name, definition.ToString() ?? string.Empty)
        {
        }
    }
}
