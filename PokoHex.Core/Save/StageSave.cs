using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Core;

public sealed class StageSave
{
    /// <summary>Island file version of game 2.0.x.</summary>
    public const uint Version = 0x0300018B;
    /// <summary>Island file version of game 3.0.0. The game moved everything but the terrain grid.</summary>
    public const uint Version300 = 0x0300025D;
    public const int HeaderSize = 0x124;
    public const int DataSize = 0x83FFDB8;
    private const int PartCapacity = 0xC8000;
    private const int Grid = 0x23FFEDC;
    private const int ChunkCells = 0x20000;
    private const int BuildingSize = 18;

    /// <summary>Where things are in the island file of one game version (3.0.0 places: Pokopia-Editor by cycalo, checked on a real save).</summary>
    private sealed record Places(int ChunkMap, int Buildings, int BigBoxStart)
    {
        public int ChunkCount => ChunkMap + 0x2000;
        public int PartCount => ChunkMap + 0x2004;
        public int PartPool => ChunkMap + 0x2008;
        public int Points => PartPool + PartCapacity * 16;
    }

    private static readonly Places Places201 = new(0x58571B, 0x4C6418, 0x56B1A9);
    private static readonly Places Places300 = new(0x5907F2, 0x4CEE9D, 0x575240);
    private readonly Places P;
    private int ChunkMap => P.ChunkMap;
    private int ChunkCount => P.ChunkCount;
    private int PartCount => P.PartCount;
    private int PartPool => P.PartPool;
    private int Points => P.Points;
    private int Buildings => P.Buildings;
    private int BigBoxStart => P.BigBoxStart;
    /// <summary>The game version of this island file ("2.0.x" or "3.0.0").</summary>
    public string GameVersion => ReferenceEquals(P, Places300) ? "3.0.0" : "2.0.x";
    private readonly byte[] Original;
    private readonly byte[] Raw;
    private readonly Dictionary<int, byte> Changed = [];
    private readonly HistoryStack<Change[]> Undo = new();
    private readonly HistoryStack<Change[]> Redo = new();
    private readonly record struct Change(int Offset, byte Before, byte After);

    public ReadOnlyMemory<byte> Data => Raw;
    public MapPart[] Parts { get; }
    public int[] Chunks { get; }
    public MapInterior[] Interiors { get; }
    public bool IsEdited => Changed.Count != 0;
    public bool CanUndo => Undo.Count != 0;
    public bool CanRedo => Redo.Count != 0;

    private StageSave(byte[] original, byte[] raw, Places places)
    {
        Original = original;
        Raw = raw;
        P = places;
        var count = ReadInt32LittleEndian(raw.AsSpan(PartCount));
        var chunks = ReadInt32LittleEndian(raw.AsSpan(ChunkCount));
        if (count is < 1 or > PartCapacity || chunks is < 1 or > 256 || Grid + (long)chunks * ChunkCells * 3 > raw.Length)
            throw new InvalidDataException("The map allocation is invalid.");
        Chunks = Enumerable.Range(0, 4096).Where(z => GetSlot(z) != 0xFFFF).ToArray();
        if (Chunks.Length != chunks || !Chunks.Select(GetSlot).Order().SequenceEqual(Enumerable.Range(0, chunks)))
            throw new InvalidDataException("The map chunks are invalid.");

        var parts = new List<MapPart>();
        for (int i = 0; i < count; i++)
        {
            var offset = PartPool + i * MapPart.SIZE;
            var state = ReadUInt32LittleEndian(raw.AsSpan(offset + 8));
            var handle = (int)((state >> 4) & 0xFFFFF);
            if (handle >= PartCapacity)
                throw new InvalidDataException("The map point reference is invalid.");
            var point = ReadUInt32LittleEndian(raw.AsSpan(Points + handle * 4));
            var part = new MapPart(i, raw.AsMemory(offset, MapPart.SIZE), raw.AsMemory(Points + handle * 4, 4));
            if ((point >> 12) != i)
                throw new InvalidDataException("The map part reference is invalid.");
            if (part.Variation == 0)
                continue;
            if (GetSlot(part.Chunk) == 0xFFFF)
                throw new InvalidDataException("A map part is outside the allocated map.");
            parts.Add(part);
        }
        Parts = parts.ToArray();
        // Saved links can be stale after pool compaction. The native loader rebuilds
        // them from point references; preserve them without following them here.
        Interiors = ReadInteriors();
    }

