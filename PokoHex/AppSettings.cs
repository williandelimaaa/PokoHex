using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PokoHex.Core;

namespace PokoHex;

/// <summary>What the program remembers between runs: the language of the item names and the languages the search looks in.</summary>
public static class AppSettings
{
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PokoHex", "settings.txt");

    /// <summary>The language of the item names, like "en" or "pt".</summary>
    public static string ItemLanguage { get; set; } = GameLanguage.DefaultLanguage;

    /// <summary>How the list of results is grouped: 0 not grouped, 1 by favorite, 2 by category.</summary>
    public static int GroupMode { get; set; }

    private static bool IsLanguage(string code) => Enumerable.Range(0, GameLanguage.LanguageCount).Any(i => GameLanguage.Language2Char(i) == code);

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var parts = line.Split('=', 2);
                if (parts.Length != 2)
                    continue;
                var key = parts[0].Trim();
                var value = parts[1].Trim();
                if (key == "itemLanguage" && IsLanguage(value))
                    ItemLanguage = value;
                else if (key == "groupMode" && int.TryParse(value, out var mode) && mode is >= 0 and <= 2)
                    GroupMode = mode;
                else if (key == "searchLanguages")
                    ItemSearch.EnabledLanguages = value == "all" ? null : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(IsLanguage).ToHashSet();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var languages = ItemSearch.EnabledLanguages == null ? "all" : string.Join(",", ItemSearch.EnabledLanguages.OrderBy(z => z, StringComparer.Ordinal));
            File.WriteAllLines(FilePath, [$"itemLanguage={ItemLanguage}", $"searchLanguages={languages}", $"groupMode={GroupMode}"]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
