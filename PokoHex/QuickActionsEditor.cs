using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// The "Quick actions" part of the Player tab: every one-click action of the program in one list (what used to be the shortcut buttons),
/// each with a small mark on the right that tells its state: green "Done" when there is nothing left for it to do, "N missing" when there is,
/// and for the switches "On" (green) or "Off". The marks are updated when the part is shown and after every click.
/// </summary>
public sealed class QuickActionsEditor : UserControl
{
    /// <summary>The small rounded mark with the state of one action.</summary>
    private sealed class Pill : Control
    {
        public enum Kind { None, Done, Missing, Off }

        private Kind State = Kind.None;
        private string Words = string.Empty;

        public Pill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(170, 28);
            TabStop = false;
        }

        public void Set(Kind kind, string text)
        {
            State = kind;
            Words = text;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var (fill, edge, ink) = State switch
            {
                Kind.Done => (Color.FromArgb(16, 124, 16), Color.FromArgb(10, 90, 10), Color.White),
                Kind.Missing => (Color.FromArgb(255, 241, 200), Color.FromArgb(214, 160, 0), Color.FromArgb(90, 60, 0)),
                _ => (Color.FromArgb(228, 228, 228), Color.FromArgb(170, 170, 170), Color.FromArgb(70, 70, 70)),
            };
            var box = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = new GraphicsPath();
            var d = box.Height;
            path.AddArc(box.X, box.Y, d, d, 90, 180);
            path.AddArc(box.Right - d, box.Y, d, d, 270, 180);
            path.CloseFigure();
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using (var pen = new Pen(edge))
                g.DrawPath(pen, path);

            var textLeft = 0;
            if (State == Kind.Done)
            {
                // A check mark, drawn (not written), so it never depends on the font.
                using var tick = new Pen(ink, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                var cy = Height / 2f;
                g.DrawLines(tick, [new PointF(12, cy), new PointF(17, cy + 5), new PointF(25, cy - 5)]);
                textLeft = 14;
            }
            var area = new Rectangle(textLeft, 0, Width - textLeft, Height);
            TextRenderer.DrawText(g, Words, Font, area, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    private sealed class Line
    {
        public required Panel Holder;
        public Label? Header;
        public Button? Action;
        public CheckBox? Switch;
        public Label? Info;
        public Pill? Mark;
        public string Title = string.Empty;
        public string Description = string.Empty;
        public Func<int>? Pending;
        public Func<bool>? IsOn;
        public string? MissingText;
    }

    private const int RowHeight = 52;
    private const int HeaderHeight = 36;

    private readonly List<Line> Lines = [];
    private bool Syncing;

    public QuickActionsEditor()
    {
        AutoScroll = true;
        Padding = new Padding(8, 4, 8, 8);
        Resize += (_, _) => Arrange();
    }

    public void AddHeader(string title)
    {
        var holder = new Panel { Height = HeaderHeight };
        var label = new Label { AutoSize = true, Font = new Font(Font, FontStyle.Bold), Location = new Point(8, 12) };
        holder.Controls.Add(label);
        Add(new Line { Holder = holder, Header = label, Title = title });
    }

    /// <summary>A button that does something. "pending" tells how many things are left for it to do (0 when all is done, -1 when it cannot work now).</summary>
    public void AddAction(string title, string description, Action run, Func<int> pending, string? missingText = null)
    {
        var line = NewLine(title, description);
        line.Pending = pending;
        line.MissingText = missingText;
        line.Action = new Button { Location = new Point(8, 9), Height = 34 };
        line.Action.Click += (_, _) =>
        {
            run();
            RefreshStates();
        };
        line.Holder.Controls.Add(line.Action);
        Add(line);
    }

    /// <summary>A switch (a button that stays pressed) for a setting.</summary>
    public void AddSwitch(string title, string description, Func<bool> isOn, Action<bool> set)
    {
        var line = NewLine(title, description);
        line.IsOn = isOn;
        line.Switch = new CheckBox { Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, Location = new Point(8, 9), Height = 34, Checked = isOn() };
        line.Switch.CheckedChanged += (_, _) =>
        {
            if (Syncing)
                return;
            set(line.Switch.Checked);
            RefreshStates();
        };
        line.Holder.Controls.Add(line.Switch);
        Add(line);
    }

    private Line NewLine(string title, string description)
    {
        var holder = new Panel { Height = RowHeight };
        var line = new Line { Holder = holder, Title = title, Description = description };
        line.Info = new Label { AutoSize = false, ForeColor = SystemColors.GrayText, Height = 40, Top = 6 };
        line.Mark = new Pill { Top = 12 };
        holder.Controls.AddRange([line.Info, line.Mark]);
        holder.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(60, SystemColors.ControlDark));
            e.Graphics.DrawLine(pen, 8, holder.Height - 1, holder.Width - 8, holder.Height - 1);
        };
        return line;
    }

    private void Add(Line line)
    {
        Lines.Add(line);
        Controls.Add(line.Holder);
        RefreshLanguage();
    }

    /// <summary>Writes the texts again, in the language of the program, and puts everything in its place.</summary>
    public void RefreshLanguage()
    {
        foreach (var line in Lines)
        {
            if (line.Header != null)
                line.Header.Text = Loc.T(line.Title);
            if (line.Action != null)
                line.Action.Text = Loc.T(line.Title);
            if (line.Switch != null)
                line.Switch.Text = Loc.T(line.Title);
            if (line.Info != null)
                line.Info.Text = Loc.T(line.Description);
        }
        RefreshStates();
    }

    /// <summary>Looks at the save again and updates the mark and the button of every action.</summary>
    public void RefreshStates()
    {
        Syncing = true;
        foreach (var line in Lines)
        {
            if (line.Mark == null)
                continue;
            if (line.Switch != null && line.IsOn != null)
            {
                var on = line.IsOn();
                line.Switch.Checked = on;
                line.Mark.Set(on ? Pill.Kind.Done : Pill.Kind.Off, Loc.T(on ? "On" : "Off"));
            }
            else if (line.Action != null && line.Pending != null)
            {
                int pending;
                try { pending = line.Pending(); }
                catch (Exception) { pending = -1; }
                line.Action.Enabled = pending >= 0;
                if (pending < 0)
                    line.Mark.Set(Pill.Kind.Off, Loc.T("No save open"));
                else if (pending == 0)
                    line.Mark.Set(Pill.Kind.Done, Loc.T("Done"));
                else
                    line.Mark.Set(Pill.Kind.Missing, line.MissingText != null ? Loc.T(line.MissingText) : pending == 1 ? Loc.T("1 missing") : Loc.F("{0} missing", pending));
            }
        }
        Syncing = false;
        Arrange();
    }

    /// <summary>The buttons are as wide as the longest title needs (no text is ever cut); the description takes the room that is left.</summary>
    private void Arrange()
    {
        if (Lines.Count == 0)
            return;
        var buttonWidth = 260;
        foreach (var line in Lines)
        {
            var button = (Control?)line.Action ?? line.Switch;
            if (button != null)
                buttonWidth = Math.Max(buttonWidth, TextRenderer.MeasureText(button.Text, button.Font).Width + 40);
        }
        var width = Math.Max(300, ClientSize.Width - Padding.Horizontal);
        var y = Padding.Top;
        SuspendLayout();
        foreach (var line in Lines)
        {
            line.Holder.SetBounds(Padding.Left, y + AutoScrollPosition.Y, width, line.Holder.Height);
            y += line.Holder.Height;
            if (line.Mark == null)
                continue;
            var button = (Control?)line.Action ?? line.Switch;
            if (button != null)
                button.Width = buttonWidth;
            line.Mark.Left = width - line.Mark.Width - 12;
            var left = 8 + buttonWidth + 14;
            line.Info!.SetBounds(left, 6, Math.Max(80, line.Mark.Left - left - 12), 40);
        }
        AutoScrollMinSize = new Size(0, y + Padding.Bottom);
        ResumeLayout();
    }
}
