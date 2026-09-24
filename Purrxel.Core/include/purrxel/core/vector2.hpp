#pragma once

#include "purrxel/core/point2.hpp"
#include "purrxel/pch/std.hpp"

namespace Purrxel::Core
{
    struct Vector2
    {
        float X = 0;
        float Y = 0;

        constexpr Vector2() = default;
        constexpr explicit Vector2(float value) : X(value), Y(value) {}
        constexpr Vector2(float x, float y) : X(x), Y(y) {}
        constexpr Vector2(const Point2& point) : X(static_cast<float>(point.X)), Y(static_cast<float>(point.Y)) {}

        friend constexpr Vector2 operator+(const Vector2& a, const Vector2& b) noexcept { return Vector2(a.X + b.X, a.Y + b.Y); }
        friend constexpr Vector2 operator-(const Vector2& a, const Vector2& b) noexcept { return Vector2(a.X - b.X, a.Y - b.Y); }
    };
}
