using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// The skill wheel of the game: eight places in a ring, numbered clockwise, with place 1 at the top.
/// Click a place to select it, drag a place onto another to swap them, or drop a move from the list onto a place.
/// The middle shows the name of the selected move. The moves are drawn only with their pictures (the name shows in the tip), with the colors of Windows,
/// so it follows the light and dark look of the program.
/// </summary>
public sealed class SkillWheel : Control
{
    public const int Slots = 8;
    private const float InnerRatio = 0.40f;
    private string[] Names = new string[Slots];
    private Image?[] Icons = new Image?[Slots];
    private int SelectedSlot;
    private int HoverSlot = -1;
    private int DragFrom = -1;
    private Point DragStart;
    private bool Dragging;
    private Point MousePoint;
    private readonly ToolTip Tip = new();

    /// <summary>The slot that was selected by the user (0 to 7).</summary>
    public int Selected
    {
        get => SelectedSlot;
        set
        {
            if (value == SelectedSlot)
                return;
            SelectedSlot = Math.Clamp(value, 0, Slots - 1);
            Invalidate();
        }
    }

    /// <summary>Raised when the user clicks another place.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Raised when a place is dragged onto another one: (from, to).</summary>
    public event Action<int, int>? SlotsSwapped;

    /// <summary>Raised when a move from the list is dropped on a place: (place, move number).</summary>
    public event Action<int, int>? MoveDropped;

