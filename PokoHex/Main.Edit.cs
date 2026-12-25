using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

// Undo / redo, the Edit and Help menus, the "not applied yet" marks on the tabs and the remembered window.
public partial class Main
{
    private enum EditorTab { Player, Items, Storage, Library, Favorites, Villagers, Catalogue, Photos, Map, Flags }

    private TabPage Page_Player = null!, Page_Items = null!, Page_Storage = null!, Page_Library = null!, Page_Favorites = null!, Page_Villagers = null!, Page_Catalogue = null!, Page_Photos = null!, Page_Map = null!, Page_Flags = null!;
    private ToolStripMenuItem Menu_Undo = null!, Menu_Redo = null!, Menu_Copy = null!, Menu_Cut = null!, Menu_Paste = null!, Menu_PasteEmpty = null!, Menu_Duplicate = null!, Menu_Clear = null!, Menu_SelectAll = null!;
    private ImageList TabIcons = null!;

    /// <summary>Remembers what changed in the player, villagers and flags tabs, so many steps can be undone and redone.</summary>
    private ByteHistory? History;
    private byte[]? HistoryFor;
    private System.Windows.Forms.Timer? Ticker;
    private string TitleBase = "PokoHex";

    private const int IconDot = 0, IconWarning = 1, IconWarningDot = 2;

    private TabPage PageOf(EditorTab tab) => tab switch
    {
        EditorTab.Player => Page_Player,
        EditorTab.Items => Page_Items,
        EditorTab.Storage => Page_Storage,
        EditorTab.Library => Page_Library,
        EditorTab.Favorites => Page_Favorites,
        EditorTab.Villagers => Page_Villagers,
        EditorTab.Catalogue => Page_Catalogue,
        EditorTab.Photos => Page_Photos,
        EditorTab.Map => Page_Map,
        _ => Page_Flags,
    };

    private EditorTab CurrentTab => Enum.GetValues<EditorTab>().FirstOrDefault(z => PageOf(z) == TC_Editor.SelectedTab);

    private static bool IsRisky(EditorTab tab) => tab is EditorTab.Map or EditorTab.Flags;

    // These tabs write straight into the common save data, so a byte comparison finds what changed. The other tabs keep their own lists.
    private static bool UsesByteHistory(EditorTab tab) => tab is EditorTab.Player or EditorTab.Villagers or EditorTab.Flags;

