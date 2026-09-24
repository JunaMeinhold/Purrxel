#pragma once

#include "purrxel/core/voxel/chunk.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    struct ChunkNeighbours
    {
        Chunk* cXN = nullptr;
        Chunk* cXP = nullptr;
        Chunk* cYN = nullptr;
        Chunk* cYP = nullptr;
        Chunk* cZN = nullptr;
        Chunk* cZP = nullptr;

        void AddRef()
        {
            if (cXN != nullptr) cXN->AddRef();
            if (cXP != nullptr) cXP->AddRef();
            if (cYN != nullptr) cYN->AddRef();
            if (cYP != nullptr) cYP->AddRef();
            if (cZN != nullptr) cZN->AddRef();
            if (cZP != nullptr) cZP->AddRef();
        }

        void Release()
        {
            if (cXN != nullptr) cXN->Dispose(cXN);
            if (cXP != nullptr) cXP->Dispose(cXP);
            if (cYN != nullptr) cYN->Dispose(cYN);
            if (cYP != nullptr) cYP->Dispose(cYP);
            if (cZN != nullptr) cZN->Dispose(cZN);
            if (cZP != nullptr) cZP->Dispose(cZP);
        }

        bool MissingNeighbours() const noexcept { return cXN == nullptr || cZN == nullptr || cXP == nullptr || cZP == nullptr; }
    };

    struct NeighbourVisitor
    {
        static ChunkNeighbours Visit(Chunk* chunk);
    };
}
