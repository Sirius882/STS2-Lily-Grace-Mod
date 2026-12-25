using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 46. Then Close Your Eyes（那就闭上眼睛）：先古技能（古老牙齿取代 Sleepy Perfume），1 费；
/// 专注。直接使目标陷入昏沉（眩晕且优势层数 -1）；
/// 接下来 3 回合内仅在目标回合开始时进行 DC 17（升级后 DC 19）豁免，成功或到期时解除，受击不触发豁免。
/// </summary>
public sealed class LilyThenCloseYourEyes : LilyCardModel
{
    public LilyThenCloseYourEyes()
        : base(1, CardType.Skill, CardRarity.Ancient, TargetType.AnyEnemy)
    {
    }

    // 莉莉专属先古立绘采用原版事件卡面 606x852 的竖版比例，以完整契合 NCard._ancientPortrait。
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyThenCloseYourEyes.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("OngoingDc", 17),
            new IntVar("Duration", 3)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyDazeHelpers.BuildDazeHoverTips();

    protected override void OnUpgrade()
    {
        DynamicVars["OngoingDc"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        int ongoingBaseDc = IsUpgraded ? 19 : 17;
        const int duration = 3;
        int dcModifier = LilyStatService.GetDcModifier(Owner.Creature);

        LilyDazeFocusEffect focusEffect = new(
            cardPlay.Target,
            "MAY_MY_REVERIE_NEVER_END",
            () => ModelDb.Card<LilyThenCloseYourEyes>().Title);
        await LilyDazeHelpers.ApplyFocusedDazeAsync(
            choiceContext,
            this,
            Owner,
            cardPlay.Target,
            ongoingBaseDc + dcModifier,
            duration,
            focusEffect,
            wakeOnAttack: false);
    }
}