    private MapInterior[] ReadInteriors()
    {
        var result = new List<MapInterior>();
        for (int id = 1; id <= 50; id++)
        {
            var row = Raw.AsSpan(Buildings + id * BuildingSize, BuildingSize);
            var info = MapBuildingInfo.Get(row[7]);
            var slot = id - 1;
            var chunk = 3965 - slot / 10;
            var floor = 4 + slot % 10 * 12;
            if (row[8] != 3 || info.FloorVariation == 0 ||
                !Parts.Any(p => p.Chunk == chunk && p.Y == floor && p.Variation == info.FloorVariation))
                continue;
            var item = info.ItemId;
            var upper = item == 0 && row[6] is > 0 and < 110;
            if (upper)
            {
                var pair = Raw.AsSpan(Buildings + row[6] * BuildingSize, BuildingSize);
                if (pair[6] == id && pair[..6].SequenceEqual(row[..6]))
                    item = MapBuildingInfo.Get(pair[7]).ItemId;
            }
            result.Add(new(id, row[7], chunk, floor, item, upper, id <= 4 && row[10] != 0xFF));
        }
        return result.ToArray();
    }

    public MapInterior? GetInterior(MapPart part) => Interiors.FirstOrDefault(z => z.Contains(part));
    public bool CanEdit(MapPart part) => part.Info.CanEdit && !IsInterior(part.Bounds);
    private static bool IsInterior(int chunk, int y) => chunk is >= 3961 and <= 3965 && y is >= 4 and < 124;
    private static bool IsInterior(MapBounds bounds) => bounds.Intersects(new(1824, 4, 1952, 160, 120, 32));

    public MapBounds GetDisplayBounds(MapPart part)
    {
        var bounds = part.Bounds;
        if (bounds.Width == 0 || bounds.Height == 0 || bounds.Depth == 0)
            return new(part.X, part.Y, part.Z, 1, 1, 1);
        if (!IsInterior(part.Chunk, part.Y))
            return bounds;
        var x = part.Direction is 1 or 2 ? bounds.Width : 0;
        var z = part.Direction is 0 or 1 ? bounds.Depth : 0;
        return new(bounds.X - x, bounds.Y, bounds.Z - z, bounds.Width * 2, bounds.Height, bounds.Depth * 2);
    }

    private int GetSlot(int chunk) => ReadUInt16LittleEndian(Raw.AsSpan(ChunkMap + chunk * 2));

    private int GetCellOffset(int x, int y, int z)
    {
        if ((uint)x >= 2048 || (uint)y >= 128 || (uint)z >= 2048)
            throw new ArgumentOutOfRangeException(nameof(x), "The position is outside the map.");
        var slot = GetSlot((z >> 5) * 64 + (x >> 5));
        if (slot == 0xFFFF)
            throw new ArgumentException("The position is in an unallocated map chunk.");
        var local = (y << 10) | ((z & 31) << 5) | (x & 31);
        return Grid + (slot * ChunkCells + local) * 3;
    }

    public uint GetCell(int x, int y, int z)
    {
        var offset = GetCellOffset(x, y, z);
        return (uint)(Raw[offset] | Raw[offset + 1] << 8 | Raw[offset + 2] << 16);
    }

