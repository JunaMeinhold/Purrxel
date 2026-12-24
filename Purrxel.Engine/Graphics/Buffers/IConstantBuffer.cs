namespace Purrxel.Engine.Graphics.Buffers
{
    using Purrxel.Engine.Graphics;
    using Purrxel.Engine.Graphics.Vulkan;

    public interface IConstantBuffer<T> : IConstantBuffer where T : unmanaged
    {
        void Resize(int length);

        void Update(GraphicsContext context, T value);

        void UpdateRange(GraphicsContext context, T[] value);

        unsafe void UpdateRange(GraphicsContext context, T* value, int length);
    }

    public interface IConstantBuffer : IBuffer, IDisposable
    {
        void Update(GraphicsContext context);
    }
}