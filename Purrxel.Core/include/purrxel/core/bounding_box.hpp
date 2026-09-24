#pragma once

#include "purrxel/core/vector3.hpp"

namespace Purrxel::Core
{
    struct BoundingBox
    {
        Vector3 Min;
        Vector3 Max;

        constexpr BoundingBox() = default;
        constexpr BoundingBox(const Vector3& min, const Vector3& max) : Min(min), Max(max) {}
    };
}
