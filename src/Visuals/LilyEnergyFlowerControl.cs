using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;

namespace Lily.Visuals;

/// <summary>
/// 莉莉战斗内 6 瓣矢量白百合能量指示器：
/// - 花瓣索引：0=12点(后层), 1=2点(前层), 2=4点(后层), 3=6点(前层), 4=8点(后层), 5=10点(前层)
/// - 绘层顺位：Z_ORDER = [0, 2, 4, 5, 1, 3]
/// - 消耗能量：按 floor(6 * energy / maxEnergy) 比例熄灭，自 #5 起逆时针（5→4→3→2→1→0）逐瓣分离飘落；
///   飘落轨迹由运行时随机采样的马尔可夫状态切换 + 垂直 Ornstein–Uhlenbeck 速度 SDE +
///   水平随机阻尼振子 SDE（Flutter）驱动，旋转并伴随角度连续变化，直至彻底飘出游戏窗口边界。
/// - 回复能量/回合开始：自当前起按顺时针（0→1→2→3→4→5）逐瓣自花心向外生长绽放；超过上限时全 6 瓣完整呈现。
/// </summary>
public sealed partial class LilyEnergyFlowerControl : Control
{
    public const string OrbBgPath = "res://lily/images/ui/combat/lily_energy/lily_energy_orb_bg.png";

    private const float BloomDurationSec = 0.34f;
    private const float BloomStaggerSec = 0.085f;
    private const float DetachStaggerSec = 0.055f;

    // 真实百合内外双层叶轮绘制顺序（背层 0,2,4 在前层 5,1,3 之后）
    private static readonly int[] ZOrder = { 0, 2, 4, 5, 1, 3 };
    private static readonly bool[] IsFrontLayer = { false, true, false, true, false, true };

    // 花心旋转锚点归一化坐标（用于附着于能量球时的呼吸摇曳与绽放）
    private static readonly Vector2[] RootPivots =
    {
        new(0.48046875f, 0.5151367f), // 0 Top
        new(0.48046875f, 0.5151367f), // 1 Upper-Right
        new(0.48437500f, 0.5151367f), // 2 Lower-Right
        new(0.48046875f, 0.5151367f), // 3 Bottom
        new(0.48046875f, 0.5151367f), // 4 Lower-Left
        new(0.48046875f, 0.5151367f), // 5 Upper-Left
    };

    // 各花瓣在 512x512 独立贴图中的透明像素质心归一化坐标（用于脱离后绕花瓣自身质心自然翻飞旋转）
    private static readonly Vector2[] PetalCentroids =
    {
        new(0.519734f, 0.304498f), // 0 Top
        new(0.672286f, 0.433492f), // 1 Upper-Right
        new(0.681346f, 0.638380f), // 2 Lower-Right
        new(0.500306f, 0.686087f), // 3 Bottom
        new(0.297776f, 0.592738f), // 4 Lower-Left
        new(0.328876f, 0.350289f), // 5 Upper-Left
    };

    public enum FallRegime
    {
        Glide = 0,
        Flutter = 1,
        Tumble = 2,
    }

    private sealed class PetalSlotState
    {
        public int Index;
        public TextureRect Node = null!;
        public Texture2D? Texture;
        public bool TargetVisible = true;
        public float Progress = 1f;
        public float StartProgress = 1f;
        public double AnimStartTime;
        public double AnimDuration;
        public bool PendingDetach;
        public double DetachAtTime;
        public float Phase;
    }

    /// <summary>
    /// 运行时脱离花朵并独立随风飘落的单个花瓣实例。
    /// 结合 traj.txt 中的三大平滑轨迹 SDE 模型：
    /// 1) Markov Regime-Switching (Glide / Flutter / Tumble)
    /// 2) 垂直 Ornstein–Uhlenbeck (Langevin 终端下沉 + 随机湍流阵风)
    /// 3) 水平随机阻尼振子 Stochastic Damped Oscillator (无规摆动落叶弧)
    /// 以及耦合连续角速度与三维俯仰透视倾角变化。
    /// </summary>
    public sealed partial class LilyFallingPetal : TextureRect
    {
        private const float MaxSubstep = 1f / 120f;
        private readonly Vector2 _initialScale;
        private readonly float _initialAlpha;
        public int PetalIndex => _petalIndex;

