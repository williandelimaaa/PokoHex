using System.Collections.Generic;
using System.Drawing;
using System.Resources;
using PokoHex.Core;

namespace PokoHex;

public static class VillagerSprite
{
    private static readonly ResourceManager Resources = new("PokoHex.Properties.Resources", typeof(VillagerSprite).Assembly);
    private static readonly Dictionary<ushort, Image?> VillagerImages = new();

    /// <summary>Portrait numbers from this value on are menu sprites of the 3.0.0 residents (the value minus this is the national Pokédex number).</summary>
    private const int NewPortraitBase = 10000;

    private static Image? LoadNew(int dex)
    {
        using var stream = typeof(VillagerSprite).Assembly.GetManifestResourceStream($"PokoHex.VillagerNew.villager_new_{dex:0000}.png");
        if (stream == null)
            return null;
        using var original = Image.FromStream(stream);
        return new Bitmap(original);
    }

    public static Image? GetVillagerSprite(int index)
    {
        var portrait = VillagerInfo.GetPortrait(index);
        if (portrait == 0)
            return null;
        if (VillagerImages.TryGetValue(portrait, out var image))
            return image;
        image = portrait >= NewPortraitBase ? LoadNew(portrait - NewPortraitBase) : Resources.GetObject($"villager_{portrait:0000}") as Image;
        VillagerImages.Add(portrait, image);
        return image;
    }
}
