#include "purrxel/core/voxel/chunk_segment.hpp"

#include "purrxel/core/voxel/chunk_allocator.hpp"
#include "purrxel/core/voxel/extensions.hpp"
#include "purrxel/core/voxel/world_gen/ichunk_generator.hpp"
#include "purrxel/core/voxel/serialization/chunk_serializer.hpp"

namespace Purrxel::Core::Voxel
{
    bool ChunkSegment::MissingNeighbours() const noexcept
    {
        for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
        {
            if (Chunks[i]->MissingNeighbours()) return true;
        }
        return false;
    }

    void ChunkSegment::SetBlock(Point3 pos, Block block)
    {
        if (pos.Y < 0 || pos.Y > 255) return;
        int32_t index = pos.Y >> 4;
        int32_t height = pos.Y & 15;

        Chunk* chunk = Chunks[index];

        if (block.Type == 0 && !chunk->InMemory()) return;
        if (block.Type != 0 && !chunk->InMemory()) chunk->Allocate(true);

        int32_t heightAccess = MapToIndex(Point2(pos.X, pos.Z));
        if (block.Type == 0)
        {
            chunk->BlockCount--;
            if (chunk->MaxY[heightAccess] == height + 1)
            {
                uint8_t newMaxY = 0;
                for (int32_t y = height; y >= 0; y--)
                {
                    if (chunk->Data[MapToIndex(Point3(pos.X, y, pos.Z))].Type != 0)
                    {
                        newMaxY = static_cast<uint8_t>(y + 1);
                        break;
                    }
                }
                chunk->MaxY[heightAccess] = newMaxY;
            }

            if (chunk->MinY[heightAccess] == height)
            {
                uint8_t newMinY = 15;
                for (int32_t y = height; y <= 16; y++)
                {
                    if (chunk->Data[MapToIndex(Point3(pos.X, y, pos.Z))].Type != 0)
                    {
                        newMinY = static_cast<uint8_t>(y);
                        break;
                    }
                }
                chunk->MinY[heightAccess] = newMinY;
            }

            if (chunk->BlockCount == 0) { chunk->FreeMemory(); }
        }
        else
        {
            chunk->BlockCount++;
            chunk->MinY[heightAccess] = std::min(chunk->MinY[heightAccess], static_cast<uint8_t>(height));
            chunk->MaxY[heightAccess] = std::max(chunk->MaxY[heightAccess], static_cast<uint8_t>(height + 1));
        }

        chunk->Data[MapToIndex(Point3(pos.X, height, pos.Z))] = block;
    }

    void ChunkSegment::Generate(World* world)
    {
        world->Generator->GenerateBatch(Chunks, world, Point3(Position.X, 0, Position.Y));
    }

    void ChunkSegment::Update(bool loadToSimulation) const
    {
        if (loadToSimulation)
        {
            for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
            {
                Chunk* chunk = Chunks[i];
                chunk->Update(chunk);
            }
        }
        else
        {
            for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
            {
                Chunk* chunk = Chunks[i];
                chunk->Update(chunk);
            }
        }
    }

    void ChunkSegment::Unload() const
    {
        for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
        {
            Chunk* chunk = Chunks[i];
            chunk->Unload(chunk);
            chunk->Dispose(chunk);
        }
    }

    void ChunkSegment::FreeSimulationMemory() const
    {
        for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
        {
            Chunk* chunk = Chunks[i];
            chunk->FreeSimulationMemory();
        }
    }

    int64_t ChunkSegment::PreSerialize(Serialization::ChunkPreSerialized (&preSerializeds)[CHUNK_SEGMENT_SIZE])
    {
        int64_t size = 0;
        for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
        {
            Chunk* chunk = Chunks[i];
            Serialization::ChunkPreSerialized result = chunk->PreSerialize(chunk);
            size += result.Length;
            preSerializeds[i] = std::move(result);
        }
        return size;
    }

    void ChunkSegment::Serialize(Stream* stream, Serialization::ChunkPreSerialized (&preSerializeds)[CHUNK_SEGMENT_SIZE])
    {
        for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
        {
            Chunk* chunk = Chunks[i];
            chunk->Serialize(chunk, stream, preSerializeds[i]);
        }
    }

    void ChunkSegment::LoadFromStream(Stream* stream, World* world)
    {
        for (int32_t i = 0; i < CHUNK_SEGMENT_SIZE; i++)
        {
            Chunk* chunk = ChunkAllocator::New(world->DimId(), Point3(Position.X, i, Position.Y));
            chunk->Deserialize(chunk, stream);
            Chunks[i] = chunk;
            world->Chunks->Set(Chunks[i]->Position, chunk);
        }

        world->Set(*this);
    }

    ChunkSegment ChunkSegment::CreateFrom(World* world, Point3 pos)
    {
        ChunkSegment segment(Point2(pos.X, pos.Z));
        for (int32_t y = 0; y < World::CHUNK_AMOUNT_Y; y++)
        {
            segment.Chunks[y] = world->Get(Point3(pos.X, y, pos.Z));
        }

        return segment;
    }

    ChunkSegment ChunkSegment::CreateFrom(World* world, Point2 pos)
    {
        ChunkSegment segment(pos);
        for (int32_t i = 0; i < World::CHUNK_AMOUNT_Y; i++)
        {
            segment.Chunks[i] = world->Get(Point3(pos.X, i, pos.Y));
        }

        return segment;
    }
}
