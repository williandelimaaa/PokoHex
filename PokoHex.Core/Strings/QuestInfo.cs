using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace PokoHex.Core;

public enum QuestKind { Step, Request, MainStory }

/// <summary>One thing a quest does when it starts or ends and that PokoHex can also do in the save.</summary>
public enum QuestEffectType { Flag, FlagOff, Move, Recipe }

public readonly record struct QuestEffect(QuestEffectType Type, int Value);

/// <summary>
/// What is known about the quests, from the game's quest table and from names that players mapped in the game
/// (MrGrangerplays for the Withered Wasteland). Data from the Pokopia-Editor project (cycalo).
/// </summary>
public static class QuestInfo
{
    private sealed record Row(int Kind, string? Title, List<List<int>> Start, List<List<int>> Done);

    private static readonly Dictionary<int, Row> Rows = Load();
    private static readonly Dictionary<int, string> MappedNames = LoadNames();

    private static readonly (int First, int Last, int Area)[] Areas = [(1, 160, 1), (161, 320, 2), (321, 480, 3), (481, 640, 4), (801, 1000, 5)];

    private static string? ReadText(string file)
    {
        var assembly = typeof(QuestInfo).Assembly;
        var name = Array.Find(assembly.GetManifestResourceNames(), z => z.EndsWith("." + file, StringComparison.OrdinalIgnoreCase));
        if (name == null)
            return null;
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static Dictionary<int, Row> Load()
    {
        var result = new Dictionary<int, Row>();
        var text = ReadText("quests.json");
        if (text == null)
            return result;
        using var doc = JsonDocument.Parse(text);
        foreach (var property in doc.RootElement.EnumerateObject())
        {
            if (!int.TryParse(property.Name, out var id))
                continue;
            var value = property.Value;
            result[id] = new Row(
                value.TryGetProperty("kind", out var kind) ? kind.GetInt32() : 0,
                value.TryGetProperty("title", out var title) ? title.GetString() : null,
                Commands(value, "start"), Commands(value, "done"));
        }
        return result;
    }

    private static List<List<int>> Commands(JsonElement value, string name)
    {
        var list = new List<List<int>>();
        if (value.TryGetProperty(name, out var array))
            foreach (var command in array.EnumerateArray())
                list.Add([.. command.EnumerateArray().Select(z => z.GetInt32())]);
        return list;
    }

    private static Dictionary<int, string> LoadNames()
    {
        var result = new Dictionary<int, string>();
        var text = ReadText("quest_names.json");
        if (text == null)
            return result;
        using var doc = JsonDocument.Parse(text);
        if (doc.RootElement.TryGetProperty("names", out var names))
            foreach (var property in names.EnumerateObject())
                if (int.TryParse(property.Name, out var id))
                    result[id] = property.Value.GetString() ?? string.Empty;
        return result;
    }

    /// <summary>The quest numbers that exist in a 2.0.x save (1 to 1000) and are in the game's quest table.</summary>
    public static IEnumerable<int> GetIds() => Rows.Keys.Where(z => z is >= 1 and < SaveLayout.MaxQuestCount).Order();

    public static string GetName(int id) => Rows.TryGetValue(id, out var row) && !string.IsNullOrEmpty(row.Title) ? row.Title
        : MappedNames.TryGetValue(id, out var name) ? name : string.Empty;

    public static bool HasName(int id) => GetName(id).Length != 0;

    public static QuestKind GetKind(int id) => !Rows.TryGetValue(id, out var row) ? QuestKind.Step
        : row.Kind == 1 ? QuestKind.Request : row.Kind is 7 or 9 or 15 or 18 ? QuestKind.MainStory : QuestKind.Step;

    /// <summary>0 for quests that belong to no area (the "other quests" group), else the area number from 1.</summary>
    public static int GetArea(int id)
    {
        foreach (var (first, last, area) in Areas)
            if (id >= first && id <= last)
                return area;
        return 0;
    }

    public static string GetAreaName(int area) => area > 0 && area < GameInfo.Strings.arealist.Length && GameInfo.Strings.arealist[area].Length != 0
        ? GameInfo.Strings.arealist[area] : area == 0 ? "Other quests" : $"Area {area}";

    /// <summary>What the quest does when it starts (start = true) or when it is done, only the parts that live in the save file.</summary>
    public static IEnumerable<QuestEffect> GetEffects(int id, bool start)
    {
        if (!Rows.TryGetValue(id, out var row))
            yield break;
        foreach (var command in start ? row.Start : row.Done)
        {
            if (command.Count == 0)
                continue;
            switch (command[0])
            {
                case 1:
                    foreach (var flag in command.Skip(1).Take(4).Where(z => z != 0))
                        yield return new QuestEffect(QuestEffectType.Flag, flag);
                    break;
                case 0x19 when command.Count > 2:
                    yield return new QuestEffect(command[2] != 0 ? QuestEffectType.Flag : QuestEffectType.FlagOff, command[1]);
                    break;
                case 2 when command.Count > 1:
                    yield return new QuestEffect(QuestEffectType.Move, command[1]);
                    break;
                case 3 when command.Count > 1:
                    yield return new QuestEffect(QuestEffectType.Recipe, command[1]);
                    break;
            }
        }
    }
}
