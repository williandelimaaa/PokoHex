using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>How a color is drawn as a small picture, in the closed box and in the palette (one look everywhere).</summary>
internal static class PaletteIcons
{
    /// <summary>The value of the "No change" choice of the boxes used for several items at once.</summary>
    public const ushort NoChange = ushort.MaxValue;

    /// <summary>
    /// Draws the picture of a color in <paramref name="room"/>: the game's own swatch (kept in proportion, never magnified more than the
    /// picture limit), an empty square with a slash for "Original" (no color chosen), or three bands for "all colors".
    /// </summary>
    public static void Draw(Graphics g, Rectangle room, ushort value, bool all, bool enabled)
    {
        if (room.Width < 4 || room.Height < 4)
            return;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (all)
        {
            Color[] bands = [Color.FromArgb(214, 96, 96), Color.FromArgb(96, 168, 102), Color.FromArgb(96, 128, 214)];
            for (var i = 0; i < bands.Length; i++)
            {
                var left = room.Left + (room.Width * i / bands.Length);
                var right = room.Left + (room.Width * (i + 1) / bands.Length);
                using var brush = new SolidBrush(bands[i]);
                g.FillRectangle(brush, left, room.Top, right - left, room.Height);
            }
        }
        else if (value == NoChange)
        {
            // An empty square with a dashed border and a dash in the middle: nothing is chosen, the colors stay as they are.
            g.FillRectangle(Brushes.White, room);
            using var dashed = new Pen(Color.Gray) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(dashed, room.X + 3, room.Y + 3, room.Width - 7, room.Height - 7);
            var middle = room.Top + (room.Height / 2);
            g.DrawLine(Pens.Gray, room.Left + (room.Width / 2) - 5, middle, room.Left + (room.Width / 2) + 5, middle);
        }
        else if (value is > 0 and <= ItemPaintInfo.ColorCount)
        {
            // Only the paint itself on white: no gray square around it (the grid of the palette already draws the lines).
            g.FillRectangle(Brushes.White, room);
            var image = PaintSprite.GetColor(value);
            if (image != null)
            {
                var target = ImageLimit.Fit(image.Size, room);
                if (!target.IsEmpty)
                    g.DrawImage(image, target);
            }
        }
        else
        {
            g.FillRectangle(Brushes.White, room);
            using var pen = new Pen(Color.Gray);
            g.DrawLine(pen, room.Left + 4, room.Bottom - 5, room.Right - 5, room.Top + 4);
        }
        if (all)
            g.DrawRectangle(Pens.Gray, room.X, room.Y, room.Width - 1, room.Height - 1);
        if (!enabled)
        {
            using var veil = new SolidBrush(Color.FromArgb(150, SystemColors.Control));
            g.FillRectangle(veil, room);
        }
    }
}

/// <summary>
/// A box that shows only the picture of the chosen color. Instead of a list of words, it opens a small palette of pictures:
/// the name of a color appears in a little window when the mouse rests on it. The value is kept like in any drop-down box
/// (items, selected value), so the rest of the program uses it as before.
/// </summary>
public sealed class PaletteCombo : ComboBox
{
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int CB_SHOWDROPDOWN = 0x014F;

    private Form? Popup;
    private DateTime ClosedAt = DateTime.MinValue;

    /// <summary>True for the box that puts one color on every part: it always shows the three-band picture.</summary>
    public bool AllColors { get; set; }

