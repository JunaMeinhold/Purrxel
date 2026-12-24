namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.Vulkan;
    using System.Numerics;
    using Purrxel.Engine.Debugging;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    public unsafe class GraphicsPipelineState : VulkanPipelineState
    {
        private readonly GraphicsPipeline pipeline;
        private GraphicsPipelineStateDesc state;
        private readonly Dictionary<TargetFormats, VkPipeline> pipelines = [];
        private readonly string dbgName;

        internal record struct TargetFormats(VkFormat C0, VkFormat C1, VkFormat C2, VkFormat C3, int Count, VkFormat Depth);

        public static GraphicsPipelineState Create(GraphicsPipelineDesc desc, GraphicsPipelineStateDesc stateDesc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            string dbgName = $"{file}, {line}";
            GraphicsPipeline pipeline = new(desc, dbgName);
            GraphicsPipelineState pipelineState = new(pipeline, stateDesc, dbgName);
            pipeline.Dispose();
            return pipelineState;
        }

        public static GraphicsPipelineState Create(GraphicsPipelineStateDescEx desc, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            return Create(desc.Pipeline, desc.State, file, line);
        }

        public GraphicsPipelineState(GraphicsPipeline pipeline, GraphicsPipelineStateDesc desc, string dbgName = "")
        {
            pipeline.AddRef();
            this.pipeline = pipeline;
            state = desc;
            this.dbgName = dbgName;
            pipeline.OnCompile += OnPipelineCompile;
        }

        public GraphicsPipeline Pipeline => pipeline;

        public ResourceBindingList Bindings { get; } = new();

        public bool IsValid => pipeline.IsValid;

        public bool IsInitialized => pipeline.IsInitialized;

        public string DebugName => dbgName;

        public GraphicsPipelineStateDesc Description => state;

        public PrimitiveTopology Topology
        {
            get => state.Topology;
            set
            {
                if (state.Topology == value) return;
                state.Topology = value;
                Release(); // baked into the pipeline objects
            }
        }

        public Vector4 BlendFactor
        {
            get => state.BlendFactor;
            set => state.BlendFactor = value;
        }

        public uint StencilRef
        {
            get => state.StencilRef;
            set => state.StencilRef = value;
        }

        public void Begin(GraphicsContext context) => SetState(context);

        public void End(GraphicsContext context) => UnsetState(context);

        internal override void SetState(GraphicsContext context) => context.GraphicsState = this;

        internal override void UnsetState(GraphicsContext context) => context.GraphicsState = null;

        internal PipelineBindings Layout => pipeline.Layout;

        /// <summary>Whether the pipeline reads vertex buffers. Valid once it has been created.</summary>
        internal bool HasVertexInput { get; private set; }

        private void OnPipelineCompile(IPipeline pipe) => Release();

        internal VkPipeline GetPipeline(TargetFormats formats)
        {
            if (!pipelines.TryGetValue(formats, out var created))
            {
                created = CreatePipeline(formats);
                pipelines.Add(formats, created);
            }
            return created;
        }

        private VkPipeline CreatePipeline(TargetFormats formats)
        {
            var api = VulkanDeviceManager.Api;
            nint entry = 0;
            var stages = stackalloc VkPipelineShaderStageCreateInfo[5];
            var modules = stackalloc VkShaderModule[5];
            for (int i = 0; i < pipeline.Shaders.Count; i++)
            {
                modules[i] = ShaderModules.Create(pipeline.Shaders[i]);
                stages[i] = new()
                {
                    SType = VkStructureType.PipelineShaderStageCreateInfo,
                    Stage = (VkShaderStageFlags)pipeline.Shaders[i].VkStage,
                    Module = modules[i],
                    PName = (byte*)Marshal.StringToHGlobalAnsi(pipeline.Shaders[i].EntryPoint),
                };
            }

            // Vertex layout: match the description to the shader inputs by semantic, or derive it from the shader.
            var inputs = pipeline.Shaders.FirstOrDefault(s => s.Stage == ShaderStage.Vertex)?.Inputs ?? [];
            var elements = state.InputElements ?? [.. inputs.Select(x => new InputElementDescription(x.Semantic, x.SemanticIndex, x.Format, 0, -1, InputClassification.PerVertexData, 0))];

            var attributes = stackalloc VkVertexInputAttributeDescription[elements.Length + 1];
            var bindings = stackalloc VkVertexInputBindingDescription[8];
            var offsets = stackalloc uint[8];
            for (int i = 0; i < 8; i++) offsets[i] = 0;
            uint attributeCount = 0;
            int slotMask = 0;
            var perInstance = 0;

            foreach (var element in elements)
            {
                uint offset = element.AlignedByteOffset < 0 ? offsets[element.Slot] : (uint)element.AlignedByteOffset;
                offsets[element.Slot] = offset + SizeOf(element.Format);
                slotMask |= 1 << element.Slot;
                if (element.Classification == InputClassification.PerInstanceData) perInstance |= 1 << element.Slot;

                foreach (var input in inputs)
                {
                    if (input.SemanticIndex == element.SemanticIndex && string.Equals(input.Semantic, element.SemanticName, StringComparison.OrdinalIgnoreCase))
                    {
                        attributes[attributeCount++] = new() { Location = input.Location, Binding = (uint)element.Slot, Format = (VkFormat)element.Format, Offset = offset };
                        break;
                    }
                }
            }

            uint bindingCount = 0;
            for (int slot = 0; slot < 8; slot++)
            {
                if ((slotMask & (1 << slot)) == 0) continue;
                bindings[bindingCount++] = new()
                {
                    Binding = (uint)slot,
                    Stride = offsets[slot],
                    InputRate = (perInstance & (1 << slot)) != 0 ? VkVertexInputRate.Instance : VkVertexInputRate.Vertex,
                };
            }

            VkPipelineVertexInputStateCreateInfo vertexInput = new()
            {
                SType = VkStructureType.PipelineVertexInputStateCreateInfo,
                VertexBindingDescriptionCount = bindingCount,
                PVertexBindingDescriptions = bindings,
                VertexAttributeDescriptionCount = attributeCount,
                PVertexAttributeDescriptions = attributes,
            };
            VkPipelineInputAssemblyStateCreateInfo assembly = new()
            {
                SType = VkStructureType.PipelineInputAssemblyStateCreateInfo,
                Topology = state.Topology switch
                {
                    PrimitiveTopology.Pointlist => VkPrimitiveTopology.PointList,
                    PrimitiveTopology.Linelist => VkPrimitiveTopology.LineList,
                    PrimitiveTopology.Linestrip => VkPrimitiveTopology.LineStrip,
                    PrimitiveTopology.Trianglestrip => VkPrimitiveTopology.TriangleStrip,
                    _ => VkPrimitiveTopology.TriangleList,
                },
            };
            VkPipelineViewportStateCreateInfo viewport = new()
            {
                SType = VkStructureType.PipelineViewportStateCreateInfo,
                ViewportCount = 1,
                ScissorCount = 1,
            };
            VkPipelineRasterizationStateCreateInfo rasterizer = new()
            {
                SType = VkStructureType.PipelineRasterizationStateCreateInfo,
                PolygonMode = state.Rasterizer.FillMode == FillMode.Wireframe ? VkPolygonMode.Line : VkPolygonMode.Fill,
                DepthClampEnable = !state.Rasterizer.DepthClipEnable,
                DepthBiasEnable = state.Rasterizer.DepthBias != 0 || state.Rasterizer.SlopeScaledDepthBias != 0,
                DepthBiasConstantFactor = state.Rasterizer.DepthBias,
                DepthBiasClamp = state.Rasterizer.DepthBiasClamp,
                DepthBiasSlopeFactor = state.Rasterizer.SlopeScaledDepthBias,
                CullMode = state.Rasterizer.CullMode switch
                {
                    CullMode.Front => VkCullModeFlags.FrontBit,
                    CullMode.Back => VkCullModeFlags.BackBit,
                    _ => VkCullModeFlags.None,
                },
                // The viewport is flipped to keep D3D's clip space, so winding carries over unchanged.
                FrontFace = state.Rasterizer.FrontCounterClockwise ? VkFrontFace.CounterClockwise : VkFrontFace.Clockwise,
                LineWidth = 1,
            };
            VkPipelineMultisampleStateCreateInfo multisample = new()
            {
                SType = VkStructureType.PipelineMultisampleStateCreateInfo,
                RasterizationSamples = VkSampleCountFlags.Count1Bit,
                AlphaToCoverageEnable = state.Blend.AlphaToCoverageEnable,
            };
            VkPipelineDepthStencilStateCreateInfo depth = new()
            {
                SType = VkStructureType.PipelineDepthStencilStateCreateInfo,
                DepthTestEnable = state.DepthStencil.DepthEnable,
                DepthWriteEnable = state.DepthStencil.DepthEnable && state.DepthStencil.DepthWriteMask == DepthWriteMask.All,
                DepthCompareOp = (VkCompareOp)state.DepthStencil.DepthFunc,
                StencilTestEnable = state.DepthStencil.StencilEnable,
                Front = Convert(state.DepthStencil.FrontFace),
                Back = Convert(state.DepthStencil.BackFace),
            };

            var blendStates = stackalloc VkPipelineColorBlendAttachmentState[4];
            for (int i = 0; i < 4; i++)
            {
                var target = state.Blend.RenderTarget[state.Blend.IndependentBlendEnable ? i : 0];
                blendStates[i] = new()
                {
                    BlendEnable = target.IsBlendEnabled,
                    SrcColorBlendFactor = Convert(target.SourceBlend),
                    DstColorBlendFactor = Convert(target.DestinationBlend),
                    ColorBlendOp = (VkBlendOp)target.BlendOperation,
                    SrcAlphaBlendFactor = Convert(target.SourceBlendAlpha),
                    DstAlphaBlendFactor = Convert(target.DestinationBlendAlpha),
                    AlphaBlendOp = (VkBlendOp)target.BlendOperationAlpha,
                    ColorWriteMask = (VkColorComponentFlags)(int)target.RenderTargetWriteMask,
                };
            }
            VkPipelineColorBlendStateCreateInfo blend = new()
            {
                SType = VkStructureType.PipelineColorBlendStateCreateInfo,
                AttachmentCount = (uint)formats.Count,
                PAttachments = blendStates,
            };

            HasVertexInput = bindingCount != 0;

            var dynamicStates = stackalloc VkDynamicState[] { VkDynamicState.Viewport, VkDynamicState.Scissor, VkDynamicState.BlendConstants, VkDynamicState.StencilReference, VkDynamicState.VertexInputBindingStride };
            VkPipelineDynamicStateCreateInfo dynamic = new()
            {
                SType = VkStructureType.PipelineDynamicStateCreateInfo,
                DynamicStateCount = bindingCount == 0 ? 4u : 5u,
                PDynamicStates = dynamicStates,
            };

            var colorFormats = stackalloc VkFormat[] { formats.C0, formats.C1, formats.C2, formats.C3 };
            VkPipelineRenderingCreateInfo rendering = new()
            {
                SType = VkStructureType.PipelineRenderingCreateInfo,
                ColorAttachmentCount = (uint)formats.Count,
                PColorAttachmentFormats = colorFormats,
                DepthAttachmentFormat = formats.Depth,
            };

            VkGraphicsPipelineCreateInfo info = new()
            {
                SType = VkStructureType.GraphicsPipelineCreateInfo,
                PNext = &rendering,
                StageCount = (uint)pipeline.Shaders.Count,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &assembly,
                PViewportState = &viewport,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PDepthStencilState = &depth,
                PColorBlendState = &blend,
                PDynamicState = &dynamic,
                Layout = pipeline.Layout.Layout,
            };
            VkPipeline result;
            api.CreateGraphicsPipelines(VulkanDeviceManager.Handle, default, 1, &info, (VkAllocationCallbacks*)null, &result).Check();

            for (int i = 0; i < pipeline.Shaders.Count; i++)
            {
                Marshal.FreeHGlobal((nint)stages[i].PName);
                api.DestroyShaderModule(VulkanDeviceManager.Handle, modules[i], (VkAllocationCallbacks*)null);
            }

            return result;
        }

        private VkStencilOpState Convert(DepthStencilOperationDescription face) => new()
        {
            FailOp = (VkStencilOp)face.StencilFailOp,
            PassOp = (VkStencilOp)face.StencilPassOp,
            DepthFailOp = (VkStencilOp)face.StencilDepthFailOp,
            CompareOp = (VkCompareOp)face.StencilFunc,
            CompareMask = state.DepthStencil.StencilReadMask,
            WriteMask = state.DepthStencil.StencilWriteMask,
        };

        private static VkBlendFactor Convert(Blend blend) => blend switch
        {
            Blend.One => VkBlendFactor.One,
            Blend.SrcColor => VkBlendFactor.SrcColor,
            Blend.InvSrcColor => VkBlendFactor.OneMinusSrcColor,
            Blend.SrcAlpha => VkBlendFactor.SrcAlpha,
            Blend.InvSrcAlpha => VkBlendFactor.OneMinusSrcAlpha,
            Blend.DestAlpha => VkBlendFactor.DstAlpha,
            Blend.InvDestAlpha => VkBlendFactor.OneMinusDstAlpha,
            Blend.DestColor => VkBlendFactor.DstColor,
            Blend.InvDestColor => VkBlendFactor.OneMinusDstColor,
            Blend.SrcAlphaSat => VkBlendFactor.SrcAlphaSaturate,
            Blend.BlendFactor => VkBlendFactor.ConstantColor,
            Blend.InvBlendFactor => VkBlendFactor.OneMinusConstantColor,
            Blend.Src1Color => VkBlendFactor.Src1Color,
            Blend.InvSrc1Color => VkBlendFactor.OneMinusSrc1Color,
            Blend.Src1Alpha => VkBlendFactor.Src1Alpha,
            Blend.InvSrc1Alpha => VkBlendFactor.OneMinusSrc1Alpha,
            _ => VkBlendFactor.Zero,
        };

        private static uint SizeOf(Format format) => format switch
        {
            Format.R8G8B8A8Unorm or Format.B8G8R8A8Unorm or Format.R32Uint or Format.R32Sint or Format.R32Float or Format.R16G16Float => 4,
            Format.R32G32Float or Format.R32G32Uint or Format.R32G32Sint or Format.R16G16B16A16Float => 8,
            Format.R32G32B32Float or Format.R32G32B32Uint or Format.R32G32B32Sint => 12,
            Format.R32G32B32A32Float or Format.R32G32B32A32Uint or Format.R32G32B32A32Sint => 16,
            _ => throw new NotSupportedException($"Vertex format {format}"),
        };

        private void Release()
        {
            VkPipeline[] old = [.. pipelines.Values];
            pipelines.Clear();
            VulkanDeviceManager.Defer(() =>
            {
                foreach (var handle in old)
                {
                    VulkanDeviceManager.Api.DestroyPipeline(VulkanDeviceManager.Handle, handle, (VkAllocationCallbacks*)null);
                }
            });
        }

        protected override void DisposeCore()
        {
            pipeline.OnCompile -= OnPipelineCompile;
            Release();
            pipeline.Dispose();
        }
    }
}
