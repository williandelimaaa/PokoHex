using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The one place where an item is chosen: a big picture of the chosen item, a search box that shows its name (and opens a list of
/// results while typing), and the category, color and language filters below it.
/// </summary>
public sealed class ItemSearchBar : UserControl
{
    /// <summary>Height of the bar at 100% screen scaling; the real height is worked out when the bar is laid out.</summary>
    public const int BarHeight = 176;

    private readonly IconBox Pic = new();
    private readonly TextBox TB_Search = new();
    private readonly Button B_Arrow = new();
    private readonly ComboBox CB_Category = new();
    private readonly ComboBox CB_Favorite = new();
    private readonly ComboBox CB_Paint = new();
    private readonly ComboBox CB_Origin = new();
    private readonly InfoCard Card = new();
    /// <summary>The favorite group each entry of CB_Favorite stands for (entry 0 is "all").</summary>
    private int[] FavoriteGroups = [];
    private readonly Button B_Languages = new();
    private bool Updating;
    private bool Laying;
    private ItemInfo? Held;
    /// <summary>True while the box shows the name of the chosen item. It is false as soon as the person types something to search.</summary>
    private bool ShowingChosen = true;

    /// <summary>The entries of the Origin filter, in the order of <see cref="ItemOriginKind"/> (after "All origins").</summary>
    private static readonly string[] OriginNames = ["Base game", "Event", "Bubbly Basin", "Dazzling Decorations"];

    private static readonly string[] PaintNames = ["Any color", "Can be painted", "Can have a pattern", "Cannot be painted"];

    /// <summary>The filter changed, so the list must be built again.</summary>
    public event EventHandler? FilterChanged;
    /// <summary>The person pressed Enter or the Down key in the search box, or the arrow beside it: open the list.</summary>
    public event EventHandler? OpenListRequested;
    /// <summary>The chosen item changed, by the person or by the program.</summary>
    public event EventHandler? ChosenChanged;

    /// <summary>The item that is chosen (and that will be applied), or null when none is.</summary>
    public ItemInfo? Chosen => Held;

    /// <summary>What the person typed to search. Empty while the box only shows the name of the chosen item.</summary>
    private string Query => ShowingChosen ? string.Empty : TB_Search.Text;

    /// <summary>The person typed something and has not picked a result yet.</summary>
    public bool HasPendingText => Query.Trim().Length != 0;

    public bool Active => Query.Trim().Length != 0 || CB_Category.SelectedIndex > 0 || CB_Paint.SelectedIndex > 0 || CB_Favorite.SelectedIndex > 0 || CB_Origin.SelectedIndex > 0;

    private int SelectedFavorite => CB_Favorite.SelectedIndex > 0 && CB_Favorite.SelectedIndex <= FavoriteGroups.Length ? FavoriteGroups[CB_Favorite.SelectedIndex - 1] : -1;

    public ItemSearchBar()
    {
        Size = new Size(352, BarHeight);
        TB_Search.Font = new Font(Font.FontFamily, Font.Size + 1f);
        TB_Search.TextChanged += (_, _) =>
        {
            if (Updating)
                return;
            ShowingChosen = false;
            Typing = TB_Search.Focused;
            Raise();
            Typing = false;
        };
        // Clicking in the box selects the name, so that typing replaces it.
        TB_Search.GotFocus += (_, _) => BeginInvoke(new Action(() =>
        {
            if (ShowingChosen && TB_Search.Focused)
                TB_Search.SelectAll();
        }));
        TB_Search.MouseUp += (_, _) =>
        {
            if (ShowingChosen && TB_Search.SelectionLength == 0)
                TB_Search.SelectAll();
        };
        TB_Search.Leave += (_, _) => BeginInvoke(new Action(() =>
        {
            // Clicking the scroll bar of the list moves the focus to it for a moment: that must not close it.
            if (Results != null && (Results.Focused || MouseButtons != MouseButtons.None && Popup is { Visible: true } && Popup.Bounds.Contains(Cursor.Position) || Popup is { Visible: true } && Popup.Bounds.Contains(Cursor.Position)))
                return;
            HideResults();
            // Everything was erased and the person went elsewhere: the box shows the chosen item again.
            if (!ShowingChosen && TB_Search.Text.Length == 0)
                ShowChosenName();
        }));
        TB_Search.KeyDown += TB_Search_KeyDown;
        B_Arrow.Text = "\u25BE";
        B_Arrow.UseVisualStyleBackColor = true;
        B_Arrow.TabStop = false;
        B_Arrow.MouseDown += (_, _) => ListWasOpen = ResultsVisible;
        B_Arrow.Click += (_, _) =>
        {
            if (ListWasOpen)
            {
                HideResults();
                return;
            }
            TB_Search.Focus();
            OpenListRequested?.Invoke(this, EventArgs.Empty);
        };
        CB_Category.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Category.SelectedIndexChanged += (_, _) => Raise();
        CB_Favorite.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Favorite.SelectedIndexChanged += (_, _) =>
        {
            Card.ActiveGroup = SelectedFavorite;
            Raise();
        };
        CB_Paint.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Paint.SelectedIndexChanged += (_, _) => Raise();
        CB_Origin.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Origin.SelectedIndexChanged += (_, _) => Raise();
        Card.ChipClicked += group =>
        {
            // Clicking a group of the item filters the list by it; clicking it again takes the filter off.
            var at = Array.IndexOf(FavoriteGroups, group);
            if (at < 0)
                return;
            CB_Favorite.SelectedIndex = CB_Favorite.SelectedIndex == at + 1 ? 0 : at + 1;
            // Show the items of the group right away.
            if (CB_Favorite.SelectedIndex > 0)
            {
                TB_Search.Focus();
                OpenListRequested?.Invoke(this, EventArgs.Empty);
            }
            else
                HideResults();
        };
        B_Languages.Click += B_Languages_Click;
        B_Languages.UseVisualStyleBackColor = true;
        Controls.AddRange([Pic, TB_Search, B_Arrow, CB_Category, CB_Favorite, CB_Paint, B_Languages, CB_Origin, Card]);
        RefreshLanguage();
        LanguagesChanged += OnLanguagesChanged;
        LayoutAll();
    }

    private bool ListWasOpen;

    /// <summary>Chooses an item (null for none). The box then shows its name and the picture shows the item.</summary>
    public void SetChosen(ItemInfo? item)
    {
        var changed = item?.Value != Held?.Value || (item == null) != (Held == null);
        Held = item;
        Pic.Picture = item == null ? null : ItemSprite.GetItemSprite(item.Value);
        Card.SetItem(item);
        LayoutAll();
        ShowChosenName();
        if (changed)
            ChosenChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Puts the name of the chosen item in the box, dropping whatever was typed to search.</summary>
    private void ShowChosenName()
    {
        var hadQuery = HasPendingText;
        Updating = true;
        TB_Search.Text = (Held is null || Held.Value == 0) ? string.Empty : Held.Display;
        Updating = false;
        ShowingChosen = true;
        if (TB_Search.Focused)
            TB_Search.SelectAll();
        if (hadQuery)
            Raise();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            LanguagesChanged -= OnLanguagesChanged;
            if (Clicks != null)
                Application.RemoveMessageFilter(Clicks);
            Popup?.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>The languages the search looks in were changed in one of the bars, so every bar updates.</summary>
    private static event EventHandler? LanguagesChanged;

    private void OnLanguagesChanged(object? sender, EventArgs e)
    {
        UpdateLanguageButton();
        if (Active)
            Raise();
    }

    private static readonly string[] LanguageOrder = ["en", "pt", "de", "es", "fr", "it", "jp", "ko", "zhs", "zht"];

    private static bool IsOn(string code) => code == GameInfo.CurrentLanguage || ItemSearch.EnabledLanguages == null || ItemSearch.EnabledLanguages.Contains(code);

    private void UpdateLanguageButton()
    {
        var on = LanguageOrder.Count(IsOn);
        B_Languages.Text = $"{Loc.T("Languages")} {on}/{LanguageOrder.Length} \u25BE";
    }

    /// <summary>Places the picture, the search box and the three filters, whatever the screen scaling is.</summary>
    /// <summary>The narrowest this bar can be without cutting the words of its boxes: two columns, each as wide as the longest text of any box.</summary>
    public int RequiredWidth
    {
        get
        {
            int Widest(ComboBox box)
            {
                var widest = 0;
                foreach (var entry in box.Items)
                    widest = Math.Max(widest, TextRenderer.MeasureText(entry?.ToString() ?? string.Empty, box.Font).Width);
                return widest;
            }
            var half = Math.Max(Math.Max(Math.Max(Widest(CB_Category), Widest(CB_Favorite)), Widest(CB_Paint)), Widest(CB_Origin)) + SystemInformation.VerticalScrollBarWidth + 14;
            half = Math.Max(half, TextRenderer.MeasureText(B_Languages.Text, B_Languages.Font).Width + 24);
            var required = (2 * half) + 4;
            if (SideLabel != null)
            {
                // The picture is centered, so the amount next to it needs the same room on both sides of it.
                var scale = DeviceDpi / 96f;
                var column = Math.Max(TextRenderer.MeasureText(SideLabel.Text, SideLabel.Font).Width + 4, SideBoxWidth());
                required = Math.Max(required, (int)(104 * scale) + (2 * (column + (int)(8 * scale))));
            }
            return required;
        }
    }

    private Label? SideLabel;
    private NumericUpDown? SideBox;

    /// <summary>
    /// Takes the "Amount" label and box of the screen to sit right next to the picture of the item (label over box). The box is only as
    /// wide as the biggest amount needs.
    /// </summary>
    public void HostAmount(Label label, NumericUpDown box)
    {
        SideLabel = label;
        SideBox = box;
        label.Parent?.Controls.Remove(label);
        box.Parent?.Controls.Remove(box);
        label.AutoSize = true;
        label.SizeChanged += (_, _) => LayoutAll();
        Controls.Add(label);
        Controls.Add(box);
        LayoutAll();
    }

    private int SideBoxWidth()
    {
        var digits = SideBox == null ? 2 : Math.Max(2, SideBox.Maximum.ToString().Length);
        return TextRenderer.MeasureText(new string('9', digits), SideBox?.Font ?? Font).Width + SystemInformation.VerticalScrollBarWidth + (int)(14 * DeviceDpi / 96f);
    }

    private void LayoutAll()
    {
        if (Laying)
            return;
        Laying = true;
        try
        {
            var scale = DeviceDpi / 96f;
            var gap = (int)(8 * scale);
            var width = Math.Max(ClientSize.Width, (int)(200 * scale));
            var icon = (int)(104 * scale);
            Pic.SetBounds((width - icon) / 2, 0, icon, icon);
            if (SideLabel != null && SideBox != null)
            {
                SideBox.Width = SideBoxWidth();
                var column = Pic.Right + gap;
                var between = (int)(2 * scale);
                var total = SideLabel.Height + between + SideBox.Height;
                var top = Math.Max(0, icon - (int)(8 * scale) - total);
                SideLabel.Location = new Point(column, top);
                SideBox.Location = new Point(column, top + SideLabel.Height + between);
            }
            var arrow = (int)(30 * scale);
            var y = icon + gap;
            TB_Search.SetBounds(0, y, width - arrow - 2, TB_Search.Height);
            B_Arrow.SetBounds(width - arrow, y - 1, arrow, TB_Search.Height + 2);
            y = Math.Max(TB_Search.Bottom, B_Arrow.Bottom) + gap;
            var half = (width - 4) / 2;
            CB_Category.SetBounds(0, y, half, CB_Category.Height);
            CB_Favorite.SetBounds(half + 4, y, width - half - 4, CB_Category.Height);
            y = CB_Category.Bottom + 4;
            CB_Paint.SetBounds(0, y, half, CB_Category.Height);
            B_Languages.SetBounds(half + 4, y - 1, width - half - 4, CB_Category.Height + 2);
            y = CB_Paint.Bottom + 4;
            CB_Origin.SetBounds(0, y, width, CB_Category.Height);
            var bottom = CB_Origin.Bottom + 1;
            if (Card.HasItem)
            {
                Card.SetBounds(0, bottom + gap, width, Card.PreferredHeight(width));
                Card.Visible = true;
                bottom = Card.Bottom;
            }
            else
            {
                Card.Visible = false;
            }
            Height = bottom;
        }
        finally { Laying = false; }
    }

    private void B_Languages_Click(object? sender, EventArgs e)
    {
        var menu = new ContextMenuStrip();
        var items = new List<ToolStripMenuItem>();
        foreach (var code in LanguageOrder)
        {
            var onScreen = code == GameInfo.CurrentLanguage;
            var item = new ToolStripMenuItem(Loc.T(LanguageName(code)) + (onScreen ? " (" + Loc.T("on screen") + ")" : string.Empty))
            {
                Checked = IsOn(code),
                Enabled = !onScreen,
                Tag = code,
            };
            item.Click += (_, _) =>
            {
                var set = LanguageOrder.Where(IsOn).ToHashSet();
                if (!set.Remove(code))
                    set.Add(code);
                SetLanguages(set);
                foreach (var other in items)
                    other.Checked = IsOn((string)other.Tag!);
            };
            items.Add(item);
        }
        var all = new ToolStripMenuItem(Loc.T("Select all"));
        all.Click += (_, _) =>
        {
            SetLanguages(LanguageOrder.ToHashSet());
            foreach (var other in items)
                other.Checked = IsOn((string)other.Tag!);
        };
        var only = new ToolStripMenuItem(Loc.T("Only the language on screen"));
        only.Click += (_, _) =>
        {
            SetLanguages([]);
            foreach (var other in items)
                other.Checked = IsOn((string)other.Tag!);
        };
        menu.Items.AddRange(items.ToArray());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(all);
        menu.Items.Add(only);
        // Keep the list open while the person ticks several languages.
        menu.Closing += (_, args) =>
        {
            if (args.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
                args.Cancel = true;
        };
        menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(B_Languages, new Point(0, B_Languages.Height));
    }

    /// <summary>Sets the languages (besides the one on screen) that the search looks in, and remembers them.</summary>
    private static void SetLanguages(HashSet<string> chosen)
    {
        chosen.Remove(GameInfo.CurrentLanguage);
        var everyone = LanguageOrder.Where(z => z != GameInfo.CurrentLanguage).All(chosen.Contains);
        ItemSearch.EnabledLanguages = everyone ? null : chosen;
        AppSettings.Save();
        LanguagesChanged?.Invoke(null, EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutAll();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        LayoutAll();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        LayoutAll();
    }

    private void Raise()
    {
        if (!Updating)
            FilterChanged?.Invoke(this, EventArgs.Empty);
    }

    private void TB_Search_KeyDown(object? sender, KeyEventArgs e)
    {
        if (ResultsVisible)
        {
            var step = e.KeyCode switch { Keys.Down => 1, Keys.Up => -1, Keys.PageDown => 8, Keys.PageUp => -8, _ => 0 };
            if (step != 0)
            {
                e.Handled = e.SuppressKeyPress = true;
                MoveSelection(step);
                return;
            }
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = e.SuppressKeyPress = true;
                PickSelected();
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = e.SuppressKeyPress = true;
                HideResults();
                return;
            }
        }
        if (e.KeyCode is Keys.Enter or Keys.Down)
        {
            e.Handled = e.SuppressKeyPress = true;
            OpenListRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (e.KeyCode == Keys.Escape && !ShowingChosen)
        {
            // Give up the search: the box goes back to the name of the chosen item.
            e.Handled = e.SuppressKeyPress = true;
            ShowChosenName();
        }
    }

    // ---- The list of results that opens under the bar while the person types -------------------------------

    private ToolStripDropDown? Popup;
    private ToolStripControlHost? ResultsHost;
    private Panel? Holder;
    private Panel? Header;
    private readonly Label[] ModeLabels = [new(), new(), new()];
    private IReadOnlyList<ItemInfo> LastList = [];
    private Font? BoldFont;
    private ListBox? Results;
    private ClickFilter? Clicks;
    private bool Typing;
    private const int MaxRows = 9;

    public bool ResultsVisible => Popup is { Visible: true };

    /// <summary>
    /// Shows the results under the bar while the person types (or keeps an open list up to date).
    /// Nothing is chosen for the person: the first row is only highlighted until they press Enter or click.
    /// </summary>
    public void UpdateResults(IReadOnlyList<ItemInfo> list, bool force = false)
    {
        if (!force && !Typing && !ResultsVisible)
            return;
        if (!force && !Active)
        {
            HideResults();
            return;
        }
        LastList = list;
        var rows = list.Where(z => z.Value != 0).ToArray();
        EnsurePopup();
        var results = Results!;
        var display = rows.Length == 0 ? new List<object> { Loc.T("No items found") } : BuildDisplay(rows);
        results.BeginUpdate();
        results.Items.Clear();
        results.Items.AddRange(display.ToArray());
        var start = Math.Max(display.FindIndex(z => z is ItemInfo), -1);
        var held = Held;
        if (force && !HasPendingText && held != null)
        {
            var at = display.FindIndex(z => z is ItemInfo info && info.Value == held.Value);
            if (at >= 0)
                start = at;
        }
        results.SelectedIndex = start;
        results.EndUpdate();
        var scale = DeviceDpi / 96f;
        results.ItemHeight = (int)(30 * scale);
        UpdateModeLabels();
        // The list is as wide as the names need, but it always stays inside the window: its right edge lines up with the
        // right edge of the bar, and it grows to the left, over the slot list, when there is not enough room.
        var limit = FindForm()?.Bounds ?? Screen.FromControl(this).WorkingArea;
        var margin = (int)(6 * scale);
        var width = Math.Min((int)(520 * scale), limit.Width - 2 * margin);
        var barRight = PointToScreen(new Point(Width, 0)).X;
        var left = Math.Max(limit.Left + margin, barRight - width);
        width = Math.Max(Math.Min(width, limit.Right - margin - left), (int)(200 * scale));
        var top = TB_Search.PointToScreen(new Point(0, TB_Search.Height + 2)).Y;
        var header = (int)(28 * scale);
        Header!.SetBounds(0, 0, width, header);
        results.SetBounds(0, header, width, Math.Min(Math.Max(display.Count, 1), MaxRows) * results.ItemHeight + 4);
        Holder!.Size = new Size(width, header + results.Height);
        ResultsHost!.Size = Holder.Size;
        if (!Popup!.Visible)
        {
            Popup.Show(new Point(left, top));
            Application.AddMessageFilter(Clicks!);
        }
        else
            Popup.Location = new Point(left, top);
    }

    /// <summary>Opens the results on purpose (Enter or the Down key in the empty box).</summary>
    public void ShowResults(IReadOnlyList<ItemInfo> list) => UpdateResults(list, true);

    public void HideResults()
    {
        if (Popup is { Visible: true })
            Popup.Close(ToolStripDropDownCloseReason.CloseCalled);
    }

    private void EnsurePopup()
    {
        if (Popup != null)
            return;
        var list = new ListBox
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Font,
        };
        Results = list;
        // The typing always goes to the search box, also after the list was scrolled with its scroll bar.
        // While the mouse button is still down (dragging the scroll bar) the focus stays where it is, so the drag is not broken.
        void GiveFocusBack()
        {
            if (ResultsVisible && MouseButtons == MouseButtons.None && !TB_Search.Focused)
                TB_Search.Focus();
        }
        list.GotFocus += (_, _) => BeginInvoke(new Action(GiveFocusBack));
        list.MouseCaptureChanged += (_, _) => BeginInvoke(new Action(GiveFocusBack));
        list.MouseUp += (_, _) => BeginInvoke(new Action(GiveFocusBack));
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0)
                return;
            if (list.Items[e.Index] is ItemInfo item)
            {
                DrawRow(e, item, e.Font ?? Font);
                return;
            }
            if (list.Items[e.Index] is GroupHeader group)
            {
                DrawHeaderRow(e, group);
                return;
            }
            e.DrawBackground();
            TextRenderer.DrawText(e.Graphics, list.Items[e.Index]?.ToString(), e.Font ?? Font, e.Bounds, SystemColors.GrayText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        list.MouseMove += (_, e) =>
        {
            var index = list.IndexFromPoint(e.Location);
            if (index >= 0 && index != list.SelectedIndex && list.Items[index] is ItemInfo)
                list.SelectedIndex = index;
        };
        list.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;
            var index = list.IndexFromPoint(e.Location);
            if (index >= 0 && list.Items[index] is ItemInfo)
            {
                list.SelectedIndex = index;
                PickSelected();
            }
        };
        Header = new Panel { BackColor = SystemColors.Control, BorderStyle = BorderStyle.FixedSingle, TabStop = false };
        var caption = new Label { Text = Loc.T("Group by:"), AutoSize = true, ForeColor = SystemColors.GrayText, Tag = "caption" };
        Header.Controls.Add(caption);
        for (int i = 0; i < ModeLabels.Length; i++)
        {
            var mode = i;
            var label = ModeLabels[i];
            label.AutoSize = true;
            label.Cursor = Cursors.Hand;
            label.Click += (_, _) =>
            {
                if (AppSettings.GroupMode == mode)
                    return;
                AppSettings.GroupMode = mode;
                AppSettings.Save();
                UpdateResults(LastList, true);
            };
            Header.Controls.Add(label);
        }
        Header.Resize += (_, _) => PlaceModeLabels();
        Holder = new Panel { TabStop = false };
        Holder.Controls.Add(list);
        Holder.Controls.Add(Header);
        Theme.Apply(Holder);
        ResultsHost = new ToolStripControlHost(Holder) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false };
        Popup = new ToolStripDropDown { Padding = Padding.Empty, DropShadowEnabled = true, AutoClose = false };
        Popup.Items.Add(ResultsHost);
        var clicks = new ClickFilter(this);
        Clicks = clicks;
        Popup.Closed += (_, _) => Application.RemoveMessageFilter(clicks);
        var form = FindForm();
        if (form != null)
        {
            form.Deactivate += (_, _) =>
            {
                // Pressing the mouse on the list (its scroll bar, for example) can make the window lose the focus for a moment: that must not close it.
                if (MouseButtons != MouseButtons.None && Popup is { Visible: true } open && open.Bounds.Contains(Cursor.Position))
                    return;
                HideResults();
            };
            form.LocationChanged += (_, _) => HideResults();
            form.SizeChanged += (_, _) => HideResults();
        }
    }

    // ---- Grouping of the results ---------------------------------------------------------------------------

    /// <summary>A title in the grouped list (not an item): the group name and how many items it has.</summary>
    private sealed record GroupHeader(string Text, int Count);

    private List<object> BuildDisplay(ItemInfo[] rows)
    {
        var result = new List<object>(rows.Length + 64);
        var mode = AppSettings.GroupMode;
        if (mode == 1)
        {
            var only = SelectedFavorite;
            var groups = new Dictionary<int, List<ItemInfo>>();
            foreach (var item in rows)
            {
                var ids = ItemFavorites.GroupsOf(item.Value);
                if (ids.Count == 0)
                {
                    Add(groups, -1, item);
                    continue;
                }
                foreach (var g in ids)
                    if (only < 0 || g == only)
                        Add(groups, g, item);
            }
            var language = GameInfo.CurrentLanguage;
            foreach (var key in groups.Keys.OrderBy(z => z < 0 ? 1 : 0).ThenBy(z => z < 0 ? string.Empty : ItemFavorites.GroupName(z, language), StringComparer.CurrentCultureIgnoreCase))
                Append(result, key < 0 ? Loc.T("No favorite data") : ItemFavorites.GroupName(key, language), groups[key]);
        }
        else if (mode == 2)
        {
            var groups = new Dictionary<int, List<ItemInfo>>();
            foreach (var item in rows)
                Add(groups, ItemCategories.Of(item.Value), item);
            foreach (var key in groups.Keys.OrderBy(z => z < 0 ? int.MaxValue : z))
                Append(result, key < 0 ? Loc.T("No category") : Loc.T(ItemCategories.All[key]), groups[key]);
        }
        else
        {
            result.AddRange(rows);
        }
        return result;

        static void Add(Dictionary<int, List<ItemInfo>> map, int key, ItemInfo item)
        {
            if (!map.TryGetValue(key, out var list))
                map[key] = list = [];
            list.Add(item);
        }

        static void Append(List<object> target, string name, List<ItemInfo> items)
        {
            target.Add(new GroupHeader(name, items.Count));
            target.AddRange(items);
        }
    }

    private void UpdateModeLabels()
    {
        string[] names = [Loc.T("Not grouped"), Loc.T("Favorite"), Loc.T("Category")];
        for (int i = 0; i < ModeLabels.Length; i++)
        {
            var on = AppSettings.GroupMode == i;
            ModeLabels[i].Text = (on ? "\u25C9 " : "\u25CB ") + names[i];
            ModeLabels[i].Font = on ? BoldFont ??= new Font(Font, FontStyle.Bold) : Font;
        }
        if (Header != null)
        {
            foreach (var label in Header.Controls.OfType<Label>().Where(z => z.Tag is "caption"))
                label.Text = Loc.T("Group by:");
            PlaceModeLabels();
        }
    }

    private void PlaceModeLabels()
    {
        if (Header == null)
            return;
        var scale = DeviceDpi / 96f;
        var x = (int)(8 * scale);
        foreach (var control in Header.Controls.Cast<Control>().OrderBy(z => z.Tag is "caption" ? 0 : 1))
        {
            control.Location = new Point(x, Math.Max(0, (Header.ClientSize.Height - control.Height) / 2));
            x += control.Width + (int)(12 * scale);
        }
    }

    private void DrawHeaderRow(DrawItemEventArgs e, GroupHeader header)
    {
        using (var back = new SolidBrush(SystemColors.Control))
            e.Graphics.FillRectangle(back, e.Bounds);
        using var bold = new Font(e.Font ?? Font, FontStyle.Bold);
        const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(e.Graphics, "\u25BC " + header.Text + " (" + header.Count + ")", bold, new Rectangle(e.Bounds.Left + 6, e.Bounds.Top, e.Bounds.Width - 10, e.Bounds.Height), SystemColors.ControlText, Flags);
        using var line = new Pen(SystemColors.ControlDark);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void MoveSelection(int step)
    {
        if (Results == null || Results.Items.Count == 0 || !Results.Items.Cast<object>().Any(z => z is ItemInfo))
            return;
        var last = Results.Items.Count - 1;
        var direction = step > 0 ? 1 : -1;
        var target = Math.Clamp(Results.SelectedIndex + step, 0, last);
        // Group titles cannot be chosen: the selection jumps over them.
        var t = target;
        while (t >= 0 && t <= last && Results.Items[t] is not ItemInfo)
            t += direction;
        if (t < 0 || t > last)
        {
            t = target;
            while (t >= 0 && t <= last && Results.Items[t] is not ItemInfo)
                t -= direction;
        }
        if (t < 0 || t > last)
            return;
        Results.SelectedIndex = t;
        // Keep the title of the group in view when going up to its first item.
        if (t > 0 && Results.Items[t - 1] is GroupHeader && Results.TopIndex > t - 1)
            Results.TopIndex = t - 1;
    }

    private void PickSelected()
    {
        if (Results?.SelectedItem is not ItemInfo item)
            return;
        HideResults();
        SetChosen(item);
        // The name is back in the box and the search is over, so the list goes back to what the filters let through.
        TB_Search.Focus();
    }

    /// <summary>Closes the results when the mouse is pressed anywhere outside them and outside the search box.</summary>
    private sealed class ClickFilter(ItemSearchBar bar) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            // Left, right and middle buttons, in the window and outside it (the frame, the title bar).
            if (m.Msg is 0x201 or 0x204 or 0x207 or 0x0A1 or 0x0A4 or 0x0A7 && bar.Popup is { Visible: true } popup)
            {
                var point = Cursor.Position;
                if (!popup.Bounds.Contains(point)
                    && !bar.TB_Search.RectangleToScreen(bar.TB_Search.ClientRectangle).Contains(point)
                    && !bar.B_Arrow.RectangleToScreen(bar.B_Arrow.ClientRectangle).Contains(point))
                    bar.HideResults();
            }
            return false;
        }
    }

    /// <summary>Rebuilds the texts in the current interface language, keeping what was chosen.</summary>
    public void RefreshLanguage()
    {
        Updating = true;
        var category = Math.Max(CB_Category.SelectedIndex, 0);
        var paint = Math.Max(CB_Paint.SelectedIndex, 0);
        CB_Category.Items.Clear();
        CB_Category.Items.Add(Loc.T("All categories"));
        foreach (var name in ItemCategories.All)
            CB_Category.Items.Add(Loc.T(name));
        CB_Category.SelectedIndex = category;
        CB_Paint.Items.Clear();
        foreach (var name in PaintNames)
            CB_Paint.Items.Add(Loc.T(name));
        CB_Paint.SelectedIndex = paint;
        var origin = Math.Max(CB_Origin.SelectedIndex, 0);
        CB_Origin.Items.Clear();
        CB_Origin.Items.Add(Loc.T("All origins"));
        foreach (var name in OriginNames)
            CB_Origin.Items.Add(Loc.T(name));
        CB_Origin.SelectedIndex = origin;
        var group = SelectedFavorite;
        FavoriteGroups = ItemFavorites.AllGroups.OrderBy(z => ItemFavorites.GroupName(z, GameInfo.CurrentLanguage), StringComparer.CurrentCultureIgnoreCase).ToArray();
        CB_Favorite.Items.Clear();
        CB_Favorite.Items.Add(Loc.T("All favorites"));
        foreach (var g in FavoriteGroups)
            CB_Favorite.Items.Add(ItemFavorites.GroupName(g, GameInfo.CurrentLanguage));
        var again = Array.IndexOf(FavoriteGroups, group);
        CB_Favorite.SelectedIndex = again + 1;
        Card.ActiveGroup = group;
        Card.SetItem(Held);
        TB_Search.PlaceholderText = Loc.T("Search");
        UpdateLanguageButton();
        Updating = false;
        LayoutAll();
    }

    /// <summary>Clears the search and the filters; the box goes back to the name of the chosen item.</summary>
    public void Clear(bool notify)
    {
        Updating = true;
        CB_Category.SelectedIndex = 0;
        CB_Paint.SelectedIndex = 0;
        CB_Favorite.SelectedIndex = 0;
        CB_Origin.SelectedIndex = 0;
        Updating = false;
        var hadQuery = HasPendingText;
        ShowChosenName();
        if (notify && !hadQuery)
            Raise();
    }

    private static string[] CategoryTexts()
    {
        return ItemCategories.All.Select(z => ItemSearch.Fold(z + " " + Loc.T(z))).ToArray();
    }

    /// <summary>The items that match, best first. The empty item always stays at the top.</summary>
    public ItemInfo[] Filter(IEnumerable<ItemInfo> items)
        => ItemSearch.Filter(items, Query, CB_Category.SelectedIndex - 1, CB_Paint.SelectedIndex, CategoryTexts(), Notes, SelectedFavorite, CB_Origin.SelectedIndex - 1);

    private static string LanguageName(string code) => code switch
    {
        "en" => "English",
        "pt" => "Portuguese",
        "de" => "German",
        "es" => "Spanish",
        "fr" => "French",
        "it" => "Italian",
        "jp" => "Japanese",
        "ko" => "Korean",
        "zhs" => "Chinese (Simplified)",
        "zht" => "Chinese (Traditional)",
        _ => code,
    };

    /// <summary>Why an item showed up when it was found by a name in another language, like "German: Reife Karotte". Empty otherwise.</summary>
    public string NoteText(ushort id)
        => Notes.TryGetValue(id, out var note) ? Loc.T(LanguageName(note.Language)) + ": " + note.Name : string.Empty;

    private readonly Dictionary<ushort, (string Language, string Name)> Notes = [];

    /// <summary>Forgets the notes (when the search is cleared).</summary>
    public void ClearNotes() => Notes.Clear();

    /// <summary>Draws one row of the list of results: picture, name, and the note about another language (gray). The category is not drawn here, but it still works in the search.</summary>
    private void DrawRow(DrawItemEventArgs e, ItemInfo item, Font font)
    {
        e.DrawBackground();
        var gray = (e.State & DrawItemState.Selected) != 0 ? e.ForeColor : SystemColors.GrayText;
        var size = e.Bounds.Height - 4;
        var image = ItemSprite.GetItemSprite(item.Value);
        if (image != null)
            e.Graphics.DrawImage(image, ImageLimit.Fit(image.Size, new Rectangle(e.Bounds.Left + 2, e.Bounds.Top + 2, size, size)));
        var left = e.Bounds.Left + size + 6;
        var right = e.Bounds.Right - 4;
        const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        var nameWidth = Math.Min(TextRenderer.MeasureText(e.Graphics, item.Display, font, new Size(int.MaxValue, e.Bounds.Height), Flags).Width + 6, Math.Max(0, right - left));
        TextRenderer.DrawText(e.Graphics, item.Display, font, new Rectangle(left, e.Bounds.Top, Math.Max(0, right - left), e.Bounds.Height), e.ForeColor, Flags);
        var note = (e.State & DrawItemState.ComboBoxEdit) == 0 ? NoteText(item.Value) : string.Empty;
        if (note.Length != 0 && right - left - nameWidth > 40)
            TextRenderer.DrawText(e.Graphics, "(" + note + ")", font, new Rectangle(left + nameWidth, e.Bounds.Top, right - left - nameWidth, e.Bounds.Height), gray, Flags);
        e.DrawFocusRectangle();
    }

    /// <summary>The category of an item in the current language, or an empty text.</summary>
    public static string CategoryLabel(ushort id)
    {
        var c = ItemCategories.Of(id);
        return c < 0 ? string.Empty : Loc.T(ItemCategories.All[c]);
    }

    /// <summary>
    /// The card under the filters: name and category of the chosen item, its official description, and the Pokémon-favorite groups
    /// it belongs to, as little buttons that filter the list.
    /// </summary>
    private sealed class InfoCard : Control
    {
        private ItemInfo? item;
        private string category = string.Empty;
        private string description = string.Empty;
        private string note = string.Empty;
        private int[] groups = [];
        private readonly List<(Rectangle Bounds, int Group)> chips = [];
        private int hover = -1;

        public event Action<int>? ChipClicked;

        /// <summary>The group the list is filtered by, drawn highlighted (-1 for none).</summary>
        public int ActiveGroup
        {
            get => active;
            set
            {
                active = value;
                Invalidate();
            }
        }

        private int active = -1;

        public bool HasItem => item is { Value: not 0 };

        public InfoCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Visible = false;
        }

        public void SetItem(ItemInfo? value)
        {
            item = value;
            if (!HasItem)
            {
                Invalidate();
                return;
            }
            var id = value!.Value;
            category = CategoryLabel(id);
            description = ItemFavorites.Description(id, GameInfo.CurrentLanguage, out var used);
            note = used != GameInfo.CurrentLanguage && description.Length != 0 ? Loc.F("Description in {0}", Loc.T(LanguageName(used))) : string.Empty;
            groups = ItemFavorites.GroupsOf(id).OrderBy(z => ItemFavorites.GroupName(z, GameInfo.CurrentLanguage), StringComparer.CurrentCultureIgnoreCase).ToArray();
            Invalidate();
        }

        private const TextFormatFlags Line = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        private const TextFormatFlags Wrap = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;

        public int PreferredHeight(int width) => Measure(width, null);

        /// <summary>Lays the card out for a width and returns its height; with a graphics it also draws it.</summary>
        private int Measure(int width, Graphics? g)
        {
            var scale = DeviceDpi / 96f;
            var pad = (int)(8 * scale);
            var inner = Math.Max(width - 2 * pad, 50);
            var y = pad;
            using var bold = new Font(Font, FontStyle.Bold);
            using var italic = new Font(Font, FontStyle.Italic);
            using var small = new Font(Font.FontFamily, Math.Max(Font.Size - 1f, 6f), FontStyle.Bold);
            using var tiny = new Font(Font.FontFamily, Math.Max(Font.Size - 1f, 6f));
            chips.Clear();
            if (g != null)
            {
                using var border = new Pen(SystemColors.ControlDark);
                g.Clear(SystemColors.Window);
                g.DrawRectangle(border, 0, 0, width - 1, Height - 1);
            }

            // Name (left) and category (right).
            var name = item?.Display ?? string.Empty;
            var catWidth = category.Length == 0 ? 0 : TextRenderer.MeasureText(category, tiny, new Size(int.MaxValue, 100), Line).Width + pad;
            var nameHeight = TextRenderer.MeasureText("Ag", bold, new Size(int.MaxValue, 100), Line).Height + 2;
            if (g != null)
            {
                TextRenderer.DrawText(g, name, bold, new Rectangle(pad, y, Math.Max(inner - catWidth, 20), nameHeight), SystemColors.ControlText, Line);
                if (category.Length != 0)
                    TextRenderer.DrawText(g, category, tiny, new Rectangle(pad + inner - catWidth + pad, y, catWidth - pad, nameHeight), SystemColors.GrayText, Line | TextFormatFlags.Right);
            }
            y += nameHeight + (int)(4 * scale);

            // Description.
            if (description.Length != 0)
            {
                var text = "\u201C" + description + "\u201D";
                var size = TextRenderer.MeasureText(text, italic, new Size(inner, int.MaxValue), Wrap);
                if (g != null)
                    TextRenderer.DrawText(g, text, italic, new Rectangle(pad, y, inner, size.Height), SystemColors.ControlText, Wrap);
                y += size.Height + (int)(2 * scale);
                if (note.Length != 0)
                {
                    var h = TextRenderer.MeasureText(note, tiny, new Size(inner, int.MaxValue), Wrap).Height;
                    if (g != null)
                        TextRenderer.DrawText(g, note, tiny, new Rectangle(pad, y, inner, h), SystemColors.GrayText, Wrap);
                    y += h;
                }
                y += (int)(6 * scale);
            }

            // Favorite groups.
            if (g != null)
            {
                using var divider = new Pen(SystemColors.ControlLight);
                g.DrawLine(divider, pad, y, pad + inner, y);
            }
            y += (int)(6 * scale);
            var heading = Loc.T("POKÉMON FAVORITE");
            var headingHeight = TextRenderer.MeasureText(heading, small, new Size(int.MaxValue, 100), Line).Height;
            if (g != null)
                TextRenderer.DrawText(g, heading, small, new Rectangle(pad, y, inner, headingHeight), SystemColors.GrayText, Line);
            y += headingHeight + (int)(4 * scale);
            if (groups.Length == 0)
            {
                var none = Loc.T("No favorite data for this item");
                var h = TextRenderer.MeasureText(none, tiny, new Size(inner, int.MaxValue), Wrap).Height;
                if (g != null)
                    TextRenderer.DrawText(g, none, tiny, new Rectangle(pad, y, inner, h), SystemColors.GrayText, Wrap);
                y += h;
            }
            else
            {
                var x = pad;
                var chipHeight = TextRenderer.MeasureText("Ag", Font, new Size(int.MaxValue, 100), Line).Height + (int)(6 * scale);
                var gap = (int)(6 * scale);
                var language = GameInfo.CurrentLanguage;
                foreach (var group in groups)
                {
                    var text = ItemFavorites.GroupName(group, language);
                    var w = Math.Min(TextRenderer.MeasureText(text, Font, new Size(int.MaxValue, 100), Line).Width + (int)(20 * scale), inner);
                    if (x > pad && x + w > pad + inner)
                    {
                        x = pad;
                        y += chipHeight + gap;
                    }
                    var bounds = new Rectangle(x, y, w, chipHeight);
                    chips.Add((bounds, group));
                    if (g != null)
                        DrawChip(g, bounds, text, group, chips.Count - 1 == hover);
                    x += w + gap;
                }
                y += chipHeight;
            }
            return y + pad;
        }

        private void DrawChip(Graphics g, Rectangle bounds, string text, int group, bool hot)
        {
            var on = group == active;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            var radius = bounds.Height;
            var r = new Rectangle(bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
            path.AddArc(r.Left, r.Top, radius, radius, 90, 180);
            path.AddArc(r.Right - radius, r.Top, radius, radius, 270, 180);
            path.CloseFigure();
            var fill = on || hot ? SystemColors.Highlight : SystemColors.Control;
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using (var pen = new Pen(on ? SystemColors.Highlight : SystemColors.ControlDark))
                g.DrawPath(pen, path);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
            TextRenderer.DrawText(g, text, Font, bounds, on || hot ? SystemColors.HighlightText : SystemColors.ControlText, Line | TextFormatFlags.HorizontalCenter);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (HasItem)
                Measure(Width, e.Graphics);
            else
                e.Graphics.Clear(SystemColors.Window);
        }

        private int ChipAt(Point point)
        {
            for (int i = 0; i < chips.Count; i++)
                if (chips[i].Bounds.Contains(point))
                    return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var at = ChipAt(e.Location);
            if (at != hover)
            {
                hover = at;
                Cursor = at >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1)
            {
                hover = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var at = ChipAt(e.Location);
            if (e.Button == MouseButtons.Left && at >= 0)
                ChipClicked?.Invoke(chips[at].Group);
        }
    }

    /// <summary>The big picture of the chosen item, in a frame. An empty frame when nothing is chosen.</summary>
    private sealed class IconBox : Control
    {
        private Image? picture;

        public IconBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        public Image? Picture
        {
            get => picture;
            set
            {
                picture = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            // No square behind the picture: it is drawn straight on what is behind the box.
            g.Clear(BackColor);
            var scale = DeviceDpi / 96f;
            var pad = (int)(6 * scale);
            var inner = new Rectangle(pad, pad, Width - 2 * pad, Height - 2 * pad);
            if (picture != null)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(picture, ImageLimit.Fit(picture.Size, inner));
                return;
            }
            var hole = (int)(Math.Min(inner.Width, inner.Height) * 0.5);
            using var dashed = new Pen(SystemColors.ControlDark) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            g.DrawRectangle(dashed, inner.Left + (inner.Width - hole) / 2, inner.Top + (inner.Height - hole) / 2, hole, hole);
        }
    }
}
