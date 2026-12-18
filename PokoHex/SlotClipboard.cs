using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex;

/// <summary>One slot of a copied group. Offset is the distance from the first copied slot.</summary>
public readonly record struct SlotItem(int Offset, uint Raw, byte Count);

/// <summary>The state of one slot before an edit, so the edit can be undone.</summary>
public readonly record struct SlotState(int Slot, uint Raw, byte Count);

/// <summary>
/// Clipboard shared by the bag and the storage boxes, so a group of items copied
/// in one can be pasted into the other. It keeps the whole raw value (color and pattern too).
/// </summary>
public static class SlotClipboard
{
    private static List<SlotItem> Entries = [];

    public static event EventHandler? Changed;

    public static IReadOnlyList<SlotItem> Items => Entries;
    public static bool HasItems => Entries.Count != 0;

    /// <summary>Last offset of the group. A group copied from slots 3, 4 and 7 has Span 4.</summary>
    public static int Span => Entries.Count == 0 ? 0 : Entries.Max(z => z.Offset);

    /// <summary>Stores the non-empty slots. Offsets are counted from the lowest slot in the list.</summary>
    public static void Set(IEnumerable<(int Slot, uint Raw, byte Count)> slots)
    {
        var list = slots.OrderBy(z => z.Slot).ToList();
        if (list.Count == 0)
            return;
        var first = list[0].Slot;
        Entries = list.Select(z => new SlotItem(z.Slot - first, z.Raw, z.Count)).ToList();
        Changed?.Invoke(null, EventArgs.Empty);
    }
}

/// <summary>Stack of undo steps. Each step is the list of slots an edit changed.</summary>
public sealed class SlotUndo
{
    private readonly Stack<(int Box, SlotState[] States)> Steps = [];
    private const int Limit = 200;

    public bool CanUndo => Steps.Count != 0;

    public void Clear() => Steps.Clear();

    public void Push(int box, IEnumerable<SlotState> states)
    {
        var array = states.ToArray();
        if (array.Length == 0)
            return;
        Steps.Push((box, array));
        if (Steps.Count > Limit)
        {
            // Drop the oldest step. Rare, so rebuilding the stack is fine.
            var keep = Steps.Take(Limit).Reverse().ToArray();
            Steps.Clear();
            foreach (var step in keep)
                Steps.Push(step);
        }
    }

    public bool TryPop(out int box, out SlotState[] states)
    {
        if (Steps.TryPop(out var step))
        {
            box = step.Box;
            states = step.States;
            return true;
        }
        box = 0;
        states = [];
        return false;
    }
}
