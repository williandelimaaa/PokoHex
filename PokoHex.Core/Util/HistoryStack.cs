using System.Collections.Generic;

namespace PokoHex.Core;

/// <summary>A stack of undo or redo steps that keeps only the newest ones, so the memory it uses has a limit.</summary>
public sealed class HistoryStack<T>(int limit = HistoryStack<T>.DefaultLimit)
{
    /// <summary>How many steps can be undone one after the other.</summary>
    public const int DefaultLimit = 100;

    private readonly List<T> Items = [];

    public int Count => Items.Count;

    public void Clear() => Items.Clear();

    public void Push(T item)
    {
        Items.Add(item);
        if (Items.Count > limit)
            Items.RemoveRange(0, Items.Count - limit);
    }

    public bool TryPop(out T item)
    {
        if (Items.Count == 0)
        {
            item = default!;
            return false;
        }
        item = Items[^1];
        Items.RemoveAt(Items.Count - 1);
        return true;
    }
}
