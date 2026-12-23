using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PokoHex.Core;

namespace PokoHex;

/// <summary>The search rules for the item lists: name, number, typos, category and paint. No windows in here, so it can be tested alone.</summary>
public static class ItemSearch
{
    public const int AnyPaint = 0;
    public const int CanPaint = 1;
    public const int CanPattern = 2;
    public const int NoPaint = 3;

    /// <summary>
    /// Lower case, no accents, so "Pokémon" and "pokemon" are the same word. Only Latin letters lose accents:
    /// Japanese, Korean and Chinese letters are kept as they are (only the width is normalized).
    /// </summary>
    public static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKC))
        {
            if (c < 0x80)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
            else if (c < 0x250)
            {
                foreach (var d in c.ToString().Normalize(NormalizationForm.FormD))
                    if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark)
                        sb.Append(char.ToLowerInvariant(d));
            }
            else if (c >= 0x30A1 && c <= 0x30F6)
            {
                // Katakana and hiragana are the same sounds: typing "にんじん" finds ニンジン.
                sb.Append((char)(c - 0x60));
            }
            else
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }

    public static string[] Words(string folded) => folded.Split([' ', '-', '(', ')', '#', '\'', '’', ',', '.', '/', ':', '&', '"', '“', '”', '♪', '!', '?'], StringSplitOptions.RemoveEmptyEntries);

    private static bool IsSubsequence(string token, string text)
    {
        int i = 0;
        foreach (var c in text)
            if (i < token.Length && c == token[i])
                i++;
        return i == token.Length;
    }

    /// <summary>Edit distance where swapping two neighbouring letters counts as one mistake.</summary>
    public static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        }
        return d[a.Length, b.Length];
    }

    /// <summary>Lower is better. -1 means this word does not match the item at all.</summary>
    public static int TokenScore(string token, ushort id, string name, string[] words, string categoryText)
    {
        if (token.All(char.IsDigit) && int.TryParse(token, out var number))
        {
            if (id == number)
                return 0;
            if (token.Length >= 3 && id.ToString("D4").StartsWith(token, StringComparison.Ordinal))
                return 1;
        }
        if (words.Any(w => w == token))
            return 0;
        if (words.Any(w => w.StartsWith(token, StringComparison.Ordinal)))
            return 1;
        if (name.Contains(token, StringComparison.Ordinal))
            return 2;
        if (token.Length >= 4)
        {
            var allowed = token.Length >= 7 ? 2 : 1;
            if (words.Any(w => Math.Abs(w.Length - token.Length) <= allowed && Distance(token, w) <= allowed))
                return 4;
        }
        if (token.Length >= 2 && IsSubsequence(token, name.Replace(" ", string.Empty)))
            return 6;
        if (categoryText.Length != 0 && categoryText.Contains(token, StringComparison.Ordinal))
            return 5;
        return -1;
    }

    // ---- Search in every language -------------------------------------------------------------------------

    private sealed class LanguageIndex
    {
        public string Code = string.Empty;
        public string[] Raw = [];
        public string[] Folded = [];
        public string[][] Words = [];
    }

    private static readonly System.Text.RegularExpressions.Regex Ruby = new("<([^:<>]+):([^<>]*)>");

    private static LanguageIndex[]? Index;

    private static LanguageIndex[] GetIndex()
    {
        if (Index != null)
            return Index;
        var list = new List<LanguageIndex>();
        for (int i = 0; i < GameLanguage.LanguageCount; i++)
        {
            var code = GameLanguage.Language2Char(i);
            var raw = (string[])GameInfo.GetStrings(code).itemlist.Clone();
            var folded = new string[raw.Length];
            var words = new string[raw.Length][];
            for (int k = 0; k < raw.Length; k++)
            {
                var text = raw[k];
                if (text.Contains('<'))
                {
                    // Japanese writes kanji with the reading inside: <月:がつ>. Show the kanji, search both.
                    var readings = Ruby.Replace(text, "$2");
                    text = Ruby.Replace(text, "$1");
                    raw[k] = text;
                    folded[k] = Fold(text + " " + readings);
                }
                else
                {
                    folded[k] = Fold(text);
                }
                words[k] = Words(folded[k]);
            }
            list.Add(new LanguageIndex { Code = code, Raw = raw, Folded = folded, Words = words });
        }
        return Index = list.ToArray();
    }

    /// <summary>The languages the search may also look in (the one on screen is always searched). Null means all of them.</summary>
    public static HashSet<string>? EnabledLanguages { get; set; }

    private const int ForeignBase = 3;

    private static readonly string[] LatinLanguages = ["en", "pt", "de", "es", "fr", "it"];

    /// <summary>Which languages a typed word can belong to, from the letters it uses.</summary>
    public static string[] LanguagesFor(string token)
    {
        bool kana = false, hangul = false, han = false;
        foreach (var c in token)
        {
            if ((c >= 0x3040 && c <= 0x30FF) || (c >= 0x31F0 && c <= 0x31FF) || c == 0x30FC)
                kana = true;
            else if ((c >= 0xAC00 && c <= 0xD7AF) || (c >= 0x1100 && c <= 0x11FF) || (c >= 0x3130 && c <= 0x318F))
                hangul = true;
            else if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF))
                han = true;
        }
        if (!kana && !hangul && !han)
            return LatinLanguages;
        var result = new List<string>();
        if (kana || han)
            result.Add("jp");
        if (han && !kana)
        {
            result.Add("zhs");
            result.Add("zht");
        }
        if (hangul)
            result.Add("ko");
        return result.ToArray();
    }

    private static bool HasAsianLetters(string token) => LanguagesFor(token) != LatinLanguages;

    /// <summary>
    /// Looks for the word in the item's names in the other languages (the one on screen is not repeated).
    /// Only whole words, beginnings of words and pieces of words count: no typo or loose matching, to keep the list clean.
    /// Returns a score: a whole word found in another language ranks after the exact, beginning and piece-of-word matches in the
    /// language on screen but before typo and loose matches there; the other kinds rank after typos. Or -1.
    /// </summary>
    private static int ForeignScore(string token, ushort id, out (string Language, string Name) hit)
    {
        hit = default;
        var best = -1;
        var asian = HasAsianLetters(token);
        if (token.Length < 2 && !asian)
            return -1;
        var current = GameInfo.CurrentLanguage;
        var index = GetIndex();
        foreach (var code in LanguagesFor(token))
        {
            if (code == current || (EnabledLanguages != null && !EnabledLanguages.Contains(code)))
                continue;
            var language = Array.Find(index, z => z.Code == code);
            if (language == null || id >= language.Folded.Length)
                continue;
            var name = language.Folded[id];
            if (name.Length == 0)
                continue;
            int score;
            if (Array.IndexOf(language.Words[id], token) >= 0)
                score = ForeignBase;
            else if (Array.Exists(language.Words[id], w => w.StartsWith(token, StringComparison.Ordinal)))
                score = ForeignBase + 2;
            else if ((token.Length >= 3 || asian) && name.Contains(token, StringComparison.Ordinal))
                score = ForeignBase + 3;
            else
                continue;
            if (best < 0 || score < best)
            {
                best = score;
                hit = (code, language.Raw[id]);
            }
        }
        return best;
    }

    private static readonly Dictionary<(int Group, string Language), string> FoldedGroupNames = [];

    private static string FoldedGroupName(int group, string language)
    {
        if (!FoldedGroupNames.TryGetValue((group, language), out var name))
        {
            var raw = ItemFavorites.GroupName(group, language);
            FoldedGroupNames[(group, language)] = name = Fold(raw);
        }
        return name;
    }

    /// <summary>
    /// How well the typed text matches a favorite group of the item ("lots of water", "luxury"): the group name in the language on
    /// screen first, then in the other languages the search looks in. -1 when none does. The text must be a few letters long.
    /// </summary>
    public static int FavoriteScore(string foldedQuery, ushort id)
    {
        if (foldedQuery.Length == 0 || foldedQuery.All(char.IsDigit) || !ItemFavorites.HasGroups(id))
            return -1;
        var asian = HasAsianLetters(foldedQuery);
        if (foldedQuery.Length < 3 && !asian)
            return -1;
        var best = -1;
        var current = GameInfo.CurrentLanguage;
        var codes = LanguagesFor(foldedQuery);
        foreach (var group in ItemFavorites.GroupsOf(id))
        {
            foreach (var code in codes.Append(current).Distinct())
            {
                if (code != current && EnabledLanguages != null && !EnabledLanguages.Contains(code))
                    continue;
                var name = FoldedGroupName(group, code);
                if (name.Length == 0 || !name.Contains(foldedQuery, StringComparison.Ordinal))
                    continue;
                var score = code == current ? 4 : ForeignBase + 1;
                if (best < 0 || score < best)
                    best = score;
            }
        }
        return best;
    }

    /// <summary>
    /// Filters and orders an item list. The empty item (number 0) always stays, first.
    /// <paramref name="category"/> is an index of <see cref="ItemCategories.All"/>, or -1 for all.
    /// <paramref name="notes"/> receives, for items found by a name in another language, that language and name (to show why they appear).
    /// <paramref name="categoryTexts"/> gives, for each category index, the words a person may type for it (already folded).
    /// </summary>
    public static ItemInfo[] Filter(IEnumerable<ItemInfo> items, string query, int category, int paint, IReadOnlyList<string> categoryTexts,
        Dictionary<ushort, (string Language, string Name)>? notes = null, int favorite = -1, int origin = -1)
    {
        var folded = Fold(query ?? string.Empty);
        var tokens = Fold(query ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var other = ItemCategories.All.Length - 1;
        var result = new List<(ItemInfo Item, int Score)>();
        notes?.Clear();
        ItemInfo? empty = null;
        foreach (var item in items)
        {
            if (item.Value == 0)
            {
                empty ??= item;
                continue;
            }
            if (favorite >= 0 && !ItemFavorites.GroupsOf(item.Value).Contains(favorite))
                continue;
            if (origin >= 0 && (int)ItemOrigin.Of(item.Value) != origin)
                continue;
            var itemCategory = ItemCategories.Of(item.Value);
            if (category >= 0 && itemCategory != category && !(category == other && itemCategory < 0 && ItemInfo.GetMenuIcon(item.Value) != 0))
                continue;
            if (paint != AnyPaint)
            {
                var colors = ItemPaintInfo.GetColorCount(item.Value);
                var ok = paint switch
                {
                    CanPaint => colors > 0,
                    CanPattern => ItemPaintInfo.AllowsPattern(item.Value),
                    NoPaint => colors == 0,
                    _ => true,
                };
                if (!ok)
                    continue;
            }
            var score = 0;
            if (tokens.Length != 0)
            {
                var name = Fold(item.Text);
                var words = Words(name);
                var catText = itemCategory >= 0 && itemCategory < categoryTexts.Count ? categoryTexts[itemCategory] : string.Empty;
                foreach (var token in tokens)
                {
                    var s = TokenScore(token, item.Value, name, words, catText);
                    if (!token.All(char.IsDigit))
                    {
                        var f = ForeignScore(token, item.Value, out var hit);
                        if (f >= 0 && (s < 0 || f < s))
                        {
                            s = f;
                            notes?.TryAdd(item.Value, hit);
                        }
                    }
                    if (s < 0)
                    {
                        score = -1;
                        break;
                    }
                    score += s;
                }
                // The words may also be (a part of) the name of one of the item's favorite groups, like "lots of water".
                var group = FavoriteScore(folded, item.Value);
                if (group >= 0 && (score < 0 || group < score))
                    score = group;
                if (score < 0)
                    continue;
            }
            result.Add((item, score));
        }
        var ordered = result.OrderBy(z => z.Score).ThenBy(z => z.Item.Text, StringComparer.CurrentCultureIgnoreCase).ThenBy(z => z.Item.Value).Select(z => z.Item);
        if (empty != null)
            ordered = ordered.Prepend(empty);
        return ordered.ToArray();
    }
}
