using System;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

public partial class FlagEditor : UserControl
{
    private FunctionFlags? SAV;
    private bool Loading;
    private int SelectedFlag = -1;
    private bool LoadedValue;
    /// <summary>The flags as they were when the save was opened, to show (and filter) what was changed.</summary>
    private bool[] Original = [];
    private static readonly System.Drawing.Color ChangedColor = System.Drawing.Color.FromArgb(255, 241, 190);
    public bool HasChanges => SAV != null && SelectedFlag > 0 && CHK_Enabled.Checked != LoadedValue;

    public FlagEditor() => InitializeComponent();

    public void LoadSave(SaveFile save)
    {
        Loading = true;
        SAV = save.Flags;
        SelectedFlag = -1;
        TB_Search.Text = string.Empty;
        CHK_Known.Checked = false;
        CHK_Changed.Checked = false;
        Original = SAV == null ? [] : [.. Enumerable.Range(0, FunctionFlags.Count).Select(i => i > 0 && SAV.GetFlag(i))];
        TB_Search.Enabled = CHK_Known.Enabled = CHK_Changed.Enabled = DGV_Flags.Enabled = B_EnableShown.Enabled = B_DisableShown.Enabled = SAV != null;
        Loading = false;
        LoadFlags();
    }

    private bool IsChanged(int index) => SAV != null && (uint)index < (uint)Original.Length && SAV.GetFlag(index) != Original[index];

    /// <summary>Flags that are not as they were when the save was opened have a yellow row.</summary>
    private void StyleRow(DataGridViewRow row, int index) => row.DefaultCellStyle.BackColor = IsChanged(index) ? ChangedColor : System.Drawing.Color.Empty;

    /// <summary>Shows again what is in the save, without applying what is typed. Used after an undo.</summary>
    public void ReloadValues()
    {
        if (SAV == null)
            return;
        Loading = true;
        foreach (DataGridViewRow row in DGV_Flags.Rows)
        {
            row.Cells[2].Value = SAV.GetFlag((int)row.Tag!);
            StyleRow(row, (int)row.Tag!);
        }
        Loading = false;
        LoadFlag();
    }

