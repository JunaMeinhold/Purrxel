namespace Purrxel.Renderers
{
    using Hexa.NET.DebugDraw;
    using Hexa.NET.ImGui;
    using Purrxel;
    using Purrxel.Engine.Core;
    using Purrxel.Engine.Core.Input;
    using Purrxel.Engine.Core.Input.Events;
    using Purrxel.Engine.Graphics;
    using Purrxel.Engine.Graphics.Buffers;
    using Purrxel.Engine.Graphics.Vulkan;
    using Purrxel.Engine.Scenes;
    using Purrxel.Engine.Windows;
    using Purrxel.Graphics.Graph;
    using Purrxel.Graphics.Passes;
    using System.Numerics;
    using Hexa.NET.Utilities.Text;
    using System.Runtime.CompilerServices;

    public class SceneRenderer : ISceneRenderer
    {
        private ConstantBuffer<CBCamera> cameraBuffer;

        private SwapChain swapChain;

        private SamplerState anisotropicClampSampler;
        private SamplerState pointClampSampler;
        private SamplerState linearClampSampler;

        private PerlinNoiseWidget perlinNoiseWidget;
        private WorldProfilerWidget profilerWidget = new();

        private int rendererWidth;
        private int rendererHeight;

        private readonly GraphResourceBuilder resourceBuilder = new();
        private List<RenderPass> passes = [];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Initialize(GameWindow window)
        {
            swapChain = window.SwapChain;
            rendererWidth = 1920;//2560;
            rendererHeight = 1080;//1440;

            anisotropicClampSampler = new(SamplerStateDescription.AnisotropicClamp);
            pointClampSampler = new(SamplerStateDescription.PointClamp);
            linearClampSampler = new(SamplerStateDescription.LinearClamp);

            GlobalResourceList.SetSampler("linearClampSampler", linearClampSampler);
            GlobalResourceList.SetSampler("pointClampSampler", pointClampSampler);
            GlobalResourceList.SetSampler("anisotropicClampSampler", anisotropicClampSampler);

            passes = new()
            {
                new LightUpdatePass(),
                new ShadowMapPass(),
                new DeferredGeometryPass(),
                new AOPass(),
                new DeferredLightPass(),
                new ForwardLightPass(),
                new PostProcessingPass(),
                new OverlayPass()
            };

            resourceBuilder.Viewport = new(rendererWidth, rendererHeight);
            resourceBuilder.OutputViewport = swapChain.Viewport;
            resourceBuilder.Output = swapChain.RTV;
            cameraBuffer = resourceBuilder.CreateConstantBuffer<CBCamera>("CameraBuffer", CpuAccessFlags.Write).Value!;
            var depthStencil = resourceBuilder.CreateDepthStencilBuffer("DepthStencil", new(Format.D32Float, rendererWidth, rendererHeight, 1), ResourceCreationFlags.None).Value!;

            GlobalResourceList.SetCBV("CameraBuffer", cameraBuffer);
            GlobalResourceList.SetSRV("DepthTex", depthStencil);

            foreach (var pass in passes)
            {
                pass.Configure(resourceBuilder);
            }

            resourceBuilder.CreateResources();

            foreach (var pass in passes)
            {
                pass.Init(resourceBuilder);
            }

            Keyboard.KeyUp += Keyboard_OnKeyUp;

            perlinNoiseWidget = new();
        }

        private void Keyboard_OnKeyUp(object? sender, KeyboardEventArgs e)
        {
            if (e.KeyCode == Key.F1)
            {
                if (Time.TimeScale > 0)
                {
                    Time.TimeScale = 0;
                }
                else
                {
                    Time.TimeScale = 60 * 10;
                }
            }
        }

        public void Resize(GameWindow window)
        {
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public unsafe void Render(GraphicsContext context, Camera camera, Scene scene)
        {
            perlinNoiseWidget.Draw(context);
            profilerWidget.Draw();

            byte* fpsBuffer = stackalloc byte[64];
            StrBuilder fps = new(fpsBuffer, 64);
            fps.Reset();
            fps.Append(1 / Time.Delta, 2);
            fps.Append(" FPS / "u8);
            fps.Append(Time.Delta * 1000, 2);
            fps.Append("ms"u8);
            fps.End();
            ImGui.Text(fps);
            ImGui.InputFloat("TimeScale", ref Time.TimeScale);
            float gt = Time.GameTime;
            if (ImGui.InputFloat("GameTime", ref gt))
            {
                Time.GameTime = gt;
            }
            var isSimulating = scene.IsSimulating;
            if (ImGui.Checkbox("Simulate", ref isSimulating))
            {
                scene.IsSimulating = isSimulating;
            }

            DebugDraw.SetCamera(camera.Transform.ViewProjection);

            cameraBuffer.Update(context, new CBCamera(camera, new Vector2(rendererWidth, rendererHeight)));

            resourceBuilder.OutputViewport = swapChain.Viewport;
            resourceBuilder.Output = swapChain.RTV;

            foreach (var pass in passes)
            {
                pass.Execute(context, scene, camera, resourceBuilder);
            }
        }

        public void Dispose()
        {
            foreach (var pass in passes)
            {
                pass.Dispose();
            }

            resourceBuilder.ReleaseResources();
        }
    }
}