using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>One outfit or hairstyle. It is stored as an item number that is owned (1) or not (0) in the obtained items table.</summary>
public sealed record WardrobeEntry(ushort Id, string Name, bool IsHairstyle, bool ExpansionPass, bool ConfirmedInGame);

/// <summary>
/// The outfits (item numbers 2400-2423) and hairstyles (2460-2472) of game version 2.0.1. The ones that came later (3.0.0) are left out on purpose. They have no name in the item list, so the names come
/// from the order the game lists them in (found by the Pokopia-Editor project). Only the numbers in
/// <see cref="Confirmed"/> were checked in the game itself; the names of the others follow the order and may be one off.
/// </summary>
public static class WardrobeInfo
{
    public const byte OwnedValue = 1;

    private static readonly HashSet<int> Confirmed = [2400, 2403, 2404, 2407, 2411, 2414, 2421, 2460, 2461, 2463, 2466, 2472];
    // Came with the Expansion Pass (or later with Dazzling Decorations)
    private static readonly HashSet<int> ExpansionPassIds = [2420, 2421, 2422, 2423, 2468, 2469, 2470, 2471, 2472];

    // The first outfits (Familiar 1, Familiar 2, Pokémon Center) and the first hairstyles have no number: they are there from the start.
    private static readonly string[] Outfits =
    [
        "Team Rocket", "Rock-solid", "Ranger", "Ninja", "Psychic Master", "Black Belt", "Sailor", "Super Nerd", "Roughneck",
        "Bird Keeper", "Red", "Fresh", "Cool", "Rascal", "Cozy", "Sporty", "Chic", "Professor", "Sightseer", "Mermaid",
        "Preschooler", "Rad", "Cheerful", "Triathlete",
    ];

    private static readonly string[] Hairstyles =
    [
        "Curly", "Parted", "Fluffy", "Mermaid", "Winged pigtails", "Sideswept", "Simple", "Long bangs", "Long", "Crested",
        "Ponytail", "Messy short", "Side tails",
    ];

    public const int FirstOutfit = 2400;
    public const int FirstHairstyle = 2460;

    public static IReadOnlyList<WardrobeEntry> All { get; } =
    [
        .. Outfits.Select((name, i) => Make(FirstOutfit + i, name, false)),
        .. Hairstyles.Select((name, i) => Make(FirstHairstyle + i, name, true)),
    ];

    private static WardrobeEntry Make(int id, string name, bool hair) => new((ushort)id, name, hair, ExpansionPassIds.Contains(id), Confirmed.Contains(id));
}
