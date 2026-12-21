using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// What the program shows for the colors of an item: the translated names (the same words the game uses for its paint balloons),
/// the real color of each paint (read from the paint pictures of the program), and the drawing of the colors as bands
/// (one color fills it all, two colors share it in halves, three in thirds).
/// </summary>
public static class PaintColors
{
    private static readonly Dictionary<ushort, Color?> Known = [];

    /// <summary>The name of a paint color in the language of the program.</summary>
    public static string Name(int color)
    {
        var english = color == 0 ? "Default" : ItemPaintInfo.GetColorName(color);
        return Loc.T(english);
    }

    /// <summary>The colors of an item written out ("Beige / White"), in the language of the program. Empty when it has no color or pattern chosen.</summary>
    public static string Describe(Item item)
    {
        var paint = item.Paint;
        var count = item.PaintCount;
        if (item.IsEmpty || count == 0 || paint.Pattern == 0 && paint.Color1 == 0 &&
            (count < 2 || paint.Color2 == 0) && (count < 3 || paint.Color3 == 0))
            return string.Empty;
        string[] names =
        [
            paint.Pattern == 0 ? Name(paint.Color1) : Loc.F("Pattern {0}", paint.Pattern),
            Name(paint.Color2), Name(paint.Color3),
        ];
        return string.Join(" / ", names, 0, count);
    }

    /// <summary>The real color of paint number 1 to 18: the average of the middle of its picture. Null for "default" or when there is no picture.</summary>
    public static Color? ColorOf(ushort color)
    {
        if (Known.TryGetValue(color, out var found))
            return found;
        Color? result = null;
        if (PaintSprite.GetColor(color) is { } image)
        {
            using var bitmap = new Bitmap(image);
            long r = 0, g = 0, b = 0, n = 0;
            var x0 = bitmap.Width * 3 / 10;
            var x1 = bitmap.Width * 7 / 10;
            var y0 = bitmap.Height * 3 / 10;
            var y1 = bitmap.Height * 7 / 10;
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    if (pixel.A < 200)
                        continue;
                    r += pixel.R;
                    g += pixel.G;
                    b += pixel.B;
                    n++;
                }
            }
            if (n > 0)
                result = Color.FromArgb((int)(r / n), (int)(g / n), (int)(b / n));
        }
        Known[color] = result;
        return result;
    }

    /// <summary>The colors chosen for an item, one for each paint area it has (patterns and "default" have no color to show).</summary>
    public static IReadOnlyList<Color> Of(Item item)
    {
        if (item.IsEmpty || item.PaintCount == 0)
            return [];
        var paint = item.Paint;
        var ids = new[] { paint.Pattern == 0 ? paint.Color1 : (ushort)0, paint.Color2, paint.Color3 };
        var list = new List<Color>();
        for (var i = 0; i < item.PaintCount && i < 3; i++)
            if (ids[i] != 0 && ColorOf(ids[i]) is { } color)
                list.Add(color);
        return list;
    }

    /// <summary>Fills a place with the colors side by side: all of it for one, halves for two, thirds for three.</summary>
    public static void FillBands(Graphics g, Rectangle area, IReadOnlyList<Color> colors)
    {
        if (colors.Count == 0 || area.Width <= 0 || area.Height <= 0)
            return;
        for (var i = 0; i < colors.Count; i++)
        {
            var left = area.X + (area.Width * i / colors.Count);
            var right = area.X + (area.Width * (i + 1) / colors.Count);
            using var brush = new SolidBrush(colors[i]);
            g.FillRectangle(brush, left, area.Y, right - left, area.Height);
        }
    }

    /// <summary>The same, in the middle of a place.</summary>
    public static void DrawOutlinedCentered(Graphics g, string text, Font font, Rectangle area)
    {
        var size = g.MeasureString(text, font, 10000, StringFormat.GenericTypographic);
        DrawOutlined(g, text, font, new PointF(area.X + ((area.Width - size.Width) / 2f), area.Y + ((area.Height - font.GetHeight(g)) / 2f)));
    }

    /// <summary>Writes a text with a white outline, so it can be read over any color.</summary>
    public static void DrawOutlined(Graphics g, string text, Font font, PointF origin)
    {
        if (text.Length == 0)
            return;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        var em = g.DpiY * font.SizeInPoints / 72f;
        path.AddString(text, font.FontFamily, (int)font.Style, em, origin, StringFormat.GenericTypographic);
        using var pen = new Pen(Color.White, Math.Max(2.2f, em / 4f)) { LineJoin = LineJoin.Round };
        g.DrawPath(pen, path);
        using var brush = new SolidBrush(Color.FromArgb(30, 30, 30));
        g.FillPath(brush, path);
        g.Restore(state);
    }
}
