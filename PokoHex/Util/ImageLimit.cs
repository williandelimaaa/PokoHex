using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// One rule for every picture of the game shown by the program: it keeps its own proportions (never stretched) and it is never
/// drawn much bigger than the picture really is (the game's pictures are small, so a big copy would be blurry and crooked).
/// </summary>
public static class ImageLimit
{
    /// <summary>The most a picture is magnified: 1.5 times its real size.</summary>
    public const float MaxZoom = 1.5f;

    /// <summary>The picture, as big as the room allows within the limit, keeping its proportions and centered in the room.</summary>
    public static Rectangle Fit(Size source, Rectangle room, float maxZoom = MaxZoom)
    {
        if (source.Width <= 0 || source.Height <= 0 || room.Width <= 0 || room.Height <= 0)
            return Rectangle.Empty;
        var scale = Math.Min(Math.Min((float)room.Width / source.Width, (float)room.Height / source.Height), maxZoom);
        var w = Math.Max(1, (int)Math.Round(source.Width * scale));
        var h = Math.Max(1, (int)Math.Round(source.Height * scale));
        return new Rectangle(room.X + ((room.Width - w) / 2), room.Y + ((room.Height - h) / 2), w, h);
    }

    /// <summary>Same as <see cref="Fit(Size, Rectangle, float)"/>, for boxes in fractions of a pixel.</summary>
    public static RectangleF Fit(Size source, RectangleF room, float maxZoom = MaxZoom)
    {
        if (source.Width <= 0 || source.Height <= 0 || room.Width <= 0 || room.Height <= 0)
            return RectangleF.Empty;
        var scale = Math.Min(Math.Min(room.Width / source.Width, room.Height / source.Height), maxZoom);
        var w = source.Width * scale;
        var h = source.Height * scale;
        return new RectangleF(room.X + ((room.Width - w) / 2f), room.Y + ((room.Height - h) / 2f), w, h);
    }
}

/// <summary>A picture box that shows its picture with <see cref="ImageLimit"/>: proportions kept, never magnified too much.</summary>
public class LimitedPictureBox : PictureBox
{
    /// <summary>
    /// When above 0, the height this box asks for in a table row that sizes itself. Without it, a picture box asks for the size of its
    /// picture, and a big picture would make the row (and the buttons under it) very tall.
    /// </summary>
    public int PreferredHeight { get; set; }

    public override Size GetPreferredSize(Size proposedSize) =>
        PreferredHeight > 0 ? new Size(0, PreferredHeight) : base.GetPreferredSize(proposedSize);

    protected override void OnPaint(PaintEventArgs pe)
    {
        if (Image == null || SizeMode != PictureBoxSizeMode.Zoom)
        {
            base.OnPaint(pe);
            return;
        }
        var g = pe.Graphics;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var target = ImageLimit.Fit(Image.Size, ClientRectangle);
        if (!target.IsEmpty)
            g.DrawImage(Image, target);
    }
}
