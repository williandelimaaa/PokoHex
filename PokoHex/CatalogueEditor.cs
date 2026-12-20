using System;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public partial class CatalogueEditor : UserControl
{
    private Catalogue? SAV;
    private bool Loading;
    private readonly int[] Selection = [-1, -1, -1, -1];
    private CatalogueType View => (CatalogueType)CB_View.SelectedIndex;
    private int SelectedEntry => Selection[(int)View];
    private ItemInfo[] Entries = [];
    private ToolTip Tips = null!;
    /// <summary>The states the list is limited to (null: all of them). Matches the entry chosen in the State box.</summary>
    private int[]? StateFilter;
    private int[][] StateChoices = [];

    public bool CanUndo => SAV?.CanUndo == true;
    public bool CanRedo => SAV?.CanRedo == true;
    public void UndoEdit() => Apply(z => z.UndoEdit());
    public void RedoEdit() => Apply(z => z.RedoEdit());

    public CatalogueEditor()
    {
        InitializeComponent();
        CB_View.SelectedIndex = 0;
    }

    public void LoadSave(SaveFile save)
    {
        SAV = save.Catalogue;
        Array.Fill(Selection, -1);
        Loading = true;
        TB_Search.Text = string.Empty;
        CB_View.Enabled = TB_Search.Enabled = DGV_Entries.Enabled = SAV != null;
        Loading = false;
        RefreshLanguage();
    }

    public void RefreshLanguage()
    {
        Entries = CatalogueInfo.GetEntries(View);
        BindStates();
        LoadEntries();
    }

    /// <summary>Fills the State box with the states this catalogue has (a recipe is only learned or not, a Pokémon can also be only seen).</summary>
    private void BindStates()
    {
        var loading = Loading;
        Loading = true;
        var states = View is CatalogueType.Pokedex or CatalogueType.Habitats ? new[] { 0, 1, 2 } : new[] { 0, 2 };
        StateChoices = [[], .. states.Select(z => new[] { z })];
        CB_State.Items.Clear();
        CB_State.Items.Add(Loc.T("All states"));
        foreach (var state in states)
            CB_State.Items.Add(Loc.T(CatalogueInfo.GetStatus(View, state)));
        CB_State.SelectedIndex = 0;
        StateFilter = null;
        Loading = loading;
    }

    private void CB_State_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (Loading || CB_State.SelectedIndex < 0)
            return;
        StateFilter = CB_State.SelectedIndex == 0 ? null : StateChoices[CB_State.SelectedIndex];
        LoadEntries();
    }

    /// <summary>The entries that are selected in the list (the one with the cursor when none is).</summary>
    private int[] SelectedIds()
    {
        var ids = DGV_Entries.SelectedRows.Cast<DataGridViewRow>().Select(z => (int)z.Tag!).Distinct().ToArray();
        return ids.Length != 0 ? ids : SelectedEntry > 0 ? [SelectedEntry] : [];
    }

    /// <summary>Called when the program's own language changes.</summary>
    public void RefreshUiLanguage()
    {
        var wasLoading = Loading;
        Loading = true;
        var index = CB_View.SelectedIndex;
        CB_View.Items.Clear();
        CB_View.Items.AddRange([Loc.T("Pokédex"), Loc.T("Habitats"), Loc.T("Crafting"), Loc.T("Cooking")]);
        CB_View.SelectedIndex = Math.Max(0, index);
        Loading = wasLoading;
        var state = CB_State.SelectedIndex;
        BindStates();
        if (state > 0 && state < CB_State.Items.Count)
        {
            Loading = true;
            CB_State.SelectedIndex = state;
            StateFilter = StateChoices[state];
            Loading = wasLoading;
            LoadEntries();
        }
        Tips.SetToolTip(B_All, Loc.T("Applies to the whole selected catalogue."));
        RefreshValues();
        LoadEntry();
    }

    public void RefreshValues()
    {
        if (SAV == null)
            return;
        foreach (DataGridViewRow row in DGV_Entries.Rows)
            row.Cells[3].Value = Loc.T(CatalogueInfo.GetStatus(View, SAV.GetState(View, (int)row.Tag!)));
        LoadEntry();
    }

    private void LoadEntries()
    {
        Loading = true;
        DGV_Entries.Rows.Clear();
        if (SAV != null)
        {
            var search = TB_Search.Text.Trim();
            foreach (var entry in Entries)
            {
                if (!TextSearch.Matches(search, entry.Text, entry.Value))
                    continue;
                if (StateFilter != null && !StateFilter.Contains(SAV.GetState(View, entry.Value)))
                    continue;
                var row = DGV_Entries.Rows[DGV_Entries.Rows.Add(CatalogueSprite.GetSprite(View, entry.Value)!, entry.Value, entry.Text, Loc.T(CatalogueInfo.GetStatus(View, SAV.GetState(View, entry.Value))))];
                row.Tag = (int)entry.Value;
            }
        }
        var selected = DGV_Entries.Rows.Cast<DataGridViewRow>().FirstOrDefault(z => (int)z.Tag! == SelectedEntry) ?? DGV_Entries.Rows.Cast<DataGridViewRow>().FirstOrDefault();
        if (selected != null)
            DGV_Entries.CurrentCell = selected.Cells[2];
        Selection[(int)View] = selected?.Tag is int index ? index : -1;
        Loading = false;
        LoadEntry();
    }

    private void LoadEntry()
    {
        var valid = SAV != null && SelectedEntry > 0;
        GB_Entry.Text = Loc.T(CatalogueInfo.GetTitle(View));
        L_Name.Text = valid ? CatalogueInfo.GetName(View, SelectedEntry) : string.Empty;
        L_State.Text = valid ? Loc.T(CatalogueInfo.GetStatus(View, SAV!.GetState(View, SelectedEntry))) : string.Empty;
        PB_Entry.Image = valid ? CatalogueSprite.GetSprite(View, SelectedEntry) : null;
        B_Unlock.Text = Loc.T(CatalogueInfo.GetAction(View));
        B_All.Text = Loc.T(CatalogueInfo.GetAction(View, true));
        B_Partial.Visible = View is CatalogueType.Pokedex or CatalogueType.Habitats;
        Detail.SetColumnSpan(B_Unlock, B_Partial.Visible ? 1 : 2);
        B_Partial.Text = Loc.T(View == CatalogueType.Pokedex ? "Mark seen" : "Discover");
        var chosen = SAV == null ? Array.Empty<int>() : SelectedIds();
        var many = chosen.Length > 1 ? " (" + chosen.Length + ")" : string.Empty;
        B_Unlock.Text = Loc.T(CatalogueInfo.GetAction(View)) + many;
        B_Partial.Text = Loc.T(View == CatalogueType.Pokedex ? "Mark seen" : "Discover") + many;
        B_Unlock.Enabled = SAV != null && chosen.Any(z => SAV.CanUnlock(View, z));
        B_Partial.Enabled = SAV != null && chosen.Any(z => SAV.CanUnlock(View, z, true));
        B_All.Enabled = SAV != null && Entries.Any(z => SAV.CanUnlock(View, z.Value));
        B_Undo.Enabled = SAV?.CanUndo == true;
        B_Redo.Enabled = SAV?.CanRedo == true;
        var done = SAV == null ? 0 : Entries.Count(z => SAV.GetState(View, z.Value) == 2);
        var percent = Entries.Length == 0 ? 0 : done * 100 / Entries.Length;
        PB_Progress.Value = percent;
        L_Progress.Text = SAV == null ? string.Empty : Loc.F("{0}/{1} complete ({2}%)", done, Entries.Length, percent);
        L_Count.Text = SAV == null ? Loc.T("Catalogue isn’t available for this save version.") : Loc.F("{0} of {1} entries · {2} complete", DGV_Entries.Rows.Count, Entries.Length, done);
    }

    private void DGV_Entries_SelectionChanged(object? sender, EventArgs e)
    {
        if (!Loading && SAV != null)
            LoadEntry();
    }

    private void DGV_Entries_CurrentCellChanged(object sender, EventArgs e)
    {
        if (Loading)
            return;
        Selection[(int)View] = DGV_Entries.CurrentRow?.Tag is int index ? index : -1;
        LoadEntry();
    }

    private void CB_View_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (Loading)
            return;
        Loading = true;
        TB_Search.Text = string.Empty;
        Loading = false;
        RefreshLanguage();
    }

    private void TB_Search_TextChanged(object sender, EventArgs e)
    {
        if (!Loading)
            LoadEntries();
    }

    private void Apply(Action<Catalogue> change)
    {
        if (SAV == null)
            return;
        try
        {
            change(SAV);
            if (StateFilter != null)
                LoadEntries();
            else
                RefreshValues();
        }
        catch (ArgumentException ex) { MessageBox.Show(this, Loc.Msg(ex.Message), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void B_Unlock_Click(object sender, EventArgs e) => Apply(z => z.UnlockMany(View, SelectedIds()));
    private void B_Partial_Click(object sender, EventArgs e) => Apply(z => z.UnlockMany(View, SelectedIds(), true));
    private void B_All_Click(object sender, EventArgs e) => Apply(z => z.UnlockAll(View));
    private void B_Undo_Click(object sender, EventArgs e) => UndoEdit();
    private void B_Redo_Click(object sender, EventArgs e) => RedoEdit();
}
