using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>What the Library tab needs to know about the open save (null when no save is open).</summary>
public sealed class LibrarySaveInfo
{
    /// <summary>True when the item is already registered in the collection of the save.</summary>
    public Func<ushort, bool> Registered { get; init; } = _ => false;

    /// <summary>The items that are in the bag now.</summary>
    public HashSet<ushort> Bag { get; init; } = [];

    /// <summary>The items that are in the storage boxes (null when the boxes could not be read).</summary>
    public HashSet<ushort>? Storage { get; init; }
}

/// <summary>
/// The Library tab: every item of the game as a catalog of pictures, to find what is needed to build houses, structures and decorations.
/// It can be filtered by many groupings (part of a building, material, style, room, color, series, Pokémon and more), the items can be sent
/// to the bag or to a storage box, or collected in a basket first. The groupings come from <see cref="ItemTags"/>.
/// </summary>
public sealed class LibraryEditor : UserControl
{
    /// <summary>Asked how many free slots a destination has (-1: the destination cannot be used yet).</summary>
    public Func<int, int>? FreeSlots { get; set; }

    /// <summary>Puts the items in the destination and returns how many were placed.</summary>
    public Func<int, IReadOnlyList<(ushort Id, byte Count)>, int>? Send { get; set; }

    /// <summary>Gives what is in the open save (for the "My save" filter), or null when there is none.</summary>
    public Func<LibrarySaveInfo?>? SaveInfo { get; set; }

    /// <summary>One way of grouping the items: a title, a combo box with the values, and the values each item has.</summary>
    private sealed class Facet
    {
        public required string Title { get; init; }
        public required Func<ItemTag, IEnumerable<string>> Keys { get; init; }
        public Func<string, string> Label { get; init; } = Loc.T;
        public Func<IEnumerable<KeyValuePair<string, int>>, IEnumerable<KeyValuePair<string, int>>>? Order { get; init; }
        public bool NeedsSave { get; init; }
        public readonly Label Caption = new();
        public readonly ComboBox Box = new();
        public List<string> Entries = [];

        public string? Selected => Box.SelectedIndex > 0 && Box.SelectedIndex <= Entries.Count ? Entries[Box.SelectedIndex - 1] : null;
    }

    private static readonly string[] ColorOrder = ["red", "orange", "yellow", "green", "cyan", "blue", "purple", "pink", "brown", "white", "gray", "black"];
    private static readonly string[] OriginNames = ["Base game", "Event", "Bubbly Basin", "Dazzling Decorations"];

    private readonly TextBox TB_Search = new();
    private readonly FlowLayoutPanel Filters = new();
    private readonly CheckBox CHK_Group = new();
    private readonly CheckBox CHK_NoPicture = new();
    private readonly CheckBox CHK_Internal = new();
    private readonly Button B_Clear = new();
    private readonly List<Facet> Facets = [];
    private readonly Label L_Sort = new();
    private readonly ComboBox CB_Sort = new();
    private readonly Button B_BasketToggle = new();
    private readonly DataGridView DGV_Items = new();
    private readonly ItemTiles Tiles = new() { Name = "Tiles_Library", ShowNames = true, AlwaysGrid = true, Columns = 8, MaxTile = 120, CountInTip = false };
    private readonly Label L_Amount = new();
    private readonly NumericUpDown NUD_Amount = new();
    private readonly Label L_Dest = new();
    private readonly ComboBox CB_Dest = new();
    private readonly Button B_All = new();
    private readonly Button B_Variants = new();
    private readonly Button B_ToBasket = new();
    private readonly Button B_Send = new();
    private readonly Label L_Info = new();
    private readonly SplitContainer RightSplit = new();

    // The basket.
    private readonly Label L_Basket = new();
    private readonly DataGridView DGV_Basket = new();
    private readonly Button B_BasketRemove = new();
    private readonly Button B_BasketClear = new();
    private readonly Button B_BasketSend = new();
    private readonly List<(ushort Id, byte Count)> Basket = [];

    private SplitContainer? MainSplit;
    private bool Built;
    private bool Loading;
    private bool HadSave;
    private Dictionary<ushort, string> Names = [];
    private Dictionary<ushort, string> EnglishNames = [];
    private List<ItemTag> AllTags = [];
    private readonly Dictionary<ushort, int> Versions = [];
    private Dictionary<string, string>? PokemonNames;

    public LibraryEditor()
    {
        Dock = DockStyle.Fill;

        // The size comes first: the splitter limits are checked against the width as soon as they are set.
        var split = new SplitContainer { Size = new Size(1100, 560) };
        MainSplit = split;
        SplitGuard.Attach(split);
        split.SplitterDistance = 310;
        split.Panel1MinSize = 250;
        split.Panel2MinSize = 420;
        split.FixedPanel = FixedPanel.Panel1;
        split.Dock = DockStyle.Fill;
        Controls.Add(split);

        BuildFilterPanel(split.Panel1);

        RightSplit.Size = new Size(800, 560);
        SplitGuard.Attach(RightSplit);
        RightSplit.SplitterDistance = 540;
        RightSplit.Panel1MinSize = 320;
        RightSplit.Panel2MinSize = 220;
        RightSplit.FixedPanel = FixedPanel.Panel2;
        RightSplit.Dock = DockStyle.Fill;
        split.Panel2.Controls.Add(RightSplit);

        BuildListPanel(RightSplit.Panel1);
        BuildBasketPanel(RightSplit.Panel2);
        RightSplit.Panel2Collapsed = true;
        RightSplit.SizeChanged += (_, _) => KeepBasketWidth();

        BuildFacets();
        FillTexts();
    }

