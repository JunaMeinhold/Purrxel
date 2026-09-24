#pragma once

#include "purrxel/pch/std.hpp"

namespace Purrxel::Core::Voxel::Blocks
{
    struct BlockTextureDescription
    {
        const char* Top = nullptr;
        const char* Bottom = nullptr;
        const char* Left = nullptr;
        const char* Right = nullptr;
        const char* Front = nullptr;
        const char* Back = nullptr;
        const char* Single = nullptr;
        bool IsSingle = false;

        BlockTextureDescription() = default;

        BlockTextureDescription(const char* top, const char* bottom, const char* left, const char* right, const char* front, const char* back) : Top(top), Bottom(bottom), Left(left), Right(right), Front(front), Back(back) {}

        BlockTextureDescription(const char* top, const char* bottom, const char* side) : Top(top), Bottom(bottom), Left(side), Right(side), Front(side), Back(side) {}

        BlockTextureDescription(const char* texture) : Single(texture), IsSingle(true) {}

        void ToArray(const char* (&result)[6]) const
        {
            result[0] = Right;
            result[1] = Left;
            result[2] = Top;
            result[3] = Bottom;
            result[4] = Front;
            result[5] = Back;
        }
    };
}
