#pragma once

#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel::Blocks
{
    struct BlockDescription
    {
        uint8_t XP = 0;
        uint8_t XN = 0;
        uint8_t YP = 0;
        uint8_t YN = 0;
        uint8_t ZP = 0;
        uint8_t ZN = 0;

        BlockDescription() = default;

        BlockDescription(uint8_t xP, uint8_t xN, uint8_t yP, uint8_t yN, uint8_t zP, uint8_t zN) : XP(xP), XN(xN), YP(yP), YN(yN), ZP(zP), ZN(zN) {}

        BlockDescription(uint8_t texture) : XP(texture), XN(texture), YP(texture), YN(texture), ZP(texture), ZN(texture) {}
    };
}
