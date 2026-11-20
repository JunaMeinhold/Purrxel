#pragma once

#include "purrxel/core/point2.hpp"
#include "purrxel/core/point3.hpp"
#include "purrxel/core/vector3.hpp"
#include "purrxel/core/voxel/block.hpp"
#include "purrxel/core/voxel/chunk.hpp"
#include "purrxel/core/voxel/chunk_array.hpp"
#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Threading
{
    template <typename T>
    class BlockingList;
}

namespace Purrxel::Core::Voxel
{
    struct ChunkSegment;
    struct RenderRegion;
    class WorldLoader;

    template <typename TKey, typename TValue>
    class BlockingDictionary;

    namespace WorldGen
    {
        class IChunkGenerator;
    }

    class World
    {
    public:
        static constexpr uint8_t SHIFT = 5;
        static constexpr int32_t MASK = 0x1f;
        static constexpr int32_t CHUNK_AMOUNT_X = INT32_MAX;
        static constexpr int32_t CHUNK_AMOUNT_Y = 16;
        static constexpr int32_t CHUNK_AMOUNT_Z = INT32_MAX;
        static constexpr int32_t CHUNK_AMOUNT_X_MIN = INT32_MIN;
        static constexpr int32_t CHUNK_AMOUNT_Y_MIN = 0;
        static constexpr int32_t CHUNK_AMOUNT_Z_MIN = INT32_MIN;

        ChunkArray* Chunks = nullptr;

        WorldGen::IChunkGenerator* Generator = nullptr;

        Voxel::WorldLoader* WorldLoader = nullptr;

        World(const std::string& path, int32_t dimId = 0);

        const std::string& Path() const noexcept { return path; }

        int32_t DimId() const noexcept { return dimId; }

        static int32_t Mod(int32_t x) { return x & 15; }

        bool IsNoBlock(Point3 pos);

        void Set(Chunk* chunk, Point3 pos);

        Chunk* Get(Point3 pos);

        void Set(ChunkSegment region);

        ChunkSegment GetSegment(Point3 pos);

        ChunkSegment GetSegment(Point2 pos);

        BlockingDictionary<Point2, ChunkSegment>& LoadedChunkSegments();

        Threading::BlockingList<RenderRegion*>& LoadedRenderRegions();

        void SetBlock(Point3 point, Block block);

        Block GetBlock(Point3 point);

        static bool InWorldLimits(Point3 pos);

        void UpdateChunk(Point3 pos, bool save);

        void LoadFromDisk(Vector3 pos);

        void Awake();

        void Destroy();

    private:
        std::string path;
        int32_t dimId;
    };
}
