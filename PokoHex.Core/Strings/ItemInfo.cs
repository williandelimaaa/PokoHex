using System.Collections.Generic;

namespace PokoHex.Core;

public sealed record ItemInfo(ushort Value, string Text)
{
    private static readonly ushort[] ItemMenuIcons = ResourceUtil.GetBinaryResourceAsUshort("item_menuicon.bin");

    /// <summary>What lists and boxes show for the item: just the name. The number is still searchable, but not shown.</summary>
    public string Display => Text;

    public static ushort GetMenuIcon(ushort id) => id < ItemMenuIcons.Length ? ItemMenuIcons[id] : (ushort)0;

    private static readonly Dictionary<ushort, ushort> SeedPlants = ReadSeedPlants();

    /// <summary>
    /// For a seed that has no picture of its own: the number of the picture of the plant it grows (read from the game's item table), or 0.
    /// </summary>
    public static ushort GetSeedPlant(ushort id) => SeedPlants.TryGetValue(id, out var plant) ? plant : (ushort)0;

    private static Dictionary<ushort, ushort> ReadSeedPlants()
    {
        var result = new Dictionary<ushort, ushort>();
        foreach (var line in ResourceUtil.GetDataLines("seed_sprites"))
        {
            var parts = line.Split(';');
            if (parts.Length == 2 && ushort.TryParse(parts[0], out var id) && ushort.TryParse(parts[1], out var plant))
                result[id] = plant;
        }
        return result;
    }
}
