#pragma once

#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel
{
    enum class FaceTypeShifted : int32_t
    {
        YP = 0 << 27,
        YN = 1 << 27,
        XP = 2 << 27,
        XN = 3 << 27,
        ZP = 4 << 27,
        ZN = 5 << 27,
    };
}
