#pragma once

#include "purrxel/core/point2.hpp"

namespace Purrxel::Core::Voxel
{
    struct SpatialSorter
    {
        static const SpatialSorter Default;

        int32_t Compare(Point2 x, Point2 y) const
        {
            float da = Point2::Distance(Point2::Zero, x);
            float db = Point2::Distance(Point2::Zero, y);

            if (da < db)
            {
                return -1;
            }
            else if (db < da)
            {
                return 1;
            }

            return 0;
        }
    };

    inline const SpatialSorter SpatialSorter::Default{};
}
