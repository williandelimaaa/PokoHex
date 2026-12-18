using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex;

/// <summary>The result of dragging slots: what to write, and which slots to select afterwards.</summary>
public sealed record SlotMovePlan(List<(int Slot, uint Raw, byte Count)> Writes, List<int> Targets);

/// <summary>Works out what happens when slots are dragged onto another slot. Pure logic, nothing is written here.</summary>
public static class SlotMove
{
    /// <summary>
    /// The dragged slots keep their order and land on consecutive slots starting at the one they were dropped on.
    /// Moving: whatever was in the way goes to the slots that were left empty-handed (so it is a swap for one slot).
    /// Copying: the target slots are replaced and the dragged ones stay. Returns null when there are not enough slots.
    /// </summary>
    public static SlotMovePlan? Plan(IReadOnlyList<int> sources, int target, IReadOnlyList<int> validSlots, bool copy,
        Func<int, (uint Raw, byte Count)> read, out int needed, out int available)
    {
        var from = sources.Distinct().OrderBy(z => z).ToList();
        needed = from.Count;
        available = 0;
        var start = validSlots.ToList().IndexOf(target);
        if (start < 0 || from.Count == 0)
            return null;
        var to = validSlots.Skip(start).Take(from.Count).ToList();
        available = validSlots.Count - start;
        if (to.Count < from.Count)
            return null;
        if (from.Contains(target))
            return new SlotMovePlan([], from); // dropped on itself: nothing to do

        var result = new Dictionary<int, (uint Raw, byte Count)>();
        for (int i = 0; i < from.Count; i++)
            result[to[i]] = read(from[i]);
        if (!copy)
        {
            var displaced = to.Where(z => !from.Contains(z)).ToList();
            var freed = from.Where(z => !to.Contains(z)).ToList();
            for (int i = 0; i < displaced.Count && i < freed.Count; i++)
                result[freed[i]] = read(displaced[i]);
        }
        var writes = result.Where(z => read(z.Key) != z.Value).OrderBy(z => z.Key).Select(z => (z.Key, z.Value.Raw, z.Value.Count)).ToList();
        return new SlotMovePlan(writes, to);
    }
}
