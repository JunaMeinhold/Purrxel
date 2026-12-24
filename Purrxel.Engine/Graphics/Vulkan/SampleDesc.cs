namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public struct SampleDesc(uint count, uint quality)
    {
        public uint Count = count;
        public uint Quality = quality;
    }
}
