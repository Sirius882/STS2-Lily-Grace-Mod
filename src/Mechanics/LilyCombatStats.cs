using System;
using System.Collections.Generic;
using System.Linq;
using Lily.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Mechanics;

/// <summary>
/// 检定类别（供遗物/能力按检定种类授予优势或加值）。
/// </summary>
public enum LilyRollKind
{
    AttackRoll = 0,
    Save = 1,
    CharismaCheck = 2,
    FocusCheck = 3
}

/// <summary>
/// 生物的 D&amp;D 战斗数值档案（缺失项默认全部为 0；支持骰子表达式加值与 CCiB 免疫覆盖）。
/// </summary>
public readonly record struct LilyCreatureCombatProfile(
    int ArmorClass = 0,
    int AttackBonus = 0,
    int SaveBonus = 0,
    int Adv = 0,
    int DcModifier = 0,
    int FocusCheckBonus = 0,
    LilyDiceExpression AttackBonusDice = default,
    bool? CcibImmune = null,
    bool HasDc = false,
    int? BaseAct = null)
{
    public LilyDiceExpression EffectiveAttackBonus => CombineBonus(AttackBonus, AttackBonusDice);
    private static LilyDiceExpression CombineBonus(int flat, LilyDiceExpression dice)
    {
        return dice.HasDice
            ? new LilyDiceExpression(dice.DiceCount, dice.DiceSides, dice.FlatBonus + flat)
            : new LilyDiceExpression(0, 0, flat);
    }
}

/// <summary>
/// 可扩展接口：由遗物、能力或临时状态实现，用于修正生物的 D&amp;D 属性（AC、命中加值、豁免加值、DC 修正等）。
/// </summary>
public interface ILilyStatModifier
{
    int GetArmorClassBonus(Creature owner) => 0;
    int GetArmorClassFloor(Creature owner) => 0;
    int GetAttackBonusModifier(Creature owner) => 0;
    int GetSaveBonusModifier(Creature owner) => 0;
    int GetDcModifierBonus(Creature owner) => 0;
    int GetFocusCheckBonusModifier(Creature owner) => 0;
    int GetCritThresholdModifier(Creature owner) => 0;
    int GetTargetCritThresholdModifier(Creature attacker, Creature target) => 0;
    decimal GetCritDamageMultiplier(Creature owner) => 2m;
}

/// <summary>
/// 可扩展接口：授予或施加某种检定的优势/劣势来源计数。
/// </summary>
public interface ILilyAdvantageProvider
{
    int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind) => 0;
    int GetDisadvantageSources(Player? player, Creature creature, LilyRollKind kind) => 0;
}

/// <summary>
/// 可扩展接口：当持有者作为检定对手（受击方或豁免要求方）时，向掷骰者施加优势/劣势来源。
/// </summary>
public interface ILilyOpponentAdvantageProvider
{
    int GetOpponentAdvantageSources(Creature holder, Creature roller, LilyRollKind kind) => 0;
    int GetOpponentDisadvantageSources(Creature holder, Creature roller, LilyRollKind kind) => 0;
}

/// <summary>
/// 可扩展接口：按进攻/防御上下文对优势层数差值施加带符号偏移（如 编织的梦之魇影 / 编织的梦之童话）。
/// </summary>
public interface ILilyContextualAdvantageModifier
{
    int GetContextualAdvantageDelta(Creature roller, LilyRollKind kind, Creature? opponent) => 0;
    int GetOpponentContextualAdvantageDelta(Creature holder, Creature roller, LilyRollKind kind) => 0;
    int GetAttackingAdvantageDelta(Creature holder, bool asAttacker) => 0;
}

/// <summary>
/// 仅在战前魅力检定（CCbB）生效的永久或状态加值提供者（如 Through Their Eyes）。
/// </summary>
public interface ILilyPreBattleCharismaBonusProvider
{
    int GetPreBattleCharismaBonus(Player player) => 0;
}

/// <summary>
/// 临时优势层与来源能力同生共灭，各自计时。负值降低持有者的优势。
/// </summary>
public interface ILilyAdvantageLayers
{
    int AdvantageLayers { get; }
}

/// <summary>
/// 天然 1 重投遗物/能力接口（如灌铅二十面骰）。
/// </summary>
public interface ILilyNat1RerollProvider
{
    bool TryRerollNat1(Player? player, Creature creature, Rng rng, out int newNaturalRoll);
    bool TryRerollNat1(Player? player, Creature creature, Rng rng, Func<int>? rollDie, out int newNaturalRoll) =>
        TryRerollNat1(player, creature, rng, out newNaturalRoll);
}

