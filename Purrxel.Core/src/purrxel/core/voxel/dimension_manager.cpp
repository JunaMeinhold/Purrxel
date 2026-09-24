#include "purrxel/core/voxel/dimension_manager.hpp"

#include "purrxel/core/voxel/world.hpp"

namespace Purrxel::Core::Voxel
{
    World* DimensionManager::GetWorld(int32_t id)
    {
        std::lock_guard<fmutex> lock(_lock);
        return dimensions.at(id);
    }

    void DimensionManager::AddWorld(World* world)
    {
        std::lock_guard<fmutex> lock(_lock);
        dimensions[world->DimId()] = world;
    }

    void DimensionManager::RemoveWorld(World* world)
    {
        std::lock_guard<fmutex> lock(_lock);
        dimensions.erase(world->DimId());
    }
}
