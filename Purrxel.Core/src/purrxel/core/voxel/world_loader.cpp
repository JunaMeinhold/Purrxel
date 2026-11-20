#include "purrxel/core/voxel/world_loader.hpp"

#include "purrxel/core/stopwatch.hpp"
#include "purrxel/core/voxel/extensions.hpp"
#include "purrxel/core/voxel/spatial_sorter.hpp"
#include "purrxel/utils/fast_clock.hpp"

namespace Purrxel::Core::Voxel
{
    namespace
    {
        struct RegionFileGuard
        {
            Serialization::VoxelRegionFile* file;
            bool write;

            ~RegionFileGuard() { file->Close(write); }
        };
    }

    Debugging::WorldLoaderProfiler WorldLoader::Profiler;

    WorldLoader::WorldLoader(Voxel::World* world, int32_t threads, int32_t ioThreads)
    {
        FastClock::GetGlobal().Start();

        World = world;
        idle = threads;
        ioIdle = ioThreads;

        for (int32_t i = 0; i < threads; i++)
        {
            std::unique_ptr<Worker> worker = std::make_unique<Worker>();
            worker->Id = i;
            workers.push_back(std::move(worker));
        }

        for (int32_t i = 0; i < ioThreads; i++)
        {
            std::unique_ptr<Worker> worker = std::make_unique<Worker>();
            worker->Id = i;
            ioWorkers.push_back(std::move(worker));
        }

        for (int32_t i = 0; i < threads; i++)
        {
            workers[i]->Thread = std::thread(&WorldLoader::LoadVoid, this, i);
        }

        for (int32_t i = 0; i < ioThreads; i++)
        {
            ioWorkers[i]->Thread = std::thread(&WorldLoader::IOVoid, this, i);
        }

        RegenerateCache();
    }

    std::vector<Point2> WorldLoader::GetIndices(Point3 center, int32_t radius)
    {
        std::vector<Point2> result;
        for (int32_t x = -radius; x <= radius; x++)
        {
            for (int32_t z = -radius; z <= radius; z++)
            {
                result.push_back(Point2(x, z) + Point2(center.X, center.Z));
            }
        }
        return result;
    }

    void WorldLoader::SignalWorkers()
    {
        for (size_t i = 0; i < workers.size(); i++)
        {
            workers[i]->Handle.release();
        }
    }

    void WorldLoader::SignalIOWorkers()
    {
        for (size_t i = 0; i < ioWorkers.size(); i++)
        {
            ioWorkers[i]->Handle.release();
        }
    }

    void WorldLoader::RegenerateCache()
    {
        indicesRenderCache = GetIndices(Point3::Zero, Config::Default.ChunkRenderDistance);

        auto compare = [](Point2 a, Point2 b) -> int32_t
        {
            float da = Point2::Distance(Point2::Zero, a);
            float db = Point2::Distance(Point2::Zero, b);

            if (da < db)
            {
                return -1;
            }
            else if (db < da)
            {
                return 1;
            }

            return 0;
        };

        std::vector<Point2> simulation = GetIndices(Point3::Zero, Config::Default.ChunkSimulationDistance);
        std::stable_sort(simulation.begin(), simulation.end(), [](Point2 a, Point2 b) { return SpatialSorter::Default.Compare(a, b) < 0; });
        indicesSimulationCache.clear();
        for (const Point2& point : simulation)
        {
            indicesSimulationCache.insert(point);
        }
        std::sort(indicesRenderCache.begin(), indicesRenderCache.end(), [&](Point2 a, Point2 b) { return compare(a, b) < 0; });
    }

    int32_t WorldLoader::RegionFloor(int32_t value, int32_t size)
    {
        return (value >= 0)
            ? (value / size) * size  // Floor for positives
            : ((value - size + 1) / size) * size;  // Ceiling for negatives
    }

