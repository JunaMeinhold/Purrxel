namespace Purrxel.Engine.Graphics.Vulkan
{
    using System.Numerics;

    public abstract class DisposableBase : IDisposable
    {
        public bool IsDisposed { get; private set; }

        protected abstract void DisposeCore();

        public void Dispose()
        {
            if (IsDisposed) return;
            DisposeCore();
            IsDisposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
