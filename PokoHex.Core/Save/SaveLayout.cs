using System.IO;

namespace PokoHex.Core;

public sealed class SaveLayout
{
    public const int MainInventoryCount = 120;
    public const int ObtainedItemsCount = 4600;
    public static readonly SaveLayout Version70 = new(0x02000046, 0x3EF3DC, 0x3ECF92, 0x3ED7C1); // 1.0.4
    public static readonly SaveLayout Version381 = new(0x0200017D, 0x470CED, 0x46E0E5, 0x46ECEA, 1050, 0x79824, 0x405047, 0x220F04, 0x46D080, 0x467E5E); // 2.0.1

    public uint Version { get; }
    public int DataSize { get; }
    public int HeaderSize => 0x130;
    public int PlayerNameOffset { get; }
    public int PlayerNameSize => 25;
    public int PlayerNameCount => 9;
    public int InventoryOffset { get; }
    public int InventoryCount => 130;

    public int VillagerCount { get; }
    public int VillagerHomeOffset { get; }
    public int PlayerAbilitiesOffset { get; }
    public int FunctionFlagsOffset { get; }
    public int LifeCoinsOffset { get; }
    public int PhotoHistoryOffset { get; }
    public int PhotoStyleOffset => PhotoHistoryOffset == 0 ? 0 : PhotoHistoryOffset + PhotoHistory.SIZE;
    public int PokedexOffset => Version == Version381.Version ? 0x426EFF : 0;
    public int HabitatOffset => Version == Version381.Version ? 0x4256FF : 0;
    public int RecipeOffset => Version == Version381.Version ? 0x3FCB4C : 0;
    public int CookingOffset => Version == Version381.Version ? 0x3FEE74 : 0;
    public int ObtainedItemsOffset => Version == Version381.Version ? 0x402ED9 : 0;
    /// <summary>Play time in seconds, saved as a double (read only).</summary>
    public int PlaytimeOffset => Version == Version381.Version ? 0x223269 : 0;
    /// <summary>Human Records: one byte per record number (bit 0 = found).</summary>
    public int RecordsOffset => Version == Version381.Version ? 0x4670BC : 0;
    /// <summary>Ancient Artifacts: one byte per row of the game's artifact table (bit 0 = found).</summary>
    public int ArtifactsOffset => Version == Version381.Version ? 0x4671E8 : 0;
    /// <summary>Quests 0-800 and 1000: two bytes per quest. Quests 801-1000 have a separate block.</summary>
    public int QuestsOffset => Version == Version381.Version ? 0x221F5C : 0;
    public int QuestsBubblyOffset => Version == Version381.Version ? 0x22275C : 0;
    public const int QuestCount = 1001;
    private SaveLayout(uint version, int dataSize, int playerNameOffset, int inventoryOffset, int villagerCount = 0, int villagerHomeOffset = 0, int playerAbilitiesOffset = 0, int functionFlagsOffset = 0, int lifeCoinsOffset = 0, int photoHistoryOffset = 0)
    {
        Version = version;
        DataSize = dataSize;
        PlayerNameOffset = playerNameOffset;
        InventoryOffset = inventoryOffset;
        VillagerCount = villagerCount;
        VillagerHomeOffset = villagerHomeOffset;
        PlayerAbilitiesOffset = playerAbilitiesOffset;
        FunctionFlagsOffset = functionFlagsOffset;
        LifeCoinsOffset = lifeCoinsOffset;
        PhotoHistoryOffset = photoHistoryOffset;
    }

    internal static SaveLayout GetLayout(uint version) => version switch
    {
        0x02000046 => Version70,
        0x0200017D => Version381,
        _ => throw new UnsupportedSaveVersionException(version),
    };
}

/// <summary>The file is a Pokopia save, but its version number is not one PokoHex knows (a newer game version, for example).</summary>
public sealed class UnsupportedSaveVersionException : IOException
{
    /// <summary>The version number written in the save header.</summary>
    public uint Version { get; }

    /// <summary>True when the number is higher than the newest one PokoHex supports (so it is probably from a newer game update).</summary>
    public bool IsNewer => Version > SaveLayout.Version381.Version;

    public UnsupportedSaveVersionException(uint version) : base("This save version is not supported.") => Version = version;
}
