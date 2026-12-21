using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Core;

public sealed class Villager
{
    public const int SIZE = 374;
    public const int FriendshipTierMaximum = 170;
    private readonly Memory<byte> Raw;
    private Span<byte> Data => Raw.Span;

    public int Index { get; }
    public VillagerHome Home { get; }
    public bool IsEmpty => Data.Slice(1, 16).IndexOfAnyExcept((byte)0) < 0;

    public Villager(int index, Memory<byte> raw, ReadOnlyMemory<byte> home)
    {
        Index = index;
        Raw = raw;
        Home = new VillagerHome(home);
    }

    public ushort Friendship
    {
        get => ReadUInt16LittleEndian(Data[0x11..]);
        set => WriteUInt16LittleEndian(Data[0x11..], value);
    }

    public ushort ThankPoints => ReadUInt16LittleEndian(Data[0x13..]);
    public byte ReceivedPresentLevel => Data[0x15];
    public bool WaitingForPresent => Data[0x16] != 0;

    /// <summary>Play time, in seconds, when the resident joined (read only).</summary>
    public float MetPlaySeconds => System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(Data[0x1B..]);

    /// <summary>The date and time the resident joined (read only). Null if the save has none.</summary>
    public DateTime? MetDate
    {
        get
        {
            var year = ReadUInt16LittleEndian(Data[0x16A..]);
            var month = ReadUInt16LittleEndian(Data[0x16C..]);
            var day = ReadUInt16LittleEndian(Data[0x16E..]);
            if (year is < 2000 or > 2200 || month is < 1 or > 12 || day is < 1 or > 31)
                return null;
            try
            {
                return new DateTime(year, month, day, Math.Min((int)ReadUInt16LittleEndian(Data[0x170..]), 23),
                    Math.Min((int)ReadUInt16LittleEndian(Data[0x172..]), 59), Math.Min((int)ReadUInt16LittleEndian(Data[0x174..]), 59));
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }
    }

    /// <summary>Friendship at the highest level.</summary>
    public void MaxFriendship()
    {
        if (!IsEmpty)
            Friendship = (ushort)FriendshipTierMaximum;
    }

    public bool NameConversationFinished
    {
        get => Data[0xC4] != 0;
        set => Data[0xC4] = (byte)(value ? 1 : 0);
    }
}
