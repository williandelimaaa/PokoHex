using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The Favorites tab: pick a Pokémon, see the items it likes (its six favorites) and send the ones you choose to the bag or to a storage box.
/// The data comes from PokopiaDex (Pokémon of the normal game, the Event ones and the Bubbly ones).
/// </summary>
public sealed class FavoritesEditor : UserControl
{
    public const int DestMainBag = 0, DestSecondaryBag = 1, DestStorage = 2;

    /// <summary>Asked how many free slots a destination has (-1: the destination cannot be used yet).</summary>
    public Func<int, int>? FreeSlots { get; set; }

    /// <summary>Puts the items in the destination and returns how many were placed.</summary>
    public Func<int, IReadOnlyList<(ushort Id, byte Count)>, int>? Send { get; set; }

    private readonly TextBox TB_Search = new();
    private readonly ComboBox CB_Kind = new();
    private readonly DataGridView DGV_Pokemon = new();
    private readonly PictureBox PB_Pokemon = new();
    private readonly Label L_Name = new();
    private readonly Label L_Kind = new();
    private readonly Label L_Likes = new();
    private readonly Panel Chips = new();
    private readonly Panel Header = new();
    private readonly DataGridView DGV_Items = new();
    private readonly Label L_Amount = new();
    private readonly NumericUpDown NUD_Amount = new();
    private readonly Label L_Dest = new();
    private readonly ComboBox CB_Dest = new();
    private readonly Button B_All = new();
    private readonly Button B_Send = new();
    private readonly Label L_Info = new();
    private readonly Label L_Category = new();
    private readonly ComboBox CB_Category = new();
    private readonly Label L_Sort = new();
    private readonly ComboBox CB_Sort = new();

    private bool Built;
    private bool Loading;
    private PokemonFavorite? Chosen;
    private Dictionary<ushort, string> Names = [];

    public FavoritesEditor()
    {
        Dock = DockStyle.Fill;

        // The size comes first: the splitter limits are checked against the width as soon as they are set.
        var split = new SplitContainer { Size = new Size(1000, 500) };
        split.SplitterDistance = 330;
        split.Panel1MinSize = 240;
        split.Panel2MinSize = 360;
        split.FixedPanel = FixedPanel.Panel1;
        split.Dock = DockStyle.Fill;
        Controls.Add(split);

        // Left: the Pokémon.
        var top = new Panel { Dock = DockStyle.Top, Height = 66 };
        TB_Search.Location = new Point(6, 6);
        TB_Search.Size = new Size(300, 23);
        TB_Search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        TB_Search.TextChanged += (_, _) => FillPokemon();
        CB_Kind.Location = new Point(6, 34);
        CB_Kind.Size = new Size(300, 23);
        CB_Kind.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        CB_Kind.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Kind.SelectedIndexChanged += (_, _) => FillPokemon();
        top.Controls.AddRange([TB_Search, CB_Kind]);
        SetupGrid(DGV_Pokemon, 42);
        DGV_Pokemon.MultiSelect = false;
        DGV_Pokemon.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 46, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        DGV_Pokemon.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pokémon", FillWeight = 70 });
        DGV_Pokemon.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Origin", FillWeight = 30 });
        DGV_Pokemon.SelectionChanged += (_, _) => ChoosePokemon();
        split.Panel1.Controls.Add(DGV_Pokemon);
        split.Panel1.Controls.Add(top);

        // Right: the six favorites and the items.
        var header = Header;
        header.Dock = DockStyle.Top;
        header.Height = 122;
        PB_Pokemon.Location = new Point(8, 8);
        PB_Pokemon.Size = new Size(84, 84);
        PB_Pokemon.SizeMode = PictureBoxSizeMode.Zoom;
        L_Name.Location = new Point(100, 10);
        L_Name.AutoSize = true;
        L_Name.Font = new Font(Font.FontFamily, 14f, FontStyle.Bold);
        L_Kind.Location = new Point(102, 42);
        L_Kind.AutoSize = true;
        L_Likes.Location = new Point(102, 66);
        L_Likes.AutoSize = true;
        L_Likes.Text = "Likes (click to turn on or off):";
        Chips.Location = new Point(100, 86);
        Chips.Size = new Size(640, 32);
        Chips.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Chips.SizeChanged += (_, _) => LayoutChips();
        header.Controls.AddRange([PB_Pokemon, L_Name, L_Kind, L_Likes, Chips]);

        // One row of controls that grows and wraps, so no text is ever cut, in any language.
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(6, 6, 6, 6) };
        L_Amount.Text = "Amount of each:";
        L_Amount.AutoSize = true;
        L_Amount.Margin = new Padding(2, 8, 4, 0);
        NUD_Amount.Size = new Size(64, 23);
        NUD_Amount.Minimum = 1;
        NUD_Amount.Maximum = 99;
        NUD_Amount.Value = 1;
        NUD_Amount.Margin = new Padding(0, 4, 18, 0);
        L_Dest.Text = "Send to:";
        L_Dest.AutoSize = true;
        L_Dest.Margin = new Padding(0, 8, 4, 0);
        CB_Dest.Size = new Size(220, 23);
        CB_Dest.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Dest.Margin = new Padding(0, 4, 18, 0);
        B_All.Text = "Select all";
        B_All.Size = new Size(110, 32);
        B_All.Margin = new Padding(0, 0, 8, 0);
        B_All.Click += (_, _) => DGV_Items.SelectAll();
        B_Send.Text = "Send selected items";
        B_Send.Size = new Size(190, 32);
        B_Send.Margin = new Padding(0, 0, 12, 0);
        B_Send.Click += B_Send_Click;
        L_Info.AutoSize = true;
        L_Info.Margin = new Padding(0, 8, 0, 0);
        bottom.Controls.AddRange([L_Amount, NUD_Amount, L_Dest, CB_Dest, B_All, B_Send, L_Info]);

