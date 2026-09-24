#include "purrxel/core/voxel/render_region.hpp"

#include "purrxel/core/vector3.hpp"

namespace Purrxel::Core::Voxel
{
    int32_t RenderRegion::RegionCount()
    {
        std::lock_guard<fmutex> lock(chunkSegmentsLock);
        return static_cast<int32_t>(ChunkSegments.size());
    }

    void RenderRegion::AddRegion(ChunkSegment region)
    {
        std::lock_guard<fmutex> lock(_lock);
        ChunkSegments.push_back(region);
        IsDirty++;
    }

    void RenderRegion::RemoveRegion(ChunkSegment region)
    {
        std::lock_guard<fmutex> lock(_lock);
        auto it = std::find(ChunkSegments.begin(), ChunkSegments.end(), region);
        if (it != ChunkSegments.end())
        {
            ChunkSegments.erase(it);
        }
        IsDirty++;
    }

    bool RenderRegion::ContainsRegion(ChunkSegment region)
    {
        std::lock_guard<fmutex> lock(_lock);
        return std::find(ChunkSegments.begin(), ChunkSegments.end(), region) != ChunkSegments.end();
    }

    bool RenderRegion::ContainsRegionPos(Vector2 point) const
    {
        Vector2 max = Offset + Size;
        if (Offset.X <= point.X && max.X > point.X &&
            Offset.Y <= point.Y && max.Y > point.Y)
            return true;

        return false;
    }

    bool RenderRegion::SetDirty()
    {
        std::lock_guard<fmutex> lock(_lock);
        IsDirty++;
        return true;
    }

    bool RenderRegion::BeginUpdate(int32_t& opaqueVertexCount, int32_t& transparentVertexCount)
    {
        _lock.lock();

        int32_t value = IsDirty;
        if (value == 0)
        {
            _lock.unlock();
            return false;
        }
        IsDirty = 0;

        int32_t vertsOpaque = 0;
        int32_t vertsTransparent = 0;

        for (size_t i = 0; i < ChunkSegments.size(); i++)
        {
            ChunkSegment region = ChunkSegments[i];
            for (int32_t j = 0; j < ChunkSegment::CHUNK_SEGMENT_SIZE; j++)
            {
                Chunk* chunk = region.Chunks[j];
                chunk->OpaqueVertexBuffer.Lock();
                chunk->TransparentVertexBuffer.Lock();
                vertsOpaque += chunk->OpaqueVertexBuffer.Count();
                vertsTransparent += chunk->TransparentVertexBuffer.Count();
            }
        }

        opaqueVertexCount = vertsOpaque;
        transparentVertexCount = vertsTransparent;
        return true;
    }

    void RenderRegion::EndUpdate(VoxelVertex* opaque, int32_t opaqueCapacity, VoxelVertex* transparent, int32_t transparentCapacity)
    {
        opaqueVertexBuffer.Map(opaque, opaqueCapacity);
        transparentVertexBuffer.Map(transparent, transparentCapacity);

        Point3 min(Offset.X, 0, Offset.Y);
        Point2 max = Offset + Size;
        BoundingBox = Core::BoundingBox(Vector3(static_cast<float>(Offset.X), 0.0f, static_cast<float>(Offset.Y)) * Chunk::CHUNK_SIZE, Vector3(static_cast<float>(max.X), static_cast<float>(World::CHUNK_AMOUNT_Y), static_cast<float>(max.Y)) * Chunk::CHUNK_SIZE);

        for (size_t i = 0; i < ChunkSegments.size(); i++)
        {
            ChunkSegment region = ChunkSegments[i];
            for (int32_t j = 0; j < ChunkSegment::CHUNK_SEGMENT_SIZE; j++)
            {
                Chunk* chunk = region.Chunks[j];
                opaqueVertexBuffer.BufferData(chunk->OpaqueVertexBuffer, chunk->Position - min);
                transparentVertexBuffer.BufferData(chunk->TransparentVertexBuffer, chunk->Position - min);
                chunk->OpaqueVertexBuffer.ReleaseLock();
                chunk->TransparentVertexBuffer.ReleaseLock();
            }
        }

        opaqueVertexBuffer.Unmap();
        transparentVertexBuffer.Unmap();

        _lock.unlock();
    }

    void RenderRegion::Release()
    {
        opaqueVertexBuffer.Dispose();
        transparentVertexBuffer.Dispose();
    }
}
