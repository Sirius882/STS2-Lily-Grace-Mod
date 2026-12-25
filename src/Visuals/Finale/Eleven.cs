using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using Lily.Relics;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Helpers;
using System.Runtime.CompilerServices;
using static Godot.Mathf;

namespace Lily.Visuals;

/// <summary>The show is local to the winning player. Never consume run RNG or
/// advance the score, the clock or the event more than once.</summary>
internal sealed class ReturnTicket
{
    internal readonly int Quote = Random.Shared.Next(6);
    internal readonly Dictionary<string,string> Words = new();
    internal bool Admitted;
    internal Vector2 Feet=new(480,740);
    internal float Height=292;
    internal bool FacingLeft;
    internal ElevenStage? Stage;
    internal string ImpactText => this["NOTE"].Replace("{Count}",
        LocManager.Instance.Language=="zhs" ? ConflictPopulation.Chinese : ConflictPopulation.English, StringComparison.Ordinal);
    internal string this[string key] => Words.TryGetValue(key,out var text) ? text :
        Words[key]=new LocString("lily_ui","ELEVEN_"+key).GetRawText();
    internal string Line => this["Q"+Quote];
    internal string Poet => this["A"+Quote];
    private static readonly ConditionalWeakTable<Player,ReturnTicket> Stubs=new();
    internal static ReturnTicket Of(Player owner) => Stubs.GetValue(owner,static _=>new ReturnTicket());
}

internal static class Eleven
{
    // Supply the four lines before the game creates its first option.
    // It owns the bubbles, wait, turn taking and multiplayer choice syncing.
    [HarmonyPatch(typeof(TheArchitect),"LoadDialogue")]
    private static class Conversation
    {
        private static void Postfix(TheArchitect __instance,ref AncientDialogue? ____dialogue)
        {
            if (__instance.Owner?.Character is not Core.Lily || !WatchForwardRelic.HasWarrant(__instance.Owner)) return;
            var lines=new AncientDialogue("","","","")
            {
                StartAttackers=ArchitectAttackers.None,
                EndAttackers=ArchitectAttackers.None
            };
            for(int i=0;i<lines.Lines.Count;i++)
            {
                var line=lines.Lines[i];
                line.Speaker=(i&1)==0 ? AncientDialogueSpeaker.Ancient : AncientDialogueSpeaker.Character;
                line.LineText=new LocString("lily_ui","ELEVEN_TALK"+i);
                line.NextButtonText=new LocString("ancients","THE_ARCHITECT.CONTINUE");
            }
            ____dialogue=lines;
        }
    }
    [HarmonyPatch(typeof(TheArchitect),"ShowSpeechBubble")]
    private static class ConversationPosition
    {
        private static void Postfix(TheArchitect __instance,AncientDialogueLine line,NSpeechBubbleVfx? ____speechBubble,int ____currentLineIndex)
        {
            if (__instance.Owner?.Character is not Core.Lily || !WatchForwardRelic.HasWarrant(__instance.Owner) ||
                ____speechBubble==null) return;
            if (line.Speaker==AncientDialogueSpeaker.Character)
                ____speechBubble.Position+=new Vector2(129,-97);
            // Keep both clauses of the longer lines together without distorting
            // the type. The stock fly-in only animates the backing sprite.
            if (____currentLineIndex is 1 or 2 || ____currentLineIndex==3 && LocManager.Instance.Language=="eng")
            {
                var contents=____speechBubble.GetNode<Node2D>("%Contents");
                var label=____speechBubble.GetNode<RichTextLabel>("%Text");
                float width=LocManager.Instance.Language=="zhs"?1.31f:1.51f;
                contents.Scale=new Vector2(width,1);
                label.Scale=new Vector2(1/width,1);
                label.Size=new Vector2(280*width,label.Size.Y);
            }
            // Play on the room, not the bubble. A new line may begin
            // while the last syllable of the previous note is decaying.
            if (NCombatRoom.Instance is { } room)
                LilySounds.Play(room,"talk"+____currentLineIndex,-5.7f);
        }
    }

