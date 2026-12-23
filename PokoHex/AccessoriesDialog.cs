using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// What one resident wears (3.0.0 saves): a list of the places the Pokémon has, each with a menu of the accessories that fit there.
/// Nothing is written until OK is pressed.
/// </summary>
public sealed class AccessoriesDialog : Form
{
    private sealed record Row(AccessorySlot Place, ComboBox Box, int[] Numbers, int Current);

    private readonly ResidentAccessories Data;
    private readonly int Resident;
    private readonly List<Row> Rows = [];

    public AccessoriesDialog(ResidentAccessories data, int resident, string name)
    {
        Data = data;
        Resident = resident;
        Icon = Branding.WindowIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        Padding = new Padding(16);

        var note = new Label
        {
            Text = "Experimental: where this is kept in the save was found by another project and has not been tested in the game yet. Make a backup first.",
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 52,
        };
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Padding = new Padding(0, 8, 0, 8),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0),
        };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(110, 32), Margin = new Padding(6, 3, 0, 3) };
        var ok = new Button { Text = "OK", Size = new Size(110, 32), Margin = new Padding(6, 3, 0, 3) };
        var clear = new Button { Text = "Take all off", Size = new Size(150, 32), Margin = new Padding(6, 3, 0, 3) };
        ok.Click += (_, _) => Apply();
        clear.Click += (_, _) =>
        {
            foreach (var row in Rows)
                row.Box.SelectedIndex = 0;
        };
        buttons.Controls.AddRange([cancel, ok, clear]);
        AcceptButton = ok;
        CancelButton = cancel;

        foreach (var place in AccessoryInfo.GetSlots(resident))
        {
            var current = data.Get(resident, place.Slot).Number;
            var numbers = AccessoryInfo.GetChoices(place.Part).OrderBy(AccessoryInfo.GetName, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (current != 0 && !numbers.Contains(current))
                numbers.Add(current);
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 3), MaxDropDownItems = 16 };
            box.Items.Add("(Nothing)");
            foreach (var number in numbers)
                box.Items.Add(AccessoryInfo.GetName(number));
            box.SelectedIndex = current == 0 ? 0 : numbers.IndexOf(current) + 1;
            var label = new Label
            {
                Text = AccessoryInfo.GetPartName(place.Part),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 16, 6),
                UseMnemonic = false,
            };
            table.RowCount++;
            table.Controls.Add(label, 0, table.RowCount - 1);
            table.Controls.Add(box, 1, table.RowCount - 1);
            Rows.Add(new Row(place, box, [.. numbers], current));
        }
        // Added in this order so that the buttons sit at the bottom, the note on top and the table fills the middle.
        Controls.Add(table);
        Controls.Add(buttons);
        Controls.Add(note);
        Theme.Apply(this);
        Loc.Apply(this);
        Text = Loc.F("{0}: accessories", name);
        foreach (var row in Rows)
            row.Box.Items[0] = Loc.T("(Nothing)");
        ClientSize = new Size(Math.Max(560, table.PreferredSize.Width + 32), note.Height + table.PreferredSize.Height + buttons.PreferredSize.Height + 40);
    }

    private void Apply()
    {
        foreach (var row in Rows)
        {
            var number = row.Box.SelectedIndex <= 0 ? 0 : row.Numbers[row.Box.SelectedIndex - 1];
            if (number != row.Current)
                Data.Set(Resident, row.Place.Slot, number);
        }
        DialogResult = DialogResult.OK;
    }
}
