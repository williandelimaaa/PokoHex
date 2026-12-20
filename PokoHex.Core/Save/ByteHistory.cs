using System;
using System.Collections.Generic;

namespace PokoHex.Core;

/// <summary>
/// Undo and redo for the settings that live in the common save data (player, villagers, flags, skills...).
/// It remembers a copy of the bytes and, each time <see cref="Commit"/> is called, stores only the bytes that changed since.
/// So every kind of edit in those tabs can be undone without each one needing its own code.
/// </summary>
public sealed class ByteHistory
{
    private readonly byte[] Data;
    private readonly byte[] Snapshot;
    private readonly HistoryStack<Step> Undos;
    private readonly HistoryStack<Step> Redos;

    private sealed record Range(int Offset, byte[] Before, byte[] After);
    private sealed record Step(string Scope, Range[] Ranges);

    public ByteHistory(byte[] data, int limit = HistoryStack<int>.DefaultLimit)
    {
        Data = data;
        Snapshot = (byte[])data.Clone();
        Undos = new HistoryStack<Step>(limit);
        Redos = new HistoryStack<Step>(limit);
    }

    public bool CanUndo => Undos.Count != 0;
    public bool CanRedo => Redos.Count != 0;
    public int UndoCount => Undos.Count;
    public int RedoCount => Redos.Count;

    /// <summary>True when the bytes are not the same as at the last <see cref="Commit"/> or <see cref="Sync"/>.</summary>
    public bool HasUncommitted => !Data.AsSpan().SequenceEqual(Snapshot);

    /// <summary>Forgets what changed so far without making it a step. Used when the change was made by another tab.</summary>
    public void Sync() => Data.CopyTo(Snapshot, 0);

    /// <summary>Makes what changed since the last call one step. <paramref name="scope"/> says which tab it came from. False if nothing changed.</summary>
    public bool Commit(string scope)
    {
        if (!HasUncommitted)
            return false;
        var ranges = new List<Range>();
        var i = 0;
        while (i < Data.Length)
        {
            i += Data.AsSpan(i).CommonPrefixLength(Snapshot.AsSpan(i));
            if (i >= Data.Length)
                break;
            var start = i;
            while (i < Data.Length && Data[i] != Snapshot[i])
                i++;
            ranges.Add(new Range(start, Snapshot.AsSpan(start, i - start).ToArray(), Data.AsSpan(start, i - start).ToArray()));
        }
        Data.CopyTo(Snapshot, 0);
        Undos.Push(new Step(scope, [.. ranges]));
        Redos.Clear();
        return true;
    }

    /// <summary>Goes back one step. Returns the scope (tab) of that step, or null if there is nothing to undo.</summary>
    public string? Undo()
    {
        if (!Undos.TryPop(out var step))
            return null;
        Write(step, true);
        Redos.Push(step);
        return step.Scope;
    }

    /// <summary>Does again the step that was undone. Returns its scope, or null.</summary>
    public string? Redo()
    {
        if (!Redos.TryPop(out var step))
            return null;
        Write(step, false);
        Undos.Push(step);
        return step.Scope;
    }

    private void Write(Step step, bool before)
    {
        foreach (var range in step.Ranges)
        {
            var bytes = before ? range.Before : range.After;
            bytes.CopyTo(Data, range.Offset);
            bytes.CopyTo(Snapshot, range.Offset);
        }
    }
}
