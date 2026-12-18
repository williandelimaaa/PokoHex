namespace PokoHex.Core;

/// <summary>Display rules for item names. Nothing here touches a save: saves only hold item numbers.</summary>
public static class ItemNameStyle
{
    /// <summary>
    /// Makes the first letter a capital and leaves every other letter as it is, so names that already have capitals
    /// (Pikachu, Poké Ball, Leppa Berry) stay right. A name that starts with a digit is left alone.
    /// </summary>
    public static string CapitalizeFirst(string name)
    {
        for (int i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsLetter(c))
                return char.IsUpper(c) ? name : name[..i] + char.ToUpperInvariant(c) + name[(i + 1)..];
            if (char.IsDigit(c))
                return name;
        }
        return name;
    }
}