    public PaletteCombo()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        IntegralHeight = false;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        using (var back = new SolidBrush(Enabled ? SystemColors.Window : SystemColors.Control))
            e.Graphics.FillRectangle(back, e.Bounds);
        if (e.Index < 0 && !AllColors)
            return;
        var value = e.Index >= 0 && Items[e.Index] is ItemInfo choice ? choice.Value : (ushort)0;
        var side = Math.Min(e.Bounds.Height, e.Bounds.Width) - (int)Math.Round(8 * DeviceDpi / 96f);
        var room = new Rectangle(e.Bounds.Left + ((e.Bounds.Width - side) / 2), e.Bounds.Top + ((e.Bounds.Height - side) / 2), side, side);
        PaletteIcons.Draw(e.Graphics, room, value, AllColors, Enabled);
    }

    protected override void WndProc(ref Message m)
    {
        // A click (or F4) opens the palette in place of the plain list.
        if ((m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK) && Enabled)
        {
            Focus();
            ShowPalette(fromMouse: true);
            return;
        }
        if (m.Msg == CB_SHOWDROPDOWN && m.WParam != IntPtr.Zero)
        {
            ShowPalette(fromMouse: false);
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F4 || (e.Alt && e.KeyCode is Keys.Down or Keys.Up))
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            ShowPalette(fromMouse: false);
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Popup is { IsDisposed: false })
            Popup.Dispose();
        base.Dispose(disposing);
    }

    private void ShowPalette(bool fromMouse)
    {
        if (!Enabled || Items.Count == 0)
            return;
        if (Popup is { IsDisposed: false })
        {
            Popup.Close();
            return;
        }
        // A click on the box while the palette is open first closes it (the palette loses focus); it must not open again at once.
        if (fromMouse && (DateTime.UtcNow - ClosedAt).TotalMilliseconds < 300)
            return;

        var scale = DeviceDpi / 96f;
        int S(int value) => (int)Math.Round(value * scale);
        var cell = S(46);
        var margin = S(2);
        var icon = S(38);
        // The choices that are not a paint ("Original", "No change") go in wide strips at the top, with a word beside the picture.
        // The paints (1-18) fill a grid with no empty place: the number of columns is one that divides their count evenly.
        var specials = new System.Collections.Generic.List<int>();
        var paints = new System.Collections.Generic.List<int>();
        for (var i = 0; i < Items.Count; i++)
            (Items[i] is ItemInfo { Value: > 0 and <= ItemPaintInfo.ColorCount } ? paints : specials).Add(i);
        var columns = 6;
        foreach (var candidate in new[] { 6, 5, 7, 8, 9, 4, 3 })
        {
            if (paints.Count % candidate == 0)
            {
                columns = candidate;
                break;
            }
        }
        var rows = (paints.Count + columns - 1) / columns;
        var stripHeight = S(36);
        var inner = S(4);
        var width = (columns * (cell + (2 * margin))) + (2 * inner);
        var height = (rows * (cell + (2 * margin))) + (specials.Count * (stripHeight + (2 * margin))) + (2 * inner);
        var stripWidth = (columns * (cell + (2 * margin))) - (2 * margin);

        var form = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            KeyPreview = true,
            BackColor = SystemColors.ControlDark,
            Padding = new Padding(1),
            ClientSize = new Size(width + 2, height + 2),
        };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = SystemColors.Window,
            Padding = new Padding(inner),
            AutoScroll = false,
        };
        var tip = new ToolTip { InitialDelay = 120, ReshowDelay = 40, AutoPopDelay = 6000, ShowAlways = true };
        var images = new System.Collections.Generic.List<Bitmap>();
        Button? selected = null;
        foreach (var i in specials.Concat(paints))
        {
            var index = i;
            var value = Items[i] is ItemInfo choice ? choice.Value : (ushort)0;
            var name = GetItemText(Items[i]);
            var wide = specials.Contains(i);
            var side = wide ? stripHeight - S(10) : icon;
            var bitmap = new Bitmap(side, side);
            using (var g = Graphics.FromImage(bitmap))
                PaletteIcons.Draw(g, new Rectangle(0, 0, side, side), value, all: false, enabled: true);
            images.Add(bitmap);
            var current = i == SelectedIndex;
            var button = new PaletteTile
            {
                Size = wide ? new Size(stripWidth, stripHeight) : new Size(cell, cell),
                Margin = new Padding(margin),
                Picture = bitmap,
                Caption = wide ? name : null,
                Chosen = current,
                AccessibleName = name,
            };
            tip.SetToolTip(button, name);
            button.Click += (_, _) =>
            {
                form.Close();
                SelectedIndex = index;
            };
            flow.Controls.Add(button);
            if (current)
                selected = button;
        }
        form.Controls.Add(flow);
        form.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                form.Close();
        };
        form.Deactivate += (_, _) =>
        {
            if (!form.IsDisposed && form.IsHandleCreated)
                form.BeginInvoke(() => { if (!form.IsDisposed) form.Close(); });
        };
        form.Shown += (_, _) => (selected ?? (flow.Controls.Count != 0 ? flow.Controls[0] : null))?.Focus();
        form.FormClosed += (_, _) =>
        {
            Popup = null;
            ClosedAt = DateTime.UtcNow;
            tip.Dispose();
            foreach (var bitmap in images)
                bitmap.Dispose();
            form.Dispose();
            if (!IsDisposed)
                Focus();
        };

        // Under the box, or above it when there is no room below; always inside the screen.
        var area = Screen.FromControl(this).WorkingArea;
        var below = PointToScreen(new Point(0, Height));
        var x = Math.Max(area.Left, Math.Min(below.X, area.Right - form.Width));
        var y = below.Y + form.Height > area.Bottom ? PointToScreen(Point.Empty).Y - form.Height : below.Y;
        form.Location = new Point(x, Math.Max(area.Top, y));
        Popup = form;
        form.Show(FindForm());
    }
}

