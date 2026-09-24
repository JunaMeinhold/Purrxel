#pragma once

#include "purrxel/core/allocator.h"
#include "purrxel/core/voxel/voxel_vertex.hpp"
#include "purrxel/pch/std.hpp"
#include "purrxel/utils/semaphore.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    struct ChunkVertexBuffer
    {
        static constexpr int32_t DefaultCapacity = 4096;

        VoxelVertex* Data = nullptr;

        int32_t Capacity() const noexcept { return capacity; }

        void Capacity(int32_t value)
        {
            if (Data == nullptr)
            {
                Data = Purrxel_Alloc<VoxelVertex>(value);
                capacity = value;
                return;
            }

            Data = static_cast<VoxelVertex*>(Purrxel_ReAlloc(Data, sizeof(VoxelVertex) * value));
            capacity = value;
            count = capacity < count ? capacity : count;
        }

        int32_t Count() const noexcept { return count; }

        void Lock() { bufferSemaphore.acquire(); }

        void ReleaseLock() { bufferSemaphore.release(); }

        void EnsureCapacity(int32_t capacity)
        {
            if (this->capacity < capacity)
            {
                Grow(capacity);
            }
        }

        void Reset(int32_t length)
        {
            EnsureCapacity(length);
            count = 0;
        }

        VoxelVertex* Increase(int32_t count)
        {
            if (count <= 0) return nullptr;

            int32_t oldCount = this->count;
            int32_t newSize = oldCount + count;

            if (newSize > capacity)
            {
                int32_t newCapacity = std::max(capacity * 2, newSize);
                VoxelVertex* tmp = Purrxel_Alloc<VoxelVertex>(newCapacity);
                std::memcpy(tmp, Data, sizeof(VoxelVertex) * oldCount);
                Purrxel_Free(Data);
                Data = tmp;
                capacity = newCapacity;
            }

            VoxelVertex* ptr = Data + oldCount;
            this->count = newSize;

            return ptr;
        }

        void Dispose()
        {
            Lock();
            if (Data != nullptr)
            {
                Purrxel_Free(Data);
                Data = nullptr;
                capacity = 0;
                count = 0;
            }
            ReleaseLock();
        }

    private:
        int32_t count = 0;
        int32_t capacity = 0;
        semaphore bufferSemaphore{1, 1};

        void Grow(int32_t capacity)
        {
            int32_t newcapacity = count == 0 ? DefaultCapacity : 2 * count;

            if (newcapacity < capacity)
            {
                newcapacity = capacity;
            }

            Capacity(newcapacity);
        }
    };
}
