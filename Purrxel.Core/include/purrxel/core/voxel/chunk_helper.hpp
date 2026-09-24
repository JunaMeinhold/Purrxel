#pragma once

#include "purrxel/core/allocator.h"
#include "purrxel/core/voxel/chunk.hpp"
#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel
{
    struct ChunkHelper
    {
        bool* visitXN = Purrxel_Alloc<bool>(Chunk::CHUNK_SIZE_CUBED);
        bool* visitXP = Purrxel_Alloc<bool>(Chunk::CHUNK_SIZE_CUBED);
        bool* visitZN = Purrxel_Alloc<bool>(Chunk::CHUNK_SIZE_CUBED);
        bool* visitZP = Purrxel_Alloc<bool>(Chunk::CHUNK_SIZE_CUBED);
        bool* visitYN = Purrxel_Alloc<bool>(Chunk::CHUNK_SIZE_CUBED);
        bool* visitYP = Purrxel_Alloc<bool>(Chunk::CHUNK_SIZE_CUBED);

        ChunkHelper()
        {
            std::memset(visitXN, 0, Chunk::CHUNK_SIZE_CUBED);
            std::memset(visitXP, 0, Chunk::CHUNK_SIZE_CUBED);
            std::memset(visitZN, 0, Chunk::CHUNK_SIZE_CUBED);
            std::memset(visitZP, 0, Chunk::CHUNK_SIZE_CUBED);
            std::memset(visitYN, 0, Chunk::CHUNK_SIZE_CUBED);
            std::memset(visitYP, 0, Chunk::CHUNK_SIZE_CUBED);
        }

        void Release()
        {
            Purrxel_Free(visitXN);
            Purrxel_Free(visitXP);
            Purrxel_Free(visitZN);
            Purrxel_Free(visitZP);
            Purrxel_Free(visitYN);
            Purrxel_Free(visitYP);
            visitXN = visitXP = visitZN = visitZP = visitYN = visitYP = nullptr;
        }
    };
}
