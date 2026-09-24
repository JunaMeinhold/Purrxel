#pragma once

#include "purrxel/core/point3.hpp"
#include "purrxel/core/voxel/meshing/chunk_vertex_buffer.hpp"
#include "purrxel/core/voxel/voxel_vertex.hpp"
#include "purrxel/pch/std.hpp"
#include "purrxel/utils/fmutex.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    struct RegionVertexBuffer
    {
        int32_t Count() const noexcept { return count; }

        int32_t VertexCount() const noexcept { return vertexCount; }

        void Map(VoxelVertex* destination, int32_t capacity);

        void Unmap();

        bool BufferData(const ChunkVertexBuffer& vertexBuffer, Point3 offset);

        void Dispose();

    private:
        bool AppendRange(const VoxelVertex* values, int32_t count, uint32_t chunkPosition);

        VoxelVertex* mapped = nullptr;
        int32_t capacity = 0;
        int32_t count = 0;
        int32_t vertexCount = 0;
        bool dirty = false;
        fmutex _lock;
    };
}
