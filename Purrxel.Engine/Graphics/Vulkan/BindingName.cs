namespace Purrxel.Engine.Graphics.Vulkan
{
    /// <summary>A bucket of the name table: a shader variable name and its first slot.</summary>
    internal unsafe struct BindingName
    {
        public char* Name;
        public int Length;
        public uint Hash;
        public int Head;
    }
}
