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
/// 13. Lily's Blessing（莉莉的庇佑）：罕见技能，1 费（升级 0 费），消耗 1 瓶调香瓶，专注；
/// 选择一个友方单位（含自身），5 回合内攻击/豁免/魅力检定 +1d4，且优势层数 +1。
/// </summary>
public sealed class LilyLilysBlessing : LilyCardModel
{
    public sealed class LilyBlessFocusEffect : ILilyFocusEffect
    {
        private readonly Creature _target;
        private readonly Player _caster;
        private readonly CardModel _sourceCard;
        private readonly int _turns;
        private bool _ended;

        public LilyBlessFocusEffect(Creature target, Player caster, CardModel sourceCard, int turns)
        {
            _target = target;
            _caster = caster;
            _sourceCard = sourceCard;
            _turns = turns;
        }

        public string EffectId => "LILY-LILYS_BLESSING";
        public string DisplayName => ModelDb.Card<LilyLilysBlessing>().Title;

        public async Task OnFocusStartedAsync(Creature owner)
        {
            if (_target.IsDead || _turns <= 0)
            {
                return;
            }
            LilyBlessPower power = (LilyBlessPower)ModelDb.Power<LilyBlessPower>().ToMutable();
            power.ConfigureFocus(_caster, this);
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, _target, _turns, owner, _sourceCard);
        }

        public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
        {
            if (_ended)
            {
                return;
            }
            _ended = true;
            LilyBlessPower? power = _target.GetPowerInstances<LilyBlessPower>()
                .FirstOrDefault(p => p.BoundFocusEffect == this);
            if (power != null)
            {
                power.ClearFocusBinding();
                await PowerCmd.Remove(power);
            }
        }
    }

    public LilyLilysBlessing()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyLilysBlessing.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE", "LILY-PERFUME_BOTTLE", "LILY-FOCUS");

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
        Creature target = cardPlay.Target ?? Owner.Creature;
        if (target.IsDead)
        {
            return;
        }
        LilyBlessFocusEffect effect = new(target, Owner, this, turns: 5);
        await LilyFocusSystem.StartFocusAsync(Owner.Creature, effect);
    }
}
