using System;
using System.Collections.Generic;
using System.Drawing;
using System.Resources;
using PokoHex.Core;

namespace PokoHex;

public static class CatalogueSprite
{
    private static readonly ResourceManager Resources = new("PokoHex.Properties.Resources", typeof(CatalogueSprite).Assembly);
    private static readonly Image? Habitat = Resources.GetObject("catalogue_habitat") as Image;

    private static readonly Dictionary<int, Image?> HabitatPictures = [];

    /// <summary>The picture of a habitat (from the game), or the generic habitat icon when there is none.</summary>
    private static Image? GetHabitat(int index)
    {
        if (HabitatPictures.TryGetValue(index, out var cached))
            return cached ?? FallbackHabitat(index);
        Image? picture = null;
        try
        {
            using var stream = typeof(CatalogueSprite).Assembly.GetManifestResourceStream($"PokoHex.Habitat.habitat_{index:D4}.jpg");
            if (stream != null)
            {
                using var loaded = new Bitmap(stream);
                picture = new Bitmap(loaded);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or System.IO.IOException)
        {
            picture = null;
        }
        HabitatPictures[index] = picture;
        return picture ?? FallbackHabitat(index);
    }

    /// <summary>Habitats from the 3.0.0 update that have no picture show the Dazzling Decorations logo.</summary>
    private static Image? FallbackHabitat(int index) => index >= CatalogueInfo.FirstNewHabitat ? ItemSprite.DazzlingLogo ?? Habitat : Habitat;

    public static Image? GetSprite(CatalogueType type, int index) => type switch
    {
        CatalogueType.Pokedex => VillagerSprite.GetVillagerSprite(CatalogueInfo.GetResident(index)),
        CatalogueType.Habitats => GetHabitat(index),
        CatalogueType.Crafting or CatalogueType.Cooking => ItemSprite.GetItemSprite(CatalogueInfo.GetItem(type, index)),
        _ => null,
    };
}
