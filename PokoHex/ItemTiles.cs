using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>Whether the item lists (Items, Storage and Favorites) are shown as a list or as a grid. It is one choice for all three, and it is remembered.</summary>
public static class ItemView
{
    public static event Action? Changed;

    public static bool Grid
    {
        get => AppSettings.ItemGrid;
        set
        {
            if (AppSettings.ItemGrid == value)
                return;
            AppSettings.ItemGrid = value;
            AppSettings.Save();
            Changed?.Invoke();
        }
    }
}

/// <summary>The two buttons "List" and "Grid". Every copy of this control follows the same choice.</summary>
public sealed class ViewSwitch : FlowLayoutPanel
{
    private readonly Label L_View = new() { Text = "View:", AutoSize = true, Margin = new Padding(0, 7, 6, 0) };
    private readonly RadioButton RB_List = new();
    private readonly RadioButton RB_Grid = new();
    private bool Syncing;

    /// <summary>Whether the word "View:" is written before the two buttons.</summary>
    public bool ShowCaption
    {
        get => L_View.Visible;
        set => L_View.Visible = value;
    }

    public ViewSwitch()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Margin = new Padding(0);
        foreach (var (button, text) in new[] { (RB_Grid, "Grid"), (RB_List, "List") })
        {
            button.Appearance = Appearance.Button;
            button.Text = text;
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.Size = new Size(76, 28);
            button.Margin = new Padding(0, 1, 2, 0);
            button.CheckedChanged += (_, _) =>
            {
                if (!Syncing && button.Checked)
                    ItemView.Grid = button == RB_Grid;
            };
        }
        Controls.AddRange([L_View, RB_Grid, RB_List]);
        Sync();
        ItemView.Changed += Sync;
    }

    private void Sync()
    {
        Syncing = true;
        RB_Grid.Checked = ItemView.Grid;
        RB_List.Checked = !ItemView.Grid;
        Syncing = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ItemView.Changed -= Sync;
        base.Dispose(disposing);
    }
}

/// <summary>
/// The items of a list shown as a grid of big square tiles, always 10 in each row (the tiles get smaller or bigger with the window).
/// It does not keep any data: it reads the rows of the list (a DataGridView that stays behind it) and passes every click, selection,
/// drag and key to that list, so everything that works on the list works the same on the grid.
/// </summary>
public sealed class ItemTiles : ScrollableControl
{
    /// <summary>How many tiles are in each row (10 for the items; the grids that show names use fewer, so the names have room).</summary>
    public int Columns { get; set; } = 10;
    private const int Gap = 4;
    private const int Pad = 6;
    private const int MinTile = 40;
    /// <summary>The biggest a tile gets: the game's pictures are small, so bigger tiles would only show blurry, magnified pictures.</summary>
    public int MaxTile { get; set; } = 112;
    /// <summary>Kept for the layouts; the grid now opens as wide as the biggest tile (MaxTile) allows, within what the window has.</summary>
    public int WantedTile { get; set; } = 84;

    /// <summary>Writes the name of each item under its picture (for lists where the name is what people look for).</summary>
    public bool ShowNames { get; set; }

    /// <summary>Whether the amount column also shows as "×N" in the little text (false when the number means something else, such as how many versions a picture stands for).</summary>
    public bool CountInTip { get; set; } = true;

    /// <summary>Tells how far each item is: 0 not yet (faded), 1 half way (a little faded), 2 done (a green check). Null for lists without it.</summary>
    public Func<int, int>? StateOf { get; set; }

    private const int NameHeight = 34;
    private int ExtraHeight => ShowNames ? NameHeight : 0;
    /// <summary>Height of the picture part of a tile compared with its width (1 = square; 0.75 for the wide pictures of the habitats). Only for tiles with names.</summary>
    public float PictureRatio { get; set; } = 1f;
    private int PictureHeight(int size) => ShowNames ? (int)Math.Round(size * PictureRatio) : size;
    private int TileHeight => PictureHeight(TileSize) + ExtraHeight;

    /// <summary>Changes how the tiles are laid out (when the list shows another kind of picture) and gives the grid the room it now wants.</summary>
    public void SetLayout(int columns, int wantedTile, int maxTile, float pictureRatio)
    {
        if (Columns == columns && WantedTile == wantedTile && MaxTile == maxTile && PictureRatio == pictureRatio)
            return;
        Columns = columns;
        WantedTile = wantedTile;
        MaxTile = maxTile;
        PictureRatio = pictureRatio;
        UpdateScroll();
        EnsureGridWidth();
        Invalidate();
    }
    private const string DragFormat = "PokoHex.TileRows";
    private const int CtrlKey = 8;

