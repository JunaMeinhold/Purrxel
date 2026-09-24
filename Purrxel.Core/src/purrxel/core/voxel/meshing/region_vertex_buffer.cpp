#include "purrxel/core/voxel/meshing/region_vertex_buffer.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    void RegionVertexBuffer::Map(VoxelVertex* destination, int32_t capacity)
    {
        _lock.lock();

        count = 0;

        dirty = true;

        mapped = destination;
        this->capacity = capacity;
    }

    void RegionVertexBuffer::Unmap()
    {
        mapped = nullptr;
        vertexCount = count;
        dirty = false;
        _lock.unlock();
    }

    bool RegionVertexBuffer::AppendRange(const VoxelVertex* values, int32_t count, uint32_t chunkPosition)
    {
        int32_t newCount = this->count + count;
        if (newCount > capacity) return false;
        VoxelVertex* vertices = mapped;
        for (int32_t i = 0, j = this->count; i < count; i++, j++)
        {
            VoxelVertex v = values[i];
            v.ChunkPosition = chunkPosition;
            vertices[j] = v;
        }
        this->count = newCount;
        return true;
    }

    bool RegionVertexBuffer::BufferData(const ChunkVertexBuffer& vertexBuffer, Point3 offset)
    {
        if (vertexBuffer.Count() == 0 || vertexBuffer.Data == nullptr) return true;
        bool result = AppendRange(vertexBuffer.Data, vertexBuffer.Count(), VoxelVertex::PackChunkPosition(offset));
        dirty = true;
        return result;
    }

    void RegionVertexBuffer::Dispose()
    {
        std::lock_guard<fmutex> lock(_lock);
        count = 0;
    }
}
