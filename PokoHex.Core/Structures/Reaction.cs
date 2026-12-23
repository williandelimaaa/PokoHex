using System;

namespace PokoHex.Core;

public sealed class Reaction
{
    private static readonly string[] Names = ResourceUtil.GetStringList("reaction", "en");
    private readonly Memory<byte> Raw;
    public int Index { get; }
    public bool Learned => (Raw.Span[0] & 1) != 0;

    internal Reaction(int index, Memory<byte> raw)
    {
        Index = index;
        Raw = raw;
    }

    internal void Learn() => Raw.Span[0] |= 1;

    /// <summary>True for an emote of any game version (the ones of 3.0.0 included).</summary>
    public static bool IsKnown(int index) => index is >= 1 and <= 106 && index < Names.Length && Names[index].Length != 0;

    /// <summary>True for an emote to offer: the ones of 3.0.0 only while a 3.0.0 save is open.</summary>
    public static bool IsPublic(int index) => IsKnown(index) && (DazzlingItems.Enabled || !DazzlingItems.IsNewReaction(index));
}
