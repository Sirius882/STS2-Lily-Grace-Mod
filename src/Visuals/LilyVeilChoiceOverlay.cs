using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace Lily.Visuals;

/// <summary>
/// 白色头纱 / 黑色头纱专属强化选择界面（哥特梦境 · 羊皮纸古金风格）。
/// - 自动区分「积分晋升（4 选 1，暴击 3/3 后自动移除）」与「首领加冕（5 选 1，含 +1 基础优势）」；
/// - 支持多笔待选强化连续无缝过渡（例如黑色头纱拾取 +5 积分，或 Boss 战胜利同时满 3 积分）；
/// - 仅向本地拥有者弹出，确认后通过 LilyVeilBase.TryApplyLocalChoice 同步至所有联机端。
/// </summary>
public partial class LilyVeilChoiceOverlay : Control, IOverlayScreen, IScreenContext
{
    private const string VeilUiArtDir = "res://lily/images/ui/veil/";
    private const string FallbackBoldFontPath = "res://themes/kreon_bold_glyph_space_two.tres";
    private const string FallbackBoldFontRawPath = "res://fonts/kreon_bold.ttf";
    private const string FallbackRegularFontPath = "res://fonts/kreon_regular.ttf";

    private static LilyVeilChoiceOverlay? _activeOverlay;
    private static bool _openScheduled;

    private Player? _player;
    private LilyVeilBase? _veil;

    private VeilBackdropCanvas? _backdrop;
    private Control? _panelContainer;
    private VeilFrameCanvas? _frameCanvas;
    private TextureRect? _veilThumb;
    private Label? _eyebrowLabel;
    private Label? _titleLabel;
    private Label? _subtitleLabel;
    private Label? _queueStatusLabel;
    private HBoxContainer? _cardRow;
    private Label? _statsRibbonLabel;
    private Label? _footerHintLabel;
    private Button? _laterButton;

    private readonly List<VeilOptionCard> _cards = new();
    private Tween? _fadeTween;
    private Tween? _transitionTween;
    private bool _isClosing;
    private bool _isTransitioning;
    private bool _currentIsBossMode;
    private float _panelWidth = 1020f;
    private float _panelHeight = 592f;

    public NetScreenType ScreenType => NetScreenType.Rewards;

    public bool UseSharedBackstop => true;

    public Control? DefaultFocusedControl => _cards.FirstOrDefault();

    public static bool IsOpen => _activeOverlay != null && GodotObject.IsInstanceValid(_activeOverlay);

    internal bool IsClosing => _isClosing;

    public static void TryScheduleOpenForPlayer(Player? player)
    {
        if (TestMode.IsOn || player == null || !LocalContext.IsMe(player))
        {
            return;
        }
        if (Godot.Engine.GetMainLoop() == null || IsOpen || _openScheduled)
        {
            return;
        }
        _openScheduled = true;
        TaskHelper.RunSafely(WaitAndShowAsync(player));
    }

    private static async Task WaitAndShowAsync(Player player)
    {
        try
        {
            int spins = 0;
            while (spins < 180)
            {
                bool changingRooms = RunManager.Instance?.IsChangingRooms == true;
                bool actionRunning = RunManager.Instance?.ActionExecutor.IsRunning == true;
                bool inCombat = CombatManager.Instance?.IsInProgress == true;
                bool hasStack = NOverlayStack.Instance != null && GodotObject.IsInstanceValid(NOverlayStack.Instance);
                if (!changingRooms && !actionRunning && !inCombat && hasStack)
                {
                    break;
                }
                spins++;
                await Task.Delay(32);
            }

            // Brief pause so reward banners/relic-obtained animations settle before Veil rises cleanly.
            await Task.Delay(120);

            if (RunManager.Instance?.WinTime > 0f || CombatManager.Instance?.IsInProgress == true)
            {
                return;
            }
            if (!LocalContext.IsMe(player))
            {
                return;
            }
            LilyVeilBase? veil = LilyVeilBase.GetFor(player);
            if (veil == null || !veil.HasPendingChoice)
            {
                return;
            }
            ShowForPlayer(player);
        }
        catch (Exception ex)
        {
            Log.Warn($"[Lily Veil] Deferred overlay open failed: {ex.Message}");
        }
        finally
        {
            _openScheduled = false;
        }
    }

    public static LilyVeilChoiceOverlay? ShowForPlayer(Player? player)
    {
        if (TestMode.IsOn || player == null || !LocalContext.IsMe(player))
        {
            return null;
        }
        if (CombatManager.Instance?.IsInProgress == true)
        {
            LilyCalloutHelper.ShowKey(player.Creature, "VEIL_CALLOUT_COMBAT_LOCKED");
            return null;
        }
        LilyVeilBase? veil = LilyVeilBase.GetFor(player);
        if (veil == null || !veil.HasPendingChoice)
        {
            return null;
        }
        NOverlayStack? stack = NOverlayStack.Instance;
        if (stack == null || !GodotObject.IsInstanceValid(stack))
        {
            return null;
        }
        if (IsOpen && !_activeOverlay!._isClosing && _activeOverlay._player == player)
        {
            Lily.Patches.LilyVeilPatches.VeilOverlayStackPriorityPatch.BringToFront(stack, _activeOverlay);
            _activeOverlay.RefreshView(animateCardsIn: true);
            return _activeOverlay;
        }
        if (IsOpen && _activeOverlay!._isClosing)
        {
            return null;
        }

        LilyVeilChoiceOverlay overlay = new()
        {
            Name = "LilyVeilChoiceOverlay",
            _player = player,
            _veil = veil
        };
        _activeOverlay = overlay;
        stack.Push(overlay);
        return overlay;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;

        BuildSceneTree();
        Resized += UpdateResponsiveLayout;
        RefreshView(animateCardsIn: true);
        CallDeferred(MethodName.UpdateResponsiveLayout);
    }

    public override void _ExitTree()
    {
        _fadeTween?.Kill();
        _transitionTween?.Kill();
        if (ReferenceEquals(_activeOverlay, this))
        {
            _activeOverlay = null;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_isClosing || _isTransitioning || !Visible)
        {
            return;
        }
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }
        if (key.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            CloseOverlay();
            return;
        }