/// <summary>
/// 可扩展接口：判定对目标的攻击是否必定重击（MUST CRIT）。
/// </summary>
public interface ILilyGuaranteedCritProvider
{
    bool IsAttackGuaranteedCrit(Player? attackerPlayer, Creature attacker, Creature target) => false;
}

/// <summary>
/// 可扩展接口：为各类骰子检定提供动态骰式或固定加值（魅力检定、攻击检定、伤害检定）。
/// </summary>
public interface ILilyRollBonusProvider
{
    /// <summary>若该加值已直接作用于 Attack Check（如 Une vie à rêver），Pain 不再重复叠加。</summary>
    bool AlreadyAppliesToAttackRoll => false;

    int RollCharismaBonus(Player player, Rng rng, bool consume) => 0;
    /// <summary>仅在战斗内魅力检定（CCiB、战斗内卡牌魅力检定及痛苦伤害映射）生效的加值（如葡萄 Grape）。</summary>
    int RollInBattleCharismaBonus(Player player, Rng rng, bool consume) => 0;
    int RollAttackBonus(Player? player, Creature attacker, Rng rng) => 0;
    int RollDamageBonus(Player? player, Creature attacker, Creature? target, Rng rng, bool isCrit) => 0;
    /// <summary>按实际伤害倍率结算动态伤害骰加值（默认回退到 RollDamageBonus）。</summary>
    int RollDamageBonusScaled(Player? player, Creature attacker, Creature? target, Rng rng, decimal damageMultiplier) =>
        RollDamageBonus(player, attacker, target, rng, isCrit: damageMultiplier > 1m);
    int RollSaveBonus(Creature creature, Rng rng) => 0;
    int RollFocusCheckBonus(Creature creature, Rng rng) => 0;

    // 只读区间查询（供悬停/瞄准预览使用，禁止推进确定性 RNG）。
    (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false) => (0, 0);
    (int Min, int Max) GetInBattleCharismaBonusRange(Player player) => (0, 0);
    (int Min, int Max) GetAttackBonusRange(Player? player, Creature attacker) => (0, 0);
    (int Min, int Max) GetSaveBonusRange(Creature creature) => (0, 0);
}

/// <summary>
/// 标记遗物/能力可将魅力检定加值同步应用到伤害检定（如 Pain）。
/// </summary>
public interface ILilyCharismaBonusToDamageMarker
{
}

/// <summary>
/// 标记卡牌描述涵盖“所有友方”（all allies），供葡萄（Grape）等遗物可靠识别。
/// </summary>
public interface ILilyAllAlliesCard
{
}

/// <summary>
/// 战斗内主动替换下一次 d20 自然骰结果的接口（如 Bottled Portent）。
/// </summary>
public interface ILilyD20OverrideProvider
{
    bool TryConsumeArmedD20(out int naturalRoll);
}

/// <summary>
/// 敌方 D&amp;D 属性配置库。
/// 优先查表官方怪物 / 外部模组扩展提供器，未配置的任何怪物字段安全回退为 0（符合 角色基础.md §5 &amp; §6）。
/// </summary>
public static partial class LilyEnemyStatsDatabase
{
    private static readonly Dictionary<string, LilyCreatureCombatProfile> ConfiguredById = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<Func<MonsterModel, LilyCreatureCombatProfile?>> ExternalProviders = new();

    static LilyEnemyStatsDatabase()
    {
        RegisterGeneratedEntries();
    }

    static partial void RegisterGeneratedEntries();

    public static void Register(string monsterIdEntry, LilyCreatureCombatProfile profile)
    {
        ConfiguredById[monsterIdEntry] = profile;
    }

    public static void RegisterExternalProvider(Func<MonsterModel, LilyCreatureCombatProfile?> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ExternalProviders.Add(provider);
    }

