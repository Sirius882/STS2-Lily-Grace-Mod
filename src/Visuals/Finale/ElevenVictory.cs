using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace Lily.Visuals;

internal sealed partial class ElevenStage
{
    internal void ShowSummary(NCommonBanner banner)
    {
        if (_summary) return;
        _summary=true;
        ResumeEpochs();
        SetMeta("summary",true);

        // The first page played the game's entrance with this banner hidden.
        // Keep its parchment, label, sizing and localized victory wording.
        string victory=new LocString("game_over_screen","BANNER.trueWin").GetRawText();
        string punctuation=LocManager.Instance.Language is "zhs" or "zht" or "jpn" ? "！" : "!";
        banner.label.SetTextAutoSize(victory.TrimEnd('!','！')+punctuation);

        // Give AnimateRunSummary its half-second to move the hidden banner
        // up 32 px. NCommonBanner.AnimateIn would target the first page's
        // cached coordinates. Use its exact entrance at the new resting y.
        var sequence=banner.CreateTween();
        sequence.TweenInterval(.5);
        sequence.TweenCallback(Callable.From(() =>
        {
            var landing=banner.Position;
            banner.Modulate=new Color(1,1,1,0);
            banner.Position=landing+new Vector2(0,50);
            banner.Show();
            var entrance=banner.CreateTween().SetParallel();
            entrance.TweenProperty(banner,"modulate:a",1f,.4)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            entrance.TweenProperty(banner,"position:y",landing.Y,.4)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        }));
    }
}
