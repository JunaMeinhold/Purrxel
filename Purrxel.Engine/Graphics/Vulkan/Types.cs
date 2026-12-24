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

    public enum PrimitiveTopology
    { Undefined, Pointlist, Linelist, Linestrip, Trianglelist, Trianglestrip }

    public enum Blend
    { Zero, One, SrcColor, InvSrcColor, SrcAlpha, InvSrcAlpha, DestAlpha, InvDestAlpha, DestColor, InvDestColor, SrcAlphaSat, BlendFactor, InvBlendFactor, Src1Color, InvSrc1Color, Src1Alpha, InvSrc1Alpha }

    public enum BlendOp
    { Add, Subtract, RevSubtract, Min, Max }

    public enum LogicOp
    { Clear, Set, Copy, CopyInverted, Noop, Invert, And, Nand, Or, Nor, Xor, Equiv, AndReverse, AndInverted, OrReverse, OrInverted }

    [Flags]
    public enum ColorWriteEnable
    { Red = 1, Green = 2, Blue = 4, Alpha = 8, All = 15 }

    public enum StencilOp
    { Keep, Zero, Replace, IncrSat, DecrSat, Invert, Incr, Decr }

    public enum ConservativeRasterizationMode
    { Off, On }

    public enum CullMode
    { None, Front, Back }

    public enum FillMode
    { Solid, Wireframe }

    public enum ComparisonFunc
    { Never, Less, Equal, LessEqual, Greater, NotEqual, GreaterEqual, Always }

    public enum DepthWriteMask
    { Zero, All }

    public enum Filter
    {
        MinMagMipPoint = 0x0,
        MinMagPointMipLinear = 0x1,
        MinPointMagLinearMipPoint = 0x4,
        MinPointMagMipLinear = 0x5,
        MinLinearMagMipPoint = 0x10,
        MinLinearMagPointMipLinear = 0x11,
        MinMagLinearMipPoint = 0x14,
        MinMagMipLinear = 0x15,
        Anisotropic = 0x55,
        ComparisonMinMagMipPoint = 0x80,
        ComparisonMinMagLinearMipPoint = 0x94,
        ComparisonMinMagMipLinear = 0x95,
        ComparisonAnisotropic = 0xd5,
    }

    public enum TextureAddressMode
    { Wrap, Mirror, Clamp, Border }

    public enum InputClassification
    { PerVertexData, PerInstanceData }

    [Flags]
    public enum ClearFlag
    { Depth = 1, Stencil = 2 }

    public enum Map
    { Read, Write, WriteDiscard, WriteNoOverwrite }

    [Flags]
    public enum ResourceMiscFlag
    { None = 0, GenerateMips = 1, Shared = 2, Texturecube = 4 }

    public struct SampleDesc(uint count, uint quality)
    {
        public uint Count = count;
        public uint Quality = quality;
    }

    public unsafe struct MappedSubresource
    {
        public void* PData;
        public uint RowPitch;
        public uint DepthPitch;

        public readonly Span<T> AsSpan<T>(int length) where T : unmanaged => new(PData, length);
    }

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

    public struct InputElementDescription
    {
        public string SemanticName;
        public int SemanticIndex;
        public Format Format;
        public int Slot;
        public int AlignedByteOffset;
        public InputClassification Classification;
        public int InstanceDataStepRate;

        public InputElementDescription(string semanticName, int semanticIndex, Format format, int slot, int alignedByteOffset, InputClassification classification, int instanceDataStepRate)
        {
            SemanticName = semanticName;
            SemanticIndex = semanticIndex;
            Format = format;
            Slot = slot;
            AlignedByteOffset = alignedByteOffset;
            Classification = classification;
            InstanceDataStepRate = instanceDataStepRate;
        }
    }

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

    public struct GraphicsPipelineStateDescEx
    {
        public GraphicsPipelineDesc Pipeline;
        public GraphicsPipelineStateDesc State;
    }

    public record struct BufferRange(ulong Buffer, ulong Offset, ulong Size);
}
