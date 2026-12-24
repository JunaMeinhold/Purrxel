namespace Purrxel.Engine.Graphics.Vulkan
{
    public interface IPipeline : IDisposableRef
    {
        event Action<IPipeline>? OnCompile;
    }
}