namespace Purrxel.Engine.UI
{
    using Hexa.NET.DebugDraw;
    using Purrxel.Engine.Graphics;
    using Purrxel.Engine.Graphics.Buffers;
    using Purrxel.Engine.Graphics.Vulkan;
    using System;
    using System.Numerics;

    public unsafe class DebugDrawRenderer : IDisposable
    {
        private readonly DebugDrawContext debugDrawContext;
        private readonly Dictionary<DebugDrawPrimitiveTopology, GraphicsPipelineState> pipelines = [];
        private readonly ConstantBuffer<Matrix4x4> transform;
        private readonly VertexBuffer<DebugDrawVert> vertexBuffer;
        private readonly IndexBuffer<uint> indexBuffer;

        public DebugDrawRenderer()
        {
            debugDrawContext = DebugDraw.CreateContext();
            transform = new(CpuAccessFlags.Write);
            vertexBuffer = new(CpuAccessFlags.Write, 5000);
            indexBuffer = new(CpuAccessFlags.Write, 10000);
        }

        public void BeginDraw()
        {
            DebugDraw.SetCurrentContext(debugDrawContext);
            DebugDraw.NewFrame();
        }

        public void EndDraw(IRenderTargetView rtv)
        {
            DebugDraw.Render();
            Render(VulkanDeviceManager.GraphicsContext, DebugDraw.GetDrawData(), rtv);
        }

        private GraphicsPipelineState GetPipeline(DebugDrawPrimitiveTopology topology)
        {
            if (pipelines.TryGetValue(topology, out var pipeline)) return pipeline;

            pipeline = GraphicsPipelineState.Create(new GraphicsPipelineDesc()
            {
                VertexShader = "debugdraw/vs.hlsl",
                PixelShader = "debugdraw/ps.hlsl",
            }, new GraphicsPipelineStateDesc()
            {
                Blend = BlendDescription.NonPremultiplied,
                Rasterizer = RasterizerDescription.CullNone,
                DepthStencil = DepthStencilDescription.None,
                Topology = topology switch
                {
                    DebugDrawPrimitiveTopology.PointList => PrimitiveTopology.Pointlist,
                    DebugDrawPrimitiveTopology.LineList => PrimitiveTopology.Linelist,
                    DebugDrawPrimitiveTopology.LineStrip => PrimitiveTopology.Linestrip,
                    DebugDrawPrimitiveTopology.TriangleStrip => PrimitiveTopology.Trianglestrip,
                    _ => PrimitiveTopology.Trianglelist,
                },
                InputElements =
                [
                    new("POSITION", 0, Format.R32G32B32Float, 0, 0, InputClassification.PerVertexData, 0),
                    new("TEXCOORD", 0, Format.R32G32Float, 0, 12, InputClassification.PerVertexData, 0),
                    new("COLOR", 0, Format.R8G8B8A8Unorm, 0, 20, InputClassification.PerVertexData, 0),
                ],
            });
            pipeline.Bindings.SetCBV("MVPBuffer", transform);
            pipelines.Add(topology, pipeline);
            return pipeline;
        }

        private void Render(GraphicsContext context, DebugDrawData data, IRenderTargetView rtv)
        {
            if (data.TotalVertices == 0 || data.TotalIndices == 0) return;

            if (data.TotalVertices > vertexBuffer.Count) vertexBuffer.Resize((int)(data.TotalVertices * 1.5f));
            if (data.TotalIndices > indexBuffer.Count) indexBuffer.Resize((int)(data.TotalIndices * 1.5f));

            var vertices = (DebugDrawVert*)context.Map(vertexBuffer, 0, Map.WriteDiscard).PData;
            var indices = (uint*)context.Map(indexBuffer, 0, Map.WriteDiscard).PData;
            int vertexCount = 0, indexCount = 0;
            for (int i = 0; i < data.CmdLists.Count; i++)
            {
                var cmdList = data.CmdLists[i];
                MemcpyT(cmdList.Vertices, vertices + vertexCount, cmdList.VertexCount);
                MemcpyT(cmdList.Indices, indices + indexCount, cmdList.IndexCount);
                vertexCount += (int)cmdList.VertexCount;
                indexCount += (int)cmdList.IndexCount;
            }
            context.Unmap(vertexBuffer, 0, (ulong)(vertexCount * sizeof(DebugDrawVert)));
            context.Unmap(indexBuffer, 0, (ulong)(indexCount * sizeof(uint)));

            context.SetRenderTarget(rtv);
            context.SetViewport(new(data.Viewport.X, data.Viewport.Y, data.Viewport.Width, data.Viewport.Height, 0, 1));
            vertexBuffer.Bind(context);
            indexBuffer.Bind(context);

            int vertexOffset = 0;
            uint indexOffset = 0;
            for (int i = 0; i < data.CmdLists.Count; i++)
            {
                var cmdList = data.CmdLists[i];
                for (int j = 0; j < cmdList.Commands.Count; j++)
                {
                    DebugDrawCommand cmd = cmdList.Commands[j];
                    transform.Update(context, Matrix4x4.Transpose(cmd.Transform * data.Camera));
                    context.SetGraphicsPipelineState(GetPipeline(cmd.Topology));
                    context.DrawIndexedInstanced((uint)(int)cmd.IndexCount, 1, indexOffset, vertexOffset, 0);
                    vertexOffset += (int)cmd.VertexCount;
                    indexOffset += cmd.IndexCount;
                }
            }

            context.ClearState();
        }

        public void Dispose()
        {
            foreach (var pipeline in pipelines.Values) pipeline.Dispose();
            pipelines.Clear();
            transform.Dispose();
            vertexBuffer.Dispose();
            indexBuffer.Dispose();
            debugDrawContext.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
