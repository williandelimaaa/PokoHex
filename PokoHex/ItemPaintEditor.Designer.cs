using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PokoHex;

partial class ItemPaintEditor
{
    private IContainer components = null!;
    private PaletteCombo CB_Color1 = null!;
    private PaletteCombo CB_Color2 = null!;
    private PaletteCombo CB_Color3 = null!;
    private ComboBox CB_Pattern = null!;
    private PaletteCombo CB_ColorAll = null!;
    private Label L_Color1 = null!;
    private Label L_Color2 = null!;
    private Label L_Color3 = null!;
    private Label L_Pattern = null!;
    private Label L_ColorAll = null!;
    private Button B_Gallery = null!;
    private ComboBox CB_PaintArea = null!;
    private Panel P_Gallery = null!;
    private FlowLayoutPanel FLP_Swatches = null!;
    private ImageList IL_Swatches = null!;
    private ToolTip Tip = null!;
    private GroupBox GB_Paint = null!;
    private TableLayoutPanel TLP_Paint = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new Container();
        GB_Paint = new GroupBox();
        TLP_Paint = new TableLayoutPanel();
        CB_Color1 = new PaletteCombo();
        CB_Color2 = new PaletteCombo();
        CB_Color3 = new PaletteCombo();
        CB_Pattern = new ComboBox();
        CB_ColorAll = new PaletteCombo { AllColors = true };
        L_Color1 = new Label();
        L_Color2 = new Label();
        L_Color3 = new Label();
        L_Pattern = new Label();
        L_ColorAll = new Label();
        B_Gallery = new Button();
        CB_PaintArea = new ComboBox();
        P_Gallery = new Panel();
        FLP_Swatches = new FlowLayoutPanel();
        IL_Swatches = new ImageList(components);
        Tip = new ToolTip(components);
        SuspendLayout();
        GB_Paint.Text = "Paint";
        GB_Paint.Dock = DockStyle.Top;
        GB_Paint.Height = 292;
        GB_Paint.Padding = new Padding(8);
        TLP_Paint.Dock = DockStyle.Fill;
        TLP_Paint.ColumnCount = 4;
        TLP_Paint.RowCount = 2;
        for (int i = 0; i < 4; i++)
            TLP_Paint.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        // The real heights (they depend on the screen scaling) are set in ApplyHeights.
        TLP_Paint.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        TLP_Paint.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        // Color 1, 2, 3 and the box that puts one color on all the parts, side by side: only the pictures of the colors are shown,
        // and the name of a color appears in a little window when the mouse rests on it.
        var swatches = new[] { CB_Color1, CB_Color2, CB_Color3, CB_ColorAll };
        var captions = new[] { L_Color1, L_Color2, L_Color3, L_ColorAll };
        var captionTexts = new[] { "Color 1", "Color 2", "Color 3", "All" };
        var swatchNames = new[] { "CB_Color1", "CB_Color2", "CB_Color3", "CB_ColorAll" };
        for (int i = 0; i < swatches.Length; i++)
        {
            var caption = captions[i];
            caption.Text = captionTexts[i];
            caption.AutoSize = false;
            caption.Dock = DockStyle.Fill;
            caption.Margin = new Padding(0);
            caption.TextAlign = ContentAlignment.BottomCenter;
            var box = swatches[i];
            box.Name = swatchNames[i];
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(3, 2, 3, 2);
            box.ItemHeight = 36;
            TLP_Paint.Controls.Add(caption, i, 0);
            TLP_Paint.Controls.Add(box, i, 1);
        }
        L_Pattern.Text = "Pattern";
        L_Pattern.AutoSize = false;
        L_Pattern.Dock = DockStyle.Fill;
        L_Pattern.Margin = new Padding(0);
        L_Pattern.TextAlign = ContentAlignment.MiddleLeft;
        CB_Pattern.Name = "CB_Pattern";
        CB_Pattern.Dock = DockStyle.None;
        CB_Pattern.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_Pattern.DrawMode = DrawMode.OwnerDrawFixed;
        CB_Pattern.ItemHeight = 28;
        CB_Pattern.IntegralHeight = false;
        CB_Pattern.DropDownHeight = 320;
        CB_Pattern.DrawItem += CB_Paint_DrawItem;
        // The pattern box is no longer on the screen; it only keeps the pattern the item already has, so it is not lost when the colors are applied.
        CB_Pattern.Visible = false;
        CB_ColorAll.SelectedIndexChanged += CB_ColorAll_SelectedIndexChanged;
        CB_Pattern.SelectedIndexChanged += CB_Pattern_SelectedIndexChanged;
        CB_Color1.SelectedIndexChanged += CB_Color_SelectedIndexChanged;
        CB_Color2.SelectedIndexChanged += CB_Color_SelectedIndexChanged;
        CB_Color3.SelectedIndexChanged += CB_Color_SelectedIndexChanged;
        B_Gallery.Text = "Gallery";
        B_Gallery.Dock = DockStyle.Bottom;
        B_Gallery.Height = 28;
        B_Gallery.Click += B_Gallery_Click;
        IL_Swatches.ImageSize = new Size(40, 40);
        IL_Swatches.ColorDepth = ColorDepth.Depth32Bit;
        CB_PaintArea.Dock = DockStyle.Top;
        CB_PaintArea.DropDownStyle = ComboBoxStyle.DropDownList;
        CB_PaintArea.SelectedIndexChanged += CB_PaintArea_SelectedIndexChanged;
        FLP_Swatches.Dock = DockStyle.Fill;
        FLP_Swatches.AutoScroll = true;
        P_Gallery.Dock = DockStyle.Fill;
        P_Gallery.Padding = new Padding(8);
        P_Gallery.Visible = false;
        P_Gallery.Controls.Add(FLP_Swatches);
        P_Gallery.Controls.Add(CB_PaintArea);
        GB_Paint.Controls.Add(TLP_Paint);
        // Kept inside the group (it needs a parent to hold its list), but hidden.
        GB_Paint.Controls.Add(CB_Pattern);
        Controls.Add(P_Gallery);
        Controls.Add(GB_Paint);
        Size = new Size(352, 240);
        Visible = false;
        ResumeLayout(false);
    }
}
