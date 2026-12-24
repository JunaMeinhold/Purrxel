namespace Purrxel.Engine.Graphics.Buffers
{
    using Purrxel.Engine.Graphics;
    using Purrxel.Engine.Graphics.Vulkan;
    using Purrxel.Engine.Resources;
    using System.Runtime.CompilerServices;

    public unsafe class IndexBuffer<T> : Resource, IDeviceBuffer where T : unmanaged
    {
        private int indexCount;
        private GpuBuffer buffer;
        private readonly Format format;
        private readonly IndexFormat indexFormat;
        private readonly bool canWrite;
        private readonly bool canRead;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IndexBuffer(CpuAccessFlags cpuAccessFlags, int capacity)
        {
            if (typeof(T) == typeof(uint))
            {
                indexFormat = IndexFormat.UInt32;
            }
            else if (typeof(T) == typeof(ushort))
            {
                indexFormat = IndexFormat.UInt16;
            }
            else
            {
                throw new("Index buffers can only be type of uint or ushort");
            }
            format = typeof(T) == typeof(uint) ? Format.R32Uint : Format.R16Uint;

            indexCount = capacity;
            canWrite = (cpuAccessFlags & CpuAccessFlags.Write) != 0;
            canRead = (cpuAccessFlags & CpuAccessFlags.Read) != 0;
            buffer = Create(capacity);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IndexBuffer(CpuAccessFlags cpuAccessFlags, Span<T> indices)
        {
            if (typeof(T) == typeof(uint))
            {
                indexFormat = IndexFormat.UInt32;
            }
            else if (typeof(T) == typeof(ushort))
            {
                indexFormat = IndexFormat.UInt16;
            }
            else
            {
                throw new("Index buffers can only be type of uint or ushort");
            }
            format = typeof(T) == typeof(uint) ? Format.R32Uint : Format.R16Uint;

            indexCount = indices.Length;
            canWrite = (cpuAccessFlags & CpuAccessFlags.Write) != 0;
            canRead = (cpuAccessFlags & CpuAccessFlags.Read) != 0;
            buffer = Create(indices.Length);

            fixed (T* pData = indices)
            {
                VulkanDeviceManager.GraphicsContext.UploadBuffer(buffer, 0, pData, (ulong)(indices.Length * sizeof(T)));
            }
        }

        private static GpuBuffer Create(int capacity) => new((ulong)(capacity * sizeof(T)), Hexa.NET.Vulkan.VkBufferUsageFlags.IndexBufferBit);

        GpuBuffer IDeviceBuffer.Buffer => buffer;

        public BufferRange GetRange(uint minimumSize) => new((ulong)buffer.Handle.Handle, 0, buffer.Size);

        public int Count => indexCount;


        public IndexFormat IndexFormat => indexFormat;

        public bool CanWrite => canWrite;

        public bool CanRead => canRead;

        public void Resize(int size)
        {
            buffer.Dispose();
            buffer = Create(size);
            indexCount = size;
        }

        public void Write(GraphicsContext context, T* verts, int count)
        {
            context.UploadBuffer(buffer, 0, verts, (ulong)(count * sizeof(T)));
        }

        public void Bind(GraphicsContext context)
        {
            context.SetIndexBuffer(this, format, 0);
        }

        protected override void DisposeCore() => buffer.Dispose();
    }
}
