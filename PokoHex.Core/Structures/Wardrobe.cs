using System;
using System.Linq;

namespace PokoHex.Core;

/// <summary>Outfits and hairstyles, kept as owned (1) in the same table as the obtained items.</summary>
public sealed class Wardrobe(Memory<byte> obtained)
{
    public bool IsOwned(ushort id) => id < obtained.Length && obtained.Span[id] != 0;

    public int OwnedCount => WardrobeInfo.All.Count(z => IsOwned(z.Id));

    public void Set(ushort id, bool owned)
    {
        if (WardrobeInfo.All.All(z => z.Id != id))
            throw new ArgumentException("Select an outfit or hairstyle.");
        obtained.Span[id] = owned ? WardrobeInfo.OwnedValue : (byte)0;
    }

    /// <summary>Marks every outfit and hairstyle as owned. Returns how many changed.</summary>
    public int UnlockAll(bool hairstyles = true, bool outfits = true)
    {
        var count = 0;
        foreach (var entry in WardrobeInfo.All)
        {
            if (entry.IsHairstyle ? !hairstyles : !outfits)
                continue;
            if (IsOwned(entry.Id))
                continue;
            obtained.Span[entry.Id] = WardrobeInfo.OwnedValue;
            count++;
        }
        return count;
    }
}
