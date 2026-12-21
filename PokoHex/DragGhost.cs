using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// The picture that follows the mouse while items are dragged: the mouse "holds" the item's own picture (up to three, stacked, with the amount
/// when more were picked), a little "+" when Ctrl makes it a copy, and a faded one when it cannot be dropped where the mouse is.
/// It is made as a mouse pointer, so it works over every part of the program, and over the other windows too.
/// </summary>
public sealed class DragGhost : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public bool IsIcon;
        public int HotspotX;
        public int HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    private readonly List<Image> Pictures;
    private readonly int Count;
    private readonly int PictureSize;
    private readonly Dictionary<DragDropEffects, (Cursor Cursor, IntPtr Handle)> Cache = [];

    private DragGhost(List<Image> pictures, int count, int pictureSize)
    {
        Pictures = pictures;
        Count = count;
        PictureSize = pictureSize;
    }

    /// <summary>Makes the ghost for the rows being dragged. The picture of a row is the first picture found in its cells.</summary>
    public static DragGhost Create(IReadOnlyList<DataGridViewRow> rows, int pictureSize)
    {
        var pictures = new List<Image>();
        foreach (var row in rows)
        {
            foreach (DataGridViewCell cell in row.Cells)
            {
                if (cell.Value is Image image)
                {
                    pictures.Add(image);
                    break;
                }
            }
            if (pictures.Count == 3)
                break;
        }
        return new DragGhost(pictures, rows.Count, Math.Clamp(pictureSize, 32, 96));
    }

    /// <summary>Call it from the OnGiveFeedback of the control that started the drag.</summary>
    public void Feedback(GiveFeedbackEventArgs e)
    {
        var effect = e.Effect & (DragDropEffects.Copy | DragDropEffects.Move);
        if (effect == (DragDropEffects.Copy | DragDropEffects.Move))
            effect = DragDropEffects.Move;
        if (e.Effect == DragDropEffects.None)
            effect = DragDropEffects.None;
        if (!Cache.TryGetValue(effect, out var made))
        {
            made = Make(effect);
            Cache[effect] = made;
        }
        if (made.Handle == IntPtr.Zero)
            return;
        e.UseDefaultCursors = false;
        Cursor.Current = made.Cursor;
    }

    private (Cursor, IntPtr) Make(DragDropEffects effect)
    {
        if (Pictures.Count == 0)
            return (Cursors.Default, IntPtr.Zero);
        var step = Math.Max(6, PictureSize / 7);
        var stack = Pictures.Count - 1;
        var side = PictureSize + (step * stack) + 10;
        using var bitmap = new Bitmap(side, side, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            var alpha = effect == DragDropEffects.None ? 0.35f : 0.92f;
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
            // The first picture is the one in front: it is drawn last, at the top left.
            for (var i = Pictures.Count - 1; i >= 0; i--)
            {
                var picture = Pictures[i];
                var box = ImageLimit.Fit(picture.Size, new Rectangle(4 + (step * i), 4 + (step * i), PictureSize, PictureSize));
                g.DrawImage(picture, box, 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, attributes);
            }

            if (Count > 1)
            {
                using var font = new Font(SystemFonts.DefaultFont.FontFamily, Math.Clamp(PictureSize * 0.22f, 8f, 14f), FontStyle.Bold, GraphicsUnit.Pixel);
                var text = Count.ToString();
                var measured = g.MeasureString(text, font);
                var label = new Rectangle((int)(side - measured.Width - 8), (int)(side - measured.Height - 4), (int)measured.Width + 5, (int)measured.Height - 1);
                using var path = Rounded(label, 4);
                using var back = new SolidBrush(Color.FromArgb(220, 25, 25, 30));
                g.FillPath(back, path);
                g.DrawString(text, font, Brushes.White, label.X + 1, label.Y - 1);
            }

            if (effect == DragDropEffects.Copy)
            {
                var badge = new Rectangle(0, 0, 18, 18);
                using var green = new SolidBrush(Color.FromArgb(16, 124, 16));
                using var white = new Pen(Color.White, 2.4f);
                g.FillEllipse(green, badge);
                g.DrawEllipse(white, badge.X + 1, badge.Y + 1, badge.Width - 2, badge.Height - 2);
                g.DrawLine(white, 9, 4.5f, 9, 13.5f);
                g.DrawLine(white, 4.5f, 9, 13.5f, 9);
            }
        }

        // The mouse holds the picture by its middle.
        var hotspot = 4 + (PictureSize / 2);
        var icon = bitmap.GetHicon();
        try
        {
            if (!GetIconInfo(icon, out var info))
                return (Cursors.Default, IntPtr.Zero);
            try
            {
                info.IsIcon = false;
                info.HotspotX = hotspot;
                info.HotspotY = hotspot;
                var handle = CreateIconIndirect(ref info);
                return handle == IntPtr.Zero ? (Cursors.Default, IntPtr.Zero) : (new Cursor(handle), handle);
            }
            finally
            {
                DeleteObject(info.Mask);
                DeleteObject(info.Color);
            }
        }
        finally
        {
            DestroyIcon(icon);
        }
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        foreach (var (cursor, handle) in Cache.Values)
        {
            if (handle != IntPtr.Zero)
            {
                cursor.Dispose();
                DestroyIcon(handle);
            }
        }
        Cache.Clear();
    }
}
