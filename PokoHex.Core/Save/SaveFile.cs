using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Core;

public sealed class SaveFile
{
    private const uint Magic = 0x31227687;
    private static readonly UTF8Encoding Encoding = new(false, true);
    private readonly byte[] Original;
    private readonly byte[] OriginalData;
    public byte[] Data { get; }
    public SaveLayout Layout { get; }
    public Item[] Inventory { get; }
    public Villager[] Villagers { get; }
    public PlayerAbilities? Abilities { get; }
    public FunctionFlags? Flags { get; }
    public PhotoHistory? Photos { get; }
    public PhotoStyleHistory? PhotoStyles { get; }
    public Catalogue? Catalogue { get; }
    public Wardrobe? Wardrobe { get; }
    public ExtraCollections? Collections { get; }
    public QuestLog? Quests { get; }
    /// <summary>What the residents wear (3.0.0 saves only).</summary>
    public ResidentAccessories? Accessories { get; }
    public bool IsEdited => !Data.AsSpan().SequenceEqual(OriginalData);

    private SaveFile(byte[] original, byte[] data, SaveLayout layout)
    {
        Original = original;
        OriginalData = (byte[])data.Clone();
        Data = data;
        Layout = layout;
        Inventory = Enumerable.Range(0, layout.InventoryCount)
            .Select(i => new Item(Data.AsMemory(layout.InventoryOffset + (i * Item.SIZE), Item.SIZE),
                layout.PaintEditable,
                layout.ObtainedItemsOffset != 0 ? Data.AsMemory(layout.ObtainedItemsOffset, layout.ObtainedItemsCount) : default)).ToArray();
        Villagers = Enumerable.Range(0, layout.VillagerCount)
            .Select(i => new Villager(i, Data.AsMemory(i * Villager.SIZE, Villager.SIZE),
                Data.AsMemory(layout.VillagerHomeOffset + (i * VillagerHome.SIZE), VillagerHome.SIZE))).ToArray();
        if (layout.AccessoriesOffset != 0 && layout.VillagerCount != 0)
            Accessories = new ResidentAccessories(Data.AsMemory(layout.AccessoriesOffset, layout.VillagerCount * ResidentAccessories.Size), layout.VillagerCount);
        if (layout.FunctionFlagsOffset != 0)
            Flags = new FunctionFlags(Data.AsMemory(layout.FunctionFlagsOffset, FunctionFlags.SIZE));
        if (layout.PhotoHistoryOffset != 0)
            Photos = new PhotoHistory(Data.AsMemory(layout.PhotoHistoryOffset, PhotoHistory.SIZE));
        if (layout.PhotoStyleOffset != 0)
            PhotoStyles = new PhotoStyleHistory(Data.AsMemory(layout.PhotoStyleOffset, PhotoStyleHistory.SIZE));
        if (layout.PokedexOffset != 0)
            Catalogue = new Catalogue(Data.AsMemory(layout.PokedexOffset, Catalogue.PokedexCount),
                Data.AsMemory(layout.HabitatOffset, Catalogue.HabitatCount * Catalogue.HabitatSize),
                Data.AsMemory(layout.RecipeOffset, Catalogue.RecipeCount * Catalogue.RecipeSize),
                Data.AsMemory(layout.CookingOffset, Catalogue.CookingCount));
        if (layout.ObtainedItemsOffset != 0)
        {
            var obtained = Data.AsMemory(layout.ObtainedItemsOffset, layout.ObtainedItemsCount);
            // The outfit and hairstyle numbers stayed the same in 3.0.0 (2400-2429 and 2460-2476); the numbers around them
            // became ordinary items (stickers, position markers...), which is why only the numbers of WardrobeInfo count.
            Wardrobe = new Wardrobe(obtained);
            Collections = new ExtraCollections(obtained, Data.AsMemory(layout.RecordsOffset, ExtraCollections.RecordCount),
                Data.AsMemory(layout.ArtifactsOffset, ExtraCollections.ArtifactRows));
        }
        if (layout.PlayerAbilitiesOffset != 0)
            Abilities = new PlayerAbilities(Data.AsMemory(layout.PlayerAbilitiesOffset, PlayerAbilities.GetSize(layout.ReactionCount)),
                Data.AsMemory(layout.FunctionFlagsOffset, FunctionFlags.SIZE), layout.ReactionCount);
        if (layout.QuestsOffset != 0)
            Quests = new QuestLog(Data.AsMemory(layout.QuestsOffset, (layout.QuestsDazzlingOffset != 0 ? layout.QuestsDazzlingOffset : layout.QuestsBubblyOffset) - layout.QuestsOffset + (2 * 201)),
                layout.QuestsOffset, layout.QuestsBubblyOffset, layout.QuestsDazzlingOffset, layout.QuestCount, Flags, Abilities, Data.AsMemory(layout.RecipeOffset, Catalogue.RecipeCount * Catalogue.RecipeSize));
    }

