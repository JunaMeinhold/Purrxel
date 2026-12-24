namespace Purrxel.Engine.Graphics.Buffers
{
    using Purrxel.Engine.Graphics;
    using Purrxel.Engine.Graphics.Vulkan;
    using Purrxel.Engine.Resources;

    public unsafe class VertexBuffer<T> : Resource, IDeviceBuffer where T : unmanaged
    {
        private int vertexCount;
        private GpuBuffer buffer;
        private readonly uint stride = (uint)sizeof(T);
        private readonly bool canWrite;
        private readonly bool canRead;

        public VertexBuffer(CpuAccessFlags cpuAccessFlags, int capacity)
        {
            vertexCount = capacity;
            canWrite = (cpuAccessFlags & CpuAccessFlags.Write) != 0;
            canRead = (cpuAccessFlags & CpuAccessFlags.Read) != 0;
            buffer = Create(capacity);
        }

        public VertexBuffer(CpuAccessFlags cpuAccessFlags, Span<T> vertices) : this(cpuAccessFlags, vertices.Length)
        {
            fixed (T* pVertices = vertices)
            {
                VulkanDeviceManager.GraphicsContext.UploadBuffer(buffer, 0, pVertices, (ulong)(vertices.Length * sizeof(T)));
            }
        }

        private static GpuBuffer Create(int capacity) => new((ulong)(capacity * sizeof(T)), Hexa.NET.Vulkan.VkBufferUsageFlags.VertexBufferBit);

        GpuBuffer IDeviceBuffer.Buffer => buffer;

        public BufferRange GetRange(uint minimumSize) => new((ulong)buffer.Handle.Handle, 0, buffer.Size);

        public int Count => vertexCount;

        public unsafe int Stride { get; } = sizeof(T);


        public bool CanWrite => canWrite;

        public bool CanRead => canRead;

        public void Resize(int size)
        {
            buffer.Dispose();
            buffer = Create(size);
            vertexCount = size;
        }

        public void Write(GraphicsContext context, T* verts, int count)
        {
            context.UploadBuffer(buffer, 0, verts, (ulong)(count * sizeof(T)));
        }

        public void Bind(GraphicsContext context)
        {
            Bind(context, 0);
        }

        public void Bind(GraphicsContext context, int slot)
        {
            context.SetVertexBuffer((uint)slot, this, stride);
        }

        protected override void DisposeCore() => buffer.Dispose();
    }
}
