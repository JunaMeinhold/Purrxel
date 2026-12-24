namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    internal static class VkConversions
    {
        public static void Check(this Hexa.NET.Vulkan.VkResult result)
        {
            if (result < 0)
            {
                throw new InvalidOperationException($"Vulkan call failed: {result}");
            }
        }

        public static Hexa.NET.Vulkan.VkDeviceSize ToDeviceSize(this ulong value) => new() { Value = value };
    }
}
