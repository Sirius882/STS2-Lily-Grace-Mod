using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 28. Phantasm's End（梦之魇影的终结）：稀有攻击，2 费；
/// 造成 3d10（升级后 3d12）伤害。若命中，可选择额外消耗 0~2（升级后 0~3）瓶调香瓶，每瓶追加 2d8（升级后 2d10）继承本次攻击检定结果（含重击）的伤害。
/// </summary>
public sealed class LilyPhantasmsEnd : LilyCardModel
{
    public LilyPhantasmsEnd()
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyPhantasmsEnd.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        IsUpgraded ? new LilyDiceExpression(3, 12) : new LilyDiceExpression(3, 10);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!LilyAttackPipeline.TryGetCardPlayHitMultipliers(cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit, decimal DamageMultiplier)> hitEntries))
        {
            return;
        }
        List<(Creature Target, bool IsCrit, decimal DamageMultiplier)> aliveHits = hitEntries.Where(h => h.Target.IsAlive).ToList();
        if (aliveHits.Count == 0)
        {
            return;
        }

        PerfumeBlendingBottle? bottle = PerfumeBlendingBottle.GetFor(Owner);
        int maxSpend = Math.Min(IsUpgraded ? 3 : 2, bottle?.CurrentBottles ?? 0);
        if (bottle == null || maxSpend <= 0)
        {
            return;
        }

        List<CardModel> choices = new();
        for (int n = 0; n <= maxSpend; n++)
        {
            LilyPhantasmsEndSpendChoice opt = (LilyPhantasmsEndSpendChoice)ModelDb.Card<LilyPhantasmsEndSpendChoice>().ToMutable();
            opt.Owner = Owner;
            opt.Configure(n, IsUpgraded ? 10 : 8);
            choices.Add(opt);
        }

        CardModel? picked;
        if (choices.Count <= 3)
        {
            picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        }
        else
        {
            LocString header = new("lily_ui", "TBD6_SELECT_HEADER");
            if (!header.Exists())
            {
                header = new LocString("cards", "LILY-LILY_PHANTASMS_END.title");
            }
            CardSelectorPrefs prefs = new(header, 1, 1);
            picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, Owner, prefs)).FirstOrDefault();
        }

        int spendCount = picked is LilyPhantasmsEndSpendChoice spendChoice ? spendChoice.SpendCount : 0;
        if (spendCount <= 0 || !bottle.TrySpend(spendCount))
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
        LilyDiceExpression extraDice = IsUpgraded ? new LilyDiceExpression(2, 10) : new LilyDiceExpression(2, 8);
        int baseExtra = 0;
        for (int i = 0; i < spendCount; i++)
        {
            baseExtra += LilyDice.RollDamage(rng, extraDice, isCrit: false);
        }

        if (baseExtra > 0)
        {
            foreach ((Creature hitTarget, _, decimal hitDamageMult) in aliveHits)
            {
                if (hitTarget.IsDead || hitDamageMult <= 0m)
                {
                    continue;
                }
                int totalExtra = hitDamageMult != 1m ? LilyDice.ScaleCritDamage(baseExtra, hitDamageMult) : baseExtra;
                await CreatureCmd.Damage(
                    choiceContext,
                    new[] { hitTarget },
                    totalExtra,
                    ValueProp.Unpowered,
                    Owner.Creature,
                    this,
                    cardPlay);
            }
        }
    }
}

public sealed class LilyPhantasmsEndSpendChoice : LilyChoiceTokenCard
{
    public int SpendCount { get; private set; }
    public int DiceSides { get; private set; } = 8;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("SpendCount", 0),
            new IntVar("ExtraDiceCount", 0),
            new IntVar("DiceSides", 8)
        };

    public override string Title
    {
        get
        {
            if (IsCanonical)
            {
                return base.Title;
            }
            string? lang = MegaCrit.Sts2.Core.Localization.LocManager.Instance?.Language;
            if (string.Equals(lang, "zhs", StringComparison.OrdinalIgnoreCase))
            {
                return $"消耗 {SpendCount} 瓶调香瓶";
            }
            return SpendCount == 1
                ? "Spend 1 Perfume Bottle"
                : $"Spend {SpendCount} Perfume Bottles";
        }
    }

    public void Configure(int spendCount, int diceSides)
    {
        AssertMutable();
        SpendCount = spendCount;
        DiceSides = diceSides;
        DynamicVars["SpendCount"].BaseValue = spendCount;
        DynamicVars["ExtraDiceCount"].BaseValue = spendCount * 2;
        DynamicVars["DiceSides"].BaseValue = diceSides;
    }
}
