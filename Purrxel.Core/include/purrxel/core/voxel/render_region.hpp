#pragma once

#include "purrxel/core/bounding_box.hpp"
#include "purrxel/core/point2.hpp"
#include "purrxel/core/point3.hpp"
#include "purrxel/core/vector2.hpp"
#include "purrxel/core/voxel/chunk_segment.hpp"
#include "purrxel/core/voxel/meshing/region_vertex_buffer.hpp"
#include "purrxel/pch/std.hpp"
#include "purrxel/utils/fmutex.hpp"

namespace Purrxel::Core::Voxel
{
    struct RenderRegion
    {
        Meshing::RegionVertexBuffer opaqueVertexBuffer;
        Meshing::RegionVertexBuffer transparentVertexBuffer;
        Point3 Position;
        Point2 Offset;
        Point2 Size;
        Core::BoundingBox BoundingBox;
        int32_t IsDirty = 0;

        RenderRegion(Point2 offset, Point2 size) : Position(offset.X, 0, offset.Y), Offset(offset), Size(size) {}

        Meshing::RegionVertexBuffer& OpaqueVertexBuffer() noexcept { return opaqueVertexBuffer; }

        Meshing::RegionVertexBuffer& TransparentVertexBuffer() noexcept { return transparentVertexBuffer; }

        int32_t RegionCount();

        void AddRegion(ChunkSegment region);

        void RemoveRegion(ChunkSegment region);

        bool ContainsRegion(ChunkSegment region);

        bool ContainsRegionPos(Vector2 point) const;

        bool SetDirty();

        bool BeginUpdate(int32_t& opaqueVertexCount, int32_t& transparentVertexCount);

        void EndUpdate(VoxelVertex* opaque, int32_t opaqueCapacity, VoxelVertex* transparent, int32_t transparentCapacity);

        void Release();

    private:
        fmutex _lock;
        fmutex chunkSegmentsLock;
        std::vector<ChunkSegment> ChunkSegments;
    };
}
