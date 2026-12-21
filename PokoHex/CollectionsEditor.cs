using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// All the collections of the game in one place, with how much of each is done. The item list, the Human Records and the
/// Ancient Artifacts can be ticked one by one here. In every collection (also the Pokédex, habitats, recipes, dishes, photo frames
/// and filters) the two buttons unlock the whole collection or the entries shown. The Pokédex, habitats, recipes and dishes
/// can also be edited one by one in the Catalogue tab.
/// </summary>
public sealed class CollectionsEditor : UserControl
{
    private enum Kind { Pokedex, Habitats, Crafting, Cooking, Items, Records, Artifacts, Frames, Filters }

    private SaveFile? Save;
    private bool Loading;
    private readonly DataGridView Summary = new();
    private readonly DataGridView Entries = new();
    private readonly TextBox Search = new();
    private readonly CheckBox MissingOnly = new();
    private readonly Label Where = new();
    private readonly Label Count = new();
    private readonly Button UnlockAll = new();
    private readonly Button UnlockShown = new();
    private Kind Current = Kind.Items;

    /// <summary>Raised after the buttons unlocked entries, so other tabs that show the same things can read them again.</summary>
    public event EventHandler? Unlocked;
    private readonly Dictionary<Kind, ItemInfo[]> Cache = [];

    private static bool IsEditable(Kind kind) => kind is Kind.Items or Kind.Records or Kind.Artifacts;

    private static string Title(Kind kind) => kind switch
    {
        Kind.Pokedex => "Pokédex",
        Kind.Habitats => "Habitats",
        Kind.Crafting => "Crafting recipes",
        Kind.Cooking => "Dishes",
        Kind.Items => "Items",
        Kind.Records => "Human Records",
        Kind.Artifacts => "Ancient Artifacts",
        Kind.Frames => "Photo frames",
        _ => "Photo filters",
    };

