using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The pictures of the outfits and hairstyles (the game's own icons, taken with the Pokopia-Editor project's extraction tool from a game dump;
/// see the credits). They are inside the program and are found by the English name of the outfit or hairstyle.
/// </summary>
public static class WardrobeIcons
{
    private static readonly Dictionary<string, Image?> Cache = [];

    public static Image? Get(WardrobeEntry entry)
    {
        var name = (entry.IsHairstyle ? "hair_" : "outfit_") + Regex.Replace(entry.Name.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
        if (Cache.TryGetValue(name, out var cached))
            return cached ?? (entry.Dazzling ? ItemSprite.DazzlingLogo : null);
        Image? picture = null;
        try
        {
            using var stream = typeof(WardrobeIcons).Assembly.GetManifestResourceStream($"PokoHex.Wardrobe.{name}.png");
            if (stream != null)
            {
                using var loaded = new Bitmap(stream);
                picture = new Bitmap(loaded);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            picture = null;
        }
        Cache[name] = picture;
        return picture ?? (entry.Dazzling ? ItemSprite.DazzlingLogo : null);
    }
}