    private Dictionary<int, uint> GetCells(MapBounds bounds)
    {
        if (bounds.Width is < 1 or > 32 || bounds.Depth is < 1 or > 32 || bounds.Height is < 1 or > 32)
            throw new ArgumentException("This object's footprint is not supported.");
        var result = new Dictionary<int, uint>();
        for (int y = bounds.Y; y < bounds.Y + bounds.Height; y++)
        for (int z = bounds.Z; z < bounds.Z + bounds.Depth; z++)
        for (int x = bounds.X; x < bounds.X + bounds.Width; x++)
            result.Add(GetCellOffset(x, y, z), GetCell(x, y, z));
        return result;
    }

    public string? GetEditError(MapPart part, ushort variation, int x, int y, int z, int direction)
    {
        try { _ = PrepareEdit(part, variation, x, y, z, direction); return null; }
        catch (ArgumentException ex) { return ex.Message; }
    }

    private Dictionary<int, byte> PrepareEdit(MapPart part, ushort variation, int x, int y, int z, int direction)
    {
        if (!Parts.Contains(part))
            throw new ArgumentException("Select an object from this map.");
        if (IsInterior(part.Chunk, part.Y) || IsInterior((z >> 5) * 64 + (x >> 5), y))
            throw new ArgumentException("Interior furniture is view-only.");
        var info = MapPartInfo.Get(variation);
        if (!part.Info.CanEdit || !info.CanEdit)
            throw new ArgumentException("This pass edits beds, sofas, cushions and toys. Other objects are view-only.");
        Span<byte> position = stackalloc byte[6];
        WriteUInt16LittleEndian(position, (ushort)part.X);
        WriteUInt16LittleEndian(position[2..], (ushort)part.Y);
        WriteUInt16LittleEndian(position[4..], (ushort)part.Z);
        // Keep objects with position-based state out of a placement-only edit.
        if (Raw.AsSpan(0, ChunkMap).IndexOf(position) >= 0)
            throw new ArgumentException("This object has attached saved state and is view-only in this pass.");
        var source = GetCells(part.Bounds);
        var bounds = info.GetBounds(x, y, z, direction);
        if (IsInterior(part.Bounds) || IsInterior(bounds))
            throw new ArgumentException("Interior furniture is view-only.");
        var target = GetCells(bounds);
        var cell = source.Values.First();
        if ((cell & 0x7FF) != 0x7FF || (cell & ~0x1F07FFu) != 0 ||
            ((cell >> 16) & 15) != (uint)(part.Handle >> 16) || source.Values.Any(z => z != cell))
            throw new ArgumentException("This object's occupied cells do not match its supported footprint.");
        foreach (var other in Parts)
        {
            if (other == part)
                continue;
            var otherBounds = other.Bounds;
            if (otherBounds.Width == 0 || otherBounds.Height == 0 || otherBounds.Depth == 0)
                otherBounds = new MapBounds(other.X, other.Y, other.Z, 1, 1, 1);
            if (otherBounds.Intersects(part.Bounds) || otherBounds.Intersects(bounds))
                throw new ArgumentException("The footprint overlaps another object. Move the other object first.");
        }
        if (target.Any(z => !source.ContainsKey(z.Key) && z.Value != 0))
            throw new ArgumentException("The destination is occupied. Choose empty cells for the whole footprint.");

        var writes = new Dictionary<int, byte>();
        foreach (var offset in source.Keys)
            AddValue(writes, offset, 0, 3);
        foreach (var offset in target.Keys)
            AddValue(writes, offset, cell, 3);
        var location = ReadUInt32LittleEndian(Raw.AsSpan(PartPool + part.Index * 16 + 4));
        location = (location & 0x1000) | variation | (uint)(x & 31) << 13 | (uint)y << 18 | (uint)(z & 31) << 25 | (uint)direction << 30;
        AddValue(writes, PartPool + part.Index * 16 + 4, location, 4);
        var chunk = (z >> 5) * 64 + (x >> 5);
        if (chunk != part.Chunk)
        {
            AddValue(writes, Points + part.Handle * 4, (uint)(part.Index << 12) | (uint)chunk, 4);
            // The game rebuilds these chains on load. Keep them valid in the export too.
            foreach (var group in Parts.Where(p => p.Chunk == part.Chunk || p.Chunk == chunk)
                         .GroupBy(p => p == part ? chunk : p.Chunk))
            {
                uint previous = uint.MaxValue;
                foreach (var entry in group.OrderBy(p => p.Index))
                {
                    AddValue(writes, PartPool + entry.Index * 16, previous, 4);
                    previous = (uint)entry.Index;
                }
            }
        }
        return writes;
    }

