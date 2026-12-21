using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The quest list (inside the Flags tab). EXPERIMENTAL: the places of the quest states were found by the Pokopia-Editor
/// project and have not been edited in the game yet, so a warning is always shown. Changes are undone with Ctrl+Z like the flags.
/// </summary>
public sealed class QuestEditor : UserControl
{
    private SaveFile? Save;
    private bool Loading;
    private readonly DataGridView Grid = new();
    private readonly TextBox Search = new();
    private readonly ComboBox StateFilter = new();
    private readonly CheckBox NamedOnly = new();
    private readonly ComboBox NewState = new();
    private readonly Button SetState = new();
    private readonly Button Complete = new();
    private readonly Button CompleteShown = new();
    private readonly Label Count = new();
    private readonly Label Warning = new();

    /// <summary>Raised after quests were changed, so the tabs that show flags and moves can read them again.</summary>
    public event EventHandler? Applied;

    private static readonly QuestState[] States = [QuestState.NotStarted, QuestState.Unlocked, QuestState.InProgress, QuestState.Done];

    private static string StateName(QuestState state) => state switch
    {
        QuestState.NotStarted => "Not started",
        QuestState.Unlocked => "Unlocked",
        QuestState.InProgress => "In progress",
        _ => "Done",
    };

    private static string KindName(QuestKind kind) => kind switch { QuestKind.MainStory => "Main story", QuestKind.Request => "Request", _ => "Step" };

    public QuestEditor()
    {
        SuspendLayout();
        Padding = new Padding(10);

        Warning.Dock = DockStyle.Top;
        Warning.Height = 44;
        Warning.Text = "Experimental: quests have not been tested in the game yet. Make a backup first. Ctrl+Z undoes a change.";
        Warning.ForeColor = Color.Firebrick;

        var filters = new Panel { Dock = DockStyle.Top, Height = 36 };
        var searchLabel = new Label { Text = "Search:", AutoSize = true, Location = new Point(0, 9) };
        Search.Location = new Point(64, 5);
        Search.Size = new Size(220, 23);
        Search.TextChanged += (_, _) => { if (!Loading) FillGrid(); };
        StateFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        StateFilter.Location = new Point(296, 5);
        StateFilter.Size = new Size(170, 23);
        StateFilter.SelectedIndexChanged += (_, _) => { if (!Loading) FillGrid(); };
        NamedOnly.Text = "Named quests only";
        NamedOnly.AutoSize = true;
        NamedOnly.Location = new Point(480, 8);
        NamedOnly.CheckedChanged += (_, _) => { if (!Loading) FillGrid(); };
        filters.Controls.AddRange([searchLabel, Search, StateFilter, NamedOnly]);

        Grid.Name = "DGV_Quests";
        Grid.Dock = DockStyle.Fill;
        Grid.AllowUserToAddRows = false;
        Grid.AllowUserToDeleteRows = false;
        Grid.AllowUserToResizeRows = false;
        Grid.ReadOnly = true;
        Grid.MultiSelect = true;
        Grid.RowHeadersVisible = false;
        Grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        Grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        Grid.BackgroundColor = SystemColors.Window;
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Width = 55, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", FillWeight = 100 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Area", FillWeight = 45 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", FillWeight = 30 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "State", FillWeight = 30 });
        Grid.SelectionChanged += (_, _) => UpdateButtons();

        Count.Dock = DockStyle.Bottom;
        Count.Height = 26;
        Count.TextAlign = ContentAlignment.MiddleLeft;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(0, 6, 0, 0), WrapContents = false };
        NewState.DropDownStyle = ComboBoxStyle.DropDownList;
        NewState.Size = new Size(150, 23);
        NewState.Margin = new Padding(0, 5, 8, 0);
        SetState.Name = "B_QuestSetState";
        SetState.Text = "Set the state";
        SetState.Size = new Size(140, 30);
        SetState.Click += (_, _) => Apply(s => Save!.Quests!.SetState(s, (QuestState)States[Math.Max(0, NewState.SelectedIndex)]), onlyShown: false, rewardsInfo: false);
        Complete.Name = "B_QuestComplete";
        Complete.Text = "Complete with rewards";
        Complete.Size = new Size(200, 30);
        Complete.Margin = new Padding(18, 0, 0, 0);
        Complete.Click += (_, _) => Apply(s => Save!.Quests!.Complete(s, true), onlyShown: false, rewardsInfo: true);
        CompleteShown.Name = "B_QuestCompleteShown";
        CompleteShown.Text = "Complete the ones shown";
        CompleteShown.Size = new Size(210, 30);
        CompleteShown.Click += (_, _) => Apply(s => Save!.Quests!.Complete(s, true), onlyShown: true, rewardsInfo: true);
        buttons.Controls.AddRange([NewState, SetState, Complete, CompleteShown]);