    private static readonly ConditionalWeakTable<TheArchitect,Lazy<Task>> Screenings=new();
    internal static Task Finish(TheArchitect model,Action proceed) =>
        Screenings.GetValue(model, x=>new Lazy<Task>(()=>EndAsync(x,proceed))).Value;

    private static async Task EndAsync(TheArchitect model,Action proceed)
    {
        if (model.Owner==null || !LocalContext.IsMe(model.Owner)) { proceed(); return; }
        var ticket=ReturnTicket.Of(model.Owner);
        ticket.Admitted=true;
        CanvasLayer? cover=null;
        ElevenStage? show=null;
        var manager=RunManager.Instance;
        var run=NRun.Instance;
        try
        {
            if (!NonInteractiveMode.IsActive && run is { } parent && parent.IsInsideTree())
            {
                try
                {
                    cover=new CanvasLayer { Name="LilyEleven", Layer=91 };
                    parent.AddChild(cover);
                    var catcher=new Control { Name="LilyScreen", MouseFilter=Control.MouseFilterEnum.Stop };
                    cover.AddChild(catcher);
                    catcher.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                    show=new ElevenStage {Name="ElevenStage"};
                    catcher.AddChild(show);
                    if (AccessTools.Field(typeof(TheArchitect),"_speechBubble")?.GetValue(model) is NSpeechBubbleVfx bubble &&
                        GodotObject.IsInstanceValid(bubble))
                    {
                        bubble.Hide();
                        _ = TaskHelper.RunSafely(bubble.AnimOut());
                    }
                    ticket.Stage=show;
                    show.Begin(ticket);
                    await show.Completed;
                }
                catch (Exception ex)
                {
                    GD.PushWarning("[Lily] Finale unavailable. Continuing to the victory screen. "+ex);
                }
            }
            // An abandoned room must not end the next run. Leave accounting,
            // achievement unlocks and the run save to the game's WinRun.
            if (run!=null && (!GodotObject.IsInstanceValid(run) || !run.IsInsideTree() || NRun.Instance!=run ||
                manager.HasRunEnded)) return;
            await manager.WinRun();
            proceed();

        }
        finally
        {
            ticket.Stage=null;
            if (GodotObject.IsInstanceValid(cover)) cover!.QueueFree();
        }
    }

    [HarmonyPatch(typeof(NGameOverScreen),"InitializeBannerAndQuote")]
    private static class Victory
    {
        static void Postfix(NGameOverScreen __instance, Player ____localPlayer, RunHistory ____history)
        {
            if (!____history.Win || ____localPlayer.Character is not Core.Lily ||
                !WatchForwardRelic.HasWarrant(____localPlayer)) return;
            var pass=ReturnTicket.Of(____localPlayer);
            if (!pass.Admitted) return;
            ElevenStage? stage=null;
            try
            {
                var node=__instance.GetNode<Control>("%ScreenshakeContainer");
                var creatures=__instance.GetNode<Control>("%CreatureContainer");
                var mask=__instance.GetNode<ColorRect>("%SummaryBackstop");
                var banner=__instance.GetNode<NCommonBanner>("%Banner");
                var damage=__instance.GetNode<RichTextLabel>("%VictoryDamageLabel");
                // Keep the localized, conditional ascension unlock announcement.
                var source=damage.GetParsedText();
                int pos=source.LastIndexOf("\n\n",StringComparison.Ordinal);
                // Carry the living actor and every moving petal across the
                // overlay boundary. Never crossfade two different skeletons.
                if (pass.Stage is { } existing && GodotObject.IsInstanceValid(existing) && existing.CanCarry)
                {
                    stage=existing;
                    float musicTime=stage.Bookmark();
                    stage.Reparent(node,false);
                    stage.RestorePhrase(musicTime);
                    stage.Name="LilyHomecoming";
                    stage.ContinueToLetter(pos<0?"":source[(pos+2)..].Trim());
                }
                else
                {
                    stage=new ElevenStage {Name="LilyHomecoming"};
                    node.AddChild(stage);
                    stage.OpenLetter(pass,pos<0?"":source[(pos+2)..].Trim());
                }
                node.MoveChild(stage,creatures.GetIndex()+1);
                damage.Text=pass.ImpactText+"\n"+pass["LETTER"]+"\n\n"+pass.Line+"\n"+pass.Poet;
                creatures.Hide();
                banner.Hide();
                damage.Hide();
                mask.Color=new Color("071b3cde");
                stage.FrameLetter();
            }
            catch (Exception ex)
            {
                GD.PushWarning("[Lily] Letter fallback. "+ex);
                if (GodotObject.IsInstanceValid(stage)) stage!.QueueFree();
            }
        }
    }

