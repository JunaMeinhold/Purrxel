#pragma once

#include "purrxel/core/voxel/block.hpp"
#include "purrxel/core/voxel/blocks/block_description.hpp"
#include "purrxel/core/voxel/blocks/block_description_packed.hpp"
#include "purrxel/core/voxel/blocks/block_entry.hpp"
#include "purrxel/utils/dense_set.hpp"
#include "purrxel/utils/fmutex.hpp"
#include "purrxel/utils/span.hpp"

namespace Purrxel::Core::Voxel::Blocks
{
    class BlockRegistry
    {
    public:
        static const BlockEntry Air;

        static const std::vector<BlockEntry>& Blocks() noexcept { return _blocks; }

        static const std::vector<const char*>& Textures() noexcept { return _textures; }

        static const std::vector<BlockDescription>& Description() noexcept { return _descriptions; }

        static const Purrxel::dense_set<uint16_t>& AlphaTest() noexcept { return alphaTest; }

        static const Purrxel::dense_set<uint16_t>& Transparent() noexcept { return transparent; }

        static int32_t Count();

        static fmutex& SyncObject() noexcept { return _lock; }

        static void Reset();

        static void RegisterBlock(BlockEntry entry);

        static BlockEntry GetBlockByName(const char* name);

        static int32_t GetBlockIdByName(const char* name);

        static const char* GetBlockNameById(int32_t id);

        static BlockEntry GetBlockById(int32_t id);

        static std::vector<BlockDescriptionPacked> GetDescriptionPackeds();

        static bool IsTransparent(Block block);

        static bool IsSolid(Block block);

    private:
        static const char* CopyString(const char* value);

        static void FreeEntryStrings(BlockEntry& entry);

        static std::vector<BlockEntry> _blocks;
        static std::vector<const char*> _textures;
        static std::vector<BlockDescription> _descriptions;
        static std::unordered_map<StringSpan, int32_t> blockNameToIndex;
        static std::unordered_map<int32_t, const char*> indexToBlockName;
        static Purrxel::dense_set<uint16_t> alphaTest;
        static Purrxel::dense_set<uint16_t> transparent;
        static fmutex _lock;
    };
}