        int slot = key.Keycode switch
        {
            Key.Key1 or Key.Kp1 => 0,
            Key.Key2 or Key.Kp2 => 1,
            Key.Key3 or Key.Kp3 => 2,
            Key.Key4 or Key.Kp4 => 3,
            Key.Key5 or Key.Kp5 => 4,
            _ => -1
        };
        if (slot >= 0 && slot < _cards.Count)
        {
            GetViewport().SetInputAsHandled();
            HandleOptionSelected(_cards[slot]);
        }
    }

    public void AfterOverlayOpened()
    {
        UpdateResponsiveLayout();
        Modulate = Colors.Transparent;
        _fadeTween?.Kill();
        _fadeTween = CreateTween();
        _fadeTween.TweenProperty(this, "modulate:a", 1f, 0.24f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
    }

    public void AfterOverlayClosed()
    {
        _fadeTween?.Kill();
        _transitionTween?.Kill();
        if (ReferenceEquals(_activeOverlay, this))
        {
            _activeOverlay = null;
        }
        this.QueueFreeSafely();
    }

    public void AfterOverlayShown()
    {
        Visible = true;
    }

    public void AfterOverlayHidden()
    {
        Visible = false;
    }

    private void BuildSceneTree()
    {
        bool isBlack = _veil?.IsBlackVeil == true;

        _backdrop = new VeilBackdropCanvas(isBlack)
        {
            Name = "VeilBackdrop",
            MouseFilter = MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_backdrop);

        _panelContainer = new Control
        {
            Name = "VeilPanel",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _panelContainer.SetAnchorsPreset(LayoutPreset.TopLeft);
        AddChild(_panelContainer);

        _frameCanvas = new VeilFrameCanvas(isBlack)
        {
            Name = "VeilFrame",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _frameCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _panelContainer.AddChild(_frameCanvas);

        VBoxContainer mainStack = new()
        {
            Name = "MainStack",
            Alignment = BoxContainer.AlignmentMode.Begin,
            MouseFilter = MouseFilterEnum.Ignore
        };
        mainStack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        mainStack.OffsetLeft = 34f;
        mainStack.OffsetRight = -34f;
        mainStack.OffsetTop = 26f;
        mainStack.OffsetBottom = -22f;
        mainStack.AddThemeConstantOverride("separation", 10);
        _panelContainer.AddChild(mainStack);

        // Eyebrow row with miniature Veil icon
        HBoxContainer eyebrowRow = new()
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        eyebrowRow.AddThemeConstantOverride("separation", 8);
        mainStack.AddChild(eyebrowRow);

        _veilThumb = new TextureRect
        {
            CustomMinimumSize = new Vector2(26f, 26f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        if (_veil != null)
        {
            try
            {
                _veilThumb.Texture = _veil.Icon;
            }
            catch
            {
            }
        }
        eyebrowRow.AddChild(_veilThumb);

        _eyebrowLabel = MakeStyledLabel(14, bold: true, new Color("DFC180"), outlineSize: 3);
        eyebrowRow.AddChild(_eyebrowLabel);

        _titleLabel = MakeStyledLabel(34, bold: true, new Color("F9EED7"), outlineSize: 8);
        _titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        mainStack.AddChild(_titleLabel);

        _subtitleLabel = MakeStyledLabel(15, bold: false, new Color("CFC4B6"), outlineSize: 2);
        _subtitleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _subtitleLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        mainStack.AddChild(_subtitleLabel);

        // Queue status pill centered
        CenterContainer pillCenter = new() { MouseFilter = MouseFilterEnum.Ignore };
        PanelContainer queuePill = new() { MouseFilter = MouseFilterEnum.Ignore };
        StyleBoxFlat pillStyle = new()
        {
            BgColor = isBlack ? new Color("21162FE8") : new Color("241B30E8"),
            BorderColor = new Color("C9A76999"),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 14,
            CornerRadiusTopRight = 14,
            CornerRadiusBottomLeft = 14,
            CornerRadiusBottomRight = 14,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };
        queuePill.AddThemeStyleboxOverride("panel", pillStyle);
        _queueStatusLabel = MakeStyledLabel(14, bold: true, new Color("F2DDA8"), outlineSize: 2);
        _queueStatusLabel.HorizontalAlignment = HorizontalAlignment.Center;
        queuePill.AddChild(_queueStatusLabel);
        pillCenter.AddChild(queuePill);
        mainStack.AddChild(pillCenter);

        // Spacer above cards
        Control topSpacer = new() { CustomMinimumSize = new Vector2(0f, 6f), MouseFilter = MouseFilterEnum.Ignore };
        mainStack.AddChild(topSpacer);

        // Card row
        _cardRow = new HBoxContainer
        {
            Name = "OptionCardRow",
            Alignment = BoxContainer.AlignmentMode.Center,
            CustomMinimumSize = new Vector2(0f, 306f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _cardRow.AddThemeConstantOverride("separation", 16);
        mainStack.AddChild(_cardRow);

        // Flexible spacer pushes footer neatly to bottom
        Control flexSpacer = new()
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        mainStack.AddChild(flexSpacer);

        // Thin divider line
        ColorRect divider = new()
        {
            CustomMinimumSize = new Vector2(0f, 1f),
            Color = new Color("C9A76944"),
            MouseFilter = MouseFilterEnum.Ignore
        };
        mainStack.AddChild(divider);

        // Current accumulated stats ribbon
        _statsRibbonLabel = MakeStyledLabel(14, bold: true, new Color("E4D2AF"), outlineSize: 2);
        _statsRibbonLabel.HorizontalAlignment = HorizontalAlignment.Center;
        mainStack.AddChild(_statsRibbonLabel);

        // Footer row: hint + "Choose Later" button
        HBoxContainer footerRow = new()
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        mainStack.AddChild(footerRow);

        _footerHintLabel = MakeStyledLabel(13, bold: false, new Color("AFA396"), outlineSize: 2);
        _footerHintLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _footerHintLabel.VerticalAlignment = VerticalAlignment.Center;
        footerRow.AddChild(_footerHintLabel);

        _laterButton = BuildLaterButton();
        _laterButton.Pressed += OnLaterPressed;
        footerRow.AddChild(_laterButton);
    }

    private void RefreshView(bool animateCardsIn)
    {
        _veil = LilyVeilBase.GetFor(_player);
        if (_veil == null || !_veil.HasPendingChoice || _panelContainer == null || _cardRow == null)
        {
            CloseOverlay();
            return;
        }

        bool isBlack = _veil.IsBlackVeil;
        _currentIsBossMode = _veil.IsNextChoiceBoss;
        IReadOnlyList<LilyVeilUpgradeOption> options = _veil.GetAvailableOptions(_currentIsBossMode);

        // Fit panel snugly around active card count while staying generous inside 1280x720
        float cardWidth = options.Count switch
        {
            >= 5 => 204f,
            4 => 222f,
            _ => 242f
        };
        _panelWidth = options.Count switch
        {
            >= 5 => 1168f,
            4 => 1020f,
            _ => 860f
        };
        _panelHeight = 592f;
        UpdateResponsiveLayout();

        _backdrop?.SetTheme(isBlack, _currentIsBossMode);
        _frameCanvas?.SetTheme(isBlack, _currentIsBossMode);

        if (_veilThumb != null)
        {
            try
            {
                _veilThumb.Texture = _veil.Icon;
            }
            catch
            {
            }
        }

        if (_eyebrowLabel != null)
        {
            _eyebrowLabel.Text = GetLocText(
                isBlack ? "VEIL_CHOICE_EYEBROW_BLACK" : "VEIL_CHOICE_EYEBROW_WHITE",
                isBlack ? "BLACK VEIL · ECLIPSE" : "WHITE VEIL · OATH");
            _eyebrowLabel.AddThemeColorOverride("font_color",
                _currentIsBossMode ? new Color("F2CC79") : (isBlack ? new Color("CBB0F2") : new Color("DFC180")));
        }

        if (_titleLabel != null)
        {
            _titleLabel.Text = GetLocText(
                _currentIsBossMode ? "VEIL_CHOICE_TITLE_BOSS" : "VEIL_CHOICE_TITLE_POINT",
                _currentIsBossMode ? "Crown of the Veil" : "Veil Progression");
            _titleLabel.AddThemeColorOverride("font_color",
                _currentIsBossMode ? new Color("FCE6AB") : new Color("F9EED7"));
        }

        if (_subtitleLabel != null)
        {
            _subtitleLabel.Text = GetLocText(
                _currentIsBossMode ? "VEIL_CHOICE_SUBTITLE_BOSS" : "VEIL_CHOICE_SUBTITLE_POINT",
                _currentIsBossMode
                    ? "Boss victory grants 1 of 5 permanent upgrades (costs no points)."
                    : "Spend 3 points to choose 1 permanent upgrade (excess carries over).");
        }

        if (_queueStatusLabel != null)
        {
            _queueStatusLabel.Text = GetLocText(
                "VEIL_CHOICE_QUEUE_STATUS",
                $"Points: {_veil.Points}  ·  Point Picks: {_veil.PendingPointChoices}  ·  Boss Picks: {_veil.PendingBossChoices}",
                ("Points", _veil.Points),
                ("PointPicks", _veil.PendingPointChoices),
                ("PendingBoss", _veil.PendingBossChoices));
        }

        if (_statsRibbonLabel != null)
        {
            _statsRibbonLabel.Text = GetLocText(
                "VEIL_CHOICE_CURRENT_STATS",
                $"AC +{_veil.AcBonus}   ·   Skill DC +{_veil.SkillDcBonus}   ·   Attack +{_veil.AttackBonus}   ·   Crit -{_veil.CritThresholdPicks}/{LilyVeilBase.MaxCritThresholdPicks}   ·   Base Adv +{_veil.BaseAdvBonus}",
                ("Ac", _veil.AcBonus),
                ("Dc", _veil.SkillDcBonus),
                ("Atk", _veil.AttackBonus),
                ("Crit", _veil.CritThresholdPicks),
                ("CritMax", LilyVeilBase.MaxCritThresholdPicks),
                ("Adv", _veil.BaseAdvBonus));
        }

        if (_footerHintLabel != null)
        {
            string confirmHint = GetLocText(
                "VEIL_CHOICE_CONFIRM_HINT",
                $"Click a card or press 1–{options.Count} to claim",
                ("Count", options.Count));
            string reopenHint = GetLocText(
                "VEIL_CHOICE_PENDING_HINT",
                "Right-click the Veil relic to reopen pending choices");
            _footerHintLabel.Text = $"{confirmHint}   ·   {reopenHint}";
        }

        if (_laterButton != null)
        {
            _laterButton.Text = GetLocText("VEIL_CHOICE_LATER", "Choose Later");
        }

        // Clear and rebuild option cards
        foreach (Node child in _cardRow.GetChildren())
        {
            _cardRow.RemoveChild(child);
            child.QueueFree();
        }
        _cards.Clear();

        for (int i = 0; i < options.Count; i++)
        {
            LilyVeilUpgradeOption opt = options[i];
            VeilOptionCard card = BuildOptionCard(opt, i, cardWidth, _veil);
            _cardRow.AddChild(card);
            _cards.Add(card);
        }

        // Wire controller/keyboard focus chain
        for (int i = 0; i < _cards.Count; i++)
        {
            VeilOptionCard c = _cards[i];
            c.FocusNeighborLeft = _cards[(i - 1 + _cards.Count) % _cards.Count].GetPath();
            c.FocusNeighborRight = _cards[(i + 1) % _cards.Count].GetPath();
            if (_laterButton != null)
            {
                c.FocusNeighborBottom = _laterButton.GetPath();
            }
        }
        if (_laterButton != null && _cards.Count > 0)
        {
            _laterButton.FocusNeighborTop = _cards[_cards.Count / 2].GetPath();
        }

        if (animateCardsIn)
        {
            _transitionTween?.Kill();
            _transitionTween = CreateTween().SetParallel(true);
            for (int i = 0; i < _cards.Count; i++)
            {
                VeilOptionCard card = _cards[i];
                card.Modulate = new Color(1f, 1f, 1f, 0f);
                card.Scale = new Vector2(0.94f, 0.94f);
                float delay = 0.04f * i;
                _transitionTween.TweenProperty(card, "modulate:a", 1f, 0.24f)
                    .SetDelay(delay)
                    .SetEase(Tween.EaseType.Out)
                    .SetTrans(Tween.TransitionType.Cubic);
                _transitionTween.TweenProperty(card, "scale", Vector2.One, 0.28f)
                    .SetDelay(delay)
                    .SetEase(Tween.EaseType.Out)
                    .SetTrans(Tween.TransitionType.Back);
            }
        }
    }

    private VeilOptionCard BuildOptionCard(LilyVeilUpgradeOption option, int index, float width, LilyVeilBase veil)
    {
        Color accent = option switch
        {
            LilyVeilUpgradeOption.Ac => new Color("8CC5D6"),
            LilyVeilUpgradeOption.SkillDc => new Color("B98CE8"),
            LilyVeilUpgradeOption.Attack => new Color("E8B861"),
            LilyVeilUpgradeOption.CritThreshold => new Color("E3748A"),
            LilyVeilUpgradeOption.BaseAdv => new Color("F8DE94"),
            _ => new Color("DFC180")
        };

        string title;
        string subtitle;
        string delta;
        string desc;
        string emblemFile;

        switch (option)
        {
            case LilyVeilUpgradeOption.Ac:
                title = GetLocText("VEIL_OPT_AC_TITLE", "+2 AC");
                subtitle = GetLocText("VEIL_OPT_AC_SUB", "Permanent Armor Class");
                delta = GetLocText("VEIL_OPT_GAIN_DELTA", $"+{veil.AcBonus} → +{veil.AcBonus + LilyVeilBase.AcPerPick}",
                    ("Before", $"+{veil.AcBonus}"), ("After", $"+{veil.AcBonus + LilyVeilBase.AcPerPick}"));
                desc = GetLocText("VEIL_OPT_AC_DESC", "Permanently increase Lily's AC by +2.");
                emblemFile = "veil_ac.png";
                break;

            case LilyVeilUpgradeOption.SkillDc:
                title = GetLocText("VEIL_OPT_DC_TITLE", "+2 Skill DC");
                subtitle = GetLocText("VEIL_OPT_DC_SUB", "Permanent Saving Throw DC");
                delta = GetLocText("VEIL_OPT_GAIN_DELTA", $"+{veil.SkillDcBonus} → +{veil.SkillDcBonus + LilyVeilBase.DcPerPick}",
                    ("Before", $"+{veil.SkillDcBonus}"), ("After", $"+{veil.SkillDcBonus + LilyVeilBase.DcPerPick}"));
                desc = GetLocText("VEIL_OPT_DC_DESC", "Permanently increase enemy Saving Throw DC you force by +2.");
                emblemFile = "veil_dc.png";
                break;

            case LilyVeilUpgradeOption.Attack:
                title = GetLocText("VEIL_OPT_ATK_TITLE", "+2 Attack Roll");
                subtitle = GetLocText("VEIL_OPT_ATK_SUB", "Permanent Hit Bonus");
                delta = GetLocText("VEIL_OPT_GAIN_DELTA", $"+{veil.AttackBonus} → +{veil.AttackBonus + LilyVeilBase.AttackPerPick}",
                    ("Before", $"+{veil.AttackBonus}"), ("After", $"+{veil.AttackBonus + LilyVeilBase.AttackPerPick}"));
                desc = GetLocText("VEIL_OPT_ATK_DESC", "Permanently increase Lily's Attack Roll bonus by +2.");
                emblemFile = "veil_atk.png";
                break;

            case LilyVeilUpgradeOption.CritThreshold:
                int remain = Math.Max(0, LilyVeilBase.MaxCritThresholdPicks - veil.CritThresholdPicks);
                title = GetLocText("VEIL_OPT_CRIT_TITLE", "-1 Crit Threshold");
                subtitle = GetLocText("VEIL_OPT_CRIT_SUB", $"Stacks {veil.CritThresholdPicks}/{LilyVeilBase.MaxCritThresholdPicks} · Remaining: {remain}",
                    ("Crit", veil.CritThresholdPicks), ("CritMax", LilyVeilBase.MaxCritThresholdPicks), ("Remain", remain));
                delta = GetLocText("VEIL_OPT_GAIN_DELTA",
                    $"-{veil.CritThresholdPicks}/{LilyVeilBase.MaxCritThresholdPicks} → -{veil.CritThresholdPicks + 1}/{LilyVeilBase.MaxCritThresholdPicks}",
                    ("Before", $"-{veil.CritThresholdPicks}/{LilyVeilBase.MaxCritThresholdPicks}"),
                    ("After", $"-{veil.CritThresholdPicks + 1}/{LilyVeilBase.MaxCritThresholdPicks}"));
                desc = GetLocText("VEIL_OPT_CRIT_DESC", "Permanently lower crit threshold by 1 for Attack Rolls & enemy Saving Throws. Removed after 3 picks.");
                emblemFile = "veil_crit.png";
                break;

            case LilyVeilUpgradeOption.BaseAdv:
            default:
                title = GetLocText("VEIL_OPT_ADV_TITLE", "+1 Base Adv");
                subtitle = GetLocText("VEIL_OPT_ADV_SUB", "Boss Exclusive");
                delta = GetLocText("VEIL_OPT_GAIN_DELTA", $"+{veil.BaseAdvBonus} → +{veil.BaseAdvBonus + LilyVeilBase.BaseAdvPerPick}",
                    ("Before", $"+{veil.BaseAdvBonus}"), ("After", $"+{veil.BaseAdvBonus + LilyVeilBase.BaseAdvPerPick}"));
                desc = GetLocText("VEIL_OPT_ADV_DESC", "Permanently gain +1 base Advantage layer (grants extra d20 & +1d6 damage per net advantage).");
                emblemFile = "veil_adv.png";
                break;
        }

        Texture2D? emblem = TryLoadOptionalTexture(VeilUiArtDir + emblemFile);
        VeilOptionCard card = new(option, index + 1, accent, emblem, title, subtitle, delta, desc, width, veil.IsBlackVeil);
        card.Selected += () => HandleOptionSelected(card);
        return card;
    }

    private void UpdateResponsiveLayout()
    {
        if (!GodotObject.IsInstanceValid(this) || _panelContainer == null)
        {
            return;
        }

        Vector2 vpSize = GetViewportRect().Size;
        Vector2 rootSize = Size;
        if (rootSize.X < 100f || rootSize.Y < 100f)
        {
            rootSize = vpSize;
            if (rootSize.X >= 100f && rootSize.Y >= 100f)
            {
                SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            }
        }
        if (rootSize.X < 100f || rootSize.Y < 100f)
        {
            return;
        }

        if (_backdrop != null)
        {
            _backdrop.SetAnchorsPreset(LayoutPreset.TopLeft);
            _backdrop.OffsetLeft = 0f;
            _backdrop.OffsetTop = 0f;
            _backdrop.OffsetRight = rootSize.X;
            _backdrop.OffsetBottom = rootSize.Y;
            _backdrop.Position = Vector2.Zero;
            _backdrop.Size = rootSize;
            _backdrop.QueueRedraw();
        }

        // Keep panel completely below the TopBar + RelicInventory row (~18.5% of height, >=140px).
        float topSafe = Math.Max(140f, rootSize.Y * 0.185f);
        float bottomSafe = Math.Max(24f, rootSize.Y * 0.035f);
        float sideSafe = Math.Max(24f, rootSize.X * 0.03f);
        float availW = Math.Max(320f, rootSize.X - sideSafe * 2f);
        float availH = Math.Max(240f, rootSize.Y - topSafe - bottomSafe);

        float scale = Math.Min(1f, Math.Min(availW / _panelWidth, availH / _panelHeight));
        _panelContainer.SetAnchorsPreset(LayoutPreset.TopLeft);
        _panelContainer.OffsetLeft = 0f;
        _panelContainer.OffsetTop = 0f;
        _panelContainer.OffsetRight = _panelWidth;
        _panelContainer.OffsetBottom = _panelHeight;
        _panelContainer.Size = new Vector2(_panelWidth, _panelHeight);
        _panelContainer.PivotOffset = new Vector2(_panelWidth * 0.5f, _panelHeight * 0.5f);
        _panelContainer.Scale = new Vector2(scale, scale);

        // Center horizontally in full screen and vertically inside the safe band below the relic bar.
        float safeCenterY = topSafe + availH * 0.5f;
        _panelContainer.Position = new Vector2(
            (rootSize.X - _panelWidth) * 0.5f,
            safeCenterY - _panelHeight * 0.5f);

        if (_frameCanvas != null)
        {
            _frameCanvas.Position = Vector2.Zero;
            _frameCanvas.Size = new Vector2(_panelWidth, _panelHeight);
            _frameCanvas.QueueRedraw();
        }
    }

    private void HandleOptionSelected(VeilOptionCard chosen)
    {
        if (_isClosing || _isTransitioning || _veil == null || _player == null)
        {
            return;
        }
        _veil = LilyVeilBase.GetFor(_player);
        if (_veil == null || !_veil.CanApplyOption(_currentIsBossMode, chosen.Option))
        {
            RefreshView(animateCardsIn: false);
            return;
        }

        _isTransitioning = true;
        bool applied = _veil.TryApplyLocalChoice(_currentIsBossMode, chosen.Option);
        if (!applied)
        {
            _isTransitioning = false;
            return;
        }

        // Brief radiant selection burst before advancing to next queued pick or closing.
        _transitionTween?.Kill();
        _transitionTween = CreateTween().SetParallel(true);
        chosen.TriggerSelectedGlow();
        _transitionTween.TweenProperty(chosen, "scale", new Vector2(1.09f, 1.09f), 0.16f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        _transitionTween.TweenProperty(chosen, "modulate:a", 0.92f, 0.16f);

        foreach (VeilOptionCard other in _cards)
        {
            if (other != chosen)
            {
                _transitionTween.TweenProperty(other, "modulate:a", 0f, 0.15f);
                _transitionTween.TweenProperty(other, "scale", new Vector2(0.95f, 0.95f), 0.15f);
            }
        }

        _transitionTween.Chain().TweenCallback(Callable.From(() =>
        {
            _isTransitioning = false;
            _veil = LilyVeilBase.GetFor(_player);
            if (_veil != null && _veil.HasPendingChoice)
            {
                RefreshView(animateCardsIn: true);
            }
            else
            {
                CloseOverlay();
            }
        }));
    }

    private void OnLaterPressed()
    {
        CloseOverlay();
    }

    private void CloseOverlay()
    {
        if (_isClosing)
        {
            return;
        }
        _isClosing = true;
        _fadeTween?.Kill();
        _fadeTween = CreateTween();
        _fadeTween.TweenProperty(this, "modulate:a", 0f, 0.16f)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Cubic);
        _fadeTween.TweenCallback(Callable.From(() =>
        {
            NOverlayStack? stack = NOverlayStack.Instance;
            if (stack != null && GodotObject.IsInstanceValid(stack))
            {
                stack.Remove(this);
            }
            else
            {
                AfterOverlayClosed();
            }
        }));
    }

    private static Button BuildLaterButton()
    {
        Button btn = new()
        {
            CustomMinimumSize = new Vector2(138f, 34f),
            MouseDefaultCursorShape = CursorShape.PointingHand,
            FocusMode = FocusModeEnum.All
        };

        StyleBoxFlat normal = MakeButtonBox(new Color("221A2EE0"), new Color("C9A76988"));
        StyleBoxFlat hover = MakeButtonBox(new Color("322642F0"), new Color("E8C984D8"));
        StyleBoxFlat pressed = MakeButtonBox(new Color("191224F0"), new Color("F5DA99FF"));

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("focus", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeColorOverride("font_color", new Color("E7D6B6"));
        btn.AddThemeColorOverride("font_hover_color", new Color("FFF3D6"));
        btn.AddThemeColorOverride("font_pressed_color", new Color("F5DC9B"));
        btn.AddThemeFontSizeOverride("font_size", 14);
        ApplyLocaleFont(btn, bold: true);
        return btn;
    }

    private static StyleBoxFlat MakeButtonBox(Color bg, Color border) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthLeft = 1,
        BorderWidthRight = 1,
        BorderWidthTop = 1,
        BorderWidthBottom = 1,
        CornerRadiusTopLeft = 6,
        CornerRadiusTopRight = 6,
        CornerRadiusBottomLeft = 6,
        CornerRadiusBottomRight = 6,
        ContentMarginLeft = 14,
        ContentMarginRight = 14,
        ContentMarginTop = 5,
        ContentMarginBottom = 5
    };

    private static Label MakeStyledLabel(int fontSize, bool bold, Color color, int outlineSize)
    {
        Label label = new()
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        ApplyLocaleFont(label, bold);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.02f, 0.08f, 0.85f));
        label.AddThemeConstantOverride("outline_size", outlineSize);
        return label;
    }

    internal static void ApplyLocaleFont(Control control, bool bold)
    {
        Font? res = bold
            ? (ResourceLoader.Load<Font>(FallbackBoldFontPath) ?? ResourceLoader.Load<Font>(FallbackBoldFontRawPath))
            : (ResourceLoader.Load<Font>(FallbackRegularFontPath) ?? ResourceLoader.Load<Font>(FallbackBoldFontRawPath));
        if (res != null)
        {
            control.AddThemeFontOverride("font", res);
            control.ApplyLocaleFontSubstitution(bold ? FontType.Bold : FontType.Regular, "font");
        }
    }

    private static Texture2D? TryLoadOptionalTexture(string resPath)
    {
        try
        {
            if (ResourceLoader.Exists(resPath))
            {
                return ResourceLoader.Load<Texture2D>(resPath, null, ResourceLoader.CacheMode.Reuse);
            }
        }
        catch
        {
        }
        return null;
    }

    private static string GetLocText(string key, string fallback, params (string Name, object Value)[] args)
    {
        try
        {
            LocString loc = new("lily_ui", key);
            if (!loc.Exists())
            {
                return fallback;
            }
            foreach ((string name, object value) in args)
            {
                switch (value)
                {
                    case string s: loc.Add(name, s); break;
                    case int iv: loc.Add(name, iv); break;
                    case decimal dv: loc.Add(name, dv); break;
                    case bool bv: loc.Add(name, bv); break;
                    default: loc.Add(name, value?.ToString() ?? string.Empty); break;
                }
            }
            return loc.GetFormattedText();
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>
    /// 全屏黄昏光晕与微光星尘背景。
    /// </summary>
    private sealed partial class VeilBackdropCanvas : Control
    {
        private bool _isBlack;
        private bool _isBoss;
        private float _time;

        public VeilBackdropCanvas(bool isBlack)
        {
            _isBlack = isBlack;
        }

        public void SetTheme(bool isBlack, bool isBoss)
        {
            _isBlack = isBlack;
            _isBoss = isBoss;
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            Vector2 sz = Size;
            Vector2 center = sz * 0.5f;
            Color outer = _isBlack ? new Color(0.03f, 0.02f, 0.06f, 0.88f) : new Color(0.05f, 0.035f, 0.09f, 0.84f);
            DrawRect(new Rect2(Vector2.Zero, sz), outer);

            // Soft concentric gothic aura behind the panel (18 fine steps for silky gradient falloff)
            Color glowBase = _isBoss
                ? new Color(0.95f, 0.78f, 0.42f, 0.018f)
                : (_isBlack ? new Color(0.60f, 0.44f, 0.85f, 0.018f) : new Color(0.84f, 0.75f, 0.58f, 0.015f));
            for (int i = 0; i < 18; i++)
            {
                float t = i / 17f;
                float radius = Mathf.Lerp(220f, Math.Max(sz.X, sz.Y) * 0.56f, t) + Mathf.Sin(_time * 0.7f + i * 0.4f) * 5f;
                DrawCircle(center, radius, glowBase with { A = glowBase.A * (1f - t * 0.82f) });
            }

            // Delicate astronomical ring filigree
            Color ringColor = _isBoss ? new Color("E8C46D28") : (_isBlack ? new Color("B492EC22") : new Color("DFC18020"));
            DrawArc(center, Math.Min(sz.X, sz.Y) * 0.46f, 0f, Mathf.Tau, 96, ringColor, 1.2f, true);
            DrawArc(center, Math.Min(sz.X, sz.Y) * 0.50f, _time * 0.05f, _time * 0.05f + 1.8f, 48, ringColor, 1.0f, true);
            DrawArc(center, Math.Min(sz.X, sz.Y) * 0.50f, _time * 0.05f + Mathf.Pi, _time * 0.05f + Mathf.Pi + 1.8f, 48, ringColor, 1.0f, true);

            // Drifting twilight dust motes (deterministic trigonometric orbits)
            for (int i = 0; i < 20; i++)
            {
                float phase = i * 1.618f;
                float x = (Mathf.PosMod(i * 97f + Mathf.Sin(_time * 0.25f + phase) * 28f, sz.X));
                float y = (Mathf.PosMod(i * 59f - _time * (8f + (i % 4) * 2f), sz.Y));
                float alpha = 0.16f + 0.14f * Mathf.Sin(_time * 1.4f + phase);
                float r = 1.2f + (i % 3) * 0.65f;
                Color mote = _isBoss ? new Color(1f, 0.89f, 0.62f, alpha) : new Color(0.92f, 0.84f, 0.72f, alpha);
                DrawCircle(new Vector2(x, y), r, mote);
            }
        }
    }

    /// <summary>
    /// 主面板羊皮纸古金双边框与四角菱形花饰。
    /// </summary>
    private sealed partial class VeilFrameCanvas : Control
    {
        private bool _isBlack;
        private bool _isBoss;

        public VeilFrameCanvas(bool isBlack)
        {
            _isBlack = isBlack;
        }

        public void SetTheme(bool isBlack, bool isBoss)
        {
            _isBlack = isBlack;
            _isBoss = isBoss;
            QueueRedraw();
        }

        public override void _Draw()
        {
            Rect2 rect = new(Vector2.Zero, Size);
            Color bgTop = _isBlack ? new Color("150E20F4") : new Color("1B1426F2");
            Color bgBot = _isBlack ? new Color("0C0813F7") : new Color("110C1AF6");
            Color borderOuter = _isBoss
                ? new Color("F0CA73E6")
                : (_isBlack ? new Color("BFA0EBCC") : new Color("CFAF70D8"));
            Color borderInner = borderOuter with { A = 0.30f };

            // Outer soft shadow
            DrawRect(rect.Grow(10f), new Color(0f, 0f, 0f, 0.42f));

            // Panel vertical gradient simulated cleanly with thin horizontal bands
            const int bands = 24;
            for (int i = 0; i < bands; i++)
            {
                float t = i / (float)(bands - 1);
                float y0 = rect.Position.Y + rect.Size.Y * (i / (float)bands);
                float h = rect.Size.Y / bands + 1f;
                DrawRect(new Rect2(rect.Position.X, y0, rect.Size.X, h), bgTop.Lerp(bgBot, t));
            }

            // Subtle upper halo inside frame
            Color headerHalo = _isBoss ? new Color(0.95f, 0.78f, 0.40f, 0.09f) : new Color(0.84f, 0.73f, 0.56f, 0.06f);
            DrawCircle(new Vector2(rect.Size.X * 0.5f, 52f), 260f, headerHalo);

            // Double antique-gold frame
            DrawRect(rect, borderOuter, filled: false, width: 2f);
            DrawRect(rect.Grow(-8f), borderInner, filled: false, width: 1f);

            // Corner filigree diamonds
            Vector2[] corners =
            {
                rect.Position + new Vector2(8f, 8f),
                new Vector2(rect.End.X - 8f, rect.Position.Y + 8f),
                rect.End - new Vector2(8f, 8f),
                new Vector2(rect.Position.X + 8f, rect.End.Y - 8f)
            };
            foreach (Vector2 c in corners)
            {
                DrawDiamond(c, 5.5f, borderOuter);
            }

            // Top & bottom center keystone diamonds
            DrawDiamond(new Vector2(rect.Size.X * 0.5f, rect.Position.Y), 7.5f, borderOuter);
            DrawDiamond(new Vector2(rect.Size.X * 0.5f, rect.End.Y), 6.0f, borderOuter with { A = 0.75f });
        }

        private void DrawDiamond(Vector2 center, float radius, Color color)
        {
            Vector2[] pts =
            {
                center + new Vector2(0f, -radius),
                center + new Vector2(radius, 0f),
                center + new Vector2(0f, radius),
                center + new Vector2(-radius, 0f)
            };
            DrawColoredPolygon(pts, color);
        }
    }

    /// <summary>
    /// 单个强化选项卡片（自定义绘制边框/徽章/纹章/悬停光晕 + 顺滑缩放抬升）。
    /// </summary>
    private sealed partial class VeilOptionCard : Control
    {
        public event Action? Selected;

        public LilyVeilUpgradeOption Option { get; }

        private readonly int _hotkey;
        private readonly Color _accent;
        private readonly Texture2D? _emblemTexture;
        private readonly bool _isBlackVeil;

        private float _hoverAmount;
        private float _burstAmount;
        private bool _isHovered;
        private bool _isFocused;
        private Tween? _animTween;

        public VeilOptionCard(
            LilyVeilUpgradeOption option,
            int hotkey,
            Color accent,
            Texture2D? emblemTexture,
            string title,
            string subtitle,
            string delta,
            string description,
            float width,
            bool isBlackVeil)
        {
            Option = option;
            _hotkey = hotkey;
            _accent = accent;
            _emblemTexture = emblemTexture;
            _isBlackVeil = isBlackVeil;

            CustomMinimumSize = new Vector2(width, 306f);
            Size = CustomMinimumSize;
            PivotOffset = CustomMinimumSize * 0.5f;
            MouseFilter = MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.All;
            MouseDefaultCursorShape = CursorShape.PointingHand;

            BuildContents(title, subtitle, delta, description);

            MouseEntered += () => { _isHovered = true; UpdateHoverAnim(); };
            MouseExited += () => { _isHovered = false; UpdateHoverAnim(); };
            FocusEntered += () => { _isFocused = true; UpdateHoverAnim(); };
            FocusExited += () => { _isFocused = false; UpdateHoverAnim(); };
        }

        public void TriggerSelectedGlow()
        {
            _animTween?.Kill();
            _burstAmount = 1f;
            QueueRedraw();
        }

        private void BuildContents(string title, string subtitle, string delta, string description)
        {
            VBoxContainer stack = new()
            {
                MouseFilter = MouseFilterEnum.Ignore
            };
            stack.SetAnchorsPreset(LayoutPreset.FullRect);
            stack.OffsetLeft = 14f;
            stack.OffsetRight = -14f;
            stack.OffsetTop = 18f;
            stack.OffsetBottom = -16f;
            stack.AddThemeConstantOverride("separation", 6);
            AddChild(stack);

            // Emblem spacer (rendered crisply by _Draw at centered top area)
            Control emblemSpace = new()
            {
                CustomMinimumSize = new Vector2(0f, 76f),
                MouseFilter = MouseFilterEnum.Ignore
            };
            if (_emblemTexture != null)
            {
                TextureRect texRect = new()
                {
                    Texture = _emblemTexture,
                    CustomMinimumSize = new Vector2(58f, 58f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                texRect.SetAnchorsPreset(LayoutPreset.Center);
                texRect.OffsetLeft = -29f;
                texRect.OffsetRight = 29f;
                texRect.OffsetTop = -28f;
                texRect.OffsetBottom = 30f;
                emblemSpace.AddChild(texRect);
            }
            stack.AddChild(emblemSpace);

            Label titleLbl = MakeStyledLabel(20, bold: true, new Color("FBF3E2"), outlineSize: 4);
            titleLbl.Text = title;
            titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
            titleLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            stack.AddChild(titleLbl);

            Label subLbl = MakeStyledLabel(12, bold: true, _accent, outlineSize: 2);
            subLbl.Text = subtitle;
            subLbl.HorizontalAlignment = HorizontalAlignment.Center;
            subLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            stack.AddChild(subLbl);

            // Live Before -> After stat pill
            CenterContainer deltaCenter = new() { MouseFilter = MouseFilterEnum.Ignore };
            PanelContainer deltaPill = new() { MouseFilter = MouseFilterEnum.Ignore };
            StyleBoxFlat pillBox = new()
            {
                BgColor = new Color(_accent.R * 0.16f, _accent.G * 0.16f, _accent.B * 0.20f, 0.85f),
                BorderColor = _accent with { A = 0.62f },
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                ContentMarginLeft = 12,
                ContentMarginRight = 12,
                ContentMarginTop = 2,
                ContentMarginBottom = 2
            };
            deltaPill.AddThemeStyleboxOverride("panel", pillBox);
            Label deltaLbl = MakeStyledLabel(13, bold: true, new Color("F9E9C4"), outlineSize: 2);
            deltaLbl.Text = delta;
            deltaLbl.HorizontalAlignment = HorizontalAlignment.Center;
            deltaPill.AddChild(deltaLbl);
            deltaCenter.AddChild(deltaPill);
            stack.AddChild(deltaCenter);

            Control gap = new() { CustomMinimumSize = new Vector2(0f, 4f), MouseFilter = MouseFilterEnum.Ignore };
            stack.AddChild(gap);

            Label descLbl = MakeStyledLabel(12, bold: false, new Color("CFC4B8"), outlineSize: 2);
            descLbl.Text = description;
            descLbl.HorizontalAlignment = HorizontalAlignment.Center;
            descLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            descLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
            stack.AddChild(descLbl);

            // Hotkey badge at top-left
            Label hotkeyLbl = MakeStyledLabel(11, bold: true, new Color("E8CFA0"), outlineSize: 2);
            hotkeyLbl.Text = _hotkey.ToString();
            hotkeyLbl.HorizontalAlignment = HorizontalAlignment.Center;
            hotkeyLbl.VerticalAlignment = VerticalAlignment.Center;
            hotkeyLbl.Position = new Vector2(10f, 10f);
            hotkeyLbl.Size = new Vector2(20f, 20f);
            AddChild(hotkeyLbl);
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                AcceptEvent();
                Selected?.Invoke();
            }
            else if (@event is InputEventKey { Pressed: true, Echo: false } key &&
                     key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
            {
                AcceptEvent();
                Selected?.Invoke();
            }
        }

        private void UpdateHoverAnim()
        {
            bool active = _isHovered || _isFocused;
            _animTween?.Kill();
            _animTween = CreateTween().SetParallel(true);
            _animTween.TweenProperty(this, "scale", active ? new Vector2(1.045f, 1.045f) : Vector2.One, 0.14f)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Cubic);
            _animTween.TweenMethod(Callable.From<float>(v =>
            {
                _hoverAmount = v;
                QueueRedraw();
            }), _hoverAmount, active ? 1f : 0f, 0.14f);
        }

        public override void _Draw()
        {
            Rect2 rect = new(Vector2.Zero, Size);
            float active = Mathf.Clamp(_hoverAmount + _burstAmount, 0f, 1.4f);

            // Outer hover / selection bloom
            if (active > 0.01f)
            {
                DrawRect(rect.Grow(6f + active * 3f), _accent with { A = 0.16f * active });
                DrawRect(rect.Grow(3f), _accent with { A = 0.25f * active });
            }

            // Card vertical velvet gradient
            Color topBg = _isBlackVeil ? new Color("221830") : new Color("261D33");
            Color botBg = _isBlackVeil ? new Color("130E1D") : new Color("161020");
            if (active > 0.01f)
            {
                topBg = topBg.Lerp(new Color("322645"), Mathf.Min(1f, active * 0.65f));
            }
            const int bands = 14;
            for (int i = 0; i < bands; i++)
            {
                float t = i / (float)(bands - 1);
                float y0 = rect.Size.Y * (i / (float)bands);
                float h = rect.Size.Y / bands + 1f;
                DrawRect(new Rect2(0f, y0, rect.Size.X, h), topBg.Lerp(botBg, t));
            }

            // Top signature accent ribbon
            DrawRect(new Rect2(2f, 2f, rect.Size.X - 4f, 4f), _accent with { A = 0.78f + active * 0.22f });

            // Double hairline card frame
            Color border = new Color("C9A76966").Lerp(_accent with { A = 0.96f }, Mathf.Clamp(active, 0f, 1f));
            DrawRect(rect, border, filled: false, width: 1.5f + active * 0.6f);
            DrawRect(rect.Grow(-5f), border with { A = border.A * 0.34f }, filled: false, width: 1f);

            // Hotkey badge circle
            DrawCircle(new Vector2(20f, 20f), 10f, new Color("150E20CC"));
            DrawArc(new Vector2(20f, 20f), 10f, 0f, Mathf.Tau, 24, _accent with { A = 0.55f }, 1.1f, true);

            // Centered emblem medallion
            Vector2 emblemCenter = new(rect.Size.X * 0.5f, 56f);
            DrawCircle(emblemCenter, 36f, _accent with { A = 0.08f + active * 0.09f });
            DrawCircle(emblemCenter, 29f, new Color("140F1EE6"));
            DrawArc(emblemCenter, 31f, 0f, Mathf.Tau, 48, _accent with { A = 0.52f + active * 0.36f }, 1.4f, true);
            DrawArc(emblemCenter, 25f, 0f, Mathf.Tau, 48, new Color("DFC18040"), 1.0f, true);

            // Bespoke vector gothic sigil fallback if PNG emblem isn't present
            if (_emblemTexture == null)
            {
                DrawVectorEmblem(emblemCenter, 16f, _accent with { A = 0.95f });
            }
        }

        private void DrawVectorEmblem(Vector2 c, float r, Color col)
        {
            switch (Option)
            {
                case LilyVeilUpgradeOption.Ac:
                {
                    // Heraldic shield with center veil line
                    Vector2[] pts =
                    {
                        c + new Vector2(0f, -r * 1.05f),
                        c + new Vector2(r * 0.85f, -r * 0.62f),
                        c + new Vector2(r * 0.72f, r * 0.32f),
                        c + new Vector2(0f, r * 1.08f),
                        c + new Vector2(-r * 0.72f, r * 0.32f),
                        c + new Vector2(-r * 0.85f, -r * 0.62f)
                    };
                    DrawColoredPolygon(pts, col with { A = 0.22f });
                    DrawPolyline(pts.Append(pts[0]).ToArray(), col, 2.0f, true);
                    DrawLine(c + new Vector2(0f, -r * 0.85f), c + new Vector2(0f, r * 0.88f), col with { A = 0.7f }, 1.4f, true);
                    break;
                }
                case LilyVeilUpgradeOption.SkillDc:
                {
                    // Arcane diamond sigil inside halo
                    Vector2[] outer =
                    {
                        c + new Vector2(0f, -r * 1.05f),
                        c + new Vector2(r * 0.85f, 0f),
                        c + new Vector2(0f, r * 1.05f),
                        c + new Vector2(-r * 0.85f, 0f)
                    };
                    DrawColoredPolygon(outer, col with { A = 0.22f });
                    DrawPolyline(outer.Append(outer[0]).ToArray(), col, 2.0f, true);
                    DrawCircle(c, r * 0.32f, col);
                    DrawArc(c, r * 0.62f, 0f, Mathf.Tau, 24, col with { A = 0.65f }, 1.2f, true);
                    break;
                }
                case LilyVeilUpgradeOption.Attack:
                {
                    // Upward gilded lance / arrow point
                    Vector2[] blade =
                    {
                        c + new Vector2(0f, -r * 1.15f),
                        c + new Vector2(r * 0.36f, r * 0.25f),
                        c + new Vector2(0f, r * 0.05f),
                        c + new Vector2(-r * 0.36f, r * 0.25f)
                    };
                    DrawColoredPolygon(blade, col with { A = 0.85f });
                    DrawLine(c + new Vector2(0f, r * 0.05f), c + new Vector2(0f, r * 0.98f), col, 2.4f, true);
                    DrawLine(c + new Vector2(-r * 0.62f, r * 0.42f), c + new Vector2(r * 0.62f, r * 0.42f), col, 2.0f, true);
                    break;
                }
                case LilyVeilUpgradeOption.CritThreshold:
                {
                    // Four-pointed fractured starburst / crimson crit spark
                    Vector2[] star = new Vector2[8];
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * Mathf.Pi / 4f - Mathf.Pi * 0.5f;
                        float rad = (i % 2 == 0) ? r * 1.12f : r * 0.36f;
                        star[i] = c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rad;
                    }
                    DrawColoredPolygon(star, col with { A = 0.82f });
                    DrawCircle(c, r * 0.22f, new Color("FFF2F5"));
                    break;
                }
                case LilyVeilUpgradeOption.BaseAdv:
                default:
                {
                    // Radiant twin-wing crown
                    Vector2[] crown =
                    {
                        c + new Vector2(-r * 0.95f, r * 0.45f),
                        c + new Vector2(-r * 0.72f, -r * 0.42f),
                        c + new Vector2(-r * 0.26f, r * 0.05f),
                        c + new Vector2(0f, -r * 0.95f),
                        c + new Vector2(r * 0.26f, r * 0.05f),
                        c + new Vector2(r * 0.72f, -r * 0.42f),
                        c + new Vector2(r * 0.95f, r * 0.45f)
                    };
                    DrawColoredPolygon(crown, col with { A = 0.28f });
                    DrawPolyline(crown.Append(crown[0]).ToArray(), col, 2.0f, true);
                    DrawLine(c + new Vector2(-r * 0.88f, r * 0.72f), c + new Vector2(r * 0.88f, r * 0.72f), col, 2.0f, true);
                    break;
                }
            }
        }
    }
}
