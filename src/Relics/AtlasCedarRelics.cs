using System;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 支持在遗物栏右键触发的莉莉专属遗物统一接口。
/// </summary>
public interface ILilyRightClickRelic
{
    bool CanRightClickTrigger(Player owner);
    void ExecuteRightClick(Player owner);
}

/// <summary>
/// 联机同步大西洋雪松右键遗物触发/切换消息。
/// </summary>
public sealed class LilyRightClickRelicNetMessage : ICustomMessage
{
    public ulong PlayerNetId { get; set; }
    public int RelicIndex { get; set; }

    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(PlayerNetId);
        writer.WriteInt(RelicIndex);
    }

    public void Deserialize(PacketReader reader)
    {
        PlayerNetId = reader.ReadULong();
        RelicIndex = reader.ReadInt();
    }

    public void HandleMessage(ulong senderId)
    {
        if (senderId != PlayerNetId && senderId != 1UL)
        {
            return;
        }
        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        Player? player = state?.Players.FirstOrDefault(p => p.NetId == PlayerNetId);
        if (player == null || RelicIndex < 0 || RelicIndex >= player.Relics.Count)
        {
            return;
        }
        if (player.Relics[RelicIndex] is ILilyRightClickRelic target)
        {
            TaskHelper.RunSafely(ExecuteRemoteRightClickAsync(player, target));
        }
    }

    private static async Task ExecuteRemoteRightClickAsync(Player player, ILilyRightClickRelic target)
    {
        int spins = 0;
        while (RunManager.Instance?.ActionExecutor.IsRunning == true && spins < 120)
        {
            spins++;
            await Task.Delay(16);
        }
        if (target.CanRightClickTrigger(player))
        {
            target.ExecuteRightClick(player);
        }
    }
}

public static class LilyAtlasCedarRelicRegistry
{
    private static bool _registered;

    public static void RegisterAll()
    {
        if (_registered)
        {
            return;
        }
        _registered = true;

        LilyContentRegistry.RegisterAtlasCedarRelic<AllIn>();
        LilyContentRegistry.RegisterAtlasCedarRelic<Grape>();
        LilyContentRegistry.RegisterAtlasCedarRelic<Bewilderment>();
        LilyContentRegistry.RegisterAtlasCedarRelic<GardenInHeart>();
        LilyContentRegistry.RegisterAtlasCedarRelic<Pain>();
        LilyContentRegistry.RegisterAtlasCedarRelic<Nameplate>();
        LilyContentRegistry.RegisterAtlasCedarRelic<BlueShirt>();
        LilyContentRegistry.RegisterAtlasCedarRelic<DreamWeaving>();
        LilyContentRegistry.RegisterAtlasCedarRelic<PerfumersNotes>();
    }

    public static bool TryInvokeRightClick(RelicModel relic)
    {
        if (relic is not ILilyRightClickRelic clickable)
        {
            return false;
        }
        if (RunManager.Instance?.ActionExecutor.IsRunning == true)
        {
            return false;
        }
        Player? owner = relic.Owner;
        if (owner == null || !LocalContext.IsMe(owner) || !clickable.CanRightClickTrigger(owner))
        {
            return false;
        }

        int index = -1;
        for (int i = 0; i < owner.Relics.Count; i++)
        {
            if (ReferenceEquals(owner.Relics[i], relic))
            {
                index = i;
                break;
            }
        }
        if (index < 0)
        {
            return false;
        }

        if (RunManager.Instance != null &&
            !RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
            RunManager.Instance.NetService != null)
        {
            CustomMessageWrapper.Send(new LilyRightClickRelicNetMessage
            {
                PlayerNetId = owner.NetId,
                RelicIndex = index
            }, RunManager.Instance.NetService);
        }

        clickable.ExecuteRightClick(owner);
        return true;
    }
}

/// <summary>
/// 大西洋雪松专属池遗物基类：归属 LilyRelicPool，使用 Event 稀有度避免污染普通随机掉落/商店池。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public abstract class LilyAtlasCedarRelicBase : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
}

/// <summary>
/// 1. All In（神射手）：攻击检定 -3，伤害检定 +10。右键可开启/关闭。
/// </summary>
public sealed class AllIn : LilyAtlasCedarRelicBase, ILilyStatModifier, ILilyRollBonusProvider, ILilyRightClickRelic
{
    private bool _isEnabled;