    RenderRegion* WorldLoader::FindRenderRegion(Point2 pos)
    {
        Point2 regionKey(RegionFloor(pos.X, RenderRegionSize), RegionFloor(pos.Y, RenderRegionSize));

        renderRegionSemaphore.acquire();

        auto it = pointToRenderRegions.find(regionKey);
        if (it != pointToRenderRegions.end())
        {
            RenderRegion* existing = it->second;
            renderRegionSemaphore.release();
            return existing;
        }

        ownedRenderRegions.push_back(std::make_unique<RenderRegion>(regionKey, Point2(RenderRegionSize)));
        RenderRegion* region = ownedRenderRegions.back().get();
        pointToRenderRegions.insert({regionKey, region});
        renderRegions.Add(region);

        renderRegionSemaphore.release();
        return region;
    }

    RenderRegion* WorldLoader::FindRenderRegionUnsafe(Point2 pos)
    {
        Point2 regionKey(RegionFloor(pos.X, RenderRegionSize), RegionFloor(pos.Y, RenderRegionSize));

        auto it = pointToRenderRegions.find(regionKey);
        if (it != pointToRenderRegions.end())
        {
            return it->second;
        }

        ownedRenderRegions.push_back(std::make_unique<RenderRegion>(regionKey, Point2(RenderRegionSize)));
        RenderRegion* region = ownedRenderRegions.back().get();
        pointToRenderRegions.insert({regionKey, region});
        renderRegions.Add(region);

        return region;
    }

    void WorldLoader::Reset()
    {
        first = true;
    }

    void WorldLoader::DispatchInitial(Point3 pos)
    {
        lastPos = pos;

        Profiler.Begin("Dispatch.Total");
        Profiler.Begin("Dispatch.Load");
        loadedChunksIndices.clear();

        for (size_t i = 0; i < indicesRenderCache.size(); i++)
        {
            Point2 vector = indicesRenderCache[i];
            Point2 vec(vector.X + pos.X, vector.Y + pos.Z);
            loadedChunksIndices.insert(vec);
            Point3 chunkVGlobal(vec.X, 0, vec.Y);

            if (!loadedRegionIds.insert(vec).second)
            {
                continue;
            }

            if (!Voxel::World::InWorldLimits(Point3(chunkVGlobal.X, 0, chunkVGlobal.Z)))
            {
                continue;
            }

            loadIOQueue.enqueue(chunkVGlobal);
        }

        Profiler.End("Dispatch.Load");

        Profiler.Begin("Dispatch.Unload");

        // Unload chunks
        {
            std::lock_guard<fmutex> lock(loadedInternal.SyncRoot());
            for (auto& segment : loadedInternal)
            {
                if (!loadedChunksIndices.contains(segment.first))
                {
                    unloadIOQueue.enqueue(segment.second);
                }
                loadedRegionIds.erase(segment.first);
            }
        }

        Profiler.End("Dispatch.Unload");

        SignalIOWorkers();

        Profiler.End("Dispatch.Total");
    }

