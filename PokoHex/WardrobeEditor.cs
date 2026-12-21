using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>The wardrobe of the player: which outfits and hairstyles are owned. A click on a picture takes effect at once.</summary>
public sealed class WardrobeEditor : UserControl
{
    private Wardrobe? Data;
    private bool Loading;
    /// <summary>One of the two boxes of the screen: the hairstyles on the left, the outfits on the right. Each has its own list (kept behind the pictures) and its own scroll bar.</summary>
    private sealed class Box
    {
        public readonly bool Hairstyle;
        public readonly DataGridView Grid = new();
        public readonly Panel Host = new();
        public readonly Label Title = new();
        public readonly ItemTiles Tiles = new() { Columns = 5, WantedTile = 96, ShowNames = true, AlwaysGrid = true };
        public Box(bool hairstyle) => Hairstyle = hairstyle;
    }

    private readonly Box Hair = new(hairstyle: true);
    private readonly Box Outfits = new(hairstyle: false);
    private IEnumerable<Box> Boxes => [Hair, Outfits];
    private readonly Label Count = new();
    private readonly Label Note = new();
    private readonly Button UnlockOutfits = new();
    private readonly Button UnlockHairstyles = new();
    private readonly Button UnlockEverything = new();
    private readonly CheckBox NotOwnedOnly = new();

