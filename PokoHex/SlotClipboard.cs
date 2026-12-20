using System;
using System.Collections.Generic;
using System.Linq;
using PokoHex.Core;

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

/// <summary>Undo and redo steps. Each step is the list of slots an edit changed. Only the newest 100 steps are kept.</summary>
public sealed class SlotUndo
{
    private readonly HistoryStack<(int Box, SlotState[] States)> Undos = new();
    private readonly HistoryStack<(int Box, SlotState[] States)> Redos = new();

    public bool CanUndo => Undos.Count != 0;
    public bool CanRedo => Redos.Count != 0;

    public void Clear()
    {
        Undos.Clear();
        Redos.Clear();
    }

    /// <summary>A new edit: it can be undone, and whatever was waiting to be redone is gone.</summary>
    public void Push(int box, IEnumerable<SlotState> states)
    {
        var array = states.ToArray();
        if (array.Length == 0)
            return;
        Undos.Push((box, array));
        Redos.Clear();
    }

    /// <summary>Takes the newest step to undo it. The caller restores the slots, then gives the slots as they were just before (<see cref="PushRedo"/>).</summary>
    public bool TryPop(out int box, out SlotState[] states) => Take(Undos, out box, out states);

    public bool TryPopRedo(out int box, out SlotState[] states) => Take(Redos, out box, out states);

    public void PushRedo(int box, IEnumerable<SlotState> states) => Redos.Push((box, states.ToArray()));

    /// <summary>After a redo: the step can be undone again, and the other steps waiting to be redone stay.</summary>
    public void PushUndoKeepRedo(int box, IEnumerable<SlotState> states) => Undos.Push((box, states.ToArray()));

    private static bool Take(HistoryStack<(int Box, SlotState[] States)> stack, out int box, out SlotState[] states)
    {
        if (stack.TryPop(out var step))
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
