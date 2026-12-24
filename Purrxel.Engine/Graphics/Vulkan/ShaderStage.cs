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

    public enum ShaderStage
    { Vertex, Hull, Domain, Geometry, Pixel, Compute }
}