    /// <summary>Marks an item as obtained in the Collection, like the game does for the first copy of an item.</summary>
    public void MarkObtained(ushort itemId)
    {
        if (Layout.ObtainedItemsOffset == 0 || itemId == 0 || itemId >= Layout.ObtainedItemsCount)
            return;
        if (Data[Layout.ObtainedItemsOffset + itemId] == 0)
            Data[Layout.ObtainedItemsOffset + itemId] = 0x43;
    }

    /// <summary>True when the Collection of the save already has the item as obtained (false when the save does not keep that).</summary>
    public bool IsObtained(ushort itemId) =>
        Layout.ObtainedItemsOffset != 0 && itemId != 0 && itemId < Layout.ObtainedItemsCount && Data[Layout.ObtainedItemsOffset + itemId] != 0;

    /// <summary>Play time in seconds, or null when this save version does not have it. Read only.</summary>
    public double? PlaySeconds
    {
        get
        {
            if (Layout.PlaytimeOffset == 0)
                return null;
            var value = BitConverter.ToDouble(Data, Layout.PlaytimeOffset);
            return value is >= 0 and < 3.6e7 ? value : null;
        }
    }

    public bool LifeCoinsEditable => Layout.LifeCoinsOffset != 0;

    public int LifeCoins
    {
        get => LifeCoinsEditable ? ReadInt32LittleEndian(Data.AsSpan(Layout.LifeCoinsOffset)) : 0;
        set
        {
            if (!LifeCoinsEditable)
                throw new InvalidOperationException("Life Coin editing is not available.");
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            WriteInt32LittleEndian(Data.AsSpan(Layout.LifeCoinsOffset), value);
        }
    }

    public string PlayerName
    {
        get => ReadName(GetNameOffset());
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl))
                throw new ArgumentException("Enter a name without control characters.");
            var bytes = Encoding.GetBytes(value);
            if (bytes.Length >= Layout.PlayerNameSize)
                throw new ArgumentException($"The name must fit in {Layout.PlayerNameSize - 1} UTF-8 bytes.");

            var old = PlayerName;
            for (int i = 0; i < Layout.PlayerNameCount; i++)
            {
                var offset = Layout.PlayerNameOffset + (i * Layout.PlayerNameSize);
                if (ReadName(offset) != old)
                    continue;
                var dest = Data.AsSpan(offset, Layout.PlayerNameSize);
                dest.Clear();
                bytes.CopyTo(dest);
            }
        }
    }

    private int GetNameOffset()
    {
        for (int i = 0; i < Layout.PlayerNameCount; i++)
        {
            var offset = Layout.PlayerNameOffset + (i * Layout.PlayerNameSize);
            if (Data[offset] != 0)
                return offset;
        }
        return Layout.PlayerNameOffset;
    }

    private string ReadName(int offset)
    {
        var data = Data.AsSpan(offset, Layout.PlayerNameSize);
        var end = data.IndexOf((byte)0);
        if (end < 0)
            throw new InvalidDataException("The player name is not terminated.");
        return Encoding.GetString(data[..end]);
    }

    public static SaveFile Read(byte[] data)
    {
        if (data.Length < 0x130 || ReadUInt32LittleEndian(data) != Magic)
            throw new InvalidDataException("This is not a supported common save file.");
        var layout = SaveLayout.GetLayout(ReadUInt32LittleEndian(data.AsSpan(4)));
        if (ReadUInt32LittleEndian(data.AsSpan(8)) != 0x40001)
            throw new InvalidDataException("This save version is not supported.");
        var length = ReadInt32LittleEndian(data.AsSpan(0x10));
        if (length <= layout.HeaderSize || length > data.Length)
            throw new InvalidDataException("The compressed save length is invalid.");

        using var input = new MemoryStream(data, layout.HeaderSize, length - layout.HeaderSize, false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        var raw = new byte[layout.DataSize];
        zlib.ReadExactly(raw);
        if (zlib.ReadByte() != -1)
            throw new InvalidDataException("The common save layout is not supported.");
        var result = new SaveFile((byte[])data.Clone(), raw, layout);
        _ = result.PlayerName;
        return result;
    }

    public byte[] Write()
    {
        if (!IsEdited)
            return (byte[])Original.Clone();

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, true))
            zlib.Write(Data);
        var length = checked(Layout.HeaderSize + (int)compressed.Length);
        // Keep the original file capacity when compression shrinks. The header already records the active length
        var result = new byte[Math.Max(length, Original.Length)];
        Original.AsSpan(0, Layout.HeaderSize).CopyTo(result);
        compressed.GetBuffer().AsSpan(0, (int)compressed.Length).CopyTo(result.AsSpan(Layout.HeaderSize));
        WriteInt32LittleEndian(result.AsSpan(0x10), length);
        return result;
    }
}