    // ---- Building the screen ----

    private void BuildFilterPanel(Control host)
    {
        TB_Search.Dock = DockStyle.Top;
        TB_Search.TextChanged += (_, _) => FillItems();
        var searchBox = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 6, 6, 4) };
        searchBox.Controls.Add(TB_Search);

        Filters.Dock = DockStyle.Fill;
        Filters.FlowDirection = FlowDirection.TopDown;
        Filters.WrapContents = false;
        Filters.AutoScroll = true;
        Filters.Padding = new Padding(6, 0, 6, 6);
        Filters.SizeChanged += (_, _) => LayoutFilters();

        host.Controls.Add(Filters);
        host.Controls.Add(searchBox);
    }

    private void BuildListPanel(Control host)
    {
        // Above the list: the order, and the button that shows the basket.
        var listBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(6, 4, 6, 4) };
        L_Sort.Text = "Sort by:";
        L_Sort.AutoSize = true;
        L_Sort.Margin = new Padding(2, 8, 4, 0);
        CB_Sort.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Sort.Size = new Size(230, 23);
        CB_Sort.Margin = new Padding(0, 4, 18, 0);
        CB_Sort.SelectedIndexChanged += (_, _) => FillItems();
        B_BasketToggle.AutoSize = true;
        B_BasketToggle.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        B_BasketToggle.MinimumSize = new Size(120, 30);
        B_BasketToggle.Padding = new Padding(8, 2, 8, 2);
        B_BasketToggle.Margin = new Padding(0, 1, 0, 0);
        B_BasketToggle.Click += (_, _) => ToggleBasket();
        listBar.Controls.AddRange([L_Sort, CB_Sort, B_BasketToggle]);

        // One row of controls that grows and wraps, so no text is ever cut, in any language.
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(6, 6, 6, 6) };
        L_Amount.Text = "Amount of each:";
        L_Amount.AutoSize = true;
        L_Amount.Margin = new Padding(2, 8, 4, 0);
        NUD_Amount.Size = new Size(64, 23);
        NUD_Amount.Minimum = 1;
        NUD_Amount.Maximum = 99;
        NUD_Amount.Value = AppSettings.NewItems99 ? 99 : 1;
        NUD_Amount.Margin = new Padding(0, 4, 18, 0);
        L_Dest.Text = "Send to:";
        L_Dest.AutoSize = true;
        L_Dest.Margin = new Padding(0, 8, 4, 0);
        CB_Dest.Size = new Size(220, 23);
        CB_Dest.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Dest.Margin = new Padding(0, 4, 18, 0);
        SetupButton(B_All, "Select all", (_, _) => DGV_Items.SelectAll());
        SetupButton(B_Variants, "Versions...", (_, _) => ShowVariants());
        SetupButton(B_ToBasket, "Add to basket", (_, _) => AddSelectedToBasket());
        SetupButton(B_Send, "Send selected items", (_, _) => SendSelected());
        L_Info.AutoSize = true;
        L_Info.Margin = new Padding(0, 8, 0, 0);
        bottom.Controls.AddRange([L_Amount, NUD_Amount, L_Dest, CB_Dest, B_All, B_Variants, B_ToBasket, B_Send, L_Info]);

        DGV_Items.Dock = DockStyle.Fill;
        DGV_Items.AllowUserToAddRows = false;
        DGV_Items.AllowUserToDeleteRows = false;
        DGV_Items.AllowUserToResizeRows = false;
        DGV_Items.ReadOnly = true;
        DGV_Items.RowHeadersVisible = false;
        DGV_Items.MultiSelect = true;
        DGV_Items.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        DGV_Items.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        DGV_Items.BackgroundColor = SystemColors.Window;
        DGV_Items.RowTemplate.Height = 36;
        DGV_Items.ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
        DGV_Items.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Item", FillWeight = 40 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Category", FillWeight = 18 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Groups", FillWeight = 50 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Versions", FillWeight = 8 });
        DGV_Items.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Versions", Visible = false });
        DGV_Items.SelectionChanged += (_, _) => UpdateInfo();

        var menu = new ContextMenuStrip();
        var toBasket = new ToolStripMenuItem("Add to basket", null, (_, _) => AddSelectedToBasket());
        var send = new ToolStripMenuItem("Send to the place chosen below", null, (_, _) => SendSelected());
        var versions = new ToolStripMenuItem("Versions...", null, (_, _) => ShowVariants());
        var copy = new ToolStripMenuItem("Copy", null, (_, _) => CopySelected()) { ShortcutKeyDisplayString = "Ctrl+C" };
        var selectAll = new ToolStripMenuItem("Select all", null, (_, _) => DGV_Items.SelectAll()) { ShortcutKeyDisplayString = "Ctrl+A" };
        menu.Items.AddRange([toBasket, send, versions, new ToolStripSeparator(), copy, selectAll]);
        menu.Opening += (_, _) =>
        {
            var any = DGV_Items.SelectedRows.Count > 0;
            toBasket.Enabled = send.Enabled = copy.Enabled = any;
            versions.Enabled = VariantsOfSelection().Count > 1;
            Loc.Apply(menu);
        };
        DGV_Items.ContextMenuStrip = menu;
        DGV_Items.CellMouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !DGV_Items.Rows[e.RowIndex].Selected)
            {
                DGV_Items.ClearSelection();
                DGV_Items.Rows[e.RowIndex].Selected = true;
            }
        };
        KeyEventHandler keys = (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                CopySelected();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.A)
            {
                DGV_Items.SelectAll();
                e.Handled = e.SuppressKeyPress = true;
            }
        };
        DGV_Items.KeyDown += keys;
        Tiles.KeyDown += keys;
        Tiles.ItemDoubleClick += (_, _) => SendSelected();
        DGV_Items.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) SendSelected(); };

        host.Controls.Add(DGV_Items);
        host.Controls.Add(listBar);
        host.Controls.Add(bottom);
        // The grid of pictures with names is in front of the list (the list stays behind and keeps the data).
        Tiles.Attach(DGV_Items, iconColumn: 0, nameColumn: 1, numberColumn: -1, countColumn: 4, tipColumns: [2, 3, 5]);
        Tiles.SizeChanged += (_, _) => FitColumns();
    }

    private void BuildBasketPanel(Control host)
    {
        L_Basket.Dock = DockStyle.Top;
        L_Basket.AutoSize = false;
        L_Basket.Height = 30;
        L_Basket.Padding = new Padding(6, 8, 0, 0);
        L_Basket.Font = new Font(Font.FontFamily, 10f, FontStyle.Bold);

        var hint = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 0, 6, 6), Text = "Collect items from any filter here, then send them all at once. The basket stays until you empty it." };
        hint.MaximumSize = new Size(10000, 0);
        host.SizeChanged += (_, _) => hint.MaximumSize = new Size(Math.Max(100, host.Width - 8), 0);

        DGV_Basket.Dock = DockStyle.Fill;
        DGV_Basket.AllowUserToAddRows = false;
        DGV_Basket.AllowUserToDeleteRows = false;
        DGV_Basket.AllowUserToResizeRows = false;
        DGV_Basket.RowHeadersVisible = false;
        DGV_Basket.MultiSelect = true;
        DGV_Basket.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        DGV_Basket.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        DGV_Basket.BackgroundColor = SystemColors.Window;
        DGV_Basket.RowTemplate.Height = 34;
        DGV_Basket.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        DGV_Basket.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
        DGV_Basket.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 40, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ReadOnly = true, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        DGV_Basket.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Item", FillWeight = 75, ReadOnly = true });
        DGV_Basket.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Amount", FillWeight = 25 });
        DGV_Basket.CellEndEdit += (_, e) => BasketAmountEdited(e.RowIndex);
        DGV_Basket.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete && !DGV_Basket.IsCurrentCellInEditMode)
            {
                RemoveFromBasket();
                e.Handled = true;
            }
        };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(4, 6, 4, 6) };
        SetupButton(B_BasketSend, "Send the basket", (_, _) => SendBasket());
        SetupButton(B_BasketRemove, "Remove selected", (_, _) => RemoveFromBasket());
        SetupButton(B_BasketClear, "Empty the basket", (_, _) => ClearBasket());
        buttons.Controls.AddRange([B_BasketSend, B_BasketRemove, B_BasketClear]);

        host.Controls.Add(DGV_Basket);
        host.Controls.Add(hint);
        host.Controls.Add(L_Basket);
        host.Controls.Add(buttons);
    }

    /// <summary>A button as wide as its text needs (so the text is never cut, in any language), with a minimum size.</summary>
    private static void SetupButton(Button button, string text, EventHandler click)
    {
        button.Text = text;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(100, 32);
        button.Padding = new Padding(8, 2, 8, 2);
        button.Margin = new Padding(0, 0, 8, 4);
        button.Click += click;
    }

    private void BuildFacets()
    {
        void Add(string title, Func<ItemTag, IEnumerable<string>> keys, Func<string, string>? label = null, Func<IEnumerable<KeyValuePair<string, int>>, IEnumerable<KeyValuePair<string, int>>>? order = null, bool needsSave = false) =>
            Facets.Add(new Facet { Title = title, Keys = keys, Label = label ?? Loc.T, Order = order, NeedsSave = needsSave });

        Add("Category", z => [z.Category.Length == 0 ? "Other" : z.Category], order: CategoryOrder);
        Add("Part of the building", z => One(z.Part));
        Add("Material", z => One(z.Material));
        Add("Color", z => z.Colors, label: ColorLabel, order: ColorSort);
        Add("Style or set", z => One(z.Set));
        Add("Room or use", z => z.Rooms);
        Add("Function", z => One(z.Function));
        Add("Piece", z => One(z.Piece));
        Add("Shape", z => One(z.Shape));
        Add("Nature", z => One(z.Nature));
        Add("Series", z => One(z.Series));
        Add("Pokémon", z => One(z.Pokemon), label: PokemonLabel);
        Add("Paint", PaintKeys, label: z => Loc.T(z));
        Add("Favorite of Pokémon", z => ItemFavorites.GroupsOf(z.Id).Select(g => g.ToString()), label: FavoriteLabel);
        Add("Origin", z => [OriginNames[(int)ItemOrigin.Of(z.Id)]]);
        Add("My save", SaveKeys, needsSave: true);

        foreach (var facet in Facets)
        {
            facet.Box.DropDownStyle = ComboBoxStyle.DropDownList;
            facet.Box.SelectedIndexChanged += (_, _) => FillItems();
            facet.Caption.AutoSize = true;
            facet.Caption.Margin = new Padding(0, 8, 0, 2);
            facet.Box.Margin = new Padding(0, 0, 0, 2);
        }

        CHK_Group.Text = "Group the versions (colors, sizes) in one picture";
        CHK_Group.Checked = true;
        CHK_NoPicture.Text = "Show items without a picture";
        CHK_Internal.Text = "Show internal items (gifts, trophies, notes...)";
        foreach (var box in new[] { CHK_Group, CHK_NoPicture, CHK_Internal })
        {
            box.AutoSize = true;
            box.Margin = new Padding(0, 6, 0, 0);
            box.CheckedChanged += (_, _) =>
            {
                if (Loading)
                    return;
                FillFacetEntries();
                FillItems();
            };
        }
        SetupButton(B_Clear, "Clear the filters", (_, _) => ClearFilters());
        B_Clear.Margin = new Padding(0, 10, 0, 0);

        foreach (var facet in Facets)
            Filters.Controls.AddRange([facet.Caption, facet.Box]);
        Filters.Controls.AddRange([CHK_Group, CHK_NoPicture, CHK_Internal, B_Clear]);
    }

    private static IEnumerable<string> One(string value) => value.Length == 0 ? [] : [value];

    private static IEnumerable<string> PaintKeys(ItemTag tag)
    {
        var colors = ItemPaintInfo.GetColorCount(tag.Id);
        if (colors > 0)
            yield return "Can be painted";
        if (ItemPaintInfo.AllowsPattern(tag.Id))
            yield return "Accepts patterns";
        if (colors == 0)
            yield return "Cannot be painted";
    }

    private IEnumerable<string> SaveKeys(ItemTag tag)
    {
        var info = CurrentSave;
        if (info == null)
            yield break;
        yield return info.Registered(tag.Id) ? "Registered in my collection" : "Not registered in my collection yet";
        var inBag = info.Bag.Contains(tag.Id);
        var inStorage = info.Storage?.Contains(tag.Id) == true;
        if (inBag)
            yield return "In my bag";
        if (inStorage)
            yield return "In my storage boxes";
        if (!inBag && !inStorage)
            yield return "Not in my bag or storage";
    }

    private LibrarySaveInfo? CurrentSave;

    private static string ColorLabel(string key) => Loc.T(key.Length == 0 ? key : char.ToUpperInvariant(key[0]) + key[1..]);

    private string FavoriteLabel(string key) => int.TryParse(key, out var group) ? ItemFavorites.GroupName(group, GameInfo.CurrentLanguage) : key;

    /// <summary>The name of a Pokémon in the language of the item names (the data has the English one).</summary>
    private string PokemonLabel(string english)
    {
        if (PokemonNames == null)
        {
            PokemonNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var en = GameInfo.GetStrings("en").villagerlist;
            var current = GameInfo.Strings.villagerlist;
            for (var i = 0; i < en.Length && i < current.Length; i++)
            {
                if (en[i].Length != 0 && current[i].Length != 0)
                    PokemonNames.TryAdd(en[i], current[i]);
            }
        }
        return PokemonNames.TryGetValue(english, out var name) ? name : english;
    }

    private static IEnumerable<KeyValuePair<string, int>> CategoryOrder(IEnumerable<KeyValuePair<string, int>> entries) =>
        entries.OrderBy(z => z.Key == "Other" ? 1 : 0).ThenBy(z => Array.IndexOf(ItemCategories.All, z.Key) is var i && i >= 0 ? i : 99);

    private static IEnumerable<KeyValuePair<string, int>> ColorSort(IEnumerable<KeyValuePair<string, int>> entries) =>
        entries.OrderBy(z => Array.IndexOf(ColorOrder, z.Key) is var i && i >= 0 ? i : 99);

    // ---- Texts and layout ----

    /// <summary>The texts that are filled in code (the static ones are translated by Loc.Apply).</summary>
    private void FillTexts()
    {
        var sort = Math.Max(0, CB_Sort.SelectedIndex);
        var dest = Math.Max(0, CB_Dest.SelectedIndex);
        Loading = true;
        CB_Sort.Items.Clear();
        CB_Sort.Items.AddRange([Loc.T("Name (A to Z)"), Loc.T("Category, then name"), Loc.T("Item number"), Loc.T("Color, then name"), Loc.T("Style, then name"), Loc.T("Most favorite groups")]);
        CB_Sort.SelectedIndex = sort;
        CB_Dest.Items.Clear();
        CB_Dest.Items.AddRange([Loc.T("Bag (main bar)"), Loc.T("Bag (secondary bar)"), Loc.T("Storage (box open in the Storage tab)")]);
        CB_Dest.SelectedIndex = dest;
        var widest = CB_Dest.Items.Cast<string>().Max(z => TextRenderer.MeasureText(z, CB_Dest.Font).Width);
        CB_Dest.Width = Math.Max(220, widest + SystemInformation.VerticalScrollBarWidth + 12);
        var widestSort = CB_Sort.Items.Cast<string>().Max(z => TextRenderer.MeasureText(z, CB_Sort.Font).Width);
        CB_Sort.Width = Math.Max(230, widestSort + SystemInformation.VerticalScrollBarWidth + 12);
        UpdateBasketTexts();
        Loading = false;
    }

    private void LayoutFilters()
    {
        var inner = Math.Max(120, Filters.ClientSize.Width - Filters.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 4);
        Filters.SuspendLayout();
        foreach (var facet in Facets)
        {
            facet.Caption.MaximumSize = new Size(inner, 0);
            facet.Box.Width = inner;
        }
        foreach (var box in new[] { CHK_Group, CHK_NoPicture, CHK_Internal })
            box.MaximumSize = new Size(inner, 0);
        Filters.ResumeLayout();
    }

    /// <summary>The names under the pictures need room: fewer, wider tiles in a narrow window.</summary>
    private void FitColumns()
    {
        var width = Tiles.ClientSize.Width;
        if (width <= 0)
            return;
        var scale = DeviceDpi / 96f;
        var columns = Math.Clamp((int)(width / (96 * scale)), 3, 12);
        if (columns != Tiles.Columns)
            Tiles.SetLayout(columns, 96, 120, 1f);
    }

    private void KeepBasketWidth()
    {
        if (RightSplit.Panel2Collapsed || RightSplit.Width <= 0)
            return;
        try
        {
            var wanted = Math.Max(RightSplit.Panel2MinSize, (int)(270 * DeviceDpi / 96f));
            var distance = RightSplit.Width - RightSplit.SplitterWidth - wanted;
            if (distance >= RightSplit.Panel1MinSize && Math.Abs(RightSplit.SplitterDistance - distance) > 2)
                RightSplit.SplitterDistance = distance;
        }
        catch (InvalidOperationException) { }
    }

    private void ToggleBasket()
    {
        RightSplit.Panel2Collapsed = !RightSplit.Panel2Collapsed;
        KeepBasketWidth();
        UpdateBasketTexts();
    }

    private void ShowBasket()
    {
        if (RightSplit.Panel2Collapsed)
            ToggleBasket();
    }

    // ---- Data ----

    /// <summary>Called when the tab is shown.</summary>
    public void RefreshValues()
    {
        var has = SaveInfo?.Invoke() != null;
        if (!Built)
        {
            Rebuild();
            return;
        }
        if (has != HadSave || MineSelected)
        {
            HadSave = has;
            FillFacetEntries();
            FillItems();
        }
    }

    private bool MineSelected => Facets.Any(z => z.NeedsSave && z.Selected != null);

    /// <summary>Called when the item-name language changes.</summary>
    public void RefreshLanguage()
    {
        PokemonNames = null;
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
        else
            UpdateInfo();
    }

    private void Rebuild()
    {
        Built = true;
        Names = [];
        EnglishNames = [];
        foreach (var item in GameInfo.Strings.ItemDataSource)
        {
            if (item.Value != 0 && item.Text.Length != 0)
                Names[item.Value] = item.Text;
        }
        foreach (var item in GameInfo.GetStrings("en").ItemDataSource)
        {
            if (item.Value != 0 && item.Text.Length != 0)
                EnglishNames[item.Value] = item.Text;
        }
        AllTags = Names.Keys.Select(z => ItemTags.Get(z)).OfType<ItemTag>().ToList();
        HadSave = SaveInfo?.Invoke() != null;
        FillFacetEntries();
        FillItems();
    }

    private IEnumerable<ItemTag> BaseTags() => AllTags.Where(z => (CHK_NoPicture.Checked || !z.NoPicture) && (CHK_Internal.Checked || !z.Internal));

    /// <summary>Writes the values of every filter box (only the values some item has), with how many items have each one.</summary>
    private void FillFacetEntries()
    {
        CurrentSave = SaveInfo?.Invoke();
        var tags = BaseTags().ToList();
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        var wasLoading = Loading;
        Loading = true;
        try
        {
            foreach (var facet in Facets)
            {
                var keep = facet.Selected;
                var counts = new Dictionary<string, int>();
                if (!facet.NeedsSave || CurrentSave != null)
                {
                    foreach (var tag in tags)
                    {
                        foreach (var key in facet.Keys(tag).Distinct())
                            counts[key] = counts.GetValueOrDefault(key) + 1;
                    }
                }
                var entries = facet.Order != null
                    ? facet.Order(counts).ToList()
                    : counts.Select(z => (Pair: z, Label: facet.Label(z.Key))).OrderBy(z => z.Label, comparer).Select(z => z.Pair).ToList();
                facet.Entries = entries.Select(z => z.Key).ToList();
                facet.Caption.Text = Loc.T(facet.Title) + ":";
                facet.Box.Items.Clear();
                facet.Box.Items.Add(Loc.T("All"));
                foreach (var entry in entries)
                    facet.Box.Items.Add($"{facet.Label(entry.Key)} ({entry.Value})");
                var index = keep == null ? -1 : facet.Entries.IndexOf(keep);
                facet.Box.SelectedIndex = index >= 0 ? index + 1 : 0;
                facet.Box.Enabled = !facet.NeedsSave || CurrentSave != null;
                var widest = facet.Box.Items.Cast<string>().Max(z => TextRenderer.MeasureText(z, facet.Box.Font).Width);
                facet.Box.DropDownWidth = Math.Max(facet.Box.Width, widest + SystemInformation.VerticalScrollBarWidth + 12);
            }
        }
        finally { Loading = wasLoading; }
        LayoutFilters();
    }

    private void ClearFilters()
    {
        Loading = true;
        TB_Search.Text = string.Empty;
        foreach (var facet in Facets)
        {
            if (facet.Box.Items.Count > 0)
                facet.Box.SelectedIndex = 0;
        }
        Loading = false;
        FillItems();
    }

    private bool Passes(ItemTag tag, string query)
    {
        foreach (var facet in Facets)
        {
            var wanted = facet.Selected;
            if (wanted != null && !facet.Keys(tag).Contains(wanted))
                return false;
        }
        if (query.Length != 0)
        {
            var name = Names.GetValueOrDefault(tag.Id, string.Empty);
            if (!TextSearch.Matches(query, name, tag.Id, EnglishNames.GetValueOrDefault(tag.Id)))
                return false;
        }
        return true;
    }

    private void FillItems()
    {
        if (Loading || !Built)
            return;
        var query = TB_Search.Text.Trim();
        var list = BaseTags().Where(z => Passes(z, query)).ToList();

        // The versions of the same thing (colors, sizes) become one picture; the number says how many there are.
        Versions.Clear();
        if (CHK_Group.Checked)
        {
            var groups = list.GroupBy(z => z.Family != 0 ? z.Family : z.Id).ToList();
            list = groups.Select(g => g.OrderBy(z => z.Id).First()).ToList();
            foreach (var g in groups)
            {
                if (g.Count() > 1)
                    Versions[g.Min(z => z.Id)] = g.Count();
            }
        }

        var comparer = StringComparer.CurrentCultureIgnoreCase;
        string NameOf(ItemTag z) => Names.GetValueOrDefault(z.Id, string.Empty);
        IEnumerable<ItemTag> ordered = CB_Sort.SelectedIndex switch
        {
            1 => list.OrderBy(z => CategoryIndex(z)).ThenBy(NameOf, comparer),
            2 => list.OrderBy(z => z.Id),
            3 => list.OrderBy(z => z.Color1.Length == 0 ? 99 : Array.IndexOf(ColorOrder, z.Color1)).ThenBy(NameOf, comparer),
            4 => list.OrderBy(z => z.Set.Length == 0 ? 1 : 0).ThenBy(z => Loc.T(z.Set), comparer).ThenBy(NameOf, comparer),
            5 => list.OrderByDescending(z => ItemFavorites.GroupsOf(z.Id).Count).ThenBy(NameOf, comparer),
            _ => list.OrderBy(NameOf, comparer),
        };

        var keep = SelectedIds().ToHashSet();
        DGV_Items.SuspendLayout();
        DGV_Items.Rows.Clear();
        foreach (var tag in ordered)
        {
            var count = Versions.GetValueOrDefault(tag.Id, 1);
            var row = DGV_Items.Rows[DGV_Items.Rows.Add(ItemSprite.GetItemSprite(tag.Id), Names[tag.Id], CategoryText(tag), Details(tag), count, count > 1 ? Loc.F("{0} versions", count) : string.Empty)];
            row.Tag = tag.Id;
        }
        DGV_Items.ClearSelection();
        foreach (DataGridViewRow row in DGV_Items.Rows)
        {
            if (row.Tag is ushort id && keep.Contains(id))
                row.Selected = true;
        }
        DGV_Items.ResumeLayout();
        FitColumns();
        UpdateInfo();
    }

    private static int CategoryIndex(ItemTag tag)
    {
        var index = Array.IndexOf(ItemCategories.All, tag.Category);
        return index >= 0 ? index : 99;
    }

    private static string CategoryText(ItemTag tag) => Loc.T(tag.Category.Length == 0 ? "Other" : tag.Category);

    /// <summary>The groupings of an item in one line (for the list and the little text over a tile).</summary>
    private string Details(ItemTag tag)
    {
        var parts = new List<string>();
        void Add(string value) { if (value.Length != 0) parts.Add(Loc.T(value)); }
        Add(tag.Part);
        Add(tag.Piece);
        Add(tag.Material);
        Add(tag.Set);
        Add(tag.Function);
        foreach (var room in tag.Rooms)
            Add(room);
        Add(tag.Nature);
        Add(tag.Series);
        if (tag.Pokemon.Length != 0)
            parts.Add(PokemonLabel(tag.Pokemon));
        if (tag.Color1.Length != 0)
            parts.Add(ColorLabel(tag.Color1) + (tag.Color2.Length != 0 ? "/" + ColorLabel(tag.Color2) : string.Empty));
        return string.Join(" · ", parts);
    }

    private void UpdateInfo()
    {
        L_Info.Text = Loc.F("{0} item(s) in the list, {1} selected.", DGV_Items.Rows.Count, DGV_Items.SelectedRows.Count);
        B_Variants.Enabled = VariantsOfSelection().Count > 1;
    }

    private IEnumerable<ushort> SelectedIds() =>
        DGV_Items.SelectedRows.Cast<DataGridViewRow>().OrderBy(z => z.Index).Where(z => z.Tag is ushort).Select(z => (ushort)z.Tag!);

    // ---- Versions ----

    /// <summary>All the items of the family of the selected item (it needs exactly one selected item).</summary>
    private IReadOnlyList<ushort> VariantsOfSelection()
    {
        var ids = SelectedIds().Take(2).ToList();
        if (ids.Count != 1)
            return [];
        return ItemTags.FamilyOf(ids[0]).Where(Names.ContainsKey).ToList();
    }

    private void ShowVariants()
    {
        var family = VariantsOfSelection();
        if (family.Count < 2)
        {
            L_Info.Text = Loc.T("Select one item that has versions first.");
            return;
        }
        using var dialog = new VariantsDialog(family.Select(z => (z, Names[z], ColorsText(z))).ToList(), (byte)NUD_Amount.Value);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Chosen.Count == 0)
            return;
        foreach (var id in dialog.Chosen)
            AddToBasket(id, (byte)NUD_Amount.Value);
        ShowBasket();
        RefreshBasket();
        L_Info.Text = Loc.F("{0} item(s) added to the basket.", dialog.Chosen.Count);
    }

    private string ColorsText(ushort id)
    {
        var tag = ItemTags.Get(id);
        return tag == null || tag.Color1.Length == 0 ? string.Empty : ColorLabel(tag.Color1) + (tag.Color2.Length != 0 ? "/" + ColorLabel(tag.Color2) : string.Empty);
    }

    // ---- Basket ----

    private void UpdateBasketTexts()
    {
        L_Basket.Text = Loc.F("Basket ({0})", Basket.Count);
        B_BasketToggle.Text = Loc.F(RightSplit.Panel2Collapsed ? "Show the basket ({0})" : "Hide the basket ({0})", Basket.Count);
    }

    private void AddToBasket(ushort id, byte amount)
    {
        var index = Basket.FindIndex(z => z.Id == id);
        if (index >= 0)
            Basket[index] = (id, (byte)Math.Min(99, Basket[index].Count + amount));
        else
            Basket.Add((id, amount));
    }

    private void AddSelectedToBasket()
    {
        var picked = SelectedIds().ToList();
        if (picked.Count == 0)
        {
            L_Info.Text = Loc.T("Choose the items first (click them in the list; Ctrl or Shift selects more than one).");
            return;
        }
        var amount = (byte)NUD_Amount.Value;
        foreach (var id in picked)
            AddToBasket(id, amount);
        ShowBasket();
        RefreshBasket();
        L_Info.Text = Loc.F("{0} item(s) added to the basket.", picked.Count);
    }

    private void RefreshBasket()
    {
        DGV_Basket.Rows.Clear();
        foreach (var (id, count) in Basket)
        {
            var row = DGV_Basket.Rows[DGV_Basket.Rows.Add(ItemSprite.GetItemSprite(id), Names.GetValueOrDefault(id, $"Item {id:D4}"), count)];
            row.Tag = id;
        }
        UpdateBasketTexts();
    }

    private void BasketAmountEdited(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= DGV_Basket.Rows.Count || DGV_Basket.Rows[rowIndex].Tag is not ushort id)
            return;
        var text = Convert.ToString(DGV_Basket.Rows[rowIndex].Cells[2].Value) ?? string.Empty;
        var amount = int.TryParse(text, out var value) ? Math.Clamp(value, 1, 99) : 1;
        var index = Basket.FindIndex(z => z.Id == id);
        if (index >= 0)
            Basket[index] = (id, (byte)amount);
        DGV_Basket.Rows[rowIndex].Cells[2].Value = amount;
    }

    private void RemoveFromBasket()
    {
        var ids = DGV_Basket.SelectedRows.Cast<DataGridViewRow>().Where(z => z.Tag is ushort).Select(z => (ushort)z.Tag!).ToHashSet();
        if (ids.Count == 0)
            return;
        Basket.RemoveAll(z => ids.Contains(z.Id));
        RefreshBasket();
    }

    private void ClearBasket()
    {
        if (Basket.Count == 0)
            return;
        Basket.Clear();
        RefreshBasket();
    }

    private void SendBasket()
    {
        if (Basket.Count == 0)
        {
            MessageBox.Show(this, Loc.T("The basket is empty."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        SendItems(Basket.ToList());
    }

    // ---- Sending ----

    private void SendSelected()
    {
        var picked = SelectedIds().ToList();
        if (picked.Count == 0)
        {
            MessageBox.Show(this, Loc.T("Choose the items first (click them in the list; Ctrl or Shift selects more than one)."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var amount = (byte)NUD_Amount.Value;
        SendItems(picked.Select(z => (z, amount)).ToList());
    }

    private void SendItems(List<(ushort Id, byte Count)> items)
    {
        var dest = CB_Dest.SelectedIndex;
        var free = FreeSlots?.Invoke(dest) ?? -1;
        if (free < 0)
        {
            MessageBox.Show(this, Loc.T("The storage boxes of this save could not be read. See the message in the Storage tab."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (free == 0)
        {
            MessageBox.Show(this, Loc.T("There is no free slot there."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (items.Count > free)
        {
            var answer = MessageBox.Show(this, Loc.F("There are only {0} free slot(s) and you chose {1} items. Send the first {0}?", free, items.Count), "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
                return;
            items = items.Take(free).ToList();
        }
        var placed = Send?.Invoke(dest, items) ?? 0;
        L_Info.Text = Loc.F("{0} item(s) sent. Ctrl+Z undoes it.", placed);
        if (placed != 0 && MineSelected)
        {
            FillFacetEntries();
            FillItems();
        }
    }

    /// <summary>
    /// Copies the selected items (in the order of the list, with the amount typed below) to the clipboard of the bag and the storage,
    /// so Ctrl+V pastes them there. Also used by the Edit menu.
    /// </summary>
    public void CopySelected()
    {
        var picked = SelectedIds().ToList();
        if (picked.Count == 0)
        {
            L_Info.Text = Loc.T("Choose the items first (click them in the list; Ctrl or Shift selects more than one).");
            return;
        }
        var amount = (byte)NUD_Amount.Value;
        SlotClipboard.Set(picked.Select((id, i) => (i, (uint)id, amount)));
        L_Info.Text = Loc.F("{0} item(s) copied. Paste them with Ctrl+V in the Items or Storage tab.", picked.Count);
    }

    /// <summary>The amount typed under the list: 99 when "New items start with 99" is on, else 1.</summary>
    public void UseDefaultAmount(bool ninetyNine) => NUD_Amount.Value = ninetyNine ? 99 : 1;

    public void SelectAllItems() => DGV_Items.SelectAll();
}

/// <summary>The versions of one item (colors, sizes): pick the ones to add to the basket.</summary>
internal sealed class VariantsDialog : Form
{
    private readonly DataGridView Grid = new();

    /// <summary>The items that were chosen.</summary>
    public List<ushort> Chosen { get; } = [];

    public VariantsDialog(IReadOnlyList<(ushort Id, string Name, string Color)> versions, byte amount)
    {
        Text = "Versions of the item";
        Icon = Branding.WindowIcon;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(560, 460);
        MinimumSize = new Size(440, 340);
        Padding = new Padding(12);

        var info = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 44, Text = "Choose the versions (Ctrl or Shift selects more than one) and add them to the basket." };

        Grid.Dock = DockStyle.Fill;
        Grid.AllowUserToAddRows = false;
        Grid.AllowUserToDeleteRows = false;
        Grid.AllowUserToResizeRows = false;
        Grid.ReadOnly = true;
        Grid.RowHeadersVisible = false;
        Grid.MultiSelect = true;
        Grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        Grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        Grid.BackgroundColor = SystemColors.Window;
        Grid.RowTemplate.Height = 40;
        Grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        Grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
        Grid.Columns.Add(new DataGridViewImageColumn { HeaderText = "", Width = 48, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Item", FillWeight = 65 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Color", FillWeight = 35 });
        foreach (var (id, name, color) in versions)
        {
            var row = Grid.Rows[Grid.Rows.Add(ItemSprite.GetItemSprite(id), name, color)];
            row.Tag = id;
        }
        Grid.ClearSelection();
        Grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Accept(); };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
        var close = new Button { Text = "Close", DialogResult = DialogResult.Cancel, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(100, 32), Padding = new Padding(8, 2, 8, 2), Margin = new Padding(8, 0, 0, 0) };
        var all = new Button { Text = "Select all", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(100, 32), Padding = new Padding(8, 2, 8, 2), Margin = new Padding(8, 0, 0, 0) };
        all.Click += (_, _) => Grid.SelectAll();
        var add = new Button { Text = "Add to basket", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(120, 32), Padding = new Padding(8, 2, 8, 2), Margin = new Padding(8, 0, 0, 0) };
        add.Click += (_, _) => Accept();
        buttons.Controls.AddRange([close, add, all]);
        AcceptButton = add;
        CancelButton = close;

        Controls.Add(Grid);
        Controls.Add(info);
        Controls.Add(buttons);
        Theme.Apply(this);
        Loc.Apply(this);
    }

    private void Accept()
    {
        Chosen.Clear();
        Chosen.AddRange(Grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(z => z.Index).Where(z => z.Tag is ushort).Select(z => (ushort)z.Tag!));
        if (Chosen.Count == 0)
            return;
        DialogResult = DialogResult.OK;
        Close();
    }
}
