#pragma once

#include "purrxel/core/point3.hpp"
#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel
{
    struct VoxelVertex
    {
        uint32_t ChunkPosition = 0;
        int32_t Data = 0;
        uint32_t Color = 0;

        VoxelVertex() = default;

        VoxelVertex(int32_t data, uint32_t color = UINT32_MAX) : Data(data), Color(color) {}

        /// <summary>
        /// Packs the chunk position within the render region.
        /// Packs chunk coordinates into a 32-bit value using 8 bits per axis.
        /// </summary>
        /// <remarks>
        /// Current usage: Chunks are 0-15 per axis (requires only 4 bits each).
        /// Format uses 8 bits per axis for future flexibility.
        ///
        /// Bit layout:
        ///   bits 0-7:   X coordinate (currently 0-15, supports up to 255)
        ///   bits 8-15:  Y coordinate (currently 0-15, supports up to 255)
        ///   bits 16-23: Z coordinate (currently 0-15, supports up to 255)
        ///   bits 24-31: Reserved (currently unused)
        /// </remarks>
        static uint32_t PackChunkPosition(const Point3& point)
        {
            uint8_t x = static_cast<uint8_t>(point.X & 0xFF);
            uint8_t y = static_cast<uint8_t>(point.Y & 0xFF);
            uint8_t z = static_cast<uint8_t>(point.Z & 0xFF);
            return static_cast<uint32_t>(x | (y << 8) | (z << 16));
        }
    };
}
