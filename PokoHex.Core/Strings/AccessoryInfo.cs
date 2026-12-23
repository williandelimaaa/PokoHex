using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PokoHex.Core;

/// <summary>One place where a resident can wear something: the slot of the save (0 to 7) and the body part it is.</summary>
public readonly record struct AccessorySlot(int Slot, int Part);

/// <summary>
/// What residents can wear (game version 3.0.0). The data was read from the game's own tables (body parts, accessory kinds, the
/// accessory list, the models and the Pokémon table): each Pokémon has up to 8 places, each place is a body part, each body part has a
/// group (head, face, neck...) and each accessory lists the groups it fits. The way to read them follows the research of the
/// Pokopia-Editor project (cycalo, GPL-3.0). The numbers are the ones of the 3.0.0 dump.
/// </summary>
public static class AccessoryInfo
{
    public const int SlotCount = 8;

    private sealed record Part(int Group, Dictionary<string, string> Names);
    private sealed record Accessory(int Item, int[] Groups);

    private static readonly Dictionary<int, Part> Parts = [];
    private static readonly Dictionary<int, Accessory> Accessories = [];
    private static readonly Dictionary<int, int[]> Residents = [];

    static AccessoryInfo()
    {
        var assembly = typeof(AccessoryInfo).Assembly;
        var name = Array.Find(assembly.GetManifestResourceNames(), z => z.EndsWith(".accessories.json", StringComparison.OrdinalIgnoreCase));
        if (name == null)
            return;
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        using var doc = JsonDocument.Parse(reader.ReadToEnd());
        foreach (var property in doc.RootElement.GetProperty("parts").EnumerateObject())
        {
            var array = property.Value;
            Parts[int.Parse(property.Name)] = new Part(array[0].GetInt32(),
                array[1].EnumerateObject().ToDictionary(z => z.Name, z => z.Value.GetString() ?? string.Empty));
        }
        foreach (var property in doc.RootElement.GetProperty("items").EnumerateObject())
            Accessories[int.Parse(property.Name)] = new Accessory(property.Value[0].GetInt32(), [.. property.Value[1].EnumerateArray().Select(z => z.GetInt32())]);
        foreach (var property in doc.RootElement.GetProperty("residents").EnumerateObject())
            Residents[int.Parse(property.Name)] = [.. property.Value.EnumerateArray().Select(z => z.GetInt32())];
    }

    /// <summary>True when the program has the accessory data.</summary>
    public static bool IsAvailable => Accessories.Count != 0 && Residents.Count != 0;

    /// <summary>The places where this resident can wear something (empty when it has none).</summary>
    public static IReadOnlyList<AccessorySlot> GetSlots(int resident) => !Residents.TryGetValue(resident, out var parts) ? []
        : [.. parts.Select((part, slot) => new AccessorySlot(slot, part)).Where(z => z.Part != 0 && Parts.ContainsKey(z.Part))];

    /// <summary>The places of a resident in the order they are shown: head, face, neck, back, tail, anything else.</summary>
    public static IReadOnlyList<AccessorySlot> GetOrderedSlots(int resident) =>
        [.. GetSlots(resident).OrderBy(z => ShowOrder(z.Part)).ThenBy(z => z.Slot)];

    private static double ShowOrder(int part) => !Parts.TryGetValue(part, out var info) ? 99
        : info.Group switch { 7 => 1.5, 8 => 2.5, var group => group };

    /// <summary>The name of a body part, in the language of the program.</summary>
    public static string GetPartName(int part)
    {
        if (!Parts.TryGetValue(part, out var info))
            return $"Part {part}";
        return info.Names.TryGetValue(GameInfo.CurrentLanguage, out var name) && name.Length != 0 ? name
            : info.Names.TryGetValue(GameLanguage.DefaultLanguage, out var english) ? english : $"Part {part}";
    }

    /// <summary>The accessory numbers that fit this body part, in the order of the item list.</summary>
    public static IReadOnlyList<int> GetChoices(int part) => !Parts.TryGetValue(part, out var info) ? []
        : [.. Accessories.Where(z => z.Value.Groups.Contains(info.Group)).Select(z => z.Key).Order()];

    public static bool Fits(int part, int number) => number == 0 || GetChoices(part).Contains(number);

    /// <summary>The item number that carries the name of the accessory.</summary>
    public static int GetItem(int number) => Accessories.TryGetValue(number, out var accessory) ? accessory.Item : 0;

    public static string GetName(int number)
    {
        var item = GetItem(number);
        var names = GameInfo.Strings.itemlist;
        return item > 0 && item < names.Length && names[item].Length != 0 ? names[item] : $"Accessory {number}";
    }
}
