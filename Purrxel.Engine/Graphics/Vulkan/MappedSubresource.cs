namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public unsafe struct MappedSubresource
    {
        public void* PData;
        public uint RowPitch;
        public uint DepthPitch;

        public readonly Span<T> AsSpan<T>(int length) where T : unmanaged => new(PData, length);
    }
}
