using System;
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

    public VillagerEditor() => InitializeComponent();

    public bool HasChanges
    {
        get
        {
            if (SAV == null || SelectedVillager < 0)
                return false;
            var villager = SAV.Villagers[SelectedVillager];
            return NUD_Friendship.Value != villager.Friendship || CHK_NameConversation.Checked != villager.NameConversationFinished;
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
        LB_Villagers.DataSource = entries;
        LB_Villagers.DisplayMember = nameof(VillagerInfo.Display);
        LB_Villagers.ValueMember = nameof(VillagerInfo.Value);
        LB_Villagers.SelectedIndex = Array.FindIndex(entries, z => z.Value == selected);
        if (LB_Villagers.SelectedIndex < 0 && entries.Length != 0)
            LB_Villagers.SelectedIndex = 0;
        SelectedVillager = (LB_Villagers.SelectedItem as VillagerInfo)?.Value ?? -1;
        L_Count.Text = SAV.Villagers.Length == 0
            ? Loc.T("Villager editing is not available for this save version.")
            : Loc.F("{0} of {1} villagers", entries.Length, SAV.Villagers.Count(z => !z.IsEmpty));
        Loading = false;
        LoadVillager();
    }

    private void LoadVillager()
    {
        GB_Details.Enabled = SelectedVillager >= 0;
        if (SAV == null || SelectedVillager < 0)
        {
            GB_Details.Text = Loc.T("Villager");
            PB_Villager.Image = null;
            L_Home.Text = L_Gifts.Text = L_Index.Text = string.Empty;
            Loading = true;
            NUD_Friendship.Value = 0;
            CHK_NameConversation.Checked = false;
            Loading = false;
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
        var home = villager.Home;
        L_Home.Text = home.Type == 0 ? Loc.T("No home assigned.") : Loc.F("{0}\r\nHome ID: {1}\r\nLast home block: {2}, {3}, {4}", GetAreaName(home.StageId), home.UniqueId, home.BlockX, home.BlockY, home.BlockZ);
        Loading = false;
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
    }

    private void LB_Villagers_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (Loading)
            return;
        SaveChanges();
        SelectedVillager = (LB_Villagers.SelectedItem as VillagerInfo)?.Value ?? -1;
        LoadVillager();
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (Loading)
            return;
        SaveChanges();
        LoadVillagers();
    }

    private void LB_Villagers_DrawItem(object sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0 || LB_Villagers.Items[e.Index] is not VillagerInfo villager)
            return;
        var size = e.Bounds.Height - 4;
        var image = VillagerSprite.GetVillagerSprite(villager.Value);
        if (image != null)
            e.Graphics.DrawImage(image, new Rectangle(e.Bounds.Left + 2, e.Bounds.Top + 2, size, size));
        var bounds = new Rectangle(e.Bounds.Left + size + 6, e.Bounds.Top, e.Bounds.Width - size - 6, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, villager.Text, e.Font ?? LB_Villagers.Font, bounds, e.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }

    private void B_Set_Click(object sender, EventArgs e)
    {
        ValidateChildren();
        SaveChanges();
        LoadVillager();
    }
}
