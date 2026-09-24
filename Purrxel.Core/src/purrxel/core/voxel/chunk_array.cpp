#include "purrxel/core/voxel/chunk_array.hpp"

namespace Purrxel::Core::Voxel
{
    int32_t ChunkArray::Count()
    {
        BeginRead();
        int32_t result = static_cast<int32_t>(chunks.size());
        EndRead();
        return result;
    }

    Chunk* ChunkArray::Get(Point3 pos)
    {
        BeginRead();
        Chunk* result = GetUnsafe(pos);
        EndRead();
        return result;
    }

    Chunk* ChunkArray::GetUnsafe(Point3 pos)
    {
        auto it = chunks.find(pos);
        if (it == chunks.end()) return nullptr;
        return it->second;
    }

    void ChunkArray::Set(Point3 pos, Chunk* value)
    {
        BeginWrite();
        SetUnsafe(pos, value);
        EndWrite();
    }

    void ChunkArray::SetUnsafe(Point3 pos, Chunk* value)
    {
        if (value == nullptr)
        {
            chunks.erase(pos);
        }
        else
        {
            chunks[pos] = value;
        }
    }

    void ChunkArray::Remove(Point3 pos)
    {
        BeginWrite();
        chunks.erase(pos);
        EndWrite();
    }

    void ChunkArray::Remove(Chunk* value)
    {
        BeginWrite();
        chunks.erase(value->Position);
        EndWrite();
    }

    void ChunkArray::Clear()
    {
        BeginWrite();
        chunks.clear();
        EndWrite();
    }
}
