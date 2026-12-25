using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace Lily.Cards;

/// <summary>
/// 79. No Reason We War（师出无名的战争）：普通技能，3 费（升级后 2 费），消耗；
/// 直至下个玩家回合开始前，所有实体的攻击检定 -10。
/// </summary>
public sealed class LilyNoReasonWeWar : LilyCardModel
{
    public LilyNoReasonWeWar()
        : base(3, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyNoReasonWeWar.webp";

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        foreach (Creature creature in combatState.Creatures.Where(c => c.IsAlive).ToList())
        {
            await PowerCmd.Apply<LilyNoReasonWeWarPower>(choiceContext, creature, 10m, Owner.Creature, this);
        }
    }
}