    public CollectionsEditor()
    {
        SuspendLayout();
        Padding = new Padding(10);
        var split = new SplitContainer { Size = new Size(1000, 500) };
        SplitGuard.Attach(split);
        split.SplitterDistance = 330;
        split.Panel1MinSize = 260;
        split.Panel2MinSize = 300;
        split.FixedPanel = FixedPanel.Panel1;
        split.Dock = DockStyle.Fill;

        // Left: the list of collections with their progress.
        StyleGrid(Summary);
        // Only shows the progress of each collection: its text can never be edited.
        Summary.ReadOnly = true;
        Summary.EditMode = DataGridViewEditMode.EditProgrammatically;
        Summary.Name = "DGV_CollectionSummary";
        Summary.RowTemplate.Height = 30;
        Summary.CellPainting += Summary_CellPainting;
        Summary.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Collection", FillWeight = 56, SortMode = DataGridViewColumnSortMode.NotSortable });
        Summary.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Done", FillWeight = 44, SortMode = DataGridViewColumnSortMode.NotSortable });
        Summary.SelectionChanged += (_, _) =>
        {
            if (Loading || Summary.CurrentRow?.Tag is not Kind kind || kind == Current)
                return;
            Current = kind;
            Search.Text = string.Empty;
            FillEntries();
        };
        split.Panel1.Controls.Add(Summary);
        split.Panel1.Padding = new Padding(0, 0, 8, 0);

        // Right: the entries of the chosen collection.
        StyleGrid(Entries);
        Entries.Name = "DGV_CollectionEntries";
        Entries.EditMode = DataGridViewEditMode.EditOnEnter;
        Entries.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", ReadOnly = true, FillWeight = 80, SortMode = DataGridViewColumnSortMode.NotSortable });
        Entries.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Found", FillWeight = 20, SortMode = DataGridViewColumnSortMode.NotSortable });
        Entries.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (!Loading && Entries.IsCurrentCellDirty && Entries.CurrentCell is DataGridViewCheckBoxCell)
                Entries.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        Entries.CellValueChanged += Entries_CellValueChanged;

        var filters = new Panel { Dock = DockStyle.Top, Height = 36 };
        var searchLabel = new Label { Text = "Search:", AutoSize = true, Location = new Point(0, 9) };
        Search.Location = new Point(64, 5);
        Search.Size = new Size(220, 23);
        Search.TextChanged += (_, _) => { if (!Loading) FillEntries(); };
        MissingOnly.Text = "Not found only";
        MissingOnly.AutoSize = true;
        MissingOnly.Location = new Point(296, 8);
        MissingOnly.CheckedChanged += (_, _) => { if (!Loading) FillEntries(); };
        filters.Controls.AddRange([searchLabel, Search, MissingOnly]);

        Where.Dock = DockStyle.Top;
        Where.Height = 48;
        Where.ForeColor = SystemColors.GrayText;

        Count.Dock = DockStyle.Bottom;
        Count.Height = 28;
        Count.TextAlign = ContentAlignment.MiddleLeft;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 6, 0, 0), WrapContents = false };
        UnlockAll.Name = "B_UnlockCollection";
        UnlockAll.Text = "Unlock the whole collection";
        UnlockAll.Size = new Size(230, 30);
        UnlockAll.Click += (_, _) => Unlock(onlyShown: false);
        UnlockShown.Name = "B_UnlockShownEntries";
        UnlockShown.Text = "Unlock the ones shown";
        UnlockShown.Size = new Size(210, 30);
        UnlockShown.Click += (_, _) => Unlock(onlyShown: true);
        buttons.Controls.AddRange([UnlockAll, UnlockShown]);

        split.Panel2.Controls.Add(Entries);
        split.Panel2.Controls.Add(Where);
        split.Panel2.Controls.Add(filters);
        split.Panel2.Controls.Add(Count);
        split.Panel2.Controls.Add(buttons);
        Controls.Add(split);
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ResumeLayout(false);
    }

    private static void StyleGrid(DataGridView grid)
    {
        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.MultiSelect = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = SystemColors.Window;
    }

    public void LoadSave(SaveFile save)
    {
        Save = save;
        Cache.Clear();
        Current = Kind.Items;
        Search.Enabled = MissingOnly.Enabled = Summary.Enabled = Entries.Enabled = save.Collections != null && save.Catalogue != null;
        Loading = true;
        Search.Text = string.Empty;
        MissingOnly.Checked = false;
        Loading = false;
        FillSummary();
        FillEntries();
    }

    public void ReloadValues()
    {
        FillSummary();
        FillEntries();
    }

    public void RefreshLanguage()
    {
        Cache.Clear();
        FillSummary();
        FillEntries();
    }

    private ItemInfo[] GetEntries(Kind kind)
    {
        if (Cache.TryGetValue(kind, out var list))
            return list;
        list = kind switch
        {
            Kind.Pokedex => CatalogueInfo.GetEntries(CatalogueType.Pokedex),
            Kind.Habitats => CatalogueInfo.GetEntries(CatalogueType.Habitats),
            Kind.Crafting => CatalogueInfo.GetEntries(CatalogueType.Crafting),
            Kind.Cooking => CatalogueInfo.GetEntries(CatalogueType.Cooking),
            Kind.Items => ExtraCollections.GetEntries(ExtraCollection.Items),
            Kind.Records => ExtraCollections.GetEntries(ExtraCollection.Records),
            Kind.Artifacts => ExtraCollections.GetEntries(ExtraCollection.Artifacts),
            Kind.Frames => [.. Enumerable.Range(1, PhotoStyleHistory.FrameCount - 1).Where(i => PhotoStyleInfo.IsPublic(i)).Select(i => new ItemInfo((ushort)i, PhotoStyleInfo.GetName(i)))],
            _ => [.. Enumerable.Range(1, PhotoStyleHistory.FilterCount - 1).Where(i => PhotoStyleInfo.IsPublic(i, true)).Select(i => new ItemInfo((ushort)i, PhotoStyleInfo.GetName(i, true)))],
        };
        Cache[kind] = list;
        return list;
    }

    private bool IsFound(Kind kind, int index)
    {
        if (Save == null)
            return false;
        return kind switch
        {
            Kind.Pokedex => Save.Catalogue!.GetState(CatalogueType.Pokedex, index) == 2,
            Kind.Habitats => Save.Catalogue!.GetState(CatalogueType.Habitats, index) == 2,
            Kind.Crafting => Save.Catalogue!.GetState(CatalogueType.Crafting, index) == 2,
            Kind.Cooking => Save.Catalogue!.GetState(CatalogueType.Cooking, index) == 2,
            Kind.Items => Save.Collections!.IsFound(ExtraCollection.Items, index),
            Kind.Records => Save.Collections!.IsFound(ExtraCollection.Records, index),
            Kind.Artifacts => Save.Collections!.IsFound(ExtraCollection.Artifacts, index),
            Kind.Frames => Save.PhotoStyles?.IsUnlocked(index) == true,
            _ => Save.PhotoStyles?.IsUnlocked(index, true) == true,
        };
    }

    private void FillSummary()
    {
        Loading = true;
        Summary.Rows.Clear();
        if (Save?.Collections != null)
        {
            foreach (var kind in Enum.GetValues<Kind>())
            {
                var entries = GetEntries(kind);
                var found = entries.Count(z => IsFound(kind, z.Value));
                var percent = entries.Length == 0 ? 0 : found * 100 / entries.Length;
                var row = Summary.Rows[Summary.Rows.Add(Loc.T(Title(kind)), $"{found} / {entries.Length}  ({percent}%)")];
                row.Tag = kind;
                row.Cells[1].Tag = entries.Length == 0 ? 0d : (double)found / entries.Length;
                if (kind == Current)
                    Summary.CurrentCell = row.Cells[0];
            }
        }
        Loading = false;
    }

    private void FillEntries()
    {
        Loading = true;
        Entries.Rows.Clear();
        var editable = IsEditable(Current);
        Entries.Columns[1].ReadOnly = !editable;
        if (Save?.Collections != null)
        {
            var query = Search.Text.Trim();
            foreach (var entry in GetEntries(Current))
            {
                var found = IsFound(Current, entry.Value);
                if (MissingOnly.Checked && found)
                    continue;
                if (!TextSearch.Matches(query, entry.Text, entry.Value))
                    continue;
                var row = Entries.Rows[Entries.Rows.Add(entry.Text, found)];
                row.Tag = entry.Value;
            }
        }
        Where.Text = editable ? string.Empty : Loc.T(Current is Kind.Frames or Kind.Filters
            ? "Photo frames and filters can only be unlocked in bulk with the buttons below (experimental: not tested in the game)."
            : "This collection can be ticked one by one in the Catalogue tab. The buttons below unlock many at once.");
        UnlockAll.Enabled = UnlockShown.Enabled = Save?.Collections != null;
        UpdateCount();
        Loading = false;
    }

    private void UpdateCount()
    {
        var entries = GetEntries(Current);
        Count.Text = Save?.Collections == null ? Loc.T("Collections aren’t available for this save version.")
            : Loc.F("{0}: {1} of {2} found", Loc.T(Title(Current)), entries.Count(z => IsFound(Current, z.Value)), entries.Length);
    }

    private ExtraCollection ExtraKind => Current switch { Kind.Items => ExtraCollection.Items, Kind.Records => ExtraCollection.Records, _ => ExtraCollection.Artifacts };

    private void Entries_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (Loading || Save?.Collections == null || !IsEditable(Current) || e.ColumnIndex != 1 || e.RowIndex < 0)
            return;
        var row = Entries.Rows[e.RowIndex];
        if (row.Tag is int index && row.Cells[1].Value is bool found)
        {
            Save.Collections.SetFound(ExtraKind, index, found);
            UpdateCount();
            Loading = true;
            FillSummaryValues();
            Loading = false;
        }
    }

    /// <summary>The "Done" column is drawn as a loading bar that is as full as the collection is, with the numbers on top of it.</summary>
    private void Summary_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex != 1 || e.RowIndex < 0 || e.Graphics == null || Summary.Rows[e.RowIndex].Cells[1].Tag is not double fraction)
            return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.Border);
        var g = e.Graphics;
        // The bar fills the whole cell (only the grid line is left out): green for what is done, gray for the rest.
        var cell = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);
        using (var track = new SolidBrush(AppSettings.DarkTheme ? Color.FromArgb(58, 58, 58) : Color.FromArgb(226, 226, 226)))
            g.FillRectangle(track, cell);
        var fill = fraction <= 0 ? 0 : Math.Max(2, (int)Math.Round(cell.Width * Math.Min(1d, fraction)));
        if (fill > 0)
        {
            using var green = new SolidBrush(Color.FromArgb(16, 124, 16));
            g.FillRectangle(green, cell.X, cell.Y, fill, cell.Height);
        }

        // The numbers have a white outline, so they can be read over the green and over the gray.
        var text = Convert.ToString(e.FormattedValue) ?? string.Empty;
        PaintColors.DrawOutlinedCentered(g, text, e.CellStyle.Font, cell);
        e.Handled = true;
    }

    private void FillSummaryValues()
    {
        foreach (DataGridViewRow row in Summary.Rows)
        {
            if (row.Tag is not Kind kind)
                continue;
            var entries = GetEntries(kind);
            var found = entries.Count(z => IsFound(kind, z.Value));
            row.Cells[1].Value = $"{found} / {entries.Length}  ({(entries.Length == 0 ? 0 : found * 100 / entries.Length)}%)";
            row.Cells[1].Tag = entries.Length == 0 ? 0d : (double)found / entries.Length;
        }
    }

    private void Unlock(bool onlyShown)
    {
        if (Save?.Collections == null)
            return;
        var indexes = onlyShown ? Entries.Rows.Cast<DataGridViewRow>().Where(z => z.Tag is int).Select(z => (int)z.Tag!).ToArray() : null;
        var all = (indexes ?? GetEntries(Current).Select(z => (int)z.Value).ToArray());
        var missing = all.Count(z => !IsFound(Current, z));
        if (missing == 0)
            return;
        var text = Loc.F("Mark {0} entries of “{1}” as found?", missing, Loc.T(Title(Current)));
        if (MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        try
        {
            switch (Current)
            {
                case Kind.Pokedex: Save.Catalogue!.UnlockMany(CatalogueType.Pokedex, all); break;
                case Kind.Habitats: Save.Catalogue!.UnlockMany(CatalogueType.Habitats, all); break;
                case Kind.Crafting: Save.Catalogue!.UnlockMany(CatalogueType.Crafting, all); break;
                case Kind.Cooking: Save.Catalogue!.UnlockMany(CatalogueType.Cooking, all); break;
                case Kind.Frames: Save.PhotoStyles?.Unlock(all); break;
                case Kind.Filters: Save.PhotoStyles?.Unlock(all, filters: true); break;
                default: Save.Collections.Unlock(ExtraKind, indexes); break;
            }
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, Loc.Msg(ex.Message), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        ReloadValues();
        Unlocked?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The shortcut of the Player tab. Returns how many entries of the item list were new.</summary>
    public int UnlockItemsNow()
    {
        if (Save?.Collections == null)
            return 0;
        var count = Save.Collections.Unlock(ExtraCollection.Items);
        ReloadValues();
        return count;
    }
}