    private DataGridView? Grid;
    private int IconColumn, NameColumn, NumberColumn = -1, CountColumn = -1;
    private int[] TipColumns = [];
    private SplitContainer? Split;
    private int SplitBefore = -1;
    private bool SplitFitted;
    private int Hover = -1, PressedIndex = -1, SelectionAnchor = -1, DropIndex = -1;
    private Point PressPoint;
    private bool Armed, CollapseOnRelease;
    // Selection square: pressed on an empty spot of the grid and dragged. Points are in the coordinates of the whole grid (not of what is on screen).
    private bool MarqueePressed, MarqueeActive, MarqueeAdds;
    private Point MarqueeStart, MarqueeEnd;
    private HashSet<int> MarqueeBase = [];
    private string MarqueeLast = string.Empty;
    private List<DataGridViewRow>? Dragging;
    private DragGhost? Ghost;

    /// <summary>Tells the colors chosen for the item of a row, to fill the tile with them (set by the screens whose items can be painted).</summary>
    public Func<int, IReadOnlyList<Color>>? ColorsOf { get; set; }

    /// <summary>
    /// Small pictures drawn in a row along the top of a tile (what a resident wears, for example), with no square behind them.
    /// When this is set, every tile keeps a strip at the top for the row, so the main pictures stay level.
    /// </summary>
    public Func<int, IReadOnlyList<Image>>? BadgesOf { get; set; }
    private bool RefreshQueued;
    private readonly ToolTip Tip = new() { InitialDelay = 350, ReshowDelay = 100, AutoPopDelay = 8000 };

    /// <summary>Raised when an item is double-clicked.</summary>
    public event EventHandler? ItemDoubleClick;

    /// <summary>Raised with the row number when a tile is clicked with the left mouse button alone (no key held, no dragging).</summary>
    public event Action<int>? ItemClick;

    /// <summary>True for screens that only have the grid (the list/grid switch does not apply to them).</summary>
    public bool AlwaysGrid { get; set; }

