namespace Purrxel.Engine.Graphics.Vulkan
{
    /// <summary>A buffer backed by device local memory.</summary>
    public interface IDeviceBuffer : IBuffer
    {
        GpuBuffer Buffer { get; }
    }
}