    private void SetShown(bool value)
    {
        if (SAV == null)
            return;
        SaveChanges();
        var rows = DGV_Flags.Rows.Cast<DataGridViewRow>().Where(z => SAV.GetFlag((int)z.Tag!) != value).ToArray();
        if (rows.Length == 0)
            return;
        var text = value ? Loc.F("Enable the {0} flags shown that are off? Flags may affect gameplay progression.", rows.Length)
            : Loc.F("Disable the {0} flags shown that are on? Flags may affect gameplay progression.", rows.Length);
        if (MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        foreach (var row in rows)
            SAV.SetFlag((int)row.Tag!, value);
        ReloadValues();
    }

    private void B_EnableShown_Click(object? sender, EventArgs e) => SetShown(true);
    private void B_DisableShown_Click(object? sender, EventArgs e) => SetShown(false);

    public void RefreshLanguage()
    {
        SaveChanges();
        LoadFlags();
    }

    public void RefreshValues()
    {
        SaveChanges();
        Loading = true;
        foreach (DataGridViewRow row in DGV_Flags.Rows)
        {
            row.Cells[2].Value = SAV!.GetFlag((int)row.Tag!);
            StyleRow(row, (int)row.Tag!);
        }
        Loading = false;
        LoadFlag();
    }

    private void LoadFlags()
    {
        Loading = true;
        DGV_Flags.Rows.Clear();
        if (SAV != null)
        {
            var search = TB_Search.Text.Trim();
            for (int i = 1; i < FunctionFlags.Count; i++)
            {
                if (CHK_Known.Checked && !FunctionFlagInfo.IsKnown(i))
                    continue;
                if (CHK_Changed.Checked && !IsChanged(i))
                    continue;
                var english = FunctionFlagInfo.GetName(i);
                var name = Loc.T(english);
                if (!TextSearch.Matches(search, name, i, english))
                    continue;
                var group = FlagKnowledge.Get(i)?.Group;
                var row = DGV_Flags.Rows[DGV_Flags.Rows.Add(i, name, SAV.GetFlag(i), group == null ? string.Empty : Loc.T(group))];
                row.Tag = i;
                StyleRow(row, i);
                if (i == SelectedFlag)
                    DGV_Flags.CurrentCell = row.Cells[1];
            }
        }
        SelectedFlag = DGV_Flags.CurrentRow?.Tag is int index ? index : -1;
        L_Count.Text = SAV == null ? Loc.T("Flags aren’t available for this save version.") : Loc.F("{0} of {1} flags", DGV_Flags.Rows.Count, FunctionFlags.Count - 1);
        Loading = false;
        LoadFlag();
    }

    /// <summary>The group of a flag and how sure we are about what it does.</summary>
    private static string Describe(int index)
    {
        var detail = FlagKnowledge.Get(index);
        if (detail == null)
            return Loc.T("No name known yet for this flag.");
        var (title, text) = detail.Certainty switch
        {
            FlagCertainty.Tested => ("Tested in game", "Behaviour has been checked in the game."),
            FlagCertainty.GameData => ("From game data", "Read from the game's own code and data; not tested in game."),
            _ => ("Best guess", "Most likely meaning from the game's code and data; unconfirmed."),
        };
        return Loc.F("Group: {0}", Loc.T(detail.Group)) + "\r\n" + Loc.F("How sure: {0}", Loc.T(title)) + "\r\n\r\n" + Loc.T(text);
    }

    private void LoadFlag()
    {
        Loading = true;
        GB_Flag.Enabled = SAV != null && SelectedFlag > 0;
        L_Name.Text = SelectedFlag > 0 ? Loc.T(FunctionFlagInfo.GetName(SelectedFlag)) : "Flag";
        L_Detail.Text = SelectedFlag > 0 ? Describe(SelectedFlag) : string.Empty;
        LoadedValue = SAV != null && SelectedFlag > 0 && SAV.GetFlag(SelectedFlag);
        CHK_Enabled.Checked = LoadedValue;
        B_Set.Enabled = false;
        Loading = false;
    }

    public void SaveChanges()
    {
        if (Loading || !HasChanges)
            return;
        SAV!.SetFlag(SelectedFlag, CHK_Enabled.Checked);
        LoadedValue = CHK_Enabled.Checked;
        UpdateRow(SelectedFlag, LoadedValue);
        B_Set.Enabled = false;
    }

    private void UpdateRow(int index, bool value)
    {
        var row = DGV_Flags.Rows.Cast<DataGridViewRow>().FirstOrDefault(z => (int)z.Tag! == index);
        if (row == null)
            return;
        var loading = Loading;
        Loading = true;
        row.Cells[2].Value = value;
        StyleRow(row, index);
        Loading = loading;
    }

    private void DGV_Flags_CurrentCellDirtyStateChanged(object sender, EventArgs e)
    {
        if (!Loading && DGV_Flags.IsCurrentCellDirty && DGV_Flags.CurrentCell is DataGridViewCheckBoxCell)
            DGV_Flags.CommitEdit(DataGridViewDataErrorContexts.Commit);
    }

    private void DGV_Flags_CellValueChanged(object sender, DataGridViewCellEventArgs e)
    {
        if (Loading || SAV == null || e.ColumnIndex != 2 || e.RowIndex < 0 || e.RowIndex >= DGV_Flags.Rows.Count)
            return;
        var row = DGV_Flags.Rows[e.RowIndex];
        if (row.Tag is not int index || index is < 1 or >= FunctionFlags.Count || row.Cells[2].Value is not bool value)
            return;
        SaveChanges();
        SAV.SetFlag(index, value);
        UpdateRow(index, value);
        if (SelectedFlag == index)
            LoadFlag();
    }

    private void DGV_Flags_CurrentCellChanged(object sender, EventArgs e)
    {
        if (Loading)
            return;
        SaveChanges();
        SelectedFlag = DGV_Flags.CurrentRow?.Tag is int index ? index : -1;
        LoadFlag();
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (Loading)
            return;
        SaveChanges();
        LoadFlags();
    }

    private void CHK_Enabled_CheckedChanged(object sender, EventArgs e)
    {
        if (!Loading)
        {
            B_Set.Enabled = HasChanges;
            UpdateRow(SelectedFlag, CHK_Enabled.Checked);
        }
    }

    private void B_Set_Click(object sender, EventArgs e) => SaveChanges();
}
