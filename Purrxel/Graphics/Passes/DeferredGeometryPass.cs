namespace Purrxel.Graphics.Passes
{
    using Purrxel.Engine.Graphics;
    using Purrxel.Engine.Graphics.Vulkan;
    using Purrxel.Engine.Scenes;
    using Purrxel.Graphics.Graph;

    public class DeferredGeometryPass : RenderPass
    {
        private ResourceRef<GBuffer> gbuffer = null!;
        private ResourceRef<DepthStencil> depthStencil = null!;

        public override void Configure(GraphResourceBuilder creator)
        {
            gbuffer = creator.CreateGBuffer("GBuffer", new((int)creator.Viewport.Width, (int)creator.Viewport.Height, [Format.R16G16B16A16Float, Format.R8G8B8A8Unorm, Format.R16G16B16A16Float, Format.R16G16B16A16Float]));
            depthStencil = creator.GetDepthStencilBuffer("DepthStencil");
        }

        public override void Init(GraphResourceBuilder creator)
        {
            var gbuffer = this.gbuffer.Value!;
            GlobalResourceList.SetSRV("GBufferA", gbuffer.SRVs[0]);
            GlobalResourceList.SetSRV("GBufferB", gbuffer.SRVs[1]);
            GlobalResourceList.SetSRV("GBufferC", gbuffer.SRVs[2]);
            GlobalResourceList.SetSRV("GBufferD", gbuffer.SRVs[3]);
        }

        public override void Execute(GraphicsContext context, Scene scene, Camera camera, GraphResourceBuilder creator)
        {
            var gbuffer = this.gbuffer.Value!;
            var depthStencil = this.depthStencil.Value!;

            gbuffer.Clear(context, default);
            depthStencil.Clear(context, ClearFlag.Depth | ClearFlag.Stencil, 1, 0);

            gbuffer.SetTarget(context, depthStencil);
            context.SetViewport(gbuffer.Viewport);

            scene.RenderSystem.Draw(context, RenderQueueIndex.Geometry, PassIdentifer.DeferredPass, camera);

            context.ClearState();
        }
    }
}