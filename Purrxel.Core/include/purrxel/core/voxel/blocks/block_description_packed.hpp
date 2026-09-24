#pragma once

#include "purrxel/core/voxel/blocks/block_description.hpp"

namespace Purrxel::Core::Voxel::Blocks
{
    struct BlockDescriptionPacked
    {
        int32_t packedX = 0;
        int32_t packedY = 0;
        int32_t packedZ = 0;
        int32_t padd = 0;

        BlockDescriptionPacked() = default;

        BlockDescriptionPacked(const BlockDescription& description)
        {
            packedX = description.XP << 8 | description.XN;
            packedY = description.YP << 8 | description.YN;
            packedZ = description.ZP << 8 | description.ZN;
            padd = 0;
        }

        BlockDescriptionPacked(int32_t packedX, int32_t packedY, int32_t packedZ) : packedX(packedX), packedY(packedY), packedZ(packedZ), padd(0) {}
    };
}
