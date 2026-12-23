using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>One outfit or hairstyle. It is stored as an item number that is owned (1) or not (0) in the obtained items table.</summary>
public sealed record WardrobeEntry(ushort Id, string Name, bool IsHairstyle, bool ExpansionPass, bool ConfirmedInGame, bool Dazzling = false);

/// <summary>
/// The outfits (item numbers 2400-2424) and hairstyles (2460-2472) of game version 2.0.1, and the 5 outfits (2425-2429) and 4 hairstyles (2473-2476) that came with 3.0.0
/// (they are only offered while a 3.0.0 save is open). They have no name in the item list, so the names come
/// from the order the game lists them in (found by the Pokopia-Editor project). Only the numbers in
/// <see cref="Confirmed"/> were checked in the game itself; the names of the others follow the order and may be one off.
/// </summary>
public static class WardrobeInfo
{
    public const byte OwnedValue = 1;

    private static readonly HashSet<int> Confirmed = [2400, 2403, 2404, 2407, 2411, 2414, 2421, 2460, 2461, 2463, 2466, 2472];
    // Came with the Expansion Pass (Bubbly Basin)
    private static readonly HashSet<int> ExpansionPassIds = [2420, 2421, 2422, 2423, 2424, 2468, 2469, 2470, 2471, 2472];

    // The first two outfits (Familiar 1 and 2) and the first hairstyles have no number: they are there from the start.
    // The item table of the game points each number to the row of the outfit name list, and the rows are 3 to 22 and 37 to 41
    // (the Pokémon Center outfit is row 3, so it is number 2400).
    private static readonly string[] Outfits =
    [
        "Pokémon Center", "Team Rocket", "Rock-solid", "Ranger", "Ninja", "Psychic Master", "Black Belt", "Sailor", "Super Nerd", "Roughneck",
        "Bird Keeper", "Red", "Fresh", "Cool", "Rascal", "Cozy", "Sporty", "Chic", "Professor", "Sightseer", "Mermaid",
        "Preschooler", "Rad", "Cheerful", "Triathlete",
    ];

    // Game version 3.0.0. The names are the ones of the game's outfit and hairstyle tables (checked against a 3.0.0 save that has all of them), put in English here.
    private static readonly string[] NewOutfits = ["Calm", "Serene", "Graceful", "Beatdown", "Interviewer"];
    private static readonly string[] NewHairstyles = ["Blunt-bang bob", "Sideswept ponytail", "Half-up pigtails", "Undercut pigtails"];

    private static readonly string[] Hairstyles =
    [
        "Curly", "Parted", "Fluffy", "Mermaid", "Winged pigtails", "Sideswept", "Simple", "Long bangs", "Long", "Crested",
        "Ponytail", "Messy short", "Side tails",
    ];

    public const int FirstOutfit = 2400;
    public const int FirstHairstyle = 2460;

    /// <summary>Every outfit and hairstyle of any game version (the ones of 3.0.0 included).</summary>
    public static IReadOnlyList<WardrobeEntry> Every { get; } =
    [
        .. Outfits.Select((name, i) => Make(FirstOutfit + i, name, false)),
        .. NewOutfits.Select((name, i) => Make(FirstOutfit + Outfits.Length + i, name, false, true)),
        .. Hairstyles.Select((name, i) => Make(FirstHairstyle + i, name, true)),
        .. NewHairstyles.Select((name, i) => Make(FirstHairstyle + Hairstyles.Length + i, name, true, true)),
    ];

    private static readonly IReadOnlyList<WardrobeEntry> Base = [.. Every.Where(z => !z.Dazzling)];

    /// <summary>The outfits and hairstyles to offer. The ones of 3.0.0 only count while a 3.0.0 save is open.</summary>
    public static IReadOnlyList<WardrobeEntry> All => DazzlingItems.Enabled ? Every : Base;

    private static WardrobeEntry Make(int id, string name, bool hair, bool dazzling = false) => new((ushort)id, name, hair, ExpansionPassIds.Contains(id), Confirmed.Contains(id), dazzling);
}
