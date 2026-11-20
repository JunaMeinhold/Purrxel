#include "purrxel/core/debugging/world_loader_profiler.hpp"

#include "purrxel/utils/fast_clock.hpp"

namespace Purrxel::Core::Debugging
{
    float WorldLoaderProfiler::operator[](StringSpan name)
    {
        auto it = deltas.find(name);
        if (it != deltas.end())
        {
            return it->second / static_cast<float>(FastClock::period::den / FastClock::period::num);
        }
        return -1;
    }

    void WorldLoaderProfiler::Clear()
    {
        std::lock_guard<fmutex> lock(_lock);
        starts.clear();
        deltas.clear();
    }

    void WorldLoaderProfiler::Begin(StringSpan name)
    {
        int64_t now = FastClock::now().time_since_epoch().count();
        std::lock_guard<fmutex> lock(_lock);
        starts[name] = now;
    }

    void WorldLoaderProfiler::End(StringSpan name)
    {
        int64_t now = FastClock::now().time_since_epoch().count();
        std::lock_guard<fmutex> lock(_lock);
        auto it = starts.find(name);
        if (it != starts.end())
        {
            names.insert(name);
            int64_t delta = now - it->second;
            deltas[name] = delta;
        }
    }
}
