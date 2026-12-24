namespace Purrxel.Engine.Graphics.Vulkan
{
    /// <summary>One shader variable of a pipeline and what is currently bound to it.</summary>
    internal struct BindingSlot
    {
        public ShaderBinding Binding;
        public object? Value;
        public GpuImage? Image;
        public int Next;
    }
}
