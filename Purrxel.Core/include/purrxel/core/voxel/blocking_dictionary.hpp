#pragma once

#include "purrxel/core/point2.hpp"
#include "purrxel/core/voxel/chunk_segment.hpp"
#include "purrxel/pch/std.hpp"
#include "purrxel/utils/dense_map.hpp"
#include "purrxel/utils/fmutex.hpp"

namespace Purrxel::Core::Voxel
{
    template <typename TKey, typename TValue>
    class BlockingDictionary
    {
    public:
        using Map = Purrxel::dense_map<TKey, TValue>;

        TValue Get(const TKey& key)
        {
            std::lock_guard<fmutex> lock(_lock);
            return values.at(key);
        }

        void Set(const TKey& key, const TValue& value)
        {
            std::lock_guard<fmutex> lock(_lock);
            values[key] = value;
        }

        int32_t Count()
        {
            std::lock_guard<fmutex> lock(_lock);
            return static_cast<int32_t>(values.size());
        }

        fmutex& SyncRoot() noexcept { return _lock; }

        void Add(const TKey& key, const TValue& value)
        {
            std::lock_guard<fmutex> lock(_lock);
            AddUnsafe(key, value);
        }

        void Clear()
        {
            std::lock_guard<fmutex> lock(_lock);
            values.clear();
        }

        bool ContainsKey(const TKey& key)
        {
            std::lock_guard<fmutex> lock(_lock);
            return values.contains(key);
        }

        bool Remove(const TKey& key)
        {
            std::lock_guard<fmutex> lock(_lock);
            return values.erase(key) != values.end();
        }

        bool TryGetValue(const TKey& key, TValue& value)
        {
            std::lock_guard<fmutex> lock(_lock);
            auto it = values.find(key);
            if (it == values.end()) return false;
            value = it->second;
            return true;
        }

        void AddUnsafe(const TKey& key, const TValue& value)
        {
            if (values.contains(key)) throw std::invalid_argument("An item with the same key has already been added.");
            values[key] = value;
        }

        typename Map::iterator begin() { return values.begin(); }

        typename Map::iterator end() { return values.end(); }

    private:
        Map values;
        fmutex _lock;
    };

    inline void AddRange(BlockingDictionary<Point2, ChunkSegment>& values, ChunkSegment* batch, int32_t offset, int32_t count)
    {
        std::lock_guard<fmutex> lock(values.SyncRoot());
        for (int32_t i = offset; i < count; i++)
        {
            values.AddUnsafe(batch[i].Position, batch[i]);
        }
    }
}
