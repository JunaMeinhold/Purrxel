#pragma once

#include "purrxel/core/point3.hpp"
#include "purrxel/pch/std.hpp"

namespace Purrxel::Core
{
    struct Vector3
    {
        float X = 0;
        float Y = 0;
        float Z = 0;

        constexpr Vector3() = default;
        constexpr explicit Vector3(float value) : X(value), Y(value), Z(value) {}
        constexpr Vector3(float x, float y, float z) : X(x), Y(y), Z(z) {}
        constexpr Vector3(const Point3& point) : X(static_cast<float>(point.X)), Y(static_cast<float>(point.Y)), Z(static_cast<float>(point.Z)) {}

        friend constexpr Vector3 operator+(const Vector3& a, const Vector3& b) noexcept { return Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        friend constexpr Vector3 operator-(const Vector3& a, const Vector3& b) noexcept { return Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        friend constexpr Vector3 operator*(const Vector3& a, float b) noexcept { return Vector3(a.X * b, a.Y * b, a.Z * b); }
        friend constexpr Vector3 operator*(float a, const Vector3& b) noexcept { return b * a; }
    };
}
