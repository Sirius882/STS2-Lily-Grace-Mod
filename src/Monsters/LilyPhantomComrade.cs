using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Monsters;

/// <summary>
/// 「另一个世界线···」召唤的旧友幻影友方单位：
/// - 140（升级后 210）生命，0 基础 AC（可受护甲类卡牌加成），基础 1（升级后 2）优势层数；
/// - 绑定专注效果：每回合结束时随机攻击 1 名存活敌人，使用 D&amp;D 命中检定（+0 攻击加值，继承优势）与 3d10（升级后 2d20）伤害骰；
/// - 借用原版幽灵骑士（SpectralKnight）半透明幽蓝立绘作为占位视觉。
/// </summary>
public sealed class LilyPhantomComrade : CustomMonsterModel
{
    private const string SpectralKnightVisualScene = "spectral_knight";
    private const string SpectralSlashSfx = "event:/sfx/enemy/enemy_attacks/spectral_knight/spectral_knight_soul_slash";

    private int _customMaxHp = 140;
    private int _damageDiceCount = 3;
    private int _damageDiceSides = 10;
    private int _advantageLevel = 1;

    public int DamageDiceCount => _damageDiceCount;
    public int DamageDiceSides => _damageDiceSides;
    public int AdvantageLevel => _advantageLevel;
    public Creature? CurrentChosenTarget { get; private set; }
    public LilyDiceExpression DamageDice => new(_damageDiceCount, _damageDiceSides);
    public decimal NominalDamage => Math.Round(_damageDiceCount * (_damageDiceSides + 1) / 2m);

    public override bool ShouldShowInCompendium => false;
    public override bool HasDeathSfx => false;
    public override int MinInitialHp => _customMaxHp;
    public override int MaxInitialHp => _customMaxHp;
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;
    public override string? CustomVisualPath => null;

    public override IEnumerable<string> AssetPaths
    {
        get
        {
            List<string> paths = new()
            {
                SceneHelper.GetScenePath($"creature_visuals/{SpectralKnightVisualScene}")
            };
            MonsterMoveStateMachine sm = GenerateMoveStateMachine();
            foreach (MonsterState state in sm.States.Values)
            {
                if (state.IsMove && state is MoveState moveState)
                {
                    foreach (AbstractIntent intent in moveState.Intents)
                    {
                        paths.AddRange(intent.AssetPaths);
                    }
                }
            }
            return paths;
        }
    }

    public void Configure(int maxHp, int damageDiceCount, int damageDiceSides, int advantageLevel)
    {
        AssertMutable();
        _customMaxHp = Math.Max(1, maxHp);
        _damageDiceCount = Math.Max(1, damageDiceCount);
        _damageDiceSides = Math.Max(1, damageDiceSides);
        _advantageLevel = Math.Max(0, advantageLevel);
    }

    public override NCreatureVisuals? CreateCustomVisuals()
    {
        string scenePath = SceneHelper.GetScenePath($"creature_visuals/{SpectralKnightVisualScene}");
        NCreatureVisuals visuals = PreloadManager.Cache.GetScene(scenePath)
            .Instantiate<NCreatureVisuals>(PackedScene.GenEditState.Disabled);
        visuals.Modulate = new Color(0.66f, 0.88f, 1.0f, 0.72f);
        return visuals;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        AnimState idle = new("idle_loop", isLooping: true);
        AnimState debuff = new("debuff");
        AnimState attackSword = new("attack_sword");
        AnimState hurt = new("hurt");
        AnimState die = new("die");
        debuff.NextState = idle;
        attackSword.NextState = idle;
        hurt.NextState = idle;
        CreatureAnimator animator = new(idle, controller);
        animator.AddAnyState("Cast", debuff);
        animator.AddAnyState("AttackSword", attackSword);
        animator.AddAnyState("Dead", die);
        animator.AddAnyState("Hit", hurt);
        return animator;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState strike = new(
            "PHANTOM_STRIKE",
            PhantomStrikeMove,
            new SingleAttackIntent(() => NominalDamage));
        strike.FollowUpState = strike;
        return new MonsterMoveStateMachine(new MonsterState[] { strike }, strike);
    }

    private async Task PhantomStrikeMove(IReadOnlyList<Creature> targets)
    {
        List<Creature> candidates = targets
            .Where(t => t != null && t.IsAlive && t.IsHittable)
            .ToList();
        if (candidates.Count == 0 && Creature.CombatState != null)
        {
            candidates = Creature.CombatState.HittableEnemies.ToList();
        }
        if (candidates.Count == 0)
        {
            return;
        }

        Rng rng = Creature.CombatState?.RunState?.Rng.CombatTargets
            ?? RunRng?.MonsterAi
            ?? Rng.Chaotic;
        Creature target = candidates[rng.NextInt(0, candidates.Count)];

        CurrentChosenTarget = target;
        try
        {
            await DamageCmd.Attack(NominalDamage)
                .FromMonster(this)
                .WithAttackerAnim("AttackSword", 0.25f)
                .WithAttackerFx(null, SpectralSlashSfx)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(null);
        }
        finally
        {
            CurrentChosenTarget = null;
        }
    }
}
