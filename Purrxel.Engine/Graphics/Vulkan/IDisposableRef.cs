namespace Purrxel.Engine.Graphics.Vulkan
{
    public interface IDisposableRef : IDisposable
    {
        void AddRef();
    }
}