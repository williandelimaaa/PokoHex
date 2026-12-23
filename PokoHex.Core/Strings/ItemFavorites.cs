using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

/// <summary>
/// What the Pokémon like: the "Pokémon Favorite" groups of each item (Lots of water, Luxury, Stone stuff...), and the official
/// description of each item. The groups and the English descriptions were read from PokopiaDex; the other descriptions come from the game text of the translation.
/// </summary>
public static class ItemFavorites
{
    private static readonly string[] Languages = ["en", "jp", "pt", "fr", "it", "de", "es", "zht", "ko", "zhs"];

    private static readonly Dictionary<ushort, int[]> ByItem = LoadByItem();
    private static readonly Dictionary<int, List<ushort>> ByGroup = LoadByGroup();
    private static readonly Dictionary<string, string[]> GroupNames = new();
    private static readonly Dictionary<string, string[]> Descriptions = new();

    private static Dictionary<ushort, int[]> LoadByItem()
    {
        var result = new Dictionary<ushort, int[]>();
        foreach (var line in ResourceUtil.GetDataLines("itemfav"))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0 || !ushort.TryParse(line.AsSpan(0, colon), out var id))
                continue;
            result[id] = line[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        }
        return result;
    }

    private static Dictionary<int, List<ushort>> LoadByGroup()
    {
        var result = new Dictionary<int, List<ushort>>();
        foreach (var (id, groups) in ByItem.OrderBy(z => z.Key))
        {
            foreach (var group in groups)
            {
                if (!result.TryGetValue(group, out var list))
                    result[group] = list = [];
                list.Add(id);
            }
        }
        return result;
    }

    /// <summary>The numbers of every favorite group that has at least one item.</summary>
    public static IReadOnlyList<int> AllGroups { get; } = LoadAllGroups();

    private static int[] LoadAllGroups() => ByGroup.Keys.OrderBy(z => z).ToArray();

    /// <summary>The favorite groups of an item (empty when none is known).</summary>
    public static IReadOnlyList<int> GroupsOf(ushort id) => ByItem.TryGetValue(id, out var groups) ? groups : [];

    public static bool HasGroups(ushort id) => ByItem.ContainsKey(id);

    /// <summary>The items of a favorite group.</summary>
    public static IReadOnlyList<ushort> ItemsOf(int group) =>
        ByGroup.TryGetValue(group, out var list) ? DazzlingItems.Enabled ? list : list.Where(z => !DazzlingItems.IsNew(z)).ToList() : [];

    private static string[] Names(string language)
    {
        if (!GroupNames.TryGetValue(language, out var names))
            GroupNames[language] = names = ResourceUtil.GetDataLines($"favnames_{language}");
        return names;
    }

    /// <summary>Name of a favorite group in a language (English when that language has no name for it).</summary>
    public static string GroupName(int group, string language)
    {
        var names = Names(language);
        var name = group >= 0 && group < names.Length ? names[group] : string.Empty;
        if (name.Length == 0 && language != "en")
            return GroupName(group, "en");
        return language is "en" or "pt" or "de" or "es" or "fr" or "it" ? ItemNameStyle.CapitalizeFirst(name) : name;
    }

    /// <summary>The names of a group in every language that has one (used to search).</summary>
    public static IEnumerable<(string Language, string Name)> GroupNamesInAllLanguages(int group)
    {
        foreach (var language in Languages)
        {
            var names = Names(language);
            if (group >= 0 && group < names.Length && names[group].Length != 0)
                yield return (language, names[group]);
        }
    }

    private static readonly string[] DescriptionFallback = ["pt", "es", "fr", "de", "it", "jp"];

    private static string[] DescriptionList(string language)
    {
        if (!Descriptions.TryGetValue(language, out var list))
            Descriptions[language] = list = ResourceUtil.GetDataLines($"itemdesc_{language}");
        return list;
    }

    /// <summary>
    /// The official description of an item, in the given language when there is a text in it; otherwise Portuguese, then the other
    /// languages. <paramref name="used"/> is the language of the text.
    /// </summary>
    public static string Description(ushort id, string language, out string used)
    {
        used = language;
        var list = DescriptionList(language);
        if (id < list.Length && list[id].Length != 0)
            return list[id];
        foreach (var other in DescriptionFallback)
        {
            if (other == language)
                continue;
            list = DescriptionList(other);
            if (id < list.Length && list[id].Length != 0)
            {
                used = other;
                return list[id];
            }
        }
        used = language;
        return string.Empty;
    }
}
