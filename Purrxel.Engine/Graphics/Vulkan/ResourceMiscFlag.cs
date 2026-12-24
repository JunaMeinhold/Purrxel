namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    [Flags]
    public enum ResourceMiscFlag
    { None = 0, GenerateMips = 1, Shared = 2, Texturecube = 4 }
}
