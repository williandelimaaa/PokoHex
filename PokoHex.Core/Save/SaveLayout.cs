using System.IO;

namespace PokoHex.Core;

public sealed class SaveLayout
{
    public const int MainInventoryCount = 120;
    /// <summary>Size of the biggest item table of any supported version (3.0.0). Use <see cref="ObtainedItemsCount"/> for a save.</summary>
    public const int MaxObtainedItemsCount = 6000;
    /// <summary>Quest numbers of the biggest quest table of any supported version (3.0.0). Use <see cref="QuestCount"/> for a save.</summary>
    public const int MaxQuestCount = 1201;
    public static readonly SaveLayout Version70 = new(0x02000046, 0x3EF3DC, 0x3ECF92, 0x3ED7C1) { PaintEditable = false }; // 1.0.4
    public static readonly SaveLayout Version381 = new(0x0200017D, 0x470CED, 0x46E0E5, 0x46ECEA, 1050, 0x79824, 0x405047, 0x220F04, 0x46D080, 0x467E5E) // 2.0.1
    {
        GameVersion = "2.0.x",
        PokedexOffset = 0x426EFF,
        HabitatOffset = 0x4256FF,
        RecipeOffset = 0x3FCB4C,
        CookingOffset = 0x3FEE74,
        ObtainedItemsOffset = 0x402ED9,
        ObtainedItemsCount = 4600,
        PlaytimeOffset = 0x223269,
        RecordsOffset = 0x4670BC,
        ArtifactsOffset = 0x4671E8,
        QuestsOffset = 0x221F5C,
        QuestsBubblyOffset = 0x22275C,
        QuestCount = 1001,
        ReactionCount = 128,
    };

    // 3.0.0 (Dazzling Decorations). The game moved nearly everything, so every place is new. The places were found by the
    // Pokopia-Editor project (cycalo, GPL-3.0) and checked here against a real 3.0.0 save: player name, bag, life coins and
    // play time read correctly.
    public static readonly SaveLayout Version300 = new(0x02000258, 0x47BAA5, 0x478A9A, 0x479AA2, 1050, 0x79824, 0x40F911, 0x227DEA, 0x477A35, 0x4727A7)
    {
        GameVersion = "3.0.0",
        PokedexOffset = 0x431848,
        HabitatOffset = 0x430048,
        RecipeOffset = 0x406E9E,
        CookingOffset = 0x4091C6,
        ObtainedItemsOffset = 0x40D22B,
        ObtainedItemsCount = 6000,
        PlaytimeOffset = 0x22A56C,
        RecordsOffset = 0x471A05,
        ArtifactsOffset = 0x471B31,
        QuestsOffset = 0x228E42,
        QuestsBubblyOffset = 0x229642,
        QuestsDazzlingOffset = 0x229842,
        QuestCount = 1201,
        ReactionCount = 255,
        AccessoriesOffset = 0x221346,
    };

    public uint Version { get; }
    /// <summary>The game version this layout belongs to, for messages.</summary>
    public string GameVersion { get; private init; } = "1.0.4";
    public int DataSize { get; }
    public int HeaderSize => 0x130;
    public int PlayerNameOffset { get; }
    public int PlayerNameSize => 25;
    public int PlayerNameCount => 9;
    public int InventoryOffset { get; }
    public int InventoryCount => 130;
    /// <summary>False for the oldest save version, which has no item colors.</summary>
    public bool PaintEditable { get; private init; } = true;

    public int VillagerCount { get; }
    public int VillagerHomeOffset { get; }
    public int PlayerAbilitiesOffset { get; }
    public int FunctionFlagsOffset { get; }
    public int LifeCoinsOffset { get; }
    public int PhotoHistoryOffset { get; }
    public int PhotoStyleOffset => PhotoHistoryOffset == 0 ? 0 : PhotoHistoryOffset + PhotoHistory.SIZE;
    public int PokedexOffset { get; private init; }
    public int HabitatOffset { get; private init; }
    public int RecipeOffset { get; private init; }
    public int CookingOffset { get; private init; }
    /// <summary>One byte per item number: the item list (Collection). Outfits and hairstyles are in the same table.</summary>
    public int ObtainedItemsOffset { get; private init; }
    /// <summary>How many item numbers the item list holds.</summary>
    public int ObtainedItemsCount { get; private init; }
    /// <summary>Play time in seconds, saved as a double (read only).</summary>
    public int PlaytimeOffset { get; private init; }
    /// <summary>Human Records: one byte per record number (bit 0 = found).</summary>
    public int RecordsOffset { get; private init; }
    /// <summary>Ancient Artifacts: one byte per row of the game's artifact table (bit 0 = found).</summary>
    public int ArtifactsOffset { get; private init; }
    /// <summary>Quests 0-800: two bytes per quest. Quests 801-1000 (Bubbly Basin) and 1001-1200 (Dazzling Decorations) have separate blocks.</summary>
    public int QuestsOffset { get; private init; }
    public int QuestsBubblyOffset { get; private init; }
    /// <summary>Quests 1001-1200, only in 3.0.0 saves (0 when the save has none).</summary>
    public int QuestsDazzlingOffset { get; private init; }
    /// <summary>True for the saves of game version 3.0.0 (Dazzling Decorations), which have its new items and quests.</summary>
    public bool HasDazzling => QuestsDazzlingOffset != 0;
    /// <summary>The quest numbers of this save version are 0 to QuestCount - 1.</summary>
    public int QuestCount { get; private init; }
    /// <summary>How many emotes the save keeps.</summary>
    public int ReactionCount { get; private init; }
    /// <summary>What residents wear (3.0.0 only, 0 when the save has none): 8 slots of 3 bytes per resident.</summary>
    public int AccessoriesOffset { get; private init; }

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
        0x02000258 => Version300,
        _ => throw new UnsupportedSaveVersionException(version),
    };
}

/// <summary>The file is a Pokopia save, but its version number is not one PokoHex knows (a newer game version, for example).</summary>
public sealed class UnsupportedSaveVersionException : IOException
{
    /// <summary>The version number written in the save header.</summary>
    public uint Version { get; }

    /// <summary>True when the number is higher than the newest one PokoHex supports (so it is probably from a newer game update).</summary>
    public bool IsNewer => Version > SaveLayout.Version300.Version;

    public UnsupportedSaveVersionException(uint version) : base("This save version is not supported.") => Version = version;
}
