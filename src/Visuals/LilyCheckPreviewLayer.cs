using System;
using System.Collections.Generic;
using Godot;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Lily.Visuals;

/// <summary>
/// 战斗场景内攻击命中 / 豁免通过预览层：
/// - 挂载在 NCombatUi 上，紧贴敌方单位生命条上方、意图图标下方，绝不遮挡意图或血条。
/// - 正向结果（攻击命中/重击、敌方豁免失败/大失败、魅力收服成功）共用同一套翡翠金芒棱面徽记 UI。
/// - 反向结果（攻击失手/天然1、敌方豁免通过、魅力收服失败）共用另一套相反的绯红紫灰斜杠护盾徽记 UI。
/// - 当随机加值跨越阈值、存在天然 1 重投或超队列时，诚实显示琥珀紫「待定」样式。
/// </summary>
public sealed partial class LilyCheckPreviewLayer : Control
{
    private readonly List<EnemyPreviewStrip> _strips = new();
    private readonly List<Creature> _activeTargets = new();
    private static Font? _cachedFont;

    // Positive (Land: Hit / Save Fail / Charm Pass) palette
    private static readonly Color LandBg = new("0F362DEE");
    private static readonly Color LandBorder = new("5CEEB8");
    private static readonly Color LandCritBorder = new("FFD966");
    private static readonly Color LandIcon = new("D7FFF0");
    private static readonly Color LandText = new("E8FFF6");
    private static readonly Color LandSubText = new("A7F0D5");

    // Negative (Miss: Attack Miss / Save Pass / Charm Fail) palette
    private static readonly Color MissBg = new("3A1423F0");
    private static readonly Color MissBorder = new("F26E8C");
    private static readonly Color MissIcon = new("FFD4DF");
    private static readonly Color MissText = new("FFEBF0");
    private static readonly Color MissSubText = new("F5B3C2");

    // Uncertain (random range crosses AC/DC, Nat-1 reroll, or queue overflow) palette
    private static readonly Color UncertainBg = new("2A1F3BEF");
    private static readonly Color UncertainBorder = new("E8C478");
    private static readonly Color UncertainIcon = new("FFF0C6");
    private static readonly Color UncertainText = new("FFF6DF");
    private static readonly Color UncertainSubText = new("E3D2AA");

    private static readonly Color OutlineInk = new("120C1AE6");

