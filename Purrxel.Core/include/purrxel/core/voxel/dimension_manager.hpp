#pragma once

#include "purrxel/pch/std.hpp"
#include "purrxel/utils/dense_map.hpp"
#include "purrxel/utils/fmutex.hpp"

namespace Purrxel::Core::Voxel
{
    class World;

    class DimensionManager
    {
    public:
        static World* GetWorld(int32_t id);

    private:
        friend class World;

        static void AddWorld(World* world);
        static void RemoveWorld(World* world);

        static inline Purrxel::dense_map<int32_t, World*> dimensions;
        static inline fmutex _lock;
    };
}
