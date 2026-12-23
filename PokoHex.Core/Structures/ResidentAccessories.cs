using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>One accessory that a resident wears: the kind of place it is worn on, its number and its colour.</summary>
public readonly record struct WornAccessory(int Part, int Number, int Colour);

/// <summary>
/// What each resident wears (3.0.0 saves). Every resident has 24 bytes: 8 places with a pair of bytes (accessory number, colour),
/// then one flag byte for each place. EXPERIMENTAL: the place of this data was found by the Pokopia-Editor project (cycalo)
/// and has not been tested in the game here.
/// </summary>
public sealed class ResidentAccessories(Memory<byte> data, int residentCount)
{
    public const int Size = AccessoryInfo.SlotCount * 3;

    private int Offset(int resident, int slot)
    {
        if ((uint)resident >= residentCount)
            throw new ArgumentOutOfRangeException(nameof(resident));
        if ((uint)slot >= AccessoryInfo.SlotCount)
            throw new ArgumentOutOfRangeException(nameof(slot));
        return (resident * Size) + (slot * 2);
    }

    /// <summary>What the resident wears in a place: the accessory number (0 = nothing) and its colour.</summary>
    public (byte Number, byte Colour) Get(int resident, int slot)
    {
        var offset = Offset(resident, slot);
        return (data.Span[offset], data.Span[offset + 1]);
    }

    /// <summary>Puts an accessory on (number 0 takes it off). It has to fit the body part of that place.</summary>
    public void Set(int resident, int slot, int number, int colour = 0)
    {
        var place = Array.Find([.. AccessoryInfo.GetSlots(resident)], z => z.Slot == slot);
        if (place.Part == 0)
            throw new ArgumentException("This Pokémon has no such place for an accessory.");
        if (number is < 0 or > byte.MaxValue || !AccessoryInfo.Fits(place.Part, number))
            throw new ArgumentException("This Pokémon cannot wear that accessory there.");
        var offset = Offset(resident, slot);
        var span = data.Span;
        if (span[offset] == number && (number == 0 || span[offset + 1] == colour))
            return;
        span[offset] = (byte)number;
        span[offset + 1] = number == 0 ? (byte)0 : (byte)colour;
        // The game clears the flag of the place when it puts something on or takes it off.
        span[(resident * Size) + (AccessoryInfo.SlotCount * 2) + slot] &= 0xFE;
    }

    /// <summary>What one resident wears, to put on others: every accessory with the kind of place it was worn on.</summary>
    public WornAccessory[] Read(int resident) =>
        [.. AccessoryInfo.GetOrderedSlots(resident).Select(z => (Place: z, Worn: Get(resident, z.Slot))).Where(z => z.Worn.Number != 0)
            .Select(z => new WornAccessory(z.Place.Part, z.Worn.Number, z.Worn.Colour))];

    /// <summary>
    /// Puts accessories on a resident. Each one goes to a place of the same kind when there is one, and otherwise to the first free
    /// place that fits it. Places that get nothing are left as they are. Returns how many places changed.
    /// </summary>
    public int Paste(IReadOnlyList<WornAccessory> worn, int resident)
    {
        var rest = worn.ToList();
        var changed = 0;
        var places = AccessoryInfo.GetSlots(resident);
        var used = new HashSet<int>();
        // First the places of the same kind, so a hat stays a hat; then whatever fits.
        foreach (var exact in new[] { true, false })
        {
            foreach (var place in places)
            {
                if (used.Contains(place.Slot))
                    continue;
                var at = rest.FindIndex(z => exact ? z.Part == place.Part : AccessoryInfo.Fits(place.Part, z.Number));
                if (at < 0)
                    continue;
                var item = rest[at];
                rest.RemoveAt(at);
                used.Add(place.Slot);
                var before = Get(resident, place.Slot);
                if (before.Number == item.Number && before.Colour == item.Colour)
                    continue;
                Set(resident, place.Slot, item.Number, item.Colour);
                changed++;
            }
        }
        return changed;
    }

    /// <summary>Takes everything off one resident. Returns how many places changed.</summary>
    public int Clear(int resident)
    {
        var count = 0;
        foreach (var place in AccessoryInfo.GetSlots(resident))
        {
            if (Get(resident, place.Slot).Number == 0)
                continue;
            Set(resident, place.Slot, 0);
            count++;
        }
        return count;
    }
}