    private void InitEditing()
    {
        TabIcons = new ImageList(components) { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
        TabIcons.Images.Add(DrawTabIcon(false, true));
        TabIcons.Images.Add(DrawTabIcon(true, false));
        TabIcons.Images.Add(DrawTabIcon(true, true));
        TC_Editor.ImageList = TabIcons;
        // Big tabs, all the same size, drawn here so the text is centered (and so they do not look like the menu bar).
        TC_Editor.DrawMode = TabDrawMode.OwnerDrawFixed;
        TC_Editor.SizeMode = TabSizeMode.Fixed;
        TC_Editor.Multiline = true;
        TC_Editor.DrawItem += TC_Editor_DrawItem;
        TC_Editor.SizeChanged += (_, _) => UpdateTabSizes();
        Shown += (_, _) => UpdateTabSizes();
        UpdateTabSizes();
        Ticker = new System.Windows.Forms.Timer(components) { Interval = 300 };
        Ticker.Tick += (_, _) => EditingTick();
        Ticker.Start();
        TC_Editor.Deselecting += (_, _) => CommitHistory();
        Menu_Edit.DropDownOpening += (_, _) => UpdateEditMenu();
        TB_Name.TextChanged += (_, _) =>
        {
            TB_Name_TextChanged_Count();
            RefreshIndicators();
        };
    }

    private bool ResizingTabs;

    /// <summary>
    /// All tabs have the same width and always stay on one row. They share the whole width of the bar; the window cannot be made
    /// narrower than what the longest tab name (in the language in use, at this zoom) needs, so no name is ever cut and no tab drops to a second row.
    /// </summary>
    private void UpdateTabSizes()
    {
        if (TC_Editor == null || TC_Editor.TabPages.Count == 0 || ResizingTabs)
            return;
        ResizingTabs = true;
        try
        {
            var scale = DeviceDpi / 96f;
            var count = TC_Editor.TabPages.Count;
            var widest = TC_Editor.TabPages.Cast<TabPage>().Max(z => TextRenderer.MeasureText(z.Text, TC_Editor.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
            var sideRoom = (int)Math.Ceiling(16 * scale); // the same room on both sides: the little mark is on the left, the text stays in the middle
            var needed = widest + sideRoom * 2 + 2;       // the narrowest a tab may be
            const int Slack = 8;                          // a few pixels the tab control keeps for itself
            var height = Math.Max((int)(36 * scale), TC_Editor.Font.Height + (int)(18 * scale));

            // The window cannot get narrower than the tabs need.
            var around = Width - TC_Editor.Width; // frame and borders around the tab control
            if (TC_Editor.Width > 0 && IsHandleCreated && WindowState == FormWindowState.Normal)
            {
                var minimum = around + needed * count + Slack;
                var room = Screen.FromControl(this).WorkingArea.Width;
                MinimumSize = new Size(Math.Min(Math.Max(800, minimum), room), MinimumSize.Height);
            }

            var share = TC_Editor.Width > 0 ? (TC_Editor.Width - Slack) / count : needed;
            TC_Editor.ItemSize = new Size(Math.Max(needed, share), height);
            TC_Editor.Invalidate();
        }
        finally
        {
            ResizingTabs = false;
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        UpdateTabSizes();
    }

    private void TC_Editor_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= TC_Editor.TabPages.Count)
            return;
        var page = TC_Editor.TabPages[e.Index];
        var selected = e.Index == TC_Editor.SelectedIndex;
        var scale = DeviceDpi / 96f;
        var box = Rectangle.Inflate(e.Bounds, -1, 0);
        box.Height -= 1;
        var g = e.Graphics;
        // Something changed but not applied yet: the whole tab turns red with white letters, so it cannot be missed.
        var pending = page.ImageIndex == IconDot;
        var red = selected ? Color.FromArgb(222, 48, 48) : Color.FromArgb(192, 32, 32);
        using (var fill = new SolidBrush(pending ? red : selected ? SystemColors.Window : SystemColors.ControlLight))
            g.FillRectangle(fill, box);
        using (var edge = new Pen(pending ? Color.FromArgb(120, 10, 10) : SystemColors.ControlDark))
            g.DrawRectangle(edge, box.X, box.Y, box.Width - 1, box.Height - 1);
        if (selected)
        {
            using var accent = new SolidBrush(pending ? Color.White : SystemColors.Highlight);
            g.FillRectangle(accent, box.X, box.Y, box.Width, Math.Max(3, (int)(3 * scale)));
        }
        TextRenderer.DrawText(g, page.Text, TC_Editor.Font, box, pending ? Color.White : SystemColors.ControlText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    private static Bitmap DrawTabIcon(bool warning, bool dot)
    {
        var bitmap = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (warning)
        {
            using var fill = new SolidBrush(Color.FromArgb(240, 180, 20));
            using var edge = new Pen(Color.FromArgb(150, 100, 0), 1f);
            PointF[] triangle = [new(8f, 1.5f), new(15f, 14f), new(1f, 14f)];
            g.FillPolygon(fill, triangle);
            g.DrawPolygon(edge, triangle);
            using var mark = new SolidBrush(Color.FromArgb(80, 50, 0));
            g.FillRectangle(mark, 7.2f, 5.5f, 1.6f, 4.5f);
            g.FillEllipse(mark, 7.1f, 10.8f, 1.8f, 1.8f);
        }
        if (dot)
        {
            var box = warning ? new RectangleF(9f, 9f, 7f, 7f) : new RectangleF(3f, 3f, 10f, 10f);
            using var fill = new SolidBrush(Color.FromArgb(235, 110, 20));
            using var edge = new Pen(Color.White, 1f);
            g.FillEllipse(fill, box);
            g.DrawEllipse(edge, box);
        }
        return bitmap;
    }

    // ---- History of the tabs that write into the common data ----

    private void EnsureHistory()
    {
        if (SAV == null)
            return;
        if (History == null || !ReferenceEquals(HistoryFor, SAV.Common.Data))
        {
            History = new ByteHistory(SAV.Common.Data);
            HistoryFor = SAV.Common.Data;
        }
    }

    /// <summary>Makes what changed in the current tab one step of the history.</summary>
    private void CommitHistory()
    {
        if (SAV == null)
            return;
        EnsureHistory();
        var tab = CurrentTab;
        if (UsesByteHistory(tab))
            History!.Commit(tab.ToString());
    }

    private void EditingTick()
    {
        if (SAV == null)
        {
            History = null;
            HistoryFor = null;
        }
        else
        {
            EnsureHistory();
            var tab = CurrentTab;
            if (UsesByteHistory(tab))
                History!.Commit(tab.ToString());
            else if (History!.HasUncommitted)
                History.Sync(); // changed by a tab with its own history: not for this one
        }
        RefreshIndicators();
    }

    private void SyncHistory()
    {
        EnsureHistory();
        History?.Sync();
    }

    private bool CanUndoNow(bool redo)
    {
        if (SAV == null)
            return false;
        return CurrentTab switch
        {
            EditorTab.Items => redo ? BagUndo.CanRedo : BagUndo.CanUndo,
            EditorTab.Storage => redo ? Editor_Storage.CanRedo : Editor_Storage.CanUndo,
            EditorTab.Favorites or EditorTab.Library => FavoritesLastDest == FavoritesEditor.DestStorage ? (redo ? Editor_Storage.CanRedo : Editor_Storage.CanUndo) : (redo ? BagUndo.CanRedo : BagUndo.CanUndo),
            EditorTab.Map => redo ? Editor_Map.CanRedo : Editor_Map.CanUndo,
            EditorTab.Catalogue => redo ? Editor_Catalogue.CanRedo : Editor_Catalogue.CanUndo,
            EditorTab.Photos => redo ? Editor_Photos.CanRedo : Editor_Photos.CanUndo,
            _ => History != null && (redo ? History.CanRedo : History.CanUndo || History.HasUncommitted),
        };
    }

    /// <summary>Ctrl+Z / Ctrl+Y: goes back or forward one step in the tab that is open.</summary>
    private void UndoRedo(bool redo)
    {
        if (SAV == null)
            return;
        switch (CurrentTab)
        {
            case EditorTab.Items: if (redo) BagRedoLast(); else BagUndoLast(); return;
            case EditorTab.Storage: if (redo) Editor_Storage.RedoLast(); else Editor_Storage.UndoLast(); return;
            case EditorTab.Favorites:
            case EditorTab.Library:
                if (FavoritesLastDest == FavoritesEditor.DestStorage)
                {
                    if (redo) Editor_Storage.RedoLast(); else Editor_Storage.UndoLast();
                }
                else if (redo) BagRedoLast();
                else BagUndoLast();
                return;
            case EditorTab.Map: if (redo) Editor_Map.RedoEdit(); else Editor_Map.UndoEdit(); return;
            case EditorTab.Catalogue: if (redo) Editor_Catalogue.RedoEdit(); else Editor_Catalogue.UndoEdit(); return;
            case EditorTab.Photos: if (redo) Editor_Photos.RedoEdit(); else Editor_Photos.UndoEdit(); return;
        }
        EnsureHistory();
        CommitHistory();
        var scope = redo ? History!.Redo() : History!.Undo();
        if (scope == null)
        {
            L_Status.Text = Loc.T(redo ? "Nothing to redo." : "Nothing to undo.");
            return;
        }
        Editor_Villagers.ReloadValues();
        Editor_Flags.ReloadValues();
        Editor_Quests.ReloadValues();
        Editor_Skills.ReloadValues();
        Editor_Reactions.ReloadValues();
        Editor_Wardrobe.ReloadValues();
        Editor_Collections.ReloadValues();
        if (SAV != null)
        {
            TB_Name.Text = SAV.Common.PlayerName;
            UpdatePlayerCard();
            TB_Name_TextChanged_Count();
        }
        if (Enum.TryParse<EditorTab>(scope, out var tab) && tab != CurrentTab)
        {
            TC_Editor.SelectedTab = PageOf(tab);
            History.Sync();
        }
        L_Status.Text = Loc.T(redo ? "Redone." : "Undone.");
    }

    // ---- Keyboard ----

    /// <summary>The control that has the keyboard focus, even inside other controls.</summary>
    private Control? FocusedControl()
    {
        Control? control = this;
        while (control is ContainerControl { ActiveControl: not null } container)
            control = container.ActiveControl;
        return control;
    }

    private bool TypingInTextField() => FocusedControl() is TextBoxBase or ComboBox { DropDownStyle: not ComboBoxStyle.DropDownList } or RichTextBox;

    private bool HandleEditKey(Keys keyData)
    {
        if (SAV == null)
            return false;
        switch (keyData)
        {
            // Text fields keep their own undo.
            case Keys.Control | Keys.Z when !TypingInTextField():
                UndoRedo(redo: false);
                return true;
            case Keys.Control | Keys.Y when !TypingInTextField():
            case Keys.Control | Keys.Shift | Keys.Z when !TypingInTextField():
                UndoRedo(redo: true);
                return true;
        }
        return false;
    }

    // ---- Menus ----

    private void UpdateEditMenu()
    {
        var tab = SAV == null ? (EditorTab?)null : CurrentTab;
        var bag = tab == EditorTab.Items;
        var storage = tab == EditorTab.Storage && Editor_Storage.HasStage;
        var batch = bag || storage;
        Menu_Undo.Enabled = SAV != null && CanUndoNow(false);
        Menu_Redo.Enabled = SAV != null && CanUndoNow(true);
        Menu_Copy.Enabled = Menu_Cut.Enabled = Menu_Paste.Enabled = Menu_PasteEmpty.Enabled = batch;
        Menu_Duplicate.Enabled = Menu_Clear.Enabled = batch;
        Menu_Copy.Enabled |= tab is EditorTab.Favorites or EditorTab.Library;
        Menu_SelectAll.Enabled = batch || tab is EditorTab.Favorites or EditorTab.Library;
    }

    private void Menu_Undo_Click(object? sender, EventArgs e) => UndoRedo(redo: false);
    private void Menu_Redo_Click(object? sender, EventArgs e) => UndoRedo(redo: true);

    private void EditCopy(bool cut)
    {
        if (CurrentTab == EditorTab.Items) BagCopy(cut); else if (CurrentTab == EditorTab.Storage) Editor_Storage.CopyCommand(cut); else if (CurrentTab == EditorTab.Favorites && !cut) Editor_Favorites.CopySelected(); else if (CurrentTab == EditorTab.Library && !cut) Editor_Library.CopySelected();
    }

    private void EditPaste(bool intoEmpty)
    {
        if (CurrentTab == EditorTab.Items) BagPaste(intoEmpty); else if (CurrentTab == EditorTab.Storage) Editor_Storage.PasteCommand(intoEmpty);
    }

    private void EditDuplicate()
    {
        if (CurrentTab == EditorTab.Items) BagDuplicate(); else if (CurrentTab == EditorTab.Storage) Editor_Storage.DuplicateCommand();
    }

    private void EditClear()
    {
        if (CurrentTab == EditorTab.Items) BagClear(); else if (CurrentTab == EditorTab.Storage) Editor_Storage.ClearCommand();
    }

    private void EditSelectAll()
    {
        if (CurrentTab == EditorTab.Items) DGV_Items.SelectAll(); else if (CurrentTab == EditorTab.Storage) Editor_Storage.SelectAllCommand(); else if (CurrentTab == EditorTab.Favorites) Editor_Favorites.SelectAllItems(); else if (CurrentTab == EditorTab.Library) Editor_Library.SelectAllItems();
    }

    private void Menu_Shortcuts_Click(object? sender, EventArgs e)
    {
        var text = Loc.T("Shortcuts and help")
            + "\r\n\r\n" + Loc.T("Ctrl+O   open a save folder")
            + "\r\n" + Loc.T("Ctrl+S   export a copy of the save")
            + "\r\n" + Loc.T("Ctrl+Shift+S   save to the same folder (with backup)")
            + "\r\n\r\n" + Loc.T("Ctrl+Z   undo (in the tab that is open)")
            + "\r\n" + Loc.T("Ctrl+Y or Ctrl+Shift+Z   redo")
            + "\r\n\r\n" + Loc.T("Items and Storage:")
            + "\r\n" + Loc.T("Ctrl+C copy, Ctrl+X cut, Ctrl+V paste, Ctrl+Shift+V paste into empty slots")
            + "\r\n" + Loc.T("Ctrl+D duplicate, Del clear, Ctrl+A select all")
            + "\r\n" + Loc.T("Drag with the mouse to move slots; hold Ctrl to copy them")
            + "\r\n" + Loc.T("Shift + drag draws a square to select several slots; Ctrl + click picks them one by one")
            + "\r\n" + Loc.T("With two or more slots selected, the side panel offers color, amount, copy, cut, duplicate, clear and sending to the other tab")
            + "\r\n" + Loc.T("Ctrl+B copies the bag slot into the storage slot; Ctrl+Shift+B does the opposite")
            + "\r\n\r\n" + Loc.T("Favorites:")
            + "\r\n" + Loc.T("Select items (click, Ctrl or Shift), then Ctrl+C or right-click > Copy, and paste in Items or Storage with Ctrl+V")
            + "\r\n\r\n" + Loc.T("Marks on the tabs:")
            + "\r\n" + Loc.T("Red tab: something was changed but not applied yet (press Set).")
            + "\r\n" + Loc.T("An asterisk (*) in the window title: there are changes not exported yet.");
        MessageBox.Show(this, text, Loc.T("Shortcuts and help"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ---- "Not applied yet" marks ----

    private bool PendingIn(EditorTab tab) => SAV != null && (tab switch
    {
        EditorTab.Player => TB_Name.Text != SAV.Common.PlayerName || HasCoinsChanges || Editor_Skills.HasChanges || Editor_Reactions.HasChanges,
        EditorTab.Items => HasSlotChanges,
        EditorTab.Villagers => Editor_Villagers.HasChanges,
        EditorTab.Map => Editor_Map.HasChanges,
        EditorTab.Flags => Editor_Flags.HasChanges,
        _ => false,
    });

    private void RefreshIndicators()
    {
        foreach (var tab in Enum.GetValues<EditorTab>())
        {
            var page = PageOf(tab);
            var pending = PendingIn(tab);
            var index = pending ? IconDot : -1; // marks "not applied yet": the tab is painted red (the image itself is no longer drawn)
            if (page.ImageIndex != index)
            {
                page.ImageIndex = index;
                TC_Editor.Invalidate();
            }
            var tip = pending ? Loc.T("Changed but not applied yet. Press Set to apply.") : IsRisky(tab) ? Loc.T("Risky tab: wrong changes can break the save. Keep a backup.") : string.Empty;
            if (page.ToolTipText != tip)
                page.ToolTipText = tip;
        }
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        var title = (HasChanges ? "* " : string.Empty) + TitleBase;
        if (Text != title)
            Text = title;
    }

    // ---- Closing and the remembered window ----

    private bool ConfirmClose() => !HasChanges || MessageBox.Show(this,
        Loc.T("There are changes that were not exported yet. If you close now, they will be lost.\r\n\r\nUse File > Export (Ctrl+S) first to keep them.\r\n\r\nClose anyway?"),
        "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private void RestoreWindow()
    {
        if (AppSettings.WindowWidth >= MinimumSize.Width && AppSettings.WindowHeight >= MinimumSize.Height)
        {
            var bounds = new Rectangle(AppSettings.WindowX, AppSettings.WindowY, AppSettings.WindowWidth, AppSettings.WindowHeight);
            // Only if it is still on a screen that exists (a monitor may have been unplugged).
            if (Screen.AllScreens.Any(z => z.WorkingArea.IntersectsWith(bounds) && Rectangle.Intersect(z.WorkingArea, bounds).Width >= 120 && Rectangle.Intersect(z.WorkingArea, bounds).Height >= 60))
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = bounds;
            }
        }
        if (AppSettings.WindowMaximized)
            WindowState = FormWindowState.Maximized;
        if (Enum.TryParse<EditorTab>(AppSettings.LastTab, out var tab) && !IsRisky(tab))
            TC_Editor.SelectedTab = PageOf(tab);
    }

    private void RememberWindow()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        if (WindowState != FormWindowState.Minimized)
        {
            AppSettings.WindowX = bounds.X;
            AppSettings.WindowY = bounds.Y;
            AppSettings.WindowWidth = bounds.Width;
            AppSettings.WindowHeight = bounds.Height;
            AppSettings.WindowMaximized = WindowState == FormWindowState.Maximized;
        }
        AppSettings.LastTab = CurrentTab.ToString();
        AppSettings.Save();
    }
}
