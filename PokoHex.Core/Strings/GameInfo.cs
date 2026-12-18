using System;

namespace PokoHex.Core;

public static class GameInfo
{
    private static readonly GameStrings?[] Languages = new GameStrings[GameLanguage.LanguageCount];

    /// <summary>When true, English item names start with a capital letter, like in the game. Display only: saves keep item numbers.</summary>
    public static bool CapitalizeItemNames { get; private set; }

    public static string CurrentLanguage { get; private set; } = GameLanguage.DefaultLanguage;
    public static GameStrings Strings { get; private set; } = GetStrings(CurrentLanguage);

    public static GameStrings GetStrings(string language)
    {
        var index = GameLanguage.GetLanguageIndex(language);
        return Languages[index] ??= new GameStrings(GameLanguage.Language2Char(index));
    }

    public static void SetCapitalizeItemNames(bool value)
    {
        if (value == CapitalizeItemNames)
            return;
        CapitalizeItemNames = value;
        Array.Clear(Languages);
        Strings = GetStrings(CurrentLanguage);
    }

    public static void SetLanguage2Char(int index)
    {
        CurrentLanguage = GameLanguage.Language2Char(index);
        Strings = GetStrings(CurrentLanguage);
    }
}
