using System;
using System.Drawing;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// Keeps the right side of every split (the side panels of the tabs) from cutting anything: when its content needs more room than
/// the panel has (a big grid on the left, a bigger screen scaling, a longer translation), the panel is kept wide enough, and the
/// controls that stretch follow the real width of the panel. The panel only ever gets wider here, never narrower.
/// </summary>
public static class SplitGuard
{
    private static bool Busy;

    public static void Attach(SplitContainer split)
    {
        split.Panel2.SizeChanged += (_, _) => Update(split);
        split.SizeChanged += (_, _) => Update(split);
        split.VisibleChanged += (_, _) => Update(split);
        split.Panel2.ControlAdded += (_, _) => Update(split);
    }

    public static void Update(SplitContainer split)
    {
        if (Busy || !split.IsHandleCreated || !split.Visible || split.Width <= 0)
            return;
        Busy = true;
        try
        {
            var scale = split.DeviceDpi / 96f;
            var host = split.Panel2;
            var margin = (int)(12 * scale);
            var need = 0;
            foreach (Control c in host.Controls)
            {
                if (!c.Visible || c.Dock != DockStyle.None)
                    continue;
                var stretches = (c.Anchor & AnchorStyles.Left) != 0 && (c.Anchor & AnchorStyles.Right) != 0;
                need = Math.Max(need, c.Left + (stretches ? Required(c) : c.Width) + margin);
            }

            // Content that needs more than the panel has: the panel gets wider, as far as the left side allows.
            var room = host.ClientSize.Width;
            if (need > room && need < (int)(760 * scale))
            {
                var wanted = host.Width + (need - room);
                var largest = split.Width - split.Panel1MinSize - split.SplitterWidth;
                var target = Math.Min(wanted, largest);
                if (target > split.Panel2MinSize)
                    split.Panel2MinSize = target;
            }

            // The stretching controls take the width that is really free.
            room = host.ClientSize.Width;
            foreach (Control c in host.Controls)
            {
                if (!c.Visible || c.Dock != DockStyle.None || (c.Anchor & AnchorStyles.Left) == 0 || (c.Anchor & AnchorStyles.Right) == 0)
                    continue;
                var width = Math.Max(Required(c), room - c.Left - margin);
                if (c.Width != width)
                    c.Width = width;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { }
        finally { Busy = false; }
    }

    /// <summary>The narrowest a stretching control can be without cutting its text: for a row of buttons, what the words of every button need.</summary>
    private static int Required(Control c)
    {
        if (c is TableLayoutPanel table)
        {
            float sum = 0;
            foreach (ColumnStyle style in table.ColumnStyles)
                sum += style.Width;
            var need = 0;
            for (var i = 0; i < table.ColumnStyles.Count; i++)
            {
                if (table.GetControlFromPosition(i, 0) is not Button button || sum <= 0)
                    continue;
                var text = TextRenderer.MeasureText(button.Text, button.Font).Width + (int)(28 * c.DeviceDpi / 96f);
                need = Math.Max(need, (int)Math.Ceiling(text * sum / table.ColumnStyles[i].Width) + 6);
            }
            return need;
        }
        if (c is ItemSearchBar bar)
            return bar.RequiredWidth;
        if (c is BatchPanel batch)
            return batch.RequiredWidth;
        return c.MinimumSize.Width;
    }
}
