namespace Purrxel.Engine.Graphics.Buffers
{
    using Purrxel.Engine.Graphics.Vulkan;
    using Purrxel.Engine.Resources;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Keeps a CPU copy and places it in the frame's upload ring when bound, so every draw sees the value set before it.
    /// </summary>
    public unsafe class ConstantBuffer<T> : Resource, IConstantBuffer<T> where T : unmanaged
    {
        private T* items;
        private int count;

        private BufferRange range;
        private ulong rangeFrame;

        public ConstantBuffer(CpuAccessFlags accessFlags, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(1, accessFlags)
        {
        }

        public ConstantBuffer(int count, CpuAccessFlags accessFlags, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            this.count = count;
            items = AllocT<T>(count);
            ZeroMemoryT(items, count);
        }

        public ConstantBuffer(T value, CpuAccessFlags accessFlags, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : this(1, accessFlags)
        {
            *items = value;
        }

        public T this[int index]
        {
            get => items[index];
            set
            {
                items[index] = value;
                rangeFrame = 0;
            }
        }

        public T* Local => items;

        public ref T Data => ref items[0];

        public BufferRange GetRange(uint minimumSize)
        {
            ulong size = (ulong)(sizeof(T) * count);
            ulong required = Math.Max(size, minimumSize);
            if (rangeFrame != VulkanDeviceManager.FrameNumber || range.Size < required)
            {
                var slice = VulkanDeviceManager.Ring.Allocate(required, VulkanDeviceManager.UniformAlignment);
                System.Buffer.MemoryCopy(items, slice.Data, required, size);
                new Span<byte>(slice.Data + size, (int)(required - size)).Clear();
                range = new((ulong)slice.Buffer.Handle, slice.Offset, required);
                rangeFrame = VulkanDeviceManager.FrameNumber;
            }
            return range;
        }

        /// <summary>Publishes changes made through <see cref="Local"/>.</summary>
        public void Update(GraphicsContext context) => rangeFrame = 0;

        public void Update(GraphicsContext context, T value)
        {
            *items = value;
            rangeFrame = 0;
        }

        public void UpdateRange(GraphicsContext context, T* values, int length)
        {
            if (length > count) throw new ArgumentOutOfRangeException(nameof(length));
            System.Buffer.MemoryCopy(values, items, sizeof(T) * count, sizeof(T) * length);
            rangeFrame = 0;
        }

        public void UpdateRange(GraphicsContext context, T[] values)
        {
            fixed (T* pValues = values)
            {
                UpdateRange(context, pValues, values.Length);
            }
        }

        public void Resize(int length)
        {
            Free(items);
            items = AllocT<T>(length);
            ZeroMemoryT(items, length);
            count = length;
            rangeFrame = 0;
        }

        protected override void DisposeCore()
        {
            if (items != null)
            {
                Free(items);
                items = null;
                count = 0;
            }
        }
    }
}
