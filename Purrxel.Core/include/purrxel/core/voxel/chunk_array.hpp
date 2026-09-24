#pragma once

#include "purrxel/core/point3.hpp"
#include "purrxel/core/voxel/chunk.hpp"
#include "purrxel/pch/std.hpp"
#include "purrxel/utils/dense_map.hpp"
#include "purrxel/utils/fmutex.hpp"

namespace Purrxel::Core::Voxel
{
    class ChunkArray
    {
    public:
        struct LockGuard
        {
            explicit LockGuard(ChunkArray* chunkArray) : chunkArray(chunkArray) { chunkArray->BeginRead(); }

            LockGuard(const LockGuard&) = delete;
            LockGuard& operator=(const LockGuard&) = delete;

            ~LockGuard() { Dispose(); }

            void Dispose()
            {
                if (chunkArray == nullptr) return;
                chunkArray->EndRead();
                chunkArray = nullptr;
            }

        private:
            ChunkArray* chunkArray;
        };

        void BeginRead() { lock.lock_shared(); }

        LockGuard ReadLock() { return LockGuard(this); }

        void EndRead() { lock.unlock_shared(); }

        void BeginWrite() { lock.lock(); }

        void EndWrite() { lock.unlock(); }

        int32_t Count();

        Chunk* Get(Point3 pos);

        Chunk* GetUnsafe(Point3 pos);

        void Set(Point3 pos, Chunk* value);

        void SetUnsafe(Point3 pos, Chunk* value);

        void Remove(Point3 pos);

        void Remove(Chunk* value);

        void Clear();

    private:
        Purrxel::dense_map<Point3, Chunk*> chunks;
        shared_fmutex lock;
    };
}
