using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
            g.FillRectangle(Brushes.Gainsboro, room);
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
        var columns = Items.Count > 24 ? 7 : 6;
        var rows = (Items.Count + columns - 1) / columns;
        var inner = S(4);
        var width = (columns * (cell + (2 * margin))) + (2 * inner);
        var height = (rows * (cell + (2 * margin))) + (2 * inner);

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
        for (var i = 0; i < Items.Count; i++)
        {
            var index = i;
            var value = Items[i] is ItemInfo choice ? choice.Value : (ushort)0;
            var name = GetItemText(Items[i]);
            var bitmap = new Bitmap(icon, icon);
            using (var g = Graphics.FromImage(bitmap))
                PaletteIcons.Draw(g, new Rectangle(0, 0, icon, icon), value, all: false, enabled: true);
            images.Add(bitmap);
            var current = i == SelectedIndex;
            var button = new Button
            {
                Size = new Size(cell, cell),
                Margin = new Padding(margin),
                FlatStyle = FlatStyle.Flat,
                Image = bitmap,
                ImageAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = false,
                BackColor = current ? SystemColors.Highlight : SystemColors.Window,
                AccessibleName = name,
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = current ? SystemColors.Highlight : SystemColors.ControlLight;
            button.FlatAppearance.MouseOverBackColor = SystemColors.ControlLight;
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
