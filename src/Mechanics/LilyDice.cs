using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Mechanics;

/// <summary>
/// 优劣势模式（按双方层数差值比较）。
/// Advantage/Disadvantage state (signed layer comparison).
/// </summary>
public enum LilyRollAdvantage
{
    Normal = 0,
    Advantage = 1,
    Disadvantage = 2
}

/// <summary>
/// D&amp;D 骰式表达式（例如 2d6+3）。
/// </summary>
public readonly record struct LilyDiceExpression(int DiceCount, int DiceSides, int FlatBonus = 0)
{
    public bool HasDice => DiceCount > 0 && DiceSides > 0;
    public int MinDamage => Math.Max(0, DiceCount + FlatBonus);
    public int MaxDamage => Math.Max(0, DiceCount * DiceSides + FlatBonus);

    public string FormatSignedBonus()
    {
        if (!HasDice)
        {
            return FlatBonus >= 0 ? $"+{FlatBonus}" : FlatBonus.ToString();
        }

        string diceText = $"{DiceCount}d{DiceSides}";
        if (FlatBonus == 0)
        {
            return $"+{diceText}";
        }
        return FlatBonus > 0 ? $"+{diceText}+{FlatBonus}" : $"+{diceText}{FlatBonus}";
    }

    public override string ToString()
    {
        if (FlatBonus == 0)
        {
            return $"{DiceCount}d{DiceSides}";
        }
        return FlatBonus > 0 ? $"{DiceCount}d{DiceSides}+{FlatBonus}" : $"{DiceCount}d{DiceSides}{FlatBonus}";
    }
}

/// <summary>
/// d20 检定结果快照，记录自然骰面、全部投掷结果、优势等级、调整值与最终结果。
/// </summary>
public readonly record struct LilyD20RollResult(
    int NaturalRoll,
    int FirstDie,
    int? SecondDie,
    LilyRollAdvantage Mode,
    int Modifier,
    int Dc,
    int AdvantageLevel,
    IReadOnlyList<int>? DiceRolls,
    IReadOnlyList<int>? RawDiceRolls = null,
    int SelectedIndex = 0)
{
    public LilyD20RollResult(
        int NaturalRoll,
        int FirstDie,
        int? SecondDie,
        LilyRollAdvantage Mode,
        int Modifier,
        int Dc)
        : this(
            NaturalRoll,
            FirstDie,
            SecondDie,
            Mode,
            Modifier,
            Dc,
            Mode switch
            {
                LilyRollAdvantage.Advantage => 1,
                LilyRollAdvantage.Disadvantage => -1,
                _ => 0
            },
            SecondDie.HasValue ? new[] { FirstDie, SecondDie.Value } : new[] { FirstDie })
    {
    }

    public int RollCount => DiceRolls?.Count ?? (1 + Math.Abs(AdvantageLevel));
    public int Total => NaturalRoll + Modifier;
    public bool IsNat20 => NaturalRoll == 20;
    public bool IsNat1 => NaturalRoll == 1;

    public string FormatDiceSuffix() =>
        DiceRolls is { Count: > 1 } dice ? $" [rolls={string.Join(",", dice)}]" : string.Empty;

    /// <summary>
    /// 按 D&amp;D 默认大成功/大失败规则判定是否通过 DC。
    /// When <paramref name="useCriticalRules"/> is true, Nat 20 always succeeds and Nat 1 always fails.
    /// </summary>
    public bool IsSuccess(bool useCriticalRules = true)
    {
        if (useCriticalRules)
        {
            if (IsNat1)
            {
                return false;
            }
            if (IsNat20)
            {
                return true;
            }
        }
        return Total >= Dc;
    }
}

/// <summary>
/// 确定性种子骰子系统（严格使用 STS2 的 <see cref="Rng"/> 流，禁止 Random.Shared）。
/// Deterministic RNG dice roller bound strictly to game <see cref="IRunState.Rng"/> for Save/Load and MP sync.
/// </summary>
public static class LilyDice
{
    /// <summary>
    /// 层数可为负。返回差值 (roller - opponent)，投掷 1 + |diff| 颗骰。
    /// Returns signed stack difference (roller - opponent); roll count scales as 1 + |diff|.
    /// </summary>
    public static int ResolveAdvantageLevel(int roller, int opponent) => roller - opponent;

    public static LilyRollAdvantage ToRollAdvantage(int advantageLevel) =>
        advantageLevel > 0 ? LilyRollAdvantage.Advantage :
        advantageLevel < 0 ? LilyRollAdvantage.Disadvantage : LilyRollAdvantage.Normal;

    public static LilyRollAdvantage ResolveAdvantageMode(int roller, int opponent) =>
        ToRollAdvantage(ResolveAdvantageLevel(roller, opponent));

    public static Rng GetDeterministicRng(IRunState? runState, Rng? rngOverride = null)
    {
        if (rngOverride != null)
        {
            return rngOverride;
        }
        if (runState != null)
        {
            return runState.Rng.Niche;
        }
        throw new InvalidOperationException("[Lily] A deterministic Rng or IRunState must be provided for dice rolls.");
    }

    public const int WildZeroDie = 0;

    /// <summary>
    /// 黄金零骰（0）在检定中自动取对玩家最有利的端点值（higherIsBetter 为真取 20，否则取 1）。
    /// </summary>
    public static int ResolveWildDie(int rawValue, bool higherIsBetter) =>
        rawValue == WildZeroDie ? (higherIsBetter ? 20 : 1) : rawValue;

