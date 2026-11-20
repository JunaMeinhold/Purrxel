#pragma once

#include "purrxel/pch/std.hpp"
#include "purrxel/utils/dense_map.hpp"
#include "purrxel/utils/dense_set.hpp"
#include "purrxel/utils/fmutex.hpp"
#include "purrxel/utils/span.hpp"

namespace Purrxel::Core::Debugging
{
    class WorldLoaderProfiler
    {
    public:
        float operator[](StringSpan name);

        const Purrxel::dense_set<StringSpan>& Names() const noexcept { return names; }

        void Clear();

        void Begin(StringSpan name);

        void End(StringSpan name);

    private:
        Purrxel::dense_map<StringSpan, int64_t> starts;
        Purrxel::dense_map<StringSpan, int64_t> deltas;
        Purrxel::dense_set<StringSpan> names;
        fmutex _lock;
    };
}
