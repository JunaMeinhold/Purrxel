#pragma once

#include "purrxel/pch/std.hpp"
#include "purrxel/utils/fmutex.hpp"

namespace Purrxel::Core::Threading
{
    template <typename T>
    class BlockingList
    {
    public:
        fmutex SyncRoot;

        T Get(int32_t index)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            return _list.at(index);
        }

        void Set(int32_t index, const T& value)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            _list.at(index) = value;
        }

        int32_t Count()
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            return static_cast<int32_t>(_list.size());
        }

        void AddRange(const std::vector<T>& values)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            _list.insert(_list.end(), values.begin(), values.end());
        }

        void AddRange(T* values, int32_t offset, int32_t count)
        {
            if (count == 0) return;
            std::lock_guard<fmutex> lock(SyncRoot);
            for (int32_t i = offset; i < count; i++)
            {
                _list.push_back(values[i]);
            }
        }

        void Add(const T& item)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            _list.push_back(item);
        }

        void Clear()
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            _list.clear();
        }

        bool Contains(const T& item)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            return std::find(_list.begin(), _list.end(), item) != _list.end();
        }

        void CopyTo(T* array, int32_t arrayIndex)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            std::copy(_list.begin(), _list.end(), array + arrayIndex);
        }

        int32_t IndexOf(const T& item)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            auto it = std::find(_list.begin(), _list.end(), item);
            return it == _list.end() ? -1 : static_cast<int32_t>(it - _list.begin());
        }

        void Insert(int32_t index, const T& item)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            _list.insert(_list.begin() + index, item);
        }

        bool Remove(const T& item)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            auto it = std::find(_list.begin(), _list.end(), item);
            if (it == _list.end()) return false;
            _list.erase(it);
            return true;
        }

        void RemoveAt(int32_t index)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            _list.erase(_list.begin() + index);
        }

        template <typename TComparer>
        void Sort(const TComparer& comparer)
        {
            std::lock_guard<fmutex> lock(SyncRoot);
            std::sort(_list.begin(), _list.end(), [&](const T& a, const T& b) { return comparer.Compare(a, b) < 0; });
        }

        typename std::vector<T>::iterator begin() { return _list.begin(); }

        typename std::vector<T>::iterator end() { return _list.end(); }

    private:
        std::vector<T> _list;
    };
}
