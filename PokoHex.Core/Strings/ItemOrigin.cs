using System.Collections.Generic;

namespace PokoHex.Core;

/// <summary>Which part of the game an item belongs to, for the "Origin" filter of the item search.</summary>
public enum ItemOriginKind
{
    /// <summary>The game as it came, with the updates that are not an event or an expansion.</summary>
    Base = 0,
    Event = 1,
    BubblyBasin = 2,
    DazzlingDecorations = 3,
}

/// <summary>
/// Event and Bubbly Basin items. The lists are the ones of PokopiaDex (pokopiadex.com/items/event and /items/bubbly), which only gives
/// names, so every item of the game with that name is on the list. Everything that is new in 3.0.0 and not an event item is Dazzling
/// Decorations; everything else is the base game.
/// </summary>
public static class ItemOrigin
{
    private static readonly Dictionary<ushort, ItemOriginKind> Table = Read();

    public static ItemOriginKind Of(int id)
    {
        if (id is > 0 and <= ushort.MaxValue && Table.TryGetValue((ushort)id, out var kind))
            return kind;
        return DazzlingItems.IsNew(id) ? ItemOriginKind.DazzlingDecorations : ItemOriginKind.Base;
    }

    private static Dictionary<ushort, ItemOriginKind> Read()
    {
        var result = new Dictionary<ushort, ItemOriginKind>();
        foreach (var line in ResourceUtil.GetDataLines("item_origin"))
        {
            var parts = line.Split(';');
            if (parts.Length == 2 && ushort.TryParse(parts[0], out var id))
                result[id] = parts[1].Trim() == "E" ? ItemOriginKind.Event : ItemOriginKind.BubblyBasin;
        }
        return result;
    }
}
