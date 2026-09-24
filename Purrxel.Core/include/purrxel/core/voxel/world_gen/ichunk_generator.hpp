#pragma once

#include "purrxel/core/point3.hpp"
#include "purrxel/core/voxel/chunk_segment.hpp"

namespace Purrxel::Core::Voxel::WorldGen
{
    class IChunkGenerator
    {
    public:
        virtual ~IChunkGenerator() = default;

        virtual void GenerateBatch(Chunk* (&chunks)[ChunkSegment::CHUNK_SEGMENT_SIZE], World* world, Point3 position) = 0;

        virtual void Dispose() = 0;
    };
}
