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
        if (icon == 0)
            return Unknown ??= DrawUnknown();
        if (ItemImages.TryGetValue(icon, out var image))
            return image;
        image = Resources.GetObject($"item_{icon:0000}") as Image;
        ItemImages.Add(icon, image);
        return image;
    }
}
