using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Resources;
using PokoHex.Core;

namespace PokoHex;

public static class ItemSprite
{
    private static readonly ResourceManager Resources = new("PokoHex.Properties.Resources", typeof(ItemSprite).Assembly);
    private static readonly Dictionary<ushort, Image?> ItemImages = new();

    private static Image? Unknown;
    private static readonly Dictionary<string, Image?> DazzlingImages = new();

    /// <summary>
    /// The picture of an item that came with 3.0.0 (Dazzling Decorations): its own picture when there is one, and the Dazzling Decorations
    /// logo when there is none. Both are small copies kept inside the program.
    /// </summary>
    private static Image? GetDazzlingSprite(ushort id)
    {
        var key = DazzlingItems.GetImageName(id) ?? string.Empty;
        if (DazzlingImages.TryGetValue(key, out var image))
            return image;
        image = key.Length == 0 ? null : LoadEmbedded($"PokoHex.DazzlingItem.{key}.png");
        image ??= DazzlingLogo;
        DazzlingImages.Add(key, image);
        return image;
    }

    /// <summary>The Dazzling Decorations logo, for the items, clothes and habitats of the pass that have no picture.</summary>
    public static Image? DazzlingLogo => DazzlingLogoCache ??= LoadEmbedded("PokoHex.Brand.dazzling-logo.png");
    private static Image? DazzlingLogoCache;

    private static Image? LoadEmbedded(string name)
    {
        try
        {
            using var stream = typeof(ItemSprite).Assembly.GetManifestResourceStream(name);
            if (stream == null)
                return null;
            // A copy, because a picture loaded from a stream needs the stream to stay open.
            using var original = Image.FromStream(stream);
            return new Bitmap(original);
        }
        catch (Exception ex) when (ex is ArgumentException or System.IO.IOException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }

    private static readonly Dictionary<ushort, Image?> SeedImages = new();

    /// <summary>
    /// A seed that has no picture of its own: the picture of the plant it grows, with a small green leaf in the lower left corner so it
    /// can be told apart from the plant itself. The sprout is drawn here, when the picture is needed; no picture file is changed.
    /// </summary>
    private static Image? GetSeedSprite(ushort id)
    {
        if (SeedImages.TryGetValue(id, out var cached))
            return cached;
        Image? result = null;
        var plant = ItemInfo.GetSeedPlant(id);
        if (plant != 0 && Resources.GetObject($"item_{plant:0000}") is Image baseImage)
            result = WithSprout(baseImage);
        SeedImages.Add(id, result);
        return result;
    }

    private static Image? SeedLeafCache;
    private static Image? SeedLeaf => SeedLeafCache ??= LoadEmbedded("PokoHex.Brand.seed-leaf.png");

    private static Bitmap WithSprout(Image plant)
    {
        var bitmap = new Bitmap(plant.Width, plant.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(plant, 0, 0, plant.Width, plant.Height);
        if (SeedLeaf is not { } leaf)
            return bitmap;

        // The little leaf, with its own proportions, in the lower left corner.
        var height = Math.Max(10f, Math.Min(plant.Width, plant.Height) * 0.40f);
        var width = height * leaf.Width / leaf.Height;
        g.DrawImage(leaf, plant.Width * 0.01f, plant.Height - height - (plant.Height * 0.01f), width, height);
        return bitmap;
    }

    /// <summary>Items that have no picture of their own show a gray question mark.</summary>
    private static Bitmap DrawUnknown()
    {
        var bitmap = new Bitmap(72, 72);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var fill = new SolidBrush(Color.FromArgb(225, 225, 228));
        using var edge = new Pen(Color.FromArgb(170, 170, 176), 3f);
        g.FillEllipse(fill, 6, 6, 60, 60);
        g.DrawEllipse(edge, 6, 6, 60, 60);
        using var font = new Font("Segoe UI", 34f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var text = new SolidBrush(Color.FromArgb(120, 120, 128));
        g.DrawString("?", font, text, new RectangleF(0, 3, 72, 72), format);
        return bitmap;
    }

    public static Image? GetItemSprite(ushort id)
    {
        if (id == 0)
            return null;
        var icon = ItemInfo.GetMenuIcon(id);
        if (icon == 0 && DazzlingItems.IsNew(id))
            return GetDazzlingSprite(id) ?? (Unknown ??= DrawUnknown());
        if (icon == 0 && GetSeedSprite(id) is { } seed)
            return seed;
        if (icon == 0)
            return Unknown ??= DrawUnknown();
        if (ItemImages.TryGetValue(icon, out var image))
            return image;
        image = Resources.GetObject($"item_{icon:0000}") as Image;
        ItemImages.Add(icon, image);
        return image;
    }
}
