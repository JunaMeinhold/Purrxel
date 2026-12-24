namespace Purrxel.Engine.Graphics.Vulkan
{
    using Hexa.NET.DXC;
    using Hexa.NET.SPIRVReflect;
    using Hexa.NET.Vulkan;
    using HexaGen.Runtime;
    using HexaGen.Runtime.COM;
    using static Hexa.NET.Utilities.Utils;
    using Purrxel.Engine.Debugging;
    using Purrxel.Engine.IO;
    using System.Runtime.InteropServices;

    /// <summary>Compiles HLSL to SPIR-V with DXC.</summary>
    public static unsafe class ShaderCompiler
    {
        private static ComPtr<IDxcCompiler3> compiler;
        private static ComPtr<IDxcUtils> utils;
        private static ComPtr<IDxcIncludeHandler> includeHandler;

        private static void Initialize()
        {
            if (compiler.Handle is not null) return;

            Guid compilerClass = new("73e22d93-e6ce-47f3-b5bf-f0664f39c1b0");
            Guid utilsClass = new("6245d6af-66e0-48fd-80b4-4d271796748c");
            Guid compilerId = new("228b4687-5a6a-4730-900c-9702b2203f54"), utilsId = new("4605c4cb-2019-492a-ada4-65f20bb7d67f");
            void* instance;
            DXC.CreateInstance(&compilerClass, &compilerId, &instance).ThrowIf();
            compiler = (IDxcCompiler3*)instance;
            DXC.CreateInstance(&utilsClass, &utilsId, &instance).ThrowIf();
            utils = (IDxcUtils*)instance;
            IDxcIncludeHandler* handler;
            utils.CreateDefaultIncludeHandler(&handler).ThrowIf();
            includeHandler = handler;
        }

        public static CompiledShader? GetShaderOrCompileFile(string entryPoint, string path, ShaderStage stage, ShaderMacro[] macros, bool bypassCache = false)
        {
            byte[] data = FileSystem.ReadAllBytes(Paths.CurrentShaderPath + path);
            uint hash = CRC32.Crc32(data);
            Shader* pShader = null;
            if (!bypassCache && ShaderCache.GetShader(path, SourceLanguage.HLSL, hash, macros, &pShader, out _))
            {
                CompiledShader cached = new() { SpirV = pShader->ToArray(), Stage = stage, EntryPoint = entryPoint };
                Free(pShader);
                Reflect(cached);
                return cached;
            }

            CompiledShader? shader = Compile(path, entryPoint, stage, macros);
            if (shader is null) return null;

            InputElementDescription[] inputElements = ToInputElements(shader.Inputs);
            pShader = Shader.CreateFrom(shader.SpirV);
            ShaderCache.CacheShader(path, SourceLanguage.HLSL, hash, macros, inputElements, pShader);
            Free(pShader);
            return shader;
        }

        public static CompiledShader? Compile(string path, string entryPoint, ShaderStage stage, ShaderMacro[] macros)
        {
            Initialize();

            string fullPath = Path.GetFullPath(Paths.CurrentShaderPath + path);
            byte[] source = FileSystem.ReadAllBytes(Paths.CurrentShaderPath + path);

            string profile = stage switch
            {
                ShaderStage.Vertex => "vs_6_0",
                ShaderStage.Hull => "hs_6_0",
                ShaderStage.Domain => "ds_6_0",
                ShaderStage.Geometry => "gs_6_0",
                ShaderStage.Pixel => "ps_6_0",
                _ => "cs_6_0",
            };

            // D3D has separate register spaces per stage and per resource class, Vulkan has one.
            int shift = (int)stage * 256;
            List<string> args =
            [
                fullPath,
                "-E", entryPoint,
                "-T", profile,
                "-HV", "2018",
                "-I", Path.GetFullPath(Paths.CurrentShaderPath),
                "-spirv",
                "-fspv-target-env=vulkan1.3",
                "-fvk-use-dx-layout",
                "-fspv-preserve-interface",
                "-fspv-use-unknown-image-format",
                "-fvk-auto-shift-bindings",
                "-fvk-b-shift", $"{shift}", "0",
                "-fvk-t-shift", $"{shift + 64}", "0",
                "-fvk-s-shift", $"{shift + 128}", "0",
                "-fvk-u-shift", $"{shift + 192}", "0",
                "-O3",
            ];
            if (stage == ShaderStage.Pixel) args.Add("-fvk-use-dx-position-w");
            foreach (var macro in macros)
            {
                args.Add("-D");
                args.Add($"{macro.Name}={macro.Definition}");
            }

            char** pArgs = stackalloc char*[args.Count];
            int argsLength = 0;
            for (int i = 0; i < args.Count; i++)
            {
                argsLength += args[i].Length + 1;
            }
            char* argsBuffer = AllocT<char>(argsLength);
            char* arg = argsBuffer;
            for (int i = 0; i < args.Count; i++)
            {
                args[i].CopyTo(new Span<char>(arg, args[i].Length));
                arg[args[i].Length] = '\0';
                pArgs[i] = arg;
                arg += args[i].Length + 1;
            }

            ComPtr<IDxcResult> result = default;
            fixed (byte* pSource = source)
            {
                Hexa.NET.DXC.Buffer buffer = new() { Ptr = pSource, Size = (nuint)source.Length, Encoding = 65001 };
                Guid resultId = new("58346cda-dde7-4497-9461-6f87af5e0659");
                void* compiled;
                compiler.Compile(&buffer, pArgs, (uint)args.Count, includeHandler, &resultId, &compiled).ThrowIf();
                result = (IDxcResult*)compiled;
            }
            Free(argsBuffer);

            HResult status;
            result.GetStatus(&status);

            IDxcBlobEncoding* errors;
            result.GetErrorBuffer(&errors);
            if (errors is not null)
            {
                if (errors->GetBufferSize() > 0)
                {
                    string message = System.Text.Encoding.UTF8.GetString((byte*)errors->GetBufferPointer(), (int)errors->GetBufferSize()).TrimEnd('\0');
                    ImGuiConsole.Log(message);
                    System.Diagnostics.Trace.WriteLine($"{path}: {message}");
                }
                errors->Release();
            }

            if (!status.IsSuccess)
            {
                result.Release();
                return null;
            }

            IDxcBlob* blob;
            result.GetResult(&blob).ThrowIf();
            CompiledShader shader = new()
            {
                SpirV = new ReadOnlySpan<byte>(blob->GetBufferPointer(), (int)blob->GetBufferSize()).ToArray(),
                Stage = stage,
                EntryPoint = entryPoint,
            };
            blob->Release();
            result.Release();

            Reflect(shader);
            return shader;
        }

        private static void Reflect(CompiledShader shader)
        {
            fixed (byte* pCode = shader.SpirV)
            {
                SpvReflectShaderModule module;
                if (SPIRVReflect.CreateShaderModule((nuint)shader.SpirV.Length, pCode, &module) != SpvReflectResult.Success)
                {
                    throw new InvalidOperationException("SPIR-V reflection failed.");
                }

                uint count = 0;
                SPIRVReflect.EnumerateDescriptorBindings(&module, &count, null);
                var bindings = stackalloc SpvReflectDescriptorBinding*[(int)count];
                SPIRVReflect.EnumerateDescriptorBindings(&module, &count, bindings);
                for (int i = 0; i < count; i++)
                {
                    var binding = bindings[i];
                    var type = (VkDescriptorType)(int)binding->DescriptorType;
                    bool arrayed = binding->Image.Arrayed != 0;
                    VkImageViewType viewType = (int)binding->Image.Dim switch
                    {
                        0 => arrayed ? VkImageViewType.Type1DArray : VkImageViewType.Type1D,
                        2 => VkImageViewType.Type3D,
                        3 => arrayed ? VkImageViewType.CubeArray : VkImageViewType.Cube,
                        _ => arrayed ? VkImageViewType.Type2DArray : VkImageViewType.Type2D,
                    };
                    string name = Marshal.PtrToStringUTF8((nint)binding->Name) ?? string.Empty;
                    shader.Bindings.Add(new(name, binding->Binding, type, shader.VkStage, viewType, binding->Block.PaddedSize));
                }

                if (shader.Stage == ShaderStage.Vertex)
                {
                    count = 0;
                    SPIRVReflect.EnumerateInputVariables(&module, &count, null);
                    var inputs = stackalloc SpvReflectInterfaceVariable*[(int)count];
                    SPIRVReflect.EnumerateInputVariables(&module, &count, inputs);
                    for (int i = 0; i < count; i++)
                    {
                        var input = inputs[i];
                        string name = Marshal.PtrToStringUTF8((nint)input->Name) ?? string.Empty;
                        if (!name.StartsWith("in.var.")) continue; // builtins

                        var (semantic, index) = SplitSemantic(name["in.var.".Length..]);
                        shader.Inputs.Add(new(semantic, index, input->Location, (Format)(int)input->Format));
                    }
                    shader.Inputs.Sort((a, b) => a.Location.CompareTo(b.Location));
                }

                SPIRVReflect.DestroyShaderModule(&module);
            }
        }

        public static (string Semantic, int Index) SplitSemantic(string name)
        {
            int end = name.Length;
            while (end > 0 && char.IsAsciiDigit(name[end - 1])) end--;
            return (name[..end].ToUpperInvariant(), end == name.Length ? 0 : int.Parse(name[end..]));
        }

        /// <summary>The vertex layout a shader declares, one element per input.</summary>
        internal static InputElementDescription[] ToInputElements(List<ShaderInput> inputs)
        {
            var elements = new InputElementDescription[inputs.Count];
            for (int i = 0; i < inputs.Count; i++)
            {
                var input = inputs[i];
                elements[i] = new(input.Semantic, input.SemanticIndex, input.Format, 0, -1, InputClassification.PerVertexData, 0);
            }
            return elements;
        }
    }
}
