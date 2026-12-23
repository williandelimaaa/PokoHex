using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>One Pokémon of the "Favorites" list: which of the six favorite groups it likes.</summary>
/// <param name="Name">English name, with the form in brackets when there is one, like "Snorlax (Mossy)".</param>
/// <param name="Kind">0 normal, 1 Event, 2 Bubbly, 3 Dazzling Decorations.</param>
/// <param name="Groups">The favorite groups it likes (the numbers of <see cref="ItemFavorites"/>).</param>
/// <param name="DexNumber">Number in the Pokédex of the site (0 when it has none).</param>
/// <param name="DexIndex">Entry in the Pokédex of the game (0 when the game does not have it), used for the picture and the name in each language.</param>
public sealed record PokemonFavorite(string Name, int Kind, int[] Groups, int DexNumber, int DexIndex)
{
    /// <summary>The name without the form: "Snorlax".</summary>
    public string BaseName => Name.Contains(" (") ? Name[..Name.IndexOf(" (", StringComparison.Ordinal)] : Name;

    /// <summary>The form in brackets, like "(Mossy)", or empty.</summary>
    public string Form => Name.Contains(" (") ? Name[Name.IndexOf(" (", StringComparison.Ordinal)..].Trim() : string.Empty;
}

/// <summary>
/// What each Pokémon likes. The six favorites of every Pokémon (normal, Event and Bubbly) were read from PokopiaDex,
/// from the page of each favorite, which lists the Pokémon that like it.
/// </summary>
public static class PokemonFavorites
{
    public const int KindNormal = 0;
    public const int KindEvent = 1;
    public const int KindBubbly = 2;
    public const int KindDazzling = 3;

    public static IReadOnlyList<PokemonFavorite> All { get; } = Load();

    private static string Fold(string text) => text.Replace('\u2019', '\'').Trim().ToLowerInvariant();

    private static PokemonFavorite[] Load()
    {
        var dex = ResourceUtil.GetStringList("dex", "en");
        var indexes = new Dictionary<string, List<int>>();
        for (var i = 0; i < dex.Length; i++)
        {
            if (dex[i].Length == 0)
                continue;
            var key = Fold(dex[i]);
            if (!indexes.TryGetValue(key, out var list))
                indexes[key] = list = [];
            list.Add(i);
        }

        var rows = new List<(string Name, int Kind, int[] Groups, int Number)>();
        var kind = KindNormal;
        foreach (var line in ResourceUtil.GetDataLines("pokemonfav"))
        {
            if (line.Length == 0)
                continue;
            if (line.StartsWith('['))
            {
                kind = line switch { "[event]" => KindEvent, "[bubbly]" => KindBubbly, "[dazzling]" => KindDazzling, _ => KindNormal };
                continue;
            }
            var parts = line.Split('|');
            if (parts.Length < 2)
                continue;
            var groups = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            var number = parts.Length > 2 && int.TryParse(parts[2], out var n) ? n : 0;
            rows.Add((parts[0], kind, groups, number));
        }

        // Pokémon with forms share the name in the game list. The plain one takes the first entry, the forms the next ones, in the order of the file.
        var result = new PokemonFavorite[rows.Count];
        foreach (var family in rows.Select((row, i) => (row, i)).GroupBy(z => Fold(BaseOf(z.row.Name))))
        {
            indexes.TryGetValue(family.Key, out var free);
            var ordered = family.OrderBy(z => z.row.Name.Contains(" (") ? 1 : 0).ThenBy(z => z.i).ToList();
            for (var k = 0; k < ordered.Count; k++)
            {
                var (row, position) = ordered[k];
                var index = free != null && k < free.Count ? free[k] : 0;
                result[position] = new PokemonFavorite(row.Name, row.Kind, row.Groups, row.Number, index);
            }
        }
        return result;
    }

    private static string BaseOf(string name) => name.Contains(" (") ? name[..name.IndexOf(" (", StringComparison.Ordinal)] : name;

    /// <summary>The name in a language of the game list (with the form added); the English name when the game has no entry.</summary>
    public static string DisplayName(PokemonFavorite pokemon, GameStrings strings)
    {
        if (pokemon.DexIndex <= 0 || pokemon.DexIndex >= strings.dexlist.Length || strings.dexlist[pokemon.DexIndex].Length == 0)
            return pokemon.Name;
        var name = strings.dexlist[pokemon.DexIndex];
        return pokemon.Form.Length == 0 ? name : name + " " + pokemon.Form;
    }
}