    [HarmonyPatch(typeof(NGameOverScreen),"OpenSummaryScreen")]
    private static class CloseLetter
    {
        static void Postfix(NGameOverScreen __instance) =>
            __instance.GetNode<Control>("%ScreenshakeContainer")
                .GetNodeOrNull<ElevenStage>("LilyHomecoming")?.ShowSummary(__instance.GetNode<NCommonBanner>("%Banner"));
    }
}

internal sealed partial class ElevenStage : Node2D
{
    private const float Duration=15.8f, Impact=6.2f;
    private readonly TaskCompletionSource _done=new();
    internal Task Completed => _done.Task;
    private ReturnTicket _pass=null!;
    private LilyAnimatedBody _actor=null!;
    private MegaSprite? _skeleton;
    private ElevenPlane _back=null!, _fore=null!;
    private float _letterAge,_drift;
    private float _nextBird=5.134f;
    private int _birdIndex;
    private AudioStreamPlayer? _meadow;
    internal float Bookmark() => IsInstanceValid(_score) && _score!.Playing ? _score.GetPlaybackPosition() : -1f;
    internal void RestorePhrase(float position)
    {
        if (position>=0 && IsInstanceValid(_score) && !_score!.Playing) _score.Play(position);
    }
    internal bool CanCarry => _ready && IsInsideTree();
    private AudioStreamPlayer? _score;
    private bool _letter, _summary, _ready, _skipped, _struck;
    private float _time, _elapsed, _fade=1;
    private string _bonus="";
    private Vector2 _muzzle, _target;
    private Vector2 _rest;
    private Rect2 _skipArea=new(1642,38,201,63);
    private float _inputLight;
    private readonly List<CanvasItem> _muted=new();
    private readonly List<(NGainEpochVfx popup,ProcessModeEnum mode,Control content)> _toasts=new();
    private NGame? _watch;
    private void HoldEpoch(Node child)
    {
        // The popup is a node-bound tween. Hold only the presentation,
        // never the unlock itself or the parent game clock.
        if (child is not NGainEpochVfx popup || _summary ||
            popup.GetNodeOrNull<Control>("%EpochContainer") is not { Visible:true } content) return;
        _toasts.Add((popup,popup.ProcessMode,content));
        popup.ProcessMode=ProcessModeEnum.Disabled;
        content.Hide();
    }
    private void ResumeEpochs()
    {
        if (IsInstanceValid(_watch)) _watch!.ChildEnteredTree-=HoldEpoch;
        _watch=null;
        foreach(var (popup,mode,content) in _toasts)
            if (IsInstanceValid(popup) && IsInstanceValid(content))
            {
                popup.ProcessMode=mode;
                content.Show();
            }
        _toasts.Clear();
    }
    internal void FrameLetter()
    {
        if (NRun.Instance?.GlobalUi is not { } ui) return;
        // The ordinary end screen leaves the combat inventory and 0 HP
        // behind the banner. Only mask it while the illustrated letter is up.
        foreach (CanvasItem item in new CanvasItem[]{ui.TopBar,ui.RelicInventory,ui.MultiplayerPlayerContainer,ui.DebugInfo})
            if (IsInstanceValid(item) && item.Visible) { _muted.Add(item); item.Hide(); }
        if (_watch==null && NGame.Instance is { } game)
        {
            _watch=game;
            game.ChildEnteredTree+=HoldEpoch;
            foreach(var child in game.GetChildren()) HoldEpoch(child);
        }
    }
    private void RestoreUi()
    {
        foreach(var item in _muted) if(IsInstanceValid(item)) item.Show();
        _muted.Clear();
    }
    private void Open(ReturnTicket pass,bool letter)
    {
        _pass=pass;
        _letter=letter;
        ProcessPriority=102;
        TextureFilter=TextureFilterEnum.LinearWithMipmaps;
        LoadPaint();
        _back=new ElevenPlane {Name="Horizon",Stage=this};
        AddChild(_back);
        double phase=0;
        if (!letter)
        {
            PlaceCanvas();
            var room=NCombatRoom.Instance ?? throw new InvalidOperationException("No Architect room.");
            var hero=room.CreatureNodes.First(n=>LocalContext.IsMe(n.Entity));
            var source=hero.Visuals.FindChild("LilyCombatBody",true,false) as LilyAnimatedBody
                ?? throw new InvalidOperationException("Missing room body.");
            var pose=GetGlobalTransformWithCanvas().AffineInverse()*source.GetGlobalTransformWithCanvas();
            pass.Feet=pose.Origin;
            pass.Height=source.LayoutHeight*pose.Y.Length();
            pass.FacingLeft=source.FacingLeft;
            phase=source.PerformanceSeconds;
            PrepareArchitect();
            // Preserve the room's actual pose and idle phase. Only the local
            // actor switches to the cinematic layer until ignition.
            _muted.Add(source);
            source.Hide();
            FrameLetter();
        }
        _actor=new LilyAnimatedBody { Name="LilyAtTheStation",LayoutHeight=pass.Height,
            FacingLeft=pass.FacingLeft,InitialClockSeconds=phase };
        AddChild(_actor);
        if (!_actor.UsesOpenBone) throw new InvalidOperationException("Missing Lily rig.");
        _skeleton=new MegaSprite(_actor.GetNode<Node2D>("LilySpineSprite"));
        _fore=new ElevenPlane { Name="Petals", Stage=this, Foreground=true };
        AddChild(_fore);
        SetProcessInput(!letter);
        _ready=true;
        Layout();
    }

