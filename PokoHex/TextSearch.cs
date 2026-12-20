using System;
using System.Linq;

namespace PokoHex;

/// <summary>
/// The same forgiving search for every list of the program: no accents, no capital letters, several words in any order,
/// the beginning of a word, a number, and one or two typos in a long word. No windows in here, so it can be tested alone.
/// </summary>
public static class TextSearch
{
    /// <summary>True when everything typed matches the text. Empty text typed matches everything.</summary>
    /// <param name="query">What the person typed.</param>
    /// <param name="text">The name of the entry.</param>
    /// <param name="number">The number of the entry (it can be found by typing it), or -1.</param>
    /// <param name="extra">More words that also count (the name in English, for example).</param>
    public static bool Matches(string query, string text, int number = -1, string? extra = null)
    {
        var folded = ItemSearch.Fold(query).Trim();
        if (folded.Length == 0)
            return true;
        var tokens = folded.Split([' ', '-', '(', ')', '#', ',', '.', '/', ':', '&'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return true;
        var whole = ItemSearch.Fold(extra == null ? text : text + " " + extra);
        var words = ItemSearch.Words(whole);
        return tokens.All(token => TokenMatches(token, whole, words, number));
    }

    private static bool TokenMatches(string token, string whole, string[] words, int number)
    {
        if (number >= 0 && token.All(char.IsDigit))
        {
            if (token.TrimStart('0').Length == 0 ? number == 0 : number.ToString() == token.TrimStart('0'))
                return true;
            if (token.Length >= 3 && number.ToString("D4").StartsWith(token, StringComparison.Ordinal))
                return true;
        }
        if (words.Any(w => w.StartsWith(token, StringComparison.Ordinal)))
            return true;
        if (whole.Contains(token, StringComparison.Ordinal))
            return true;
        if (token.Length >= 4)
        {
            var allowed = token.Length >= 7 ? 2 : 1;
            return words.Any(w => Math.Abs(w.Length - token.Length) <= allowed && ItemSearch.Distance(token, w) <= allowed);
        }
        return false;
    }
}
