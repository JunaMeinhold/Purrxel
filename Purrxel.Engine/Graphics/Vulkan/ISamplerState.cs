namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public interface ISamplerState : IDisposable
    {
        ulong Handle { get; }
    }
}
