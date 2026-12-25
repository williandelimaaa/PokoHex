using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>The "Quick actions" part of the Player tab: one list with every do-it-for-everything action and the "new items start with 99" switch, each with a mark that tells its state.</summary>
public partial class Main
{
    /// <summary>Life Coins given by the "max" action. The game's own limit is not known, so this is a high but ordinary number.</summary>
    private const int MaxLifeCoinsShortcut = 999999;

    private static readonly int[] BagUpgradeFlags = [63, 64, 65, 66, 107];

    private void InitQuickActions()
    {
        var quick = Editor_Quick;
        quick.AddHeader("Player and residents");
        quick.AddAction("Max friendship (all residents)", "Sets the friendship of every resident to the maximum.", () => B_MaxFriends_Click(this, EventArgs.Empty),
            () => SAV == null ? -1 : SAV.Common.Villagers.Count(z => !z.IsEmpty && z.Friendship < Villager.FriendshipTierMaximum));
        quick.AddAction("Max Life Coins", "Sets the Life Coins to 999,999.", MaxLifeCoins,
            () => SAV?.Common.LifeCoinsEditable != true ? -1 : NUD_LifeCoins.Value >= MaxLifeCoinsShortcut ? 0 : 1, "Below the maximum");
        quick.AddAction("Learn all moves", "The player learns every move of the game.", LearnAllMoves,
            () => SAV?.Common.Abilities is { } abilities ? Enumerable.Range(1, PlayerAbilities.SkillCount - 1).Where(Skill.IsPublic).Count(z => !abilities.IsSkillLearned(z)) : -1);
        quick.AddAction("Learn all emotes", "The player learns every emote of the game.", () => B_AllEmotes_Click(this, EventArgs.Empty),
            () => SAV?.Common.Abilities is { } abilities ? Enumerable.Range(1, abilities.Reactions.Length - 1).Count(z => Reaction.IsPublic(z) && !abilities.Reactions[z].Learned) : -1);
        quick.AddAction("Unlock all outfits and hairstyles", "Marks every outfit and hairstyle as owned.", () => B_AllWardrobe_Click(this, EventArgs.Empty),
            () => SAV?.Common.Wardrobe is { } wardrobe ? WardrobeInfo.All.Count(z => !wardrobe.IsOwned(z.Id)) : -1);

        quick.AddHeader("Bag and items");
        quick.AddAction("99 of every item", "Every item in the bag and in the storage boxes gets 99.", () => B_Max99_Click(this, EventArgs.Empty), CountBelow99);
        quick.AddAction("Unlock all bag upgrades", "Turns on the five bag upgrades (more bag slots).", UnlockBagUpgrades,
            () => SAV?.Common.Flags is { } flags ? BagUpgradeFlags.Count(z => !flags.GetFlag(z)) : -1);
        // A switch (a button that stays pressed): new items get 99 instead of 1.
        quick.AddSwitch("New items start with 99", "Items you add start with 99 instead of 1.", () => AppSettings.NewItems99, on =>
        {
            AppSettings.NewItems99 = on;
            AppSettings.Save();
            Editor_Favorites?.UseDefaultAmount(on);
            Editor_Library?.UseDefaultAmount(on);
            if (!Loading)
                L_Status.Text = Loc.T(on ? "New items will start with 99." : "New items will start with 1 again.");
        });
        if (AppSettings.NewItems99)
            Editor_Favorites?.UseDefaultAmount(true);
        if (AppSettings.NewItems99)
            Editor_Library?.UseDefaultAmount(true);

        quick.AddHeader("Collections");
        quick.AddAction("Unlock all crafting recipes", "Every crafting recipe becomes available.", () => UnlockCatalogue(CatalogueType.Crafting, "crafting recipes"), () => MissingInCatalogue(CatalogueType.Crafting));
        quick.AddAction("Unlock the whole Pokédex", "Every Pokédex entry is marked as registered.", () => UnlockCatalogue(CatalogueType.Pokedex, "Pokédex entries"), () => MissingInCatalogue(CatalogueType.Pokedex));
        quick.AddAction("Mark all Pokédex entries as seen", "Every Pokémon not seen yet is marked as seen (not registered).", () => MarkSeen(CatalogueType.Pokedex, "Pokédex entries"), () => MissingSeen(CatalogueType.Pokedex));
        quick.AddAction("Unlock all habitats", "Every habitat becomes available.", () => UnlockCatalogue(CatalogueType.Habitats, "habitats"), () => MissingInCatalogue(CatalogueType.Habitats));
        quick.AddAction("Discover all habitats", "Every habitat not discovered yet is marked as discovered (not built).", () => MarkSeen(CatalogueType.Habitats, "habitats"), () => MissingSeen(CatalogueType.Habitats));
        quick.AddAction("Unlock all dishes", "Every dish is marked as discovered.", () => UnlockCatalogue(CatalogueType.Cooking, "dishes"), () => MissingInCatalogue(CatalogueType.Cooking));
        quick.AddAction("Unlock all Human Records and Ancient Artifacts", "Marks every Human Record and Ancient Artifact as found.", UnlockRecordsAndArtifacts,
            () => SAV?.Common.Collections is { } collections
                ? new[] { ExtraCollection.Records, ExtraCollection.Artifacts }.Sum(z => ExtraCollections.GetEntries(z).Length - collections.FoundCount(z)) : -1);

        quick.AddHeader("Quests");
        quick.AddAction("Complete all quests (experimental)", "Finishes every quest and applies what they give. Back up first.", CompleteAllQuests,
            () => SAV?.Common.Quests is { } quests ? QuestInfo.GetIds().Count(z => quests.IsKnownState(z) && quests.GetState(z) != QuestState.Done) : -1);
    }

