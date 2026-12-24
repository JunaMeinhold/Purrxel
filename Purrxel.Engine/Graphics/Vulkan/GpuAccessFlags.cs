namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    [Flags]
    public enum GpuAccessFlags
    {
        None = 0,
        Write = 1,
        Read = 2,
        UA = 4,
        RW = Read | Write,
        All = Read | Write | UA,
    }
}