    private static void AddValue(Dictionary<int, byte> writes, int offset, uint value, int size)
    {
        for (int i = 0; i < size; i++)
            writes[offset + i] = (byte)(value >> (i * 8));
    }

    public void SetPart(MapPart part, ushort variation, int x, int y, int z, int direction)
    {
        if (part.Variation == variation && part.X == x && part.Y == y && part.Z == z && part.Direction == direction)
            return;
        var writes = PrepareEdit(part, variation, x, y, z, direction);
        var changes = writes.Where(z => Raw[z.Key] != z.Value).Select(z => new Change(z.Key, Raw[z.Key], z.Value)).ToArray();
        Apply(changes, true);
        Undo.Push(changes);
        Redo.Clear();
    }

    private void Apply(Change[] changes, bool forward)
    {
        foreach (var change in changes)
        {
            if (!Changed.ContainsKey(change.Offset))
                Changed.Add(change.Offset, Raw[change.Offset]);
            Raw[change.Offset] = forward ? change.After : change.Before;
            if (Raw[change.Offset] == Changed[change.Offset])
                Changed.Remove(change.Offset);
        }
    }

    public void UndoEdit()
    {
        if (!Undo.TryPop(out var changes))
            return;
        Apply(changes, false);
        Redo.Push(changes);
    }

    public void RedoEdit()
    {
        if (!Redo.TryPop(out var changes))
            return;
        Apply(changes, true);
        Undo.Push(changes);
    }

    /// <summary>Puts every byte that was changed back as it was when the map was opened. It counts as one step, so it can be undone. Returns how many bytes were restored.</summary>
    public int RestoreOriginal()
    {
        var changes = Changed.Where(z => Raw[z.Key] != z.Value).Select(z => new Change(z.Key, Raw[z.Key], z.Value)).ToArray();
        if (changes.Length == 0)
            return 0;
        Apply(changes, true);
        Undo.Push(changes);
        Redo.Clear();
        return changes.Length;
    }

    // Big storage boxes keep their 60 item slots in one shared table, one 300 byte record per box in placement order.
    // Each slot has the same 5 byte layout as an inventory item.
    public const int BigBoxSlots = 60;
    public const ushort BigBoxItemId = 2067;
    private const int BigBoxSize = BigBoxSlots * Item.SIZE;
    /// <summary>Boxes every supported game version has room for (the editor lists this many).</summary>
    public static int BigBoxCapacity => (Places201.ChunkMap - Places201.BigBoxStart) / BigBoxSize;
    private int BigBoxLimit => (ChunkMap - BigBoxStart) / BigBoxSize;
    public int BigBoxPartCount => Parts.Count(z => z.Info.ItemId == BigBoxItemId);

    private int GetBigBoxSlotOffset(int box, int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(box);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(box, BigBoxLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, BigBoxSlots);
        return BigBoxStart + box * BigBoxSize + slot * Item.SIZE;
    }