    public LilyCheckPreviewLayer()
    {
        Name = "LilyCheckPreviewLayer";
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 1;
        Visible = false;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void ApplyPreviews(IReadOnlyList<(Creature Target, IReadOnlyList<LilyRollPreviewResult> Rolls)> targetPreviews)
    {
        _activeTargets.Clear();
        if (targetPreviews == null || targetPreviews.Count == 0)
        {
            HideAll();
            return;
        }

        while (_strips.Count < targetPreviews.Count)
        {
            var strip = new EnemyPreviewStrip { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(strip);
            _strips.Add(strip);
        }

        for (int i = 0; i < _strips.Count; i++)
        {
            if (i >= targetPreviews.Count)
            {
                _strips[i].Visible = false;
                _strips[i].Target = null;
                continue;
            }
            (Creature target, IReadOnlyList<LilyRollPreviewResult> rolls) = targetPreviews[i];
            if (rolls.Count == 0 || target.IsDead)
            {
                _strips[i].Visible = false;
                _strips[i].Target = null;
                continue;
            }
            _strips[i].Target = target;
            _strips[i].SetRolls(rolls);
            _strips[i].Visible = true;
            _activeTargets.Add(target);
        }

        Visible = _activeTargets.Count > 0;
        if (Visible)
        {
            SyncPositions();
        }
    }

    public void HideAll()
    {
        _activeTargets.Clear();
        for (int i = 0; i < _strips.Count; i++)
        {
            _strips[i].Visible = false;
            _strips[i].Target = null;
        }
        Visible = false;
    }

    public void SyncPositions()
    {
        if (!Visible || !IsInsideTree())
        {
            return;
        }
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
        {
            return;
        }

        Transform2D toLocal = GetGlobalTransformWithCanvas().AffineInverse();
        Rect2 vpRect = GetViewport()?.GetVisibleRect() ?? new Rect2(0, 0, 1920, 1080);

        for (int i = 0; i < _strips.Count; i++)
        {
            EnemyPreviewStrip strip = _strips[i];
            if (!strip.Visible || strip.Target == null || strip.Target.IsDead)
            {
                strip.Visible = false;
                continue;
            }

            NCreature? node = room.GetCreatureNode(strip.Target);
            if (node == null || !GodotObject.IsInstanceValid(node) || node.Hitbox == null || !GodotObject.IsInstanceValid(node.Hitbox))
            {
                strip.Visible = false;
                continue;
            }

            Rect2 hbGlobal = node.Hitbox.GetGlobalRect();
            Vector2 globalAnchor = new(
                hbGlobal.GetCenter().X,
                Math.Min(hbGlobal.End.Y - 24f, hbGlobal.Position.Y + hbGlobal.Size.Y * 0.72f));
            Vector2 localAnchor = toLocal * globalAnchor;
            Vector2 pos = new(localAnchor.X - strip.Size.X * 0.5f, localAnchor.Y - strip.Size.Y * 0.5f);

            float minX = 12f;
            float maxX = Math.Max(minX, vpRect.Size.X - strip.Size.X - 12f);
            float minY = 128f;
            float maxY = Math.Max(minY, vpRect.Size.Y - strip.Size.Y - 120f);
            strip.Position = new Vector2(Mathf.Clamp(pos.X, minX, maxX), Mathf.Clamp(pos.Y, minY, maxY));
        }
    }

    private static Font GetUiFont()
    {
        if (_cachedFont != null && GodotObject.IsInstanceValid(_cachedFont))
        {
            return _cachedFont;
        }
        Font? loaded = ResourceLoader.Load<Font>("res://themes/kreon_bold_glyph_space_two.tres")
                       ?? ResourceLoader.Load<Font>("res://fonts/kreon_bold.ttf");
        _cachedFont = loaded ?? ThemeDB.FallbackFont;
        return _cachedFont;
    }

    private static Label CreateStyledLabel(int fontSize, Color color, int outlineSize = 3)
    {
        Font font = GetUiFont();
        var lbl = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        lbl.AddThemeFontOverride("font", font);
        lbl.ApplyLocaleFontSubstitution(FontType.Bold, "font");
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", color);
        lbl.AddThemeColorOverride("font_outline_color", OutlineInk);
        lbl.AddThemeConstantOverride("outline_size", outlineSize);
        return lbl;
    }

    private static string ResolveUiText(string key, string fallback)
    {
        try
        {
            LocString loc = new("lily_ui", key);
            if (loc.Exists())
            {
                return loc.GetFormattedText();
            }
        }
        catch
        {
        }
        return fallback;
    }

    private static string GetPrimaryLabel(LilyRollPreviewResult roll)
    {
        if (roll.IsOverflow && roll.Verdict == LilyCheckPreviewVerdict.Uncertain)
        {
            return ResolveUiText("QUEUE_PREVIEW_OVERFLOW_TAG", ">Q");
        }
        if (roll.Verdict == LilyCheckPreviewVerdict.Uncertain)
        {
            return ResolveUiText("QUEUE_PREVIEW_UNCERTAIN_TAG", "???");
        }
        if (roll.IsCharismaCheck)
        {
            return roll.Verdict == LilyCheckPreviewVerdict.Land
                ? ResolveUiText("QUEUE_PREVIEW_CHARM_PASS_TAG", "CHARM")
                : ResolveUiText("QUEUE_PREVIEW_CHARM_FAIL_TAG", "RESIST");
        }
        if (roll.IsSaveCheck)
        {
            if (roll.Verdict == LilyCheckPreviewVerdict.Land)
            {
                if (roll.IsCrit)
                {
                    return roll.CritPenalty switch
                    {
                        LilyCritPenaltyKind.SavedHalf => ResolveUiText("QUEUE_PREVIEW_CRIT_HALF_TAG", "CRIT-½"),
                        LilyCritPenaltyKind.MissedRegular => ResolveUiText("QUEUE_PREVIEW_CRIT_MINUS1_TAG", "CRIT-1×"),
                        _ => ResolveUiText("QUEUE_PREVIEW_SAVE_CRIT_TAG", "CRIT")
                    };
                }
                return ResolveUiText("QUEUE_PREVIEW_SAVE_FAIL_TAG", "FAIL");
            }
            return ResolveUiText("QUEUE_PREVIEW_SAVE_PASS_TAG", "SAVE");
        }
        if (roll.Verdict == LilyCheckPreviewVerdict.Land)
        {
            if (roll.IsCrit)
            {
                return roll.CritPenalty == LilyCritPenaltyKind.MissedRegular
                    ? ResolveUiText("QUEUE_PREVIEW_CRIT_MINUS1_TAG", "CRIT-1×")
                    : ResolveUiText("QUEUE_PREVIEW_CRIT_TAG", "CRIT");
            }
            return ResolveUiText("QUEUE_PREVIEW_HIT_TAG", "HIT");
        }
        return roll.IsNat1
            ? ResolveUiText("QUEUE_PREVIEW_NAT1_TAG", "NAT 1")
            : ResolveUiText("QUEUE_PREVIEW_MISS_TAG", "MISS");
    }

    private static string GetFormulaText(LilyRollPreviewResult roll)
    {
        if (roll.IsOverflow)
        {
            return ">Q";
        }
        string totalPart = roll.MinTotal == roll.MaxTotal
            ? roll.MinTotal.ToString()
            : $"{roll.MinTotal}–{roll.MaxTotal}";
        string targetPart = roll.MinTarget == roll.MaxTarget
            ? roll.MinTarget.ToString()
            : $"{roll.MinTarget}–{roll.MaxTarget}";
        string prefix = roll.IsSaveCheck ? "DC" : string.Empty;
        string gate = roll.TriggeredGate ? "✦" : string.Empty;
        return $"{totalPart}/{prefix}{targetPart}{gate}";
    }

    private sealed partial class EnemyPreviewStrip : Control
    {
        public Creature? Target { get; set; }
        private readonly List<CheckBadgeControl> _badges = new();
        private Label? _overflowLabel;
        private const int MaxVisibleBadges = 5;
        private const float Gap = 5f;

        public void SetRolls(IReadOnlyList<LilyRollPreviewResult> rolls)
        {
            bool compact = rolls.Count >= 2;
            int visibleCount = Math.Min(rolls.Count, MaxVisibleBadges);
            int hiddenCount = rolls.Count - visibleCount;

            while (_badges.Count < visibleCount)
            {
                var badge = new CheckBadgeControl { MouseFilter = MouseFilterEnum.Ignore };
                AddChild(badge);
                _badges.Add(badge);
            }

            float x = 0f;
            float maxH = 0f;
            for (int i = 0; i < _badges.Count; i++)
            {
                if (i >= visibleCount)
                {
                    _badges[i].Visible = false;
                    continue;
                }
                _badges[i].Configure(rolls[i], compact);
                _badges[i].Position = new Vector2(x, 0f);
                _badges[i].Visible = true;
                x += _badges[i].Size.X + (i < visibleCount - 1 ? Gap : 0f);
                maxH = Math.Max(maxH, _badges[i].Size.Y);
            }

            if (hiddenCount > 0)
            {
                if (_overflowLabel == null)
                {
                    _overflowLabel = CreateStyledLabel(14, new Color("FFE9B2"), 4);
                    AddChild(_overflowLabel);
                }
                _overflowLabel.Text = $"+{hiddenCount}";
                float ow = Math.Max(26f, _overflowLabel.GetMinimumSize().X + 4f);
                _overflowLabel.Position = new Vector2(x + Gap, 0f);
                _overflowLabel.Size = new Vector2(ow, maxH);
                _overflowLabel.Visible = true;
                x += Gap + ow;
            }
            else if (_overflowLabel != null)
            {
                _overflowLabel.Visible = false;
            }

            Size = new Vector2(x, maxH);
        }
    }

    private sealed partial class CheckBadgeControl : Control
    {
        private LilyRollPreviewResult _roll;
        private bool _compact;
        private readonly Label _mainLabel;
        private readonly Label _formulaLabel;

        public CheckBadgeControl()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            _mainLabel = CreateStyledLabel(16, LandText, 4);
            _formulaLabel = CreateStyledLabel(12, LandSubText, 3);
            AddChild(_mainLabel);
            AddChild(_formulaLabel);
        }

        public void Configure(LilyRollPreviewResult roll, bool compact)
        {
            _roll = roll;
            _compact = compact;

            Color textCol;
            Color subCol;
            if (roll.Verdict == LilyCheckPreviewVerdict.Land)
            {
                textCol = roll.IsCrit ? new Color("FFF6D2") : LandText;
                subCol = roll.IsCrit ? new Color("FFE7A0") : LandSubText;
            }
            else if (roll.Verdict == LilyCheckPreviewVerdict.Miss)
            {
                textCol = MissText;
                subCol = MissSubText;
            }
            else
            {
                textCol = UncertainText;
                subCol = UncertainSubText;
            }

            _mainLabel.Text = GetPrimaryLabel(roll);
            _mainLabel.AddThemeFontSizeOverride("font_size", compact ? 13 : 16);
            _mainLabel.AddThemeColorOverride("font_color", textCol);

            bool showFormula = !compact && !roll.IsNat1 && !roll.IsOverflow;
            _formulaLabel.Visible = showFormula;
            if (showFormula)
            {
                _formulaLabel.Text = GetFormulaText(roll);
                _formulaLabel.AddThemeFontSizeOverride("font_size", 12);
                _formulaLabel.AddThemeColorOverride("font_color", subCol);
            }

            float mainW = Math.Max(compact ? 26f : 32f, _mainLabel.GetMinimumSize().X);
            float formulaW = showFormula ? _formulaLabel.GetMinimumSize().X : 0f;
            float iconW = compact ? 18f : 22f;
            float padL = compact ? 10f : 14f;
            float padR = compact ? 11f : 15f;
            float gap = compact ? 4f : 6f;
            float h = compact ? 28f : 34f;
            float w = padL + iconW + gap + mainW + (showFormula ? (6f + formulaW) : 0f) + padR;

            Size = new Vector2(w, h);
            _mainLabel.Position = new Vector2(padL + iconW + gap, 0f);
            _mainLabel.Size = new Vector2(mainW + 2f, h);
            if (showFormula)
            {
                _formulaLabel.Position = new Vector2(padL + iconW + gap + mainW + 6f, 0.5f);
                _formulaLabel.Size = new Vector2(formulaW + 4f, h);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float w = Size.X;
            float h = Size.Y;
            float cy = h * 0.5f;
            float iconCx = (_compact ? 10f : 14f) + (_compact ? 9f : 11f);
            float iconR = _compact ? 6.5f : 8.2f;

            if (_roll.Verdict == LilyCheckPreviewVerdict.Land)
            {
                // Positive crest: sharp chamfered diamond-pointed banner + filled 4-point starburst diamond
                Color border = _roll.IsCrit ? LandCritBorder : LandBorder;
                float tip = h * 0.28f;
                Vector2[] poly =
                [
                    new(tip, 0f),
                    new(w - tip, 0f),
                    new(w, cy),
                    new(w - tip, h),
                    new(tip, h),
                    new(0f, cy)
                ];
                Vector2[] shadowPoly = OffsetPoly(poly, new Vector2(0f, 2f));
                DrawColoredPolygon(shadowPoly, new Color(0f, 0f, 0f, 0.42f));
                DrawColoredPolygon(poly, LandBg);
                // Top inner sheen
                DrawLine(new Vector2(tip + 2f, 2.5f), new Vector2(w - tip - 2f, 2.5f), new Color(border, 0.35f), 1.4f);
                DrawClosedPolyline(poly, border, _roll.IsCrit ? 2.4f : 1.9f);
                DrawHitDiamondEmblem(new Vector2(iconCx, cy), iconR, _roll.IsCrit ? new Color("FFF3B8") : LandIcon, border);
            }
            else if (_roll.Verdict == LilyCheckPreviewVerdict.Miss)
            {
                // Opposite negative crest: inverted flat-top notched shield + hollow crossed shield emblem
                float notch = h * 0.22f;
                Vector2[] poly =
                [
                    new(0f, notch * 0.5f),
                    new(notch * 0.8f, 0f),
                    new(w - notch * 0.8f, 0f),
                    new(w, notch * 0.5f),
                    new(w, h - notch * 1.15f),
                    new(w - notch * 1.2f, h),
                    new(notch * 1.2f, h),
                    new(0f, h - notch * 1.15f)
                ];
                Vector2[] shadowPoly = OffsetPoly(poly, new Vector2(0f, 2f));
                DrawColoredPolygon(shadowPoly, new Color(0f, 0f, 0f, 0.45f));
                DrawColoredPolygon(poly, MissBg);
                DrawLine(new Vector2(notch, h - 2.5f), new Vector2(w - notch, h - 2.5f), new Color(MissBorder, 0.30f), 1.2f);
                DrawClosedPolyline(poly, MissBorder, 1.9f);
                DrawDeflectShieldEmblem(new Vector2(iconCx, cy), iconR, MissIcon, MissBorder);
            }
            else
            {
                // Neutral uncertain pill: rounded slate-amethyst + split diamond
                Rect2 rect = new(Vector2.Zero, Size);
                var style = new StyleBoxFlat
                {
                    BgColor = UncertainBg,
                    BorderColor = UncertainBorder,
                    BorderWidthLeft = 2,
                    BorderWidthTop = 2,
                    BorderWidthRight = 2,
                    BorderWidthBottom = 2,
                    CornerRadiusTopLeft = 9,
                    CornerRadiusTopRight = 9,
                    CornerRadiusBottomLeft = 9,
                    CornerRadiusBottomRight = 9,
                    ShadowColor = new Color(0f, 0f, 0f, 0.40f),
                    ShadowSize = 4,
                    ShadowOffset = new Vector2(0f, 2f)
                };
                DrawStyleBox(style, rect);
                DrawUncertainEmblem(new Vector2(iconCx, cy), iconR, UncertainIcon, UncertainBorder);
            }
        }

        private void DrawHitDiamondEmblem(Vector2 c, float r, Color core, Color rim)
        {
            // Sharp 4-point starburst diamond (identical emblem for Attack Hit and Enemy Save Fail)
            float inner = r * 0.38f;
            Vector2[] star =
            [
                c + new Vector2(0f, -r),
                c + new Vector2(inner, -inner),
                c + new Vector2(r, 0f),
                c + new Vector2(inner, inner),
                c + new Vector2(0f, r),
                c + new Vector2(-inner, inner),
                c + new Vector2(-r, 0f),
                c + new Vector2(-inner, -inner)
            ];
            DrawColoredPolygon(star, core);
            DrawClosedPolyline(star, rim, 1.0f);
            DrawCircle(c, r * 0.22f, Colors.White, true, -1, true);
        }

        private void DrawDeflectShieldEmblem(Vector2 c, float r, Color stroke, Color rim)
        {
            // Opposite silhouette: hollow inverted shield crossed by diagonal X slash
            Vector2[] shield =
            [
                c + new Vector2(-r * 0.78f, -r * 0.68f),
                c + new Vector2(r * 0.78f, -r * 0.68f),
                c + new Vector2(r * 0.78f, r * 0.08f),
                c + new Vector2(0f, r * 0.88f),
                c + new Vector2(-r * 0.78f, r * 0.08f)
            ];
            DrawColoredPolygon(shield, new Color(0.18f, 0.04f, 0.09f, 0.65f));
            DrawClosedPolyline(shield, rim, 1.6f);
            float x = r * 0.48f;
            DrawLine(c + new Vector2(-x, -x), c + new Vector2(x, x), stroke, 2.0f, true);
            DrawLine(c + new Vector2(x, -x), c + new Vector2(-x, x), stroke, 2.0f, true);
        }

        private void DrawUncertainEmblem(Vector2 c, float r, Color stroke, Color rim)
        {
            Vector2[] diamond =
            [
                c + new Vector2(0f, -r * 0.85f),
                c + new Vector2(r * 0.85f, 0f),
                c + new Vector2(0f, r * 0.85f),
                c + new Vector2(-r * 0.85f, 0f)
            ];
            DrawClosedPolyline(diamond, rim, 1.5f);
            DrawCircle(c, r * 0.24f, stroke, true, -1, true);
        }

        private static Vector2[] OffsetPoly(Vector2[] src, Vector2 delta)
        {
            Vector2[] dst = new Vector2[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                dst[i] = src[i] + delta;
            }
            return dst;
        }

        private void DrawClosedPolyline(Vector2[] pts, Color col, float width)
        {
            Vector2[] closed = new Vector2[pts.Length + 1];
            Array.Copy(pts, closed, pts.Length);
            closed[^1] = pts[0];
            DrawPolyline(closed, col, width, true);
        }
    }
}
