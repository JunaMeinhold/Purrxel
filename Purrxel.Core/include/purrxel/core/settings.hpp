#pragma once

#include "purrxel/pch/std.hpp"

namespace Purrxel::Core
{
    struct Config
    {
        int32_t ChunkRenderDistance = 16;

        int32_t RenderRegionSize = 4;

        int32_t ChunkSimulationDistance = 8;

        static Config Default;
    };
}