    void WorldLoader::Dispatch(Point3 pos)
    {
        if (first)
        {
            first = false;
            DispatchInitial(pos);
            return;
        }
        Profiler.Begin("Dispatch.Total");
        Profiler.Begin("Dispatch.Load");
        loadedChunksIndices.clear();
        unloadChunksIndices.clear();

        Point3 delta = lastPos - pos;

        int32_t dX = delta.X;
        int32_t dY = delta.Z;
        int32_t xAbs = std::abs(dX);
        int32_t yAbs = std::abs(dY);
        if (dX != 0 || dY != 0)
        {
            int32_t dirX = dX > 0 ? -1 : 1;
            int32_t dirY = dY > 0 ? -1 : 1;

            for (int32_t x = 0; x < xAbs; x++)
            {
                int32_t unloadX = lastPos.X - dirX * (renderDistance + x);
                for (int32_t z = lastPos.Z - renderDistance; z <= lastPos.Z + renderDistance; z++)
                {
                    Point2 chunkToUnload(unloadX, z);
                    unloadChunksIndices.insert(chunkToUnload);
                }
            }

            for (int32_t y = 0; y < yAbs; y++)
            {
                int32_t unloadZ = lastPos.Z - dirY * (renderDistance + y);
                for (int32_t x = lastPos.X - renderDistance; x <= lastPos.X + renderDistance; x++)
                {
                    Point2 chunkToUnload(x, unloadZ);
                    unloadChunksIndices.insert(chunkToUnload);
                }
            }

            for (int32_t x = 0; x < xAbs; x++)
            {
                int32_t loadX = pos.X + dirX * (renderDistance - x);
                for (int32_t z = pos.Z - renderDistance; z <= pos.Z + renderDistance; z++)
                {
                    Point2 chunkToLoad(loadX, z);
                    if (Voxel::World::InWorldLimits(Point3(chunkToLoad.X, 0, chunkToLoad.Y)) && loadedChunksIndices.insert(chunkToLoad).second)
                    {
                        Point3 chunkVGlobal(chunkToLoad.X, 0, chunkToLoad.Y);
                        loadIOQueue.enqueue(chunkVGlobal);
                        loadedRegionIds.insert(chunkToLoad);
                    }
                }
            }

            for (int32_t y = 0; y < yAbs; y++)
            {
                int32_t loadZ = pos.Z + dirY * (renderDistance - y);
                for (int32_t x = pos.X - renderDistance; x <= pos.X + renderDistance; x++)
                {
                    Point2 chunkToLoad(x, loadZ);
                    if (Voxel::World::InWorldLimits(Point3(chunkToLoad.X, 0, chunkToLoad.Y)) && loadedChunksIndices.insert(chunkToLoad).second)
                    {
                        Point3 chunkVGlobal(chunkToLoad.X, 0, chunkToLoad.Y);
                        loadIOQueue.enqueue(chunkVGlobal);
                        loadedRegionIds.insert(chunkToLoad);
                    }
                }
            }
        }

        Profiler.End("Dispatch.Load");

        Profiler.Begin("Dispatch.Unload");

        // Unload chunks
        {
            std::lock_guard<fmutex> lock(loadedInternal.SyncRoot());

            for (auto& segment : loadedInternal)
            {
                if (unloadChunksIndices.contains(segment.first))
                {
                    unloadIOQueue.enqueue(segment.second);
                }
                loadedRegionIds.erase(segment.first);
            }
        }

        Profiler.End("Dispatch.Unload");

        SignalIOWorkers();

        Profiler.End("Dispatch.Total");

        lastPos = pos;
    }

    void WorldLoader::Dispatch(Chunk* chunk, bool save)
    {
        ChunkSegment segment = World->GetSegment(chunk->Position);
        if (UpdateQueueContains(segment))
        {
            return;
        }
        EnqueueUpdate(segment);
        if (save)
        {
            saveIOQueue.enqueue(segment);
            SignalIOWorkers();
        }
        SignalWorkers();
    }

    bool WorldLoader::BeginUpload()
    {
        if (uploadQueue.size_approx() == 0)
        {
            return false;
        }

        Profiler.Begin("Upload.Total");

        Profiler.Begin("Upload.Load");
        uploadStart = Stopwatch::GetTimestamp();
        uploadLock.lock();
        uploadTimeBudgetMs = uploadQueue.size_approx() > 100 ? 5.0 : 4.0;
        uploadDequeued = false;
        return true;
    }

    RenderRegion* WorldLoader::NextUpload()
    {
        if (uploadDequeued)
        {
            int64_t end = Stopwatch::GetTimestamp();
            double delta = ((end - uploadStart) / static_cast<double>(Stopwatch::Frequency)) * 1000;
            if (delta >= uploadTimeBudgetMs) return nullptr;
        }

        RenderRegion* region = nullptr;
        if (!uploadQueue.try_dequeue(region))
        {
            return nullptr;
        }

        uploadDequeued = true;
        return region;
    }

    void WorldLoader::EndUpload()
    {
        uploadLock.unlock();
        Profiler.End("Upload.Load");

        Profiler.End("Upload.Total");
    }

