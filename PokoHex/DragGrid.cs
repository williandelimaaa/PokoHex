using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// A grid of slots whose rows can be dragged with the mouse onto another row, one at a time or several together.
/// The grid only reports what was dropped where; the window decides what that means.
/// </summary>
public sealed class DragGrid : DataGridView
{
    public delegate void RowsDroppedHandler(IReadOnlyList<DataGridViewRow> sources, DataGridViewRow target, bool copy);

    /// <summary>Rows were dragged and dropped onto a row. Copy is true when Ctrl was held.</summary>
    public event RowsDroppedHandler? RowsDropped;

    /// <summary>Things dropped on the grid that are not rows (a save folder) are handed to the window, which knows what to do.</summary>
    public static DragEventHandler? ForwardEnter { get; set; }
    public static DragEventHandler? ForwardDrop { get; set; }

    private const string Format = "PokoHex.GridRows";
    private const int CtrlKey = 8;

    private bool Armed;
    private bool CollapseOnRelease;
    private DataGridViewRow? PressedRow;
    private Point PressPoint;
    private List<DataGridViewRow>? Dragging;
    private DragGhost? Ghost;
    private int DropRowIndex = -1;

    public DragGrid()
    {
        AllowDrop = true;
    }

    /// <summary>The grid of tiles that stands in front of this list reports its drops here, so the window handles them the same way.</summary>
    public void DropRows(IReadOnlyList<DataGridViewRow> sources, DataGridViewRow target, bool copy) => RowsDropped?.Invoke(sources, target, copy);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Armed = false;
        CollapseOnRelease = false;
        PressedRow = null;
        if (e.Button == MouseButtons.Left && ModifierKeys == Keys.None)
        {
            var hit = HitTest(e.X, e.Y);
            if (hit.Type == DataGridViewHitTestType.Cell && hit.RowIndex >= 0)
            {
                var row = Rows[hit.RowIndex];
                PressPoint = e.Location;
                PressedRow = row;
                if (row.Selected && SelectedRows.Count > 1)
                {
                    // Pressing a row that is part of the selection must not drop the others: they can all be dragged.
                    // If it turns out to be a plain click, the selection is narrowed when the button is released.
                    Armed = true;
                    CollapseOnRelease = true;
                    Focus();
                    return;
                }
                base.OnMouseDown(e);
                Armed = row.Selected;
                return;
            }
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Armed || e.Button != MouseButtons.Left)
            return;
        var size = SystemInformation.DragSize;
        if (new Rectangle(PressPoint.X - size.Width / 2, PressPoint.Y - size.Height / 2, size.Width, size.Height).Contains(e.Location))
            return;
        Armed = false;
        CollapseOnRelease = false;
        var rows = SelectedRows.Cast<DataGridViewRow>().OrderBy(z => z.Index).ToList();
        if (rows.Count == 0)
            return;
        Dragging = rows;
        Ghost = DragGhost.Create(rows, 48);
        try
        {
            DoDragDrop(new DataObject(Format, rows.Count), DragDropEffects.Move | DragDropEffects.Copy);
        }
        finally
        {
            Dragging = null;
            Ghost?.Dispose();
            Ghost = null;
            SetDropRow(-1);
        }
    }

    protected override void OnGiveFeedback(GiveFeedbackEventArgs e)
    {
        if (Ghost != null)
            Ghost.Feedback(e);
        else
            base.OnGiveFeedback(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (Armed && CollapseOnRelease && PressedRow != null && e.Button == MouseButtons.Left)
        {
            ClearSelection();
            CurrentCell = PressedRow.Cells[Math.Min(2, PressedRow.Cells.Count - 1)];
            PressedRow.Selected = true;
        }
        Armed = false;
        CollapseOnRelease = false;
        base.OnMouseUp(e);
    }

    private bool IsOwn(DragEventArgs e) => Dragging != null && e.Data?.GetDataPresent(Format) == true;

    private DragDropEffects EffectFor(DragEventArgs e)
    {
        var wanted = (e.KeyState & CtrlKey) != 0 ? DragDropEffects.Copy : DragDropEffects.Move;
        return (e.AllowedEffect & wanted) != 0 ? wanted : DragDropEffects.None;
    }

    private void SetDropRow(int index)
    {
        if (index == DropRowIndex)
            return;
        var old = DropRowIndex;
        DropRowIndex = index;
        if (old >= 0 && old < RowCount)
            InvalidateRow(old);
        if (index >= 0 && index < RowCount)
            InvalidateRow(index);
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        if (IsOwn(e))
            e.Effect = EffectFor(e);
        else if (ForwardEnter != null)
            ForwardEnter(this, e);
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
        var hit = HitTest(point.X, point.Y);
        SetDropRow(hit.Type == DataGridViewHitTestType.Cell ? hit.RowIndex : -1);
        // Near the top or bottom edge the list scrolls by itself, so far rows can be reached.
        var edge = Math.Max(RowTemplate.Height, 24);
        if (point.Y < ColumnHeadersHeight + edge / 2 && FirstDisplayedScrollingRowIndex > 0)
            FirstDisplayedScrollingRowIndex--;
        else if (point.Y > Height - edge && FirstDisplayedScrollingRowIndex >= 0 && FirstDisplayedScrollingRowIndex < RowCount - 1)
            FirstDisplayedScrollingRowIndex++;
    }

    protected override void OnDragLeave(EventArgs e)
    {
        SetDropRow(-1);
        base.OnDragLeave(e);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        if (!IsOwn(e))
        {
            if (ForwardDrop != null)
                ForwardDrop(this, e);
            else
                base.OnDragDrop(e);
            return;
        }
        var point = PointToClient(new Point(e.X, e.Y));
        var hit = HitTest(point.X, point.Y);
        var rows = Dragging;
        SetDropRow(-1);
        if (rows != null && hit.Type == DataGridViewHitTestType.Cell && hit.RowIndex >= 0)
            RowsDropped?.Invoke(rows, Rows[hit.RowIndex], EffectFor(e) == DragDropEffects.Copy);
    }

    protected override void OnRowPostPaint(DataGridViewRowPostPaintEventArgs e)
    {
        base.OnRowPostPaint(e);
        if (e.RowIndex == DropRowIndex && Dragging != null)
        {
            using var pen = new Pen(SystemColors.Highlight, 2);
            e.Graphics.DrawRectangle(pen, e.RowBounds.X + 1, e.RowBounds.Y + 1, e.RowBounds.Width - 3, e.RowBounds.Height - 3);
        }
    }
}