        // Above the list: show only one category of items, and the order of the list.
        var listBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(6, 4, 6, 4) };
        L_Category.Text = "Category:";
        L_Category.AutoSize = true;
        L_Category.Margin = new Padding(2, 8, 4, 0);
        CB_Category.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Category.Size = new Size(170, 23);
        CB_Category.Margin = new Padding(0, 4, 18, 0);
        CB_Category.SelectedIndexChanged += (_, _) => FillItems();
        L_Sort.Text = "Sort by:";
        L_Sort.AutoSize = true;
        L_Sort.Margin = new Padding(0, 8, 4, 0);
        CB_Sort.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Sort.Size = new Size(220, 23);
        CB_Sort.Margin = new Padding(0, 4, 0, 0);
        CB_Sort.SelectedIndexChanged += (_, _) => FillItems();
        listBar.Controls.AddRange([L_Category, CB_Category, L_Sort, CB_Sort]);

        SetupGrid(DGV_Items, 36);
        DGV_Items.MultiSelect = true;
        DGV_Items.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Item", FillWeight = 45 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Category", FillWeight = 20 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Liked as", FillWeight = 40 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Matches", FillWeight = 10 });
        DGV_Items.SelectionChanged += (_, _) => UpdateInfo();
        DGV_Items.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) B_Send_Click(null, EventArgs.Empty); };
        split.Panel2.Controls.Add(DGV_Items);
        split.Panel2.Controls.Add(listBar);
        split.Panel2.Controls.Add(header);
        split.Panel2.Controls.Add(bottom);

        FillTexts();
    }

    private static void SetupGrid(DataGridView grid, int rowHeight)
    {
        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = SystemColors.Window;
        grid.RowTemplate.Height = rowHeight;
        grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
        // Long names go to a second line instead of being cut.
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
    }

    /// <summary>The texts that are filled in code (the static ones are translated by Loc.Apply).</summary>
    private void FillTexts()
    {
        var kind = Math.Max(0, CB_Kind.SelectedIndex);
        var dest = Math.Max(0, CB_Dest.SelectedIndex);
        Loading = true;
        CB_Kind.Items.Clear();
        CB_Kind.Items.AddRange([Loc.T("All Pokémon"), Loc.T("Normal"), Loc.T("Event"), Loc.T("Bubbly")]);
        CB_Kind.SelectedIndex = kind;
        CB_Dest.Items.Clear();
        CB_Dest.Items.AddRange([Loc.T("Bag (main bar)"), Loc.T("Bag (secondary bar)"), Loc.T("Storage (box open in the Storage tab)")]);
        CB_Dest.SelectedIndex = dest;
        var category = Math.Max(0, CB_Category.SelectedIndex);
        CB_Category.Items.Clear();
        CB_Category.Items.Add(Loc.T("All categories"));
        CB_Category.Items.AddRange(ItemCategories.All.Select(z => (object)Loc.T(z)).ToArray());
        CB_Category.SelectedIndex = category;
        var sort = CB_Sort.SelectedIndex < 0 ? 2 : CB_Sort.SelectedIndex; // first time: category, then name
        CB_Sort.Items.Clear();
        CB_Sort.Items.AddRange([Loc.T("Most favorites matched first"), Loc.T("Name (A to Z)"), Loc.T("Category, then name")]);
        CB_Sort.SelectedIndex = sort;
        CB_Category.Width = Math.Max(170, CB_Category.Items.Cast<string>().Max(z => TextRenderer.MeasureText(z, CB_Category.Font).Width) + SystemInformation.VerticalScrollBarWidth + 12);
        CB_Sort.Width = Math.Max(220, CB_Sort.Items.Cast<string>().Max(z => TextRenderer.MeasureText(z, CB_Sort.Font).Width) + SystemInformation.VerticalScrollBarWidth + 12);
        // The box is as wide as its longest entry, so none is cut.
        var widest = CB_Dest.Items.Cast<string>().Max(z => TextRenderer.MeasureText(z, CB_Dest.Font).Width);
        CB_Dest.Width = Math.Max(220, widest + SystemInformation.VerticalScrollBarWidth + 12);
        Loading = false;
    }

    private string KindName(int kind) => kind switch { PokemonFavorites.KindEvent => Loc.T("Event"), PokemonFavorites.KindBubbly => Loc.T("Bubbly"), _ => Loc.T("Normal") };

    private string PokemonName(PokemonFavorite pokemon) => PokemonFavorites.DisplayName(pokemon, GameInfo.Strings);

    private string ItemName(ushort id) => Names.TryGetValue(id, out var name) ? name : $"Item {id:D4}";

    /// <summary>Called when the tab is shown.</summary>
    public void RefreshValues()
    {
        if (!Built)
            Rebuild();
    }

    /// <summary>Called when the item-name language changes.</summary>
    public void RefreshLanguage()
    {
        if (Built)
            Rebuild();
    }

    /// <summary>Called when the program's own language changes, after Loc.Apply ran on the controls.</summary>
    public void RefreshUiLanguage()
    {
        Loc.Apply(this);
        FillTexts();
        if (Built)
            Rebuild();
    }

    private void Rebuild()
    {
        Built = true;
        Names = [];
        foreach (var item in GameInfo.Strings.ItemDataSource)
        {
            if (item.Value != 0 && item.Text.Length != 0)
                Names[item.Value] = item.Text;
        }
        FillPokemon();
    }

    private void FillPokemon()
    {
        if (Loading || !Built)
            return;
        var keep = Chosen;
        var query = TB_Search.Text.Trim();
        var kind = CB_Kind.SelectedIndex - 1; // -1: all
        DGV_Pokemon.SuspendLayout();
        Loading = true;
        try
        {
            DGV_Pokemon.Rows.Clear();
            foreach (var pokemon in PokemonFavorites.All)
            {
                if (kind >= 0 && pokemon.Kind != kind)
                    continue;
                var name = PokemonName(pokemon);
                if (query.Length != 0 && !TextSearch.Matches(query, name, -1, pokemon.Name))
                    continue;
                var image = pokemon.DexIndex > 0 ? CatalogueSprite.GetSprite(CatalogueType.Pokedex, pokemon.DexIndex) : null;
                var row = DGV_Pokemon.Rows[DGV_Pokemon.Rows.Add(image, name, pokemon.Kind == PokemonFavorites.KindNormal ? string.Empty : KindName(pokemon.Kind))];
                row.Tag = pokemon;
            }
            DGV_Pokemon.ClearSelection();
            var again = DGV_Pokemon.Rows.Cast<DataGridViewRow>().FirstOrDefault(z => ReferenceEquals(z.Tag, keep));
            var show = again ?? (DGV_Pokemon.Rows.Count > 0 ? DGV_Pokemon.Rows[0] : null);
            if (show != null)
            {
                show.Selected = true;
                DGV_Pokemon.CurrentCell = show.Cells[1];
            }
        }
        finally
        {
            Loading = false;
            DGV_Pokemon.ResumeLayout();
        }
        ChoosePokemon();
    }

    private void ChoosePokemon()
    {
        if (Loading)
            return;
        var pokemon = DGV_Pokemon.SelectedRows.Count > 0 ? DGV_Pokemon.SelectedRows[0].Tag as PokemonFavorite : null;
        Chosen = pokemon;
        Loading = true;
        try
        {
            Chips.Controls.Clear();
            if (pokemon == null)
            {
                PB_Pokemon.Image = null;
                L_Name.Text = string.Empty;
                L_Kind.Text = string.Empty;
                DGV_Items.Rows.Clear();
                UpdateInfo();
                return;
            }
            PB_Pokemon.Image = pokemon.DexIndex > 0 ? CatalogueSprite.GetSprite(CatalogueType.Pokedex, pokemon.DexIndex) : null;
            L_Name.Text = PokemonName(pokemon);
            L_Kind.Text = pokemon.Kind == PokemonFavorites.KindNormal ? string.Empty : Loc.F("Origin: {0}", KindName(pokemon.Kind));
            foreach (var group in pokemon.Groups)
            {
                var chip = new ChipButton
                {
                    Checked = true,
                    Text = ItemFavorites.GroupName(group, GameInfo.CurrentLanguage),
                    Tag = group,
                };
                chip.CheckedChanged += (_, _) => FillItems();
                Chips.Controls.Add(chip);
            }
            LayoutChips();
        }
        finally { Loading = false; }
        FillItems();
    }

    /// <summary>
    /// Puts the six buttons one after the other, going to the next line when the row is full. Each button is as wide as its text needs;
    /// a text longer than the whole row wraps onto two lines inside its button. Nothing is ever cut.
    /// </summary>
    private void LayoutChips()
    {
        var chips = Chips.Controls.OfType<ChipButton>().ToList();
        if (chips.Count == 0)
        {
            Header.Height = Chips.Top + 6;
            return;
        }
        var scale = DeviceDpi / 96f;
        var gap = (int)(6 * scale);
        var padW = (int)(26 * scale);
        var padH = (int)(14 * scale);
        var avail = Math.Max(Chips.Width, (int)(200 * scale));
        int x = 0, y = 0, rowHeight = 0;
        Chips.SuspendLayout();
        foreach (var chip in chips)
        {
            var (width, height) = chip.Measure(avail, padW, padH);
            if (x > 0 && x + width > avail)
            {
                x = 0;
                y += rowHeight + gap;
                rowHeight = 0;
            }
            chip.SetBounds(x, y, width, height);
            x += width + gap;
            rowHeight = Math.Max(rowHeight, height);
        }
        Chips.ResumeLayout();
        var total = y + rowHeight;
        if (Chips.Height != total)
            Chips.Height = total;
        Header.Height = Chips.Top + total + (int)(6 * scale);
    }

    private void FillItems()
    {
        if (Loading)
            return;
        DGV_Items.Rows.Clear();
        var groups = Chips.Controls.OfType<ChipButton>().Where(z => z.Checked).Select(z => (int)z.Tag!).ToList();
        // One entry per name (several item numbers can share a name), with the favorites it matches.
        var found = new Dictionary<string, (ushort Id, List<int> Matched)>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            foreach (var id in ItemFavorites.ItemsOf(group))
            {
                if (!Names.TryGetValue(id, out var name))
                    continue;
                if (!found.TryGetValue(name, out var entry))
                    found[name] = entry = (id, []);
                else if (id < entry.Id)
                    found[name] = entry = (id, entry.Matched);
                if (!entry.Matched.Contains(group))
                    entry.Matched.Add(group);
            }
        }
        var wanted = CB_Category.SelectedIndex - 1; // -1: all categories
        var list = found.Select(z => (Name: z.Key, z.Value.Id, z.Value.Matched, Category: CategoryOf(z.Value.Id))).Where(z => wanted < 0 || z.Category == wanted);
        var currentCulture = StringComparer.CurrentCultureIgnoreCase;
        list = CB_Sort.SelectedIndex switch
        {
            1 => list.OrderBy(z => z.Name, currentCulture),
            2 => list.OrderBy(z => z.Category).ThenBy(z => z.Name, currentCulture),
            _ => list.OrderByDescending(z => z.Matched.Count).ThenBy(z => z.Name, currentCulture),
        };
        DGV_Items.SuspendLayout();
        foreach (var entry in list)
        {
            var liked = string.Join(", ", entry.Matched.Select(z => ItemFavorites.GroupName(z, GameInfo.CurrentLanguage)));
            var row = DGV_Items.Rows[DGV_Items.Rows.Add(ItemSprite.GetItemSprite(entry.Id), entry.Name, Loc.T(ItemCategories.All[entry.Category]), liked, entry.Matched.Count)];
            row.Tag = entry.Id;
        }
        DGV_Items.ResumeLayout();
        DGV_Items.ClearSelection();
        UpdateInfo();
    }

    /// <summary>Category of an item (index of <see cref="ItemCategories.All"/>). Items nobody listed go to "Other", like in the Storage tab.</summary>
    private static int CategoryOf(ushort id)
    {
        var category = ItemCategories.Of(id);
        return category >= 0 ? category : ItemCategories.All.Length - 1;
    }

    private void UpdateInfo()
    {
        var count = DGV_Items.SelectedRows.Count;
        L_Info.Text = Loc.F("{0} item(s) in the list, {1} selected.", DGV_Items.Rows.Count, count);
    }

    private void B_Send_Click(object? sender, EventArgs e)
    {
        var picked = DGV_Items.SelectedRows.Cast<DataGridViewRow>().OrderBy(z => z.Index).Select(z => (ushort)z.Tag!).ToList();
        if (picked.Count == 0)
        {
            MessageBox.Show(this, Loc.T("Choose the items first (click them in the list; Ctrl or Shift selects more than one)."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var dest = CB_Dest.SelectedIndex;
        var free = FreeSlots?.Invoke(dest) ?? -1;
        if (free < 0)
        {
            MessageBox.Show(this, Loc.T("The storage boxes were not read yet. Open the Storage tab and press Scan map first."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (free == 0)
        {
            MessageBox.Show(this, Loc.T("There is no free slot there."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (picked.Count > free)
        {
            var answer = MessageBox.Show(this, Loc.F("There are only {0} free slot(s) and you chose {1} items. Send the first {0}?", free, picked.Count), "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
                return;
            picked = picked.Take(free).ToList();
        }
        var amount = (byte)NUD_Amount.Value;
        var placed = Send?.Invoke(dest, picked.Select(z => (z, amount)).ToList()) ?? 0;
        L_Info.Text = Loc.F("{0} item(s) sent. Ctrl+Z undoes it.", placed);
    }
}

/// <summary>
/// A button that stays pressed or not (like a check box), drawn here so its text is measured and drawn the same way
/// and can never be cut: a long text goes to a second line and the button grows to fit it.
/// </summary>
internal sealed class ChipButton : Control
{
    private bool IsChecked;
    private bool Hot;
    private bool Down;

    public event EventHandler? CheckedChanged;

    public bool Wrap { get; private set; }

    public ChipButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public bool Checked
    {
        get => IsChecked;
        set
        {
            if (IsChecked == value)
                return;
            IsChecked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private TextFormatFlags Flags => TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
        | (Wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine);

    /// <summary>The size this button needs when the row is <paramref name="available"/> pixels wide.</summary>
    public (int Width, int Height) Measure(int available, int padW, int padH)
    {
        var plain = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var one = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), plain | TextFormatFlags.SingleLine);
        Wrap = false;
        if (one.Width + padW <= available)
            return (one.Width + padW, one.Height + padH);
        Wrap = true;
        var wrapped = TextRenderer.MeasureText(Text, Font, new Size(Math.Max(20, available - padW), int.MaxValue), plain | TextFormatFlags.WordBreak);
        return (Math.Min(available, wrapped.Width + padW), wrapped.Height + padH);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? SystemColors.Control);
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill, edge, text;
        if (IsChecked)
        {
            fill = Down ? ControlPaint.Dark(SystemColors.Highlight, 0.1f) : Hot ? ControlPaint.Light(SystemColors.Highlight, 0.1f) : SystemColors.Highlight;
            edge = ControlPaint.Dark(SystemColors.Highlight, 0.2f);
            text = SystemColors.HighlightText;
        }
        else
        {
            fill = Down ? SystemColors.ControlDark : Hot ? SystemColors.ControlLight : SystemColors.Control;
            edge = SystemColors.ControlDark;
            text = SystemColors.GrayText;
        }
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var radius = Math.Max(4, Height / 4);
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        {
            path.AddArc(box.Left, box.Top, radius * 2, radius * 2, 180, 90);
            path.AddArc(box.Right - radius * 2, box.Top, radius * 2, radius * 2, 270, 90);
            path.AddArc(box.Right - radius * 2, box.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
            path.AddArc(box.Left, box.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
            path.CloseFigure();
            using var brush = new SolidBrush(fill);
            using var pen = new Pen(edge);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(2, 1, Width - 4, Height - 2), text, Flags);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, new Rectangle(3, 3, Width - 6, Height - 6));
    }

    protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hot = false; Down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Down = true; Focus(); Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            Checked = !Checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData == Keys.Space || base.IsInputKey(keyData);
}
