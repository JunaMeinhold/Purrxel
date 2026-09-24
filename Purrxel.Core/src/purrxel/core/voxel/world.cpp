#include "purrxel/core/voxel/world.hpp"

#include "purrxel/core/voxel/chunk_allocator.hpp"
#include "purrxel/core/voxel/chunk_segment.hpp"
#include "purrxel/core/voxel/dimension_manager.hpp"
#include "purrxel/core/voxel/extensions.hpp"


namespace Purrxel::Core::Voxel
{
    World::World(const std::string& path, int32_t dimId)
    {
        std::filesystem::create_directories(path);

        Chunks = new ChunkArray();
        this->path = std::filesystem::absolute(path).string();
        this->dimId = dimId;
        DimensionManager::AddWorld(this);
    }

    bool World::IsNoBlock(Point3 pos)
    {
        int32_t xglobal = pos.X >> 4;
        int32_t yglobal = pos.Y >> 4;
        int32_t zglobal = pos.Z >> 4;

        int32_t xlocal = pos.X & 15;
        int32_t ylocal = pos.Y & 15;
        int32_t zlocal = pos.Z & 15;

        if (xglobal < CHUNK_AMOUNT_X_MIN || xglobal >= CHUNK_AMOUNT_X ||
            yglobal < CHUNK_AMOUNT_Y_MIN || yglobal >= CHUNK_AMOUNT_Y ||
            zglobal < CHUNK_AMOUNT_Z_MIN || zglobal >= CHUNK_AMOUNT_Z)
        {
            return true;
        }

        if (xlocal < 0 || xlocal >= Chunk::CHUNK_SIZE ||
            ylocal < 0 || ylocal >= Chunk::CHUNK_SIZE ||
            zlocal < 0 || zlocal >= Chunk::CHUNK_SIZE)
        {
            return true;
        }

        Chunk* c = Chunks->Get(Point3(xglobal, yglobal, zglobal));

        if (c == nullptr || c->Data == nullptr)
        {
            return true;
        }

        return c->Data[MapToIndex(xlocal, ylocal, zlocal)].Type == Chunk::EMPTY;
    }

    void World::Set(Chunk* chunk, Point3 pos)
    {
        if (pos.X < CHUNK_AMOUNT_X_MIN || pos.X >= CHUNK_AMOUNT_X ||
            pos.Y < CHUNK_AMOUNT_Y_MIN || pos.Y >= CHUNK_AMOUNT_Y ||
            pos.Z < CHUNK_AMOUNT_Z_MIN || pos.Z >= CHUNK_AMOUNT_Z)
        {
            return;
        }

        Chunks->Set(pos, chunk);
    }

    Chunk* World::Get(Point3 pos)
    {
        if (pos.X < CHUNK_AMOUNT_X_MIN || pos.X >= CHUNK_AMOUNT_X ||
            pos.Y < CHUNK_AMOUNT_Y_MIN || pos.Y >= CHUNK_AMOUNT_Y ||
            pos.Z < CHUNK_AMOUNT_Z_MIN || pos.Z >= CHUNK_AMOUNT_Z)
        {
            return nullptr;
        }

        return Chunks->Get(pos);
    }

    void World::Set(ChunkSegment region)
    {
        if (region.Position.X < CHUNK_AMOUNT_X_MIN || region.Position.X >= CHUNK_AMOUNT_X ||
            region.Position.Y < CHUNK_AMOUNT_Y_MIN || region.Position.Y >= CHUNK_AMOUNT_Y)
        {
            return;
        }

        for (int32_t i = 0; i < ChunkSegment::CHUNK_SEGMENT_SIZE; i++)
        {
            Set(region.Chunks[i], Point3(region.Position.X, i, region.Position.Y));
        }
    }

    ChunkSegment World::GetSegment(Point3 pos)
    {
        if (pos.X < CHUNK_AMOUNT_X_MIN || pos.X >= CHUNK_AMOUNT_X ||
            pos.Y < CHUNK_AMOUNT_Y_MIN || pos.Y >= CHUNK_AMOUNT_Y ||
            pos.Z < CHUNK_AMOUNT_Z_MIN || pos.Z >= CHUNK_AMOUNT_Z)
        {
            return ChunkSegment();
        }

        return ChunkSegment::CreateFrom(this, pos);
    }

    ChunkSegment World::GetSegment(Point2 pos)
    {
        if (pos.X < CHUNK_AMOUNT_X_MIN || pos.X >= CHUNK_AMOUNT_X ||
            pos.Y < CHUNK_AMOUNT_Y_MIN || pos.Y >= CHUNK_AMOUNT_Z)
        {
            return ChunkSegment();
        }

        return ChunkSegment::CreateFrom(this, pos);
    }

    Block World::GetBlock(Point3 point)
    {
        int32_t xglobal = point.X >> 4;
        int32_t yglobal = point.Y >> 4;
        int32_t zglobal = point.Z >> 4;

        int32_t xlocal = point.X & 15;
        int32_t ylocal = point.Y & 15;
        int32_t zlocal = point.Z & 15;

        if (xglobal < CHUNK_AMOUNT_X_MIN || xglobal >= CHUNK_AMOUNT_X ||
            yglobal < CHUNK_AMOUNT_Y_MIN || yglobal >= CHUNK_AMOUNT_Y ||
            zglobal < CHUNK_AMOUNT_Z_MIN || zglobal >= CHUNK_AMOUNT_Z)
        {
            return Block();
        }

        Chunk* c = Chunks->Get(Point3(xglobal, yglobal, zglobal));

        if (c == nullptr) return AirBlock;

        return c->GetBlockInternal(xlocal, ylocal, zlocal);
    }

    bool World::InWorldLimits(Point3 pos)
    {
        if (pos.X < CHUNK_AMOUNT_X_MIN || pos.X >= CHUNK_AMOUNT_X ||
            pos.Y < CHUNK_AMOUNT_Y_MIN || pos.Y >= CHUNK_AMOUNT_Y ||
            pos.Z < CHUNK_AMOUNT_Z_MIN || pos.Z >= CHUNK_AMOUNT_Z)
        {
            return false;
        }

        return true;
    }

    void World::LoadFromDisk(Vector3 pos)
    {
        for (int32_t i = 0; i < CHUNK_AMOUNT_Y; i++)
        {
            Point3 position(static_cast<int32_t>(pos.X), i, static_cast<int32_t>(pos.Z));
            Chunk* chunk = ChunkAllocator::New(dimId, position);
            Set(chunk, position);
        }
    }
}
