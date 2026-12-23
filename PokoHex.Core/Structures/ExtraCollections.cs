using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

public enum ExtraCollection
{
    /// <summary>Every item of the game (the item list).</summary>
    Items,
    /// <summary>Human Records.</summary>
    Records,
    /// <summary>Ancient Artifacts: lost relics, fossils and treasure maps.</summary>
    Artifacts,
}

/// <summary>
/// The collections the Catalogue tab does not have: the item list, Human Records and Ancient Artifacts.
/// The save keeps one byte for each entry; bit 0 means found.
/// </summary>
public sealed class ExtraCollections(Memory<byte> obtained, Memory<byte> records, Memory<byte> artifacts)
{
    public const int RecordCount = 300;
    public const int ArtifactRows = 300;
    private const byte ObtainedValue = 0x43;
    private static readonly ushort[] RecordItems = ResourceUtil.GetBinaryResourceAsUshort("catalogue_records.bin");
    private static readonly ushort[] ArtifactTable = ResourceUtil.GetBinaryResourceAsUshort("catalogue_artifacts.bin");
    private static readonly Dictionary<int, string> Sections = new()
    {
        [1] = "Lost relic (large)", [2] = "Lost relic (small)", [3] = "Fossil", [8] = "Treasure map",
    };

    private static bool IsNamed(int item) => item > 0 && item < GameInfo.Strings.itemlist.Length && GameInfo.Strings.itemlist[item].Length != 0 &&
        (DazzlingItems.Enabled || !DazzlingItems.IsNew(item));
    private static readonly HashSet<int> WardrobeIds = [.. WardrobeInfo.Every.Select(z => (int)z.Id)];
    private static bool IsWardrobe(int item) => WardrobeIds.Contains(item);

    private static ushort ItemOf(ExtraCollection kind, int index) => kind switch
    {
        ExtraCollection.Items => (ushort)index,
        ExtraCollection.Records => (uint)index < RecordItems.Length ? RecordItems[index] : (ushort)0,
        _ => index * 2 < ArtifactTable.Length ? ArtifactTable[index * 2] : (ushort)0,
    };

    public static bool IsPublic(ExtraCollection kind, int index) => kind switch
    {
        ExtraCollection.Items => index > 0 && index < SaveLayout.MaxObtainedItemsCount && IsNamed(index) && !IsWardrobe(index),
        ExtraCollection.Records => index is > 0 and < RecordCount && IsNamed(ItemOf(kind, index)),
        _ => index is > 0 and < ArtifactRows && ItemOf(kind, index) != 0 && (DazzlingItems.Enabled || !DazzlingItems.IsNew(ItemOf(kind, index))),
    };

    public static string GetName(ExtraCollection kind, int index)
    {
        var item = ItemOf(kind, index);
        var name = IsNamed(item) ? GameInfo.Strings.itemlist[item] : $"Item {item}";
        if (kind != ExtraCollection.Artifacts)
            return name;
        var section = ArtifactTable[index * 2 + 1] & 0xFF;
        return Sections.TryGetValue(section, out var label) ? $"{name} ({label})" : name;
    }

    public static ItemInfo[] GetEntries(ExtraCollection kind)
    {
        var count = kind switch { ExtraCollection.Items => SaveLayout.MaxObtainedItemsCount, ExtraCollection.Records => RecordCount, _ => ArtifactRows };
        return [.. Enumerable.Range(1, count - 1).Where(i => IsPublic(kind, i)).Select(i => new ItemInfo((ushort)i, GetName(kind, i)))];
    }

    public bool IsFound(ExtraCollection kind, int index) => kind switch
    {
        ExtraCollection.Items => index < obtained.Length && obtained.Span[index] != 0,
        ExtraCollection.Records => (records.Span[index] & 1) != 0,
        _ => (artifacts.Span[index] & 1) != 0,
    };

    public int FoundCount(ExtraCollection kind) => GetEntries(kind).Count(z => IsFound(kind, z.Value));

    /// <summary>Marks one entry as found or not found.</summary>
    public void SetFound(ExtraCollection kind, int index, bool found)
    {
        if (!IsPublic(kind, index) || (kind == ExtraCollection.Items && index >= obtained.Length))
            throw new ArgumentException("Select a collection entry.");
        if (found)
        {
            Unlock(kind, [index]);
            return;
        }
        switch (kind)
        {
            case ExtraCollection.Items:
                obtained.Span[index] = 0;
                break;
            case ExtraCollection.Records:
                records.Span[index] &= 0xFE;
                break;
            default:
                artifacts.Span[index] &= 0xFE;
                break;
        }
    }

    /// <summary>Marks entries as found (all of them by default). Entries already found stay as they are. Returns how many changed.</summary>
    public int Unlock(ExtraCollection kind, IEnumerable<int>? indexes = null)
    {
        var ids = (indexes ?? GetEntries(kind).Select(z => (int)z.Value)).Where(i => IsPublic(kind, i) && (kind != ExtraCollection.Items || i < obtained.Length) && !IsFound(kind, i)).ToArray();
        foreach (var id in ids)
        {
            switch (kind)
            {
                case ExtraCollection.Items:
                    obtained.Span[id] = ObtainedValue;
                    break;
                case ExtraCollection.Records:
                    records.Span[id] |= 1;
                    break;
                default:
                    artifacts.Span[id] |= 1;
                    // The artifact is also an item of the item list.
                    var item = ItemOf(kind, id);
                    if (item < obtained.Length && obtained.Span[item] == 0)
                        obtained.Span[item] = ObtainedValue;
                    break;
            }
        }
        return ids.Length;
    }
}
