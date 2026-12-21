using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

public sealed class PhotoStyleHistory(Memory<byte> raw)
{
    public const int FrameCount = 64;
    public const int FilterCount = 16;
    public const int SIZE = FrameCount + FilterCount;

    public bool IsUnlocked(int index, bool filters = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, filters ? FilterCount : FrameCount);
        return index == 0 || (raw.Span[(filters ? FrameCount : 0) + index] & 1) != 0;
    }

    /// <summary>Marks frames (or filters) as unlocked. Entries that are already unlocked are skipped. Returns how many changed.</summary>
    public int Unlock(IEnumerable<int> indexes, bool filters = false)
    {
        var count = 0;
        foreach (var index in indexes.Distinct().Where(i => !IsUnlocked(i, filters)))
        {
            raw.Span[(filters ? FrameCount : 0) + index] |= 1;
            count++;
        }
        return count;
    }
}