    [SavedProperty]
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            AssertMutable();
            _isEnabled = value;
            Status = _isEnabled ? RelicStatus.Active : RelicStatus.Normal;
        }
    }

    public bool CanRightClickTrigger(Player owner)
    {
        if (RunManager.Instance?.IsChangingRooms == true ||
            RunManager.Instance?.ActionExecutor.IsRunning == true ||
            MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.TargetManager?.IsInSelection == true)
        {
            return false;
        }
        if (!CombatManager.Instance.IsInProgress)
        {
            return true;
        }
        return !CombatManager.Instance.IsOverOrEnding &&
               !CombatManager.Instance.IsEnemyTurnStarted &&
               !CombatManager.Instance.EndingPlayerTurnPhaseOne &&
               !CombatManager.Instance.EndingPlayerTurnPhaseTwo &&
               owner.Creature.IsAlive &&
               owner.Creature.CombatState?.CurrentSide == CombatSide.Player;
    }

    public void ExecuteRightClick(Player owner)
    {
        IsEnabled = !IsEnabled;
        Flash();
        LilyCalloutHelper.ShowKey(owner.Creature, IsEnabled ? "ALL_IN_ON" : "ALL_IN_OFF");
    }

    public int GetAttackBonusModifier(Creature owner)
    {
        return IsMutable && IsEnabled && Owner != null && owner == Owner.Creature ? -3 : 0;
    }

    public int RollDamageBonus(Player? player, Creature attacker, Creature? target, Rng rng, bool isCrit)
    {
        return IsMutable && IsEnabled && Owner != null && attacker == Owner.Creature ? 10 : 0;
    }
}

/// <summary>
/// 2. Sculpt Perfume Blending（塑形调香）：莉莉的范围调香技能不会伤害队友与友方召唤物。
/// </summary>
public sealed class SculptPerfumeBlending : LilyAtlasCedarRelicBase
{
    // 仅供旧存档反序列化，效果已并入通用规则。
}

/// <summary>
/// 3. Grape（葡萄）：
/// - 每拥有 3 件安魂可召唤遗物，战中魅力检定（CCiB）加值 +1；
/// - 战斗中每打出一张描述包含“所有友方（all allies）”的卡牌，本场战斗剩余时间内战中魅力检定加值 +1。
/// </summary>
public sealed class Grape : LilyAtlasCedarRelicBase, ILilyRollBonusProvider
{
    public const int RelicsPerBonus = 3;

    private int _combatAllAlliesBonus;

    public override bool ShowCounter => true;

    public override int DisplayAmount => GetTotalInBattleCharismaBonus();

    protected override System.Collections.Generic.IEnumerable<MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar> CanonicalVars =>
        new MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar[]
        {
            new MegaCrit.Sts2.Core.Localization.DynamicVars.IntVar("RelicBonus", 0),
            new MegaCrit.Sts2.Core.Localization.DynamicVars.IntVar("CombatBonus", 0),
            new MegaCrit.Sts2.Core.Localization.DynamicVars.IntVar("TotalBonus", 0)
        };

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _combatAllAlliesBonus = 0;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        SyncDynamicVars();
    }

    protected override System.Collections.Generic.IEnumerable<IHoverTip> ExtraHoverTips =>
        VeilRelicHelpers.BuildCharismaTips();

    public int GetRelicCountBonus()
    {
        if (!IsMutable || Owner == null)
        {
            return 0;
        }
        return Owner.Relics.OfType<LilyCapturedEnemyRelic>().Count() / RelicsPerBonus;
    }

    public int GetCombatAllAlliesBonus() => _combatAllAlliesBonus;

    public int GetTotalInBattleCharismaBonus() => GetRelicCountBonus() + _combatAllAlliesBonus;

    public void SyncDynamicVars()
    {
        int relicBonus = GetRelicCountBonus();
        int combatBonus = _combatAllAlliesBonus;
        if (DynamicVars.ContainsKey("RelicBonus"))
        {
            DynamicVars["RelicBonus"].BaseValue = relicBonus;
        }
        if (DynamicVars.ContainsKey("CombatBonus"))
        {
            DynamicVars["CombatBonus"].BaseValue = combatBonus;
        }
        if (DynamicVars.ContainsKey("TotalBonus"))
        {
            DynamicVars["TotalBonus"].BaseValue = relicBonus + combatBonus;
        }
    }

    public override Task BeforeCombatStart()
    {
        _combatAllAlliesBonus = 0;
        Status = RelicStatus.Normal;
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _combatAllAlliesBonus = 0;
        Status = RelicStatus.Normal;
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, MegaCrit.Sts2.Core.Entities.Cards.CardPlay cardPlay)
    {
        if (!IsMutable ||
            Owner == null ||
            cardPlay?.Card == null ||
            cardPlay.Card.Owner != Owner ||
            !CombatManager.Instance.IsInProgress ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return Task.CompletedTask;
        }
        if (LilyStatService.IsAllAlliesCard(cardPlay.Card))
        {
            GrantCombatAllAlliesStack();
        }
        return Task.CompletedTask;
    }

    public static void RefreshAllForPlayer(Player? player)
    {
        if (player == null)
        {
            return;
        }
        foreach (Grape grape in player.Relics.OfType<Grape>())
        {
            if (grape.IsMutable)
            {
                grape.SyncDynamicVars();
                grape.InvokeDisplayAmountChanged();
            }
        }
    }

    public static void OnAllAlliesCardPlayed(Player? player)
    {
        if (player == null || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        foreach (Grape grape in player.Relics.OfType<Grape>().ToList())
        {
            if (grape.IsMutable)
            {
                grape.GrantCombatAllAlliesStack();
            }
        }
    }

    private void GrantCombatAllAlliesStack()
    {
        _combatAllAlliesBonus++;
        Status = RelicStatus.Active;
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        Flash();
        if (Owner != null)
        {
            LilyCalloutHelper.ShowKey(Owner.Creature, "GRAPE_CCIB_GAIN", ("Total", GetTotalInBattleCharismaBonus()));
        }
    }

    public int RollInBattleCharismaBonus(Player player, Rng rng, bool consume)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return 0;
        }
        int total = GetTotalInBattleCharismaBonus();
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        return total;
    }

    public (int Min, int Max) GetInBattleCharismaBonusRange(Player player)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return (0, 0);
        }
        int total = GetTotalInBattleCharismaBonus();
        return (total, total);
    }
}