        Controls.Add(Grid);
        Controls.Add(filters);
        Controls.Add(Warning);
        Controls.Add(Count);
        Controls.Add(buttons);
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ResumeLayout(false);
        FillTexts();
    }

    private void FillTexts()
    {
        var filter = Math.Max(0, StateFilter.SelectedIndex);
        var state = Math.Max(0, NewState.SelectedIndex);
        var loading = Loading;
        Loading = true;
        StateFilter.Items.Clear();
        StateFilter.Items.Add(Loc.T("All states"));
        StateFilter.Items.AddRange(States.Select(z => (object)Loc.T(StateName(z))).ToArray());
        StateFilter.SelectedIndex = filter;
        NewState.Items.Clear();
        NewState.Items.AddRange(States.Select(z => (object)Loc.T(StateName(z))).ToArray());
        NewState.SelectedIndex = state;
        Loading = loading;
    }

    public void LoadSave(SaveFile save)
    {
        Save = save;
        Loading = true;
        Search.Text = string.Empty;
        StateFilter.SelectedIndex = 0;
        NamedOnly.Checked = true;
        Loading = false;
        FillGrid();
    }

    public void ReloadValues() => FillGrid();

    public void RefreshLanguage()
    {
        Loc.Apply(this);
        FillTexts();
        FillGrid();
    }

    private void FillGrid()
    {
        Loading = true;
        var selected = Grid.SelectedRows.Cast<DataGridViewRow>().Select(z => z.Tag).OfType<int>().ToHashSet();
        var first = Grid.FirstDisplayedScrollingRowIndex;
        Grid.Rows.Clear();
        var quests = Save?.Quests;
        Grid.Enabled = Search.Enabled = StateFilter.Enabled = NamedOnly.Enabled = quests != null;
        if (quests != null)
        {
            var query = Search.Text.Trim();
            var filter = StateFilter.SelectedIndex - 1; // -1: all
            foreach (var id in QuestInfo.GetIds())
            {
                if (!quests.IsKnownState(id))
                    continue;
                var state = quests.GetState(id);
                if (filter >= 0 && state != States[filter])
                    continue;
                if (NamedOnly.Checked && !QuestInfo.HasName(id))
                    continue;
                var english = QuestInfo.GetName(id);
                var name = english.Length != 0 ? Loc.T(english) : Loc.F("Quest {0}", id);
                var area = QuestInfo.GetAreaName(QuestInfo.GetArea(id));
                if (!TextSearch.Matches(query, name, id, english))
                    continue;
                var row = Grid.Rows[Grid.Rows.Add(id, name, Loc.T(area), Loc.T(KindName(QuestInfo.GetKind(id))), Loc.T(StateName(state)))];
                row.Tag = id;
                row.Selected = selected.Contains(id);
            }
            if (first >= 0 && first < Grid.Rows.Count)
                Grid.FirstDisplayedScrollingRowIndex = first;
        }
        Loading = false;
        UpdateButtons();
        UpdateCount();
    }

    private void UpdateCount()
    {
        var quests = Save?.Quests;
        Count.Text = quests == null ? Loc.T("Quests aren’t available for this save version.")
            : Loc.F("{0} shown. Done: {1}, in progress: {2}, not started: {3}.", Grid.Rows.Count, quests.Count(QuestState.Done), quests.Count(QuestState.InProgress), quests.Count(QuestState.NotStarted));
    }

    private void UpdateButtons()
    {
        var have = Save?.Quests != null;
        SetState.Enabled = Complete.Enabled = have && Grid.SelectedRows.Count > 0;
        CompleteShown.Enabled = have && Grid.Rows.Count > 0;
        NewState.Enabled = have;
    }

    private void Apply(Action<int> change, bool onlyShown, bool rewardsInfo)
    {
        if (Save?.Quests == null)
            return;
        var rows = onlyShown ? Grid.Rows.Cast<DataGridViewRow>() : Grid.SelectedRows.Cast<DataGridViewRow>();
        var ids = rows.Select(z => z.Tag).OfType<int>().ToArray();
        if (ids.Length == 0)
            return;
        var text = Loc.F(rewardsInfo ? "Complete {0} quests? What they give (story flags, moves and recipes) is applied too. This is experimental." : "Change the state of {0} quests? This only changes the number: nothing the quest gives is applied. This is experimental.", ids.Length);
        if (MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        foreach (var id in ids)
            change(id);
        FillGrid();
        Applied?.Invoke(this, EventArgs.Empty);
    }
}
