namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public interface IBuffer : IResource
    {
        /// <summary>Buffer range to bind right now; dynamic buffers move every frame.</summary>
        BufferRange GetRange(uint minimumSize);
    }
}
