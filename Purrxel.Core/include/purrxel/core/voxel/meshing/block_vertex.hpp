#pragma once

#include "purrxel/core/voxel/meshing/chunk_vertex_buffer.hpp"
#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    struct BlockVertex
    {
        static inline int32_t IndexToTextureShifted[14] =
        {
            0, 0 << 18, 1 << 18, 2 << 18, 3 << 18, 4 << 18, 5 << 18, 6 << 18, 7 << 18, 8 << 18, 9 << 18, 10 << 18, 11 << 18, 12 << 18
        };

        static void AppendQuadX(ChunkVertexBuffer* buffer, int32_t x, int32_t yL, int32_t yR, int32_t kL, int32_t kR, int32_t normal, int32_t light, uint32_t tint)
        {
            int32_t shared = x | light | normal;

            VoxelVertex* ptr = buffer->Increase(6);

            VoxelVertex v0(yL | kL | shared, tint);
            VoxelVertex v1(yR | kL | shared, tint);
            VoxelVertex v2(yR | kR | shared, tint);
            VoxelVertex v3(yL | kR | shared, tint);

            *ptr++ = v0;
            *ptr++ = v1;
            *ptr++ = v2;
            *ptr++ = v3;
            *ptr++ = v0;
            *ptr = v2;
        }

        static void AppendQuadY(ChunkVertexBuffer* buffer, int32_t xL, int32_t xR, int32_t y, int32_t zL, int32_t zR, int32_t normal, int32_t light, uint32_t tint)
        {
            int32_t shared = y | light | normal;

            VoxelVertex* ptr = buffer->Increase(6);

            VoxelVertex v0(xL | zL | shared, tint);
            VoxelVertex v1(xL | zR | shared, tint);
            VoxelVertex v2(xR | zR | shared, tint);
            VoxelVertex v3(xR | zL | shared, tint);

            *ptr++ = v0;
            *ptr++ = v1;
            *ptr++ = v2;
            *ptr++ = v3;
            *ptr++ = v0;
            *ptr = v2;
        }

        static void AppendQuadZ(ChunkVertexBuffer* buffer, int32_t xL, int32_t xR, int32_t yL, int32_t yR, int32_t z, int32_t normal, int32_t light, uint32_t tint)
        {
            int32_t shared = z | light | normal;

            VoxelVertex* ptr = buffer->Increase(6);

            VoxelVertex v0(xR | yL | shared, tint);
            VoxelVertex v1(xR | yR | shared, tint);
            VoxelVertex v2(xL | yR | shared, tint);
            VoxelVertex v3(xL | yL | shared, tint);

            *ptr++ = v0;
            *ptr++ = v1;
            *ptr++ = v2;
            *ptr++ = v3;
            *ptr++ = v0;
            *ptr = v2;
        }
    };
}
