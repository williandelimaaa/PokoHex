using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PokoHex;

partial class CatalogueEditor
{
    private IContainer components = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new Container();
        var split = new SplitContainer();
        SplitGuard.Attach(split);
        var filters = new Panel();
        var view = new Label();
        var search = new Label();
        var stateLabel = new Label();
        Tips = new ToolTip(components);
        CB_View = new ComboBox();
        TB_Search = new TextBox();
        CB_State = new ComboBox();
        PB_Progress = new ProgressBar();
        L_Progress = new Label();
        DGV_Entries = new DataGridView();
        L_Count = new Label();
        GB_Entry = new GroupBox();
        PB_Entry = new LimitedPictureBox();
        L_Name = new Label();
        L_State = new Label();
        B_Unlock = new Button();
        B_Partial = new Button();
        B_All = new Button();
        B_PartialAll = new Button();
        B_Shown = new Button();
        B_Undo = new Button();
        B_Redo = new Button();
        SuspendLayout();
        split.Dock = DockStyle.Fill;
        split.Size = new Size(920, 580);
        split.SplitterDistance = 600;
        split.Panel1MinSize = 260;
        split.Panel2MinSize = 300;
        split.FixedPanel = FixedPanel.Panel2;
        split.Panel2.AutoScroll = true;
        filters.Dock = DockStyle.Top;
        filters.Size = new Size(600, 134);
        view.Text = "View:";
        view.AutoSize = true;
        view.Location = new Point(0, 8);
        CB_View.Name = "CB_View";
        CB_View.Location = new Point(60, 4);
        CB_View.Size = new Size(200, 23);
        CB_View.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_View.Items.AddRange(["Pokédex", "Habitats", "Crafting", "Cooking"]);
        CB_View.SelectedIndexChanged += CB_View_SelectedIndexChanged;
        stateLabel.Text = "State:";
        stateLabel.AutoSize = true;
        stateLabel.Location = new Point(272, 8);
        CB_State.Name = "CB_State";
        CB_State.Location = new Point(326, 4);
        CB_State.Size = new Size(264, 23);
        CB_State.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        CB_State.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_State.SelectedIndexChanged += CB_State_SelectedIndexChanged;
        PB_Progress.Name = "PB_Progress";
        PB_Progress.Location = new Point(60, 72);
        PB_Progress.Size = new Size(380, 16);
        PB_Progress.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        PB_Progress.Maximum = 100;
        L_Progress.Name = "L_Progress";
        L_Progress.Location = new Point(448, 70);
        L_Progress.Size = new Size(142, 20);
        L_Progress.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        search.Text = "Search:";
        search.AutoSize = true;
        search.Location = new Point(0, 42);
        TB_Search.Name = "TB_Search";
        TB_Search.Location = new Point(60, 38);
        TB_Search.Size = new Size(530, 23);
        TB_Search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        TB_Search.TextChanged += TB_Search_TextChanged;
        var viewSwitch = new ViewSwitch { Location = new Point(60, 98), ShowCaption = false };
        filters.Controls.AddRange([view, CB_View, stateLabel, CB_State, search, TB_Search, PB_Progress, L_Progress, viewSwitch]);
        DGV_Entries.Name = "DGV_Entries";
        DGV_Entries.Dock = DockStyle.Fill;
        DGV_Entries.ReadOnly = true;
        DGV_Entries.AllowUserToAddRows = false;
        DGV_Entries.AllowUserToDeleteRows = false;
        DGV_Entries.AllowUserToResizeRows = false;
        DGV_Entries.MultiSelect = true;
        DGV_Entries.RowHeadersVisible = false;
        DGV_Entries.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        DGV_Entries.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        DGV_Entries.BackgroundColor = SystemColors.Window;
        DGV_Entries.RowTemplate.Height = 44;
        DGV_Entries.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        DGV_Entries.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Visible = false, Width = 50, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
        DGV_Entries.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", SortMode = DataGridViewColumnSortMode.NotSortable });
        DGV_Entries.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", Width = 110, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
        DGV_Entries.CurrentCellChanged += DGV_Entries_CurrentCellChanged;
        DGV_Entries.SelectionChanged += DGV_Entries_SelectionChanged;
        L_Count.Dock = DockStyle.Bottom;
        L_Count.Height = 28;
        L_Count.TextAlign = ContentAlignment.MiddleLeft;
        split.Panel1.Controls.Add(DGV_Entries);
        // The entries are a list or a grid of pictures with names; the grid is the one shown first.
        Tiles_Entries = new ItemTiles { Name = "Tiles_Entries", Columns = 8, WantedTile = 96, ShowNames = true };
        Tiles_Entries.Attach(DGV_Entries, iconColumn: 0, nameColumn: 2, numberColumn: -1, countColumn: -1, tipColumns: [3], split);
        Tiles_Entries.StateOf = EntryState;
        split.Panel1.Controls.Add(filters);
        split.Panel1.Controls.Add(L_Count);
        // The side panel is laid out in a table, so nothing can overlap and every button has the same height.
        GB_Entry.Name = "GB_Entry";
        GB_Entry.Dock = DockStyle.Top;
        GB_Entry.AutoSize = true;
        GB_Entry.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        GB_Entry.Padding = new Padding(10, 8, 10, 10);
        // Every row takes the height its content needs, and every button has the same height (taken from the font, so it follows
        // the screen scaling and the text is never squeezed), with the same space between them.
        Detail = new TableLayoutPanel();
        Detail.Dock = DockStyle.Top;
        Detail.AutoSize = true;
        Detail.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Detail.ColumnCount = 2;
        Detail.RowCount = 8;
        Detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        Detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (var row = 0; row < 8; row++)
            Detail.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        PB_Entry.Name = "PB_Entry";
        PB_Entry.Dock = DockStyle.Fill;
        PB_Entry.MinimumSize = new Size(0, Font.Height * 8);
        // The picture takes a modest height (the buttons come right under it), whatever the size of the picture is.
        PB_Entry.PreferredHeight = Font.Height * 9;
        PB_Entry.Margin = new Padding(3, 3, 3, 8);
        PB_Entry.SizeMode = PictureBoxSizeMode.Zoom;
        L_Name.Name = "L_Name";
        L_Name.Dock = DockStyle.Fill;
        L_Name.AutoSize = false;
        L_Name.MinimumSize = new Size(0, Font.Height * 3);
        L_Name.TextAlign = ContentAlignment.MiddleCenter;
        L_Name.Font = new Font(Font, FontStyle.Bold);
        L_State.Name = "L_State";
        L_State.Dock = DockStyle.Fill;
        L_State.AutoSize = false;
        L_State.MinimumSize = new Size(0, Font.Height + 12);
        L_State.TextAlign = ContentAlignment.MiddleCenter;
        foreach (var button in new[] { B_Unlock, B_Partial, B_All, B_PartialAll, B_Shown, B_Undo, B_Redo })
        {
            button.Dock = DockStyle.Fill;
            button.AutoSize = false;
            button.MinimumSize = new Size(0, Font.Height + 16);
            button.Margin = new Padding(3, 3, 3, 3);
        }
        // The buttons come in groups, with more room between the groups than inside them: what this entry does, what the whole
        // catalogue does, what the list shown does, and undo / redo.
        foreach (var first in new[] { B_All, B_Shown, B_Undo, B_Redo })
            first.Margin = new Padding(3, 14, 3, 3);
        B_Unlock.Name = "B_Unlock";
        B_Unlock.Click += B_Unlock_Click;
        B_Partial.Name = "B_Partial";
        B_Partial.Click += B_Partial_Click;
        B_All.Name = "B_All";
        B_All.Click += B_All_Click;
        Tips.SetToolTip(B_All, "Applies to the whole selected catalogue.");
        B_PartialAll.Name = "B_PartialAll";
        B_PartialAll.Click += B_PartialAll_Click;
        Tips.SetToolTip(B_PartialAll, "Applies to the whole selected catalogue.");
        B_Shown.Name = "B_Shown";
        B_Shown.Text = "Apply to the ones shown";
        B_Shown.Click += B_Shown_Click;
        Tips.SetToolTip(B_Shown, "Does the first button for every entry that is in the list now (after the search and the state filter).");
        B_Undo.Name = "B_Undo";
        B_Undo.Text = "Undo";
        B_Undo.Click += B_Undo_Click;
        B_Redo.Name = "B_Redo";
        B_Redo.Text = "Redo";
        B_Redo.Click += B_Redo_Click;
        Detail.Controls.Add(PB_Entry, 0, 0);
        Detail.SetColumnSpan(PB_Entry, 2);
        Detail.Controls.Add(L_Name, 0, 1);
        Detail.SetColumnSpan(L_Name, 2);
        Detail.Controls.Add(L_State, 0, 2);
        Detail.SetColumnSpan(L_State, 2);
        Detail.Controls.Add(B_Unlock, 0, 3);
        Detail.Controls.Add(B_Partial, 1, 3);
        Detail.Controls.Add(B_All, 0, 4);
        Detail.SetColumnSpan(B_All, 2);
        Detail.Controls.Add(B_PartialAll, 0, 5);
        Detail.SetColumnSpan(B_PartialAll, 2);
        Detail.Controls.Add(B_Shown, 0, 6);
        Detail.SetColumnSpan(B_Shown, 2);
        Detail.Controls.Add(B_Undo, 0, 7);
        Detail.Controls.Add(B_Redo, 1, 7);
        GB_Entry.Controls.Add(Detail);
        split.Panel2.Controls.Add(GB_Entry);
        Controls.Add(split);
        Padding = new Padding(10);
        Size = new Size(940, 600);
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ResumeLayout(false);
    }

    private ComboBox CB_View = null!;
    private TextBox TB_Search = null!;
    private ComboBox CB_State = null!;
    private ProgressBar PB_Progress = null!;
    private Label L_Progress = null!;
    private DataGridView DGV_Entries = null!;
    private ItemTiles Tiles_Entries = null!;
    private Label L_Count = null!;
    private GroupBox GB_Entry = null!;
    private TableLayoutPanel Detail = null!;
    private LimitedPictureBox PB_Entry = null!;
    private Label L_Name = null!;
    private Label L_State = null!;
    private Button B_Unlock = null!;
    private Button B_Partial = null!;
    private Button B_All = null!;
    private Button B_PartialAll = null!;
    private Button B_Shown = null!;
    private Button B_Undo = null!;
    private Button B_Redo = null!;
}
