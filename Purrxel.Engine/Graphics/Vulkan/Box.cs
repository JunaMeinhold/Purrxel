namespace Purrxel.Engine.Graphics.Vulkan
{
    /// <summary>A region of a resource, as <c>D3D11_BOX</c>.</summary>
    public struct Box(uint left, uint top, uint front, uint right, uint bottom, uint back)
    {
        public uint Left = left;
        public uint Top = top;
        public uint Front = front;
        public uint Right = right;
        public uint Bottom = bottom;
        public uint Back = back;
    }
}