    public ItemTiles()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
        DoubleBuffered = true;
        TabStop = true;
        AutoScroll = true;
        AllowDrop = true;
        BackColor = SystemColors.Window;
        Dock = DockStyle.Fill;
        Visible = false;
    }

    /// <summary>
    /// Puts the grid in front of the list. The columns tell where the picture, the name, the slot number and the amount are in the list
    /// (-1 when there is none); the tip columns are shown in the little text when the mouse rests on a tile.
    /// The split, when given, is widened while the grid is shown, so the tiles have room.
    /// </summary>
    public void Attach(DataGridView grid, int iconColumn, int nameColumn, int numberColumn, int countColumn, int[] tipColumns, SplitContainer? split = null)
    {
        Grid = grid;
        IconColumn = iconColumn;
        NameColumn = nameColumn;
        NumberColumn = numberColumn;
        CountColumn = countColumn;
        TipColumns = tipColumns;
        Split = split;
        if (split != null)
            split.SizeChanged += (_, _) => EnsureGridWidth();
        var parent = grid.Parent!;
        parent.Controls.Add(this);
        parent.Controls.SetChildIndex(this, 0);
        grid.RowsAdded += (_, _) => QueueRefresh();
        grid.RowsRemoved += (_, _) => QueueRefresh();
        grid.Sorted += (_, _) => QueueRefresh();
        grid.CellValueChanged += (_, _) => QueueRefresh();
        grid.SelectionChanged += (_, _) => Invalidate();
        ItemView.Changed += ApplyMode;
        ApplyMode();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ItemView.Changed -= ApplyMode;
            Tip.Dispose();
        }
        base.Dispose(disposing);
    }

    private void ApplyMode()
    {
        if (Grid == null)
            return;
        var grid = AlwaysGrid || ItemView.Grid;
        var hadFocus = Grid.Focused || ContainsFocus;
        Visible = grid;
        if (grid)
        {
            UpdateScroll();
            FitSplit(true);
            if (hadFocus)
                Focus();
        }
        else
        {
            FitSplit(false);
            if (hadFocus)
                Grid.Focus();
        }
        Invalidate();
    }

    /// <summary>The list needs only a narrow place; the grid is given more width (as much as the window allows) and the list gets its old width back.</summary>
    private void FitSplit(bool grid)
    {
        if (Split == null || Split.Width <= 0)
            return;
        try
        {
            if (grid && !SplitFitted)
            {
                var wanted = (2 * Pad) + (Columns * MaxTile) + ((Columns - 1) * Gap) + SystemInformation.VerticalScrollBarWidth;
                var largest = Split.Width - Split.Panel2MinSize - Split.SplitterWidth;
                var target = Math.Min(wanted, largest);
                if (target > Split.SplitterDistance)
                {
                    SplitBefore = Split.SplitterDistance;
                    Split.SplitterDistance = Math.Max(Split.Panel1MinSize, target);
                }
                SplitFitted = true;
            }
            else if (!grid && SplitFitted)
            {
                if (SplitBefore >= Split.Panel1MinSize && SplitBefore <= Split.Width - Split.Panel2MinSize - Split.SplitterWidth)
                    Split.SplitterDistance = SplitBefore;
                SplitBefore = -1;
                SplitFitted = false;
            }
        }
        catch (InvalidOperationException) { }
    }

    /// <summary>
    /// While the grid is shown, the left part keeps at least the width the tiles want (as far as the window allows). The window is
    /// often still small when the grid is first fitted (the program opens, then takes its real size), so this is repeated whenever
    /// the split changes size or the right side changes its minimum width.
    /// </summary>
    public void EnsureGridWidth()
    {
        if (Split == null || !SplitFitted || !Visible || Split.Width <= 0)
            return;
        try
        {
            var wanted = (2 * Pad) + (Columns * MaxTile) + ((Columns - 1) * Gap) + SystemInformation.VerticalScrollBarWidth;
            var largest = Split.Width - Split.Panel2MinSize - Split.SplitterWidth;
            var target = Math.Max(Split.Panel1MinSize, Math.Min(wanted, largest));
            // The tiles stop growing at MaxTile, so the left part does not get wider than they need (the window may be much bigger).
            var widest = (2 * Pad) + (Columns * MaxTile) + ((Columns - 1) * Gap) + SystemInformation.VerticalScrollBarWidth;
            if (target > Split.SplitterDistance && target <= largest)
                Split.SplitterDistance = target;
            else if (Split.SplitterDistance > widest && widest >= Split.Panel1MinSize)
                Split.SplitterDistance = widest;
        }
        catch (InvalidOperationException) { }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // When the program starts in grid mode the window has no size yet at first; the width is given once there is a size.
        if (Visible && Split != null && !SplitFitted && Split.Width > 0)
            FitSplit(true);
        UpdateScroll();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            UpdateScroll();
            if (!SplitFitted)
                FitSplit(true);
            else
                EnsureGridWidth();
        }
    }

    // ---- Geometry ----

    /// <summary>
    /// The side of a tile. The room for the scroll bar is only kept when the tiles do not fit in the height: without a scroll bar
    /// the tiles use the whole width (no empty strip at the side).
    /// </summary>
    private int TileSize
    {
        get
        {
            int Fit(bool bar) => Math.Clamp((Width - (bar ? SystemInformation.VerticalScrollBarWidth : 0) - (2 * Pad) - ((Columns - 1) * Gap)) / Columns, MinTile, Math.Max(MinTile, MaxTile));
            var plain = Fit(false);
            var rows = (Count + Columns - 1) / Columns;
            var height = (2 * Pad) + (rows * (PictureHeight(plain) + ExtraHeight + Gap)) - Gap;
            return height > Height ? Fit(true) : plain;
        }
    }

    private Rectangle TileRect(int index)
    {
        var size = TileSize;
        return new Rectangle(Pad + ((index % Columns) * (size + Gap)), Pad + ((index / Columns) * (TileHeight + Gap)), size, TileHeight);
    }

    private int Count => Grid?.RowCount ?? 0;

    private void UpdateScroll()
    {
        var size = TileSize;
        var rows = (Count + Columns - 1) / Columns;
        AutoScrollMinSize = new Size((2 * Pad) + (Columns * size) + ((Columns - 1) * Gap), (2 * Pad) + (rows * (TileHeight + Gap)) - Gap);
    }

    private void QueueRefresh()
    {
        if (RefreshQueued || !IsHandleCreated)
            return;
        RefreshQueued = true;
        BeginInvoke(new Action(() =>
        {
            RefreshQueued = false;
            UpdateScroll();
            Invalidate();
        }));
    }

    private int IndexAt(Point point)
    {
        var p = new Point(point.X - AutoScrollPosition.X, point.Y - AutoScrollPosition.Y);
        var size = TileSize;
        var column = (p.X - Pad) / (size + Gap);
        var row = (p.Y - Pad) / (TileHeight + Gap);
        if (p.X < Pad || p.Y < Pad || column >= Columns)
            return -1;
        var index = (row * Columns) + column;
        return index < Count && TileRect(index).Contains(p) ? index : -1;
    }

    // ---- Data of one tile ----

    private string CellText(int row, int column) => column < 0 || Grid == null || row >= Grid.RowCount ? string.Empty : Convert.ToString(Grid.Rows[row].Cells[column].Value) ?? string.Empty;

    private int CountOf(int row) => int.TryParse(CellText(row, CountColumn), out var n) ? n : 0;

    private string TipText(int row)
    {
        var lines = new List<string> { CellText(row, NameColumn) };
        if (CountColumn >= 0 && CountInTip)
            lines[0] += "  ×" + CountOf(row);
        if (NumberColumn >= 0)
            lines.Add(Loc.T("Slot") + " " + CellText(row, NumberColumn));
        foreach (var column in TipColumns)
        {
            var text = CellText(row, column);
            if (text.Length != 0)
                lines.Add(text);
        }
        return string.Join("\n", lines);
    }

    // ---- Painting ----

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
        if (Grid == null)
            return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var size = TileSize;
        var firstRow = Math.Max(0, (-AutoScrollPosition.Y - Pad) / (TileHeight + Gap));
        var lastRow = (-AutoScrollPosition.Y + ClientSize.Height) / (TileHeight + Gap);
        var first = firstRow * Columns;
        var last = Math.Min(Count - 1, ((lastRow + 1) * Columns) - 1);
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        var idle = Mix(SystemColors.Window, SystemColors.ControlDark, 0.12f);
        var hover = Mix(SystemColors.Window, SystemColors.Highlight, 0.16f);
        var selectedFill = Mix(SystemColors.Window, SystemColors.Highlight, 0.34f);
        var line = Mix(SystemColors.Window, SystemColors.ControlDark, 0.45f);
        var selected = Grid.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Index).ToHashSet();
        using var numberFont = new Font(Font.FontFamily, Math.Clamp(size * 0.14f, 6.5f, 9f));
        using var countFont = new Font(Font.FontFamily, Math.Clamp(size * 0.13f, 6.5f, 9f), FontStyle.Bold);
        for (var i = first; i <= last; i++)
        {
            var rect = TileRect(i);
            var isSelected = selected.Contains(i);
            var icon = Grid.Rows[i].Cells[IconColumn].Value as Image;
            DrawTile(g, i, rect, icon, isSelected, isSelected ? selectedFill : i == Hover ? hover : idle, line, numberFont, countFont);
        }
        if (MarqueeActive)
        {
            var square = MarqueeRectangle();
            using var fill = new SolidBrush(Color.FromArgb(48, SystemColors.Highlight));
            using var border = new Pen(SystemColors.Highlight, 1f);
            g.FillRectangle(fill, square);
            g.DrawRectangle(border, square);
        }
    }

    private void DrawTile(Graphics g, int row, Rectangle rect, Image? icon, bool selected, Color fill, Color line, Font numberFont, Font countFont)
    {
        var colors = icon != null && ColorsOf != null ? ColorsOf(row) : [];
        using (var path = Rounded(rect, 7))
        {
            using (var brush = new SolidBrush(icon == null ? Mix(fill, SystemColors.Window, 0.55f) : fill))
                g.FillPath(brush, path);
            if (colors.Count > 0)
            {
                // The colors of the item fill the tile: one color all of it, two colors in halves, three in thirds.
                var state = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                PaintColors.FillBands(g, rect, colors);
                g.Restore(state);
            }
            if (selected && colors.Count > 0)
            {
                using var white = new Pen(Color.White, 5f);
                g.DrawPath(white, path);
            }
            using var pen = new Pen(selected ? SystemColors.Highlight : line, selected ? 2f : 1f);
            if (icon == null && !selected)
                pen.DashStyle = DashStyle.Dot;
            g.DrawPath(pen, path);
        }

        var square = ShowNames ? new Rectangle(rect.X, rect.Y, rect.Width, rect.Height - NameHeight) : rect;
        var progress = StateOf?.Invoke(row) ?? -1;
        if (icon != null)
        {
            // As big as the tile allows, with the picture's own proportions.
            var room = new Rectangle(square.X + 4, square.Y + 4, square.Width - 8, square.Height - 8);
            if (BadgesOf != null)
            {
                var strip = BadgeSize(square.Width) + 3;
                room = new Rectangle(room.X, room.Y + strip, room.Width, Math.Max(8, room.Height - strip));
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var target = ImageLimit.Fit(icon.Size, room);
            var dragged = Dragging != null && Grid != null && Dragging.Contains(Grid.Rows[row]);
            var alpha = dragged ? 0.3f : progress == 0 ? 0.35f : progress == 1 ? 0.65f : 1f;
            if (alpha < 1f)
            {
                // The item being dragged stays faded where it was, as the mouse holds its picture; the ones not reached yet are faded too.
                using var faded = new System.Drawing.Imaging.ImageAttributes();
                faded.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = alpha });
                g.DrawImage(icon, target, 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, faded);
            }
            else
            {
                g.DrawImage(icon, target);
            }
        }

        if (BadgesOf != null)
            DrawBadges(g, BadgesOf(row), square);

        if (progress == 2)
        {
            // A green check in the corner: this one is done.
            var badge = new Rectangle(square.Right - 22, square.Y + 5, 17, 17);
            using (var green = new SolidBrush(Color.FromArgb(16, 124, 16)))
                g.FillEllipse(green, badge);
            using var white = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(white, [new PointF(badge.X + 4, badge.Y + 9), new PointF(badge.X + 7.5f, badge.Y + 12.5f), new PointF(badge.X + 13, badge.Y + 5)]);
        }

        if (ShowNames)
            DrawName(g, CellText(row, NameColumn), new Rectangle(rect.X + 3, square.Bottom - 2, rect.Width - 6, NameHeight), progress == 0 ? SystemColors.GrayText : SystemColors.ControlText);

        if (NumberColumn >= 0)
        {
            // The slot number has a white outline, so it can be read over any color.
            PaintColors.DrawOutlined(g, CellText(row, NumberColumn), numberFont, new PointF(rect.X + 5, rect.Y + 4));
        }

        var count = CountColumn >= 0 && icon != null ? CountOf(row) : 0;
        if (count > 1)
        {
            // The amount, on a dark little label in the corner so it can be read over any picture.
            var text = count.ToString();
            var measured = g.MeasureString(text, countFont);
            var label = new RectangleF(rect.Right - measured.Width - 6, rect.Bottom - measured.Height - 2, measured.Width + 3, measured.Height - 1);
            using (var path = Rounded(Rectangle.Round(label), 4))
            using (var back = new SolidBrush(Color.FromArgb(205, 25, 25, 30)))
                g.FillPath(back, path);
            using var white = new SolidBrush(Color.White);
            g.DrawString(text, countFont, white, label.X + 1, label.Y - 1);
        }

        if (row == DropIndex)
        {
            using var pen = new Pen(SystemColors.Highlight, 3f);
            g.DrawRectangle(pen, rect.X + 1, rect.Y + 1, rect.Width - 3, rect.Height - 3);
        }
    }

    private static int BadgeSize(int tileWidth) => Math.Clamp((tileWidth - 8) / 6, 12, 26);

    /// <summary>Draws the small pictures side by side along the top of the tile, from the left, as small as needed to fit all of them.</summary>
    private static void DrawBadges(Graphics g, IReadOnlyList<Image> badges, Rectangle square)
    {
        if (badges.Count == 0)
            return;
        var size = BadgeSize(square.Width);
        var available = square.Width - 8;
        if (badges.Count * size > available)
            size = Math.Max(6, available / badges.Count);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        for (var i = 0; i < badges.Count; i++)
        {
            var target = ImageLimit.Fit(badges[i].Size, new Rectangle(square.X + 4 + (i * size), square.Y + 4, size, size));
            if (!target.IsEmpty)
                g.DrawImage(badges[i], target);
        }
    }

    /// <summary>Writes a name under a picture, in as many lines as it needs; the letters get smaller until all of it fits, so nothing is ever cut.</summary>
    private void DrawName(Graphics g, string text, Rectangle area, Color color)
    {
        if (text.Length == 0)
            return;
        using var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None };
        using var brush = new SolidBrush(color);
        var box = new RectangleF(area.X, area.Y, area.Width, area.Height);
        for (var size = 9f; size >= 5f; size -= 0.5f)
        {
            using var font = new Font(Font.FontFamily, size);
            var measured = g.MeasureString(text, font, new SizeF(box.Width, 10000), format);
            var longest = 0f;
            foreach (var word in text.Split(' ', '-', '/'))
                longest = Math.Max(longest, g.MeasureString(word, font, new SizeF(10000, 10000), format).Width);
            if ((measured.Height <= box.Height && longest <= box.Width) || size <= 5f)
            {
                g.DrawString(text, font, brush, box, format);
                return;
            }
        }
    }

    // ---- Selection (it is kept in the list) ----

    private void SetSelection(IReadOnlyCollection<int> indexes, int current)
    {
        if (Grid == null || Count == 0)
            return;
        Grid.ClearSelection();
        if (current >= 0 && current < Grid.RowCount)
            Grid.CurrentCell = Grid.Rows[current].Cells[NameColumn];
        foreach (var index in indexes)
            if (index >= 0 && index < Grid.RowCount)
                Grid.Rows[index].Selected = true;
        // The current item is only selected when it is in the wanted group.
        if (current >= 0 && current < Grid.RowCount && !indexes.Contains(current))
            Grid.Rows[current].Selected = false;
        Invalidate();
    }

    private bool IsSelected(int index) => Grid != null && index >= 0 && index < Grid.RowCount && Grid.Rows[index].Selected;

    private int CurrentIndex => Grid?.CurrentRow?.Index ?? (Count > 0 ? 0 : -1);

    private static IReadOnlyCollection<int> Range(int a, int b) => [.. Enumerable.Range(Math.Min(a, b), Math.Abs(a - b) + 1)];

    private Point ToContent(Point screenPoint) => new(screenPoint.X - AutoScrollPosition.X, screenPoint.Y - AutoScrollPosition.Y);

    private Rectangle MarqueeRectangle() =>
        Rectangle.FromLTRB(Math.Min(MarqueeStart.X, MarqueeEnd.X), Math.Min(MarqueeStart.Y, MarqueeEnd.Y), Math.Max(MarqueeStart.X, MarqueeEnd.X), Math.Max(MarqueeStart.Y, MarqueeEnd.Y));

    /// <summary>The tiles that the square touches.</summary>
    private List<int> TilesIn(Rectangle square)
    {
        var hits = new List<int>();
        var rowHeight = TileHeight + Gap;
        var firstRow = Math.Max(0, (square.Top - Pad) / rowHeight);
        var lastRow = Math.Max(0, (square.Bottom - Pad) / rowHeight);
        for (var row = firstRow; row <= lastRow; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var index = (row * Columns) + column;
                if (index >= Count)
                    return hits;
                if (TileRect(index).IntersectsWith(square))
                    hits.Add(index);
            }
        }
        return hits;
    }

    /// <summary>Follows the mouse: grows the square, scrolls when the mouse is past the top or bottom, and selects the tiles it touches.</summary>
    private void UpdateMarquee(Point mouse)
    {
        if (Grid == null)
            return;
        if (!MarqueeActive)
        {
            var drag = SystemInformation.DragSize;
            var origin = new Point(MarqueeStart.X + AutoScrollPosition.X, MarqueeStart.Y + AutoScrollPosition.Y);
            if (Math.Abs(mouse.X - origin.X) < drag.Width && Math.Abs(mouse.Y - origin.Y) < drag.Height)
                return;
            MarqueeActive = true;
            Tip.SetToolTip(this, string.Empty);
        }
        // Past the top or bottom edge, the grid scrolls so the square can go on.
        var step = Math.Max(8, TileHeight / 3);
        if (mouse.Y < 0)
            AutoScrollPosition = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y - step);
        else if (mouse.Y > ClientSize.Height)
            AutoScrollPosition = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y + step);
        var content = ToContent(mouse);
        var width = Math.Max(ClientSize.Width, AutoScrollMinSize.Width);
        var height = Math.Max(ClientSize.Height, AutoScrollMinSize.Height);
        MarqueeEnd = new Point(Math.Clamp(content.X, 0, width), Math.Clamp(content.Y, 0, height));
        var hits = TilesIn(MarqueeRectangle());
        var wanted = new HashSet<int>(MarqueeBase);
        wanted.UnionWith(hits);
        // The selection is only rewritten when the tiles under the square change (every change reaches the rest of the screen).
        var key = string.Join(',', wanted.OrderBy(z => z));
        if (key != MarqueeLast)
        {
            MarqueeLast = key;
            var current = hits.Count > 0 ? hits[^1] : -1;
            SetSelection(wanted, current);
        }
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        Armed = false;
        CollapseOnRelease = false;
        PressedIndex = -1;
        var index = IndexAt(e.Location);
        MarqueePressed = false;
        if (Grid != null && e.Button == MouseButtons.Left && Grid.MultiSelect && Count > 0 && (ModifierKeys & Keys.Shift) != 0)
        {
            // Shift pressed with the left button: a selection square starts (it shows once the mouse has moved a little).
            // With Ctrl too, the square adds to what was already selected. Without a drag, Shift+click still selects the range.
            MarqueePressed = true;
            MarqueeActive = false;
            MarqueeAdds = (ModifierKeys & Keys.Control) != 0;
            MarqueeStart = MarqueeEnd = ToContent(e.Location);
            MarqueeBase = MarqueeAdds ? [.. Grid.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Index)] : [];
            MarqueeLast = string.Empty;
        }
        if (Grid == null || index < 0)
            return;
        if (e.Button == MouseButtons.Right)
        {
            // Right-click on an item that is not selected selects it (a selected group stays as it is).
            if (!IsSelected(index))
                SetSelection([index], index);
            return;
        }
        if (e.Button != MouseButtons.Left)
            return;
        var keys = ModifierKeys;
        if ((keys & Keys.Shift) != 0)
        {
            var from = SelectionAnchor >= 0 ? SelectionAnchor : CurrentIndex;
            var chosen = new HashSet<int>(Range(from, index));
            if ((keys & Keys.Control) != 0)
                chosen.UnionWith(Grid.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Index));
            SetSelection(chosen, index);
        }
        else if ((keys & Keys.Control) != 0)
        {
            var chosen = new HashSet<int>(Grid.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Index));
            if (!chosen.Remove(index))
                chosen.Add(index);
            SelectionAnchor = index;
            SetSelection(chosen, chosen.Contains(index) ? index : CurrentIndex);
        }
        else
        {
            SelectionAnchor = index;
            PressedIndex = index;
            PressPoint = e.Location;
            Armed = true;
            if (IsSelected(index) && Grid.SelectedRows.Count > 1)
                CollapseOnRelease = true; // pressing one of a selected group must not drop the others: they can all be dragged
            else
                SetSelection([index], index);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (MarqueePressed)
        {
            var wasActive = MarqueeActive;
            MarqueePressed = false;
            MarqueeActive = false;
            if (wasActive)
                Invalidate();
            return;
        }
        var clicked = Armed && PressedIndex >= 0 && e.Button == MouseButtons.Left && IndexAt(e.Location) == PressedIndex ? PressedIndex : -1;
        if (Armed && CollapseOnRelease && PressedIndex >= 0 && e.Button == MouseButtons.Left)
            SetSelection([PressedIndex], PressedIndex);
        Armed = false;
        CollapseOnRelease = false;
        if (clicked >= 0)
            ItemClick?.Invoke(clicked);
        if (e.Button == MouseButtons.Right && Grid?.ContextMenuStrip is { } menu && IndexAt(e.Location) >= 0)
            menu.Show(this, e.Location);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left && IndexAt(e.Location) >= 0)
            ItemDoubleClick?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = IndexAt(e.Location);
        if (index != Hover)
        {
            Hover = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            Tip.SetToolTip(this, index >= 0 ? TipText(index) : string.Empty);
            Invalidate();
        }
        if (MarqueePressed && (e.Button & MouseButtons.Left) != 0)
        {
            UpdateMarquee(e.Location);
            return;
        }
        if (Armed && e.Button == MouseButtons.Left && Grid is DragGrid)
        {
            var size = SystemInformation.DragSize;
            if (new Rectangle(PressPoint.X - (size.Width / 2), PressPoint.Y - (size.Height / 2), size.Width, size.Height).Contains(e.Location))
                return;
            Armed = false;
            CollapseOnRelease = false;
            var rows = Grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(z => z.Index).ToList();
            if (rows.Count == 0)
                return;
            Dragging = rows;
            Ghost = DragGhost.Create(rows, Math.Clamp(TileSize - 8, 40, 72));
            Tip.SetToolTip(this, string.Empty);
            Invalidate();
            try
            {
                DoDragDrop(new DataObject(DragFormat, rows.Count), DragDropEffects.Move | DragDropEffects.Copy);
            }
            finally
            {
                Dragging = null;
                Ghost?.Dispose();
                Ghost = null;
                SetDrop(-1);
                Invalidate();
            }
        }
    }

    protected override void OnGiveFeedback(GiveFeedbackEventArgs e)
    {
        if (Ghost != null)
            Ghost.Feedback(e);
        else
            base.OnGiveFeedback(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (Hover != -1)
        {
            Hover = -1;
            Invalidate();
        }
    }

    // ---- Dragging tiles onto other tiles ----

    private bool IsOwn(DragEventArgs e) => Dragging != null && e.Data?.GetDataPresent(DragFormat) == true;

    private static DragDropEffects EffectFor(DragEventArgs e)
    {
        var wanted = (e.KeyState & CtrlKey) != 0 ? DragDropEffects.Copy : DragDropEffects.Move;
        return (e.AllowedEffect & wanted) != 0 ? wanted : DragDropEffects.None;
    }

    private void SetDrop(int index)
    {
        if (index == DropIndex)
            return;
        DropIndex = index;
        Invalidate();
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        if (IsOwn(e))
            e.Effect = EffectFor(e);
        else if (DragGrid.ForwardEnter != null)
            DragGrid.ForwardEnter(this, e);
        else
            base.OnDragEnter(e);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        if (!IsOwn(e))
        {
            base.OnDragOver(e);
            return;
        }
        e.Effect = EffectFor(e);
        var point = PointToClient(new Point(e.X, e.Y));
        SetDrop(IndexAt(point));
        // Near the top or bottom edge the grid scrolls by itself, so far tiles can be reached.
        if (point.Y < 24)
            AutoScrollPosition = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y - 24);
        else if (point.Y > ClientSize.Height - 24)
            AutoScrollPosition = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y + 24);
    }

    protected override void OnDragLeave(EventArgs e)
    {
        SetDrop(-1);
        base.OnDragLeave(e);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        if (!IsOwn(e))
        {
            if (DragGrid.ForwardDrop != null)
                DragGrid.ForwardDrop(this, e);
            else
                base.OnDragDrop(e);
            return;
        }
        var index = IndexAt(PointToClient(new Point(e.X, e.Y)));
        var rows = Dragging;
        SetDrop(-1);
        if (rows != null && index >= 0 && Grid is DragGrid drag)
            drag.DropRows(rows, drag.Rows[index], EffectFor(e) == DragDropEffects.Copy);
    }

    // ---- Keyboard ----

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Grid == null || Count == 0)
            return;
        var current = Math.Max(0, CurrentIndex);
        var page = Math.Max(1, ClientSize.Height / (TileHeight + Gap)) * Columns;
        var next = e.KeyCode switch
        {
            Keys.Left => current - 1,
            Keys.Right => current + 1,
            Keys.Up => current - Columns,
            Keys.Down => current + Columns,
            Keys.PageUp => current - page,
            Keys.PageDown => current + page,
            Keys.Home => 0,
            Keys.End => Count - 1,
            _ => -1,
        };
        if (next < 0)
            return;
        next = Math.Clamp(next, 0, Count - 1);
        if (e.Shift)
        {
            SelectionAnchor = SelectionAnchor >= 0 ? SelectionAnchor : current;
            SetSelection(Range(SelectionAnchor, next), next);
        }
        else
        {
            SelectionAnchor = next;
            SetSelection([next], next);
        }
        EnsureVisible(next);
        e.Handled = true;
    }

    private void EnsureVisible(int index)
    {
        var rect = TileRect(index);
        var top = rect.Y - Pad;
        var bottom = rect.Bottom + Pad;
        var viewTop = -AutoScrollPosition.Y;
        if (top < viewTop)
            AutoScrollPosition = new Point(-AutoScrollPosition.X, top);
        else if (bottom > viewTop + ClientSize.Height)
            AutoScrollPosition = new Point(-AutoScrollPosition.X, bottom - ClientSize.Height);
        Invalidate();
    }
}
