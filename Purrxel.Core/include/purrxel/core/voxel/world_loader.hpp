#pragma once

#include "purrxel/core/debugging/world_loader_profiler.hpp"
#include "purrxel/core/point2.hpp"
#include "purrxel/core/point3.hpp"
#include "purrxel/core/settings.hpp"
#include "purrxel/core/threading/blocking_list.hpp"
#include "purrxel/core/voxel/blocking_dictionary.hpp"
#include "purrxel/core/voxel/chunk.hpp"
#include "purrxel/core/voxel/chunk_segment.hpp"
#include "purrxel/core/voxel/render_region.hpp"
#include "purrxel/core/voxel/serialization/voxel_region_file_manager.hpp"
#include "purrxel/core/voxel/world.hpp"
#include "purrxel/pch/std.hpp"
#include "purrxel/utils/concurrent_queue.hpp"
#include "purrxel/utils/dense_map.hpp"
#include "purrxel/utils/dense_set.hpp"
#include "purrxel/utils/semaphore.hpp"

namespace Purrxel::Core::Voxel
{
    class WorldLoader
    {
    public:
        struct Worker
        {
            int32_t Id = 0;
            std::thread Thread;
            semaphore Handle{1, 0};
        };

        enum class Direction
        {
            None,
            Left,
            Right
        };

        static Debugging::WorldLoaderProfiler Profiler;

        Voxel::World* World = nullptr;

        bool DoNotSave = false;

        int32_t RenderRegionSize = Config::Default.RenderRegionSize;

        WorldLoader(Voxel::World* world, int32_t threads = 16, int32_t ioThreads = 4);

        BlockingDictionary<Point2, ChunkSegment>& LoadedChunkSegments() noexcept { return loadedInternal; }

        Threading::BlockingList<RenderRegion*>& LoadedRenderRegions() noexcept { return renderRegions; }

        bool Idle() const noexcept { return idle == 0; }

        bool IOIdle() const noexcept { return ioIdle == 0; }

        int32_t UpdateQueueCount() const { return static_cast<int32_t>(updateQueue.size_approx()); }

        int32_t UploadQueueCount() const { return static_cast<int32_t>(uploadQueue.size_approx()); }

        int32_t GenerationQueueCount() const { return static_cast<int32_t>(generationQueue.size_approx()); }

        int32_t LoadQueueCount() const { return static_cast<int32_t>(loadQueue.size_approx()); }

        int32_t UnloadIOQueueCount() const { return static_cast<int32_t>(unloadIOQueue.size_approx()); }

        int32_t LoadIOQueueCount() const { return static_cast<int32_t>(loadIOQueue.size_approx()); }

        int32_t SaveIOQueueCount() const { return static_cast<int32_t>(saveIOQueue.size_approx()); }

        int32_t RenderRegionCount() { return renderRegions.Count(); }

        int32_t ChunkSegmentCount() { return loadedInternal.Count(); }

        int32_t RenderDistance() const noexcept { return renderDistance; }

        void RegenerateCache();

        void Reset();

        /// <summary>
        /// Called by main thread.
        /// </summary>
        void Dispatch(Point3 pos);

        /// <summary>
        /// Called by main thread.
        /// </summary>
        void Dispatch(Chunk* chunk, bool save);

        bool BeginUpload();

        RenderRegion* NextUpload();

        void EndUpload();

        void Dispose();

    private:
        static std::vector<Point2> GetIndices(Point3 center, int32_t radius);

        static int32_t RegionFloor(int32_t value, int32_t size);

        void SignalWorkers();

        void SignalIOWorkers();

        RenderRegion* FindRenderRegion(Point2 pos);

        RenderRegion* FindRenderRegionUnsafe(Point2 pos);

        void DispatchInitial(Point3 pos);

        void LoadIORegion(ChunkSegment segment);

        void GenerateRegionBatch(int32_t batchSize, ChunkSegment* batch);

        void LoadRegionBatch(int32_t batchSize, ChunkSegment* batch, RenderRegion** renderRegionBatch);

        void UpdateRegionBatch(int32_t batchSize, ChunkSegment* batch, RenderRegion** renderRegionBatch);

        void UnloadIORegion(ChunkSegment segment);

        void LoadVoid(int32_t id);

        void IOVoid(int32_t id);

        void RegenerateNeighbours(ChunkSegment segment);

        bool UpdateQueueContains(ChunkSegment segment);

        void EnqueueUpdate(ChunkSegment segment);

        int32_t TryDequeueUpdateRange(ChunkSegment* values, int32_t length);

        Serialization::VoxelRegionFileManager regionManager;
        std::vector<Point2> indicesRenderCache;
        Purrxel::dense_set<Point2> indicesSimulationCache;

        Purrxel::dense_set<Point2> loadedRegionIds;

        Purrxel::ConcurrentQueue<Point3> loadIOQueue;

        Purrxel::ConcurrentQueue<ChunkSegment> generationQueue;

        Purrxel::ConcurrentQueue<ChunkSegment> loadQueue;

        // Contains chunks that are marked as dirty from an block update.
        Purrxel::ConcurrentQueue<ChunkSegment> updateQueue;
        Purrxel::dense_set<ChunkSegment> updateQueuePending;
        fmutex updateQueuePendingLock;

        // Contains chunks that needed to upload data to the gpu.
        Purrxel::ConcurrentQueue<RenderRegion*> uploadQueue;
        fmutex uploadLock;
        int64_t uploadStart = 0;
        double uploadTimeBudgetMs = 0;
        bool uploadDequeued = false;

        // Contains chunks that will be unloaded from the gpu and will be send to unloadQueue.
        Purrxel::ConcurrentQueue<ChunkSegment> unloadIOQueue;

        Purrxel::ConcurrentQueue<ChunkSegment> saveIOQueue;

        // Contains chunks that are marked as loaded internal to prevent loading chunks multiple times.
        BlockingDictionary<Point2, ChunkSegment> loadedInternal;

        Purrxel::dense_map<Point2, RenderRegion*> pointToRenderRegions;
        Threading::BlockingList<RenderRegion*> renderRegions;
        std::vector<std::unique_ptr<RenderRegion>> ownedRenderRegions;

        std::vector<std::unique_ptr<Worker>> workers;
        std::vector<std::unique_ptr<Worker>> ioWorkers;
        std::atomic<bool> running{true};
        std::atomic<int32_t> idle{0};
        std::atomic<int32_t> ioIdle{0};

        semaphore renderRegionSemaphore{1};

        int32_t renderDistance = Config::Default.ChunkRenderDistance;

        Point3 lastPos;

        bool first = true;

        Purrxel::dense_set<Point2> loadedChunksIndices;
        Purrxel::dense_set<Point2> unloadChunksIndices;
    };
}
