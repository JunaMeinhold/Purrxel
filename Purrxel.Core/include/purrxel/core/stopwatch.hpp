#pragma once

#include "purrxel/pch/std.hpp"

namespace Purrxel::Core
{
    struct Stopwatch
    {
        static constexpr int64_t Frequency = std::chrono::steady_clock::period::den / std::chrono::steady_clock::period::num;

        static int64_t GetTimestamp() noexcept { return std::chrono::steady_clock::now().time_since_epoch().count(); }
    };
}