/// <summary>
/// 4. Bewilderment（困惑术）：每场战斗限一次，右键后使下一次战中魅力检定（CCiB）获得优势与 +2d8 加值。
/// </summary>
public sealed class Bewilderment : LilyAtlasCedarRelicBase, ILilyAdvantageProvider, ILilyRollBonusProvider, ILilyRightClickRelic
{
    private bool _usedThisCombat;
    private bool _primed;

    public override Task BeforeCombatStart()
    {
        _usedThisCombat = false;
        _primed = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisCombat = false;
        _primed = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public bool CanRightClickTrigger(Player owner)
    {
        return !_usedThisCombat &&
               CombatManager.Instance.IsInProgress &&
               !CombatManager.Instance.IsOverOrEnding &&
               !CombatManager.Instance.IsEnemyTurnStarted &&
               !CombatManager.Instance.EndingPlayerTurnPhaseOne &&
               !CombatManager.Instance.EndingPlayerTurnPhaseTwo &&
               RunManager.Instance?.ActionExecutor.IsRunning != true &&
               owner.Creature.IsAlive &&
               owner.Creature.CombatState?.CurrentSide == CombatSide.Player;
    }

    public void ExecuteRightClick(Player owner)
    {
        if (_usedThisCombat)
        {
            return;
        }
        _usedThisCombat = true;
        _primed = true;
        Status = RelicStatus.Active;
        Flash();
        LilyCalloutHelper.ShowKey(owner.Creature, "BEWILDERMENT_ARMED");
    }

    public int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind)
    {
        return IsMutable && _primed && Owner != null && player == Owner && kind == LilyRollKind.CharismaCheck ? 1 : 0;
    }

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        if (!consume || !_primed || !IsMutable || Owner == null || player != Owner)
        {
            return 0;
        }
        _primed = false;
        Status = RelicStatus.Disabled;
        Flash();
        return rng.NextInt(1, 9) + rng.NextInt(1, 9);
    }

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        return consume && _primed && IsMutable && Owner != null && player == Owner ? (2, 16) : (0, 0);
    }
}

/// <summary>
/// 5. Garden in Heart（心中的花园）：预掷骰队列始终至少包含 4 颗 ≥16 的骰子与 4 颗 ≤4 的骰子。
/// 具体生成/补骰约束由 LilyPreRolledDiceController 查询 HasFor / 直接检测此遗物实现。
/// </summary>
public sealed class GardenInHeart : LilyAtlasCedarRelicBase
{
    public static bool HasFor(Player? player)
    {
        return player?.Relics.OfType<GardenInHeart>().Any() == true;
    }
}

/// <summary>
/// 6. Pain（痛苦）：你的魅力检定加值同样作用于你的伤害检定（Damage Rolls）。
/// </summary>
public sealed class Pain : LilyAtlasCedarRelicBase, ILilyCharismaBonusToDamageMarker
{
}

/// <summary>
/// 7. Nameplate（名牌）：你每拥有 1 件可召唤遗物，你的技能 DC +1，至多 +6。
/// </summary>
public sealed class Nameplate : LilyAtlasCedarRelicBase, ILilyStatModifier
{
    public const int MaxDcBonus = 6;

    public int GetDcModifierBonus(Creature owner)
    {
        if (!IsMutable || Owner == null || owner != Owner.Creature)
        {
            return 0;
        }
        int summonableCount = Owner.Relics.OfType<LilyCapturedEnemyRelic>().Count();
        return Math.Min(MaxDcBonus, summonableCount);
    }
}