        private readonly int _petalIndex;
        private FallRegime _regime;
        private float _posX;
        private float _posY;
        private float _eqX;
        private float _vx;
        private float _vy;
        private float _wind;
        private float _windTarget;
        private float _omega0;
        private float _baseZeta;
        private float _weightScale;
        private float _spinRate;
        private float _spinDir;
        private float _pitchPhase;
        private float _pitchRate;
        private float _elapsed;

        public Vector2 CurrentVelocity => new(_vx, _vy);
        public FallRegime CurrentRegime => _regime;

        public LilyFallingPetal(
            int petalIndex,
            Texture2D? texture,
            Vector2 globalTopLeftPos,
            Vector2 controlSize,
            Vector2 centroidNorm,
            float initialRotation,
            Vector2 initialScale,
            float initialAlpha,
            Vector2 outwardDir)
        {
            _petalIndex = petalIndex;
            Texture = texture;
            MouseFilter = MouseFilterEnum.Ignore;
            ExpandMode = ExpandModeEnum.IgnoreSize;
            StretchMode = StretchModeEnum.KeepAspectCentered;
            Size = controlSize;
            PivotOffset = new Vector2(controlSize.X * centroidNorm.X, controlSize.Y * centroidNorm.Y);

            _posX = globalTopLeftPos.X;
            _posY = globalTopLeftPos.Y;
            _eqX = _posX;
            Position = globalTopLeftPos;
            Rotation = initialRotation;
            Scale = _initialScale = initialScale;
            _initialAlpha = initialAlpha;
            Modulate = new Color(1f, 1f, 1f, initialAlpha);

            var rng = Random.Shared;
            double uReg = rng.NextDouble();
            _regime = uReg < 0.40 ? FallRegime.Glide : (uReg < 0.85 ? FallRegime.Flutter : FallRegime.Tumble);

            // 每次脱离运行时随机生成初始风场、固有摆频、轻阻尼比、柔和初速度与旋转倾向
            _windTarget = SampleRange(rng, -20f, 44f);
            _wind = _windTarget + SampleRange(rng, -12f, 12f);
            _omega0 = SampleRange(rng, 2.0f, 3.8f);
            _baseZeta = SampleRange(rng, 0.13f, 0.27f);
            _weightScale = SampleRange(rng, 0.86f, 1.15f);

            float outSpeed = SampleRange(rng, 16f, 36f);
            _vx = outwardDir.X * outSpeed + SampleRange(rng, -22f, 26f);
            // 给予微弱脱瓣初浮力再平滑转为自然下沉，使位于屏幕底端能量球上的花瓣展现完整的飞舞飘落弧线
            _vy = outwardDir.Y * (outSpeed * 0.5f) - SampleRange(rng, 32f, 68f);

            _spinDir = rng.NextDouble() < 0.5 ? -1f : 1f;
            _spinRate = _spinDir * SampleRange(rng, 0.8f, 2.4f);
            _pitchPhase = SampleRange(rng, 0f, MathF.Tau);
            _pitchRate = SampleRange(rng, 1.4f, 3.2f);
        }