    public bool IsBigBoxUsed(int box)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(box);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(box, BigBoxLimit);
        return Raw.AsSpan(BigBoxStart + box * BigBoxSize, BigBoxSize).ContainsAnyExcept((byte)0);
    }

    /// <summary>Reads a slot as the raw item value (item id plus color and pattern bits) and its amount.</summary>
    public uint GetBigBoxRaw(int box, int slot, out byte count)
    {
        var offset = GetBigBoxSlotOffset(box, slot);
        count = Raw[offset + 4];
        return ReadUInt32LittleEndian(Raw.AsSpan(offset));
    }

    public ushort GetBigBoxItem(int box, int slot, out byte count) => (ushort)(GetBigBoxRaw(box, slot, out count) & Item.ItemIdMask);

    /// <summary>Writes one slot. An empty item or a zero amount empties the slot.</summary>
    public void SetBigBoxRaw(int box, int slot, uint raw, byte count)
    {
        var offset = GetBigBoxSlotOffset(box, slot);
        var target = new byte[Item.SIZE];
        if ((raw & Item.ItemIdMask) != 0 && count != 0)
        {
            WriteUInt32LittleEndian(target, raw);
            target[4] = count;
        }
        WriteBytes(offset, target);
    }

    /// <summary>Rewrites <paramref name="boxCount"/> big box records starting at <paramref name="firstBox"/>. Unused slots are emptied.</summary>
    public void SetBigBoxItems(int firstBox, int boxCount, IReadOnlyList<(ushort Item, byte Count)> stacks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstBox);
        ArgumentOutOfRangeException.ThrowIfLessThan(boxCount, 1);
        if (firstBox + boxCount > BigBoxLimit)
            throw new ArgumentException($"Only {BigBoxLimit} big storage box records are available.");
        if (stacks.Count > boxCount * BigBoxSlots)
            throw new ArgumentException("There are more item stacks than slots in the selected boxes.");
        var target = new byte[boxCount * BigBoxSize];
        for (int i = 0; i < stacks.Count; i++)
        {
            var (item, count) = stacks[i];
            ArgumentOutOfRangeException.ThrowIfGreaterThan(item, Item.ItemIdMask);
            if (item == 0 || count == 0)
                continue;
            WriteUInt32LittleEndian(target.AsSpan(i * Item.SIZE), item);
            target[(i * Item.SIZE) + 4] = count;
        }
        WriteBytes(BigBoxStart + firstBox * BigBoxSize, target);
    }

    private void WriteBytes(int start, ReadOnlySpan<byte> target)
    {
        for (int i = 0; i < target.Length; i++)
        {
            var offset = start + i;
            if (Raw[offset] == target[i])
                continue;
            if (!Changed.ContainsKey(offset))
                Changed.Add(offset, Raw[offset]);
            Raw[offset] = target[i];
            if (Raw[offset] == Changed[offset])
                Changed.Remove(offset);
        }
    }

    public static StageSave Read(byte[] data)
    {
        if (data.Length < HeaderSize || ReadUInt32LittleEndian(data) != 0x31227687)
            throw new InvalidDataException("Map editing is not available for this stage version.");
        var places = ReadUInt32LittleEndian(data.AsSpan(4)) switch
        {
            Version => Places201,
            Version300 => Places300,
            _ => throw new InvalidDataException("Map editing is not available for this stage version."),
        };
        var length = ReadInt32LittleEndian(data.AsSpan(0x10));
        if (length <= HeaderSize || length > data.Length)
            throw new InvalidDataException("The compressed stage length is invalid.");
        using var input = new MemoryStream(data, HeaderSize, length - HeaderSize, false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        var raw = new byte[DataSize];
        zlib.ReadExactly(raw);
        if (zlib.ReadByte() != -1)
            throw new InvalidDataException("The stage layout is not supported.");
        return new StageSave((byte[])data.Clone(), raw, places);
    }

    public byte[] Write()
    {
        if (!IsEdited)
            return (byte[])Original.Clone();
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, true))
            zlib.Write(Raw);
        var length = checked(HeaderSize + (int)compressed.Length);
        var result = new byte[Math.Max(length, Original.Length)];
        Original.AsSpan(0, HeaderSize).CopyTo(result);
        compressed.GetBuffer().AsSpan(0, (int)compressed.Length).CopyTo(result.AsSpan(HeaderSize));
        WriteInt32LittleEndian(result.AsSpan(0x10), length);
        return result;
    }
}
