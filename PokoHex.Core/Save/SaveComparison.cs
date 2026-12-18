using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>What changed between the save as it was opened and the save as it is now (only the parts that can be read and listed).</summary>
public sealed class SaveComparison
{
    public sealed record BagChange(int Slot, uint OldRaw, byte OldCount, uint NewRaw, byte NewCount);
    public sealed record BoxChange(int Box, int Slots);

    public string? OldName { get; init; }
    public string? NewName { get; init; }
    public int? OldCoins { get; init; }
    public int? NewCoins { get; init; }
    public List<BagChange> Bag { get; } = [];
    public List<BoxChange> Boxes { get; } = [];
    /// <summary>True when the big storage boxes could not be compared.</summary>
    public bool BoxesSkipped { get; set; }

    public bool HasChanges => OldName != null || OldCoins != null || Bag.Count != 0 || Boxes.Count != 0;

    public static SaveComparison Compare(SaveFolder original, SaveFolder current, bool includeBoxes)
    {
        var a = original.Common;
        var b = current.Common;
        var result = new SaveComparison
        {
            OldName = a.PlayerName != b.PlayerName ? a.PlayerName : null,
            NewName = a.PlayerName != b.PlayerName ? b.PlayerName : null,
            OldCoins = a.LifeCoinsEditable && a.LifeCoins != b.LifeCoins ? a.LifeCoins : null,
            NewCoins = a.LifeCoinsEditable && a.LifeCoins != b.LifeCoins ? b.LifeCoins : null,
        };
        var count = Math.Min(a.Inventory.Length, b.Inventory.Length);
        for (int i = 0; i < count; i++)
        {
            var x = a.Inventory[i];
            var y = b.Inventory[i];
            var xRaw = x.IsEmpty ? 0u : x.RawValue;
            var yRaw = y.IsEmpty ? 0u : y.RawValue;
            var xCount = x.IsEmpty ? (byte)0 : x.Count;
            var yCount = y.IsEmpty ? (byte)0 : y.Count;
            if (xRaw != yRaw || xCount != yCount)
                result.Bag.Add(new BagChange(i, xRaw, xCount, yRaw, yCount));
        }
        if (!includeBoxes)
            return result;
        if (!original.StageIds.Contains(1) || !current.StageIds.Contains(1))
        {
            result.BoxesSkipped = true;
            return result;
        }
        var oldStage = original.GetStage(1);
        var newStage = current.GetStage(1);
        for (int box = 0; box < StageSave.BigBoxCapacity; box++)
        {
            var slots = 0;
            for (int slot = 0; slot < StageSave.BigBoxSlots; slot++)
            {
                var p = oldStage.GetBigBoxRaw(box, slot, out var pc);
                var q = newStage.GetBigBoxRaw(box, slot, out var qc);
                if (p != q || pc != qc)
                    slots++;
            }
            if (slots != 0)
                result.Boxes.Add(new BoxChange(box + 1, slots));
        }
        return result;
    }
}
