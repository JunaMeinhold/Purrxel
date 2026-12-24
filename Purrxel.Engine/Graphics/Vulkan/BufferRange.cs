namespace Purrxel.Engine.Graphics.Vulkan
{
    public struct BufferRange
    {
        public ulong Buffer;
        public ulong Offset;
        public ulong Size;

        public BufferRange(ulong buffer, ulong offset, ulong size)
        {
            Buffer = buffer;
            Offset = offset;
            Size = size;
        }
    }
}
