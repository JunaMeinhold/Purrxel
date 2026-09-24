#include "purrxel/core/voxel/chunk_storage.hpp"

namespace Purrxel::Core::Voxel
{
    uint32_t ChunkStorage::MaxPaletteSize() const noexcept
    {
        switch (Type)
        {
            case StorageType::U4: return 16;
            case StorageType::U8: return 256;
            default: return 0;
        }
    }

    uint16_t ChunkStorage::IdToPaletteIndex(uint16_t id) const noexcept
    {
        uint64_t* pPalette = reinterpret_cast<uint64_t*>(Palette);
        uint64_t pattern = Broadcast16To64(id);
        uint32_t size = PaletteSize / 4;

        for (uint32_t i = 0; i < size; ++i)
        {
            uint64_t cmp = pPalette[i] ^ pattern;
            uint64_t hasZero = (cmp - 0x0001000100010001ull) & ~cmp & 0x8000800080008000ull;
            if (hasZero != 0)
            {
                int32_t lane = std::countr_zero(hasZero) >> 4;
                return static_cast<uint16_t>(i * 4 + lane);
            }
        }

        return INVALID_PALETTE_INDEX;
    }

    uint16_t ChunkStorage::AddIndex(uint16_t type, uint8_t* minY, uint8_t* maxY)
    {
        uint32_t newSize = PaletteSize + 1u;
        uint32_t maxSize = MaxPaletteSize();
        if (newSize > maxSize)
        {
            ResizeUp(minY, maxY);
            if (Type == StorageType::U16)
            {
                return INVALID_PALETTE_INDEX;
            }
        }
        uint16_t index = static_cast<uint16_t>(PaletteSize);
        Palette[index] = type;
        PaletteSize = newSize;
        return index;
    }

    void ChunkStorage::ResizeUp(uint8_t* minY, uint8_t* maxY)
    {
        uint8_t* oldData = Data;

        switch (Type)
        {
            case StorageType::Empty:
            {
                Palette = Purrxel_Alloc<uint16_t>(16);
                std::memset(Palette, 0, sizeof(uint16_t) * 16);
                PaletteSize = 0;
                Data = Purrxel_Alloc<uint8_t>(Chunk::CHUNK_SIZE_CUBED / 2);
                std::memset(Data, 0, Chunk::CHUNK_SIZE_CUBED / 2);
                Type = StorageType::U4;
            }
            break;

            case StorageType::U4:
            {
                uint16_t* newPalette = Purrxel_Alloc<uint16_t>(256);
                std::memcpy(newPalette, Palette, sizeof(uint16_t) * PaletteSize);
                Purrxel_Free(Palette);
                Palette = newPalette;

                Data = Purrxel_Alloc<uint8_t>(Chunk::CHUNK_SIZE_CUBED);
                std::memset(Data, 0, Chunk::CHUNK_SIZE_CUBED);
                Type = StorageType::U8;

                for (uint32_t z = 0; z < Chunk::CHUNK_SIZE; ++z)
                {
                    uint32_t zShift = z << Chunk::CHUNK_SHIFT_Z;
                    uint32_t heightMapAccess = z * Chunk::CHUNK_SIZE;
                    for (uint32_t x = 0; x < Chunk::CHUNK_SIZE; ++x)
                    {
                        uint32_t xShift = x << Chunk::CHUNK_SHIFT_Y;
                        uint32_t heightIdx = heightMapAccess++;

                        uint8_t startY = minY[heightIdx];
                        uint8_t endY = maxY[heightIdx];

                        uint32_t access = xShift + zShift + startY;

                        for (uint32_t y = startY; y < endY; ++y, ++access)
                        {
                            uint32_t bitPosition = access << 2;
                            uint32_t bytePosition = bitPosition >> 3;
                            int32_t bitOffset = static_cast<int32_t>(bitPosition & 0b111);
                            uint16_t paletteIndex = static_cast<uint16_t>((oldData[bytePosition] >> bitOffset) & 0b1111);
                            Data[access] = static_cast<uint8_t>(paletteIndex);
                        }
                    }
                }
            }
            break;

            case StorageType::U8:
            {
                Data = Purrxel_Alloc<uint8_t>(Chunk::CHUNK_SIZE_CUBED * 2);
                std::memset(Data, 0, Chunk::CHUNK_SIZE_CUBED * 2);
                Type = StorageType::U16;

                for (uint32_t z = 0; z < Chunk::CHUNK_SIZE; ++z)
                {
                    uint32_t zShift = z << Chunk::CHUNK_SHIFT_Z;
                    uint32_t heightMapAccess = z * Chunk::CHUNK_SIZE;
                    for (uint32_t x = 0; x < Chunk::CHUNK_SIZE; ++x)
                    {
                        uint32_t xShift = x << Chunk::CHUNK_SHIFT_Y;
                        uint32_t heightIdx = heightMapAccess++;

                        uint8_t startY = minY[heightIdx];
                        uint8_t endY = maxY[heightIdx];

                        uint32_t access = xShift + zShift + startY;

                        for (uint32_t y = startY; y < endY; ++y, ++access)
                        {
                            uint8_t paletteIndex = oldData[access];
                            uint16_t blockId = Palette[paletteIndex];
                            reinterpret_cast<uint16_t*>(Data)[access] = blockId;
                        }
                    }
                }

                Purrxel_Free(Palette);
                Palette = nullptr;
                PaletteSize = 0;
            }
            break;

            default:
                return;
        }

        Purrxel_Free(oldData);
    }

