using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public partial class VillagerEditor : UserControl
{
    private SaveFile? SAV;
    private bool Loading;
    private int SelectedVillager = -1;
    private int[] Areas = [];

    public VillagerEditor()
    {
        InitializeComponent();
        // The details keep two columns of the width they are given; they are laid out again when the window changes size.
        GB_Details.SizeChanged += (_, _) => LayoutDetails();
        // On each resident of the grid: a row with the pictures of what it wears, in the order head, face, neck, back, tail.
        Tiles_Villagers.BadgesOf = row =>
        {
            if (SAV?.Accessories is not { } accessories || row < 0 || row >= DGV_Villagers.Rows.Count || DGV_Villagers.Rows[row].Tag is not int resident)
                return [];
            var list = new List<Image>();
            foreach (var worn in accessories.Read(resident))
            {
                var item = AccessoryInfo.GetItem(worn.Number);
                if (item > 0 && ItemSprite.GetItemSprite((ushort)item) is { } image)
                    list.Add(image);
            }
            return list;
        };
    }

    /// <summary>One thing a resident can wear: the place on the body, its menu and what the save had when the resident was shown.</summary>
    private sealed record AccessoryRow(AccessorySlot Place, ComboBox Box, int Current);

    /// <summary>One entry of the menus of accessories: the picture of the item is drawn in front of the name.</summary>
    private sealed record AccessoryChoice(int Number, string Text, Image? Icon)
    {
        public override string ToString() => Text;
    }

    private readonly List<AccessoryRow> AccessoryRows = [];
    private Font? InfoFont;
    private Font? NoteFont;
    private bool LayingOut;

    public bool HasChanges
    {
        get
        {
            if (SAV == null || SelectedVillager < 0)
                return false;
            var villager = SAV.Villagers[SelectedVillager];
            return NUD_Friendship.Value != villager.Friendship || CHK_NameConversation.Checked != villager.NameConversationFinished || AccessoriesChanged();
        }
    }

    public void LoadSave(SaveFile save)
    {
        SAV = save;
        Loading = true;
        SelectedVillager = -1;
        TB_Search.Clear();
        CB_Area.Items.Clear();
        Areas = [-1, .. save.Villagers.Where(z => !z.IsEmpty).Select(z => (int)z.Home.StageId).Distinct().Order()];
        foreach (var area in Areas)
            CB_Area.Items.Add(GetAreaDisplayName(area));
        CB_Area.SelectedIndex = 0;
        TB_Search.Enabled = CB_Area.Enabled = save.Villagers.Length != 0;
        B_MaxAll.Enabled = B_NameAll.Enabled = save.Villagers.Any(z => !z.IsEmpty);
        Loading = false;
        LoadVillagers();
    }

    /// <summary>Shows again what is in the save, without applying what is typed. Used after an undo.</summary>
    public void ReloadValues()
    {
        if (SAV != null)
            LoadVillager();
    }

    private static string EnglishName(int index)
    {
        var names = GameInfo.GetStrings("en").villagerlist;
        return (uint)index < names.Length ? names[index] : string.Empty;
    }

    private void B_MaxAll_Click(object? sender, EventArgs e)
    {
        if (SAV == null)
            return;
        SaveChanges();
        var villagers = SAV.Villagers.Where(z => !z.IsEmpty).ToArray();
        if (villagers.Length == 0 || MessageBox.Show(this, Loc.F("Set the friendship points of all {0} villagers to the maximum ({1})?", villagers.Length, Villager.FriendshipTierMaximum),
                "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        foreach (var villager in villagers.Where(z => z.Friendship < Villager.FriendshipTierMaximum))
            villager.Friendship = Villager.FriendshipTierMaximum;
        LoadVillager();
    }

    /// <summary>Sets the friendship of every resident to the maximum, without asking (the shortcut of the Player tab). Returns how many changed.</summary>
    public int MaxFriendshipAll()
    {
        if (SAV == null)
            return 0;
        SaveChanges();
        var villagers = SAV.Villagers.Where(z => !z.IsEmpty && z.Friendship < Villager.FriendshipTierMaximum).ToArray();
        foreach (var villager in villagers)
            villager.Friendship = Villager.FriendshipTierMaximum;
        LoadVillager();
        return villagers.Length;
    }

    private void B_NameAll_Click(object? sender, EventArgs e)
    {
        if (SAV == null)
            return;
        SaveChanges();
        var villagers = SAV.Villagers.Where(z => !z.IsEmpty).ToArray();
        if (villagers.Length == 0 || MessageBox.Show(this, Loc.F("Mark the name conversation as completed for all {0} villagers?", villagers.Length),
                "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        foreach (var villager in villagers)
            villager.NameConversationFinished = true;
        LoadVillager();
    }

    public void RefreshLanguage()
    {
        SaveChanges();
        Loading = true;
        TB_Search.Clear();
        var selectedArea = CB_Area.SelectedIndex;
        for (int i = 0; i < Areas.Length; i++)
            CB_Area.Items[i] = GetAreaDisplayName(Areas[i]);
        CB_Area.SelectedIndex = selectedArea;
        Loading = false;
        LoadVillagers();
    }

    private static string GetAreaName(int area)
    {
        if (area == 0)
            return Loc.T("No home");
        var names = GameInfo.Strings.arealist;
        return (uint)area < names.Length && names[area].Length != 0 ? names[area] : Loc.F("Area {0}", area);
    }

    private string GetAreaDisplayName(int area)
    {
        if (area < 0)
            return Loc.T("All areas");
        var name = GetAreaName(area);
        return Areas.Count(z => z >= 0 && GetAreaName(z) == name) > 1 ? $"{name} ({area})" : name;
    }

    private static string GetVillagerName(int index)
    {
        var names = GameInfo.Strings.villagerlist;
        return (uint)index < names.Length && names[index].Length != 0 ? names[index] : $"Villager {index:D4}";
    }

    private void LoadVillagers()
    {
        if (SAV == null)
            return;
        Loading = true;
        var selected = SelectedVillager;
        var area = CB_Area.SelectedIndex < 0 ? -1 : Areas[CB_Area.SelectedIndex];
        var entries = SAV.Villagers.Where(z => !z.IsEmpty && (area < 0 || z.Home.StageId == area))
            .Select(z => new VillagerInfo(z.Index, GetVillagerName(z.Index)))
            .Where(z => TextSearch.Matches(TB_Search.Text, z.Text, z.Value, EnglishName(z.Value)))
            .OrderBy(z => z.Text).ThenBy(z => z.Value).ToArray();
        DGV_Villagers.Rows.Clear();
        foreach (var entry in entries)
            DGV_Villagers.Rows[DGV_Villagers.Rows.Add(VillagerSprite.GetVillagerSprite(entry.Value), entry.Text)].Tag = entry.Value;
        var chosen = DGV_Villagers.Rows.Cast<DataGridViewRow>().FirstOrDefault(z => (int)z.Tag! == selected) ?? DGV_Villagers.Rows.Cast<DataGridViewRow>().FirstOrDefault();
        DGV_Villagers.ClearSelection();
        if (chosen != null)
        {
            DGV_Villagers.CurrentCell = chosen.Cells[1];
            chosen.Selected = true;
        }
        SelectedVillager = chosen?.Tag is int value ? value : -1;
        L_Count.Text = SAV.Villagers.Length == 0
            ? Loc.T("Villager editing is not available for this save version.")
            : Loc.F("{0} of {1} villagers", entries.Length, SAV.Villagers.Count(z => !z.IsEmpty));
        Loading = false;
        LoadVillager();
    }

    private void LoadVillager()
    {
        GB_Details.Enabled = SelectedVillager >= 0;
        BuildAccessories();
        UpdateAccessoryButtons();
        if (SAV == null || SelectedVillager < 0)
        {
            GB_Details.Text = Loc.T("Villager");
            PB_Villager.Image = null;
            L_Home.Text = L_Gifts.Text = L_Index.Text = string.Empty;
            Loading = true;
            NUD_Friendship.Value = 0;
            CHK_NameConversation.Checked = false;
            Loading = false;
            LayoutDetails();
            return;
        }
        Loading = true;
        var villager = SAV.Villagers[SelectedVillager];
        GB_Details.Text = GetVillagerName(SelectedVillager);
        PB_Villager.Image = VillagerSprite.GetVillagerSprite(SelectedVillager);
        L_Index.Text = Loc.F("Resident ID: {0:D4}", SelectedVillager);
        NUD_Friendship.Maximum = Math.Max(Villager.FriendshipTierMaximum, (int)villager.Friendship);
        NUD_Friendship.Value = villager.Friendship;
        CHK_NameConversation.Checked = villager.NameConversationFinished;
        L_Gifts.Text = Loc.F("Thank points: {0}\r\nPresent level received: {1}\r\nWaiting for a present: {2}", villager.ThankPoints, villager.ReceivedPresentLevel, Loc.T(villager.WaitingForPresent ? "Yes" : "No"));
        L_Gifts.Text += "\r\n" + MetText(villager);
        var home = villager.Home;
        L_Home.Text = home.Type == 0 ? Loc.T("No home assigned.") : Loc.F("{0}\r\nHome ID: {1}\r\nLast home block: {2}, {3}, {4}", GetAreaName(home.StageId), home.UniqueId, home.BlockX, home.BlockY, home.BlockZ);
        Loading = false;
        LayoutDetails();
    }

    /// <summary>When the resident joined (read only): the date and the play time at that moment.</summary>
    private static string MetText(Villager villager)
    {
        if (villager.MetDate is not { } date)
            return Loc.T("Joined: unknown");
        var seconds = (long)Math.Max(0, villager.MetPlaySeconds);
        return Loc.F("Joined: {0} ({1}h {2:00}min of play)", date.ToString("g", System.Globalization.CultureInfo.CurrentCulture), seconds / 3600, seconds % 3600 / 60);
    }

    public void SaveChanges()
    {
        if (Loading || SAV == null || SelectedVillager < 0)
            return;
        var villager = SAV.Villagers[SelectedVillager];
        if (NUD_Friendship.Value != villager.Friendship)
            villager.Friendship = (ushort)NUD_Friendship.Value;
        if (CHK_NameConversation.Checked != villager.NameConversationFinished)
            villager.NameConversationFinished = CHK_NameConversation.Checked;
        if (SAV.Accessories is { } accessories)
        {
            foreach (var row in AccessoryRows)
            {
                var number = row.Box.SelectedItem is AccessoryChoice choice ? choice.Number : row.Current;
                if (number != accessories.Get(SelectedVillager, row.Place.Slot).Number)
                    accessories.Set(SelectedVillager, row.Place.Slot, number);
            }
            Tiles_Villagers.Invalidate();
        }
    }

    private void DGV_Villagers_SelectionChanged(object? sender, EventArgs e)
    {
        if (Loading)
            return;
        var value = DGV_Villagers.CurrentRow?.Tag is int index && DGV_Villagers.CurrentRow.Selected ? index : DGV_Villagers.SelectedRows.Count > 0 && DGV_Villagers.SelectedRows[0].Tag is int first ? first : -1;
        if (value == SelectedVillager)
        {
            UpdateAccessoryButtons();
            return;
        }
        SaveChanges();
        SelectedVillager = value;
        LoadVillager();
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (Loading)
            return;
        SaveChanges();
        LoadVillagers();
    }

    private bool AccessoriesChanged()
    {
        if (SAV?.Accessories is not { } accessories || SelectedVillager < 0)
            return false;
        foreach (var row in AccessoryRows)
        {
            if (row.Box.SelectedItem is AccessoryChoice choice && choice.Number != accessories.Get(SelectedVillager, row.Place.Slot).Number)
                return true;
        }
        return false;
    }

    /// <summary>Shows what the resident wears, right in the details: one menu for each place on the body, with the picture of each accessory.</summary>
    private void BuildAccessories()
    {
        AccessoryRows.Clear();
        foreach (var control in P_Accessories.Controls.Cast<Control>().ToArray())
            control.Dispose();
        var accessories = SAV?.Accessories;
        var slots = accessories != null && SelectedVillager >= 0 ? AccessoryInfo.GetOrderedSlots(SelectedVillager) : [];
        P_Accessories.Visible = slots.Count != 0;
        P_Accessories.Height = 0;
        if (accessories == null || slots.Count == 0)
            return;
        var scale = DeviceDpi / 96f;
        int S(int value) => (int)Math.Round(value * scale);
        var y = 0;
        foreach (var place in slots)
        {
            var current = accessories.Get(SelectedVillager, place.Slot).Number;
            var numbers = AccessoryInfo.GetChoices(place.Part).OrderBy(AccessoryInfo.GetName, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (current != 0 && !numbers.Contains(current))
                numbers.Add(current);
            var label = new Label { Text = AccessoryInfo.GetPartName(place.Part), AutoSize = true, Location = new Point(0, y), UseMnemonic = false };
            var box = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = S(28),
                IntegralHeight = false,
                MaxDropDownItems = 12,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            box.SetBounds(0, y + label.PreferredHeight + S(2), P_Accessories.Width, S(34));
            box.Items.Add(new AccessoryChoice(0, Loc.T("(Nothing)"), null));
            foreach (var number in numbers)
            {
                var item = AccessoryInfo.GetItem(number);
                box.Items.Add(new AccessoryChoice(number, AccessoryInfo.GetName(number), item > 0 ? ItemSprite.GetItemSprite((ushort)item) : null));
            }
            box.SelectedIndex = current == 0 ? 0 : numbers.IndexOf(current) + 1;
            box.DrawItem += DrawAccessory;
            P_Accessories.Controls.Add(label);
            P_Accessories.Controls.Add(box);
            AccessoryRows.Add(new AccessoryRow(place, box, current));
            y = box.Bottom + S(8);
        }
        P_Accessories.Height = y;
        Theme.Apply(P_Accessories);
    }

    private void DrawAccessory(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox box)
            return;
        e.DrawBackground();
        if (e.Index < 0 || box.Items[e.Index] is not AccessoryChoice choice)
            return;
        var pad = Math.Max(2, (int)Math.Round(3 * DeviceDpi / 96f));
        var side = Math.Max(4, e.Bounds.Height - (2 * pad));
        var room = new Rectangle(e.Bounds.Left + pad, e.Bounds.Top + pad, side, side);
        if (choice.Icon != null)
        {
            var target = ImageLimit.Fit(choice.Icon.Size, room);
            if (!target.IsEmpty)
                e.Graphics.DrawImage(choice.Icon, target);
        }
        var text = new Rectangle(room.Right + (2 * pad), e.Bounds.Top, Math.Max(1, e.Bounds.Right - room.Right - (3 * pad)), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, choice.Text, e.Font, text, e.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        e.DrawFocusRectangle();
    }

    /// <summary>
    /// Places the parts of the details one under the other: the accessories, the Set button and then the information in two columns
    /// (gifts on the left, home on the right) in a smaller type. The texts wrap inside their column, so none of them is ever cut.
    /// </summary>
    private void LayoutDetails()
    {
        if (LayingOut)
            return;
        LayingOut = true;
        try
        {
            var scale = DeviceDpi / 96f;
            int S(int value) => (int)Math.Round(value * scale);
            InfoFont ??= new Font(Font.FontFamily, Font.Size * 0.88f);
            var left = S(16);
            var width = Math.Max(S(220), GB_Details.ClientSize.Width - (2 * left));
            var y = CHK_NameConversation.Bottom + S(14);
            var hasAccessories = P_Accessories.Visible && P_Accessories.Height > 0;
            L_AccNote.Visible = hasAccessories;
            if (hasAccessories)
            {
                // The warning wraps to as many lines as it needs, so none of it is cut.
                NoteFont ??= new Font(InfoFont, FontStyle.Bold);
                L_AccNote.Font = NoteFont;
                L_AccNote.ForeColor = Color.FromArgb(214, 120, 0);
                L_AccNote.MaximumSize = new Size(width, 0);
                L_AccNote.Location = new Point(left, y);
                y = L_AccNote.Bottom + S(8);
            }
            P_Accessories.SetBounds(left, y, width, P_Accessories.Height);
            if (P_Accessories.Visible && P_Accessories.Height > 0)
                y = P_Accessories.Bottom + S(10);
            P_Buttons.SetBounds(left, y, width, LayoutButtons(width, S));
            y = P_Buttons.Bottom + S(18);
            var gap = S(16);
            var column = (width - gap) / 2;
            foreach (var label in new[] { L_Gifts, L_HomeTitle, L_Home })
            {
                label.AutoSize = true;
                label.Font = InfoFont;
                label.MaximumSize = new Size(column, 0);
            }
            L_Gifts.Location = new Point(left, y);
            L_HomeTitle.Location = new Point(left + column + gap, y);
            L_Home.Location = new Point(left + column + gap, L_HomeTitle.Bottom + S(2));
            GB_Details.Height = Math.Max(L_Gifts.Bottom, L_Home.Bottom) + S(20);
        }
        finally
        {
            LayingOut = false;
        }
    }

    /// <summary>
    /// Puts Set (the big one), Copy, Paste and Remove side by side; each is wide enough for its own text, and the ones that do not fit
    /// go to the next row. Returns the height of the panel.
    /// </summary>
    private int LayoutButtons(int available, Func<int, int> S)
    {
        var gap = S(8);
        int x = 0, y = 0, rowHeight = 0;
        foreach (var button in new[] { B_Set, B_Copy, B_Paste, B_Remove })
        {
            if (!button.Visible)
                continue;
            var wanted = button == B_Set ? S(150) : S(100);
            var text = TextRenderer.MeasureText(button.Text, button.Font).Width + S(32);
            var size = new Size(Math.Min(Math.Max(wanted, text), Math.Max(available, wanted)), button == B_Set ? S(34) : S(28));
            if (x > 0 && x + size.Width > available)
            {
                x = 0;
                y += rowHeight + gap;
                rowHeight = 0;
            }
            button.SetBounds(x, y, size.Width, size.Height);
            x += size.Width + gap;
            rowHeight = Math.Max(rowHeight, size.Height);
        }
        return y + rowHeight;
    }

    // ---- Copy, paste and remove the accessories of several residents ------------------------------------------------

    /// <summary>What was copied: the accessories of one resident. It stays until another copy, also when another save is opened.</summary>
    private static WornAccessory[]? CopiedAccessories;

    /// <summary>Raised with a short sentence about what a button or key did, for the status bar.</summary>
    public event Action<string>? Status;

    private int[] ChosenVillagers() => SAV == null ? [] : [.. DGV_Villagers.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Tag).OfType<int>().Distinct().Order()];

    private void UpdateAccessoryButtons()
    {
        var accessories = SAV?.Accessories;
        var show = accessories != null;
        if (B_Copy.Visible != show)
        {
            B_Copy.Visible = B_Paste.Visible = B_Remove.Visible = show;
            LayoutDetails();
        }
        if (accessories == null)
            return;
        var chosen = ChosenVillagers().Where(z => AccessoryInfo.GetSlots(z).Count != 0).ToArray();
        B_Copy.Enabled = SelectedVillager >= 0 && AccessoryInfo.GetSlots(SelectedVillager).Count != 0;
        B_Paste.Enabled = CopiedAccessories != null && chosen.Length != 0;
        B_Remove.Enabled = chosen.Any(z => accessories.Read(z).Length != 0);
    }

    private void B_Copy_Click(object? sender, EventArgs e) => CopyAccessories();

    private void B_Paste_Click(object? sender, EventArgs e) => PasteAccessories();

    private void B_Remove_Click(object? sender, EventArgs e) => RemoveAccessories();

    private void CopyAccessories()
    {
        if (SAV?.Accessories is not { } accessories || SelectedVillager < 0)
            return;
        SaveChanges();
        CopiedAccessories = accessories.Read(SelectedVillager);
        Status?.Invoke(CopiedAccessories.Length == 0
            ? Loc.F("{0} wears nothing, so an empty set was copied.", GetVillagerName(SelectedVillager))
            : Loc.F("Copied the accessories of {0} ({1}).", GetVillagerName(SelectedVillager), CopiedAccessories.Length));
        UpdateAccessoryButtons();
    }

    private void PasteAccessories()
    {
        if (SAV?.Accessories is not { } accessories)
            return;
        if (CopiedAccessories == null)
        {
            Status?.Invoke(Loc.T("Copy the accessories of a resident first."));
            return;
        }
        var targets = ChosenVillagers();
        if (targets.Length == 0)
            return;
        SaveChanges();
        var changed = 0;
        foreach (var resident in targets)
            changed += accessories.Paste(CopiedAccessories, resident);
        LoadVillager();
        Tiles_Villagers.Invalidate();
        Status?.Invoke(changed == 0 ? Loc.T("Nothing changed: the accessories were already like that.") : Loc.F("Accessories pasted: {0} place(s) changed in {1} resident(s).", changed, targets.Length));
    }

    private void RemoveAccessories()
    {
        if (SAV?.Accessories is not { } accessories)
            return;
        var targets = ChosenVillagers();
        if (targets.Length == 0)
            return;
        SaveChanges();
        var changed = 0;
        foreach (var resident in targets)
            changed += accessories.Clear(resident);
        LoadVillager();
        Tiles_Villagers.Invalidate();
        Status?.Invoke(changed == 0 ? Loc.T("Nothing changed: the chosen residents wear nothing.") : Loc.F("Accessories removed: {0} place(s) changed in {1} resident(s).", changed, targets.Length));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Only while the list of residents has the focus, so the boxes and fields keep their own Ctrl+C / Ctrl+V.
        if (SAV?.Accessories != null && (DGV_Villagers.Focused || Tiles_Villagers.Focused))
        {
            switch (keyData)
            {
                case Keys.Control | Keys.C: CopyAccessories(); return true;
                case Keys.Control | Keys.V: PasteAccessories(); return true;
                case Keys.Delete: RemoveAccessories(); return true;
                case Keys.Control | Keys.A: DGV_Villagers.SelectAll(); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void B_Set_Click(object sender, EventArgs e)
    {
        ValidateChildren();
        SaveChanges();
        LoadVillager();
    }
}
