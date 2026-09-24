#include "purrxel/core/voxel/meshing/neighbour_visitor.hpp"

#include "purrxel/core/voxel/world.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    ChunkNeighbours NeighbourVisitor::Visit(Chunk* chunk)
    {
        Point3 position = chunk->Position;
        World* map = chunk->Map();

        ChunkNeighbours neighbours;

        // Negative X side
        neighbours.cXN = map->Chunks->Get(Point3(position.X - 1, position.Y, position.Z));
        if (neighbours.cXN != nullptr)
        {
            if (!neighbours.cXN->InMemory())
            {
                neighbours.cXN = nullptr;
            }
        }

        // Positive X side
        neighbours.cXP = map->Chunks->Get(Point3(position.X + 1, position.Y, position.Z));
        if (neighbours.cXP != nullptr)
        {
            if (!neighbours.cXP->InMemory())
            {
                neighbours.cXP = nullptr;
            }
        }

        // Negative Y side
        neighbours.cYN = position.Y > 0 ? map->Chunks->Get(Point3(position.X, position.Y - 1, position.Z)) : nullptr;
        if (neighbours.cYN != nullptr)
        {
            if (!neighbours.cYN->InMemory())
            {
                neighbours.cYN = nullptr;
            }
        }

        // Positive Y side
        neighbours.cYP = position.Y < World::CHUNK_AMOUNT_Y - 1 ? map->Chunks->Get(Point3(position.X, position.Y + 1, position.Z)) : nullptr;
        if (neighbours.cYP != nullptr)
        {
            if (!neighbours.cYP->InMemory())
            {
                neighbours.cYP = nullptr;
            }
        }

        // Negative Z neighbour
        neighbours.cZN = map->Chunks->Get(Point3(position.X, position.Y, position.Z - 1));
        if (neighbours.cZN != nullptr)
        {
            if (!neighbours.cZN->InMemory())
            {
                neighbours.cZN = nullptr;
            }
        }

        // Positive Z side
        neighbours.cZP = map->Chunks->Get(Point3(position.X, position.Y, position.Z + 1));
        if (neighbours.cZP != nullptr)
        {
            if (!neighbours.cZP->InMemory())
            {
                neighbours.cZP = nullptr;
            }
        }

        return neighbours;
    }
}
