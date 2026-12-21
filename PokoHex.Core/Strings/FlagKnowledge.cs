using System.Collections.Generic;

namespace PokoHex.Core;

/// <summary>How sure we are about what a function flag does.</summary>
public enum FlagCertainty
{
    /// <summary>Checked in the game.</summary>
    Tested,
    /// <summary>Read from the game's own code and data, not tested in the game.</summary>
    GameData,
    /// <summary>The most likely meaning, not confirmed.</summary>
    Guess,
}

public sealed record FlagDetail(string Name, string Group, FlagCertainty Certainty);

/// <summary>
/// What each function flag is for. The names come from the research of the Pokopia-Editor project (cycalo),
/// and from the earlier PokoHex names. Flags that are not here still work, they just have no name yet.
/// </summary>
public static class FlagKnowledge
{
    public static readonly string[] Groups =
    [
        "Moves & travel", "Specialties", "Food & cooking", "Bag & upgrades", "Poké Center & PC",
        "Crafting & painting", "Pokémon comfort info", "Areas & story", "Game & menus",
    ];

    public static readonly IReadOnlyDictionary<int, FlagDetail> Details = new Dictionary<int, FlagDetail>
    {
        [54] = new("Liquid absorption (Water Gun)", "Moves & travel", FlagCertainty.Tested),
        [56] = new("Surf permission", "Moves & travel", FlagCertainty.Tested),
        [57] = new("Glide permission", "Moves & travel", FlagCertainty.Tested),
        [148] = new("Dive (Surf)", "Moves & travel", FlagCertainty.Tested),
        [82] = new("Jump unlocked", "Moves & travel", FlagCertainty.Guess),
        [15] = new("Rock Smash learned", "Moves & travel", FlagCertainty.Guess),
        [20] = new("Stockpile / Spit Out", "Moves & travel", FlagCertainty.Guess),
        [53] = new("Stockpile / Spit Out", "Moves & travel", FlagCertainty.Guess),
        [79] = new("Paint specialty unlocked (Painting)", "Specialties", FlagCertainty.GameData),
        [84] = new("Gather Honey specialty unlocked", "Specialties", FlagCertainty.GameData),
        [99] = new("Illuminate specialty unlocked", "Specialties", FlagCertainty.GameData),
        [109] = new("Yawn specialty unlocked", "Specialties", FlagCertainty.GameData),
        [116] = new("Engineer specialty unlocked", "Specialties", FlagCertainty.GameData),
        [118] = new("DJ specialty unlocked", "Specialties", FlagCertainty.GameData),
        [32] = new("Storage specialty", "Specialties", FlagCertainty.Guess),
        [33] = new("Storage specialty", "Specialties", FlagCertainty.Guess),
        [47] = new("Grow specialty", "Specialties", FlagCertainty.Guess),
        [71] = new("Leafage food boost", "Food & cooking", FlagCertainty.Tested),
        [72] = new("Cut food boost", "Food & cooking", FlagCertainty.Tested),
        [73] = new("Water Gun food boost", "Food & cooking", FlagCertainty.Tested),
        [74] = new("Rock Smash food boost", "Food & cooking", FlagCertainty.Tested),
        [125] = new("Rock Smash extra food effect", "Food & cooking", FlagCertainty.Tested),
        [153] = new("Surf food boost", "Food & cooking", FlagCertainty.Tested),
        [67] = new("Cooking: cutting board", "Food & cooking", FlagCertainty.Guess),
        [69] = new("Cooking: cutting board", "Food & cooking", FlagCertainty.Guess),
        [68] = new("Cooking: bread oven", "Food & cooking", FlagCertainty.Guess),
        [70] = new("Cooking: frying pan", "Food & cooking", FlagCertainty.Guess),
        [63] = new("Bag upgrade 1 (30 slots)", "Bag & upgrades", FlagCertainty.GameData),
        [64] = new("Bag upgrade 2 (60 slots)", "Bag & upgrades", FlagCertainty.GameData),
        [65] = new("Bag upgrade 3 (90 slots)", "Bag & upgrades", FlagCertainty.GameData),
        [66] = new("Bag upgrade 4 (120 slots)", "Bag & upgrades", FlagCertainty.GameData),
        [102] = new("PP upgrade 1", "Bag & upgrades", FlagCertainty.GameData),
        [103] = new("PP upgrade 2", "Bag & upgrades", FlagCertainty.GameData),
        [104] = new("PP upgrade 3", "Bag & upgrades", FlagCertainty.GameData),
        [105] = new("PP upgrade 4", "Bag & upgrades", FlagCertainty.GameData),
        [107] = new("Handy bag bought (secondary bar)", "Bag & upgrades", FlagCertainty.GameData),
        [129] = new("Tripod bought", "Bag & upgrades", FlagCertainty.GameData),
        [7] = new("Poké Center PC unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [27] = new("PC challenges unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [28] = new("PC Link Play unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [30] = new("PC shop unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [108] = new("PC stamps unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [114] = new("PC appraisal unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [133] = new("PC environment level unlocked", "Poké Center & PC", FlagCertainty.Guess),
        [4] = new("Pokémon Center healing", "Poké Center & PC", FlagCertainty.Guess),
        [3] = new("Workbench unlocked", "Crafting & painting", FlagCertainty.Guess),
        [135] = new("Workbench Craft option", "Crafting & painting", FlagCertainty.Guess),
        [77] = new("Patterns unlocked (needs Painting)", "Crafting & painting", FlagCertainty.Guess),
        [78] = new("Multiple paint areas unlocked (needs Painting)", "Crafting & painting", FlagCertainty.Guess),
        [22] = new("Environment level shown", "Pokémon comfort info", FlagCertainty.Guess),
        [23] = new("Home brightness shown", "Pokémon comfort info", FlagCertainty.Guess),
        [24] = new("Home temperature shown", "Pokémon comfort info", FlagCertainty.Guess),
        [25] = new("Home humidity shown", "Pokémon comfort info", FlagCertainty.Guess),
        [26] = new("Things Pokémon like shown", "Pokémon comfort info", FlagCertainty.Guess),
        [37] = new("Food comfort shown", "Pokémon comfort info", FlagCertainty.Guess),
        [38] = new("Things Pokémon dislike shown", "Pokémon comfort info", FlagCertainty.Guess),
        [11] = new("Pokémon traces / habitat clues", "Pokémon comfort info", FlagCertainty.Guess),
        [86] = new("Withered Wasteland milestone", "Areas & story", FlagCertainty.GameData),
        [87] = new("Bleak Beach milestone", "Areas & story", FlagCertainty.GameData),
        [88] = new("Rocky Ridges milestone", "Areas & story", FlagCertainty.GameData),
        [89] = new("Sparkling Skylands milestone", "Areas & story", FlagCertainty.GameData),
        [151] = new("Bubbly Basin milestone", "Areas & story", FlagCertainty.GameData),
        [149] = new("Bubbly Basin access", "Areas & story", FlagCertainty.Guess),
        [150] = new("Bubbly Basin access", "Areas & story", FlagCertainty.Guess),
        [18] = new("Wake at home on load", "Game & menus", FlagCertainty.Guess),
        [76] = new("Pause menu unlocked", "Game & menus", FlagCertainty.Guess),
        [19] = new("Game treats it as on whatever the save says", "Game & menus", FlagCertainty.GameData),
        [142] = new("Never set by the game (cut feature?)", "Game & menus", FlagCertainty.GameData),
        [80] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [81] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [83] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [85] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [94] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [110] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [111] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [112] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [113] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
        [154] = new("Not used (the game never sets it)", "Game & menus", FlagCertainty.GameData),
    };

    public static FlagDetail? Get(int index) => Details.TryGetValue(index, out var detail) ? detail : null;
}
