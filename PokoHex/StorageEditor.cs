using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public sealed class StorageEditor : UserControl
{
    private SaveFolder? SAV;
    private StageSave? Stage;
    private bool Loading;
    private int SelectedSlot;
    private readonly SlotUndo Undo = new();
    private Dictionary<ushort, string> Names = [];

    private readonly Label L_Found = new();
    private readonly NumericUpDown NUD_Box = new();
    private readonly DragGrid DGV_Slots = new();
    private readonly ItemTiles Tiles_Slots = new() { Name = "Tiles_Slots" };
    private readonly Label L_Slot = new();
    private readonly Label L_Amount = new();
    private readonly Label L_Several = PanelKit.Heading("Several slots", SystemFonts.DefaultFont);
    private readonly Label L_BagHeading = PanelKit.Heading("Between the box and the bag", SystemFonts.DefaultFont);
    private readonly Label L_BagSlot = new();
    private readonly Label Sep_Actions = PanelKit.Line(352);
    private readonly Label Sep_Bag = PanelKit.Line(352);
    private TableLayoutPanel P_Actions = null!;
    private TableLayoutPanel P_Multi = null!;
    private TableLayoutPanel P_Bag = null!;
    private readonly NumericUpDown NUD_Count = new();
    private readonly NumericUpDown NUD_Bag = new();
    private readonly Button B_Set = new();
    private readonly Button B_Clear = new();
    private readonly Button B_Copy = new();
    private readonly Button B_Paste = new();
    private readonly Button B_Duplicate = new();
    private readonly Button B_FromBag = new();
    private readonly Button B_ToBag = new();
    private readonly Button B_EmptyBox = new();
    private readonly Label L_Status = new();
    private readonly ItemSearchBar Bar_Search = new();
    private ItemInfo[] FullList = [];
    private ItemInfo[] ShownList = [];
    private readonly ItemPaintEditor Editor_Paint = new();
    private readonly Button B_Paint = new();
    private bool PaintShown;
    private readonly ContextMenuStrip Menu = new();
    private readonly ToolStripMenuItem M_Copy = new("Copy") { ShortcutKeyDisplayString = "Ctrl+C" };
    private readonly ToolStripMenuItem M_Cut = new("Cut") { ShortcutKeyDisplayString = "Ctrl+X" };
    private readonly ToolStripMenuItem M_Paste = new("Paste") { ShortcutKeyDisplayString = "Ctrl+V" };
    private readonly ToolStripMenuItem M_PasteEmpty = new("Paste into empty slots") { ShortcutKeyDisplayString = "Ctrl+Shift+V" };
    private readonly ToolStripMenuItem M_Duplicate = new("Duplicate") { ShortcutKeyDisplayString = "Ctrl+D" };
    private readonly ToolStripMenuItem M_Clear = new("Clear selected") { ShortcutKeyDisplayString = "Del" };
    private readonly ToolStripMenuItem M_SelectAll = new("Select all") { ShortcutKeyDisplayString = "Ctrl+A" };
    private readonly ToolStripMenuItem M_Undo = new("Undo") { ShortcutKeyDisplayString = "Ctrl+Z" };
    private readonly ToolStripMenuItem M_Redo = new("Redo") { ShortcutKeyDisplayString = "Ctrl+Y" };

    private readonly NumericUpDown NUD_First = new();
    private readonly NumericUpDown NUD_Boxes = new();
    private readonly NumericUpDown NUD_Amount = new();
    private readonly Button B_Fill = new();
    private readonly Button B_Empty = new();
    private readonly Label L_Result = new();
    private readonly CheckedListBox CL_Categories = new();
    private readonly ComboBox CB_Order = new();
    private readonly CheckBox CK_Split = new();
    private readonly Label L_Needed = new();
    private readonly Label L_CategoriesTitle = new();
    private readonly Button B_CatAll = new();
    private readonly Button B_CatNone = new();
    private bool UpdatingFill;
    private SplitContainer? SlotsSplit;

    public event EventHandler? BagChanged;

    public StorageEditor()
    {
        // The map is read as soon as a save is opened, so there is no button for it: only the text about what was found,
        // and it is kept at the bottom of the side panel, together with the other text.
        L_Found.Location = new Point(16, 0);
        L_Found.Size = new Size(352, 130);
        L_Found.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        L_Found.Text = "Open a save to read the big storage boxes.";

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var slotsPage = new TabPage("Edit slots");
        var fillPage = new TabPage("Fill by category");
        tabs.TabPages.AddRange([slotsPage, fillPage]);

        // Slot editor page
        var split = new SplitContainer();
        SlotsSplit = split;
        SplitGuard.Attach(split);
        split.Dock = DockStyle.Fill;
        split.Size = new Size(1000, 500);
        split.SplitterDistance = 460;
        split.Panel1MinSize = 300;
        split.Panel2MinSize = 360;
        split.FixedPanel = FixedPanel.Panel2;
        split.Panel2.AutoScroll = true;

        var boxPanel = new Panel { Dock = DockStyle.Top, Height = 74 };
        var boxLabel = new Label { Text = "Box number:", AutoSize = true, Location = new Point(8, 12) };
        NUD_Box.Location = new Point(110, 8);
        NUD_Box.Size = new Size(80, 23);
        NUD_Box.Minimum = 1;
        NUD_Box.Maximum = StageSave.BigBoxCapacity;
        NUD_Box.Value = 1;
        NUD_Box.Enabled = false;
        NUD_Box.ValueChanged += NUD_Box_ValueChanged;
        var itemView = new ViewSwitch { Location = new Point(8, 40) };
        boxPanel.Controls.AddRange([boxLabel, NUD_Box, itemView]);

        DGV_Slots.Dock = DockStyle.Fill;
        DGV_Slots.AllowUserToAddRows = false;
        DGV_Slots.AllowUserToDeleteRows = false;
        DGV_Slots.AllowUserToResizeRows = false;
        DGV_Slots.ReadOnly = true;
        // Dragging with the mouse, Shift+click and Ctrl+click select several slots at once.
        DGV_Slots.MultiSelect = true;
        DGV_Slots.ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
        DGV_Slots.RowHeadersVisible = false;
        DGV_Slots.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        DGV_Slots.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        DGV_Slots.BackgroundColor = SystemColors.Window;
        DGV_Slots.RowTemplate.Height = 36;
        DGV_Slots.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        DGV_Slots.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Slot", FillWeight = 15, SortMode = DataGridViewColumnSortMode.NotSortable });
        DGV_Slots.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 40, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        DGV_Slots.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Item", FillWeight = 65, SortMode = DataGridViewColumnSortMode.NotSortable });
        DGV_Slots.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Amount", FillWeight = 20, SortMode = DataGridViewColumnSortMode.NotSortable });
        DGV_Slots.CurrentCellChanged += DGV_Slots_CurrentCellChanged;
        DGV_Slots.CellMouseDown += DGV_Slots_CellMouseDown;
        DGV_Slots.ContextMenuStrip = Menu;
        split.Panel1.Controls.Add(DGV_Slots);
        split.Panel1.Controls.Add(boxPanel);
        // The grid of big tiles (10 in each row) that can be shown instead of the list.
        Tiles_Slots.Attach(DGV_Slots, iconColumn: 1, nameColumn: 2, numberColumn: 0, countColumn: 3, tipColumns: [], split);
        Tiles_Slots.ColorsOf = SlotColors;

        M_Copy.Click += (_, _) => CopySelected(cut: false);
        M_Cut.Click += (_, _) => CopySelected(cut: true);
        M_Paste.Click += (_, _) => PasteClipboard(intoEmpty: false);
        M_PasteEmpty.Click += (_, _) => PasteClipboard(intoEmpty: true);
        M_Duplicate.Click += (_, _) => DuplicateSelected();
        M_Clear.Click += (_, _) => ClearSelected();
        M_SelectAll.Click += (_, _) => DGV_Slots.SelectAll();
        M_Undo.Click += (_, _) => UndoLast();
        M_Redo.Click += (_, _) => RedoLast();
        Menu.Items.AddRange([M_Copy, M_Cut, M_Paste, M_PasteEmpty, new ToolStripSeparator(), M_Duplicate, M_Clear, new ToolStripSeparator(), M_SelectAll, M_Undo, M_Redo]);
        Menu.Opening += (_, _) => UpdateMenuState();

        L_Slot.AutoSize = true;
        L_Slot.Location = new Point(16, 16);
        L_Slot.Text = "Slot";
        L_Slot.Font = new Font(Font, FontStyle.Bold);
        L_Amount.Text = "Amount:";
        L_Amount.AutoSize = true;
        L_Amount.Location = new Point(16, 0);
        NUD_Count.Location = new Point(94, 0);
        NUD_Count.Size = new Size(90, 23);
        NUD_Count.Maximum = 255;
        B_Set.Text = "Set";
        B_Set.Font = new Font(Font, FontStyle.Bold);
        B_Set.Click += B_Set_Click;
        B_Clear.Text = "Clear slot";
        B_Clear.Click += (_, _) => ClearSelected();
        B_Copy.Text = "Copy";
        B_Copy.Click += (_, _) => CopySelected(cut: false);
        B_Paste.Text = "Paste";
        B_Paste.Enabled = false;
        B_Paste.Click += (_, _) => PasteClipboard(intoEmpty: false);
        B_Duplicate.Text = "Duplicate";
        B_Duplicate.Click += (_, _) => DuplicateSelected();
        P_Actions = PanelKit.Buttons(352, 38, (B_Set, 62f), (B_Clear, 38f));
        P_Multi = PanelKit.Buttons(352, 32, (B_Copy, 1f), (B_Paste, 1f), (B_Duplicate, 1f));
        L_Several.Text = "Several slots";
        L_BagHeading.Text = "Between the box and the bag";
        L_BagSlot.Text = "Bag slot (1-130):";
        L_BagSlot.AutoSize = true;
        L_BagSlot.Location = new Point(16, 0);
        NUD_Bag.Location = new Point(140, 0);
        NUD_Bag.Size = new Size(80, 23);
        NUD_Bag.Minimum = 1;
        NUD_Bag.Maximum = 130;
        NUD_Bag.Value = 1;
        B_FromBag.Text = "Bag to slot";
        B_FromBag.Click += B_FromBag_Click;
        B_ToBag.Text = "Slot to bag";
        B_ToBag.Click += B_ToBag_Click;
        P_Bag = PanelKit.Buttons(352, 32, (B_FromBag, 1f), (B_ToBag, 1f));
        B_EmptyBox.Text = "Empty this box";
        B_EmptyBox.Size = new Size(150, 30);
        B_EmptyBox.Location = new Point(16, 0);
        B_EmptyBox.Click += B_EmptyBox_Click;
        Editor_Paint.Location = new Point(16, 0);
        Editor_Paint.Size = new Size(352, 292);
        Editor_Paint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Editor_Paint.Visible = false;
        Editor_Paint.SizeChanged += (_, _) => PaintLayout();
        B_Paint.Text = "Apply color / pattern to the selected slots";
        B_Paint.Size = new Size(352, 30);
        B_Paint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        B_Paint.Visible = false;
        B_Paint.Click += B_Paint_Click;
        L_Status.Location = new Point(16, 0);
        L_Status.Size = new Size(352, 150);
        L_Status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        L_Status.Text = "Click a slot to select it. Drag over several slots, or use Shift and Ctrl, to select more.\r\nDrag the selected slots onto another slot to move them (hold Ctrl to copy).\r\nBag to slot and Slot to bag copy the whole item, with its color and pattern.\r\nRight-click: Copy, Cut, Paste, Duplicate and Clear.\r\nShortcuts: Ctrl+C copy, Ctrl+X cut, Ctrl+V paste, Ctrl+Shift+V paste into empty slots, Ctrl+D duplicate, Del clear, Ctrl+Z undo, Ctrl+A select all.\r\nCtrl+B bag to slot, Ctrl+Shift+B slot to bag.";
        L_Status.ForeColor = SystemColors.GrayText;
        L_Found.ForeColor = SystemColors.GrayText;
        Bar_Search.Location = new Point(16, 0);
        Bar_Search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Bar_Search.FilterChanged += (_, _) =>
        {
            if (FullList.Length == 0)
                return;
            ApplyItemFilter();
            Bar_Search.UpdateResults(ShownList);
        };
        Bar_Search.ChosenChanged += (_, _) =>
        {
            // "New items start with 99": a new item for an empty amount comes with 99 already typed.
            if (!Loading && AppSettings.NewItems99 && Bar_Search.Chosen is { Value: not 0 } && NUD_Count.Value == 0)
                NUD_Count.Value = 99;
        };
        Bar_Search.OpenListRequested += (_, _) => Bar_Search.ShowResults(ShownList);
        Bar_Search.SizeChanged += (_, _) => PaintLayout();
        Bar_Search.VisibleChanged += (_, _) => PaintLayout();
        DGV_Slots.RowsDropped += Slots_RowsDropped;
        split.Panel2.Controls.AddRange([L_Slot, Bar_Search, L_Amount, NUD_Count, Editor_Paint, B_Paint, Sep_Actions, P_Actions, L_Several, P_Multi,
            Sep_Bag, L_BagHeading, L_BagSlot, NUD_Bag, P_Bag, B_EmptyBox, L_Status, L_Found]);
        L_Status.TextChanged += (_, _) => PaintLayout();
        L_Found.TextChanged += (_, _) => PaintLayout();
        L_Status.SizeChanged += (_, _) => PaintLayout();
        L_Found.SizeChanged += (_, _) => PaintLayout();
        slotsPage.Controls.Add(split);

        // Fill page
        var help = new Label { Location = new Point(16, 16), Size = new Size(760, 150) };
        help.Text = "Fills big storage boxes with one stack of each item you choose. It works BEFORE you place the boxes: " +
            "each big storage box you place gets the next free box number (1, 2, 3...) and the game shows whatever is stored under that number.\r\n\r\n" +
            "1. The map is read by itself when the save is opened. First box to fill is set to the next free number.\r\n" +
            "2. Tick the categories you want (they are the same ones the game uses). The number of boxes is set for you.\r\n" +
            "3. Press Fill boxes, then File > Export save copy, load it in the game and place that many big storage boxes anywhere.\r\n\r\n" +
            "Each big box holds 60 stacks. Always keep a backup of your save.";
        var firstLabel = new Label { Text = "First box to fill:", AutoSize = true, Location = new Point(16, 186) };
        NUD_First.Location = new Point(220, 182);
        NUD_First.Size = new Size(90, 23);
        NUD_First.Minimum = 1;
        NUD_First.Maximum = StageSave.BigBoxCapacity;
        NUD_First.Value = 1;
        var boxesLabel = new Label { Text = "How many boxes to fill:", AutoSize = true, Location = new Point(16, 218) };
        NUD_Boxes.Location = new Point(220, 214);
        NUD_Boxes.Size = new Size(90, 23);
        NUD_Boxes.Minimum = 1;
        NUD_Boxes.Maximum = StageSave.BigBoxCapacity;
        NUD_Boxes.Value = 1;
        var amountAllLabel = new Label { Text = "Amount per item:", AutoSize = true, Location = new Point(16, 250) };
        NUD_Amount.Location = new Point(220, 246);
        NUD_Amount.Size = new Size(90, 23);
        NUD_Amount.Minimum = 1;
        NUD_Amount.Maximum = 99;
        NUD_Amount.Value = 99;
        var orderLabel = new Label { Text = "Order:", AutoSize = true, Location = new Point(16, 282) };
        CB_Order.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Order.Location = new Point(120, 278);
        CB_Order.Size = new Size(280, 23);
        BindOrder(0);
        CB_Order.SelectedIndexChanged += (_, _) => UpdateNeeded();
        CK_Split.Text = "Start each category in a new box";
        CK_Split.AutoSize = true;
        CK_Split.Location = new Point(16, 312);
        CK_Split.CheckedChanged += (_, _) => UpdateNeeded();
        L_Needed.Location = new Point(16, 342);
        L_Needed.Size = new Size(400, 36);
        L_CategoriesTitle.Text = "Categories to include:";
        L_CategoriesTitle.AutoSize = true;
        L_CategoriesTitle.Location = new Point(440, 186);
        CL_Categories.Location = new Point(440, 208);
        CL_Categories.Size = new Size(320, 220);
        CL_Categories.CheckOnClick = true;
        CL_Categories.IntegralHeight = false;
        CL_Categories.ItemCheck += (_, _) => { if (!UpdatingFill) BeginInvoke(new Action(UpdateNeeded)); };
        B_CatAll.Text = "All";
        B_CatAll.Location = new Point(440, 434);
        B_CatAll.Size = new Size(100, 28);
        B_CatAll.Click += (_, _) => SetAllCategories(true);
        B_CatNone.Text = "None";
        B_CatNone.Location = new Point(550, 434);
        B_CatNone.Size = new Size(100, 28);
        B_CatNone.Click += (_, _) => SetAllCategories(false);
        B_Fill.Text = "Fill boxes";
        B_Fill.Location = new Point(16, 392);
        B_Fill.Size = new Size(160, 30);
        B_Fill.Enabled = false;
        B_Fill.Click += B_Fill_Click;
        B_Empty.Text = "Empty boxes";
        B_Empty.Location = new Point(186, 392);
        B_Empty.Size = new Size(160, 30);
        B_Empty.Enabled = false;
        B_Empty.Click += B_Empty_Click;
        L_Result.Location = new Point(16, 474);
        L_Result.Size = new Size(760, 70);
        fillPage.Controls.AddRange([help, firstLabel, NUD_First, boxesLabel, NUD_Boxes, amountAllLabel, NUD_Amount, orderLabel, CB_Order, CK_Split, L_Needed,
            L_CategoriesTitle, CL_Categories, B_CatAll, B_CatNone, B_Fill, B_Empty, L_Result]);
        PopulateCategories(null);
        UpdateNeeded();

        SetSlotControlsEnabled(false);
        BindItems();
        Controls.Add(tabs);
        SlotClipboard.Changed += (_, _) => B_Paste.Enabled = Stage != null && SlotClipboard.HasItems;
    }

    public void LoadSave(SaveFolder save)
    {
        SAV = save;
        Stage = null;
        Undo.Clear();
        Loading = true;
        DGV_Slots.Rows.Clear();
        Loading = false;
        NUD_Box.Enabled = false;
        B_Fill.Enabled = B_Empty.Enabled = false;
        SetSlotControlsEnabled(false);
        L_Result.Text = string.Empty;
        ScanMap();
    }

    /// <summary>Called when the item-name language changes.</summary>
    public void RefreshLanguage()
    {
        BindItems();
        if (Stage != null)
            LoadBox();
    }

    /// <summary>Called when the program's own language changes, after Loc.Apply ran on the controls.</summary>
    public void RefreshUiLanguage()
    {
        Loc.Apply(Menu);
        Bar_Search.RefreshLanguage();
        BindItems();
        BindOrder(CB_Order.SelectedIndex < 0 ? 0 : CB_Order.SelectedIndex);
        PopulateCategories(CheckedCategories());
        UpdateNeeded();
        if (Stage != null)
        {
            ShowScan();
            LoadBox();
        }
        else if (SAV == null)
            L_Found.Text = Loc.T("Open a save to read the big storage boxes.");
        else
            ScanMap();
        PaintLayout();
    }

    private void SetSlotControlsEnabled(bool enabled)
    {
        Bar_Search.Enabled = NUD_Count.Enabled = NUD_Bag.Enabled = enabled;
        B_Set.Enabled = B_Clear.Enabled = B_Copy.Enabled = B_Duplicate.Enabled = enabled;
        B_FromBag.Enabled = B_ToBag.Enabled = B_EmptyBox.Enabled = B_Paint.Enabled = enabled;
        B_Paste.Enabled = enabled && SlotClipboard.HasItems;
    }

    private static ItemInfo[] GetAllItems() => GameInfo.Strings.ItemDataSource
        .Where(z => z.Value != 0 && ItemInfo.GetMenuIcon(z.Value) != 0).OrderBy(z => z.Value).ToArray();

    private void BindItems()
    {
        var wasLoading = Loading;
        Loading = true;
        var selected = Bar_Search.Chosen?.Value ?? (ushort)0;
        var source = GameInfo.Strings.ItemDataSource;
        Names = [];
        foreach (var item in source)
            Names[item.Value] = item.Text;
        var list = source.Where(z => z.Value != 0).ToList();
        FullList = new[] { new ItemInfo(0, "(Empty)") }.Concat(list.OrderBy(z => z.Text).ThenBy(z => z.Value)).ToArray();
        ApplyItemFilter();
        Bar_Search.SetChosen(FindItem(selected));
        Loading = wasLoading;
    }

    /// <summary>Builds the list of results from what the search bar lets through. Nothing is ever chosen for the person.</summary>
    private void ApplyItemFilter()
    {
        if (!Bar_Search.Active)
            Bar_Search.ClearNotes();
        ShownList = Bar_Search.Active ? Bar_Search.Filter(FullList) : FullList;
    }

    /// <summary>The item with this number, as the search bar shows it.</summary>
    private ItemInfo FindItem(ushort id) => FullList.FirstOrDefault(z => z.Value == id) ?? new ItemInfo(id, GetName(id));

    /// <summary>Shows an item as the chosen one in the search bar.</summary>
    private void SelectItem(ushort id) => Bar_Search.SetChosen(FindItem(id));

    private string GetName(ushort id) => id == 0 ? "(Empty)" : Names.TryGetValue(id, out var name) ? name : $"Item {id:D4}";

    /// <summary>Reads the map of the first area to find the big storage boxes. It runs by itself every time a save is opened.</summary>
    private void ScanMap()
    {
        if (SAV == null)
            return;
        try
        {
            Cursor = Cursors.WaitCursor;
            Stage = SAV.GetStage(1);
            Undo.Clear();
            ShowScan();
            NUD_First.Value = Math.Min(StageSave.BigBoxCapacity, Stage.BigBoxPartCount + 1);
            B_Fill.Enabled = B_Empty.Enabled = true;
            NUD_Box.Enabled = true;
            SetSlotControlsEnabled(true);
            SelectedSlot = 0;
            LoadBox();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException)
        {
            L_Found.Text = Loc.Msg(ex.Message);
        }
        finally { Cursor = Cursors.Default; }
    }

    private void ShowScan()
    {
        if (Stage == null)
            return;
        var used = new List<int>();
        for (int i = 0; i < StageSave.BigBoxCapacity; i++)
            if (Stage.IsBigBoxUsed(i))
                used.Add(i + 1);
        var list = used.Count == 0 ? Loc.T("none") : string.Join(", ", used.Take(40)) + (used.Count > 40 ? ", ..." : string.Empty);
        var all = GetAllItems().Length;
        var needed = (all + StageSave.BigBoxSlots - 1) / StageSave.BigBoxSlots;
        L_Found.Text = Loc.F("Big storage boxes on the map: {0}. Boxes with items: {1}.\r\nThe next box you place will be box {2}.\r\n{3} items need {4} boxes of {5} slots.",
            Stage.BigBoxPartCount, list, Stage.BigBoxPartCount + 1, all, needed, StageSave.BigBoxSlots);
    }

    private int CurrentBox => (int)NUD_Box.Value - 1;

    private void NUD_Box_ValueChanged(object? sender, EventArgs e)
    {
        if (Stage != null)
            LoadBox();
    }

    private void LoadBox()
    {
        if (Stage == null)
            return;
        Loading = true;
        try
        {
            DGV_Slots.Rows.Clear();
            for (int s = 0; s < StageSave.BigBoxSlots; s++)
            {
                var id = Stage.GetBigBoxItem(CurrentBox, s, out var count);
                DGV_Slots.Rows.Add(s + 1, ItemSprite.GetItemSprite(id), GetName(id), count);
            }
            DGV_Slots.CurrentCell = DGV_Slots.Rows[SelectedSlot].Cells[2];
        }
        finally { Loading = false; }
        LoadSlot();
    }

    private void DGV_Slots_CurrentCellChanged(object? sender, EventArgs e)
    {
        if (Loading || Stage == null || DGV_Slots.CurrentRow == null)
            return;
        SelectedSlot = DGV_Slots.CurrentRow.Index;
        LoadSlot();
    }

    private void DGV_Slots_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        // A right-click on a slot outside the selection selects that slot, like in Explorer.
        if (e.Button != MouseButtons.Right || e.RowIndex < 0 || Stage == null || DGV_Slots.Rows[e.RowIndex].Selected)
            return;
        DGV_Slots.ClearSelection();
        DGV_Slots.CurrentCell = DGV_Slots.Rows[e.RowIndex].Cells[2];
        DGV_Slots.Rows[e.RowIndex].Selected = true;
    }

    private void LoadSlot()
    {
        if (Stage == null)
            return;
        Loading = true;
        try
        {
            var id = Stage.GetBigBoxItem(CurrentBox, SelectedSlot, out var count);
            SelectItem(id);
            NUD_Count.Value = count;
            L_Slot.Text = Loc.F("Box {0}, slot {1} of {2}", CurrentBox + 1, SelectedSlot + 1, StageSave.BigBoxSlots);
            LoadPaint(Stage.GetBigBoxRaw(CurrentBox, SelectedSlot, out var paintCount), paintCount);
        }
        finally { Loading = false; }
    }

    /// <summary>A free-standing copy of one slot, so the color editor can read and change it without touching the save.</summary>
    private static Item MakeItem(uint raw, byte count)
    {
        var buffer = new byte[Item.SIZE];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer, raw);
        buffer[4] = count;
        return new Item(buffer);
    }

    /// <summary>The colors of the item in a slot of the open box, for the tiles of the grid.</summary>
    private IReadOnlyList<Color> SlotColors(int rowIndex)
    {
        if (Stage == null || rowIndex < 0 || rowIndex >= DGV_Slots.RowCount || DGV_Slots.Rows[rowIndex].Cells[0].Value is not int number)
            return [];
        var slot = number - 1;
        if (slot < 0 || slot >= StageSave.BigBoxSlots)
            return [];
        var raw = Stage.GetBigBoxRaw(CurrentBox, slot, out var count);
        return PaintColors.Of(MakeItem(raw, count));
    }

    private void LoadPaint(uint raw, byte count)
    {
        var item = MakeItem(raw, count);
        PaintShown = !item.IsEmpty && item.PaintCount != 0;
        if (PaintShown)
            Editor_Paint.LoadItem(item);
        Editor_Paint.Visible = PaintShown;
        PaintLayout();
    }

    /// <summary>Puts the controls of the side panel one under the other. Hidden ones (the colors of an item that takes none) take no room.</summary>
    private void PaintLayout()
    {
        B_Paint.Visible = PaintShown;
        FitSidePanel();
        FitLabelHeight(L_Status);
        FitLabelHeight(L_Found);
        L_Slot.Left = (int)(16 * DeviceDpi / 96f);
        PanelKit.Stack(Bar_Search, L_Slot.Bottom, 16,
            PanelKit.Row(10, Bar_Search),
            PanelKit.Row(12, L_Amount, NUD_Count),
            PanelKit.Row(12, Editor_Paint),
            PanelKit.Row(4, B_Paint),
            PanelKit.Row(12, Sep_Actions),
            PanelKit.Row(16, L_Several),
            PanelKit.Row(4, P_Multi),
            PanelKit.Row(12, P_Actions),
            PanelKit.Row(14, Sep_Bag),
            PanelKit.Row(12, L_BagHeading),
            PanelKit.Row(6, L_BagSlot, NUD_Bag),
            PanelKit.Row(6, P_Bag),
            PanelKit.Row(8, B_EmptyBox),
            PanelKit.Row(14, L_Status),
            PanelKit.Row(10, L_Found));
        // The two number boxes (Amount, Bag slot) start on the same column, after the longest of their words.
        var column = Math.Max(L_Amount.Right, L_BagSlot.Right) + (int)(8 * DeviceDpi / 96f);
        NUD_Count.Left = NUD_Bag.Left = column;
        if (SlotsSplit != null)
            SplitGuard.Update(SlotsSplit);
    }

    /// <summary>
    /// The side panel never gets narrower than its content needs (the words of every button and of the search boxes are never cut,
    /// in any language), however far the grid is dragged.
    /// </summary>
    private void FitSidePanel()
    {
        var split = SlotsSplit;
        if (split == null || split.Width <= 0)
            return;
        var scale = DeviceDpi / 96f;
        int Need(Button button) => TextRenderer.MeasureText(button.Text, button.Font).Width + (int)(28 * scale);
        var multi = (3 * new[] { Need(B_Copy), Need(B_Paste), Need(B_Duplicate) }.Max()) + 12;
        var actions = (int)Math.Ceiling(Math.Max(Need(B_Set) / 0.62, Need(B_Clear) / 0.38)) + 6;
        var bag = (2 * Math.Max(Need(B_FromBag), Need(B_ToBag))) + 9;
        var content = new[] { multi, actions, bag, Bar_Search.RequiredWidth, B_EmptyBox.Width }.Max();
        var wanted = (int)(16 * scale) + content + (int)(12 * scale) + SystemInformation.VerticalScrollBarWidth;
        var minimum = Math.Max((int)(310 * scale), wanted);
        try
        {
            if (split.Panel2MinSize != minimum && split.Width > split.Panel1MinSize + minimum + split.SplitterWidth)
                split.Panel2MinSize = minimum;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { }
    }

    /// <summary>Gives a text label the height its words need (no empty space under it, and the last line is never cut).</summary>
    private static void FitLabelHeight(Label label)
    {
        if (label.Width <= 0)
            return;
        var height = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + (int)(8 * label.DeviceDpi / 96f);
        if (label.Height != height)
            label.Height = height;
    }

    private void B_Paint_Click(object? sender, EventArgs e)
    {
        if (Stage == null || SAV == null || !PaintShown)
            return;
        var wanted = Editor_Paint.Value;
        var writes = new List<(int Slot, uint Raw, byte Count)>();
        var skipped = 0;
        foreach (var slot in SelectedSlots())
        {
            var raw = Stage.GetBigBoxRaw(CurrentBox, slot, out var count);
            var item = MakeItem(raw, count);
            if (item.IsEmpty || item.PaintCount == 0)
            {
                if (!item.IsEmpty)
                    skipped++;
                continue;
            }
            try { item.Paint = wanted; }
            catch (ArgumentException) { skipped++; continue; }
            if (item.RawValue != raw)
                writes.Add((slot, item.RawValue, count));
        }
        Apply(writes);
        LoadSlot();
        L_Status.Text = Loc.F("Painted {0} slot(s).", writes.Count) + (skipped != 0 ? " " + Loc.F("{0} slot(s) were left as they were because that item cannot take this color or pattern.", skipped) : string.Empty);
        PaintLayout();
    }

    private void RefreshRow(int slot)
    {
        if (Stage == null)
            return;
        var id = Stage.GetBigBoxItem(CurrentBox, slot, out var count);
        var row = DGV_Slots.Rows[slot];
        row.Cells[1].Value = ItemSprite.GetItemSprite(id);
        row.Cells[2].Value = GetName(id);
        row.Cells[3].Value = count;
    }

    // ---- Batch editing -------------------------------------------------------------------

    private List<int> SelectedSlots()
    {
        var list = DGV_Slots.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Index).OrderBy(z => z).ToList();
        if (list.Count == 0)
            list.Add(SelectedSlot);
        return list;
    }

    /// <summary>Slots were dragged with the mouse onto another slot: move them (swap if something is there), or copy with Ctrl.</summary>
    private void Slots_RowsDropped(IReadOnlyList<DataGridViewRow> sources, DataGridViewRow target, bool copy)
    {
        if (Stage == null)
            return;
        var plan = SlotMove.Plan(sources.Select(z => z.Index).ToList(), target.Index, Enumerable.Range(0, StageSave.BigBoxSlots).ToList(), copy,
            slot =>
            {
                var raw = Stage.GetBigBoxRaw(CurrentBox, slot, out var count);
                return (raw, count);
            }, out var needed, out var available);
        if (plan == null)
        {
            L_Status.Text = Loc.F("There are not enough slots from there: {0} needed, {1} available. Nothing was moved.", needed, available);
            return;
        }
        if (plan.Writes.Count == 0)
            return;
        Apply(plan.Writes);
        SelectSlots(plan.Targets);
        L_Status.Text = copy ? Loc.F("Copied {0} slot(s) by dragging.", sources.Count) : Loc.F("Moved {0} slot(s) by dragging.", sources.Count);
    }

    private void SelectSlots(IReadOnlyList<int> slots)
    {
        if (slots.Count == 0)
            return;
        Loading = true;
        try
        {
            DGV_Slots.ClearSelection();
            DGV_Slots.CurrentCell = DGV_Slots.Rows[slots[0]].Cells[2];
            foreach (var slot in slots)
                DGV_Slots.Rows[slot].Selected = true;
            SelectedSlot = slots[0];
        }
        finally { Loading = false; }
        LoadSlot();
    }

    /// <summary>How many slots of the open box are free (-1 when the boxes were not read yet).</summary>
    public int FreeSlotCount => Stage == null ? -1 : Enumerable.Range(0, StageSave.BigBoxSlots).Count(IsSlotEmpty);

    /// <summary>Puts items in the free slots of the open box, in order, and returns how many were placed. Can be undone.</summary>
    public int AddItems(IReadOnlyList<(ushort Id, byte Count)> items)
    {
        if (Stage == null || SAV == null)
            return 0;
        var empties = Enumerable.Range(0, StageSave.BigBoxSlots).Where(IsSlotEmpty).ToList();
        var writes = items.Take(empties.Count).Select((z, i) => (empties[i], (uint)z.Id, z.Count)).ToList();
        Apply(writes);
        if (writes.Count != 0)
        {
            Loading = true;
            try { DGV_Slots.CurrentCell = DGV_Slots.Rows[writes[0].Item1].Cells[2]; }
            finally { Loading = false; }
            LoadSlot();
        }
        return writes.Count;
    }

    /// <summary>Raises the amount of every item in every box to <paramref name="target"/> (never lowers it). Can be undone, box by box. Returns how many slots changed.</summary>
    /// <summary>How many filled slots of the boxes in use have fewer than "target" in the stack (nothing is changed).</summary>
    public int CountBelow(byte target)
    {
        if (Stage == null || SAV == null)
            return 0;
        var total = 0;
        for (int box = 0; box < StageSave.BigBoxCapacity; box++)
        {
            if (!Stage.IsBigBoxUsed(box))
                continue;
            for (int slot = 0; slot < StageSave.BigBoxSlots; slot++)
            {
                var raw = Stage.GetBigBoxRaw(box, slot, out var count);
                if ((raw & Item.ItemIdMask) != 0 && count < target)
                    total++;
            }
        }
        return total;
    }

    public int RaiseAllCounts(byte target)
    {
        if (Stage == null || SAV == null)
            return 0;
        var total = 0;
        for (int box = 0; box < StageSave.BigBoxCapacity; box++)
        {
            if (!Stage.IsBigBoxUsed(box))
                continue;
            var before = new List<SlotState>();
            for (int slot = 0; slot < StageSave.BigBoxSlots; slot++)
            {
                var raw = Stage.GetBigBoxRaw(box, slot, out var count);
                if ((raw & Item.ItemIdMask) == 0 || count >= target)
                    continue;
                before.Add(new SlotState(slot, raw, count));
                Stage.SetBigBoxRaw(box, slot, raw, target);
            }
            if (before.Count == 0)
                continue;
            Undo.Push(box, before);
            total += before.Count;
        }
        if (total != 0)
            LoadBox();
        return total;
    }

    private bool IsSlotEmpty(int slot) => (Stage!.GetBigBoxRaw(CurrentBox, slot, out _) & Item.ItemIdMask) == 0;

    /// <summary>Writes the slots of the current box, remembering how they were so Undo can bring them back.</summary>
    private void Apply(IReadOnlyList<(int Slot, uint Raw, byte Count)> writes)
    {
        if (Stage == null || SAV == null || writes.Count == 0)
            return;
        var before = writes.Select(z => z.Slot).Distinct().Select(slot =>
        {
            var raw = Stage.GetBigBoxRaw(CurrentBox, slot, out var count);
            return new SlotState(slot, raw, count);
        }).ToList();
        foreach (var (slot, raw, count) in writes)
        {
            Stage.SetBigBoxRaw(CurrentBox, slot, raw, count);
            var id = (ushort)(raw & Item.ItemIdMask);
            if (id != 0 && count != 0)
                SAV.Common.MarkObtained(id);
            RefreshRow(slot);
        }
        Undo.Push(CurrentBox, before);
    }

    private void CopySelected(bool cut)
    {
        if (Stage == null)
            return;
        var slots = SelectedSlots().Where(z => !IsSlotEmpty(z)).ToList();
        if (slots.Count == 0)
        {
            L_Status.Text = Loc.T("Nothing to copy, the selected slots are empty.");
            return;
        }
        SlotClipboard.Set(slots.Select(slot =>
        {
            var raw = Stage.GetBigBoxRaw(CurrentBox, slot, out var count);
            return (slot, raw, count);
        }));
        if (cut)
        {
            Apply(slots.Select(z => (z, 0u, (byte)0)).ToList());
            SelectSlots(slots);
        }
        L_Status.Text = Loc.F(cut ? "Cut {0} slot(s)." : "Copied {0} slot(s).", slots.Count);
    }

    private void PasteClipboard(bool intoEmpty)
    {
        if (Stage == null)
            return;
        if (!SlotClipboard.HasItems)
        {
            L_Status.Text = Loc.T("Nothing to paste. Copy or cut some slots first.");
            return;
        }
        var start = SelectedSlots()[0];
        var clip = SlotClipboard.Items;
        var writes = new List<(int Slot, uint Raw, byte Count)>();
        if (intoEmpty)
        {
            var empties = Enumerable.Range(start, StageSave.BigBoxSlots - start).Concat(Enumerable.Range(0, start)).Where(IsSlotEmpty).ToList();
            if (empties.Count < clip.Count)
            {
                L_Status.Text = Loc.F("There are not enough empty slots: {0} needed, {1} free. Nothing was changed.", clip.Count, empties.Count);
                return;
            }
            for (int i = 0; i < clip.Count; i++)
                writes.Add((empties[i], clip[i].Raw, clip[i].Count));
        }
        else
        {
            if (start + SlotClipboard.Span >= StageSave.BigBoxSlots)
            {
                L_Status.Text = Loc.F("It does not fit: the group needs {0} slots from slot {1}, but this one ends at slot {2}. Nothing was pasted.",
                    SlotClipboard.Span + 1, start + 1, StageSave.BigBoxSlots);
                return;
            }
            writes.AddRange(clip.Select(z => (start + z.Offset, z.Raw, z.Count)));
        }
        Apply(writes);
        var slots = writes.Select(z => z.Slot).Distinct().OrderBy(z => z).ToList();
        SelectSlots(slots);
        L_Status.Text = Loc.F("Pasted {0} slot(s) starting at slot {1}.", writes.Count, slots[0] + 1);
    }

    private void DuplicateSelected()
    {
        if (Stage == null)
            return;
        var sources = SelectedSlots().Where(z => !IsSlotEmpty(z)).ToList();
        if (sources.Count == 0)
        {
            L_Status.Text = Loc.T("Nothing to duplicate, the selected slots are empty.");
            return;
        }
        var empties = Enumerable.Range(0, StageSave.BigBoxSlots).Where(IsSlotEmpty).ToList();
        if (empties.Count < sources.Count)
        {
            L_Status.Text = Loc.F("There are not enough empty slots: {0} needed, {1} free. Nothing was changed.", sources.Count, empties.Count);
            return;
        }
        var writes = new List<(int Slot, uint Raw, byte Count)>();
        for (int i = 0; i < sources.Count; i++)
        {
            var raw = Stage.GetBigBoxRaw(CurrentBox, sources[i], out var count);
            writes.Add((empties[i], raw, count));
        }
        Apply(writes);
        SelectSlots(writes.Select(z => z.Slot).OrderBy(z => z).ToList());
        L_Status.Text = Loc.F("Duplicated {0} slot(s).", writes.Count);
    }

    private void ClearSelected()
    {
        if (Stage == null)
            return;
        var slots = SelectedSlots().Where(z => !IsSlotEmpty(z)).ToList();
        if (slots.Count == 0)
        {
            L_Status.Text = Loc.T("Slot emptied.");
            return;
        }
        Apply(slots.Select(z => (z, 0u, (byte)0)).ToList());
        SelectSlots(slots);
        L_Status.Text = Loc.F("Cleared {0} slot(s).", slots.Count);
    }

    public bool CanUndo => Stage != null && Undo.CanUndo;
    public bool CanRedo => Stage != null && Undo.CanRedo;
    public bool HasStage => Stage != null;

    /// <summary>The last message of the side panel (what the transfer commands report).</summary>
    public string StatusText => L_Status.Text;

    /// <summary>Same as the "Bag to slot" button: the bag slot (the one given, or the number in the box) goes into the selected slot of the box.</summary>
    public void BagToSlotCommand(int? bagSlot = null)
    {
        if (bagSlot is { } slot)
            NUD_Bag.Value = Math.Clamp(slot + 1, NUD_Bag.Minimum, NUD_Bag.Maximum);
        B_FromBag_Click(this, EventArgs.Empty);
    }

    /// <summary>Same as the "Slot to bag" button: the selected slot of the box goes into the bag slot (the one given, or the number in the box).</summary>
    public void SlotToBagCommand(int? bagSlot = null)
    {
        if (bagSlot is { } slot)
            NUD_Bag.Value = Math.Clamp(slot + 1, NUD_Bag.Minimum, NUD_Bag.Maximum);
        B_ToBag_Click(this, EventArgs.Empty);
    }

    public void UndoLast() => StepHistory(redo: false);

    public void RedoLast() => StepHistory(redo: true);

    /// <summary>Goes back one edit of the boxes (or forward again). The slots are put back as they were, and how they were just before is kept for the other direction.</summary>
    private void StepHistory(bool redo)
    {
        if (Stage == null)
            return;
        int box;
        SlotState[] states;
        if (!(redo ? Undo.TryPopRedo(out box, out states) : Undo.TryPop(out box, out states)))
        {
            L_Status.Text = Loc.T(redo ? "Nothing to redo." : "Nothing to undo.");
            return;
        }
        var current = states.Select(z =>
        {
            var raw = Stage.GetBigBoxRaw(box, z.Slot, out var count);
            return new SlotState(z.Slot, raw, count);
        }).ToArray();
        foreach (var state in states)
            Stage.SetBigBoxRaw(box, state.Slot, state.Raw, state.Count);
        if (redo)
            Undo.PushUndoKeepRedo(box, current);
        else
            Undo.PushRedo(box, current);
        if (box != CurrentBox)
            NUD_Box.Value = box + 1;
        else
            LoadBox();
        SelectSlots(states.Select(z => z.Slot).OrderBy(z => z).ToList());
        L_Status.Text = Loc.F(redo ? "Redone: {0} slot(s) changed again." : "Undone: {0} slot(s) restored.", states.Length);
    }

    // Commands the Edit menu of the window uses.
    public void CopyCommand(bool cut) => CopySelected(cut);
    public void PasteCommand(bool intoEmpty) => PasteClipboard(intoEmpty);
    public void DuplicateCommand() => DuplicateSelected();
    public void ClearCommand() => ClearSelected();
    public void SelectAllCommand() => DGV_Slots.SelectAll();

    private void UpdateMenuState()
    {
        var has = Stage != null;
        M_Copy.Enabled = M_Cut.Enabled = M_Duplicate.Enabled = M_Clear.Enabled = M_SelectAll.Enabled = has;
        M_Paste.Enabled = M_PasteEmpty.Enabled = has && SlotClipboard.HasItems;
        M_Undo.Enabled = has && Undo.CanUndo;
        M_Redo.Enabled = has && Undo.CanRedo;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Only while the slot list has the focus, so the boxes and fields keep their own Ctrl+C / Ctrl+V.
        if (Stage != null && (DGV_Slots.Focused || Tiles_Slots.Focused))
        {
            switch (keyData)
            {
                case Keys.Delete: ClearSelected(); return true;
                case Keys.Control | Keys.C: CopySelected(cut: false); return true;
                case Keys.Control | Keys.X: CopySelected(cut: true); return true;
                case Keys.Control | Keys.V: PasteClipboard(intoEmpty: false); return true;
                case Keys.Control | Keys.Shift | Keys.V: PasteClipboard(intoEmpty: true); return true;
                case Keys.Control | Keys.D: DuplicateSelected(); return true;
                case Keys.Control | Keys.A: DGV_Slots.SelectAll(); return true;
                case Keys.Control | Keys.B: BagToSlotCommand(); return true;
                case Keys.Control | Keys.Shift | Keys.B: SlotToBagCommand(); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---- Single-slot buttons ----------------------------------------------------------------

    private void B_Set_Click(object? sender, EventArgs e)
    {
        if (Stage == null || SAV == null)
            return;
        if (Bar_Search.Chosen is not ItemInfo item || Bar_Search.HasPendingText)
        {
            L_Status.Text = Loc.T("Select an item from the list.");
            return;
        }
        var count = (byte)NUD_Count.Value;
        if (item.Value != 0 && count == 0)
            count = 1;
        var slots = SelectedSlots();
        var writes = slots.Select(slot =>
        {
            if (item.Value == 0)
                return (slot, 0u, (byte)0);
            var current = Stage.GetBigBoxRaw(CurrentBox, slot, out _);
            // Keep the color and pattern when only the amount changes.
            var raw = (ushort)(current & Item.ItemIdMask) == item.Value ? current : item.Value;
            return (slot, raw, count);
        }).ToList();
        Apply(writes);
        SelectSlots(slots);
        L_Status.Text = item.Value == 0 ? Loc.T("Slot emptied.") : Loc.F("Set {0} x{1} in {2} slot(s).", item.Text, count, slots.Count);
    }

    private void B_FromBag_Click(object? sender, EventArgs e)
    {
        if (Stage == null || SAV == null)
            return;
        var bag = SAV.Common.Inventory[(int)NUD_Bag.Value - 1];
        if (bag.IsEmpty)
        {
            L_Status.Text = Loc.T("That bag slot is empty.");
            return;
        }
        Apply([(SelectedSlot, bag.RawValue, bag.Count)]);
        SelectSlots([SelectedSlot]);
        L_Status.Text = Loc.F("Copied {0} x{1} from bag slot {2} into slot {3}.", GetName(bag.ItemId), bag.Count, NUD_Bag.Value, SelectedSlot + 1);
    }

    private void B_ToBag_Click(object? sender, EventArgs e)
    {
        if (Stage == null || SAV == null)
            return;
        var raw = Stage.GetBigBoxRaw(CurrentBox, SelectedSlot, out var count);
        if ((raw & Item.ItemIdMask) == 0)
        {
            L_Status.Text = Loc.T("This slot is empty, nothing to copy.");
            return;
        }
        var bag = SAV.Common.Inventory[(int)NUD_Bag.Value - 1];
        bag.RawValue = raw;
        bag.Count = count;
        BagChanged?.Invoke(this, EventArgs.Empty);
        L_Status.Text = Loc.F("Copied slot {0} into bag slot {1}.", SelectedSlot + 1, NUD_Bag.Value);
    }

    private void B_EmptyBox_Click(object? sender, EventArgs e)
    {
        if (Stage == null)
            return;
        if (MessageBox.Show(this, Loc.F("This empties all {0} slots of box {1}.\r\n\r\nContinue?", StageSave.BigBoxSlots, CurrentBox + 1), "PokoHex",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        var slots = Enumerable.Range(0, StageSave.BigBoxSlots).Where(z => !IsSlotEmpty(z)).ToList();
        Apply(slots.Select(z => (z, 0u, (byte)0)).ToList());
        L_Status.Text = Loc.F("Box {0} emptied.", CurrentBox + 1);
    }

    // ---- Fill every item -----------------------------------------------------------------

    private bool TryGetRange(out int first, out int count)
    {
        first = (int)NUD_First.Value - 1;
        count = (int)NUD_Boxes.Value;
        if (first + count <= StageSave.BigBoxCapacity)
            return true;
        L_Result.Text = Loc.F("The last box would be number {0}, but only {1} are available.", first + count, StageSave.BigBoxCapacity);
        return false;
    }

    private static readonly string[] OrderNames =
    [
        "Category, then name",
        "Category, then item number",
        "Item number only",
    ];

    private void BindOrder(int index)
    {
        UpdatingFill = true;
        CB_Order.Items.Clear();
        foreach (var name in OrderNames)
            CB_Order.Items.Add(Loc.T(name));
        CB_Order.SelectedIndex = Math.Min(Math.Max(index, 0), OrderNames.Length - 1);
        UpdatingFill = false;
    }

    /// <summary>Index in <see cref="ItemCategories.All"/> of an item. Items nobody listed go to "Other".</summary>
    private static int CategoryOf(ushort id)
    {
        var c = ItemCategories.Of(id);
        return c >= 0 ? c : ItemCategories.All.Length - 1;
    }

    private bool[] CheckedCategories()
    {
        var result = new bool[ItemCategories.All.Length];
        for (int i = 0; i < result.Length; i++)
            result[i] = CL_Categories.Items.Count != result.Length || CL_Categories.GetItemChecked(i);
        return result;
    }

    private void PopulateCategories(bool[]? keep)
    {
        UpdatingFill = true;
        var all = GetAllItems();
        CL_Categories.Items.Clear();
        for (int i = 0; i < ItemCategories.All.Length; i++)
        {
            var n = all.Count(z => CategoryOf(z.Value) == i);
            CL_Categories.Items.Add(Loc.T(ItemCategories.All[i]) + " (" + n + ")", keep == null || keep[i]);
        }
        UpdatingFill = false;
    }

    private void SetAllCategories(bool value)
    {
        UpdatingFill = true;
        for (int i = 0; i < CL_Categories.Items.Count; i++)
            CL_Categories.SetItemChecked(i, value);
        UpdatingFill = false;
        UpdateNeeded();
    }

    /// <summary>The stacks to write: chosen categories, in the chosen order. Empty padding stacks (item 0) keep each category in its own box.</summary>
    private List<(ushort Item, byte Count)> BuildFillStacks(byte amount)
    {
        var chosen = CheckedCategories();
        var items = GetAllItems().Where(z => chosen[CategoryOf(z.Value)]).ToList();
        var order = CB_Order.SelectedIndex;
        var stacks = new List<(ushort Item, byte Count)>();
        if (order == 2)
        {
            foreach (var item in items.OrderBy(z => z.Value))
                stacks.Add((item.Value, amount));
            return stacks;
        }
        for (int c = 0; c < ItemCategories.All.Length; c++)
        {
            var group = items.Where(z => CategoryOf(z.Value) == c);
            var sorted = order == 0
                ? group.OrderBy(z => z.Text, StringComparer.CurrentCultureIgnoreCase).ThenBy(z => z.Value)
                : group.OrderBy(z => z.Value);
            var list = sorted.ToList();
            if (list.Count == 0)
                continue;
            if (CK_Split.Checked)
                while (stacks.Count % StageSave.BigBoxSlots != 0)
                    stacks.Add((0, 0));
            foreach (var item in list)
                stacks.Add((item.Value, amount));
        }
        return stacks;
    }

    private void UpdateNeeded()
    {
        if (UpdatingFill)
            return;
        CK_Split.Enabled = CB_Order.SelectedIndex != 2;
        var stacks = BuildFillStacks((byte)NUD_Amount.Value);
        var items = stacks.Count(z => z.Item != 0);
        var boxes = Math.Max(1, (stacks.Count + StageSave.BigBoxSlots - 1) / StageSave.BigBoxSlots);
        L_Needed.Text = Loc.F("{0} items chosen. They need {1} big storage boxes.", items, boxes);
        UpdatingFill = true;
        NUD_Boxes.Value = Math.Min(StageSave.BigBoxCapacity, boxes);
        UpdatingFill = false;
    }

    private void B_Fill_Click(object? sender, EventArgs e)
    {
        if (SAV == null || Stage == null || !TryGetRange(out var first, out var count))
            return;
        var all = BuildFillStacks((byte)NUD_Amount.Value);
        var chosenItems = all.Count(z => z.Item != 0);
        if (chosenItems == 0)
        {
            L_Result.Text = Loc.T("Tick at least one category first.");
            return;
        }
        var stacks = all.Take(count * StageSave.BigBoxSlots).ToList();
        var take = stacks.Count(z => z.Item != 0);
        var message = Loc.F("This replaces everything inside big storage box numbers {0} to {1} with {2} item stacks of {3}.\r\n\r\nContinue?",
            first + 1, first + count, take, NUD_Amount.Value);
        if (MessageBox.Show(this, message, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        Stage.SetBigBoxItems(first, count, stacks);
        Undo.Clear();
        foreach (var item in stacks.Where(z => z.Item != 0))
            SAV.Common.MarkObtained(item.Item);
        ShowScan();
        LoadBox();
        L_Result.Text = take < chosenItems
            ? Loc.F("Filled boxes {0} to {1} with {2} items. {3} items did not fit. Use File > Export save copy.", first + 1, first + count, take, chosenItems - take)
            : Loc.F("Filled boxes {0} to {1} with {2} items. Use File > Export save copy, then place {3} big storage boxes in the game.", first + 1, first + count, take, count);
    }

    private void B_Empty_Click(object? sender, EventArgs e)
    {
        if (SAV == null || Stage == null || !TryGetRange(out var first, out var count))
            return;
        if (MessageBox.Show(this, Loc.F("This empties big storage boxes {0} to {1}.\r\n\r\nContinue?", first + 1, first + count), "PokoHex",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        Stage.SetBigBoxItems(first, count, []);
        Undo.Clear();
        ShowScan();
        LoadBox();
        L_Result.Text = Loc.F("Emptied boxes {0} to {1}. Use File > Export save copy.", first + 1, first + count);
    }
}
