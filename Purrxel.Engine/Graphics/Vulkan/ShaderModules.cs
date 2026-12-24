namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using System.Numerics;
    using Purrxel.Engine.Debugging;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    internal static unsafe class ShaderModules
    {
        public static VkShaderModule Create(CompiledShader shader)
        {
            fixed (byte* code = shader.SpirV)
            {
                VkShaderModuleCreateInfo info = new()
                {
                    SType = VkStructureType.ShaderModuleCreateInfo,
                    CodeSize = (nuint)shader.SpirV.Length,
                    PCode = (uint*)code,
                };
                VkShaderModule module;
                VulkanDeviceManager.Api.CreateShaderModule(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &module).Check();
                return module;
            }
        }
    }
}
