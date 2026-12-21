using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The moves (or reactions) shown as square tiles with a big picture, instead of a list. A tile that is not learned yet is faded.
/// It uses the colors of Windows, so it follows the light and dark look of the program.
/// </summary>
public sealed class AbilityTiles : ScrollableControl
{
    public sealed record Tile(AbilityInfo Entry, Image? Icon, bool Learned);

    private const int TileWidth = 112;
    private const int TileHeight = 124;
    private const int Gap = 8;
    private const int IconSize = 64;

    private List<Tile> Items = [];
    private int SelectedIndex = -1;
    private int HoverIndex = -1;
    private int DownIndex = -1;
    private Point DownPoint;

    public AbilityInfo? SelectedEntry => SelectedIndex >= 0 && SelectedIndex < Items.Count ? Items[SelectedIndex].Entry : null;

    /// <summary>Raised when another tile is chosen.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Raised when the mouse drags a tile away (to drop it on the wheel).</summary>
    public event Action<AbilityInfo>? TileDragged;

    public AbilityTiles()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        DoubleBuffered = true;
        TabStop = true;
        AutoScroll = true;
        BackColor = SystemColors.Window;
    }

    /// <summary>Shows the tiles. Keeps the chosen move when it is still there.</summary>
    public void SetItems(IEnumerable<Tile> tiles)
    {
        var keep = SelectedEntry?.Value;
        Items = [.. tiles];
        SelectedIndex = keep == null ? (Items.Count > 0 ? 0 : -1) : Items.FindIndex(z => z.Entry.Value == keep);
        if (SelectedIndex < 0 && Items.Count > 0)
            SelectedIndex = 0;
        UpdateScroll();
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Updates the learned marks without changing the order or the chosen tile.</summary>
    public void SetLearned(Func<AbilityInfo, bool> learned)
    {
        for (int i = 0; i < Items.Count; i++)
            Items[i] = Items[i] with { Learned = learned(Items[i].Entry) };
        Invalidate();
    }

    private int Columns => Math.Max(1, (ClientSize.Width - Gap) / (TileWidth + Gap));

    private void UpdateScroll()
    {
        var rows = (Items.Count + Columns - 1) / Columns;
        AutoScrollMinSize = new Size(0, Gap + (rows * (TileHeight + Gap)));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScroll();
        Invalidate();
    }

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        Invalidate();
    }

    private Rectangle TileRect(int index)
    {
        var columns = Columns;
        // The tiles are centered when there is room left over at the sides.
        var left = Math.Max(Gap, (ClientSize.Width - ((columns * (TileWidth + Gap)) - Gap)) / 2);
        return new Rectangle(left + ((index % columns) * (TileWidth + Gap)), Gap + ((index / columns) * (TileHeight + Gap)), TileWidth, TileHeight);
    }

    private int IndexAt(Point point)
    {
        var p = new Point(point.X - AutoScrollPosition.X, point.Y - AutoScrollPosition.Y);
        for (int i = 0; i < Items.Count; i++)
            if (TileRect(i).Contains(p))
                return i;
        return -1;
    }

    private static Color Mix(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + ((b.R - a.R) * amount)), (int)(a.G + ((b.G - a.G) * amount)), (int)(a.B + ((b.B - a.B) * amount)));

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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        var idle = Mix(SystemColors.Window, SystemColors.ControlDark, 0.12f);
        var hover = Mix(SystemColors.Window, SystemColors.Highlight, 0.14f);
        var selected = Mix(SystemColors.Window, SystemColors.Highlight, 0.32f);
        var line = Mix(SystemColors.Window, SystemColors.ControlDark, 0.45f);
        for (int i = 0; i < Items.Count; i++)
        {
            var rect = TileRect(i);
            var visible = new Rectangle(rect.X, rect.Y + AutoScrollPosition.Y, rect.Width, rect.Height);
            if (visible.Bottom < 0 || visible.Top > ClientSize.Height)
                continue;
            DrawTile(g, Items[i], rect, i == SelectedIndex ? selected : i == HoverIndex ? hover : idle, i == SelectedIndex, line);
        }
        if (Items.Count == 0)
        {
            using var brush = new SolidBrush(SystemColors.GrayText);
            g.ResetTransform();
            g.DrawString(Loc.T("Nothing to show."), Font, brush, new PointF(12, 12));
        }
    }

    private void DrawTile(Graphics g, Tile tile, Rectangle rect, Color fill, bool selected, Color line)
    {
        using (var path = Rounded(rect, 8))
        {
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using var pen = new Pen(selected ? SystemColors.Highlight : line, selected ? 2f : 1f);
            g.DrawPath(pen, path);
        }

        // The big picture, faded when the move is not learned.
        var iconRect = new Rectangle(rect.X + ((rect.Width - IconSize) / 2), rect.Y + 8, IconSize, IconSize);
        if (tile.Icon is { } icon)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var target = ImageLimit.Fit(icon.Size, iconRect);
            if (tile.Learned)
                g.DrawImage(icon, target);
            else
            {
                using var attributes = new ImageAttributes();
                attributes.SetColorMatrix(new ColorMatrix { Matrix33 = 0.35f });
                g.DrawImage(icon, target, 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        // The name under the picture: the letters get smaller until all of it fits (nothing is cut).
        var textRect = new RectangleF(rect.X + 4, iconRect.Bottom + 4, rect.Width - 8, rect.Bottom - iconRect.Bottom - 10);
        DrawFitted(g, tile.Entry.Text, textRect, tile.Learned ? SystemColors.ControlText : SystemColors.GrayText);

        // Learned: a green check in the corner.
        if (tile.Learned)
        {
            var badge = new Rectangle(rect.Right - 24, rect.Y + 5, 18, 18);
            using (var brush = new SolidBrush(Color.FromArgb(46, 160, 67)))
                g.FillEllipse(brush, badge);
            using var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, [new Point(badge.X + 4, badge.Y + 9), new Point(badge.X + 8, badge.Y + 13), new Point(badge.X + 14, badge.Y + 5)]);
        }
    }

    private void DrawFitted(Graphics g, string text, RectangleF rect, Color color)
    {
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
        };
        using var brush = new SolidBrush(color);
        for (var size = 9.5f; size >= 5.5f; size -= 0.5f)
        {
            using var font = new Font(Font.FontFamily, size);
            var measured = g.MeasureString(text, font, new SizeF(rect.Width, 10000), format);
            var longest = 0f;
            foreach (var word in text.Split(' ', '-', '/'))
                longest = Math.Max(longest, g.MeasureString(word, font, new SizeF(10000, 10000), format).Width);
            if ((measured.Height <= rect.Height && longest <= rect.Width) || size <= 5.5f)
            {
                g.DrawString(text, font, brush, rect, format);
                return;
            }
        }
    }

    // ---- Mouse and keyboard ----

    private void Select(int index)
    {
        if (index < 0 || index >= Items.Count || index == SelectedIndex)
            return;
        SelectedIndex = index;
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left)
            return;
        DownIndex = IndexAt(e.Location);
        DownPoint = e.Location;
        Select(DownIndex);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = IndexAt(e.Location);
        if (index != HoverIndex)
        {
            HoverIndex = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        if (DownIndex >= 0 && e.Button == MouseButtons.Left && (Math.Abs(e.X - DownPoint.X) > 8 || Math.Abs(e.Y - DownPoint.Y) > 8))
        {
            var entry = Items[DownIndex].Entry;
            DownIndex = -1;
            TileDragged?.Invoke(entry);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        DownIndex = -1;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (HoverIndex != -1)
        {
            HoverIndex = -1;
            Invalidate();
        }
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Items.Count == 0)
            return;
        var columns = Columns;
        var next = e.KeyCode switch
        {
            Keys.Left => SelectedIndex - 1,
            Keys.Right => SelectedIndex + 1,
            Keys.Up => SelectedIndex - columns,
            Keys.Down => SelectedIndex + columns,
            Keys.Home => 0,
            Keys.End => Items.Count - 1,
            _ => -1,
        };
        if (next < 0 || next >= Items.Count)
            return;
        Select(next);
        EnsureVisible(next);
        e.Handled = true;
    }

    private void EnsureVisible(int index)
    {
        var rect = TileRect(index);
        var top = rect.Y - Gap;
        var bottom = rect.Bottom + Gap;
        var viewTop = -AutoScrollPosition.Y;
        if (top < viewTop)
            AutoScrollPosition = new Point(0, top);
        else if (bottom > viewTop + ClientSize.Height)
            AutoScrollPosition = new Point(0, bottom - ClientSize.Height);
        Invalidate();
    }
}
