using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public partial class Main : Form
{
    private SaveFolder? SAV;
    private ItemInfo[] Items = GameInfo.Strings.ItemDataSource;
    private bool Loading;
    private int SelectedSlot;
    private int InventoryStart;
    private int InventorySortColumn;
    private bool InventorySortDescending;
    private bool ChangingSlot;
    private readonly SlotUndo BagUndo = new();
    private ContextMenuStrip BagMenu = null!;
    private ToolStripMenuItem M_Copy = null!, M_Cut = null!, M_Paste = null!, M_PasteEmpty = null!, M_Duplicate = null!, M_Clear = null!, M_SelectAll = null!, M_Undo = null!;

    public Main()
    {
        Loc.LoadSetting();
        AppSettings.Load();
        GameInfo.SetLanguage2Char(GameLanguage.GetLanguageIndex(AppSettings.ItemLanguage));
        GameInfo.SetCapitalizeItemNames(true);
        Items = GameInfo.Strings.ItemDataSource;
        Splash.Report(25);
        InitializeComponent();
        Splash.Report(60);
        Theme.Apply(this);
        Theme.AlignDropDown(Menu_Language.ComboBox);
        Icon = Branding.WindowIcon;
        InitBagMenu();
        InitEditing();
        RestoreWindow();
        Load += (_, _) => LayoutRight();
        Shown += (_, _) =>
        {
            BringToFrontOnStart();
            Splash.Finish();
        };
        Splash.Report(85);
        Editor_Storage.BagChanged += (_, _) => LoadInventory();
        Editor_Villagers.Status += text => L_Status.Text = text;
        Editor_Storage.BagTransferRequested += toBag => BagStorageTransfer(toBag);
        Editor_Storage.SendToBagRequested = BagReceiveItems;
        Editor_Library.FreeSlots = FavoritesFreeSlots;
        Editor_Library.Send = FavoritesSend;
        Editor_Library.SaveInfo = LibrarySaveInfoNow;
        Editor_Favorites.FreeSlots = FavoritesFreeSlots;
        Editor_Favorites.Send = FavoritesSend;
        CB_Inventory.SelectedIndex = 0;
        Menu_Language.SelectedIndex = GameLanguage.GetLanguageIndex(GameInfo.CurrentLanguage);
        Menu_UiLanguage.SelectedIndex = Loc.Portuguese ? 1 : 0;
        Menu_Language.ToolTipText = Loc.T("Portuguese item and text names come from the fan translation by LucianoNeo (github.com/LucianoNeo/pokemon-pokopia-pt-br).");
        foreach (var arg in Environment.GetCommandLineArgs().AsSpan(1))
        {
            if (Directory.Exists(arg) || File.Exists(arg))
                TryOpen(arg);
        }
        // Nothing was asked for: go on with the save that was open the last time.
        if (SAV == null && AppSettings.OpenLastSave && AppSettings.LastSavePath.Length != 0 && (Directory.Exists(AppSettings.LastSavePath) || File.Exists(AppSettings.LastSavePath)))
            TryOpen(AppSettings.LastSavePath);
    }

    private void Menu_OpenLast_Click(object? sender, EventArgs e)
    {
        AppSettings.OpenLastSave = Menu_OpenLast.Checked;
        AppSettings.Save();
    }

    private bool HasChanges => SAV != null && (SAV.IsEdited || TB_Name.Text != SAV.Common.PlayerName || HasSlotChanges || HasCoinsChanges || Editor_Villagers.HasChanges || Editor_Map.HasChanges || Editor_Skills.HasChanges || Editor_Reactions.HasChanges || Editor_Flags.HasChanges);

    private bool HasCoinsChanges => SAV?.Common.LifeCoinsEditable == true && NUD_LifeCoins.Value != SAV.Common.LifeCoins;

    private bool HasSlotChanges
    {
        get
        {
            if (SAV == null || Bar_Search.Chosen is not ItemInfo item)
                return false;
            var slot = SAV.Common.Inventory[SelectedSlot];
            return slot.ItemId != item.Value || slot.Count != NUD_Count.Value || Editor_Paint.HasChanges;
        }
    }

    private void Menu_Open_Click(object sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog { Description = Loc.T("Select the save folder containing your G00 and S00 folders"), UseDescriptionForTitle = true };
        if (dialog.ShowDialog() == DialogResult.OK)
            TryOpen(dialog.SelectedPath);
    }

    private void TryOpen(string path)
    {
        if (!ConfirmDiscard())
            return;
        try
        {
            var save = SaveFolder.Read(path);
            SAV = save;
            Loading = true;
            TB_Name.Text = save.Common.PlayerName;
            LastSaved = SaveStamp(save);
            NUD_LifeCoins.Visible = L_Coins.Visible = save.Common.LifeCoinsEditable;
            if (save.Common.LifeCoinsEditable)
                NUD_LifeCoins.Value = Math.Max(0, save.Common.LifeCoins);
            CB_Inventory.SelectedIndex = 0;
            InventoryStart = 0;
            TC_Editor.Enabled = true;
            Menu_Export.Enabled = true;
            Menu_Compare.Enabled = true;
            Menu_Backups.Enabled = true;
            Menu_ExportAgain.Enabled = true;
            Baseline = SaveFolder.Read(path);
            SelectedSlot = 0;
            BagUndo.Clear();
            B_Paste.Enabled = SlotClipboard.HasItems;
            Loading = false;
            BindItems();
            LoadInventory();
            Editor_Villagers.LoadSave(save.Common);
            LoadResidents(save);
            Editor_Map.LoadSave(save);
            Editor_Skills.LoadSave(save.Common);
            Editor_Reactions.LoadSave(save.Common);
            Editor_Wardrobe.LoadSave(save.Common);
            Editor_Collections.LoadSave(save.Common);
            Editor_Quick.RefreshStates();
            Editor_Flags.LoadSave(save.Common);
            Editor_Quests.LoadSave(save.Common);
            Editor_Photos.LoadSave(save);
            Editor_Catalogue.LoadSave(save.Common);
            Editor_Storage.LoadSave(save);
            RB_Skills.Checked = true;
            UpdatePlayerCard();
            UpdateTitle();
            UpdateStatus();
            AppSettings.LastSavePath = path;
            AppSettings.Save();
        }
        catch (UnsupportedSaveVersionException ex)
        {
            ShowUnsupportedVersion(ex);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            ShowError(Loc.Msg(ex.Message));
        }
        finally { Loading = false; }
    }

    /// <summary>Tells the Favorites tab which residents live in the save (for its "only the residents I already have" filter).</summary>
    private void LoadResidents(SaveFolder save)
    {
        var names = GameInfo.GetStrings("en").villagerlist;
        Editor_Favorites.SetResidents(save.Common.Villagers.Where(z => !z.IsEmpty).Select(z => (uint)z.Index < names.Length ? names[z.Index] : string.Empty));
    }

    private string GetItemName(ushort id) => Items.FirstOrDefault(z => z.Value == id)?.Text ?? (id == 0 ? "(Empty)" : $"Item {id:D4}");

    private void RB_FlagsSection_CheckedChanged(object? sender, EventArgs e)
    {
        // The first radio button is checked while the window is still being built.
        if (Editor_Quests == null || RB_QuestsList == null || Editor_Flags == null)
            return;
        Editor_Flags.Visible = RB_FlagsList.Checked;
        Editor_Quests.Visible = RB_QuestsList.Checked;
        if (RB_QuestsList.Checked && SAV != null)
        {
            Editor_Flags.SaveChanges();
            Editor_Quests.ReloadValues();
        }
    }

    /// <summary>Completing a quest can turn on flags and teach moves: show them again.</summary>
    private void ReloadAfterQuests()
    {
        Editor_Flags.ReloadValues();
        Editor_Skills.ReloadValues();
        Editor_Reactions.ReloadValues();
    }

    private void RB_PlayerSection_CheckedChanged(object sender, EventArgs e)
    {
        Editor_Skills.Visible = RB_Skills.Checked;
        Editor_Reactions.Visible = RB_Reactions.Checked;
        Editor_Wardrobe.Visible = RB_Wardrobe.Checked;
        Editor_Collections.Visible = RB_Collections.Checked;
        Editor_Quick.Visible = RB_Quick.Checked;
        if (RB_Quick.Checked)
            Editor_Quick.RefreshStates();
        // The catalogue and photo tabs can change what the collections show.
        if (RB_Collections.Checked && SAV != null)
            Editor_Collections.ReloadValues();
    }

    // ---- The card on top of the Player tab ----

    private DateTime? LastSaved;

    /// <summary>When the save was last written: the time of the main save file.</summary>
    private static DateTime? SaveStamp(SaveFolder save)
    {
        try
        {
            var path = Path.Combine(save.Folder, "G00", "CMNDAT.BIN");
            return File.Exists(path) ? File.GetLastWriteTime(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Shows the name, the time played and the date of the save, and puts the player's name in the window title.</summary>
    private void UpdatePlayerCard()
    {
        if (SAV == null)
        {
            L_PlayerName.Text = string.Empty;
            L_PlayerInfo.Text = string.Empty;
            return;
        }
        var name = SAV.Common.PlayerName;
        L_PlayerName.Text = name;
        var parts = new List<string>();
        if (LastSaved is DateTime saved)
            parts.Add(Loc.F("Last saved {0}", saved.ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture)));
        if (SAV.Common.PlaySeconds is double seconds)
            parts.Add(Loc.F("{0}h {1:00}m played", (int)(seconds / 3600), (int)(seconds % 3600 / 60)));
        L_PlayerInfo.Text = string.Join("   ·   ", parts);
        TitleBase = $"PokoHex / {name}";
        UpdateTitle();
        FixPlayerHeader();
    }

    private static int NameBytes(string text) => new UTF8Encoding(false).GetByteCount(text);

    private void TB_Name_TextChanged_Count()
    {
        var bytes = NameBytes(TB_Name.Text);
        var tooLong = bytes > SAV?.Common.Layout.PlayerNameSize - 1;
        L_RenameHint.ForeColor = tooLong ? System.Drawing.Color.Firebrick : SystemColors.GrayText;
        L_RenameHint.Text = tooLong ? Loc.F("Too long: {0} of 24 UTF-8 bytes.", bytes) : Loc.T("Up to 24 UTF-8 bytes. Every copy of the name is updated.");
        B_Rename.Enabled = SAV != null && !tooLong && TB_Name.Text.Trim().Length != 0 && TB_Name.Text != SAV.Common.PlayerName;
    }

    private void B_Rename_Click(object? sender, EventArgs e)
    {
        if (SAV == null)
            return;
        try
        {
            SAV.Common.PlayerName = TB_Name.Text.Trim();
        }
        catch (ArgumentException ex)
        {
            ShowError(Loc.Msg(ex.Message));
            return;
        }
        TB_Name.Text = SAV.Common.PlayerName;
        UpdatePlayerCard();
        TB_Name_TextChanged_Count();
        L_Status.Text = Loc.F("The player is now called {0}.", SAV.Common.PlayerName);
    }

    // ---- Shortcuts ----

    private const byte StackTarget = 99;

    private void B_MaxFriends_Click(object? sender, EventArgs e)
    {
        if (SAV == null)
            return;
        var count = Editor_Villagers.MaxFriendshipAll();
        L_Status.Text = count == 0 ? Loc.T("Every resident already has the maximum friendship.") : Loc.F("Friendship set to the maximum for {0} residents.", count);
    }

    private void B_Max99_Click(object? sender, EventArgs e)
    {
        if (SAV == null)
            return;
        var inventory = SAV.Common.Inventory;
        var bag = 0;
        foreach (var (start, end) in new[] { (0, SaveLayout.MainInventoryCount), (SaveLayout.MainInventoryCount, inventory.Length) })
        {
            var before = new List<SlotState>();
            for (int slot = start; slot < end; slot++)
            {
                if (inventory[slot].IsEmpty || inventory[slot].Count >= StackTarget)
                    continue;
                before.Add(new SlotState(slot, inventory[slot].RawValue, inventory[slot].Count));
                inventory[slot].Count = StackTarget;
            }
            if (before.Count == 0)
                continue;
            BagUndo.Push(start, before);
            bag += before.Count;
        }
        if (bag != 0)
        {
            foreach (DataGridViewRow row in DGV_Items.Rows)
                UpdateRowCells((int)row.Tag!);
            SortInventory();
            LoadSlot();
        }
        var storage = Editor_Storage.RaiseAllCounts(StackTarget);
        L_Status.Text = bag + storage == 0 ? Loc.F("Every item in the bag and the storage already has {0} or more.", StackTarget)
            : Loc.F("Set to {0}: {1} slots in the bag and {2} in the storage.", StackTarget, bag, storage);
    }

    private void B_AllEmotes_Click(object? sender, EventArgs e)
    {
        if (SAV?.Common.Abilities == null)
            return;
        Editor_Skills.SaveChanges();
        Editor_Reactions.SaveChanges();
        var count = SAV.Common.Abilities.LearnAllReactions();
        Editor_Reactions.ReloadValues();
        L_Status.Text = count == 0 ? Loc.T("Every emote is already learned.") : Loc.F("Learned {0} emotes.", count);
    }

    private void B_AllWardrobe_Click(object? sender, EventArgs e)
    {
        if (SAV?.Common.Wardrobe == null)
            return;
        var count = Editor_Wardrobe.UnlockAllNow();
        L_Status.Text = count == 0 ? Loc.T("Every outfit and hairstyle is already unlocked.") : Loc.F("Unlocked {0} outfits and hairstyles.", count);
    }

    private void LoadInventory()
    {
        if (SAV == null)
            return;
        Loading = true;
        try
        {
            DGV_Items.Rows.Clear();
            var count = InventoryStart == 0 ? SaveLayout.MainInventoryCount : SAV.Common.Inventory.Length - InventoryStart;
            for (int i = 0; i < count; i++)
            {
                var item = SAV.Common.Inventory[InventoryStart + i];
                var row = DGV_Items.Rows[DGV_Items.Rows.Add(i + 1, ItemSprite.GetItemSprite(item.ItemId)!, GetItemName(item.ItemId), item.Count, PaintColors.Describe(item))];
                row.Tag = InventoryStart + i;
            }
            SelectedSlot = InventoryStart;
            DGV_Items.CurrentCell = DGV_Items.Rows[0].Cells[2];
            SortInventory();
        }
        finally { Loading = false; }
        LoadSlot();
    }

    private void CB_Inventory_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (Loading || SAV == null || CB_Inventory.SelectedIndex < 0)
            return;
        try
        {
            SaveSlot();
            InventoryStart = CB_Inventory.SelectedIndex == 0 ? 0 : SaveLayout.MainInventoryCount;
            LoadInventory();
        }
        catch (ArgumentException ex)
        {
            Loading = true;
            CB_Inventory.SelectedIndex = InventoryStart == 0 ? 0 : 1;
            Loading = false;
            ShowError(Loc.Msg(ex.Message));
        }
    }

    private void Menu_Language_SelectedIndexChanged(object sender, EventArgs e)
    {
        if ((uint)Menu_Language.SelectedIndex >= GameLanguage.LanguageCount)
            return;
        var itemId = Bar_Search.Chosen?.Value ?? 0;
        var count = NUD_Count.Value;
        GameInfo.SetLanguage2Char(Menu_Language.SelectedIndex);
        AppSettings.ItemLanguage = GameInfo.CurrentLanguage;
        AppSettings.Save();
        Bar_Search.RefreshLanguage();
        Editor_Villagers.RefreshLanguage();
        Editor_Map.RefreshLanguage();
        Editor_Skills.RefreshLanguage();
        Editor_Reactions.RefreshLanguage();
        Editor_Wardrobe.RefreshLanguage();
        Editor_Collections.RefreshLanguage();
        Editor_Quick.RefreshLanguage();
        Editor_Flags.RefreshLanguage();
        Editor_Quests.RefreshLanguage();
        Editor_Photos.RefreshLanguage();
        Editor_Catalogue.RefreshLanguage();
        Editor_Storage.RefreshLanguage();
        Editor_Favorites.RefreshLanguage();
        Editor_Library.RefreshLanguage();
        Items = GameInfo.Strings.ItemDataSource;
        BindItems();
        Loading = true;
        try
        {
            if (SAV != null)
            {
                foreach (DataGridViewRow row in DGV_Items.Rows)
                    row.Cells[2].Value = GetItemName(SAV.Common.Inventory[(int)row.Tag!].ItemId);
                SortInventory();
            }
            SelectItem(itemId);
            NUD_Count.Value = count;
            L_Catalog.Text = Loc.F("{0:N0} items are available", Items.Length - 1);
        }
        finally { Loading = false; }
    }

    private void BindItems()
    {
        Loading = true;
        // The items that came with 3.0.0 are only offered while a 3.0.0 save is open.
        DazzlingItems.Enabled = SAV?.Common.Layout.HasDazzling == true;
        Items = GameInfo.Strings.ItemDataSource;
        var list = Items.ToList();
        if (list.Count == 0)
            list.Add(new ItemInfo(0, "(Empty)"));
        if (SAV != null)
        {
            foreach (var id in SAV.Common.Inventory.Select(z => z.ItemId).Distinct())
            {
                if (list.All(z => z.Value != id))
                    list.Add(new ItemInfo(id, GetItemName(id)));
            }
        }
        FullList = list.OrderBy(z => z.Value != 0).ThenBy(z => z.Text).ThenBy(z => z.Value).ToArray();
        ApplyItemFilter();
        B_Set.Enabled = Items.Length != 0;
        Loading = false;
    }

    private ItemInfo[] FullList = [];
    private ItemInfo[] ShownList = [];

    /// <summary>Builds the list of results from what the search bar lets through. Nothing is ever chosen for the person.</summary>
    private void ApplyItemFilter()
    {
        if (!Bar_Search.Active)
            Bar_Search.ClearNotes();
        ShownList = Bar_Search.Active ? Bar_Search.Filter(FullList) : FullList;
    }

    private void Bar_Search_FilterChanged(object? sender, EventArgs e)
    {
        if (FullList.Length == 0)
            return;
        ApplyItemFilter();
        Bar_Search.UpdateResults(ShownList);
    }

    /// <summary>The item with this number, as the search bar shows it.</summary>
    private ItemInfo FindItem(ushort id) => FullList.FirstOrDefault(z => z.Value == id) ?? new ItemInfo(id, GetItemName(id));

    /// <summary>Shows an item as the chosen one in the search bar.</summary>
    private void SelectItem(ushort id) => Bar_Search.SetChosen(FindItem(id));

    /// <summary>The player-name label is wider in some languages and must not cover the box.</summary>
    private void FixPlayerHeader()
    {
        // The numbers are for 100% screen scaling; once the window exists they follow the real scaling.
        var f = IsHandleCreated ? DeviceDpi / 96f : 1f;
        NUD_LifeCoins.Left = Math.Max((int)(110 * f), L_Coins.Right + (int)(8 * f));
    }

    private void DGV_Items_CurrentCellChanged(object sender, EventArgs e)
    {
        if (Loading || SAV == null || DGV_Items.CurrentRow == null)
            return;
        try
        {
            ChangingSlot = true;
            var slot = (int)DGV_Items.CurrentRow.Tag!;
            SaveSlot();
            SelectedSlot = slot;
            LoadSlot();
        }
        catch (ArgumentException ex) { ShowError(Loc.Msg(ex.Message)); }
        finally { ChangingSlot = false; }
    }

    private void LoadSlot()
    {
        if (SAV == null)
            return;
        Loading = true;
        var item = SAV.Common.Inventory[SelectedSlot];
        SelectItem(item.ItemId);
        NUD_Count.Value = item.Count;
        Editor_Paint.LoadItem(item);
        UpdateSlotLabel();
        Loading = false;
    }

    private void UpdateSlotLabel()
    {
        if (SAV == null)
            return;
        L_Slot.Text = SelectedSlot < SaveLayout.MainInventoryCount
            ? Loc.F("Slot {0} of {1}", SelectedSlot + 1, SaveLayout.MainInventoryCount)
            : Loc.F("Secondary bar slot {0} of {1}", SelectedSlot + 1 - SaveLayout.MainInventoryCount, SAV.Common.Inventory.Length - SaveLayout.MainInventoryCount);
    }

    private void SaveSlot()
    {
        if (Loading || SAV == null || Bar_Search.Chosen is not ItemInfo item)
            return;
        if (!HasSlotChanges)
            return;
        var slot = SAV.Common.Inventory[SelectedSlot];
        var pending = new Item(new byte[Item.SIZE], slot.PaintEditable) { RawValue = slot.RawValue, Count = slot.Count };
        pending.Set(item.Value, (int)NUD_Count.Value);
        if (!pending.IsEmpty && Editor_Paint.HasChanges)
            pending.Paint = Editor_Paint.Value;
        if (pending.RawValue != slot.RawValue || pending.Count != slot.Count)
            BagUndo.Push(InventoryStart, [new SlotState(SelectedSlot, slot.RawValue, slot.Count)]);
        slot.RawValue = pending.RawValue;
        slot.Count = pending.Count;
        Editor_Paint.LoadItem(slot);
        RefreshSlot();
    }

    private void RefreshSlot() => RefreshSlot(SelectedSlot);

    private void RefreshSlot(int slotIndex)
    {
        if (SAV == null)
            return;
        UpdateRowCells(slotIndex);
        // A selection event is still inside the grid's current-cell update.
        if (ChangingSlot)
        {
            if (DGV_Items.IsHandleCreated)
                DGV_Items.BeginInvoke((Action)SortInventory);
        }
        else
            SortInventory();
        UpdateStatus();
    }

    /// <summary>The colors of the item in a row of the bag list, for the tiles of the grid and for the paint column of the list.</summary>
    private IReadOnlyList<Color> BagColors(int rowIndex)
    {
        if (SAV == null || rowIndex < 0 || rowIndex >= DGV_Items.RowCount || DGV_Items.Rows[rowIndex].Tag is not int slot)
            return [];
        return PaintColors.Of(SAV.Common.Inventory[slot]);
    }

    /// <summary>In the list, the paint column is filled with the colors of the item (the name stays written over them).</summary>
    private void Items_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 4 || e.Graphics == null)
            return;
        var colors = BagColors(e.RowIndex);
        if (colors.Count == 0)
            return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.Border);
        var area = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);
        var g = e.Graphics;
        g.SetClip(Rectangle.Intersect(area, Rectangle.Round(e.ClipBounds)));
        PaintColors.FillBands(g, area, colors);
        if ((e.State & DataGridViewElementStates.Selected) != 0)
        {
            using var pen = new Pen(SystemColors.Highlight, 3f);
            g.DrawRectangle(pen, area.X + 1, area.Y + 1, area.Width - 3, area.Height - 3);
        }
        var font = e.CellStyle?.Font ?? DGV_Items.Font;
        var text = e.FormattedValue?.ToString() ?? string.Empty;
        PaintColors.DrawOutlined(g, text, font, new PointF(area.X + 6, area.Y + ((area.Height - font.GetHeight(g)) / 2f)));
        g.ResetClip();
        e.Handled = true;
    }

    private void UpdateRowCells(int slotIndex)
    {
        var item = SAV!.Common.Inventory[slotIndex];
        var row = DGV_Items.Rows.Cast<DataGridViewRow>().First(z => (int)z.Tag! == slotIndex);
        row.Cells[1].Value = ItemSprite.GetItemSprite(item.ItemId);
        row.Cells[2].Value = GetItemName(item.ItemId);
        row.Cells[3].Value = item.Count;
        row.Cells[4].Value = PaintColors.Describe(item);
    }

    private void SortInventory()
    {
        if (SAV == null)
            return;
        var loading = Loading;
        Loading = true;
        var slot = DGV_Items.CurrentRow?.Tag as int? ?? SelectedSlot;
        DGV_Items.Sort(new InventoryComparer(SAV.Common.Inventory, InventorySortColumn, InventorySortDescending));
        var row = DGV_Items.Rows.Cast<DataGridViewRow>().FirstOrDefault(z => (int)z.Tag! == slot);
        if (row != null)
            DGV_Items.CurrentCell = row.Cells[2];
        foreach (DataGridViewColumn column in DGV_Items.Columns)
            column.HeaderCell.SortGlyphDirection = column.Index == InventorySortColumn
                ? InventorySortDescending ? SortOrder.Descending : SortOrder.Ascending : SortOrder.None;
        Loading = loading;
    }

    private void DGV_Items_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.ColumnIndex is not (0 or 2 or 3))
            return;
        InventorySortDescending = InventorySortColumn == e.ColumnIndex && !InventorySortDescending;
        InventorySortColumn = e.ColumnIndex;
        SortInventory();
    }

    private void Editor_Paint_SizeChanged(object? sender, EventArgs e) => LayoutRight();

    /// <summary>Puts the controls of the side panel one under the other. Hidden ones (the colors of an item that takes none, the tips) take no room.</summary>
    private void LayoutRight()
    {
        if (Bar_Search == null || P_Multi == null || Batch == null)
            return;
        // While several slots are selected, the color editor of one slot stays away (loading a slot would show it again).
        if (BatchActive)
            Editor_Paint.Visible = false;
        FitSidePanel();
        PanelKit.Stack(Bar_Search, L_Slot.Bottom,
            PanelKit.Row(10, Batch),
            PanelKit.Row(10, Bar_Search),
            PanelKit.Row(12, Editor_Paint),
            PanelKit.Row(8, L_Catalog),
            PanelKit.Row(12, Sep_Actions),
            PanelKit.Row(16, L_Several),
            PanelKit.Row(4, P_Multi),
            PanelKit.Row(12, P_Actions),
            PanelKit.Row(18, L_ItemHelp));
    }

    /// <summary>
    /// Makes the side panel wide enough for its buttons (the text of a button is never cut, in any language), gives every control
    /// of the panel the width that is really free (the scroll bar takes room), and makes the help text as tall as its words need.
    /// </summary>
    private void FitSidePanel()
    {
        var host = split.Panel2;
        var scale = DeviceDpi / 96f;
        int Need(Button button) => TextRenderer.MeasureText(button.Text, button.Font).Width + (int)(28 * scale);
        var multi = (3 * new[] { Need(B_Copy), Need(B_Paste), Need(B_Duplicate) }.Max()) + 12;
        var actions = (int)Math.Ceiling(Math.Max(Need(B_Set) / 0.62, Need(clear) / 0.38)) + 6;
        var wanted = (int)(16 * scale) + new[] { multi, actions, Bar_Search.RequiredWidth, Batch.RequiredWidth }.Max() + (int)(12 * scale) + SystemInformation.VerticalScrollBarWidth;
        var minimum = Math.Max((int)(310 * scale), wanted);
        try
        {
            if (split.Panel2MinSize != minimum && split.Width > split.Panel1MinSize + minimum + split.SplitterWidth)
                split.Panel2MinSize = minimum;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { }
        Tiles_Items.EnsureGridWidth();

        var width = Math.Max((int)(150 * scale), host.ClientSize.Width - (int)(16 * scale) - (int)(12 * scale));
        foreach (var control in new Control[] { Bar_Search, Editor_Paint, Batch, L_Catalog, Sep_Actions, P_Actions, P_Multi, L_ItemHelp })
            if (control.Width != width)
                control.Width = width;
        var helpHeight = PanelKit.WrappedHeight(L_ItemHelp, width);
        if (L_ItemHelp.Height != helpHeight)
            L_ItemHelp.Height = helpHeight;
    }

    private void B_Set_Click(object sender, EventArgs e)
    {
        try
        {
            // Text typed in the search box is not an item yet: it has to be picked from the list.
            if (Bar_Search.HasPendingText)
                throw new ArgumentException("Select an item from the list.");
            SaveSlot();
            LoadSlot();
        }
        catch (ArgumentException ex) { ShowError(Loc.Msg(ex.Message)); }
    }

    private void B_Clear_Click(object sender, EventArgs e) => BagClear();
    private void B_Copy_Click(object sender, EventArgs e) => BagCopy(cut: false);
    private void B_Paste_Click(object sender, EventArgs e) => BagPaste(intoEmpty: false);
    private void B_Duplicate_Click(object sender, EventArgs e) => BagDuplicate();

    // ---- Batch editing of the bag: several slots at once, menu, shortcuts and undo ----

    private void InitBagMenu()
    {
        M_Copy = new ToolStripMenuItem("Copy") { ShortcutKeyDisplayString = "Ctrl+C" };
        M_Cut = new ToolStripMenuItem("Cut") { ShortcutKeyDisplayString = "Ctrl+X" };
        M_Paste = new ToolStripMenuItem("Paste") { ShortcutKeyDisplayString = "Ctrl+V" };
        M_PasteEmpty = new ToolStripMenuItem("Paste into empty slots") { ShortcutKeyDisplayString = "Ctrl+Shift+V" };
        M_Duplicate = new ToolStripMenuItem("Duplicate") { ShortcutKeyDisplayString = "Ctrl+D" };
        M_Clear = new ToolStripMenuItem("Clear selected") { ShortcutKeyDisplayString = "Del" };
        M_SelectAll = new ToolStripMenuItem("Select all") { ShortcutKeyDisplayString = "Ctrl+A" };
        M_Undo = new ToolStripMenuItem("Undo") { ShortcutKeyDisplayString = "Ctrl+Z" };
        M_Copy.Click += (_, _) => BagCopy(cut: false);
        M_Cut.Click += (_, _) => BagCopy(cut: true);
        M_Paste.Click += (_, _) => BagPaste(intoEmpty: false);
        M_PasteEmpty.Click += (_, _) => BagPaste(intoEmpty: true);
        M_Duplicate.Click += (_, _) => BagDuplicate();
        M_Clear.Click += (_, _) => BagClear();
        M_SelectAll.Click += (_, _) => DGV_Items.SelectAll();
        M_Undo.Click += (_, _) => BagUndoLast();
        BagMenu = new ContextMenuStrip();
        BagMenu.Items.AddRange([M_Copy, M_Cut, M_Paste, M_PasteEmpty, new ToolStripSeparator(), M_Duplicate, M_Clear, new ToolStripSeparator(), M_SelectAll, M_Undo]);
        BagMenu.Opening += (_, _) =>
        {
            var has = SAV != null;
            M_Copy.Enabled = M_Cut.Enabled = M_Duplicate.Enabled = M_Clear.Enabled = M_SelectAll.Enabled = has;
            M_Paste.Enabled = M_PasteEmpty.Enabled = has && SlotClipboard.HasItems;
            M_Undo.Enabled = has && BagUndo.CanUndo;
        };
        DGV_Items.ContextMenuStrip = BagMenu;
        // Two or more slots selected: the side panel shows what can be done with all of them.
        DGV_Items.SelectionChanged += (_, _) => UpdateBatchMode();
        Batch.ApplyColorClicked += BagBatchColor;
        Batch.ApplyAmountClicked += BagBatchAmount;
        Batch.CopyClicked += () => BagCopy(cut: false);
        Batch.CutClicked += () => BagCopy(cut: true);
        Batch.DuplicateClicked += BagDuplicate;
        Batch.ClearClicked += BagClear;
        Batch.SendClicked += BagBatchSend;
        DGV_Items.RowsDropped += Bag_RowsDropped;
        DragGrid.ForwardEnter = (s, e) => Main_DragEnter(s!, e);
        DragGrid.ForwardDrop = (s, e) => Main_DragDrop(s!, e);
        SlotClipboard.Changed += (_, _) => B_Paste.Enabled = SAV != null && SlotClipboard.HasItems;
    }

    private int BagEnd => InventoryStart == 0 ? SaveLayout.MainInventoryCount : SAV!.Common.Inventory.Length;

    private List<int> BagSelectedSlots()
    {
        var list = DGV_Items.SelectedRows.Cast<DataGridViewRow>().Select(z => (int)z.Tag!).OrderBy(z => z).ToList();
        if (list.Count == 0)
            list.Add(SelectedSlot);
        return list;
    }

    /// <summary>Applies what is typed in the form to the current slot. False if the form has an error.</summary>
    private bool CommitForm()
    {
        try
        {
            SaveSlot();
            return true;
        }
        catch (ArgumentException ex)
        {
            ShowError(Loc.Msg(ex.Message));
            return false;
        }
    }

    /// <summary>Slots were dragged with the mouse onto another slot: move them (swap if something is there), or copy with Ctrl.</summary>
    private void Bag_RowsDropped(IReadOnlyList<DataGridViewRow> sources, DataGridViewRow target, bool copy)
    {
        if (SAV == null || !CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var valid = DGV_Items.Rows.Cast<DataGridViewRow>().Select(z => (int)z.Tag!).OrderBy(z => z).ToList();
        var plan = SlotMove.Plan(sources.Select(z => (int)z.Tag!).ToList(), (int)target.Tag!, valid, copy,
            slot => (inventory[slot].RawValue, inventory[slot].Count), out var needed, out var available);
        if (plan == null)
        {
            L_Status.Text = Loc.F("There are not enough slots from there: {0} needed, {1} available. Nothing was moved.", needed, available);
            return;
        }
        if (plan.Writes.Count == 0)
            return;
        BagApply(plan.Writes);
        BagSelect(plan.Targets);
        L_Status.Text = copy ? Loc.F("Copied {0} slot(s) by dragging.", sources.Count) : Loc.F("Moved {0} slot(s) by dragging.", sources.Count);
    }

    private void BagSelect(IReadOnlyList<int> slots)
    {
        if (slots.Count == 0)
            return;
        Loading = true;
        try
        {
            DGV_Items.ClearSelection();
            var rows = DGV_Items.Rows.Cast<DataGridViewRow>().ToDictionary(z => (int)z.Tag!);
            DGV_Items.CurrentCell = rows[slots[0]].Cells[2];
            foreach (var slot in slots)
            {
                if (rows.TryGetValue(slot, out var row))
                    row.Selected = true;
            }
            SelectedSlot = slots[0];
        }
        finally { Loading = false; }
        LoadSlot();
    }

    /// <summary>Writes the slots, remembering how they were so Undo can bring them back.</summary>
    private void BagApply(IReadOnlyList<(int Slot, uint Raw, byte Count)> writes)
    {
        if (SAV == null || writes.Count == 0)
            return;
        var inventory = SAV.Common.Inventory;
        var before = writes.Select(z => z.Slot).Distinct().Select(slot => new SlotState(slot, inventory[slot].RawValue, inventory[slot].Count)).ToList();
        foreach (var (slot, raw, count) in writes)
        {
            // The whole raw value is copied, so color and pattern come along.
            inventory[slot].RawValue = raw;
            inventory[slot].Count = count;
            UpdateRowCells(slot);
        }
        BagUndo.Push(InventoryStart, before);
        SortInventory();
    }

    /// <summary>
    /// Ctrl+B / Ctrl+Shift+B in the bag: copies the selected bag slot into the selected slot of the storage box, or the other way round.
    /// It does the same as the "Bag to slot" and "Slot to bag" buttons of the Storage tab.
    /// </summary>
    private void BagStorageTransfer(bool toBag)
    {
        if (SAV == null)
            return;
        if (!Editor_Storage.HasStage)
        {
            L_Status.Text = Loc.T("Open a save to read the big storage boxes.");
            return;
        }
        var selection = BagSelectedSlots();
        if (selection.Count == 0 || !CommitForm())
            return;
        if (toBag)
            Editor_Storage.SlotToBagCommand(selection[0]);
        else
            Editor_Storage.BagToSlotCommand(selection[0]);
        L_Status.Text = Editor_Storage.StatusText;
    }

    private void BagCopy(bool cut)
    {
        if (SAV == null)
            return;
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var slots = selection.Where(z => !inventory[z].IsEmpty).ToList();
        if (slots.Count == 0)
        {
            L_Status.Text = Loc.T("Nothing to copy, the selected slots are empty.");
            return;
        }
        SlotClipboard.Set(slots.Select(z => (z, inventory[z].RawValue, inventory[z].Count)));
        if (cut)
        {
            BagApply(slots.Select(z => (z, 0u, (byte)0)).ToList());
            BagSelect(slots);
        }
        L_Status.Text = Loc.F(cut ? "Cut {0} slot(s)." : "Copied {0} slot(s).", slots.Count);
    }

    private void BagPaste(bool intoEmpty)
    {
        if (SAV == null)
            return;
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        if (!SlotClipboard.HasItems)
        {
            L_Status.Text = Loc.T("Nothing to paste. Copy or cut some slots first.");
            return;
        }
        var inventory = SAV.Common.Inventory;
        var start = selection[0];
        var end = BagEnd;
        var clip = SlotClipboard.Items;
        var writes = new List<(int Slot, uint Raw, byte Count)>();
        if (intoEmpty)
        {
            var empties = Enumerable.Range(start, end - start).Concat(Enumerable.Range(InventoryStart, start - InventoryStart)).Where(z => inventory[z].IsEmpty).ToList();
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
            if (start + SlotClipboard.Span >= end)
            {
                L_Status.Text = Loc.F("It does not fit: the group needs {0} slots from slot {1}, but this one ends at slot {2}. Nothing was pasted.",
                    SlotClipboard.Span + 1, SlotNumber(start), end - InventoryStart);
                return;
            }
            writes.AddRange(clip.Select(z => (start + z.Offset, z.Raw, z.Count)));
        }
        BagApply(writes);
        var slots = writes.Select(z => z.Slot).Distinct().OrderBy(z => z).ToList();
        BagSelect(slots);
        L_Status.Text = Loc.F("Pasted {0} slot(s) starting at slot {1}.", writes.Count, SlotNumber(slots[0]));
    }

    private void BagDuplicate()
    {
        if (SAV == null)
            return;
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var sources = selection.Where(z => !inventory[z].IsEmpty).ToList();
        if (sources.Count == 0)
        {
            L_Status.Text = Loc.T("Nothing to duplicate, the selected slots are empty.");
            return;
        }
        var empties = Enumerable.Range(InventoryStart, BagEnd - InventoryStart).Where(z => inventory[z].IsEmpty).ToList();
        if (empties.Count < sources.Count)
        {
            L_Status.Text = Loc.F("There are not enough empty slots: {0} needed, {1} free. Nothing was changed.", sources.Count, empties.Count);
            return;
        }
        var writes = sources.Select((slot, i) => (empties[i], inventory[slot].RawValue, inventory[slot].Count)).ToList();
        BagApply(writes);
        BagSelect(writes.Select(z => z.Item1).OrderBy(z => z).ToList());
        L_Status.Text = Loc.F("Duplicated {0} slot(s).", writes.Count);
    }

    private void BagClear()
    {
        if (SAV == null)
            return;
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var slots = selection.Where(z => !inventory[z].IsEmpty).ToList();
        if (slots.Count == 0)
        {
            L_Status.Text = Loc.T("Slot emptied.");
            return;
        }
        BagApply(slots.Select(z => (z, 0u, (byte)0)).ToList());
        BagSelect(slots);
        L_Status.Text = Loc.F("Cleared {0} slot(s).", slots.Count);
    }

    // ---- Several slots selected: what to do with all of them ----

    private bool BatchActive;

    /// <summary>Two or more slots selected: the panel for all of them takes the place of the editor of one slot (and back).</summary>
    private void UpdateBatchMode()
    {
        if (Batch == null)
            return;
        var many = SAV != null && DGV_Items.SelectedRows.Count >= 2;
        if (many)
        {
            var inventory = SAV!.Common.Inventory;
            var slots = BagSelectedSlots();
            var filled = slots.Where(z => !inventory[z].IsEmpty).ToList();
            var colors = filled.Select(z => inventory[z].PaintCount).ToList();
            L_Slot.Text = Loc.F("{0} slots selected", slots.Count);
            Batch.SetSelection(filled.Count, colors.Count == 0 ? 0 : colors.Max(), colors.Count(z => z > 0));
        }
        if (many == BatchActive)
            return;
        BatchActive = many;
        // The controls of one slot (only the color editor ever hides itself, when the item takes no color).
        var single = new Control[] { Bar_Search, L_Catalog, Sep_Actions, P_Actions, L_Several, P_Multi };
        if (many)
        {
            foreach (var control in single)
                control.Visible = false;
            Editor_Paint.Visible = false;
            Batch.Visible = true;
            Batch.DoLayout();
        }
        else
        {
            Batch.Visible = false;
            foreach (var control in single)
                control.Visible = true;
            if (SAV != null)
            {
                Editor_Paint.Visible = SAV.Common.Inventory[SelectedSlot].PaintCount != 0;
                UpdateSlotLabel();
                // The editor of one slot shows the slot again (unless a selection event is in the middle of changing it).
                if (!Loading && !ChangingSlot)
                    LoadSlot();
            }
        }
        LayoutRight();
    }

    /// <summary>The colors chosen in the side panel go to every selected item that has that color (an item with fewer colors ignores the rest).</summary>
    private void BagBatchColor(ushort?[] colors)
    {
        if (SAV == null)
            return;
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var writes = new List<(int Slot, uint Raw, byte Count)>();
        var paintable = 0;
        foreach (var slot in selection)
        {
            var item = inventory[slot];
            if (item.IsEmpty || item.PaintCount == 0)
                continue;
            paintable++;
            var copy = new Item(new byte[Item.SIZE], item.PaintEditable) { RawValue = item.RawValue, Count = item.Count };
            var paint = copy.Paint;
            // An item with a pattern keeps the pattern: its first color cannot be changed.
            var first = paint.Pattern == 0 && colors[0] is { } c1 ? c1 : paint.Color1;
            try { copy.Paint = new ItemPaint(first, colors[1] ?? paint.Color2, colors[2] ?? paint.Color3, paint.Pattern); }
            catch (ArgumentException) { continue; }
            if (copy.RawValue != item.RawValue)
                writes.Add((slot, copy.RawValue, item.Count));
        }
        if (writes.Count == 0)
        {
            L_Status.Text = paintable == 0 ? Loc.T("None of the selected items can be painted.") : Loc.T("Nothing changed: the colors were already like that.");
            return;
        }
        BagApply(writes);
        BagSelect(selection);
        L_Status.Text = Loc.F("Colors changed in {0} of {1} item(s).", writes.Count, selection.Count(z => !inventory[z].IsEmpty));
    }

    /// <summary>The same amount in every selected item.</summary>
    private void BagBatchAmount(int amount)
    {
        if (SAV == null)
            return;
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var filled = selection.Where(z => !inventory[z].IsEmpty).ToList();
        var writes = filled.Where(z => inventory[z].Count != amount).Select(z => (z, inventory[z].RawValue, (byte)amount)).ToList();
        if (writes.Count == 0)
        {
            L_Status.Text = Loc.T("Nothing changed: the amount was already like that.");
            return;
        }
        BagApply(writes);
        BagSelect(selection);
        L_Status.Text = Loc.F("Amount set to {0} in {1} item(s).", amount, writes.Count);
    }

    /// <summary>"Send to storage": copies the selected items into the free slots of the open storage box, starting at its selected slot.</summary>
    private void BagBatchSend()
    {
        if (SAV == null)
            return;
        if (!Editor_Storage.HasStage)
        {
            L_Status.Text = Loc.T("Open a save to read the big storage boxes.");
            return;
        }
        var selection = BagSelectedSlots();
        if (!CommitForm())
            return;
        var inventory = SAV.Common.Inventory;
        var items = selection.Where(z => !inventory[z].IsEmpty).Select(z => (inventory[z].RawValue, inventory[z].Count)).ToList();
        if (items.Count == 0)
        {
            L_Status.Text = Loc.T("Nothing to copy, the selected slots are empty.");
            return;
        }
        L_Status.Text = Editor_Storage.ReceiveItems(items);
    }

    /// <summary>Items sent from the storage tab: they go into the free slots of the bag (all of them or none). Returns the message to show.</summary>
    private string BagReceiveItems(IReadOnlyList<(uint Raw, byte Count)> items)
    {
        if (SAV == null || !CommitForm())
            return string.Empty;
        var inventory = SAV.Common.Inventory;
        var empties = Enumerable.Range(InventoryStart, BagEnd - InventoryStart).Where(z => inventory[z].IsEmpty).ToList();
        if (empties.Count < items.Count)
            return Loc.F("There are not enough empty slots: {0} needed, {1} free. Nothing was changed.", items.Count, empties.Count);
        BagApply(items.Select((z, i) => (empties[i], z.Raw, z.Count)).ToList());
        return Loc.F("Copied {0} slot(s) into the bag.", items.Count);
    }

    private void BagUndoLast() => BagStep(redo: false);

    private void BagRedoLast() => BagStep(redo: true);

    /// <summary>Goes back one edit of the bag (or forward again). The slots are put back as they were, and how they were just before is kept for the other direction.</summary>
    private void BagStep(bool redo)
    {
        if (SAV == null)
            return;
        int bar;
        SlotState[] states;
        if (!(redo ? BagUndo.TryPopRedo(out bar, out states) : BagUndo.TryPop(out bar, out states)))
        {
            L_Status.Text = Loc.T(redo ? "Nothing to redo." : "Nothing to undo.");
            return;
        }
        var inventory = SAV.Common.Inventory;
        var current = states.Select(z => new SlotState(z.Slot, inventory[z.Slot].RawValue, inventory[z.Slot].Count)).ToArray();
        foreach (var state in states)
        {
            inventory[state.Slot].RawValue = state.Raw;
            inventory[state.Slot].Count = state.Count;
        }
        if (redo)
            BagUndo.PushUndoKeepRedo(bar, current);
        else
            BagUndo.PushRedo(bar, current);
        if (bar != InventoryStart)
            CB_Inventory.SelectedIndex = bar == 0 ? 0 : 1;
        else
        {
            foreach (var state in states)
                UpdateRowCells(state.Slot);
            SortInventory();
        }
        BagSelect(states.Select(z => z.Slot).OrderBy(z => z).ToList());
        L_Status.Text = Loc.F(redo ? "Redone: {0} slot(s) changed again." : "Undone: {0} slot(s) restored.", states.Length);
    }

    private void DGV_Items_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        // A right-click on a slot outside the selection selects that slot, like in Explorer.
        if (e.Button != MouseButtons.Right || e.RowIndex < 0 || SAV == null || DGV_Items.Rows[e.RowIndex].Selected)
            return;
        DGV_Items.ClearSelection();
        DGV_Items.CurrentCell = DGV_Items.Rows[e.RowIndex].Cells[2];
        DGV_Items.Rows[e.RowIndex].Selected = true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Only while the slot list has the focus, so text fields keep their own Ctrl+C / Ctrl+V.
        if (SAV != null && (DGV_Items.Focused || Tiles_Items.Focused))
        {
            switch (keyData)
            {
                case Keys.Delete: BagClear(); return true;
                case Keys.Control | Keys.C: BagCopy(cut: false); return true;
                case Keys.Control | Keys.X: BagCopy(cut: true); return true;
                case Keys.Control | Keys.V: BagPaste(intoEmpty: false); return true;
                case Keys.Control | Keys.Shift | Keys.V: BagPaste(intoEmpty: true); return true;
                case Keys.Control | Keys.D: BagDuplicate(); return true;
                case Keys.Control | Keys.A: DGV_Items.SelectAll(); return true;
                case Keys.Control | Keys.B: BagStorageTransfer(toBag: false); return true;
                case Keys.Control | Keys.Shift | Keys.B: BagStorageTransfer(toBag: true); return true;
            }
        }
        if (HandleEditKey(keyData))
            return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---- Look: light (plain Windows) or dark. It changes the next time the program is opened. ----

    /// <summary>
    /// The opening screen takes a while and the user may have clicked another window meanwhile, so Windows would put this window behind them.
    /// Toggling "always on top" on and off brings it to the front without leaving it stuck on top.
    /// </summary>
    private void BringToFrontOnStart()
    {
        if (WindowState == FormWindowState.Minimized)
            return;
        var wasTopMost = TopMost;
        TopMost = true;
        TopMost = wasTopMost;
        Activate();
    }

    private void Menu_Splash_Click()
    {
        AppSettings.ShowSplash = Menu_Splash.Checked;
        AppSettings.Save();
    }

    private void Menu_Theme_Click(bool dark)
    {
        if (dark == AppSettings.DarkTheme)
            return;
        AppSettings.DarkTheme = dark;
        AppSettings.Save();
        Menu_ThemeLight.Checked = !dark;
        Menu_ThemeDark.Checked = dark;
        MessageBox.Show(this, Loc.T("The new look is used the next time you open PokoHex. Close it and open it again."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ---- Interface language (program texts only, never the item names) ----

    private void Menu_UiLanguage_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (Menu_UiLanguage.SelectedIndex < 0)
            return;
        Loc.Set(Menu_UiLanguage.SelectedIndex == 1);
        Loc.SaveSetting();
        ApplyUiLanguage();
    }

    private void ApplyUiLanguage()
    {
        var loading = Loading;
        Loading = true;
        try
        {
            var inventory = CB_Inventory.SelectedIndex;
            CB_Inventory.Items.Clear();
            CB_Inventory.Items.AddRange([Loc.T("Main inventory"), Loc.T("Secondary bar")]);
            CB_Inventory.SelectedIndex = Math.Max(0, inventory);
        }
        finally { Loading = loading; }
        Loc.Apply(this);
        UpdateTabSizes();
        Bar_Search.RefreshLanguage();
        Menu_Language.ToolTipText = Loc.T("Portuguese item and text names come from the fan translation by LucianoNeo (github.com/LucianoNeo/pokemon-pokopia-pt-br).");
        LayoutRight();
        FixPlayerHeader();
        Loc.Apply(BagMenu);
        UpdateBatchMode();
        Batch.DoLayout();
        Editor_Storage.RefreshUiLanguage();
        Editor_Favorites.RefreshUiLanguage();
        Editor_Library.RefreshUiLanguage();
        Editor_Catalogue.RefreshUiLanguage();
        Editor_Photos.RefreshUiLanguage();
        // These redraw their own status lines and titles in the chosen language.
        Editor_Villagers.RefreshLanguage();
        Editor_Map.RefreshLanguage();
        Editor_Skills.RefreshLanguage();
        Editor_Reactions.RefreshLanguage();
        Editor_Wardrobe.RefreshLanguage();
        Editor_Collections.RefreshLanguage();
        Editor_Quick.RefreshLanguage();
        Editor_Flags.RefreshLanguage();
        Editor_Quests.RefreshLanguage();
        if (SAV != null)
        {
            UpdatePlayerCard();
            TB_Name_TextChanged_Count();
            Editor_Skills.RefreshValues();
            Editor_Reactions.RefreshValues();
            Editor_Flags.RefreshValues();
        }
        L_Catalog.Text = Loc.F("{0:N0} items are available", Items.Length - 1);
        UpdateSlotLabel();
        UpdateStatus();
    }

    private static int SlotNumber(int slotIndex) => slotIndex < SaveLayout.MainInventoryCount ? slotIndex + 1 : slotIndex + 1 - SaveLayout.MainInventoryCount;

    private void Bar_Search_ChosenChanged(object? sender, EventArgs e)
    {
        if (Loading || Bar_Search.Chosen is not ItemInfo item)
            return;
        if (item.Value == 0)
            NUD_Count.Value = 0;
        else if (NUD_Count.Value == 0)
            NUD_Count.Value = AppSettings.NewItems99 ? 99 : 1;
        if (SAV != null)
        {
            var slot = SAV.Common.Inventory[SelectedSlot];
            var pending = new Item(new byte[Item.SIZE], slot.PaintEditable) { RawValue = slot.RawValue, Count = slot.Count };
            pending.Set(item.Value, (int)NUD_Count.Value);
            Editor_Paint.LoadItem(pending);
        }
    }

    /// <summary>The save exactly as it was when it was opened, kept only to show what changed.</summary>
    private SaveFolder? Baseline;

    /// <summary>Puts what is still typed in the editors into the save. Returns false when the person cancels.</summary>
    private bool CommitEditors(bool everything)
    {
        ValidateChildren();
        SaveSlot();
        if (everything)
        {
            Editor_Villagers.SaveChanges();
            try { Editor_Map.SaveChanges(); }
            catch (ArgumentException mapError)
            {
                // A click on the Map tab can leave a pending move that does not fit. Let the person choose.
                var message = Loc.F("The Map tab has a change that cannot be applied:\r\n\r\n{0}\r\n\r\nExport without that change?", Loc.Msg(mapError.Message));
                if (MessageBox.Show(this, message, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return false;
            }
            Editor_Skills.SaveChanges();
            Editor_Reactions.SaveChanges();
            Editor_Flags.SaveChanges();
        }
        if (SAV!.Common.LifeCoinsEditable && NUD_LifeCoins.Value != SAV.Common.LifeCoins)
            SAV.Common.LifeCoins = (int)NUD_LifeCoins.Value;
        if (TB_Name.Text != SAV.Common.PlayerName)
            SAV.Common.PlayerName = TB_Name.Text;
        return true;
    }

    private string ItemText(uint raw, byte count)
    {
        var id = (ushort)(raw & Item.ItemIdMask);
        if (id == 0 || count == 0)
            return Loc.T("empty");
        var name = GameInfo.Strings.ItemDataSource.FirstOrDefault(z => z.Value == id)?.Text ?? id.ToString();
        return $"{name} x{count}";
    }

    /// <summary>A plain-language list of what changed since the save was opened.</summary>
    private string BuildChangeSummary()
    {
        if (SAV == null || Baseline == null)
            return string.Empty;
        SaveComparison diff;
        var previous = Cursor;
        Cursor = Cursors.WaitCursor;
        try { diff = SaveComparison.Compare(Baseline, SAV, true); }
        finally { Cursor = previous; }
        var lines = new List<string>();
        if (diff.OldName != null)
            lines.Add(Loc.F("Player name: {0} -> {1}", diff.OldName, diff.NewName!));
        if (diff.OldCoins != null)
            lines.Add(Loc.F("Life coins: {0} -> {1}", diff.OldCoins, diff.NewCoins!));
        if (diff.Bag.Count != 0)
        {
            lines.Add(Loc.F("Bag: {0} slot(s) changed.", diff.Bag.Count));
            foreach (var change in diff.Bag.Take(8))
                lines.Add("      " + Loc.F("slot {0}: {1} -> {2}", change.Slot + 1, ItemText(change.OldRaw, change.OldCount), ItemText(change.NewRaw, change.NewCount)));
            if (diff.Bag.Count > 8)
                lines.Add("      " + Loc.F("... and {0} more.", diff.Bag.Count - 8));
        }
        if (diff.Boxes.Count != 0)
        {
            lines.Add(Loc.F("Big storage boxes: {0} box(es) changed.", diff.Boxes.Count));
            foreach (var change in diff.Boxes.Take(12))
                lines.Add("      " + Loc.F("box {0}: {1} slot(s) changed", change.Box, change.Slots));
            if (diff.Boxes.Count > 12)
                lines.Add("      " + Loc.F("... and {0} more.", diff.Boxes.Count - 12));
        }
        if (diff.BoxesSkipped)
            lines.Add(Loc.T("The big storage boxes could not be compared."));
        if (lines.Count == 0)
            lines.Add(Loc.T("No changes found in the player, the bag or the big storage boxes."));
        lines.Add(string.Empty);
        lines.Add(Loc.T("Changes to the map, villagers, skills, flags, photos and catalogue are not listed here."));
        return string.Join("\r\n", lines);
    }

    private void ReloadAfterExport()
    {
        Editor_Villagers.LoadSave(SAV!.Common);
        Editor_Map.LoadSave(SAV);
        Editor_Skills.LoadSave(SAV.Common);
        Editor_Reactions.LoadSave(SAV.Common);
        Editor_Wardrobe.LoadSave(SAV.Common);
        Editor_Collections.LoadSave(SAV.Common);
        Editor_Flags.LoadSave(SAV.Common);
        Editor_Quests.LoadSave(SAV.Common);
        Editor_Photos.LoadSave(SAV);
        Editor_Catalogue.LoadSave(SAV.Common);
        Editor_Storage.LoadSave(SAV);
        LoadResidents(SAV);
        LastSaved = SaveStamp(SAV);
        UpdatePlayerCard();
        LoadSlot();
    }

    private static string VersionText
    {
        get
        {
            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return version == null ? string.Empty : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
        }
    }

    private void Menu_About_Click(object? sender, EventArgs e)
    {
        var text = Loc.T("PokoHex - modified version (fork)")
            + "\r\n\r\n" + Loc.T("Modifications by Willian de Lima, with the help of artificial intelligence (Claude, by Anthropic).")
            + "\r\n" + Loc.F("Version {0}", VersionText)
            + "\r\n\r\n" + Loc.T("This program is a modification (fork) of PokoHex by berichan:")
            + "\r\ngithub.com/berichan/PokoHex  (GPL-3.0)"
            + "\r\n\r\n" + Loc.T("Portuguese (Brazil) item and text names: fan translation by LucianoNeo:")
            + "\r\ngithub.com/LucianoNeo/pokemon-pokopia-pt-br"
            + "\r\n\r\n" + Loc.T("Favorites of the Pokémon, item and habitat pictures: PokopiaDex (pokopiadex.com). Some menu pictures: Bulbagarden Archives.")
            + "\r\n\r\n" + Loc.T("Flag names, quests, Human Records, Ancient Artifacts, the 3.0.0 save layout and the resident accessories: Pokopia-Editor by cycalo (GPL-3.0):")
            + "\r\ngithub.com/cycalo/Pokopia-Editor"
            + "\r\n" + Loc.T("Quest names: MrGrangerplays. Early save research: cippy-9.")
            + "\r\n\r\n" + Loc.T("Pokopia is a game by Nintendo / Game Freak / Koei Tecmo / The Pokémon Company. This is an unofficial tool.");
        ShowCredits(text);
    }

    /// <summary>The Credits window: the logo on top and the texts below it.</summary>
    private void ShowCredits(string text)
    {
        const int width = 520, margin = 28;
        using var dialog = new Form
        {
            Text = Loc.T("Credits"),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent,
            AutoScaleDimensions = new SizeF(7F, 15F),
            AutoScaleMode = AutoScaleMode.Font,
            Icon = Branding.WindowIcon,
        };
        var y = margin;
        if (Branding.Logo is { } logo)
        {
            // 440 wide: large enough to read well, and still fits the window.
            var picture = new PictureBox { Image = logo, SizeMode = PictureBoxSizeMode.Zoom, Location = new Point(margin + 20, y), Size = new Size(width - (2 * margin) - 40, 128), TabStop = false };
            dialog.Controls.Add(picture);
            y += picture.Height + 18;
        }
        var label = new Label { Text = text, AutoSize = false, Location = new Point(margin, y), UseMnemonic = false };
        var textSize = TextRenderer.MeasureText(text, dialog.Font, new Size(width - (2 * margin), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        label.Size = new Size(width - (2 * margin), textSize.Height + 6);
        dialog.Controls.Add(label);
        y += label.Height + 16;
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(100, 32), Location = new Point((width - 100) / 2, y) };
        dialog.Controls.Add(ok);
        dialog.AcceptButton = dialog.CancelButton = ok;
        dialog.ClientSize = new Size(width, y + ok.Height + margin);
        Theme.Apply(dialog);
        dialog.ShowDialog(this);
    }

    private void Menu_Backups_Click(object? sender, EventArgs e)
    {
        if (SAV == null)
            return;
        using var dialog = new BackupManager(SAV.Folder);
        dialog.ShowDialog(this);
        // The save in the opened folder was replaced by a backup: read it again.
        if (dialog.RestoredInto != null && SameFolder(dialog.RestoredInto, SAV.Folder))
            TryOpen(SAV.Folder);
    }

    private void Menu_Compare_Click(object sender, EventArgs e)
    {
        if (SAV == null || Baseline == null)
            return;
        try
        {
            CommitEditors(false);
            MessageBox.Show(this, Loc.T("Changes since the save was opened:") + "\r\n\r\n" + BuildChangeSummary(), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            ShowError(Loc.Msg(ex.Message));
        }
    }

    private void Menu_Export_Click(object sender, EventArgs e)
    {
        if (SAV == null)
            return;
        try
        {
            if (!CommitEditors(true))
                return;
            var summary = Loc.T("Changes since the save was opened:") + "\r\n\r\n" + BuildChangeSummary() + "\r\n\r\n" + Loc.T("Choose the folder and export?");
            if (MessageBox.Show(this, summary, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            using var dialog = new FolderBrowserDialog { Description = Loc.T("Select a new, empty folder for the edited save, or the same folder to write over it (a backup is made)"), UseDescriptionForTitle = true };
            dialog.SelectedPath = SAV.Folder;
            if (dialog.ShowDialog() != DialogResult.OK)
                return;
            if (SameFolder(dialog.SelectedPath, SAV.Folder))
            {
                // The same folder is allowed: the old files are backed up first.
                WriteInPlace(true);
                return;
            }
            SAV.Export(dialog.SelectedPath);
            SAV = SaveFolder.Read(dialog.SelectedPath);
            ReloadAfterExport();
            L_Status.Text = Loc.F("Exported to {0}", dialog.SelectedPath);
            MessageBox.Show(this, Loc.T("The edited save was exported and verified.") + "\r\n\r\n" + Loc.T("Next time you can use File > Save to the same folder (with backup)."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            ShowError(Loc.Msg(ex.Message));
        }
    }

    private static bool SameFolder(string a, string b) =>
        Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar).Equals(Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    /// <summary>Writes the edited save over the folder it was read from. The old files go to a backup folder first.</summary>
    private void WriteInPlace(bool confirm)
    {
        var target = SAV!.Folder;
        if (confirm && MessageBox.Show(this, Loc.F("Write the changes over this folder?\r\n{0}\r\n\r\nThe whole save is copied to a backup folder first.", target),
                "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        var result = SAV.ExportInPlace(target);
        SAV = SaveFolder.Read(target);
        ReloadAfterExport();
        if (result.FilesWritten == 0)
        {
            L_Status.Text = Loc.T("Nothing changed in the folder.");
            MessageBox.Show(this, Loc.T("Nothing changed in the folder, so no file was written."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        L_Status.Text = Loc.F("Saved over {0}", target);
        var text = Loc.F("The edited save was written over the folder and verified. Files written: {0}.", result.FilesWritten);
        if (result.BackupFolder != null)
            text += "\r\n\r\n" + Loc.F("The whole old save was copied to:\r\n{0}", result.BackupFolder);
        MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Menu_ExportAgain_Click(object sender, EventArgs e)
    {
        if (SAV == null)
            return;
        try
        {
            if (!Directory.Exists(SAV.Folder))
            {
                ShowError(Loc.F("The save folder is not there anymore:\r\n{0}", SAV.Folder));
                return;
            }
            if (!CommitEditors(true))
                return;
            var summary = Loc.T("Changes since the save was opened:") + "\r\n\r\n" + BuildChangeSummary() + "\r\n\r\n" +
                Loc.F("Write the changes over this folder?\r\n{0}\r\n\r\nThe whole save is copied to a backup folder first.", SAV.Folder);
            if (MessageBox.Show(this, summary, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            WriteInPlace(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            ShowError(Loc.Msg(ex.Message));
        }
    }

    private void TC_Editor_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (Loading || SAV == null)
            return;
        SyncHistory();
        Editor_Flags.RefreshValues();
        if (TC_Editor.SelectedTab?.Controls.Contains(Editor_Photos) == true)
            Editor_Photos.RefreshValues();
        if (TC_Editor.SelectedTab?.Controls.Contains(Editor_Catalogue) == true)
            Editor_Catalogue.RefreshValues();
        Editor_Skills.RefreshValues();
        Editor_Reactions.RefreshValues();
        if (TC_Editor.SelectedTab?.Controls.Contains(Editor_Favorites) == true)
            Editor_Favorites.RefreshValues();
        if (TC_Editor.SelectedTab?.Controls.Contains(Editor_Library) == true)
            Editor_Library.RefreshValues();
    }

    /// <summary>What the Library tab needs to know about the open save (its "My save" filter).</summary>
    private LibrarySaveInfo? LibrarySaveInfoNow()
    {
        if (SAV == null)
            return null;
        var common = SAV.Common;
        return new LibrarySaveInfo
        {
            Registered = common.IsObtained,
            Bag = common.Inventory.Where(z => !z.IsEmpty).Select(z => z.ItemId).ToHashSet(),
            Storage = Editor_Storage.StoredItemIds(),
        };
    }

    /// <summary>Which place the Favorites and Library tabs sent items to last (so Ctrl+Z there undoes that one).</summary>
    private int FavoritesLastDest = -1;

    private int FavoritesFreeSlots(int dest)
    {
        if (SAV == null)
            return -1;
        if (dest == FavoritesEditor.DestStorage)
            return Editor_Storage.FreeSlotCount;
        var start = dest == FavoritesEditor.DestSecondaryBag ? SaveLayout.MainInventoryCount : 0;
        var end = dest == FavoritesEditor.DestSecondaryBag ? SAV.Common.Inventory.Length : SaveLayout.MainInventoryCount;
        return Enumerable.Range(start, end - start).Count(z => SAV.Common.Inventory[z].IsEmpty);
    }

    private int FavoritesSend(int dest, IReadOnlyList<(ushort Id, byte Count)> items)
    {
        if (SAV == null || items.Count == 0)
            return 0;
        int placed;
        if (dest == FavoritesEditor.DestStorage)
            placed = Editor_Storage.AddItems(items);
        else
        {
            var secondary = dest == FavoritesEditor.DestSecondaryBag;
            if ((InventoryStart != 0) != secondary)
                CB_Inventory.SelectedIndex = secondary ? 1 : 0; // shows that bar, so the list matches what is written
            var start = secondary ? SaveLayout.MainInventoryCount : 0;
            var end = secondary ? SAV.Common.Inventory.Length : SaveLayout.MainInventoryCount;
            var empties = Enumerable.Range(start, end - start).Where(z => SAV.Common.Inventory[z].IsEmpty).ToList();
            var writes = items.Take(empties.Count).Select((z, i) => (empties[i], (uint)z.Id, z.Count)).ToList();
            BagApply(writes);
            placed = writes.Count;
        }
        if (placed != 0)
            FavoritesLastDest = dest;
        L_Status.Text = Loc.F("{0} item(s) sent.", placed);
        return placed;
    }

    private void UpdateStatus()
    {
        L_Status.Text = SAV == null ? Loc.T("Open a save folder to begin.") : Loc.F("Loaded: {0}.", SAV.Common.PlayerName);
    }

    private bool ConfirmDiscard() => !HasChanges || MessageBox.Show(this,
        Loc.T("There are changes that were not exported yet. If you open another save now, they will be lost.\r\n\r\nOpen the other save anyway?"),
        "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    private void ShowError(string message) => MessageBox.Show(this, message, "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Error);

    /// <summary>Warns that the save comes from a game version PokoHex cannot edit yet. Nothing is opened, so nothing can be damaged.</summary>
    private void ShowUnsupportedVersion(UnsupportedSaveVersionException ex)
    {
        var text = ex.IsNewer
            ? Loc.T("This save looks like it was made by a newer version of the game, which PokoHex does not support yet.")
            : Loc.T("This save was made by a game version that PokoHex does not recognize.");
        text += "\r\n\r\n" + Loc.T("The save was not opened and nothing was changed. PokoHex can edit saves from game versions 3.0.0 and 2.0.1 (and 1.0.4).");
        text += "\r\n\r\n" + Loc.F("Save version number found in the file: 0x{0:X8}", ex.Version);
        text += "\r\n\r\n" + Loc.T("Do not edit this save with this PokoHex: a wrong layout could corrupt it. Keep your own backup and wait for an update.");
        MessageBox.Show(this, text, Loc.T("Save version not supported"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    private void Main_FormClosing(object sender, FormClosingEventArgs e)
    {
        e.Cancel = !ConfirmClose();
        if (!e.Cancel)
            RememberWindow();
    }
    private void Menu_Exit_Click(object sender, EventArgs e) => Close();

    private void Main_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void Main_DragDrop(object sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
            TryOpen(paths[0]);
    }
}
