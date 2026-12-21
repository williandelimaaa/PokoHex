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

    // The window as it was when the program was closed.
    public static int WindowX { get; set; }
    public static int WindowY { get; set; }
    public static int WindowWidth { get; set; }
    public static int WindowHeight { get; set; }
    public static bool WindowMaximized { get; set; }
    public static string LastTab { get; set; } = string.Empty;

    /// <summary>True when the program opens the save folder it worked on last when it starts (the File menu turns it on or off).</summary>
    public static bool OpenLastSave { get; set; } = true;
    /// <summary>When on, an item that is chosen for an empty slot starts with 99 instead of 1.</summary>
    public static bool NewItems99 { get; set; }

    /// <summary>True when the item lists (Items, Storage, Favorites) are shown as a grid of tiles instead of a list.</summary>
    /// <summary>Items are shown as a grid unless the person chose the list. (Saved as "itemList", so the grid is also the start for those who tried the first version.)</summary>
    public static bool ItemGrid { get; set; } = true;

    /// <summary>The save folder that was opened last.</summary>
    public static string LastSavePath { get; set; } = string.Empty;

    /// <summary>True when the dark look is chosen. It is used the next time the program starts.</summary>
    public static bool DarkTheme { get; set; }

    /// <summary>True when the opening screen is shown (turned on unless the menu turned it off).</summary>
    public static bool ShowSplash { get; set; } = true;

    /// <summary>Reads only the look (light or dark) and the opening screen, early, before the first window exists.</summary>
    public static void LoadTheme()
    {
        try
        {
            if (!File.Exists(FilePath))
                return;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                if (line.Trim() == "theme=dark")
                    DarkTheme = true;
                else if (line.Trim() == "splash=off")
                    ShowSplash = false;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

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
                else if (key == "windowX" && int.TryParse(value, out var x))
                    WindowX = x;
                else if (key == "windowY" && int.TryParse(value, out var y))
                    WindowY = y;
                else if (key == "windowWidth" && int.TryParse(value, out var w))
                    WindowWidth = w;
                else if (key == "windowHeight" && int.TryParse(value, out var h))
                    WindowHeight = h;
                else if (key == "windowMaximized")
                    WindowMaximized = value == "1";
                else if (key == "lastTab")
                    LastTab = value;
                else if (key == "openLastSave")
                    OpenLastSave = value != "0";
                else if (key == "newItems99")
                    NewItems99 = value == "1";
                else if (key == "itemList")
                    ItemGrid = value != "1";
                else if (key == "lastSave")
                    LastSavePath = value;
                else if (key == "theme")
                    DarkTheme = value == "dark";
                else if (key == "splash")
                    ShowSplash = value != "off";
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
            File.WriteAllLines(FilePath, [$"itemLanguage={ItemLanguage}", $"searchLanguages={languages}", $"groupMode={GroupMode}",
                $"windowX={WindowX}", $"windowY={WindowY}", $"windowWidth={WindowWidth}", $"windowHeight={WindowHeight}", $"windowMaximized={(WindowMaximized ? 1 : 0)}", $"lastTab={LastTab}", $"theme={(DarkTheme ? "dark" : "light")}", $"splash={(ShowSplash ? "on" : "off")}",
                $"openLastSave={(OpenLastSave ? 1 : 0)}", $"newItems99={(NewItems99 ? 1 : 0)}", $"itemList={(ItemGrid ? 0 : 1)}", $"lastSave={LastSavePath}"]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