    /// <summary>
    /// 对单颗骰面施加增减雕点（保留黄金零骰 0；可选保留原始 20 点不被压回 19）。
    /// </summary>
    public static int ApplyDieDelta(int rawValue, int delta, int maxCap = 20, bool preserveExisting20 = false)
    {
        if (rawValue == WildZeroDie)
        {
            return WildZeroDie;
        }
        if (preserveExisting20 && rawValue >= 20 && delta > 0)
        {
            return 20;
        }
        return Math.Clamp(rawValue + delta, 1, Math.Clamp(maxCap, 1, 20));
    }

    /// <summary>
    /// 判定给定的一组弃骰中是否同时存在两颗不同骰子分别满足 &lt;= lowMax 与 &gt;= highMin（黄金零骰 0 可充当任一端）。
    /// </summary>
    public static bool MatchesHighLowPair(IReadOnlyList<int> rawValues, int lowMax = 5, int highMin = 16)
    {
        if (rawValues.Count < 2)
        {
            return false;
        }
        for (int i = 0; i < rawValues.Count; i++)
        {
            bool matchesLow = rawValues[i] == WildZeroDie || rawValues[i] <= lowMax;
            if (!matchesLow) continue;
            for (int j = 0; j < rawValues.Count; j++)
            {
                if (i == j) continue;
                bool matchesHigh = rawValues[j] == WildZeroDie || rawValues[j] >= highMin;
                if (matchesHigh)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// 使用给定的一组 d20 自然骰面计算优劣势结果（供预掷骰队列结算共用；黄金零骰 0 自动取对玩家最有利值）。
    /// </summary>
    public static LilyD20RollResult EvaluateD20Rolls(
        IReadOnlyList<int> rolls,
        int advantageLevel,
        int modifier = 0,
        int dc = 0,
        bool higherIsBetterForPlayer = true)
    {
        if (rolls == null || rolls.Count == 0)
        {
            throw new ArgumentException("At least one d20 roll is required.", nameof(rolls));
        }

        LilyRollAdvantage mode = ToRollAdvantage(advantageLevel);
        int[] effective = new int[rolls.Count];
        for (int i = 0; i < rolls.Count; i++)
        {
            effective[i] = ResolveWildDie(rolls[i], higherIsBetterForPlayer);
        }

        int selectedIndex = 0;
        int natural = effective[0];
        for (int i = 1; i < effective.Length; i++)
        {
            if (advantageLevel > 0 ? effective[i] > natural : effective[i] < natural)
            {
                natural = effective[i];
                selectedIndex = i;
            }
        }

        int? second = effective.Length >= 2 ? effective[1] : null;
        return new LilyD20RollResult(
            natural,
            effective[0],
            second,
            mode,
            modifier,
            dc,
            advantageLevel,
            effective,
            rolls is int[] arr ? (int[])arr.Clone() : new List<int>(rolls),
            selectedIndex);
    }

    /// <summary>
    /// 按优劣势等级投掷 1 + |advantageLevel| 颗 d20（正取最高、负取最低、0 投掷 1 颗）。
    /// </summary>
    public static LilyD20RollResult RollD20WithLevel(
        Rng rng,
        int advantageLevel,
        int modifier = 0,
        int dc = 0)
    {
        ArgumentNullException.ThrowIfNull(rng);

        int rollCount = 1 + Math.Abs(advantageLevel);
        int[] rolls = new int[rollCount];
        for (int i = 0; i < rollCount; i++)
        {
            rolls[i] = rng.NextInt(1, 21);
        }

        return EvaluateD20Rolls(rolls, advantageLevel, modifier, dc);
    }

    /// <summary>
    /// 投掷 1d20 检定并应用优劣势（±1 等级）与加值。
    /// </summary>
    public static LilyD20RollResult RollD20(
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
        return RollD20WithLevel(rng, level, modifier, dc);
    }

    /// <summary>
    /// 投掷骰式中的纯骰子部分（不含 FlatBonus）。
    /// </summary>
    public static int RollDiceOnly(Rng rng, LilyDiceExpression expr)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (!expr.HasDice)
        {
            return 0;
        }

        int sum = 0;
        for (int i = 0; i < expr.DiceCount; i++)
        {
            sum += rng.NextInt(1, expr.DiceSides + 1);
        }
        return sum;
    }

    /// <summary>
    /// 按重击倍率缩放伤害值（向下取整，最小返回 0）。
    /// </summary>
    public static int ScaleCritDamage(int baseValue, decimal critMultiplier = 2m)
    {
        if (baseValue <= 0 || critMultiplier <= 0m)
        {
            return 0;
        }
        return (int)Math.Floor(baseValue * critMultiplier);
    }

    /// <summary>
    /// 投掷伤害骰表达式（重击时按 2x 翻倍，最小返回 0）。
    /// </summary>
    public static int RollDamage(Rng rng, LilyDiceExpression expr, bool isCrit = false) =>
        RollDamage(rng, expr, isCrit, 2m);

    /// <summary>
    /// 投掷伤害骰表达式（重击时按指定倍率缩放总伤害，最小返回 0）。
    /// </summary>
    public static int RollDamage(Rng rng, LilyDiceExpression expr, bool isCrit, decimal critMultiplier)
    {
        ArgumentNullException.ThrowIfNull(rng);

        int total = Math.Max(0, expr.FlatBonus + RollDiceOnly(rng, expr));
        return isCrit ? ScaleCritDamage(total, critMultiplier) : total;
    }
}