    /// <summary>
    /// 按配置表 `_跨幕自动补正规则` 对基础档案应用跨幕增量：
    /// 当 BaseAct != null 且 currentAct > BaseAct 时，Δ = currentAct - BaseAct，
    /// AC / attack_bonus / save_bonus 各 +5*Δ，adv +1*Δ，存在 DC 字段且 DC &lt; 99 时 DC +2*Δ。
    /// </summary>
    public static LilyCreatureCombatProfile ApplyCrossActScaling(LilyCreatureCombatProfile profile, int currentAct)
    {
        if (!profile.BaseAct.HasValue || currentAct <= profile.BaseAct.Value)
        {
            return profile;
        }
        int delta = currentAct - profile.BaseAct.Value;
        int nextDc = profile.HasDc && profile.DcModifier < 99
            ? profile.DcModifier + 2 * delta
            : profile.DcModifier;
        return profile with
        {
            ArmorClass = profile.ArmorClass + 5 * delta,
            AttackBonus = profile.AttackBonus + 5 * delta,
            SaveBonus = profile.SaveBonus + 5 * delta,
            DcModifier = nextDc,
            Adv = profile.Adv + delta
        };
    }

    public static int ResolveCurrentAct(MegaCrit.Sts2.Core.Runs.IRunState? runState) =>
        runState != null ? runState.CurrentActIndex + 1 : 0;

    public static int ResolveCurrentAct(Creature? creature) =>
        ResolveCurrentAct(creature?.CombatState?.RunState ?? creature?.Player?.RunState ?? creature?.PetOwner?.RunState);

    public static LilyCreatureCombatProfile GetProfile(MonsterModel? monster)
    {
        if (monster == null)
        {
            return default;
        }

        foreach (Func<MonsterModel, LilyCreatureCombatProfile?> provider in ExternalProviders)
        {
            LilyCreatureCombatProfile? provided = provider(monster);
            if (provided.HasValue)
            {
                return provided.Value;
            }
        }

        string entry = monster.Id.Entry;
        if (ConfiguredById.TryGetValue(entry, out LilyCreatureCombatProfile profile))
        {
            return profile;
        }

        // 兼容带命名空间前缀的 Id（例如某些模组怪物 "MOD-ID"）
        int dashIdx = entry.IndexOf('-');
        if (dashIdx >= 0 && ConfiguredById.TryGetValue(entry[(dashIdx + 1)..], out profile))
        {
            return profile;
        }

        return default; // 缺失字段全部严格默认为 0
    }

    public static LilyCreatureCombatProfile GetProfile(MonsterModel? monster, int currentAct)
    {
        return ApplyCrossActScaling(GetProfile(monster), currentAct);
    }

    public static LilyCreatureCombatProfile GetProfile(Creature? creature)
    {
        if (creature == null)
        {
            return default;
        }
        // 安魂召唤物优先使用收服时记录的最终基础档案快照（含当时跨幕补正，不随后续幕数重算）
        if (creature.GetPower<LilySummonedAllyPower>()?.CapturedProfile is LilyCreatureCombatProfile captured)
        {
            return captured;
        }
        return GetProfile(creature.Monster, ResolveCurrentAct(creature));
    }

    public static int GetArmorClass(Creature creature)
    {
        int value = GetProfile(creature).ArmorClass;
        value += SumCreatureModifiers(creature, m => m.GetArmorClassBonus(creature));
        return Math.Max(0, value);
    }

    public static int GetAttackBonus(Creature creature)
    {
        int value = GetProfile(creature).AttackBonus;
        value += SumCreatureModifiers(creature, m => m.GetAttackBonusModifier(creature));
        return value;
    }

    public static bool? GetCcibImmuneOverride(MonsterModel? monster)
    {
        return monster == null ? null : GetProfile(monster).CcibImmune;
    }

    public static int RollAttackBonusDice(Creature creature, Rng rng)
    {
        return creature.Monster == null
            ? 0
            : LilyDice.RollDiceOnly(rng, GetProfile(creature).AttackBonusDice);
    }

    public static int GetDc(Creature creature)
    {
        int value = GetProfile(creature).DcModifier;
        value += SumCreatureModifiers(creature, m => m.GetDcModifierBonus(creature));
        return value;
    }

    public static int GetSaveBonus(Creature creature) =>
        GetProfile(creature).SaveBonus + SumCreatureModifiers(creature, m => m.GetSaveBonusModifier(creature));

    private static int SumCreatureModifiers(Creature creature, Func<ILilyStatModifier, int> selector)
    {
        int sum = 0;
        foreach (PowerModel power in creature.Powers)
        {
            if (power is ILilyStatModifier mod)
            {
                sum += selector(mod);
            }
        }
        return sum;
    }
}

