using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>The groupings of one item for the Library tab (all in English; the tab translates them).</summary>
public sealed record ItemTag(
    ushort Id, bool Internal, bool NoPicture, bool Unnamed,
    string Category, string Part, string Material, string Shape, string Piece, string Set, string Function,
    IReadOnlyList<string> Rooms, string Nature, string Series, string Pokemon, string Color1, string Color2, ushort Family)
{
    /// <summary>The item is shown in the Library by default: not an internal item and with a picture (or the Dazzling logo).</summary>
    public bool Visible => !Internal && !NoPicture;

    /// <summary>The picture colors (the main one and, when there is one, the second).</summary>
    public IEnumerable<string> Colors => Color2.Length != 0 ? [Color1, Color2] : Color1.Length != 0 ? [Color1] : [];
}

/// <summary>
/// The groupings the Library tab uses to find items (part of a building, material, style, room, color and so on). They were made from the item
/// names, the official categories and the item pictures (file item_tags.txt), so they are the same in every language. Some may be wrong:
/// an item that no rule recognised has no value in that grouping.
/// </summary>
public static class ItemTags
{
    private static readonly Dictionary<ushort, ItemTag> Table = Read();

    public static IEnumerable<ItemTag> All => Table.Values;

    public static ItemTag? Get(int id) => id is > 0 and <= ushort.MaxValue && Table.TryGetValue((ushort)id, out var tag) ? tag : null;

    private static Dictionary<ushort, ItemTag> Read()
    {
        var result = new Dictionary<ushort, ItemTag>();
        foreach (var line in ResourceUtil.GetDataLines("item_tags"))
        {
            if (line.Length == 0 || line[0] == '#')
                continue;
            var p = line.Split(';');
            if (p.Length < 16 || !ushort.TryParse(p[0], out var id))
                continue;
            string V(int i) => p[i] == "-" ? string.Empty : p[i];
            var rooms = V(9).Length == 0 ? [] : V(9).Split(',', StringSplitOptions.RemoveEmptyEntries);
            ushort.TryParse(p[15], out var family);
            result[id] = new ItemTag(id, p[1].Contains('I'), p[1].Contains('N'), p[1].Contains('U'),
                V(2), V(3), V(4), V(5), V(6), V(7), V(8), rooms, V(10), V(11), V(12), V(13), V(14), family);
        }
        return result;
    }

    /// <summary>The ids of the items of the same family (the same thing in other colors or sizes), the first being the family's own number. Empty when it has no family.</summary>
    public static IReadOnlyList<ushort> FamilyOf(ushort id)
    {
        var tag = Get(id);
        if (tag == null || tag.Family == 0)
            return [];
        return Families.TryGetValue(tag.Family, out var list) ? list : [];
    }

    private static readonly Dictionary<ushort, List<ushort>> Families = Table.Values.Where(z => z.Family != 0 && z.Visible)
        .GroupBy(z => z.Family).ToDictionary(z => z.Key, z => z.Select(x => x.Id).OrderBy(x => x).ToList());
}
