using System.Collections.Generic;
using System.Linq;

namespace PokoHex.Core;

public sealed class GameStrings
{
    public readonly string[] itemlist;
    public readonly string[] villagerlist;
    public readonly string[] arealist;
    public readonly string[] skilllist;
    public readonly string[] reactionlist;
    public readonly string[] photooplist;
    public readonly string[] photoframelist;
    public readonly string[] photofilterlist;
    public readonly string[] dexlist;
    public readonly string[] habitatlist;
    //public readonly string[] uselist;
    private readonly ItemInfo[] AllItems;
    private readonly ItemInfo[] BaseItems;
    /// <summary>The items to offer. The ones of game version 3.0.0 only count while a 3.0.0 save is open.</summary>
    public ItemInfo[] ItemDataSource => DazzlingItems.Enabled ? AllItems : BaseItems;
    public readonly AbilityInfo[] SkillDataSource;
    private readonly AbilityInfo[] AllReactions;
    private readonly ItemInfo[] AllPhotoOps;
    private readonly ItemInfo[] AllPhotoFrames;
    /// <summary>The emotes, Photo Ops and photo frames to offer. The ones of game version 3.0.0 only count while a 3.0.0 save is open.</summary>
    public AbilityInfo[] ReactionDataSource => DazzlingItems.Enabled ? AllReactions : [.. AllReactions.Where(z => !DazzlingItems.IsNewReaction(z.Value))];
    public ItemInfo[] PhotoOpDataSource => DazzlingItems.Enabled ? AllPhotoOps : [.. AllPhotoOps.Where(z => !DazzlingItems.IsNewPhotoOp(z.Value))];
    public ItemInfo[] PhotoFrameDataSource => DazzlingItems.Enabled ? AllPhotoFrames : [.. AllPhotoFrames.Where(z => !DazzlingItems.IsNewPhotoFrame(z.Value))];
    public readonly ItemInfo[] PhotoFilterDataSource;

    public GameStrings(string language)
    {
        itemlist = GameLanguage.GetStrings("item", language);
        if (GameInfo.CapitalizeItemNames)
            itemlist = itemlist.Select(ItemNameStyle.CapitalizeFirst).ToArray();
        villagerlist = GameLanguage.GetStrings("villager", language);
        arealist = GameLanguage.GetStrings("area", language);
        skilllist = GameLanguage.GetStrings("skill", language);
        reactionlist = GameLanguage.GetStrings("reaction", language);
        photooplist = GameLanguage.GetStrings("photoop", language);
        photoframelist = GameLanguage.GetStrings("photoframe", language);
        photofilterlist = GameLanguage.GetStrings("photofilter", language);
        dexlist = GameLanguage.GetStrings("dex", language);
        habitatlist = GameLanguage.GetStrings("habitat", language);
        if (GameInfo.CapitalizeItemNames)
            habitatlist = habitatlist.Select(ItemNameStyle.CapitalizeFirst).ToArray();
        AllPhotoFrames = GetPhotoStyles(photoframelist);
        PhotoFilterDataSource = GetPhotoStyles(photofilterlist);
        var photos = new List<ItemInfo>();
        for (int i = 1; i < photooplist.Length; i++)
        {
            if (photooplist[i].Length != 0)
                photos.Add(new ItemInfo((ushort)i, photooplist[i]));
        }
        AllPhotoOps = photos.ToArray();
        var skills = new List<AbilityInfo>();
        var reactions = new List<AbilityInfo>();
        for (int i = 0; i < skilllist.Length; i++)
        {
            if (Skill.IsPublic(i) && skilllist[i].Length != 0)
                skills.Add(new AbilityInfo((byte)i, skilllist[i]));
        }
        for (int i = 0; i < reactionlist.Length; i++)
        {
            if (Reaction.IsKnown(i) && reactionlist[i].Length != 0)
                reactions.Add(new AbilityInfo((byte)i, reactionlist[i]));
        }
        SkillDataSource = skills.ToArray();
        AllReactions = reactions.ToArray();
        var items = new List<ItemInfo>();
        for (int i = 0; i < itemlist.Length; i++)
        {
            if (itemlist[i].Length != 0)
                items.Add(new ItemInfo(checked((ushort)i), itemlist[i]));
        }
        AllItems = items.ToArray();
        BaseItems = items.Where(z => !DazzlingItems.IsNew(z.Value)).ToArray();
    }

    private static ItemInfo[] GetPhotoStyles(string[] names)
    {
        var result = new List<ItemInfo> { new(0, "None") };
        for (int i = 1; i < names.Length; i++)
        {
            if (names[i].Length != 0)
                result.Add(new ItemInfo((ushort)i, names[i]));
        }
        return result.ToArray();
    }
}
