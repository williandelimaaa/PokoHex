using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// The side panel shown while two or more slots are selected (in the bag and in the storage boxes): what to do with all of them
/// at once. The colors, the amount, copy / cut / duplicate / clear, and sending them to the other tab.
/// The panel only asks; the tab that owns it does the work (and keeps it undoable).
/// </summary>
public sealed class BatchPanel : Panel
{
    private readonly Label L_Info = new() { AutoSize = false, ForeColor = SystemColors.GrayText };
    private readonly Label L_Amount = new() { AutoSize = true, Text = "Amount:" };
    private readonly ItemPaintEditor Colors = new();
    private readonly NumericUpDown NUD_Amount = new() { Minimum = 1, Maximum = 255, Value = 99 };
    private readonly Button B_ApplyColor = new() { Text = "Apply color" };
    private readonly Button B_ApplyAmount = new() { Text = "Apply amount" };
    private readonly Button B_Copy = new() { Text = "Copy" };
    private readonly Button B_Cut = new() { Text = "Cut" };
    private readonly Button B_Duplicate = new() { Text = "Duplicate" };
    private readonly Button B_Clear = new() { Text = "Clear" };
    private readonly Button B_Send = new();
    private int LastMaxColors = -1;
    // Whether the colors and the note are on offer. Kept here because a child reads as hidden while the panel itself is hidden.
    private bool ShowColors, ShowInfo;

    public event Action<ushort?[]>? ApplyColorClicked;
    public event Action<int>? ApplyAmountClicked;
    public event Action? CopyClicked;
    public event Action? CutClicked;
    public event Action? DuplicateClicked;
    public event Action? ClearClicked;
    public event Action? SendClicked;

    /// <param name="sendText">The text of the button that sends the slots to the other tab (English; it is translated like the rest).</param>
    public BatchPanel(string sendText)
    {
        B_Send.Text = sendText;
        Visible = false;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        Colors.Visible = false;
        Colors.BatchChoiceChanged += (_, _) => B_ApplyColor.Enabled = Colors.HasBatchChoice;
        Colors.SizeChanged += (_, _) => DoLayout();
        B_ApplyColor.Enabled = false;
        B_ApplyColor.Click += (_, _) =>
        {
            var chosen = Colors.BatchColors();
            if (LastMaxColors > 0)
                Colors.LoadBatch(LastMaxColors); // the boxes go back to "No change", ready for the next time
            B_ApplyColor.Enabled = false;
            ApplyColorClicked?.Invoke(chosen);
        };
        B_ApplyAmount.Click += (_, _) => ApplyAmountClicked?.Invoke((int)NUD_Amount.Value);
        B_Copy.Click += (_, _) => CopyClicked?.Invoke();
        B_Cut.Click += (_, _) => CutClicked?.Invoke();
        B_Duplicate.Click += (_, _) => DuplicateClicked?.Invoke();
        B_Clear.Click += (_, _) => ClearClicked?.Invoke();
        B_Send.Click += (_, _) => SendClicked?.Invoke();
        Controls.AddRange([Colors, B_ApplyColor, L_Info, L_Amount, NUD_Amount, B_ApplyAmount, B_Copy, B_Cut, B_Duplicate, B_Clear, B_Send]);
    }

    /// <summary>
    /// Tells the panel what is selected: how many of the slots hold an item, the most colors any of those items takes,
    /// and how many of them can be painted at all. (The tab writes "N slots selected" in its own title line.)
    /// </summary>
    public void SetSelection(int filled, int maxColors, int paintable)
    {
        var hasColors = maxColors > 0;
        // The boxes keep what was chosen while the selection changes a little; they start again only when the colors on offer change.
        if (hasColors && maxColors != LastMaxColors)
        {
            Colors.LoadBatch(maxColors);
            B_ApplyColor.Enabled = false;
        }
        LastMaxColors = maxColors;
        ShowColors = hasColors;
        Colors.Visible = B_ApplyColor.Visible = hasColors;
        var info = filled == 0 ? Loc.T("The selected slots are empty.")
            : !hasColors ? Loc.T("None of the selected items can be painted.")
            : paintable < filled ? Loc.F("The colors apply to {0} of the {1} items; the others take no color.", paintable, filled)
            : string.Empty;
        L_Info.Text = info;
        ShowInfo = info.Length != 0;
        L_Info.Visible = ShowInfo;
        var any = filled != 0;
        B_ApplyAmount.Enabled = B_Copy.Enabled = B_Cut.Enabled = B_Duplicate.Enabled = B_Clear.Enabled = B_Send.Enabled = any;
        if (!any)
            B_ApplyColor.Enabled = false;
        DoLayout();
    }

    /// <summary>The panel is never narrower than its words need (the text of a button is never cut, in any language).</summary>
    public int RequiredWidth
    {
        get
        {
            var scale = DeviceDpi / 96f;
            int S(int value) => (int)Math.Round(value * scale);
            int Need(Button button) => TextRenderer.MeasureText(button.Text, button.Font).Width + S(28);
            var half = new[] { Need(B_Copy), Need(B_Cut), Need(B_Duplicate), Need(B_Clear) }.Max();
            var amount = TextRenderer.MeasureText(L_Amount.Text, L_Amount.Font).Width + S(6) + S(80) + S(8) + Need(B_ApplyAmount);
            return new[] { (2 * half) + S(8), amount, Need(B_Send), Need(B_ApplyColor) }.Max();
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
            DoLayout();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        DoLayout();
    }

    /// <summary>Puts the controls one under the other, as wide as the panel, and gives the panel the height they need.</summary>
    public void DoLayout()
    {
        var width = ClientSize.Width;
        if (width <= 0 || IsDisposed)
            return;
        var scale = DeviceDpi / 96f;
        int S(int value) => (int)Math.Round(value * scale);
        var y = 0;
        void Place(Control control, bool shown, int gap, int height)
        {
            if (!shown)
                return;
            y += S(gap);
            control.SetBounds(0, y, width, height);
            y += height;
        }

        Place(Colors, ShowColors, 0, Colors.Height);
        Place(B_ApplyColor, ShowColors, 6, S(32));
        var infoHeight = L_Info.Text.Length == 0 ? 0
            : TextRenderer.MeasureText(L_Info.Text, L_Info.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + S(6);
        Place(L_Info, ShowInfo, 6, infoHeight);

        // Amount: the caption, the box and the button side by side.
        y += S(14);
        var row = S(32);
        L_Amount.Location = new Point(0, y + ((row - L_Amount.Height) / 2));
        NUD_Amount.SetBounds(L_Amount.Right + S(6), y + ((row - NUD_Amount.Height) / 2), S(80), NUD_Amount.Height);
        var buttonLeft = NUD_Amount.Right + S(8);
        B_ApplyAmount.SetBounds(buttonLeft, y, Math.Max(S(40), width - buttonLeft), row);
        y += row;

        // Copy, Cut / Duplicate, Clear: two by two.
        var gapX = S(8);
        var half = (width - gapX) / 2;
        y += S(14);
        B_Copy.SetBounds(0, y, half, row);
        B_Cut.SetBounds(half + gapX, y, width - half - gapX, row);
        y += row + S(6);
        B_Duplicate.SetBounds(0, y, half, row);
        B_Clear.SetBounds(half + gapX, y, width - half - gapX, row);
        y += row;
        Place(B_Send, true, 14, S(34));

        if (Height != y)
            Height = y;
    }
}
