using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public partial class ItemPaintEditor : UserControl
{
    private ItemPaint Loaded;
    private bool Loading;
    private int ColorCount;
    private bool AllowsPattern;
    private bool GalleryOpen;
    private bool BatchMode;

    /// <summary>Raised in the mode for several items, when a color is chosen or the choices are cleared.</summary>
    public event EventHandler? BatchChoiceChanged;
    public bool HasChanges => ColorCount != 0 && Value != Loaded;
    public ItemPaint Value => new(GetValue(CB_Color1), GetValue(CB_Color2), GetValue(CB_Color3), GetValue(CB_Pattern));

    public ItemPaintEditor() => InitializeComponent();

    /// <summary>
    /// The editor for several items at once: every box starts with "No change", and only the boxes the items can have are shown
    /// (the most colors any of them takes).
    /// </summary>
    public void LoadBatch(int colorCount)
    {
        Loading = true;
        BatchMode = true;
        Loaded = default;
        ColorCount = colorCount;
        AllowsPattern = false;
        Visible = colorCount != 0;
        foreach (var box in new[] { CB_Color1, CB_Color2, CB_Color3 })
        {
            var choices = new List<ItemInfo> { new(PaletteIcons.NoChange, Loc.T("No change")) };
            choices.AddRange(Enumerable.Range(0, ItemPaintInfo.ColorCount + 1).Select(i => new ItemInfo((ushort)i, PaintColors.Name(i))));
            box.DataSource = choices;
            box.DisplayMember = nameof(ItemInfo.Text);
            box.ValueMember = nameof(ItemInfo.Value);
            box.SelectedIndex = 0;
            box.Enabled = true;
        }
        Bind(CB_Pattern, 0, 0, true);
        BindColorAll();
        CB_ColorAll.Enabled = true;
        ShowBoxes();
        SyncCaptions();
        UpdateTips();
        ApplyHeights();
        Loading = false;
    }

    /// <summary>The colors chosen in the mode for several items (null: "No change").</summary>
    public ushort?[] BatchColors() => new[] { CB_Color1, CB_Color2, CB_Color3 }.Select(z => GetValue(z) == PaletteIcons.NoChange ? (ushort?)null : GetValue(z)).ToArray();

    public bool HasBatchChoice => BatchMode && BatchColors().Any(z => z != null);

    /// <summary>
    /// Shows only the boxes the item has: one color, one box; two colors, two boxes; and so on. "All" appears only when there is
    /// more than one color. The boxes follow each other from the left, with no gaps.
    /// </summary>
    private void ShowBoxes()
    {
        var column = 0;
        var parts = new[] { (L_Color1, CB_Color1, 1), (L_Color2, CB_Color2, 2), (L_Color3, CB_Color3, 3), (L_ColorAll, CB_ColorAll, 2) };
        TLP_Paint.SuspendLayout();
        foreach (var (caption, box, needed) in parts)
        {
            var shown = ColorCount >= needed;
            caption.Visible = box.Visible = shown;
            if (!shown)
                continue;
            TLP_Paint.SetColumn(caption, column);
            TLP_Paint.SetColumn(box, column);
            column++;
        }
        TLP_Paint.ResumeLayout(true);
    }

    public void LoadItem(Item item)
    {
        Loading = true;
        BatchMode = false;
        Loaded = item.Paint;
        ColorCount = item.PaintCount;
        AllowsPattern = item.AllowsPattern;
        Visible = ColorCount != 0;
        Bind(CB_Color1, ItemPaintInfo.ColorCount, Loaded.Color1, false);
        Bind(CB_Color2, ItemPaintInfo.ColorCount, Loaded.Color2, false);
        Bind(CB_Color3, ItemPaintInfo.ColorCount, Loaded.Color3, false);
        Bind(CB_Pattern, item.AllowsPattern ? ItemPaintInfo.PatternCount : 0, Loaded.Pattern, true);
        CB_Color1.Enabled = ColorCount > 0 && Loaded.Pattern == 0;
        CB_Color2.Enabled = ColorCount > 1;
        CB_Color3.Enabled = ColorCount > 2;
        CB_Pattern.Enabled = item.AllowsPattern || Loaded.Pattern != 0;
        // The box that puts the same color on every part only makes sense for items with more than one part.
        BindColorAll();
        CB_ColorAll.Enabled = ColorCount > 1;
        ShowBoxes();
        SyncCaptions();
        UpdateTips();
        var area = GetValue(CB_PaintArea);
        var areas = Enumerable.Range(0, ColorCount).Select(i => new ItemInfo((ushort)i, Loc.F("Color {0}", i + 1))).ToList();
        if (ColorCount > 1)
            areas.Add(new(4, Loc.T("All colors")));
        if (AllowsPattern || Loaded.Pattern != 0)
            areas.Add(new(3, Loc.T("Pattern")));
        CB_PaintArea.DataSource = areas;
        CB_PaintArea.DisplayMember = nameof(ItemInfo.Text);
        CB_PaintArea.ValueMember = nameof(ItemInfo.Value);
        CB_PaintArea.SelectedValue = areas.Any(z => z.Value == area) ? area : (ushort)0;
        ApplyHeights();
        Loading = false;
        LoadGallery();
    }

    /// <summary>
    /// Gives the group and the whole editor their height in real pixels. The heights used to be plain numbers, which are right at 100% screen
    /// scaling only: at 150% or 175% the group was taller than the editor and the last rows (All colors, Pattern) were cut off.
    /// </summary>
    private void ApplyHeights()
    {
        int Scaled(int value) => (int)Math.Round(value * DeviceDpi / 96f);
        // The boxes of the colors are tall (their pictures are big enough to tell the colors apart); the heights of the rows follow them.
        foreach (var box in new[] { CB_Color1, CB_Color2, CB_Color3, CB_ColorAll })
            box.ItemHeight = Scaled(36);
        CB_Pattern.ItemHeight = Scaled(28);
        TLP_Paint.RowStyles[0].Height = Scaled(20);
        TLP_Paint.RowStyles[1].Height = Scaled(48);
        var paintHeight = Scaled(112);
        GB_Paint.Height = GalleryOpen ? Scaled(56) : paintHeight;
        Height = GalleryOpen && ColorCount != 0 ? Scaled(316) : paintHeight;
    }

    /// <summary>The words of the little windows over the boxes of the colors (the boxes show only pictures).</summary>
    private void UpdateTips()
    {
        var boxes = new[] { CB_Color1, CB_Color2, CB_Color3 };
        for (var i = 0; i < boxes.Length; i++)
            Tip.SetToolTip(boxes[i], Loc.F("Color {0}", i + 1) + ": " + ((boxes[i].SelectedItem as ItemInfo)?.Text ?? string.Empty));
        Tip.SetToolTip(CB_ColorAll, Loc.T("All colors"));
    }

    /// <summary>A box that cannot be used shows its caption faded too.</summary>
    private void SyncCaptions()
    {
        L_Color1.Enabled = CB_Color1.Enabled;
        L_Color2.Enabled = CB_Color2.Enabled;
        L_Color3.Enabled = CB_Color3.Enabled;
        L_Pattern.Enabled = CB_Pattern.Enabled;
        L_ColorAll.Enabled = CB_ColorAll.Enabled;
    }

    /// <summary>Fills the "All colors" box. It starts with nothing chosen: choosing a color there puts it on every part that has a color.</summary>
    private void BindColorAll()
    {
        var choices = Enumerable.Range(0, ItemPaintInfo.ColorCount + 1).Select(i => new ItemInfo((ushort)i, PaintColors.Name(i))).ToList();
        CB_ColorAll.DataSource = choices;
        CB_ColorAll.DisplayMember = nameof(ItemInfo.Text);
        CB_ColorAll.ValueMember = nameof(ItemInfo.Value);
        CB_ColorAll.SelectedIndex = -1;
    }

    /// <summary>The same color on every part (a pattern, if there is one, keeps the first part).</summary>
    private void SetAllColors(ushort value)
    {
        var loading = Loading;
        Loading = true;
        if (GetValue(CB_Pattern) == 0 && ColorCount > 0)
            CB_Color1.SelectedValue = value;
        if (ColorCount > 1)
            CB_Color2.SelectedValue = value;
        if (ColorCount > 2)
            CB_Color3.SelectedValue = value;
        Loading = loading;
        UpdateTips();
    }

    private void CB_ColorAll_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (Loading || CB_ColorAll.SelectedItem is not ItemInfo choice)
            return;
        SetAllColors(choice.Value);
        Loading = true;
        CB_ColorAll.SelectedIndex = -1; // ready for the next choice
        Loading = false;
        RefreshGallery();
        if (BatchMode)
            BatchChoiceChanged?.Invoke(this, EventArgs.Empty);
    }

    private static ushort GetValue(ComboBox box) => (box.SelectedItem as ItemInfo)?.Value ?? 0;

    private static void Bind(ComboBox box, int count, ushort value, bool pattern)
    {
        var choices = Enumerable.Range(0, count + 1)
            .Select(i => new ItemInfo((ushort)i, pattern ? i == 0 ? Loc.T("None") : Loc.F("Pattern {0}", i) : PaintColors.Name(i))).ToList();
        if (value > count)
            choices.Add(new(value, Loc.F("Unknown ({0})", value)));
        box.DataSource = choices;
        box.DisplayMember = nameof(ItemInfo.Text);
        box.ValueMember = nameof(ItemInfo.Value);
        box.SelectedValue = value;
    }

    private void CB_Pattern_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (!Loading)
        {
            CB_Color1.Enabled = ColorCount > 0 && GetValue(CB_Pattern) == 0;
            SyncCaptions();
            RefreshGallery();
        }
    }

    private void CB_Color_SelectedIndexChanged(object sender, EventArgs e)
    {
        UpdateTips();
        if (!Loading)
        {
            RefreshGallery();
            if (BatchMode)
                BatchChoiceChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void B_Gallery_Click(object sender, EventArgs e)
    {
        GalleryOpen = !GalleryOpen;
        P_Gallery.Visible = GalleryOpen;
        TLP_Paint.Visible = !GalleryOpen;
        ApplyHeights();
        B_Gallery.Text = Loc.T(GalleryOpen ? "Hide gallery" : "Gallery");
        LoadGallery();
    }

    private void CB_PaintArea_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (!Loading)
            LoadGallery();
    }

    private void LoadGallery()
    {
        if (!GalleryOpen || ColorCount == 0)
            return;
        if (IL_Swatches.Images.Count == 0)
        {
            for (ushort i = 1; i <= ItemPaintInfo.ColorCount; i++)
                IL_Swatches.Images.Add(PaintSprite.GetColor(i)!);
            for (ushort i = 1; i <= ItemPaintInfo.PatternCount; i++)
                IL_Swatches.Images.Add(PatternSprite.GetPattern(i)!);
        }
        var pattern = GetValue(CB_PaintArea) == 3;
        var count = pattern ? AllowsPattern ? ItemPaintInfo.PatternCount : 0 : ItemPaintInfo.ColorCount;
        FLP_Swatches.SuspendLayout();
        while (FLP_Swatches.Controls.Count != 0)
            FLP_Swatches.Controls[0].Dispose();
        for (ushort i = 0; i <= count; i++)
        {
            var name = pattern ? i == 0 ? Loc.T("None") : Loc.F("Pattern {0}", i) : PaintColors.Name(i);
            var button = new Button
            {
                Size = new Size(72, 70), Margin = new Padding(1), Tag = i,
                Text = pattern && i != 0 ? i.ToString() : name, AccessibleName = name,
                ImageList = IL_Swatches, ImageIndex = i == 0 ? -1 : pattern ? ItemPaintInfo.ColorCount + i - 1 : i - 1,
                TextImageRelation = TextImageRelation.ImageAboveText,
            };
            Tip.SetToolTip(button, name);
            button.Click += B_Swatch_Click;
            FLP_Swatches.Controls.Add(button);
        }
        FLP_Swatches.ResumeLayout();
        RefreshGallery();
        var selected = FLP_Swatches.Controls.Cast<Button>().FirstOrDefault(z => (ushort)z.Tag! == SelectedSwatch);
        if (selected != null)
            FLP_Swatches.ScrollControlIntoView(selected);
    }

    private int SelectedSwatch => GetValue(CB_PaintArea) switch
    {
        0 => GetValue(CB_Pattern) == 0 ? GetValue(CB_Color1) : -1,
        1 => GetValue(CB_Color2),
        2 => GetValue(CB_Color3),
        4 => AllSame() ? GetValue(CB_Color2) : -1,
        _ => GetValue(CB_Pattern),
    };

    /// <summary>True when every part of the item that can have a color has the same one.</summary>
    private bool AllSame()
    {
        var values = new List<ushort>();
        if (GetValue(CB_Pattern) == 0)
            values.Add(GetValue(CB_Color1));
        if (ColorCount > 1)
            values.Add(GetValue(CB_Color2));
        if (ColorCount > 2)
            values.Add(GetValue(CB_Color3));
        return values.Distinct().Count() == 1;
    }

    private void RefreshGallery()
    {
        foreach (Button button in FLP_Swatches.Controls)
        {
            var selected = (ushort)button.Tag! == SelectedSwatch;
            button.BackColor = selected ? SystemColors.Highlight : SystemColors.Control;
            button.ForeColor = selected ? SystemColors.HighlightText : SystemColors.ControlText;
        }
    }

    private void B_Swatch_Click(object? sender, EventArgs e)
    {
        if (sender is not Button { Tag: ushort value })
            return;
        switch (GetValue(CB_PaintArea))
        {
            case 0: CB_Pattern.SelectedValue = (ushort)0; CB_Color1.SelectedValue = value; break;
            case 1: CB_Color2.SelectedValue = value; break;
            case 2: CB_Color3.SelectedValue = value; break;
            case 3: CB_Pattern.SelectedValue = value; break;
            case 4: SetAllColors(value); break;
        }
        RefreshGallery();
    }

    private void CB_Paint_DrawItem(object sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (sender is not ComboBox box || e.Index < 0 || box.Items[e.Index] is not ItemInfo choice)
            return;
        var icon = new Rectangle(e.Bounds.Left + 3, e.Bounds.Top + 2, 28, e.Bounds.Height - 4);
        if (box == CB_Pattern)
        {
            var image = PatternSprite.GetPattern(choice.Value);
            if (image != null)
                e.Graphics.DrawImage(image, icon);
        }
        else if (choice.Value is > 0 and <= ItemPaintInfo.ColorCount)
        {
            e.Graphics.FillRectangle(Brushes.Gainsboro, icon);
            var image = PaintSprite.GetColor(choice.Value);
            if (image != null)
                e.Graphics.DrawImage(image, icon);
            e.Graphics.DrawRectangle(Pens.Gray, icon);
        }
        var text = new Rectangle(e.Bounds.Left + 38, e.Bounds.Top, e.Bounds.Width - 38, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, choice.Text, e.Font ?? box.Font, text, e.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        e.DrawFocusRectangle();
    }
}