    public SkillWheel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AllowDrop = true;
        TabStop = true;
        DoubleBuffered = true;
        MinimumSize = new Size(220, 220);
        for (int i = 0; i < Slots; i++)
            Names[i] = string.Empty;
    }

    /// <summary>Sets the names shown in the eight places (empty text = empty place).</summary>
    public void SetNames(string[] names) => SetSlots(names, []);

    /// <summary>Sets the names and the little pictures of the moves in the eight places (the pictures belong to the program: they are not disposed here).</summary>
    public void SetSlots(string[] names, Image?[] icons)
    {
        for (int i = 0; i < Slots; i++)
        {
            Names[i] = i < names.Length ? names[i] : string.Empty;
            Icons[i] = i < icons.Length ? icons[i] : null;
        }
        Invalidate();
    }

    // ---- Geometry ----

    private PointF Center => new(Width / 2f, Height / 2f);
    private float Outer => (Math.Min(Width, Height) / 2f) - 4f;
    private float Inner => Outer * InnerRatio;

    /// <summary>The place under a point, or -1. Place 1 is centered at the top, the others follow clockwise every 45 degrees.</summary>
    private int SlotAt(Point point)
    {
        var dx = point.X - Center.X;
        var dy = point.Y - Center.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        if (distance < Inner || distance > Outer)
            return -1;
        var angle = Math.Atan2(dx, -dy) * 180 / Math.PI; // 0 at the top, clockwise
        if (angle < 0)
            angle += 360;
        return (int)Math.Floor((angle + 22.5) % 360 / 45);
    }

    private GraphicsPath Wedge(int slot, float outer, float inner)
    {
        // GDI+ measures angles from 3 o'clock, clockwise.
        var start = -90f + (slot * 45f) - 22.5f + 0.8f;
        var sweep = 45f - 1.6f;
        var c = Center;
        var outerRect = new RectangleF(c.X - outer, c.Y - outer, outer * 2, outer * 2);
        var innerRect = new RectangleF(c.X - inner, c.Y - inner, inner * 2, inner * 2);
        var path = new GraphicsPath();
        path.AddArc(outerRect, start, sweep);
        path.AddArc(innerRect, start + sweep, -sweep);
        path.CloseFigure();
        return path;
    }

    private PointF WedgeCenter(int slot)
    {
        var radius = (Outer + Inner) / 2f;
        var angle = (slot * 45f) * Math.PI / 180;
        return new PointF(Center.X + (float)(Math.Sin(angle) * radius), Center.Y - (float)(Math.Cos(angle) * radius));
    }

    // ---- Colors from the Windows palette ----

    private static Color Mix(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + ((b.R - a.R) * amount)), (int)(a.G + ((b.G - a.G) * amount)), (int)(a.B + ((b.B - a.B) * amount)));

    // ---- Painting ----

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);
        if (Outer < 40)
            return;

        var idle = Mix(SystemColors.Window, SystemColors.ControlDark, 0.18f);
        var hover = Mix(SystemColors.Window, SystemColors.Highlight, 0.18f);
        var selected = Mix(SystemColors.Window, SystemColors.Highlight, 0.42f);
        var line = Mix(SystemColors.Window, SystemColors.ControlDark, 0.55f);

        for (int i = 0; i < Slots; i++)
        {
            using var path = Wedge(i, Outer, Inner);
            var fill = i == SelectedSlot ? selected : i == HoverSlot ? hover : idle;
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using (var pen = new Pen(i == SelectedSlot ? SystemColors.Highlight : line, i == SelectedSlot ? 2f : 1f))
                g.DrawPath(pen, path);
            DrawSlotText(g, i);
        }

        // The middle: the name of the selected move.
        var c = Center;
        var middle = new RectangleF(c.X - Inner + 3, c.Y - Inner + 3, (Inner - 3) * 2, (Inner - 3) * 2);
        using (var brush = new SolidBrush(SystemColors.Control))
            g.FillEllipse(brush, middle);
        using (var pen = new Pen(line))
            g.DrawEllipse(pen, middle);
        var selectedName = string.IsNullOrEmpty(Names[SelectedSlot]) ? Loc.T("(Empty)") : Names[SelectedSlot];
        var textRect = new RectangleF(c.X - Inner + 12, c.Y - (Inner * 0.6f), (Inner - 12) * 2, Inner * 1.2f);
        if (Icons[SelectedSlot] is { } bigIcon)
        {
            // Picture above, name below it.
            var size = Math.Clamp(Inner * 0.62f, 20f, 56f);
            DrawIcon(g, bigIcon, new RectangleF(c.X - (size / 2), c.Y - (Inner * 0.70f), size, size));
            textRect = new RectangleF(c.X - Inner + 12, c.Y - (Inner * 0.70f) + size + 2, (Inner - 12) * 2, (Inner * 0.70f) - size + (Inner * 0.62f) - 2);
        }
        DrawFitted(g, selectedName, textRect, SystemColors.ControlText, bold: true, maxSize: 11f);

        // Dragging: a small label follows the mouse.
        if (Dragging && DragFrom >= 0)
        {
            var text = string.IsNullOrEmpty(Names[DragFrom]) ? Loc.T("(Empty)") : Names[DragFrom];
            using var font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            var size = g.MeasureString(text, font);
            var box = new RectangleF(MousePoint.X + 12, MousePoint.Y + 12, size.Width + 12, size.Height + 6);
            box.X = Math.Min(box.X, Width - box.Width - 1);
            box.Y = Math.Min(box.Y, Height - box.Height - 1);
            using (var brush = new SolidBrush(SystemColors.Highlight))
                g.FillRectangle(brush, box);
            using var textBrush = new SolidBrush(SystemColors.HighlightText);
            g.DrawString(text, font, textBrush, box.X + 6, box.Y + 3);
        }

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(SystemColors.Highlight) { DashStyle = DashStyle.Dot };
            g.DrawEllipse(pen, c.X - Outer - 2, c.Y - Outer - 2, (Outer + 2) * 2, (Outer + 2) * 2);
        }
    }

    private void DrawSlotText(Graphics g, int slot)
    {
        var center = WedgeCenter(slot);
        var thickness = Outer - Inner;
        var name = Names[slot];
        if (Icons[slot] is { } icon)
        {
            // Only the picture, as big as the place allows (the name is in the middle and in the tip when the mouse is over it).
            var middleRadius = (Outer + Inner) / 2f;
            var size = Math.Clamp(Math.Min(thickness, middleRadius * 0.76f) * 0.80f, 16f, 120f);
            DrawIcon(g, icon, new RectangleF(center.X - (size / 2f), center.Y - (size / 2f), size, size));
        }
        else
        {
            // No picture for this move: the name is drawn instead, so the place is never blank.
            var width = thickness * 1.05f;
            var height = thickness * 0.62f;
            var rect = new RectangleF(center.X - (width / 2), center.Y - (height / 2), width, height);
            DrawFitted(g, string.IsNullOrEmpty(name) ? "—" : name, rect, string.IsNullOrEmpty(name) ? SystemColors.GrayText : SystemColors.ControlText, bold: false, maxSize: 9.5f);
        }

        // The number of the place sits at the outer edge.
        var angle = (slot * 45f) * Math.PI / 180;
        var radius = Outer - 10f;
        var numberCenter = new PointF(Center.X + (float)(Math.Sin(angle) * radius), Center.Y - (float)(Math.Cos(angle) * radius));
        using var font = new Font(Font.FontFamily, 7.5f, FontStyle.Bold);
        using var brush = new SolidBrush(SystemColors.GrayText);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString((slot + 1).ToString(), font, brush, numberCenter, format);
    }

    private static void DrawIcon(Graphics g, Image icon, RectangleF box)
    {
        var old = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Keeps the proportions of the picture inside the box.
        g.DrawImage(icon, ImageLimit.Fit(icon.Size, box));
        g.InterpolationMode = old;
    }

    /// <summary>Draws text inside a box, wrapped, and makes the letters smaller until all of it fits. Nothing is ever cut.</summary>
    private void DrawFitted(Graphics g, string text, RectangleF rect, Color color, bool bold, float maxSize)
    {
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
        };
        using var brush = new SolidBrush(color);
        for (var size = maxSize; size >= 5.5f; size -= 0.5f)
        {
            using var font = new Font(Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular);
            var measured = g.MeasureString(text, font, new SizeF(rect.Width, 10000), format);
            var longestWord = 0f;
            foreach (var word in text.Split(' ', '-', '/'))
                longestWord = Math.Max(longestWord, g.MeasureString(word, font, new SizeF(10000, 10000), format).Width);
            if ((measured.Height <= rect.Height && longestWord <= rect.Width) || size <= 5.5f)
            {
                g.DrawString(text, font, brush, rect, format);
                return;
            }
        }
    }

    // ---- Mouse ----

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left)
            return;
        var slot = SlotAt(e.Location);
        if (slot < 0)
            return;
        DragFrom = slot;
        DragStart = e.Location;
        Dragging = false;
        if (slot != SelectedSlot)
        {
            SelectedSlot = slot;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Tip.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        MousePoint = e.Location;
        if (DragFrom >= 0 && e.Button == MouseButtons.Left)
        {
            if (!Dragging && (Math.Abs(e.X - DragStart.X) > 6 || Math.Abs(e.Y - DragStart.Y) > 6))
                Dragging = true;
            if (Dragging)
                Cursor = Cursors.SizeAll;
        }
        var hover = SlotAt(e.Location);
        if (hover != HoverSlot || Dragging)
        {
            HoverSlot = hover;
            Invalidate();
            Tip.SetToolTip(this, !Dragging && hover >= 0 && !string.IsNullOrEmpty(Names[hover]) ? Names[hover] : string.Empty);
        }
        if (!Dragging)
            Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var from = DragFrom;
        var wasDragging = Dragging;
        DragFrom = -1;
        Dragging = false;
        Cursor = Cursors.Default;
        var target = SlotAt(e.Location);
        Invalidate();
        if (wasDragging && from >= 0 && target >= 0 && target != from)
            SlotsSwapped?.Invoke(from, target);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (HoverSlot != -1 && !Dragging)
        {
            HoverSlot = -1;
            Invalidate();
        }
    }

    // ---- Keyboard: arrows turn the selection around the wheel ----

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var step = e.KeyCode is Keys.Right or Keys.Down ? 1 : e.KeyCode is Keys.Left or Keys.Up ? -1 : 0;
        if (step == 0)
            return;
        SelectedSlot = (SelectedSlot + step + Slots) % Slots;
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    // ---- Drop a move from the list ----

    protected override void OnDragEnter(DragEventArgs drgevent)
    {
        base.OnDragEnter(drgevent);
        drgevent.Effect = drgevent.Data?.GetDataPresent(typeof(MoveDrag)) == true ? DragDropEffects.Copy : DragDropEffects.None;
    }

    protected override void OnDragOver(DragEventArgs drgevent)
    {
        base.OnDragOver(drgevent);
        var slot = SlotAt(PointToClient(new Point(drgevent.X, drgevent.Y)));
        drgevent.Effect = slot >= 0 && drgevent.Data?.GetDataPresent(typeof(MoveDrag)) == true ? DragDropEffects.Copy : DragDropEffects.None;
        if (slot != HoverSlot)
        {
            HoverSlot = slot;
            Invalidate();
        }
    }

    protected override void OnDragLeave(EventArgs e)
    {
        base.OnDragLeave(e);
        HoverSlot = -1;
        Invalidate();
    }

    protected override void OnDragDrop(DragEventArgs drgevent)
    {
        base.OnDragDrop(drgevent);
        var slot = SlotAt(PointToClient(new Point(drgevent.X, drgevent.Y)));
        HoverSlot = -1;
        Invalidate();
        if (slot >= 0 && drgevent.Data?.GetData(typeof(MoveDrag)) is MoveDrag move)
            MoveDropped?.Invoke(slot, move.Move);
    }

    /// <summary>What is carried when a move is dragged from the list to the wheel.</summary>
    public sealed record MoveDrag(int Move);
}
