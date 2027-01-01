using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Cards;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Powers;

/// <summary>
/// 「愿我的美梦永不落幕」能力：回合开始时若处于专注状态，获得 1（可叠加）点能量。
/// </summary>
public sealed class LilyTbd1Power : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/reverie_never_end_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/reverie_never_end_power.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS");

    public override async Task AfterEnergyReset(Player player)
    {
        if (!IsMutable || Owner.IsDead || Owner.Player == null || player != Owner.Player)
        {
            return;
        }
        if (!LilyFocusSystem.IsMaintainingFocus(Owner))
        {
            return;
        }
        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
    }
}

/// <summary>
/// 「别怕，我们在」召唤旧友幻影的绑定状态能力：
/// - 赋予幻影基础优势（1/2 层）并在描述中展示其每回合攻击骰（3d10/2d20）；
/// - 幻影被击杀且未被免死保命时，终止召唤者的专注效果。
/// </summary>
public sealed class LilyPhantomComradePower : LilyAdvantageEffect
{
    private Creature? _summoner;
    private ILilyFocusEffect? _focusEffect;
    private int _diceCount = 3;
    private int _diceSides = 10;
    private int _advantageBonus = 1;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/phantom_comrade_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/phantom_comrade_power.png";

    public override int AdvantageLayers => IsMutable ? AdvantageBonus : 0;

    public int DiceCount
    {
        get => _diceCount;
        private set
        {
            AssertMutable();
            _diceCount = Math.Max(1, value);
            if (DynamicVars.ContainsKey("DiceCount"))
            {
                DynamicVars["DiceCount"].BaseValue = _diceCount;
            }
        }
    }

    public int DiceSides
    {
        get => _diceSides;
        private set
        {
            AssertMutable();
            _diceSides = Math.Max(1, value);
            if (DynamicVars.ContainsKey("DiceSides"))
            {
                DynamicVars["DiceSides"].BaseValue = _diceSides;
            }
        }
    }

    public int AdvantageBonus
    {
        get => _advantageBonus;
        private set
        {
            AssertMutable();
            _advantageBonus = Math.Max(0, value);
            if (DynamicVars.ContainsKey("Adv"))
            {
                DynamicVars["Adv"].BaseValue = _advantageBonus;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceCount", 3),
            new IntVar("DiceSides", 10),
            new IntVar("Adv", 1)
        };

    public void Configure(Creature summoner, ILilyFocusEffect focusEffect, int diceCount, int diceSides, int advantageBonus)
    {
        AssertMutable();
        _summoner = summoner;
        _focusEffect = focusEffect;
        DiceCount = diceCount;
        DiceSides = diceSides;
        AdvantageBonus = advantageBonus;
        if (Owner != null)
        {
            LilyAdvantagePower.Refresh(Owner);
        }
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!IsMutable || creature != Owner || !creature.IsDead || wasRemovalPrevented)
        {
            return;
        }
        if (_summoner == null || _summoner.IsDead)
        {
            return;
        }

        if (LilyFocusSystem.IsMaintainingFocusEffect(_summoner, _focusEffect))
        {
            await LilyFocusSystem.EndFocusAsync(_summoner, _focusEffect!, interrupted: false);
        }
    }
}

/// <summary>
/// 「蓝色的夜晚」能力：每当针对你的攻击检定失手时，你在下回合获得 1（可叠加）点额外能量。
/// </summary>
public sealed class LilyTbd3Power : CustomPowerModel
{
    public ILilyFocusEffect? BoundFocusEffect { get; private set; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public override string CustomPackedIconPath => "res://lily/images/powers/blue_night_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/blue_night_power.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[] { HoverTipFactory.ForEnergy(this) };

    public void BindFocus(ILilyFocusEffect focusEffect)
    {
        AssertMutable();
        BoundFocusEffect = focusEffect;
    }

    public async Task OnAttackMissedTargetAsync(PlayerChoiceContext choiceContext)
    {
        if (!IsMutable || Owner.IsDead || Amount <= 0)
        {
            return;
        }
        Flash();
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner, Amount, Owner, null);
    }
}