        public override void _Process(double delta)
        {
            if (delta <= 0.0)
                return;

            float dt = MathF.Min((float)delta, 0.25f);
            _elapsed += dt;

            int steps = Math.Max(1, (int)MathF.Ceiling(dt / MaxSubstep));
            float subDt = dt / steps;
            for (int s = 0; s < steps; s++)
                StepSde(subDt);

            Position = new Vector2(_posX, _posY);
            // 用质心保持交接帧连续。绕短轴翻面时只留下花瓣薄边，背光侧偏冷。
            float free = Mathf.SmoothStep(0f, 0.23f, _elapsed);
            float normal = Mathf.Cos(_pitchPhase);
            float edge = Mathf.Sqrt(0.017f + 0.983f * normal * normal);
            float tilt = Mathf.Lerp(1f, edge, free);
            float flutter = 1f - 0.082f * free * MathF.Pow(MathF.Sin(_pitchPhase + 0.65f), 2);
            Scale = _initialScale * new Vector2(tilt, flutter);
            float shade = (1 - normal) * 0.5f * free;
            Modulate = new Color(1f - 0.19f * shade, 1f - 0.21f * shade, 1f - 0.052f * shade, _initialAlpha);

            if (IsOutsideWindow())
                QueueFree();
        }

        public void StepSde(float dt)
        {
            var rng = Random.Shared;
            float sqrtDt = MathF.Sqrt(dt);

            // 1. 连续时间马尔可夫状态切换（Glide <-> Flutter <-> Tumble）
            StepRegimeSwitch(dt, rng);

            // 按当前状态取各 SDE 漂移与扩散系数
            (float vg, float gammaY, float sigmaY, float sigmaX, float zetaMul, float spinTargetMag, float sigmaR) =
                _regime switch
                {
                    FallRegime.Glide => (38f * _weightScale, 2.4f, 26f, 52f, 1.0f, 0.45f, 0.90f),
                    FallRegime.Flutter => (54f * _weightScale, 2.1f, 58f, 124f, 0.72f, 1.45f, 2.25f),
                    _ => (86f * _weightScale, 3.0f, 48f, 78f, 1.85f, 4.10f, 3.30f),
                };

            (float zX, float zY) = SampleNormalPair(rng);
            (float zR, float zW) = SampleNormalPair(rng);

            // 风速自身缓慢随机游走（Ornstein–Uhlenbeck 阵风）
            _wind += (-0.45f * (_wind - _windTarget) * dt) + 22f * sqrtDt * zW;
            _eqX += _wind * dt;

            // 2. 水平 Stochastic Damped Oscillator SDE (Model 3)
            float zeta = _baseZeta * zetaMul;
            float dvx = (-2f * zeta * _omega0 * (_vx - _wind) - (_omega0 * _omega0) * (_posX - _eqX)) * dt
                + sigmaX * sqrtDt * zX;
            _vx += dvx;
            _posX += _vx * dt;

            // 3. 垂直 Ornstein–Uhlenbeck Langevin 速度动力学 (Model 2; Godot 中 +Y 向下)
            float dvy = (-gammaY * (_vy - vg)) * dt + sigmaY * sqrtDt * zY;
            _vy += dvy;
            _posY += _vy * dt;

            // 4. 耦合角速度 OU 过程：受当前横移速度与状态驱动，连续改变倾角并旋转
            float targetSpin = _spinDir * spinTargetMag + _vx * 0.011f;
            _spinRate += (-2.2f * (_spinRate - targetSpin)) * dt + sigmaR * sqrtDt * zR;
            Rotation += _spinRate * dt;

            float targetPitchRate = _regime == FallRegime.Tumble ? 3.8f : (_regime == FallRegime.Flutter ? 2.4f : 1.1f);
            _pitchRate += (-2.0f * (_pitchRate - targetPitchRate)) * dt + 0.6f * sqrtDt * zW;
            _pitchPhase += _pitchRate * dt;
        }