    void WorldLoader::LoadIORegion(ChunkSegment segment)
    {
        if (loadedInternal.ContainsKey(segment.Position))
        {
            return;
        }

        if (segment.IsEmpty() || !segment.InMemory())
        {
            Serialization::VoxelRegionFile* file = regionManager.AcquireRegionStream(MapToRegions(segment.Position), "world", false);
            if (file != nullptr)
            {
                RegionFileGuard guard{file, false};
                if (file->Exists(segment))
                {
                    file->ReadSegment(World, &segment);
                    loadQueue.enqueue(segment);
                }
                else
                {
                    generationQueue.enqueue(segment);
                }
            }
            else
            {
                generationQueue.enqueue(segment);
            }
        }
    }

    void WorldLoader::GenerateRegionBatch(int32_t batchSize, ChunkSegment* batch)
    {
        for (int32_t i = 0; i < batchSize; i++)
        {
            ChunkSegment& segment = batch[i];
            segment.Generate(World);
        }
        if (batchSize > 0)
        {
            saveIOQueue.enqueue_bulk(batch, batchSize);
            loadQueue.enqueue_bulk(batch, batchSize);
        }
    }

    void WorldLoader::LoadRegionBatch(int32_t batchSize, ChunkSegment* batch, RenderRegion** renderRegionBatch)
    {
        int32_t batchIndex = 0;
        for (int32_t i = 0; i < batchSize; i++)
        {
            ChunkSegment& segment = batch[i];
            if (!segment.InMemory())
            {
                continue;
            }

            segment.Update(true);
            batch[batchIndex++] = segment;
        }
        AddRange(loadedInternal, batch, 0, batchIndex);

        renderRegionSemaphore.acquire();
        for (int32_t i = 0; i < batchIndex; i++)
        {
            ChunkSegment segment = batch[i];
            RenderRegion* renderRegion = FindRenderRegionUnsafe(segment.Position);

            renderRegion->AddRegion(segment);
            renderRegionBatch[i] = renderRegion;
            renderRegion->SetDirty();
        }
        renderRegionSemaphore.release();

        if (batchIndex > 0)
        {
            uploadQueue.enqueue_bulk(renderRegionBatch, batchIndex);
        }
    }

    void WorldLoader::UpdateRegionBatch(int32_t batchSize, ChunkSegment* batch, RenderRegion** renderRegionBatch)
    {
        int32_t batchIndex = 0;
        for (int32_t i = 0; i < batchSize; i++)
        {
            ChunkSegment& segment = batch[i];
            if (!segment.InMemory())
            {
                continue;
            }

            segment.Update(true);
            RenderRegion* renderRegion = FindRenderRegion(segment.Position);
            renderRegion->SetDirty();
            renderRegionBatch[batchIndex++] = renderRegion;
        }
        if (batchIndex > 0)
        {
            uploadQueue.enqueue_bulk(renderRegionBatch, batchIndex);
        }
    }

    void WorldLoader::UnloadIORegion(ChunkSegment segment)
    {
        if (segment.IsEmpty())
        {
            return;
        }

        uploadLock.lock();
        RenderRegion* renderRegion = FindRenderRegion(segment.Position);
        renderRegion->RemoveRegion(segment);

        if (renderRegion->RegionCount() == 0)
        {
            renderRegions.Remove(renderRegion);
            pointToRenderRegions.erase(renderRegion->Offset);
            renderRegion->Release();
        }
        else
        {
            uploadQueue.enqueue(renderRegion);
        }

        segment.Unload();

        uploadLock.unlock();

        loadedInternal.Remove(segment.Position);
    }

    void WorldLoader::LoadVoid(int32_t id)
    {
        Worker* worker = workers[id].get();
        ChunkSegment segmentBatch[16];
        RenderRegion* renderRegionBatch[16];
        while (running)
        {
            {
                int32_t batchSize = TryDequeueUpdateRange(segmentBatch, 16);
                if (batchSize > 0)
                {
                    UpdateRegionBatch(batchSize, segmentBatch, renderRegionBatch);
                }
            }

            {
                int32_t batchSize = static_cast<int32_t>(generationQueue.try_dequeue_bulk(segmentBatch, 16));
                if (batchSize > 0)
                {
                    GenerateRegionBatch(batchSize, segmentBatch);
                    SignalIOWorkers();
                }
            }

            {
                int32_t batchSize = static_cast<int32_t>(loadQueue.try_dequeue_bulk(segmentBatch, 16));
                if (batchSize > 0)
                {
                    LoadRegionBatch(batchSize, segmentBatch, renderRegionBatch);
                }
            }

            if (running && updateQueue.size_approx() == 0 && generationQueue.size_approx() == 0 && loadQueue.size_approx() == 0)
            {
                idle.fetch_sub(1);
                worker->Handle.acquire();
                idle.fetch_add(1);
            }
        }
    }