    internal void Begin(ReturnTicket pass)
    {
        Open(pass,false);
        if (!_actor.PlayAction("eleven")) throw new InvalidOperationException("Missing performance eleven.");
        _score=LilySounds.Play(this,"eleven",-.35f);
        if (_score!=null) NRunMusicController.Instance?.StopMusic();

    }
    internal void OpenLetter(ReturnTicket pass,string bonus)
    {
        _bonus=bonus;
        Open(pass,true);
        _drift=Duration;
        ContinueToLetter(bonus);
    }
    internal void ContinueToLetter(string bonus)
    {
        _letter=true;
        _actor.Pray();
        _bonus=bonus;
        _time=Duration;
        _letterAge=0;
        SetProcessInput(false);
        Layout();
        var pass=_pass;
        SetMeta("message",pass.ImpactText+"\n"+pass["LETTER"]);
        SetMeta("poem",pass.Quote);
        SetMeta("verse",pass.Line);
        SetMeta("title",pass["HOME"]);
    }
    private void PlaceCanvas()
    {
        var size=GetViewportRect().Size;
        if (GetParent() is Control control && control.Size.X>1) size=control.Size;
        float fit=Min(size.X/1920,size.Y/1080);
        if(fit<=.01f)return;
        Scale=Vector2.One*fit;
        Position=(size-Scale*V(1920,1080))*.5f;
    }
    private void Layout()
    {
        PlaceCanvas();
        _rest=_pass.Feet;
        _actor.Position=_rest;
        _muzzle=_rest+V(197,-523)*(_pass.Height/638f);
        _target=_enemyFoot+V(-24,-340)*_figureRatio;
        if (!_letter && _time is >2.415f and <7.684f && _skeleton?.GetGlobalBoneTransform("hand_muzzle") is { } tip)
            _muzzle=ToLocal(tip.Origin);
        Destruction();
        _back.QueueRedraw(); _fore.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_ready) return;
        try
        {
            _elapsed+=(float)delta;
            _drift+=(float)delta;
            if (_letter)
            {
                _letterAge+=(float)delta;
                if (!_summary && _letterAge>=_nextBird)
                {
                    int variant=(_pass.Quote+_birdIndex)%3;
                    _meadow=LilySounds.Play(this,"meadow"+variant,-5.8f);
                    _nextBird+=9.1f+H(++_birdIndex+429)*4.7f;
                }
                if (_summary && IsInstanceValid(_meadow))
                    _meadow!.VolumeDb-=117*(float)delta;
            }
            else if (!_done.Task.IsCompleted)
            {
                _time=_actor.ActiveClip=="eleven" ? (float)_actor.PerformanceSeconds : Duration;
                if (!_struck && _time+.00005f>=Impact)
                {
                    _struck=true;
                    if (IsInstanceValid(_death)) _death!.Show();
                    SetMeta("impact",_time);
                }
                if (_time>=Duration-.012f)
                {
                    _actor.Pray();
                    End(false);
                }
                else if (_elapsed>Duration+6f) End(true);
            }
            if (_summary) _fade=MoveToward(_fade,0,(float)delta*3.1f);
            if (!_letter) _inputLight=MoveToward(_inputLight,0,(float)delta*.65f);
            Layout();
            if (_summary && _fade==0)
            {
                if(IsInstanceValid(_meadow)) _meadow!.QueueFree();
                SetProcess(false);
            }
        }
        catch (Exception e)
        {
            GD.PushWarning("[Lily] Finale playback interrupted. "+e);
            _ready=false;
            End(true);
        }
    }
    public override void _Input(InputEvent input)
    {
        if (!_ready || _letter || _done.Task.IsCompleted) return;
        bool skip=input is InputEventKey { Pressed:true, Echo:false, Keycode:Key.Escape or Key.Space } ||
            input is InputEventJoypadButton { Pressed:true,ButtonIndex:JoyButton.Start } ||
            input is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Left } mb &&
                _skipArea.HasPoint(GetGlobalTransformWithCanvas().AffineInverse()*mb.Position);
        if (input is InputEventMouseMotion) _inputLight=1;
        if (input is InputEventKey or InputEventJoypadButton or InputEventMouseButton) GetViewport().SetInputAsHandled();
        if (skip && _elapsed>.45f) End(true);
    }
    private void End(bool skip)
    {
        if (_done.Task.IsCompleted) return;
        _skipped=skip;
        if (skip)
        {
            if(IsInstanceValid(_score)) _score!.Stop();
            if (_ready && IsInstanceValid(_actor))
            {
                _actor.Pray();
                _struck=true;
                _time=_drift=Duration;
                if (IsInstanceValid(_death)) _death!.Hide();
                Layout();
            }
        }
        _done.TrySetResult();
    }

    public override void _ExitTree()
    {
        ResumeEpochs();
        RestoreUi();
        _done.TrySetResult();
    }

}

internal sealed partial class ElevenPlane : Node2D
{
    internal ElevenStage Stage=null!;
    internal bool Foreground;
    public override void _Draw() => Stage.Paint(this,Foreground);
}
