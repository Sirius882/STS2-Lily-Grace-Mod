using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Monsters;
using Lily.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 72. Don't Be Afraid, We're Here（别怕，我们在）：罕见技能，1 费，消耗 1 瓶调香瓶，消耗（Exhaust）；
/// 专注召唤旧友幻影并与你并肩作战：每回合随机攻击一名敌人造成 3d10（升级后 2d20）点伤害、基础 1（升级后 2）优势、140（升级后 210）生命值；
/// 专注打断则幻影消失，幻影被击杀则专注结束；场上同时至多存在 1 个幻影。
/// </summary>
public sealed class LilyDontBeAfraidWereHere : LilyCardModel
{
    public sealed class Tbd2FocusEffect : ILilyFocusEffect
    {
        private readonly int _damageDiceCount;
        private readonly int _damageDiceSides;
        private readonly int _advantageLevel;
        private readonly int _maxHp;
        private Creature? _phantom;
        private bool _ended;

        public Tbd2FocusEffect(int damageDiceCount, int damageDiceSides, int advantageLevel, int maxHp)
        {
            _damageDiceCount = damageDiceCount;
            _damageDiceSides = damageDiceSides;
            _advantageLevel = advantageLevel;
            _maxHp = maxHp;
        }

        public string EffectId => "LILY-TBD2_PHANTOM";
        public string DisplayName => ModelDb.Card<LilyDontBeAfraidWereHere>().Title;

        public async Task OnFocusStartedAsync(Creature owner)
        {
            ICombatState? combatState = owner.CombatState;
            Player? ownerPlayer = owner.Player;
            if (combatState == null || ownerPlayer == null)
            {
                return;
            }

            // 场上同时仅能存在 1 个旧友幻影
            foreach (Creature existing in combatState.Allies
                .Where(c => LilySummonSystem.IsPhantomAlly(c) && c.PetOwner == ownerPlayer)
                .ToList())
            {
                await LilySummonSystem.DespawnPhantomAllyAsync(existing, removeIfDead: true);
            }

            LilyPhantomComrade monster = (LilyPhantomComrade)ModelDb.Monster<LilyPhantomComrade>().ToMutable();
            monster.Configure(_maxHp, _damageDiceCount, _damageDiceSides, _advantageLevel);

            Creature ally = combatState.CreateCreature(monster, CombatSide.Player, null);
            _phantom = ally;

            await CreatureCmd.SetMaxHp(ally, _maxHp);
            ally.SetCurrentHpInternal(_maxHp);

            LilyPhantomComradePower power = (LilyPhantomComradePower)ModelDb.Power<LilyPhantomComradePower>().ToMutable();
            power.Configure(owner, this, _damageDiceCount, _damageDiceSides, _advantageLevel);

            await PlayerCmd.AddPet(ally, ownerPlayer);
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, ally, 1m, owner, null, silent: true);

            LilySummonSystem.AllyMusicSuppressionDepth.Value++;
            try
            {
                await monster.AfterAddedToRoom();
            }
            finally
            {
                LilySummonSystem.AllyMusicSuppressionDepth.Value--;
            }

            await LilySummonSystem.PrepareSpawnedAllyPetAsync(ally, combatState);
        }

        public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
        {
            if (_ended || _phantom == null)
            {
                return;
            }
            _ended = true;

            Creature phantom = _phantom;
            _phantom = null;
            await LilySummonSystem.DespawnPhantomAllyAsync(phantom, removeIfDead: true);
        }
    }

    public LilyDontBeAfraidWereHere()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDontBeAfraidWereHere.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceCount", 3),
            new IntVar("DiceSides", 10),
            new IntVar("Adv", 1),
            new IntVar("MaxHp", 140)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-FOCUS", "LILY-ADVANTAGE");

    public override ILilyFocusEffect? CreateFocusEffect() =>
        new Tbd2FocusEffect(
            DynamicVars["DiceCount"].IntValue,
            DynamicVars["DiceSides"].IntValue,
            DynamicVars["Adv"].IntValue,
            DynamicVars["MaxHp"].IntValue);

    protected override void OnUpgrade()
    {
        DynamicVars["DiceCount"].UpgradeValueBy(-1m);
        DynamicVars["DiceSides"].UpgradeValueBy(10m);
        DynamicVars["Adv"].UpgradeValueBy(1m);
        DynamicVars["MaxHp"].UpgradeValueBy(70m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        Tbd2FocusEffect effect = new(
            IsUpgraded ? 2 : 3,
            IsUpgraded ? 20 : 10,
            IsUpgraded ? 2 : 1,
            IsUpgraded ? 210 : 140);
        await LilyFocusSystem.StartFocusAsync(Owner.Creature, effect, replaceSameEffectId: true);
    }
}