    public WardrobeEditor()
    {
        SuspendLayout();
        Padding = new Padding(10);

        Note.Dock = DockStyle.Top;
        Note.AutoSize = false;
        Note.Height = 64;
        Note.ForeColor = SystemColors.GrayText;
        Note.Text = "Outfits and hairstyles. Click a picture to mark it as owned or not owned. The names follow the order of the game; the ones marked “Not checked” may be off by one.";

        NotOwnedOnly.Text = "Not owned only";
        NotOwnedOnly.AutoSize = true;
        NotOwnedOnly.Dock = DockStyle.Top;
        NotOwnedOnly.Padding = new Padding(0, 4, 0, 4);
        NotOwnedOnly.CheckedChanged += (_, _) => Fill();

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        BuildBox(Hair, "DGV_Hairstyles", new Padding(0, 0, 5, 0));
        BuildBox(Outfits, "DGV_Outfits", new Padding(5, 0, 0, 0));
        table.Controls.Add(Hair.Host, 0, 0);
        table.Controls.Add(Outfits.Host, 1, 0);

        Count.Dock = DockStyle.Bottom;
        Count.Height = 28;
        Count.TextAlign = ContentAlignment.MiddleLeft;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 6, 0, 0), WrapContents = false };
        UnlockOutfits.Name = "B_UnlockOutfits";
        UnlockOutfits.Text = "Unlock all outfits";
        UnlockOutfits.Size = new Size(190, 30);
        UnlockOutfits.Click += (_, _) => UnlockGroup(outfits: true, hairstyles: false);
        UnlockHairstyles.Name = "B_UnlockHairstyles";
        UnlockHairstyles.Text = "Unlock all hairstyles";
        UnlockHairstyles.Size = new Size(190, 30);
        UnlockHairstyles.Click += (_, _) => UnlockGroup(outfits: false, hairstyles: true);
        UnlockEverything.Name = "B_UnlockWardrobe";
        UnlockEverything.Text = "Unlock everything";
        UnlockEverything.Size = new Size(190, 30);
        UnlockEverything.Click += (_, _) => UnlockGroup(outfits: true, hairstyles: true);
        buttons.Controls.AddRange([UnlockOutfits, UnlockHairstyles, UnlockEverything]);

        Controls.Add(table);
        Controls.Add(NotOwnedOnly);
        Controls.Add(Note);
        Controls.Add(Count);
        Controls.Add(buttons);
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ResumeLayout(false);
    }

    /// <summary>Makes one box: a title, the list of that kind (hidden behind the pictures, it keeps the data) and the grid of pictures with its own scroll bar.</summary>
    private void BuildBox(Box box, string name, Padding margin)
    {
        var grid = box.Grid;
        grid.Name = name;
        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.MultiSelect = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = SystemColors.Window;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", ReadOnly = true, FillWeight = 16, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", ReadOnly = true, FillWeight = 34, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Owned", FillWeight = 12, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notes", ReadOnly = true, FillWeight = 38, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewImageColumn { HeaderText = "", ImageLayout = DataGridViewImageCellLayout.Zoom });
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (!Loading && grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += Grid_CellValueChanged;

        box.Title.Dock = DockStyle.Top;
        box.Title.AutoSize = false;
        box.Title.Height = Font.Height + 14;
        box.Title.TextAlign = ContentAlignment.MiddleLeft;
        box.Title.Padding = new Padding(8, 0, 0, 0);
        box.Title.Font = new Font(Font, FontStyle.Bold);
        box.Title.BackColor = SystemColors.ControlLight;

        box.Host.Dock = DockStyle.Fill;
        box.Host.Margin = margin;
        box.Host.Padding = new Padding(1);
        box.Host.BackColor = SystemColors.ControlDark;
        // The title is added after the list: the list takes what is left under it. The border is the 1 pixel of padding around.
        box.Host.Controls.Add(grid);
        box.Host.Controls.Add(box.Title);

        // The grid of pictures is in front of the list (it stays behind and keeps the data). A click on a picture marks it as owned or not.
        box.Tiles.StateOf = row => row >= 0 && row < grid.RowCount && grid.Rows[row].Cells[2].Value is true ? 2 : 0;
        box.Tiles.ItemClick += row =>
        {
            if (Data == null || row < 0 || row >= grid.RowCount)
                return;
            grid.Rows[row].Cells[2].Value = grid.Rows[row].Cells[2].Value is not true;
        };
        box.Tiles.Attach(grid, 4, 1, -1, -1, [0, 3]);
    }

    public void LoadSave(SaveFile save)
    {
        Data = save.Wardrobe;
        foreach (var box in Boxes)
            box.Grid.Enabled = box.Tiles.Enabled = Data != null;
        UnlockOutfits.Enabled = UnlockHairstyles.Enabled = UnlockEverything.Enabled = NotOwnedOnly.Enabled = Data != null;
        Fill();
    }

    /// <summary>Shows again what is in the save. Used after an undo or a shortcut.</summary>
    public void ReloadValues() => Fill();

    public void RefreshLanguage() => Fill();

    private void Fill()
    {
        Loading = true;
        foreach (var box in Boxes)
            box.Grid.Rows.Clear();
        Hair.Title.Text = Loc.T("Hairstyles");
        Outfits.Title.Text = Loc.T("Outfits");
        if (Data != null)
        {
            foreach (var entry in WardrobeInfo.All)
            {
                var owned = Data.IsOwned(entry.Id);
                if (NotOwnedOnly.Checked && owned)
                    continue;
                var notes = new[]
                {
                    entry.ExpansionPass ? Loc.T("Expansion Pass") : string.Empty,
                    entry.ConfirmedInGame ? string.Empty : Loc.T("Not checked"),
                }.Where(z => z.Length != 0);
                var grid = entry.IsHairstyle ? Hair.Grid : Outfits.Grid;
                var row = grid.Rows[grid.Rows.Add(Loc.T(entry.IsHairstyle ? "Hairstyle" : "Outfit"), WardrobeNames.Of(entry), owned, string.Join(" · ", notes), WardrobeIcons.Get(entry))];
                row.Tag = entry;
            }
        }
        Count.Text = Data == null ? Loc.T("The wardrobe isn’t available for this save version.")
            : Loc.F("{0} of {1} owned (the ones every player starts with are not counted)", Data.OwnedCount, WardrobeInfo.All.Count);
        Loading = false;
    }

    private void Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (Loading || Data == null || sender is not DataGridView grid || e.ColumnIndex != 2 || e.RowIndex < 0 || grid.Rows[e.RowIndex].Tag is not WardrobeEntry entry)
            return;
        if (grid.Rows[e.RowIndex].Cells[2].Value is bool owned)
        {
            Data.Set(entry.Id, owned);
            Count.Text = Loc.F("{0} of {1} owned (the ones every player starts with are not counted)", Data.OwnedCount, WardrobeInfo.All.Count);
        }
    }

    private void UnlockGroup(bool outfits, bool hairstyles)
    {
        if (Data == null)
            return;
        Data.UnlockAll(hairstyles, outfits);
        Fill();
    }

    /// <summary>The shortcut of the Player tab: unlocks all outfits and hairstyles. Returns how many were new.</summary>
    public int UnlockAllNow()
    {
        if (Data == null)
            return 0;
        var count = Data.UnlockAll();
        Fill();
        return count;
    }
}
