#pragma once

#include "purrxel/core/voxel/block.hpp"
#include "purrxel/core/voxel/blocks/block_texture_description.hpp"

namespace Purrxel::Core::Voxel::Blocks
{
    struct BlockEntry
    {
        uint16_t Id = 0;
        const char* Name = nullptr;
        BlockTextureDescription Description;
        bool AlphaTest = false;
        bool Transparent = false;

        BlockEntry() = default;

        BlockEntry(const char* name, BlockTextureDescription description, bool alphaTest = false, bool transparent = false) : Id(0), Name(name), Description(description), AlphaTest(alphaTest), Transparent(transparent) {}

        operator Block() const { return Block(Id); }
    };
}
