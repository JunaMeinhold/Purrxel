namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    /// <summary>Values match <c>VkFormat</c>.</summary>
    public enum Format
    {
        Unknown = 0,
        R8Unorm = 9,
        R8G8B8A8Unorm = 37,
        B8G8R8A8Unorm = 44,
        R16Uint = 74,
        R16Float = 76,
        R16G16Float = 83,
        R16G16B16A16Float = 97,
        R32Uint = 98,
        R32Sint = 99,
        R32Float = 100,
        R32G32Uint = 101,
        R32G32Sint = 102,
        R32G32Float = 103,
        R32G32B32Uint = 104,
        R32G32B32Sint = 105,
        R32G32B32Float = 106,
        R32G32B32A32Uint = 107,
        R32G32B32A32Sint = 108,
        R32G32B32A32Float = 109,
        D32Float = 126,
    }
}
