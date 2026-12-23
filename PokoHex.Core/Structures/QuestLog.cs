using System;
using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

public enum QuestState : byte
{
    NotStarted = 1,
    Unlocked = 2,
    InProgress = 3,
    Done = 4,
}

/// <summary>
/// Quest progress. Each quest has two bytes: the state (1 not started, 2 unlocked, 3 in progress, 4 done) and a byte
/// that the game uses to mark that the quest is ready to move on.
/// EXPERIMENTAL: the places and meaning were found by the Pokopia-Editor project but not yet edited in the game.
/// </summary>
public sealed class QuestLog(Memory<byte> data, int mainOffset, int bubblyOffset, int dazzlingOffset, int questCount, FunctionFlags? flags, PlayerAbilities? abilities, Memory<byte> recipes)
{
    private int Offset(int quest) => quest switch
    {
        >= 801 and <= 1000 => bubblyOffset + (2 * (quest - 800)) - mainOffset,
        >= 1001 and <= 1200 => dazzlingOffset + (2 * (quest - 1000)) - mainOffset,
        _ => 2 * quest,
    };

    /// <summary>True for a quest number that exists in some save version. <see cref="Has"/> tells if this save has it.</summary>
    public static bool IsValid(int quest) => quest is >= 1 and < SaveLayout.MaxQuestCount;

    /// <summary>True when this save has the quest (the Dazzling Decorations quests only exist in 3.0.0 saves).</summary>
    public bool Has(int quest) => quest is >= 1 && quest < questCount;

    public QuestState GetState(int quest)
    {
        Validate(quest);
        return (QuestState)data.Span[Offset(quest)];
    }

    public bool IsKnownState(int quest) => Has(quest) && data.Span[Offset(quest)] is >= 1 and <= 4;

    /// <summary>Only changes the number. Nothing the quest does is applied (see <see cref="Complete"/>).</summary>
    public void SetState(int quest, QuestState state)
    {
        Validate(quest);
        data.Span[Offset(quest)] = (byte)state;
    }

    /// <summary>Marks a quest done. With rewards, it also applies what the quest does in the save: story flags, moves and recipes.</summary>
    public void Complete(int quest, bool rewards)
    {
        var before = GetState(quest);
        SetState(quest, QuestState.Done);
        if (!rewards || before == QuestState.Done)
            return;
        if (before < QuestState.InProgress)
            Apply(quest, true);
        Apply(quest, false);
    }

    private void Apply(int quest, bool start)
    {
        foreach (var effect in QuestInfo.GetEffects(quest, start))
        {
            switch (effect.Type)
            {
                case QuestEffectType.Flag or QuestEffectType.FlagOff when flags != null && effect.Value is >= 1 and < FunctionFlags.Count:
                    flags.SetFlag(effect.Value, effect.Type == QuestEffectType.Flag);
                    break;
                case QuestEffectType.Move when abilities != null && Skill.IsPublic(effect.Value):
                    try { abilities.LearnSkill(effect.Value); }
                    catch (ArgumentException) { /* Surf needs Dive first and the like: the quest still counts as done */ }
                    break;
                case QuestEffectType.Recipe when effect.Value is > 0 and < Catalogue.RecipeCount && CatalogueInfo.IsPublic(CatalogueType.Crafting, effect.Value):
                    LearnRecipe(effect.Value);
                    break;
            }
        }
    }

    private void LearnRecipe(int index)
    {
        var span = recipes.Span;
        if ((span[(index * Catalogue.RecipeSize) + 4] & 2) != 0)
            return;
        var order = 0;
        for (int i = 0; i < Catalogue.RecipeCount; i++)
            order = Math.Max(order, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(span[((i * Catalogue.RecipeSize) + 2)..]));
        if (order >= ushort.MaxValue)
            return;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(span[((index * Catalogue.RecipeSize) + 2)..], (ushort)(order + 1));
        span[(index * Catalogue.RecipeSize) + 4] |= 2;
    }

    public int Count(QuestState state) => QuestInfo.GetIds().Count(z => IsKnownState(z) && GetState(z) == state);

    private void Validate(int quest)
    {
        if (!Has(quest))
            throw new ArgumentOutOfRangeException(nameof(quest));
    }
}