        private void StepRegimeSwitch(float dt, Random rng)
        {
            float r1, r2;
            FallRegime s1, s2;
            switch (_regime)
            {
                case FallRegime.Glide:
                    r1 = 0.90f; s1 = FallRegime.Flutter;
                    r2 = 0.22f; s2 = FallRegime.Tumble;
                    break;
                case FallRegime.Flutter:
                    r1 = 0.72f; s1 = FallRegime.Glide;
                    r2 = 0.42f; s2 = FallRegime.Tumble;
                    break;
                default:
                    r1 = 1.45f; s1 = FallRegime.Flutter;
                    r2 = 0.40f; s2 = FallRegime.Glide;
                    break;
            }

            // 两个跃迁共用一次指数等待时间，以总强度分配出口。
            float p = 1f - MathF.Exp(-(r1 + r2) * dt);
            float p1 = p * r1 / (r1 + r2);
            float p2 = p - p1;
            double u = rng.NextDouble();
            if (u < p1)
            {
                _regime = s1;
            }
            else if (u < p1 + p2)
            {
                _regime = s2;
                if (rng.NextDouble() < 0.45)
                    _spinDir = -_spinDir;
            }
        }

        private bool IsOutsideWindow()
        {
            if (!IsInsideTree())
                return false;
            Viewport? vp = GetViewport();
            if (vp == null)
                return false;
            Rect2 rect = vp.GetVisibleRect();
            // 以变换后的四角作保守包围盒，窗口缩放或长时间飘浮时也不截断。
            Rect2 bounds = GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, Size);
            return !rect.Grow(2f).Intersects(bounds);
        }

        private static float SampleRange(Random rng, float min, float max) =>
            min + (float)rng.NextDouble() * (max - min);

