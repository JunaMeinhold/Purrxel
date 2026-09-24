#include "purrxel/core/voxel/blocks/block_registry.hpp"

#include "purrxel/core/allocator.h"

namespace Purrxel::Core::Voxel::Blocks
{
    std::vector<BlockEntry> BlockRegistry::_blocks;
    std::vector<const char*> BlockRegistry::_textures;
    std::vector<BlockDescription> BlockRegistry::_descriptions;
    std::unordered_map<StringSpan, int32_t> BlockRegistry::blockNameToIndex;
    std::unordered_map<int32_t, const char*> BlockRegistry::indexToBlockName;
    Purrxel::dense_set<uint16_t> BlockRegistry::alphaTest;
    Purrxel::dense_set<uint16_t> BlockRegistry::transparent;
    fmutex BlockRegistry::_lock;

    const BlockEntry BlockRegistry::Air("Air", BlockTextureDescription());

    const char* BlockRegistry::CopyString(const char* value)
    {
        if (value == nullptr) return nullptr;
        size_t length = std::strlen(value) + 1;
        char* result = Purrxel_Alloc<char>(length);
        std::memcpy(result, value, length);
        return result;
    }

    void BlockRegistry::FreeEntryStrings(BlockEntry& entry)
    {
        Purrxel_Free(const_cast<char*>(entry.Name));
        Purrxel_Free(const_cast<char*>(entry.Description.Top));
        Purrxel_Free(const_cast<char*>(entry.Description.Bottom));
        Purrxel_Free(const_cast<char*>(entry.Description.Left));
        Purrxel_Free(const_cast<char*>(entry.Description.Right));
        Purrxel_Free(const_cast<char*>(entry.Description.Front));
        Purrxel_Free(const_cast<char*>(entry.Description.Back));
        Purrxel_Free(const_cast<char*>(entry.Description.Single));
    }

    int32_t BlockRegistry::Count()
    {
        std::lock_guard<fmutex> lock(_lock);
        return static_cast<int32_t>(_blocks.size()) + 1;
    }

    void BlockRegistry::Reset()
    {
        std::lock_guard<fmutex> lock(_lock);
        for (BlockEntry& entry : _blocks)
        {
            FreeEntryStrings(entry);
        }
        _blocks.clear();
        _textures.clear();
        _descriptions.clear();
        blockNameToIndex.clear();
        indexToBlockName.clear();
    }

    void BlockRegistry::RegisterBlock(BlockEntry entry)
    {
        std::lock_guard<fmutex> lock(_lock);
        int32_t blockIndex = static_cast<int32_t>(_blocks.size());
        entry.Id = static_cast<uint16_t>(blockIndex + 1);
        entry.Name = CopyString(entry.Name);
        entry.Description.Top = CopyString(entry.Description.Top);
        entry.Description.Bottom = CopyString(entry.Description.Bottom);
        entry.Description.Left = CopyString(entry.Description.Left);
        entry.Description.Right = CopyString(entry.Description.Right);
        entry.Description.Front = CopyString(entry.Description.Front);
        entry.Description.Back = CopyString(entry.Description.Back);
        entry.Description.Single = CopyString(entry.Description.Single);
        blockNameToIndex.emplace(StringSpan(entry.Name), blockIndex);
        indexToBlockName.emplace(blockIndex, entry.Name);
        _blocks.push_back(entry);
        if (entry.Description.IsSingle)
        {
            int32_t textureIndex = static_cast<int32_t>(_textures.size());
            _textures.push_back(entry.Description.Single);
            _descriptions.push_back(BlockDescription(static_cast<uint8_t>(textureIndex)));
        }
        else
        {
            int32_t index = static_cast<int32_t>(_textures.size());
            const char* textures[6];
            entry.Description.ToArray(textures);
            _textures.insert(_textures.end(), textures, textures + 6);
            _descriptions.push_back(BlockDescription(static_cast<uint8_t>(index), static_cast<uint8_t>(index + 1), static_cast<uint8_t>(index + 2), static_cast<uint8_t>(index + 3), static_cast<uint8_t>(index + 4), static_cast<uint8_t>(index + 5)));
        }
        if (entry.AlphaTest)
        {
            alphaTest.insert(entry.Id);
        }
        if (entry.Transparent)
        {
            transparent.insert(entry.Id);
        }
    }

    BlockEntry BlockRegistry::GetBlockByName(const char* name)
    {
        if (StringSpan(name) == StringSpan(Air.Name))
        {
            return Air;
        }

        std::lock_guard<fmutex> lock(_lock);
        return _blocks[blockNameToIndex.at(StringSpan(name))];
    }

    int32_t BlockRegistry::GetBlockIdByName(const char* name)
    {
        if (StringSpan(name) == StringSpan(Air.Name))
        {
            return Air.Id;
        }

        std::lock_guard<fmutex> lock(_lock);
        return blockNameToIndex.at(StringSpan(name)) + 1;
    }

    const char* BlockRegistry::GetBlockNameById(int32_t id)
    {
        if (id == 0)
        {
            return Air.Name;
        }

        std::lock_guard<fmutex> lock(_lock);
        return indexToBlockName.at(id);
    }

    BlockEntry BlockRegistry::GetBlockById(int32_t id)
    {
        if (id == 0)
        {
            return Air;
        }

        std::lock_guard<fmutex> lock(_lock);
        return _blocks[id - 1];
    }

    std::vector<BlockDescriptionPacked> BlockRegistry::GetDescriptionPackeds()
    {
        std::lock_guard<fmutex> lock(_lock);
        std::vector<BlockDescriptionPacked> result;
        for (size_t i = 0; i < _descriptions.size(); i++)
        {
            result.push_back(BlockDescriptionPacked(_descriptions[i]));
        }
        return result;
    }

    bool BlockRegistry::IsTransparent(Block block)
    {
        return alphaTest.contains(block);
    }

    bool BlockRegistry::IsSolid(Block block)
    {
        return !alphaTest.contains(block);
    }
}
