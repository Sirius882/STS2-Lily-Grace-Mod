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
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 42. Perfume of Death（死亡香药）：稀有攻击，2 费，消耗 1 瓶调香瓶，消耗（升级后保留）；
/// 令当前生命值不超过 100 的敌人立即死亡且不触发任何“死亡后”效果（必定生效，无需检定）。
/// </summary>
public sealed class LilyPerfumeOfDeath : LilyCardModel
{
    public const int HpThreshold = 100;

    public LilyPerfumeOfDeath()
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyPerfumeOfDeath.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        IReadOnlyList<Creature> targets = ResolveEnemyTargets(cardPlay);
        if (targets.Count == 0 || !TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        foreach (Creature target in targets)
        {
            if (target.IsDead)
            {
                continue;
            }
            if (target.CurrentHp > HpThreshold)
            {
                LilyCalloutHelper.ShowKey(target, "POWER_KILL_HP_TOO_HIGH", ("Threshold", HpThreshold));
                continue;
            }

            VfxCmd.PlayOnCreatureCenter(target, "vfx/vfx_attack_slash");
            using (Lily.Patches.SilentKillDeathSuppressionPatch.EnterSilentKill(target))
            {
                await CreatureCmd.Kill(target, this, force: true);
            }
        }
    }
}