/// <summary>
/// 8. Critical Vail（重击面纱）：你的豁免技能可触发重击（目标掷出天然 1 时重击，承受双倍伤害并触发所有“重击时”效果），
/// 且攻击检定重击阈值降低同样作用于豁免重击阈值。
/// </summary>
public sealed class CriticalVail : LilyAtlasCedarRelicBase
{
    // 仅供旧存档反序列化，效果已并入通用规则。
}

/// <summary>
/// 9. Blue shirt（蓝色衣装）：你的暴击阈值 -2（同时适用于攻击检定与敌方豁免检定）。
/// </summary>
public sealed class BlueShirt : LilyAtlasCedarRelicBase, ILilyStatModifier
{
    public const int CritThresholdReduction = 2;

    public int GetCritThresholdModifier(Creature owner) =>
        IsMutable && Owner != null && owner == Owner.Creature ? -CritThresholdReduction : 0;
}

/// <summary>
/// 10. Dream Weaving（绮梦织香）：重击时，回复 1 点能量并抽 1 张牌。每回合最多触发 2 次。
/// </summary>
public sealed class DreamWeaving : LilyAtlasCedarRelicBase
{
    public const int MaxTriggersPerTurn = 2;

    private int _triggersThisTurn;

    public override bool ShowCounter => true;

    public override int DisplayAmount => Math.Max(0, MaxTriggersPerTurn - _triggersThisTurn);

    public override Task BeforeCombatStart()
    {
        ResetTurnCounter();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        System.Collections.Generic.IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            ResetTurnCounter();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetTurnCounter();
        return Task.CompletedTask;
    }

    private void ResetTurnCounter()
    {
        _triggersThisTurn = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public static async Task OnLilyCritTriggeredAsync(PlayerChoiceContext choiceContext, Player? player)
    {
        if (player == null || player.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        ICombatState? combatState = player.Creature.CombatState;
        if (combatState == null || !combatState.HittableEnemies.Any())
        {
            return;
        }
        foreach (DreamWeaving relic in player.Relics.OfType<DreamWeaving>().ToList())
        {
            if (!relic.IsMutable || relic._triggersThisTurn >= MaxTriggersPerTurn)
            {
                continue;
            }
            relic._triggersThisTurn++;
            relic.Status = relic._triggersThisTurn >= MaxTriggersPerTurn ? RelicStatus.Disabled : RelicStatus.Normal;
            relic.InvokeDisplayAmountChanged();
            relic.Flash();
            await PlayerCmd.GainEnergy(1m, player);
            await CardPileCmd.Draw(choiceContext, 1m, player);
        }
    }
}

/// <summary>
/// 11. 调香手记（Perfumer's Notes）：技能牌命中敌人时补充 1 瓶调香瓶；每次技能牌打出至多触发 1 次，每场战斗至多触发 3 次。
/// </summary>
public sealed class PerfumersNotes : LilyAtlasCedarRelicBase
{
    public const int MaxTriggersPerCombat = 3;

    private int _triggersThisCombat;
    private System.Runtime.CompilerServices.ConditionalWeakTable<MegaCrit.Sts2.Core.Entities.Cards.CardPlay, object> _triggeredPlays = new();

    public override bool ShowCounter => true;

    public override int DisplayAmount => Math.Max(0, MaxTriggersPerCombat - _triggersThisCombat);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggersThisCombat = 0;
        _triggeredPlays = new();
    }

    public override Task BeforeCombatStart()
    {
        ResetCombatState();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCombatState();
        return Task.CompletedTask;
    }

    private void ResetCombatState()
    {
        _triggersThisCombat = 0;
        _triggeredPlays = new();
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public static void OnSkillHitEnemy(Player? player, MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay)
    {
        if (player == null || cardPlay == null || cardPlay.IsAutoPlay || cardPlay.Card.Type != MegaCrit.Sts2.Core.Entities.Cards.CardType.Skill)
        {
            return;
        }
        if (player.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        PerfumeBlendingBottle? bottle = PerfumeBlendingBottle.GetFor(player);
        if (bottle == null || bottle.CurrentBottles >= bottle.MaxBottles)
        {
            return;
        }
        foreach (PerfumersNotes relic in player.Relics.OfType<PerfumersNotes>().ToList())
        {
            if (!relic.IsMutable || relic._triggersThisCombat >= MaxTriggersPerCombat)
            {
                continue;
            }
            if (relic._triggeredPlays.TryGetValue(cardPlay, out _))
            {
                continue;
            }
            if (bottle.CurrentBottles >= bottle.MaxBottles)
            {
                break;
            }
            relic._triggeredPlays.Add(cardPlay, new object());
            relic._triggersThisCombat++;
            relic.Status = relic._triggersThisCombat >= MaxTriggersPerCombat ? RelicStatus.Disabled : RelicStatus.Normal;
            relic.InvokeDisplayAmountChanged();
            relic.Flash();
            bottle.Replenish(1);
        }
    }
}
