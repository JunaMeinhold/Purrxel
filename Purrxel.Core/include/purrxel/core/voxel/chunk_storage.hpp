#pragma once

#include "purrxel/core/allocator.h"
#include "purrxel/core/voxel/block.hpp"
#include "purrxel/core/voxel/chunk.hpp"
#include "purrxel/pch/std.hpp"


namespace Purrxel::Core::Voxel
{
    struct ChunkStorage
    {
        enum class StorageType : uint8_t
        {
            Empty,
            U4 = 4,
            U8 = 8,
            U16 = 16,
        };

        StorageType Type = StorageType::Empty;
        uint8_t* Data = nullptr;
        uint16_t* Palette = nullptr;
        uint32_t PaletteSize = 0;

        static constexpr uint16_t INVALID_PALETTE_INDEX = UINT16_MAX;

        uint32_t GetBitStride() const noexcept { return static_cast<uint32_t>(Type); }

        uint32_t MaxPaletteSize() const noexcept;

        static uint64_t Broadcast16To64(uint16_t value) noexcept { return 0x0001000100010001ull * static_cast<uint64_t>(value); }

        uint16_t IdToPaletteIndex(uint16_t id) const noexcept;

        uint16_t PaletteIndexToId(uint16_t paletteIndex) const noexcept { return Palette[paletteIndex]; }

        uint16_t AddIndex(uint16_t type, uint8_t* minY, uint8_t* maxY);

        void SetBlock(uint32_t index, Block block, uint8_t* minY, uint8_t* maxY);

        Block GetBlock(uint32_t index) const noexcept;

        void Release();

    private:
        void ResizeUp(uint8_t* minY, uint8_t* maxY);
    };
}