    void WorldLoader::IOVoid(int32_t id)
    {
        Worker* worker = ioWorkers[id].get();
        while (running)
        {
            bool signal = false;

            {
                signal |= unloadIOQueue.size_approx() != 0;
                ChunkSegment segment;
                if (unloadIOQueue.try_dequeue(segment) && running)
                {
                    UnloadIORegion(segment);
                }
            }

            {
                ChunkSegment segment;
                if (saveIOQueue.try_dequeue(segment) && running)
                {
                    if (!DoNotSave)
                    {
                        Serialization::VoxelRegionFile* file = regionManager.AcquireRegionStream(MapToRegions(segment.Position), "world", true);
                        file->WriteSegment(&segment);
                        file->Close(true);
                    }
                }
            }

            {
                signal |= loadIOQueue.size_approx() != 0;
                Point3 chunkVGlobal;
                if (loadIOQueue.try_dequeue(chunkVGlobal) && running)
                {
                    ChunkSegment segment = World->GetSegment(chunkVGlobal);
                    LoadIORegion(segment);
                    RegenerateNeighbours(segment);
                }
            }

            if (signal)
            {
                SignalWorkers();
            }

            if (running && unloadIOQueue.size_approx() == 0 && saveIOQueue.size_approx() == 0 && loadIOQueue.size_approx() == 0)
            {
                ioIdle.fetch_sub(1);
                worker->Handle.acquire();
                ioIdle.fetch_add(1);
            }
        }
    }

    void WorldLoader::RegenerateNeighbours(ChunkSegment segment)
    {
        auto DispatchNeighbours = [&](Point2 point)
        {
            ChunkSegment n;
            if (loadedInternal.TryGetValue(point, n) && n.MissingNeighbours())
            {
                EnqueueUpdate(segment);
            }
        };

        DispatchNeighbours(segment.Position + Point2(1, 0));
        DispatchNeighbours(segment.Position + Point2(0, 1));
        DispatchNeighbours(segment.Position + Point2(-1, 0));
        DispatchNeighbours(segment.Position + Point2(0, -1));
    }

    bool WorldLoader::UpdateQueueContains(ChunkSegment segment)
    {
        std::lock_guard<fmutex> lock(updateQueuePendingLock);
        return updateQueuePending.contains(segment);
    }

    void WorldLoader::EnqueueUpdate(ChunkSegment segment)
    {
        {
            std::lock_guard<fmutex> lock(updateQueuePendingLock);
            updateQueuePending.insert(segment);
        }
        updateQueue.enqueue(segment);
    }

    int32_t WorldLoader::TryDequeueUpdateRange(ChunkSegment* values, int32_t length)
    {
        int32_t count = static_cast<int32_t>(updateQueue.try_dequeue_bulk(values, length));
        if (count > 0)
        {
            std::lock_guard<fmutex> lock(updateQueuePendingLock);
            for (int32_t i = 0; i < count; i++)
            {
                updateQueuePending.erase(values[i]);
            }
        }
        return count;
    }

    void WorldLoader::Dispose()
    {
        running = false;

        for (size_t i = 0; i < workers.size(); i++)
        {
            workers[i]->Handle.release();
            workers[i]->Thread.join();
        }

        for (size_t i = 0; i < ioWorkers.size(); i++)
        {
            ioWorkers[i]->Handle.release();
            ioWorkers[i]->Thread.join();
        }

        for (auto& segment : loadedInternal)
        {
            segment.second.Unload();
        }
        for (RenderRegion* region : renderRegions)
        {
            region->Release();
        }

        loadedInternal.Clear();
        renderRegions.Clear();
    }
}