    private int MissingSeen(CatalogueType type)
    {
        var catalogue = SAV?.Common.Catalogue;
        return catalogue == null ? -1 : CatalogueInfo.GetEntries(type).Count(z => catalogue.CanUnlock(type, z.Value, true));
    }

    /// <summary>Marks the entries that were not met yet as "seen" (or "discovered"), without registering them.</summary>
    private void MarkSeen(CatalogueType type, string what)
    {
        var catalogue = SAV?.Common.Catalogue;
        if (catalogue == null)
            return;
        var missing = CatalogueInfo.GetEntries(type).Count(z => catalogue.CanUnlock(type, z.Value, true));
        if (missing == 0)
        {
            L_Status.Text = Loc.F("Every one of the {0} is already marked.", Loc.T(what));
            return;
        }
        try
        {
            catalogue.UnlockMany(type, CatalogueInfo.GetEntries(type).Select(z => (int)z.Value), true);
        }
        catch (ArgumentException ex)
        {
            ShowError(Loc.Msg(ex.Message));
            return;
        }
        if (TC_Editor.SelectedTab?.Controls.Contains(Editor_Catalogue) == true)
            Editor_Catalogue.RefreshValues();
        Editor_Collections.ReloadValues();
        L_Status.Text = Loc.F("Marked {0} {1} as seen.", missing, Loc.T(what));
    }

    private int MissingInCatalogue(CatalogueType type)
    {
        var catalogue = SAV?.Common.Catalogue;
        return catalogue == null ? -1 : CatalogueInfo.GetEntries(type).Count(z => catalogue.CanUnlock(type, z.Value));
    }

    /// <summary>How many filled slots of the bag and of the storage boxes have less than 99.</summary>
    private int CountBelow99()
    {
        if (SAV == null)
            return -1;
        var inventory = SAV.Common.Inventory;
        var count = 0;
        for (int slot = 0; slot < inventory.Length; slot++)
            if (!inventory[slot].IsEmpty && inventory[slot].Count < StackTarget)
                count++;
        return count + Editor_Storage.CountBelow(StackTarget);
    }