        private static (float, float) SampleNormalPair(Random rng)
        {
            double u1 = Math.Max(1e-7, rng.NextDouble());
            double u2 = rng.NextDouble();
            double mag = Math.Sqrt(-2.0 * Math.Log(u1));
            double ang = 2.0 * Math.PI * u2;
            return ((float)(mag * Math.Cos(ang)), (float)(mag * Math.Sin(ang)));
        }
    }

    private readonly PetalSlotState[] _petals = new PetalSlotState[6];
    private Control? _fallingOverlay;
    private Player? _player;
    private int _currentTargetCount = 6;
    private double _elapsedSec;
    private int _turn;
    private PlayerCombatState? _subscribedState;

    /// <summary>
    /// 计算应保留的花瓣数量：clamp(floor(6 * energy / maxEnergy), 0, 6)；满能或溢出均显示全 6 瓣。
    /// </summary>
    public static int ComputeVisiblePetalCount(int energy, int maxEnergy)
    {
        if (maxEnergy <= 0)
            return energy > 0 ? 6 : 0;
        if (energy >= maxEnergy)
            return 6;
        if (energy <= 0)
            return 0;
        return (int)Math.Clamp((6L * energy) / maxEnergy, 0L, 6L);
    }

    /// <summary>
    /// 返回当花瓣从 oldCount 变为 newCount 时的触发索引顺序。
    /// 凋零/脱离（减少）自高编号起逆时针（例如 6→4 依次 5, 4）；绽放恢复（增加）按升序恢复。
    /// </summary>
    public static IReadOnlyList<int> GetTransitionOrder(int oldCount, int newCount)
    {
        int clampedOld = Math.Clamp(oldCount, 0, 6);
        int clampedNew = Math.Clamp(newCount, 0, 6);
        var order = new List<int>(6);
        if (clampedNew < clampedOld)
        {
            for (int i = clampedOld - 1; i >= clampedNew; i--)
                order.Add(i);
        }
        else if (clampedNew > clampedOld)
        {
            for (int i = clampedOld; i < clampedNew; i++)
                order.Add(i);
        }
        return order;
    }

    public void Initialize(Player? player)
    {
        _player = player;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _turn = _player?.PlayerCombatState?.TurnNumber ?? 0;

        for (int i = 0; i < 6; i++)
        {
            _petals[i] = new PetalSlotState
            {
                Index = i,
                Phase = i * 1.05f,
            };
        }

        foreach (int idx in ZOrder)
        {
            Texture2D? tex = ResourceLoader.Load<Texture2D>($"res://lily/images/ui/combat/lily_energy/lily_energy_petal_{idx}.png");
            var rect = new TextureRect
            {
                Name = $"LilyPetal_{idx}",
                MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = tex,
            };
            AddChild(rect);
            rect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _petals[idx].Texture = tex;
            _petals[idx].Node = rect;
        }

        Resized += UpdateAllPivots;
        UpdateAllPivots();

        int initial = _player?.PlayerCombatState != null
            ? ComputeVisiblePetalCount(_player.PlayerCombatState.Energy, _player.PlayerCombatState.MaxEnergy)
            : 6;

        SetVisiblePetalCount(0, animate: false);
        if (initial > 0)
            SetVisiblePetalCount(initial, animate: true);
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        _subscribedState = _player?.PlayerCombatState;
        if (_subscribedState != null)
            _subscribedState.EnergyChanged += OnEnergyChanged;
        if (CombatManager.Instance != null)
            CombatManager.Instance.TurnStarted += OnTurnStarted;
        if (CombatManager.Instance?.StateTracker != null)
            CombatManager.Instance.StateTracker.CombatStateChanged += OnCombatStateChanged;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_subscribedState != null)
            _subscribedState.EnergyChanged -= OnEnergyChanged;
        _subscribedState = null;
        if (CombatManager.Instance != null)
            CombatManager.Instance.TurnStarted -= OnTurnStarted;
        if (CombatManager.Instance?.StateTracker != null)
            CombatManager.Instance.StateTracker.CombatStateChanged -= OnCombatStateChanged;
        if (_fallingOverlay != null && GodotObject.IsInstanceValid(_fallingOverlay))
        {
            _fallingOverlay.QueueFree();
            _fallingOverlay = null;
        }
    }

    private void OnEnergyChanged(int oldEnergy, int newEnergy)
    {
        _ = oldEnergy;
        _ = newEnergy;
        SyncFromPlayer(animate: true);
    }

    private void OnTurnStarted(CombatState state)
    {
        if (state.CurrentSide != CombatSide.Player || _player?.PlayerCombatState is not { } combat)
            return;
        if (_turn == combat.TurnNumber)
            return;
        _turn = combat.TurnNumber;
        SetVisiblePetalCount(0, animate: false);
        SyncFromPlayer(animate: true);
    }

    private void OnCombatStateChanged(CombatState combatState)
    {
        _ = combatState;
        SyncFromPlayer(animate: true);
    }

    public void SyncFromPlayer(bool animate = true)
    {
        if (_player?.PlayerCombatState == null)
            return;

        PlayerCombatState combat = _player.PlayerCombatState;
        // 能量在 TurnStarted 之前恢复。保留能量或跳过同伴回合时，按本人回合号只展开一次。
        if (animate && _turn != combat.TurnNumber && combat.Energy > 0 &&
            _player.Creature.CombatState?.CurrentSide == CombatSide.Player)
        {
            _turn = combat.TurnNumber;
            SetVisiblePetalCount(0, animate: false);
        }
        int nextCount = ComputeVisiblePetalCount(combat.Energy, combat.MaxEnergy);
        SetVisiblePetalCount(nextCount, animate);
    }

    public int GetActiveFallingPetalCount()
    {
        if (_fallingOverlay == null || !GodotObject.IsInstanceValid(_fallingOverlay))
            return 0;
        int count = 0;
        foreach (Node child in _fallingOverlay.GetChildren())
        {
            if (child is LilyFallingPetal p && GodotObject.IsInstanceValid(p) && !p.IsQueuedForDeletion())
                count++;
        }
        return count;
    }

    public void SetVisiblePetalCount(int count, bool animate = true)
    {
        int next = Math.Clamp(count, 0, 6);
        int prev = _currentTargetCount;
        _currentTargetCount = next;

        if (!animate)
        {
            for (int i = 0; i < 6; i++)
            {
                bool vis = i < next;
                PetalSlotState p = _petals[i];
                p.TargetVisible = vis;
                p.PendingDetach = false;
                p.Progress = vis ? 1f : 0f;
                p.StartProgress = p.Progress;
                p.AnimDuration = 0.0;
                ApplyAttachedPetalVisual(p, _elapsedSec);
            }
            return;
        }

        if (next == prev)
            return;
        // 快速连续出牌时把新事件接在同向队列之后，反向时只取消尚未真正离开的花瓣。
        double start = _elapsedSec;
        foreach (var other in _petals)
        {
            if (next < prev && other.PendingDetach)
                start = Math.Max(start, other.DetachAtTime + DetachStaggerSec);
            else if (next > prev && other.TargetVisible && other.AnimDuration > 0.0)
                start = Math.Max(start, other.AnimStartTime + BloomStaggerSec);
        }
        foreach (int i in GetTransitionOrder(prev, next))
        {
            PetalSlotState p = _petals[i];
            bool shouldShow = i < next;
            p.TargetVisible = shouldShow;

            if (shouldShow)
            {
                // 回复能量/回合开始出现：取消待脱离标记，自花心处按顺时针交错生长绽放
                p.PendingDetach = false;
                p.StartProgress = p.Progress;
                p.AnimStartTime = start;
                start += BloomStaggerSec;
                p.AnimDuration = BloomDurationSec;
            }
            else
            {
                // 消耗能量：按逆时针交错时刻分离为独立花瓣在全屏飘落，母花对应瓣即刻隐去
                p.AnimDuration = 0.0;
                if (start <= _elapsedSec || p.Progress <= 0.002f)
                {
                    DetachPetalNow(p);
                }
                else
                {
                    p.PendingDetach = true;
                    p.DetachAtTime = start;
                }
                start += DetachStaggerSec;
            }
        }
    }

    public override void _Process(double delta)
    {
        _elapsedSec += delta;
        for (int i = 5; i >= 0; i--)
        {
            PetalSlotState p = _petals[i];
            if (p.PendingDetach && _elapsedSec >= p.DetachAtTime)
            {
                p.PendingDetach = false;
                if (!p.TargetVisible)
                    DetachPetalNow(p);
            }

            if (p.TargetVisible)
            {
                if (p.AnimDuration <= 0.0)
                {
                    p.Progress = 1f;
                }
                else if (_elapsedSec >= p.AnimStartTime)
                {
                    float raw = Math.Clamp((float)((_elapsedSec - p.AnimStartTime) / p.AnimDuration), 0f, 1f);
                    float shaped = MathF.Pow(raw, 1.35f);
                    float eased = MathF.Min(1.06f, EaseOutBack(shaped));
                    p.Progress = p.StartProgress + (1f - p.StartProgress) * eased;
                    if (raw >= 1f)
                    {
                        p.Progress = 1f;
                        p.AnimDuration = 0.0;
                    }
                }
            }

            ApplyAttachedPetalVisual(p, _elapsedSec);
        }
    }

    private void DetachPetalNow(PetalSlotState p)
    {
        TextureRect? rect = p.Node;
        if (rect == null || !GodotObject.IsInstanceValid(rect) || !IsInsideTree() || p.Progress <= 0.002f || !rect.Visible)
        {
            p.Progress = 0f;
            p.StartProgress = 0f;
            ApplyAttachedPetalVisual(p, _elapsedSec);
            return;
        }

        Vector2 sz = rect.Size;
        if (sz.X <= 1f || sz.Y <= 1f)
            sz = Size.X > 1f && Size.Y > 1f ? Size : new Vector2(128f, 128f);

        Control? overlay = EnsureFallingOverlay();
        if (overlay == null)
            return;
        Transform2D xf = overlay.GetGlobalTransformWithCanvas().AffineInverse() * rect.GetGlobalTransformWithCanvas();
        Vector2 centroidLocal = new(sz.X * PetalCentroids[p.Index].X, sz.Y * PetalCentroids[p.Index].Y);
        Vector2 rootLocal = new(sz.X * RootPivots[p.Index].X, sz.Y * RootPivots[p.Index].Y);
        Vector2 centroidGlobal = xf * centroidLocal;
        Vector2 rootGlobal = xf * rootLocal;
        Vector2 outward = centroidGlobal - rootGlobal;
        Vector2 outwardDir = outward.LengthSquared() > 1e-4f ? outward.Normalized() : Vector2.Up;

        Vector2 globalTopLeft = centroidGlobal - centroidLocal;
        float globalRot = xf.Rotation;
        Vector2 globalScale = xf.Scale;
        float alpha = rect.Modulate.A;

        p.Progress = 0f;
        p.StartProgress = 0f;
        ApplyAttachedPetalVisual(p, _elapsedSec);

        var falling = new LilyFallingPetal(
            p.Index,
            p.Texture,
            globalTopLeft,
            sz,
            PetalCentroids[p.Index],
            globalRot,
            globalScale,
            alpha,
            outwardDir);

        overlay.AddChild(falling);
    }

    private Control? EnsureFallingOverlay()
    {
        if (_fallingOverlay != null && GodotObject.IsInstanceValid(_fallingOverlay) && _fallingOverlay.IsInsideTree())
            return _fallingOverlay;

        // TopLevel 透明覆层：不受 NEnergyCounter 128x128 尺寸与回合末 AnimOut 位移裁剪影响，覆盖全窗口坐标
        _fallingOverlay = new Control
        {
            Name = "LilyFallingPetalsOverlay",
            TopLevel = true,
            MouseFilter = MouseFilterEnum.Ignore,
            ClipContents = false,
            ZIndex = 20,
            Position = Vector2.Zero,
        };
        AddChild(_fallingOverlay);
        return _fallingOverlay;
    }

    private void UpdateAllPivots()
    {
        Vector2 sz = Size;
        if (sz.X <= 1f || sz.Y <= 1f)
            sz = new Vector2(128f, 128f);

        for (int i = 0; i < 6; i++)
        {
            TextureRect? node = _petals[i]?.Node;
            if (node != null && GodotObject.IsInstanceValid(node))
                node.PivotOffset = new Vector2(sz.X * RootPivots[i].X, sz.Y * RootPivots[i].Y);
        }
    }

    private static void ApplyAttachedPetalVisual(PetalSlotState p, double timeSec)
    {
        TextureRect? node = p.Node;
        if (node == null || !GodotObject.IsInstanceValid(node))
            return;

        float prog = MathF.Max(0f, p.Progress);
        if (prog <= 0.002f)
        {
            node.Visible = false;
            node.Scale = Vector2.Zero;
            node.Modulate = new Color(1f, 1f, 1f, 0f);
            return;
        }

        node.Visible = true;
        float t = (float)timeSec;
        float swayRot = MathF.Sin(t * 1.6f + p.Phase) * 0.016f;
        float swayScale = 1f + MathF.Sin(t * 2.1f + p.Phase * 0.7f) * 0.01f;

        float scale = prog * swayScale;
        float bloomRot = (1f - MathF.Min(1f, prog)) * (IsFrontLayer[p.Index] ? -0.22f : 0.22f);
        float alpha = Math.Clamp(prog * 3.5f, 0f, 1f);

        node.Scale = new Vector2(scale, scale);
        node.Rotation = swayRot + bloomRot;
        node.Modulate = new Color(1f, 1f, 1f, alpha);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.35f;
        const float c3 = c1 + 1f;
        float xm1 = t - 1f;
        return 1f + c3 * xm1 * xm1 * xm1 + c1 * xm1 * xm1;
    }
}
