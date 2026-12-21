using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public partial class AbilityEditor : UserControl
{
    private PlayerAbilities? SAV;
    private bool Loading;
    private int SelectedSlot = -1;
    private SkillWheel? Wheel;
    private AbilityTiles? Tiles;
    private AbilityInfo? CurrentEntry => Tiles?.SelectedEntry;
    private Point DragOrigin = Point.Empty;
    public bool Reactions { get; set; }
    private AbilityInfo[] Entries => Reactions ? GameInfo.Strings.ReactionDataSource : GameInfo.Strings.SkillDataSource;
    private int WheelCount => Reactions ? PlayerAbilities.ReactionWheelCount : PlayerAbilities.SkillWheelCount;
    private byte GetSlot(int slot) => Reactions ? SAV!.GetReactionSlot(slot) : SAV!.GetSkillSlot(slot);
    private bool IsLearned(int index) => Reactions ? SAV!.Reactions[index].Learned : SAV!.IsSkillLearned(index);
    public bool HasChanges => SAV != null && SelectedSlot >= 0 && CB_WheelAbility.SelectedItem is AbilityInfo entry && entry.Value != GetSlot(SelectedSlot);

    public AbilityEditor() => InitializeComponent();

    public void LoadSave(SaveFile save)
    {
        SAV = save.Abilities;
        SelectedSlot = -1;
        BuildTiles();
        if (!Reactions && Wheel == null)
            BuildWheel();
        UpdateTitles();
        Tiles!.Enabled = GB_Wheel.Enabled = SAV != null;
        LoadAbilities();
        LoadWheel();
    }

    /// <summary>Shows again what is in the save, without applying what is typed. Used after an undo.</summary>
    public void ReloadValues()
    {
        if (SAV == null)
            return;
        LoadAbilities();
        LoadWheel();
    }

    /// <summary>The move wheel is drawn as a real wheel (like in the game). The list of eight places stays hidden and keeps the data.</summary>
    private void BuildWheel()
    {
        var hint = new Label
        {
            Name = "L_WheelHint",
            Text = "Click a place to select it. Drag it onto another place to swap them, or drag a move from the tiles onto the wheel.",
            AutoSize = true,
            MaximumSize = new Size(LB_Wheel.Width, 0),
            Location = new Point(LB_Wheel.Left, LB_Wheel.Top),
            ForeColor = SystemColors.GrayText,
        };
        Wheel = new SkillWheel
        {
            Name = "Wheel_Skills",
            Location = new Point(LB_Wheel.Left, LB_Wheel.Top + 60),
            Size = new Size(LB_Wheel.Width, Math.Max(120, LB_Wheel.Height - 60)),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        LB_Wheel.Visible = false;
        // The wheel goes in front and is placed under the hint, whatever height the hint needs (its text can take 2 to 4 lines).
        GB_Wheel.Controls.Add(Wheel);
        GB_Wheel.Controls.Add(hint);
        void PlaceWheel()
        {
            var width = Math.Max(120, LB_Wheel.Width);
            hint.MaximumSize = new Size(width, 0);
            hint.Location = new Point(LB_Wheel.Left, LB_Wheel.Top);
            var height = hint.GetPreferredSize(new Size(width, 0)).Height;
            hint.Size = new Size(width, height);
            Wheel.Location = new Point(LB_Wheel.Left, hint.Bottom + 8);
            Wheel.Size = new Size(width, Math.Max(120, LB_Wheel.Bottom - hint.Bottom - 8));
        }
        LB_Wheel.SizeChanged += (_, _) => PlaceWheel();
        GB_Wheel.FontChanged += (_, _) => PlaceWheel();
        PlaceWheel();
        Wheel.SelectionChanged += (_, _) =>
        {
            if (!Loading && LB_Wheel.SelectedIndex != Wheel.Selected)
                LB_Wheel.SelectedIndex = Wheel.Selected;
        };
        Wheel.SlotsSwapped += (from, to) =>
        {
            if (SAV == null)
                return;
            SaveChanges();
            SAV.SwapSkillSlots(from, to);
            SelectedSlot = to;
            LoadWheel();
        };
        Wheel.MoveDropped += (slot, move) =>
        {
            if (SAV == null)
                return;
            SaveChanges();
            try
            {
                SAV.SetSkillSlot(slot, (byte)move);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, Loc.Msg(ex.Message), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            SelectedSlot = slot;
            LoadWheel();
        };
        // Drag a learned move from the tiles onto the wheel.
        Tiles!.TileDragged += info =>
        {
            if (SAV != null && IsLearned(info.Value) && Skill.CanUseWheel(info.Value))
                Tiles.DoDragDrop(new SkillWheel.MoveDrag(info.Value), DragDropEffects.Copy);
        };
        Loc.Apply(hint);
    }

    /// <summary>The moves are shown as big square tiles (the old list stays hidden and is not used).</summary>
    private void BuildTiles()
    {
        if (Tiles != null)
            return;
        Tiles = new AbilityTiles { Name = "Tiles_Abilities", Dock = DockStyle.Fill };
        Tiles.SelectionChanged += (_, _) => UpdateSelection();
        var parent = DGV_Abilities.Parent!;
        DGV_Abilities.Visible = false;
        parent.Controls.Add(Tiles);
        parent.Controls.SetChildIndex(Tiles, 0);
    }

    private void UpdateTitles()
    {
        GB_Wheel.Text = Loc.T(Reactions ? "Reaction wheel order" : "Skill wheel order");
    }

    public void RefreshLanguage()
    {
        UpdateTitles();
        SaveChanges();
        LoadAbilities();
        LoadWheel();
    }

    private void LoadAbilities()
    {
        BuildTiles();
        Loading = true;
        var tiles = SAV == null ? [] : Entries.OrderBy(z => z.Text).Select(entry => new AbilityTiles.Tile(entry,
            Reactions ? AbilitySprite.GetReactionSprite(entry.Value) : AbilitySprite.GetSkillSprite(entry.Value),
            IsLearned(entry.Value))).ToList();
        Tiles!.SetItems(tiles);
        Loading = false;
        UpdateSelection();
    }

    public void RefreshValues()
    {
        if (SAV != null)
            Tiles?.SetLearned(entry => IsLearned(entry.Value));
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        if (Loading)
            return;
        B_Learn.Enabled = SAV != null && CurrentEntry is AbilityInfo entry && !IsLearned(entry.Value);
        B_LearnAll.Enabled = SAV != null && Entries.Any(z => !IsLearned(z.Value));
        var selected = (CurrentEntry)?.Value ?? 0;
        B_UnlockDive.Visible = !Reactions && SAV != null && selected == 10;
        B_UnlockDive.Enabled = SAV != null && SAV.IsSkillLearned(10) && !SAV.DiveUnlocked;
        B_UnlockDive.Text = Loc.T(SAV?.DiveUnlocked == true ? "Dive unlocked" : "Unlock Dive");
        var hasFoodBoost = !Reactions && SAV != null && PlayerAbilities.HasFoodBoost(selected);
        var foodUnlocked = SAV?.IsFoodBoostUnlocked(selected) == true;
        B_UnlockFood.Visible = hasFoodBoost;
        B_UnlockFood.Enabled = hasFoodBoost && SAV!.CanUnlockFoodBoost(selected) && !foodUnlocked;
        B_UnlockFood.Text = Loc.T(foodUnlocked ? "Food boost unlocked" : "Unlock food boost");
        B_UnlockAbsorption.Visible = !Reactions && SAV != null && CurrentEntry is AbilityInfo { Value: 3 };
        B_UnlockAbsorption.Enabled = SAV != null && SAV.Skills[3].Learned && !SAV.LiquidAbsorptionUnlocked;
        B_UnlockAbsorption.Text = Loc.T(SAV?.LiquidAbsorptionUnlocked == true ? "Absorption unlocked" : "Unlock absorption");
        L_Count.Text = SAV == null ? Loc.T("Skills and reactions aren’t available for this save version.")
            : Loc.F(Reactions ? "{0} of {1} reactions learned" : "{0} of {1} moves learned", Entries.Count(z => IsLearned(z.Value)), Entries.Length);
    }

    private string GetName(byte index) => index == 0 ? "(Empty)" : Entries.FirstOrDefault(z => z.Value == index)?.Text ?? Loc.F(Reactions ? "Saved reaction {0}" : "Saved move {0}", index);

    private void LoadWheel()
    {
        Loading = true;
        var selected = Math.Max(0, SelectedSlot);
        var slots = SAV == null ? [] : Enumerable.Range(0, WheelCount)
            .Select(i => new AbilityInfo((byte)i, $"{i + 1}: {GetName(GetSlot(i))}")).ToArray();
        LB_Wheel.DataSource = slots;
        LB_Wheel.DisplayMember = nameof(AbilityInfo.Text);
        LB_Wheel.ValueMember = nameof(AbilityInfo.Value);
        LB_Wheel.SelectedIndex = slots.Length == 0 ? -1 : Math.Min(selected, slots.Length - 1);
        SelectedSlot = LB_Wheel.SelectedIndex;
        if (Wheel != null)
        {
            Wheel.SetSlots(
                [.. Enumerable.Range(0, SkillWheel.Slots).Select(i => SAV == null || GetSlot(i) == 0 ? string.Empty : GetName(GetSlot(i)))],
                [.. Enumerable.Range(0, SkillWheel.Slots).Select(i => SAV == null || GetSlot(i) == 0 ? null : AbilitySprite.GetSkillSprite(GetSlot(i)))]);
            Wheel.Selected = Math.Max(0, SelectedSlot);
            Wheel.Enabled = SAV != null;
        }
        Loading = false;
        LoadSlot();
    }

    private void LoadSlot()
    {
        Loading = true;
        if (SAV == null || SelectedSlot < 0)
            CB_WheelAbility.DataSource = null;
        else
        {
            var id = GetSlot(SelectedSlot);
            var choices = Entries.Where(z => IsLearned(z.Value) && (Reactions || Skill.CanUseWheel(z.Value))).OrderBy(z => z.Text).ToList();
            choices.Insert(0, new AbilityInfo(0, "(Empty)"));
            if (choices.All(z => z.Value != id))
                choices.Add(new AbilityInfo(id, GetName(id)));
            CB_WheelAbility.DataSource = choices;
            CB_WheelAbility.DisplayMember = nameof(AbilityInfo.Text);
            CB_WheelAbility.ValueMember = nameof(AbilityInfo.Value);
            CB_WheelAbility.SelectedValue = id;
        }
        Loading = false;
        B_Set.Enabled = HasChanges;
    }

    public void SaveChanges()
    {
        if (Loading || !HasChanges || CB_WheelAbility.SelectedItem is not AbilityInfo entry)
            return;
        if (Reactions)
            SAV!.SetReactionSlot(SelectedSlot, entry.Value);
        else
            SAV!.SetSkillSlot(SelectedSlot, entry.Value);
    }

    private void Learn(int index)
    {
        if (Reactions)
            SAV!.LearnReaction(index);
        else
            SAV!.LearnSkill(index);
    }

    private void B_Learn_Click(object sender, EventArgs e)
    {
        if (SAV == null || CurrentEntry is not AbilityInfo entry)
            return;
        SaveChanges();
        Learn(entry.Value);
        LoadAbilities();
        LoadWheel();
    }

    private void B_LearnAll_Click(object sender, EventArgs e)
    {
        if (SAV == null)
            return;
        SaveChanges();
        foreach (var entry in Entries)
            Learn(entry.Value);
        LoadAbilities();
        LoadWheel();
    }

    private void B_UnlockFood_Click(object sender, EventArgs e)
    {
        if (Reactions || SAV == null || CurrentEntry is not AbilityInfo entry || !SAV.CanUnlockFoodBoost(entry.Value))
            return;
        SaveChanges();
        SAV.UnlockFoodBoost(entry.Value);
        LoadWheel();
        UpdateSelection();
    }

    private void B_UnlockDive_Click(object sender, EventArgs e)
    {
        if (Reactions || SAV == null || !SAV.IsSkillLearned(10) || CurrentEntry is not AbilityInfo { Value: 10 })
            return;
        SaveChanges();
        SAV.UnlockDive();
        LoadWheel();
        UpdateSelection();
    }

    private void B_UnlockAbsorption_Click(object sender, EventArgs e)
    {
        if (Reactions || SAV == null || !SAV.Skills[3].Learned || CurrentEntry is not AbilityInfo { Value: 3 })
            return;
        SaveChanges();
        SAV.UnlockLiquidAbsorption();
        LoadWheel();
        UpdateSelection();
    }

    private void LB_Wheel_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (Loading)
            return;
        SaveChanges();
        SelectedSlot = LB_Wheel.SelectedIndex;
        // Refresh both labels after a swap, keeping the newly selected slot.
        LoadWheel();
    }

    private void B_Set_Click(object sender, EventArgs e)
    {
        SaveChanges();
        LoadWheel();
    }

    private void CB_WheelAbility_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (!Loading)
            B_Set.Enabled = HasChanges;
    }

}