    private void UnlockCatalogue(CatalogueType type, string what)
    {
        var catalogue = SAV?.Common.Catalogue;
        if (catalogue == null)
            return;
        var missing = CatalogueInfo.GetEntries(type).Count(z => catalogue.CanUnlock(type, z.Value));
        if (missing == 0)
        {
            L_Status.Text = Loc.F("Every one of the {0} is already unlocked.", Loc.T(what));
            return;
        }
        try
        {
            catalogue.UnlockAll(type);
        }
        catch (ArgumentException ex)
        {
            ShowError(Loc.Msg(ex.Message));
            return;
        }
        if (TC_Editor.SelectedTab?.Controls.Contains(Editor_Catalogue) == true)
            Editor_Catalogue.RefreshValues();
        Editor_Collections.ReloadValues();
        L_Status.Text = Loc.F("Unlocked {0} {1}.", missing, Loc.T(what));
    }

    private void MaxLifeCoins()
    {
        if (SAV?.Common.LifeCoinsEditable != true)
            return;
        if (NUD_LifeCoins.Value >= MaxLifeCoinsShortcut)
        {
            L_Status.Text = Loc.T("Life Coins are already at the maximum.");
            return;
        }
        NUD_LifeCoins.Value = MaxLifeCoinsShortcut;
        L_Status.Text = Loc.F("Life Coins set to {0:N0}.", MaxLifeCoinsShortcut);
    }

    private void LearnAllMoves()
    {
        var abilities = SAV?.Common.Abilities;
        if (abilities == null)
            return;
        Editor_Skills.SaveChanges();
        var learned = 0;
        // Surf first, because the moves after it need it.
        foreach (var index in Enumerable.Range(1, PlayerAbilities.SkillCount - 1).Where(Skill.IsPublic).OrderBy(z => z == 10 ? 0 : 1))
        {
            if (abilities.IsSkillLearned(index))
                continue;
            try
            {
                abilities.LearnSkill(index);
                learned++;
            }
            catch (ArgumentException) { /* a move that cannot be learned yet is skipped */ }
        }
        Editor_Skills.ReloadValues();
        L_Status.Text = learned == 0 ? Loc.T("Every move is already learned.") : Loc.F("Learned {0} moves.", learned);
    }

    private void UnlockBagUpgrades()
    {
        var flags = SAV?.Common.Flags;
        if (flags == null)
            return;
        Editor_Flags.SaveChanges();
        var changed = 0;
        foreach (var flag in new[] { 63, 64, 65, 66, 107 })
        {
            if (flags.GetFlag(flag))
                continue;
            flags.SetFlag(flag, true);
            changed++;
        }
        Editor_Flags.ReloadValues();
        L_Status.Text = changed == 0 ? Loc.T("Every bag upgrade is already unlocked.") : Loc.F("Unlocked {0} bag upgrades.", changed);
    }

    private void UnlockRecordsAndArtifacts()
    {
        var collections = SAV?.Common.Collections;
        if (collections == null)
            return;
        var count = collections.Unlock(ExtraCollection.Records) + collections.Unlock(ExtraCollection.Artifacts);
        Editor_Collections.ReloadValues();
        L_Status.Text = count == 0 ? Loc.T("Every Human Record and Ancient Artifact is already found.") : Loc.F("Marked {0} Human Records and Ancient Artifacts as found.", count);
    }

    private void CompleteAllQuests()
    {
        var quests = SAV?.Common.Quests;
        if (quests == null)
            return;
        Editor_Flags.SaveChanges();
        var open = QuestInfo.GetIds().Where(z => quests.IsKnownState(z) && quests.GetState(z) != QuestState.Done).ToArray();
        if (open.Length == 0)
        {
            L_Status.Text = Loc.T("Every quest is already done.");
            return;
        }
        var text = Loc.F("Complete {0} quests? What they give (story flags, moves and recipes) is applied too. This is experimental.", open.Length);
        if (MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        foreach (var id in open)
            quests.Complete(id, true);
        Editor_Quests.ReloadValues();
        ReloadAfterQuests();
        L_Status.Text = Loc.F("Completed {0} quests.", open.Length);
    }
}
