using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// The look of the program. The normal look is the plain Windows one. The dark look uses the dark mode of Windows Forms itself,
/// so every control, menu and list turns dark together. The choice is made when the program starts (it changes the next time it is opened).
/// </summary>
public static class Theme
{
    private static readonly ConditionalWeakTable<Control, object> Done = new();

    /// <summary>True when the program was started with the dark look.</summary>
    public static bool Dark { get; private set; }

    /// <summary>Chooses the look. Call once, before the first window is created.</summary>
    public static void Start(bool dark)
    {
        Dark = false;
        if (!dark)
            return;
        try
        {
#pragma warning disable WFO5001 // The dark mode of Windows Forms is still marked as experimental.
            Application.SetColorMode(SystemColorMode.Dark);
#pragma warning restore WFO5001
            Dark = true;
        }
        catch (Exception)
        {
            // Not available: the program simply stays in the normal look.
        }
    }

    /// <summary>Fixes the buttons and menus of a window and of everything in it, also of what is added to it later.</summary>
    public static void Apply(Control root)
    {
        if (Done.TryGetValue(root, out _))
            return;
        Done.Add(root, root);
        Style(root);
        root.ControlAdded += (_, e) =>
        {
            if (e.Control != null)
                Apply(e.Control);
        };
        foreach (Control child in root.Controls)
            Apply(child);
    }

    private static bool IsInside<T>(Control control) where T : Control
    {
        for (var parent = control.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is T)
                return true;
        }
        return false;
    }

    private static void Style(Control control)
    {
        switch (control)
        {
            case Button button:
                StyleButton(button);
                break;
            case ComboBox combo:
                AlignDropDown(combo);
                break;
            case TabPage page when Dark:
                page.UseVisualStyleBackColor = false;
                page.BackColor = SystemColors.Control;
                break;
            case DataGridView grid when Dark:
                // The column headers keep the light Windows look unless they are given colors of their own.
                grid.EnableHeadersVisualStyles = false;
                grid.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = SystemColors.ControlText;
                grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SystemColors.Control;
                grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = SystemColors.ControlText;
                break;
        }
    }

    /// <summary>
    /// The list of a drop-down menu opens exactly as wide as its box, so both edges line up.
    /// Only when an entry would not fit is the list made wider, so that no text is cut.
    /// </summary>
    public static void AlignDropDown(ComboBox combo)
    {
        void Align()
        {
            var width = Math.Max(1, combo.Width);
            var scroll = combo.Items.Count > combo.MaxDropDownItems ? SystemInformation.VerticalScrollBarWidth : 0;
            var widest = 0;
            foreach (var item in combo.Items)
            {
                var text = combo.GetItemText(item);
                if (text.Length > 0)
                    widest = Math.Max(widest, TextRenderer.MeasureText(text, combo.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width);
            }
            // Owner-drawn lists (with pictures) are left at the width of the box.
            if (combo.DrawMode == DrawMode.Normal)
                width = Math.Max(width, widest + scroll + 10);
            if (combo.DropDownWidth != width)
                combo.DropDownWidth = width;
        }
        // Also when the box changes size or the window moves to another screen, so the list never keeps an old width.
        combo.DropDown += (_, _) => Align();
        // (A quick version here, without measuring the entries; the full one runs when the list is opened.)
        // (A minimized window gives the box a width of 0, and a list cannot have that: it keeps its last width then.)
        combo.SizeChanged += (_, _) => { if (combo.Width > 0) combo.DropDownWidth = combo.Width; };
        combo.HandleCreated += (_, _) => { if (combo.Width > 0) combo.DropDownWidth = combo.Width; };
    }

    private const int ButtonHeight = 32;

    private static readonly ConditionalWeakTable<Button, Font> DesignedFonts = new();

    /// <summary>
    /// Keeps the text of a button centered and fully visible, in any language: when the text is wider than the button,
    /// the button grows if there is free room next to it, and otherwise the letters get a little smaller.
    /// </summary>
    private static void WatchButtonText(Button button)
    {
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.AutoEllipsis = false;
        button.TextChanged += (_, _) => FitButtonText(button);
        button.VisibleChanged += (_, _) =>
        {
            if (button.Visible)
                FitButtonText(button);
        };
        button.ParentChanged += (_, _) => FitButtonText(button);
        FitButtonText(button);
    }

    private static int TextWidth(Button button, Font font) =>
        TextRenderer.MeasureText(button.Text, font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 20;

    private static void FitButtonText(Button button)
    {
        var parent = button.Parent;
        if (parent == null || button.Text.Length == 0)
            return;
        var designed = DesignedFonts.GetValue(button, b => b.Font);
        if (!ReferenceEquals(button.Font, designed))
            button.Font = designed;
        var need = TextWidth(button, designed);
        if (need <= button.Width)
            return;

        // 1) Grow, when nothing else is in the way.
        if (parent is FlowLayoutPanel)
        {
            button.Width = need;
            return;
        }
        if (button.Dock == DockStyle.None && parent is not TableLayoutPanel && button.Left + need <= parent.ClientSize.Width)
        {
            var wanted = new Rectangle(button.Left, button.Top, need, button.Height);
            var free = true;
            foreach (Control other in parent.Controls)
            {
                if (!ReferenceEquals(other, button) && other.Bounds.IntersectsWith(wanted))
                {
                    free = false;
                    break;
                }
            }
            if (free)
            {
                button.Width = need;
                return;
            }
        }

        // 2) Make the letters smaller, never below 7 points.
        for (var size = designed.Size - 0.5f; size >= 7f; size -= 0.5f)
        {
            var smaller = new Font(designed.FontFamily, size, designed.Style);
            if (TextWidth(button, smaller) <= button.Width || size - 0.5f < 7f)
            {
                button.Font = smaller;
                return;
            }
            smaller.Dispose();
        }
    }

    private static void StyleButton(Button button)
    {
        WatchButtonText(button);
        // The color swatches of the paint editor show real colors, so they stay as they are.
        if (IsInside<ItemPaintEditor>(button))
            return;
        // Every button is at least this tall, so the buttons of all tabs look like one family.
        if (button.Dock == DockStyle.None && button.Height < ButtonHeight)
            button.Height = ButtonHeight;
    }
}