/// <summary>
/// One choice of the palette, drawn like a tile of the item grid: a rounded card with a light border, a soft blue when the mouse is over it
/// and a stronger blue with a thicker border for the color that is chosen. The paint is shown over it, on white.
/// </summary>
internal sealed class PaletteTile : Button
{
    private bool Over;

    public Image? Picture { get; set; }
    public bool Chosen { get; set; }

    /// <summary>When set, the tile is a wide strip: the picture on the left and this text beside it (the letters shrink so none is cut).</summary>
    public string? Caption { get; set; }

    public PaletteTile()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        Over = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        Over = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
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
        g.Clear(SystemColors.Window);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var fill = Chosen ? Mix(SystemColors.Window, SystemColors.Highlight, 0.34f)
            : Over ? Mix(SystemColors.Window, SystemColors.Highlight, 0.16f)
            : Mix(SystemColors.Window, SystemColors.ControlDark, 0.12f);
        var line = Mix(SystemColors.Window, SystemColors.ControlDark, 0.45f);
        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        var radius = Math.Max(4, (int)Math.Round(7 * DeviceDpi / 96f));
        using (var path = Rounded(rect, radius))
        {
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using var pen = new Pen(Chosen || Focused ? SystemColors.Highlight : line, Chosen ? 2f : 1f);
            g.DrawPath(pen, path);
        }
        if (Picture != null && Caption != null)
        {
            // A wide strip: a small white card with the picture, then the words.
            var pad = Math.Max(4, (int)Math.Round(6 * DeviceDpi / 96f));
            var card = new Rectangle(rect.X + pad, rect.Y + ((rect.Height - Picture.Height) / 2), Picture.Width, Picture.Height);
            using (var path = Rounded(card, Math.Max(3, radius - 3)))
                g.FillPath(Brushes.White, path);
            g.DrawImage(Picture, card);
            var area = new Rectangle(card.Right + pad, rect.Y + 2, rect.Right - card.Right - (2 * pad), rect.Height - 4);
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            for (var size = 9f; size >= 5.5f; size -= 0.5f)
            {
                using var font = new Font(Font.FontFamily, size);
                var measured = TextRenderer.MeasureText(g, Caption, font, new Size(area.Width, int.MaxValue), flags);
                if ((measured.Height <= area.Height && measured.Width <= area.Width) || size <= 5.5f)
                {
                    TextRenderer.DrawText(g, Caption, font, area, SystemColors.ControlText, flags);
                    break;
                }
            }
        }
        else if (Picture != null)
        {
            var room = Rectangle.Inflate(rect, -Math.Max(3, rect.Width / 10), -Math.Max(3, rect.Height / 10));
            // The paint sits on a white card so that its colors are not changed by the tile color.
            using var path = Rounded(room, Math.Max(3, radius - 2));
            g.FillPath(Brushes.White, path);
            g.DrawImage(Picture, new Rectangle(room.X + ((room.Width - Picture.Width) / 2), room.Y + ((room.Height - Picture.Height) / 2), Picture.Width, Picture.Height));
        }
    }
}
