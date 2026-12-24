namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using System.Runtime.CompilerServices;

    public unsafe class SamplerState : DisposableRefBase, ISamplerState
    {
        private static SamplerState? defaultSampler;
        private VkSampler sampler;

        /// <summary>Bound where a shader declares a sampler nobody set.</summary>
        internal static SamplerState Default => defaultSampler ??= new(SamplerStateDescription.LinearClamp);

        internal static void DisposeDefault()
        {
            if (defaultSampler == null) return;
            VulkanDeviceManager.Api.DestroySampler(VulkanDeviceManager.Handle, defaultSampler.sampler, (VkAllocationCallbacks*)null);
            defaultSampler = null;
        }

        public SamplerState(SamplerStateDescription desc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(desc, $"{file}, {line}")
        {
        }

        public SamplerState(SamplerStateDescription desc, string dbgName)
        {
            static VkSamplerAddressMode Address(TextureAddressMode mode) => mode switch
            {
                TextureAddressMode.Wrap => VkSamplerAddressMode.Repeat,
                TextureAddressMode.Mirror => VkSamplerAddressMode.MirroredRepeat,
                TextureAddressMode.Border => VkSamplerAddressMode.ClampToBorder,
                _ => VkSamplerAddressMode.ClampToEdge,
            };

            // D3D's filter values are bit fields.
            int filter = (int)desc.Filter;
            float minLod = Math.Max(desc.MinLOD, 0);
            VkSamplerCreateInfo info = new()
            {
                SType = VkStructureType.SamplerCreateInfo,
                MagFilter = (filter & 0x4) != 0 ? VkFilter.Linear : VkFilter.Nearest,
                MinFilter = (filter & 0x10) != 0 ? VkFilter.Linear : VkFilter.Nearest,
                MipmapMode = (filter & 0x1) != 0 ? VkSamplerMipmapMode.Linear : VkSamplerMipmapMode.Nearest,
                AddressModeU = Address(desc.AddressU),
                AddressModeV = Address(desc.AddressV),
                AddressModeW = Address(desc.AddressW),
                MipLodBias = desc.MipLODBias,
                AnisotropyEnable = (filter & 0x40) != 0,
                MaxAnisotropy = Math.Clamp(desc.MaxAnisotropy, 1, VulkanDeviceManager.MaxAnisotropy),
                CompareEnable = (filter & 0x80) != 0,
                CompareOp = (VkCompareOp)desc.ComparisonFunction,
                MinLod = minLod,
                MaxLod = Math.Max(Math.Min(desc.MaxLOD, 1000), minLod),
                // Vulkan has no arbitrary border colors without an extension.
                BorderColor = desc.BorderColor.W == 0 ? VkBorderColor.FloatTransparentBlack
                    : desc.BorderColor.X + desc.BorderColor.Y + desc.BorderColor.Z == 0 ? VkBorderColor.FloatOpaqueBlack
                    : VkBorderColor.FloatOpaqueWhite,
            };
            VkSampler result;
            VulkanDeviceManager.Api.CreateSampler(VulkanDeviceManager.Handle, &info, (VkAllocationCallbacks*)null, &result).Check();
            sampler = result;
        }

        public ulong Handle => (ulong)sampler.Handle;

        protected override void DisposeCore()
        {
            var handle = sampler;
            VulkanDeviceManager.Defer(() => VulkanDeviceManager.Api.DestroySampler(VulkanDeviceManager.Handle, handle, (VkAllocationCallbacks*)null));
        }
    }
}
