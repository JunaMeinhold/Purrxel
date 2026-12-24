namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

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
}
