using System;
using System.Collections.Generic;

namespace PokoHex.Core;

/// <summary>
/// The items that came with game version 3.0.0 (the Dazzling Decorations pass). The list was read from the game's own item table of
/// 3.0.0 and compared with 2.0.1: these numbers had no item before. They only exist in 3.0.0 saves.
/// </summary>
public static class DazzlingItems
{
    private static readonly Dictionary<ushort, string> Table = Read();

    /// <summary>True while a 3.0.0 save is open: only then the new items are offered in lists.</summary>
    public static bool Enabled { get; set; }

    /// <summary>The emotes, Photo Ops and photo frames that came with 3.0.0. They only show while a 3.0.0 save is open.</summary>
    public static bool IsNewReaction(int index) => index is >= 97 and <= 106;
    public static bool IsNewPhotoOp(int index) => index is >= 74 and <= 80;
    public static bool IsNewPhotoFrame(int index) => index == 28 || index is >= 32 and <= 38;

    public static int Count => Table.Count;
    public static bool IsNew(int id) => id is > 0 and <= ushort.MaxValue && Table.ContainsKey((ushort)id);

    /// <summary>The name of the picture of the item (without extension), or null when the item has no picture of its own.</summary>
    public static string? GetImageName(int id) =>
        id is > 0 and <= ushort.MaxValue && Table.TryGetValue((ushort)id, out var name) && name.Length != 0 ? name : null;

    private static Dictionary<ushort, string> Read()
    {
        var result = new Dictionary<ushort, string>();
        foreach (var line in ResourceUtil.GetDataLines("dazzling_items"))
        {
            var parts = line.Split(';');
            if (parts.Length == 2 && ushort.TryParse(parts[0], out var id))
                result[id] = parts[1].Trim();
        }
        return result;
    }
}
