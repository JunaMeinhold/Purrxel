namespace Purrxel.Engine.Graphics.Vulkan
{
    public abstract class VulkanPipelineState : DisposableRefBase
    {
        internal abstract void SetState(GraphicsContext context);

        internal abstract void UnsetState(GraphicsContext context);
    }
}
