namespace Purrxel.Engine.Graphics.Vulkan
{
    /// <summary>A GPU object waiting until no frame in flight uses it. A value, so queueing it does not allocate.</summary>
    internal readonly struct Deletion
    {
        public readonly DeletionKind Kind;
        public readonly ulong Handle;
        public readonly Allocation Memory;

        public Deletion(DeletionKind kind, ulong handle, Allocation memory = default)
        {
            Kind = kind;
            Handle = handle;
            Memory = memory;
        }
    }
}