    void ChunkStorage::SetBlock(uint32_t index, Block block, uint8_t* minY, uint8_t* maxY)
    {
        if (Type == StorageType::U16)
        {
            uint16_t* p = reinterpret_cast<uint16_t*>(Data);
            p[index] = block.Type;
            return;
        }
        uint16_t paletteIndex = IdToPaletteIndex(block.Type);

        if (paletteIndex == INVALID_PALETTE_INDEX)
        {
            paletteIndex = AddIndex(block.Type, minY, maxY);
            if (paletteIndex == INVALID_PALETTE_INDEX)
            {
                uint16_t* p = reinterpret_cast<uint16_t*>(Data);
                p[index] = block.Type;
                return;
            }
        }

        uint32_t bitStride = GetBitStride();

        uint32_t bitPosition = index * bitStride;
        uint32_t bytePosition = bitPosition >> 3;
        int32_t bitOffset = static_cast<int32_t>(bitPosition & 0b111);
        uint8_t* ptr = Data + bytePosition;

        switch (Type)
        {
            case StorageType::U4:
                *ptr &= static_cast<uint8_t>(~(0b1111 << bitOffset));
                *ptr |= static_cast<uint8_t>(paletteIndex << bitOffset);
                break;

            case StorageType::U8:
                *ptr = static_cast<uint8_t>(paletteIndex);
                break;

            case StorageType::U16:
                *reinterpret_cast<uint16_t*>(ptr) = paletteIndex;
                break;
        }
    }

    Block ChunkStorage::GetBlock(uint32_t index) const noexcept
    {
        if (Type == StorageType::U16)
        {
            uint16_t* p = reinterpret_cast<uint16_t*>(Data);
            return Block(p[index]);
        }
        uint32_t bitStride = GetBitStride();
        uint32_t bitPosition = index * bitStride;
        uint32_t bytePosition = bitPosition >> 3;
        int32_t bitOffset = static_cast<int32_t>(bitPosition & 0b111);
        uint8_t* ptr = Data + bytePosition;
        uint16_t paletteIndex = 0;

        switch (Type)
        {
            case StorageType::U4:
                paletteIndex = static_cast<uint16_t>((*ptr >> bitOffset) & 0b1111);
                break;

            case StorageType::U8:
                paletteIndex = *ptr;
                break;

            case StorageType::U16:
                paletteIndex = *reinterpret_cast<uint16_t*>(ptr);
                break;
        }

        uint16_t blockId = PaletteIndexToId(paletteIndex);
        return Block(blockId);
    }

    void ChunkStorage::Release()
    {
        if (Data != nullptr)
        {
            Purrxel_Free(Data);
            Data = nullptr;
        }
        if (Palette != nullptr)
        {
            Purrxel_Free(Palette);
            Palette = nullptr;
        }
        PaletteSize = 0;
        Type = StorageType::Empty;
    }
}
