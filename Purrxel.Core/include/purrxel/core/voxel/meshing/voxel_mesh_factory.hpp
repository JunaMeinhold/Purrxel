#pragma once

#include "purrxel/core/voxel/chunk.hpp"
#include "purrxel/core/voxel/chunk_helper.hpp"
#include "purrxel/core/voxel/meshing/neighbour_visitor.hpp"

namespace Purrxel::Core::Voxel::Meshing
{
    enum class MeshLayer : uint8_t
    {
        Opaque,
        Transparent,
    };

    struct VoxelMeshFactory
    {
        static void GenerateMesh(Chunk* chunk);

    private:
        static bool IsEmpty(Block* type, MeshLayer layer);

        static bool IsEmpty(uint16_t type, MeshLayer layer);

        static void CreateRun(ChunkVertexBuffer* vertexBuffer, ChunkHelper chunkHelper, ChunkNeighbours* neighbours, Chunk* chunk, Block* b, int32_t x, int32_t y, int32_t z, int32_t k, int32_t i1, int32_t k1, int32_t yG, int32_t access, bool minX, bool maxX, bool minY, bool maxY, bool minZ, bool maxZ, int32_t iCS, int32_t kCS2, MeshLayer layer);

        static uint32_t GetTint(int32_t type, int32_t access);

        static bool DrawFaceXN(ChunkNeighbours* neighbours, Chunk* chunk, int32_t j, int32_t access, bool min, int32_t kCS2, MeshLayer layer);

        static bool DrawFaceXP(ChunkNeighbours* neighbours, Chunk* chunk, int32_t j, int32_t access, bool max, int32_t kCS2, MeshLayer layer);

        static bool DrawFaceYN(ChunkNeighbours* neighbours, Chunk* chunk, int32_t access, bool min, int32_t iCS, int32_t kCS2, MeshLayer layer);

        static bool DrawFaceYP(ChunkNeighbours* neighbours, Chunk* chunk, int32_t access, bool max, int32_t iCS, int32_t kCS2, MeshLayer layer);

        static bool DrawFaceZN(ChunkNeighbours* neighbours, Chunk* chunk, int32_t j, int32_t access, bool min, int32_t iCS, MeshLayer layer);

        static bool DrawFaceZP(ChunkNeighbours* neighbours, Chunk* chunk, int32_t j, int32_t access, bool max, int32_t iCS, MeshLayer layer);

        static bool DifferentBlock(const Chunk& chunk, int32_t chunkAccess, int32_t compare, MeshLayer layer);

        static bool DifferentBlock(Block* data, int32_t compare, MeshLayer layer);
    };
}