/// <summary>
/// 统一查询任意生物（莉莉玩家或敌方怪物）的 D&amp;D 战斗数值与检定优劣势。
/// Note: 明确隔离模组的豁免加值与 STS2 原版 Dexterity 能力。
/// </summary>
public static class LilyStatService
{
    public static int GetArmorClass(Creature creature)
    {
        if (creature.IsMonster && creature.Player == null)
        {
            if (creature.Monster is MegaCrit.Sts2.Core.Models.Monsters.Osty && creature.PetOwner?.Character is Lily.Core.Lily)
            {
                return GetArmorClass(creature.PetOwner.Creature);
            }
            return LilyEnemyStatsDatabase.GetArmorClass(creature);
        }
        int total = 0;
        int floor = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyStatModifier mod)
            {
                total += mod.GetArmorClassBonus(creature);
                floor = Math.Max(floor, mod.GetArmorClassFloor(creature));
            }
        }
        return Math.Max(floor, Math.Max(0, total));
    }

    public static int GetAttackBonus(Creature creature, int cardOffset = 0)
    {
        if (creature.IsMonster && creature.Player == null)
        {
            return LilyEnemyStatsDatabase.GetAttackBonus(creature) + cardOffset;
        }
        int total = cardOffset;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyStatModifier mod)
            {
                total += mod.GetAttackBonusModifier(creature);
            }
        }
        return total;
    }

    public static int GetSaveBonus(Creature creature)
    {
        // 注意：故意完全不读取 DexterityPower（原版敏捷）！
        if (creature.IsMonster && creature.Player == null)
        {
            return LilyEnemyStatsDatabase.GetSaveBonus(creature);
        }
        int total = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyStatModifier mod)
            {
                total += mod.GetSaveBonusModifier(creature);
            }
        }
        return total;
    }

    public static int GetDcModifier(Creature creature)
    {
        if (creature.IsMonster && creature.Player == null)
        {
            return LilyEnemyStatsDatabase.GetDc(creature);
        }
        int total = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyStatModifier mod)
            {
                total += mod.GetDcModifierBonus(creature);
            }
        }
        return total;
    }

    public static int GetFocusCheckBonus(Creature creature)
    {
        int total = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyStatModifier mod)
            {
                total += mod.GetFocusCheckBonusModifier(creature);
            }
        }
        return total;
    }

    public static int GetAttackCritThreshold(Creature attacker) =>
        GetAttackCritThreshold(attacker, null);

    public static int GetAttackCritThreshold(Creature attacker, Creature? target)
    {
        int threshold = 20;
        foreach (AbstractModel contributor in EnumerateContributors(attacker))
        {
            if (contributor is ILilyStatModifier mod)
            {
                threshold += mod.GetCritThresholdModifier(attacker);
            }
        }
        if (target != null && target != attacker)
        {
            foreach (AbstractModel contributor in EnumerateContributors(target))
            {
                if (contributor is ILilyStatModifier mod)
                {
                    threshold += mod.GetTargetCritThresholdModifier(attacker, target);
                }
            }
        }
        return Math.Clamp(threshold, 2, 20);
    }

    public static decimal GetCritDamageMultiplier(Creature attacker)
    {
        decimal mult = 2m;
        foreach (AbstractModel contributor in EnumerateContributors(attacker))
        {
            if (contributor is ILilyStatModifier mod)
            {
                mult = Math.Max(mult, mod.GetCritDamageMultiplier(attacker));
            }
        }
        return mult;
    }

    public static int GetPreBattleCharismaFlatBonus(Player player)
    {
        int total = 0;
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, player.Creature))
        {
            if (contributor is ILilyPreBattleCharismaBonusProvider provider)
            {
                total += provider.GetPreBattleCharismaBonus(player);
            }
        }
        return total;
    }

    public static int RollSaveBonus(Creature creature, Rng rng)
    {
        int total = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                total += provider.RollSaveBonus(creature, rng);
            }
        }
        return total;
    }

    public static (int Min, int Max) GetSaveRollBonusRange(Creature creature)
    {
        int min = 0;
        int max = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                (int pMin, int pMax) = provider.GetSaveBonusRange(creature);
                min += pMin;
                max += pMax;
            }
        }
        return (min, max);
    }

    public static (int Min, int Max) GetAttackRollBonusRange(Player? player, Creature attacker)
    {
        int min = 0;
        int max = 0;
        if (attacker.IsMonster && attacker.Player == null && attacker.Monster != null)
        {
            LilyDiceExpression expr = LilyEnemyStatsDatabase.GetProfile(attacker).AttackBonusDice;
            if (expr.HasDice)
            {
                min += expr.DiceCount;
                max += expr.DiceCount * expr.DiceSides;
            }
        }
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, attacker))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                (int pMin, int pMax) = provider.GetAttackBonusRange(player, attacker);
                min += pMin;
                max += pMax;
            }
        }
        return (min, max);
    }

    public static (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false, bool isInBattle = true)
    {
        int min = 0;
        int max = 0;
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, player.Creature))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                (int pMin, int pMax) = provider.GetCharismaBonusRange(player, consume);
                min += pMin;
                max += pMax;
                if (isInBattle)
                {
                    (int ibMin, int ibMax) = provider.GetInBattleCharismaBonusRange(player);
                    min += ibMin;
                    max += ibMax;
                }
            }
        }
        return (min, max);
    }

    public static bool HasNat1RerollProvider(Player? player, Creature creature)
    {
        return EnumeratePlayerAndCreatureContributors(player, creature).Any(c => c is ILilyNat1RerollProvider);
    }

    public static int RollFocusCheckBonus(Creature creature, Rng rng)
    {
        int total = 0;
        foreach (AbstractModel contributor in EnumerateContributors(creature))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                total += provider.RollFocusCheckBonus(creature, rng);
            }
        }
        return total;
    }

    public static LilyD20RollResult RollD20WithRelics(
        Player? player,
        Creature creature,
        Rng rng,
        LilyRollAdvantage mode = LilyRollAdvantage.Normal,
        int modifier = 0,
        int dc = 0)
    {
        int level = mode switch
        {
            LilyRollAdvantage.Advantage => 1,
            LilyRollAdvantage.Disadvantage => -1,
            _ => 0
        };
        return RollD20WithAdvantageLevel(player, creature, rng, level, modifier, dc);
    }

    public static LilyD20RollResult RollD20WithAdvantageLevel(
        Player? player,
        Creature creature,
        Rng rng,
        int advantageLevel,
        int modifier = 0,
        int dc = 0,
        bool usePreRolledQueue = true,
        Player? queueOwner = null,
        bool higherIsBetterForPlayer = true) =>
        RollD20WithAdvantageLevel(
            player,
            creature,
            rng,
            advantageLevel,
            modifier,
            dc,
            out _,
            usePreRolledQueue,
            queueOwner,
            higherIsBetterForPlayer);

    public static LilyD20RollResult RollD20WithAdvantageLevel(
        Player? player,
        Creature creature,
        Rng rng,
        int advantageLevel,
        int modifier,
        int dc,
        out bool anyGateMarked,
        bool usePreRolledQueue = true,
        Player? queueOwner = null,
        bool higherIsBetterForPlayer = true)
    {
        anyGateMarked = false;
        ICombatState? combatState = creature.CombatState ?? player?.Creature.CombatState;
        Player? effectiveQueueOwner = queueOwner;
        if (effectiveQueueOwner == null)
        {
            if (player?.Character is Lily.Core.Lily)
            {
                effectiveQueueOwner = player;
            }
            else if (creature.Player?.Character is Lily.Core.Lily)
            {
                effectiveQueueOwner = creature.Player;
            }
            else if (creature.PetOwner?.Character is Lily.Core.Lily)
            {
                effectiveQueueOwner = creature.PetOwner;
            }
        }

        Lily.Relics.LilyPreRolledDiceController? queue =
            usePreRolledQueue && combatState != null && combatState.Players.Any(p => p.Character is Lily.Core.Lily)
                ? Lily.Relics.LilyPreRolledDiceController.GetOrAttachShared(combatState)
                : null;

        LilyD20RollResult roll;
        if (queue != null)
        {
            int rollCount = 1 + Math.Abs(advantageLevel);
            int[] dice = queue.ConsumeDice(rollCount, rng, combatState, out anyGateMarked);
            roll = LilyDice.EvaluateD20Rolls(dice, advantageLevel, modifier, dc, higherIsBetterForPlayer);
        }
        else
        {
            roll = LilyDice.RollD20WithLevel(rng, advantageLevel, modifier, dc);
        }

        if (roll.IsNat1)
        {
            Func<int>? rerollFromQueue = queue != null
                ? () => LilyDice.ResolveWildDie(queue.ConsumeDice(1, rng, combatState)[0], higherIsBetterForPlayer)
                : null;
            foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, creature))
            {
                if (contributor is ILilyNat1RerollProvider reroller &&
                    reroller.TryRerollNat1(player, creature, rng, rerollFromQueue, out int newNatural))
                {
                    roll = roll with { NaturalRoll = newNatural };
                    break;
                }
            }
        }
        return roll;
    }

    public static int GetAdvantage(Creature creature) =>
        creature.GetPower<LilyAdvantagePower>()?.Amount ?? CalculateAdvantageLayers(creature);

    internal static int CalculateAdvantageLayers(Creature creature) =>
        LilyEnemyStatsDatabase.GetProfile(creature).Adv +
        creature.Powers.OfType<ILilyAdvantageLayers>().Sum(p => p.AdvantageLayers) +
        (creature.Player?.Relics.OfType<ILilyAdvantageLayers>().Sum(r => r.AdvantageLayers) ?? 0);

    // 比较掷骰者与对手的签名优势层数差值（roller - opponent），投掷 1 + |diff| 颗 d20。
    // 指定优劣势效果保底提供 ±1（至少两骰）并保留更高的层数差；正负指定效果互相抵消返回 0（单骰）。
    // 来自过往的列车对攻击与豁免强制施加至少 -1 劣势并保留更深的层数差。魅力检定与优势层数无关且指定效果不叠加骰数。
    public static int GetAdvantageLevel(Player? player, Creature creature, LilyRollKind kind, Creature? opponent = null) =>
        GetAdvantageLevelCore(player, creature, kind, opponent, opponentMonster: null);

    public static int GetAdvantageLevelAgainstMonster(Player? player, Creature creature, LilyRollKind kind, MonsterModel? opponentMonster) =>
        GetAdvantageLevelCore(player, creature, kind, opponent: null, opponentMonster);

    private static int GetAdvantageLevelCore(Player? player, Creature creature, LilyRollKind kind, Creature? opponent, MonsterModel? opponentMonster)
    {
        int adv = 0, dis = 0;
        foreach (var provider in EnumeratePlayerAndCreatureContributors(player, creature).OfType<ILilyAdvantageProvider>())
        {
            adv += provider.GetAdvantageSources(player, creature, kind);
            dis += provider.GetDisadvantageSources(player, creature, kind);
        }
        if (opponent != null && opponent != creature)
        {
            foreach (var provider in EnumeratePlayerAndCreatureContributors(opponent.Player, opponent).OfType<ILilyOpponentAdvantageProvider>())
            {
                adv += provider.GetOpponentAdvantageSources(opponent, creature, kind);
                dis += provider.GetOpponentDisadvantageSources(opponent, creature, kind);
            }
        }

        int currentAct = LilyEnemyStatsDatabase.ResolveCurrentAct(creature.CombatState?.RunState ?? player?.RunState);
        int opponentAdv = opponent != null
            ? GetAdvantage(opponent)
            : (opponentMonster != null ? LilyEnemyStatsDatabase.GetProfile(opponentMonster, currentAct).Adv : 0);
        int stackDiff = kind == LilyRollKind.CharismaCheck
            ? 0
            : LilyDice.ResolveAdvantageLevel(GetAdvantage(creature), opponentAdv);
        if (kind != LilyRollKind.CharismaCheck)
        {
            foreach (ILilyContextualAdvantageModifier mod in EnumeratePlayerAndCreatureContributors(player, creature).OfType<ILilyContextualAdvantageModifier>())
            {
                stackDiff += mod.GetContextualAdvantageDelta(creature, kind, opponent);
            }
            if (opponent != null && opponent != creature)
            {
                foreach (ILilyContextualAdvantageModifier mod in EnumeratePlayerAndCreatureContributors(opponent.Player, opponent).OfType<ILilyContextualAdvantageModifier>())
                {
                    stackDiff += mod.GetOpponentContextualAdvantageDelta(opponent, creature, kind);
                }
            }
        }

        if ((kind is LilyRollKind.AttackRoll or LilyRollKind.Save) && creature.GetPowerAmount<LilyTrainDisadvantagePower>() > 0)
        {
            return Math.Min(-1, stackDiff);
        }
        if (adv > 0 || dis > 0)
        {
            if (adv == dis)
            {
                return 0;
            }
            if (adv > dis)
            {
                return kind == LilyRollKind.CharismaCheck ? 1 : Math.Max(1, stackDiff);
            }
            return kind == LilyRollKind.CharismaCheck ? -1 : Math.Min(-1, stackDiff);
        }
        return stackDiff;
    }

    public static LilyRollAdvantage GetAdvantageMode(Player? player, Creature creature, LilyRollKind kind, Creature? opponent = null) =>
        LilyDice.ToRollAdvantage(GetAdvantageLevel(player, creature, kind, opponent));

    public static int GetAttackAdvantageLevel(Player? player, Creature attacker, Creature? target) =>
        GetAdvantageLevel(player, attacker, LilyRollKind.AttackRoll, target);

    public static LilyRollAdvantage GetAttackAdvantageMode(Player? player, Creature attacker, Creature? target) =>
        GetAdvantageMode(player, attacker, LilyRollKind.AttackRoll, target);

    public static bool IsAttackMustCrit(Player? player, Creature attacker, Creature? target)
    {
        if (target == null)
        {
            return false;
        }
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, attacker))
        {
            if (contributor is ILilyGuaranteedCritProvider p && p.IsAttackGuaranteedCrit(player, attacker, target))
            {
                return true;
            }
        }
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(target.Player, target))
        {
            if (contributor is ILilyGuaranteedCritProvider p && p.IsAttackGuaranteedCrit(player, attacker, target))
            {
                return true;
            }
        }
        return false;
    }

    public static int GetCharismaCheckAdvantageLevel(Player player) =>
        GetAdvantageLevel(player, player.Creature, LilyRollKind.CharismaCheck);

    public static LilyRollAdvantage GetCharismaCheckAdvantage(Player player) =>
        GetAdvantageMode(player, player.Creature, LilyRollKind.CharismaCheck);

    private static readonly HashSet<string> KnownAllAlliesCardEntries = new(StringComparer.OrdinalIgnoreCase)
    {
        "LILY_GROUP_HEAL",
        "LILY_NONEXISTENT_WAR_ZONE",
        "LILY_MASS_HEAL",
        "LILY_A_THOUSAND_LIGHTS",
        "LILY_DEATH_WARD",
        "LILY_WISH",
        "LILY-LILY_GROUP_HEAL",
        "LILY-LILY_NONEXISTENT_WAR_ZONE",
        "LILY-LILY_MASS_HEAL",
        "LILY-LILY_A_THOUSAND_LIGHTS",
        "LILY-LILY_DEATH_WARD",
        "LILY-LILY_WISH"
    };

    private static readonly string[] AllAlliesPhrases =
    {
        "all allies",
        "all your allies",
        "所有友方",
        "全体友方",
        "全部友方",
        "所有存活友方",
        "全体队友"
    };

    /// <summary>
    /// 判断卡牌是否属于描述中提及“所有友方”（all allies）的卡牌（供葡萄 Grape 等遗物使用）。
    /// 优先检查 <see cref="ILilyAllAlliesCard"/> 标记接口与已知卡牌 ID，再回退到中英文原始文本匹配。
    /// </summary>
    public static bool IsAllAlliesCard(CardModel? card)
    {
        if (card == null)
        {
            return false;
        }
        if (card is ILilyAllAlliesCard)
        {
            return true;
        }
        if (KnownAllAlliesCardEntries.Contains(card.Id.Entry))
        {
            return true;
        }
        try
        {
            string desc = card.Description.GetRawText();
            if (!string.IsNullOrEmpty(desc))
            {
                foreach (string phrase in AllAlliesPhrases)
                {
                    if (desc.Contains(phrase, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
        }
        return false;
    }

    public static int RollCharismaBonus(Player player, Rng rng, bool consume = true) =>
        RollCharismaBonus(player, rng, consume, isInBattle: true);

    public static int RollCharismaBonus(Player player, Rng rng, bool consume, bool isInBattle)
    {
        int total = 0;
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, player.Creature))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                total += provider.RollCharismaBonus(player, rng, consume);
                if (isInBattle)
                {
                    total += provider.RollInBattleCharismaBonus(player, rng, consume);
                }
            }
        }
        return total;
    }

    public static int RollAttackRollBonus(Player? player, Creature attacker, Rng rng)
    {
        int total = attacker.IsMonster && attacker.Player == null
            ? LilyEnemyStatsDatabase.RollAttackBonusDice(attacker, rng)
            : 0;
        foreach (AbstractModel contributor in EnumeratePlayerAndCreatureContributors(player, attacker))
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                total += provider.RollAttackBonus(player, attacker, rng);
            }
        }
        return total;
    }

    /// <summary>
    /// 相对优势伤害加值（角色基础.md §1，26-12-26.1 / 27-1-1.1）：攻击者优势层数每领先目标 1 层，伤害检定额外 +1d6；按最终伤害倍率缩放。
    /// </summary>
    public static int RollAdvantageDamageBonus(Creature attacker, Creature? target, Rng rng, bool isCrit, int extraRelativeAdv = 0) =>
        RollAdvantageDamageBonus(attacker, target, rng, isCrit ? GetCritDamageMultiplier(attacker) : 1m, extraRelativeAdv);

    public static int RollAdvantageDamageBonus(Creature attacker, Creature? target, Rng rng, decimal damageMultiplier, int extraRelativeAdv = 0)
    {
        if (target == null || target == attacker || damageMultiplier <= 0m)
        {
            return 0;
        }
        int advDelta = extraRelativeAdv;
        foreach (ILilyContextualAdvantageModifier mod in EnumerateContributors(attacker).OfType<ILilyContextualAdvantageModifier>())
        {
            advDelta += mod.GetAttackingAdvantageDelta(attacker, asAttacker: true);
        }
        foreach (ILilyContextualAdvantageModifier mod in EnumerateContributors(target).OfType<ILilyContextualAdvantageModifier>())
        {
            advDelta -= mod.GetAttackingAdvantageDelta(target, asAttacker: false);
        }
        int relativeAdv = Math.Max(0, GetAdvantage(attacker) - GetAdvantage(target) + advDelta);
        if (relativeAdv <= 0)
        {
            return 0;
        }
        int bonus = LilyDice.RollDiceOnly(rng, new LilyDiceExpression(relativeAdv, 6));
        int scaled = damageMultiplier != 1m ? LilyDice.ScaleCritDamage(bonus, damageMultiplier) : bonus;
        Log.Info($"[Lily Damage] Relative Advantage +{relativeAdv} ({attacker.Name} -> {target.Name}): +{relativeAdv}d6 => {bonus}{(damageMultiplier != 1m ? $" (×{damageMultiplier:0.##} => {scaled})" : string.Empty)}");
        return scaled;
    }

    public static int RollDamageRollBonus(Player? player, Creature attacker, Creature? target, Rng rng, bool isCrit) =>
        RollDamageRollBonus(player, attacker, target, rng, isCrit ? GetCritDamageMultiplier(attacker) : 1m, includeAdvantageBonus: true, extraRelativeAdv: 0);

    public static int RollDamageRollBonus(Player? player, Creature attacker, Creature? target, Rng rng, bool isCrit, bool includeAdvantageBonus, int extraRelativeAdv = 0) =>
        RollDamageRollBonus(player, attacker, target, rng, isCrit ? GetCritDamageMultiplier(attacker) : 1m, includeAdvantageBonus, extraRelativeAdv);

    public static int RollDamageRollBonus(Player? player, Creature attacker, Creature? target, Rng rng, decimal damageMultiplier, bool includeAdvantageBonus, int extraRelativeAdv = 0)
    {
        if (damageMultiplier <= 0m)
        {
            return 0;
        }
        int total = 0;
        bool hasPain = false;
        List<AbstractModel> contributors = EnumeratePlayerAndCreatureContributors(player, attacker).ToList();
        foreach (AbstractModel contributor in contributors)
        {
            if (contributor is ILilyRollBonusProvider provider)
            {
                total += provider.RollDamageBonusScaled(player, attacker, target, rng, damageMultiplier);
            }
            if (contributor is ILilyCharismaBonusToDamageMarker)
            {
                hasPain = true;
            }
        }

        if (hasPain && player != null && attacker == player.Creature)
        {
            int charismaBonus = RollCharismaBonus(player, rng, consume: false);
            if (charismaBonus > 0)
            {
                total += damageMultiplier != 1m
                    ? LilyDice.ScaleCritDamage(charismaBonus, damageMultiplier)
                    : charismaBonus;
            }
        }
        if (includeAdvantageBonus)
        {
            total += RollAdvantageDamageBonus(attacker, target, rng, damageMultiplier, extraRelativeAdv);
        }
        return total;
    }

    private static IEnumerable<AbstractModel> EnumerateContributors(Creature creature)
    {
        return EnumeratePlayerAndCreatureContributors(creature.Player, creature);
    }

    private static IEnumerable<AbstractModel> EnumeratePlayerAndCreatureContributors(Player? player, Creature creature)
    {
        if (player != null)
        {
            foreach (RelicModel relic in player.Relics)
            {
                yield return relic;
            }
        }
        foreach (PowerModel power in creature.Powers)
        {
            yield return power;
        }
    }
}
