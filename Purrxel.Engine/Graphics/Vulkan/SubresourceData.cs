namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public unsafe struct SubresourceData
    {
        public void* PSysMem;
        public uint SysMemPitch;
        public uint SysMemSlicePitch;

        public SubresourceData(void* data, uint pitch = 0, uint slicePitch = 0)
        {
            PSysMem = data;
            SysMemPitch = pitch;
            SysMemSlicePitch = slicePitch;
        }
    }
}
