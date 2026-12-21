using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>One line of a side panel: the controls that sit side by side, and the space above them (in 100% screen scaling units).</summary>
public readonly record struct PanelRow(int Gap, Control[] Controls);

/// <summary>Small helpers to lay out the side panel of the item editors, whatever the screen scaling is.</summary>
public static class PanelKit
{
    public static PanelRow Row(int gap, params Control[] controls) => new(gap, controls);

    /// <summary>
    /// Height that a label of the given width needs for all its lines. The label itself and the text measuring can break the lines
    /// a little differently, so both are asked and the taller answer wins (a last line is never cut), with a little room below.
    /// </summary>
    public static int WrappedHeight(Label label, int width)
    {
        var scale = label.DeviceDpi / 96f;
        var narrow = Math.Max(10, width - (int)(6 * scale));
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var measured = Math.Max(
            TextRenderer.MeasureText(label.Text, label.Font, new Size(width, int.MaxValue), flags).Height,
            TextRenderer.MeasureText(label.Text, label.Font, new Size(narrow, int.MaxValue), flags).Height);
        var asked = label.GetPreferredSize(new Size(narrow, 0)).Height;
        return Math.Max(measured, asked) + (int)(8 * scale);
    }

    /// <summary>
    /// Puts the rows one under the other, starting at <paramref name="top"/>. Hidden controls take no room, and the controls
    /// of one row are centered on each other. Returns the bottom of the last row.
    /// </summary>
    public static int Stack(Control host, int top, params PanelRow[] rows)
    {
        var scale = host.DeviceDpi / 96f;
        var y = top;
        foreach (var row in rows)
        {
            var shown = row.Controls.Where(z => z.Visible).ToList();
            if (shown.Count == 0)
                continue;
            y += (int)(row.Gap * scale);
            var height = shown.Max(z => z.Height);
            foreach (var control in shown)
                control.Top = y + (height - control.Height) / 2;
            y += height;
        }
        return y;
    }

    /// <summary>
    /// Like the other Stack, and also puts every row on the same left edge (<paramref name="left"/>, in 100% screen scaling units),
    /// so all the controls of the panel line up. The controls of one row follow each other with a small space between them.
    /// </summary>
    public static int Stack(Control host, int top, int left, params PanelRow[] rows)
    {
        var scale = host.DeviceDpi / 96f;
        var edge = (int)(left * scale);
        var space = (int)(8 * scale);
        var y = top;
        foreach (var row in rows)
        {
            var shown = row.Controls.Where(z => z.Visible).ToList();
            if (shown.Count == 0)
                continue;
            y += (int)(row.Gap * scale);
            var height = shown.Max(z => z.Height);
            var next = edge;
            foreach (var control in shown)
            {
                control.Left = next;
                control.Top = y + (height - control.Height) / 2;
                next = control.Right + space;
            }
            y += height;
        }
        return y;
    }

    /// <summary>A row of buttons that share the width of the panel, in the given proportions.</summary>
    public static TableLayoutPanel Buttons(int width, int height, params (Button Button, float Weight)[] columns)
    {
        var table = new TableLayoutPanel
        {
            ColumnCount = columns.Length,
            RowCount = 1,
            Size = new Size(width, height),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (var i = 0; i < columns.Length; i++)
        {
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, columns[i].Weight));
            var button = columns[i].Button;
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(i == 0 ? 0 : 3, 0, i == columns.Length - 1 ? 0 : 3, 0);
            table.Controls.Add(button, i, 0);
        }
        return table;
    }

    /// <summary>A thin line to separate groups of controls.</summary>
    public static Label Line(int width) => new()
    {
        AutoSize = false,
        Size = new Size(width, 2),
        BorderStyle = BorderStyle.Fixed3D,
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
    };

    /// <summary>A small bold title for a group of controls.</summary>
    public static Label Heading(string text, Font font) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font(font, FontStyle.Bold),
    };
}
