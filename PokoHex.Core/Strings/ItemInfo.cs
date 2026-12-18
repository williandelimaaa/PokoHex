namespace PokoHex.Core;

public sealed record ItemInfo(ushort Value, string Text)
{
    private static readonly ushort[] ItemMenuIcons = ResourceUtil.GetBinaryResourceAsUshort("item_menuicon.bin");

    /// <summary>What lists and boxes show for the item: just the name. The number is still searchable, but not shown.</summary>
    public string Display => Text;

    public static ushort GetMenuIcon(ushort id) => id < ItemMenuIcons.Length ? ItemMenuIcons[id] : (ushort)0;
}
