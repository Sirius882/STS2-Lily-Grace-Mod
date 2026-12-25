using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 44. Meta's Intervention（梅塔的干预）：稀有技能，3 费（升级后 2 费），消耗 3 瓶（升级后 2 瓶）调香瓶，消耗；
/// 从敌人图鉴中选择一名敌人，获得其对应的可召唤遗物。
/// </summary>
public sealed class LilyMetasIntervention : LilyCardModel
{
    public LilyMetasIntervention()
        : base(3, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => IsUpgraded ? 2 : 3;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyMetasIntervention.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        // 按图鉴幕数（第一幕->暗港->第二幕->第三幕->事件->其他/Mod）与房间类型（普通->精英->首领）固定顺序排列，
        // 同时保持多端语言无关的确定性顺序以保证联机选牌索引完全同步。
        List<MonsterModel> monsters = GetCompendiumOrderedMonsters();

        if (monsters.Count == 0)
        {
            return;
        }

        List<CardModel> choices = new(monsters.Count);
        foreach (MonsterModel monster in monsters)
        {
            LilyMetasInterventionMonsterChoice opt = (LilyMetasInterventionMonsterChoice)ModelDb
                .Card<LilyMetasInterventionMonsterChoice>()
                .ToMutable();
            opt.Owner = Owner;
            opt.Configure(monster);
            choices.Add(opt);
        }

        CardSelectorPrefs prefs = new(SelectionScreenPrompt, 1, 1);
        CardModel? picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, Owner, prefs)).FirstOrDefault();

        if (picked is LilyMetasInterventionMonsterChoice monsterChoice && monsterChoice.SelectedMonster != null)
        {
            LilyCapturedEnemyRelic captured = LilyCapturedEnemyRelic.CreateForMonster(monsterChoice.SelectedMonster);
            await RelicCmd.Obtain(captured, Owner);
        }
    }

    private static List<MonsterModel> GetCompendiumOrderedMonsters()
    {
        List<MonsterModel> ordered = new();
        HashSet<ModelId> seenIds = new();

        void AddEntry(MonsterModel? monster)
        {
            if (monster != null && monster.ShouldShowInCompendium && seenIds.Add(monster.Id))
            {
                ordered.Add(monster);
            }
        }

        // 1) 按标准幕顺（Overgrowth -> Underdocks -> Hive -> Glory）收录普通、精英与首领怪
        foreach (ActModel act in ModelDb.Acts)
        {
            List<EncounterModel> encounters = act.AllEncounters.ToList();
            if (act is Hive)
            {
                EncounterModel decimillipede = ModelDb.Encounter<DecimillipedeElite>();
                if (!encounters.Contains(decimillipede))
                {
                    encounters.Add(decimillipede);
                }
            }

            Dictionary<ModelId, int> bossOrder = new();
            int bossIdx = 0;
            foreach (EncounterModel bossEnc in act.BossDiscoveryOrder)
            {
                bossOrder.TryAdd(bossEnc.Id, bossIdx++);
            }

            List<(EncounterModel Encounter, RoomType RoomType, int OriginalIndex)> sortedEncounters = encounters
                .Select((enc, idx) => (Encounter: enc, enc.RoomType, OriginalIndex: idx))
                .OrderBy(x => GetRoomTypeOrder(x.RoomType))
                .ThenBy(x => x.RoomType == RoomType.Boss && bossOrder.TryGetValue(x.Encounter.Id, out int bi) ? bi : int.MaxValue)
                .ThenBy(x => x.OriginalIndex)
                .ThenBy(x => x.Encounter.Id.Entry, StringComparer.Ordinal)
                .ToList();

            foreach ((EncounterModel encounter, _, _) in sortedEncounters)
            {
                foreach (MonsterModel monster in encounter.AllPossibleMonsters)
                {
                    AddEntry(monster);
                }
            }
        }

        // 2) 事件遭遇中的专属怪物
        List<EncounterModel> eventEncounters = ModelDb.EventEncounters
            .OrderBy(e => GetRoomTypeOrder(e.RoomType))
            .ThenBy(e => e.Id.Entry, StringComparer.Ordinal)
            .ToList();
        foreach (EncounterModel eventEncounter in eventEncounters)
        {
            foreach (MonsterModel monster in eventEncounter.AllPossibleMonsters)
            {
                AddEntry(monster);
            }
        }

        // 3) 其他来源/第三方模组图鉴怪物按 ModelId 稳定追加在末尾
        foreach (MonsterModel monster in ModelDb.Monsters
                     .Where(m => m.ShouldShowInCompendium && !seenIds.Contains(m.Id))
                     .OrderBy(m => m.Id.Entry, StringComparer.Ordinal))
        {
            AddEntry(monster);
        }

        return ordered;
    }

    private static int GetRoomTypeOrder(RoomType roomType) => roomType switch
    {
        RoomType.Monster => 0,
        RoomType.Elite => 1,
        RoomType.Boss => 2,
        RoomType.Event => 3,
        _ => 4
    };
}

/// <summary>
/// 梅塔的干预（Meta's Intervention）图鉴选怪界面展示用 Token 牌（不进入图鉴/奖励池）。
/// </summary>
public sealed class LilyMetasInterventionMonsterChoice : LilyChoiceTokenCard
{
    public MonsterModel? SelectedMonster { get; private set; }
    private string _monsterDisplayName = "Enemy";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("MaxHp", 1),
            new IntVar("Ac", 0),
            new StringVar("AtkBonus", "+0"),
            new StringVar("Save", "+0"),
            new IntVar("Adv", 0)
        };

    public override string Title => IsCanonical ? base.Title : _monsterDisplayName;

    public void Configure(MonsterModel monster)
    {
        AssertMutable();
        SelectedMonster = monster;
        string display = monster.Id.Entry;
        try
        {
            display = monster.Title.GetFormattedText();
        }
        catch
        {
        }
        _monsterDisplayName = display;

        LilyCreatureCombatProfile profile = LilyEnemyStatsDatabase.GetProfile(monster);
        DynamicVars["MaxHp"].BaseValue = Math.Max(1, monster.MaxInitialHp);
        DynamicVars["Ac"].BaseValue = Math.Max(0, profile.ArmorClass);
        ((StringVar)DynamicVars["AtkBonus"]).StringValue = profile.EffectiveAttackBonus.FormatSignedBonus();
        ((StringVar)DynamicVars["Save"]).StringValue = profile.SaveBonus.ToString("+0;-0;+0");
        DynamicVars["Adv"].BaseValue = profile.Adv;
    }
}
