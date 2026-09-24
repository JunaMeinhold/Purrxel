#pragma once

#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel::Blocks
{
    struct BlockType
    {
        int32_t Id = 0;
        const char* Name = nullptr;
        const char* Texture = nullptr;
    };
}
