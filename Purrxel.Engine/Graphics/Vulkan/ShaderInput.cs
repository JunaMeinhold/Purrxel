namespace Purrxel.Engine.Graphics.Vulkan
{
    public struct ShaderInput
    {
        public string Semantic;
        public int SemanticIndex;
        public uint Location;
        public Format Format;

        public ShaderInput(string semantic, int semanticIndex, uint location, Format format)
        {
            Semantic = semantic;
            SemanticIndex = semanticIndex;
            Location = location;
            Format = format;
        }
    }
}
