using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Settings;
using FileAccess = Godot.FileAccess;

namespace Lily.Visuals;

/// <summary>Loads the OpenBone rig exported to the game's built-in Spine runtime.</summary>
internal sealed class LilySpineRig
{
    internal const string Idle = "idle_loop";
    internal const string LowHealth = "low_health_loop";
    internal const string Rest = "rest_loop";
    internal const string Merchant = "relaxed_loop";
    internal const string Attack = "attack";
    internal const string Cast = "cast";
    internal const string Hurt = "hurt";
    internal const string Death = "die";
    internal const string Revive = "revive";
    internal const string GunshotPath = "res://lily/audio/lily_gunshot.ogg";
    // Keep CreatureCmd's hit wait aligned with the rig's lily_fire event.
    internal const float GunshotTime = 0.50f;

    internal static float GetPlaybackSpeed(FastModeType mode) => mode switch
    {
        FastModeType.Fast => 2f,
        FastModeType.Instant => 10f,
        _ => 1f,
    };

    private const string AtlasPath = "res://lily/animations/lily/lily.atlas";
    private const string SkeletonPath = "res://lily/animations/lily/lily.skel";
    private const string FallbackSkeletonPath = "res://lily/animations/lily/lily.spine-json";
    private const float ReferenceHeight = 655f;
    private static Resource? _data;
    private static bool _attemptedLoad;

    private readonly MegaAnimationState _state;
    private readonly MegaSkeleton _skeleton;
    private readonly MegaSkeletonDataResource _skeletonData;
    private float _easeSeconds;

    private LilySpineRig(Node2D node, MegaAnimationState state, MegaSkeleton skeleton)
    {
        Node = node;
        _state = state;
        _skeleton = skeleton;
        _skeletonData = skeleton.GetData();
    }

    internal Node2D Node { get; }

    internal static LilySpineRig? Attach(Node2D parent)
    {
        Node2D? node = null;
        try
        {
            if (!_attemptedLoad)
            {
                _attemptedLoad = true;
                _data = LoadData();
            }

            if (_data == null)
                return null;

            node = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
            node.Name = "LilySpineSprite";
            node.Visible = false;
            node.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
            node.Set("skeleton_data_res", _data);
            parent.AddChild(node);

            var sprite = new MegaSprite(node);
            var state = sprite.TryGetAnimationState();
            var skeleton = sprite.GetSkeleton();
            if (state != null && skeleton != null)
            {
                var rig = new LilySpineRig(node, state, skeleton);
                if (rig.HasAnimation(Idle))
                {
                    rig.BindGunshot(sprite);
                    return rig;
                }
            }

            GD.PushWarning("[Lily] The OpenBone rig has no playable idle_loop.");
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Lily] Could not load the OpenBone rig: {ex.Message}");
        }

        node?.QueueFree();
        return null;
    }

    private static Resource? LoadData()
    {
        if (!FileAccess.FileExists(AtlasPath))
            return null;

        string? skeletonPath = FileAccess.FileExists(SkeletonPath)
            ? SkeletonPath
            : FileAccess.FileExists(FallbackSkeletonPath)
                ? FallbackSkeletonPath
                : null;
        if (skeletonPath == null)
            return null;

        if (skeletonPath == FallbackSkeletonPath)
            GD.PushWarning("[Lily] lily.skel missing; falling back to lily.spine-json.");

        var atlas = (Resource)ClassDB.Instantiate("SpineAtlasResource").AsGodotObject();
        var skeleton = (Resource)ClassDB.Instantiate("SpineSkeletonFileResource").AsGodotObject();
        Error atlasError = (Error)atlas.Call("load_from_atlas_file", AtlasPath).AsInt32();
        Error skeletonError = (Error)skeleton.Call("load_from_file", skeletonPath).AsInt32();
        if (atlasError != Error.Ok || skeletonError != Error.Ok)
            throw new InvalidOperationException($"Spine atlas status {atlasError}, skeleton status {skeletonError}");

        var data = (Resource)ClassDB.Instantiate("SpineSkeletonDataResource").AsGodotObject();
        data.Set("atlas_res", atlas);
        data.Set("skeleton_file_res", skeleton);
        data.Set("default_mix", 0.12f);
        return data;
    }

    internal void SetLayout(float height, bool facingLeft)
    {
        float scale = height / ReferenceHeight;
        Node.Transform = new Transform2D(new Vector2(facingLeft ? -scale : scale, 0f),
            new Vector2(0f, scale), Vector2.Zero);
    }

    internal float TrackSeconds
    {
        get
        {
            using var track = _state.GetCurrent(0);
            return track?.GetTrackTime() ?? 0f;
        }
    }

    internal bool HasAnimation(string name) => _skeletonData.HasAnimation(name);

    private void BindGunshot(MegaSprite sprite)
    {
        if (!ResourceLoader.Exists(GunshotPath))
            return;

        var player = new AudioStreamPlayer
        {
            Name = "LilyGunshot",
            Bus = "SFX",
            Stream = GD.Load<AudioStream>(GunshotPath),
            MaxPolyphony = 2,
        };
        Node.AddChild(player);
        sprite.ConnectAnimationEvent(Callable.From<GodotObject, GodotObject, GodotObject, GodotObject>(
            (_, _, _, spineEvent) =>
            {
                if (!Node.IsVisibleInTree())
                    return;

                // The event object belongs to signal dispatch. GetData creates
                // a separate native wrapper we can release on this thread.
                var animationEvent = new MegaEvent(spineEvent);
                using var eventData = animationEvent.GetData();
                if (eventData.GetEventName() == "lily_fire")
                    player.Play();
            }));
    }

    internal double? GetLoopPhase()
    {
        using var track = _state.GetCurrent(0);
        if (track == null || !track.IsLoop())
            return null;

        float duration = track.GetAnimationEnd();
        return duration > 0f ? (track.GetTrackTime() % duration) / duration : null;
    }

    // Contact times mirror recovery.py. Clamp to either end so reviving
    // from a long held pose never seeks past the first recovery frame.
    internal static float RecoveryPoint(float fallen)
    {
        ReadOnlySpan<(float Fall, float Rise)> contact = [
            (2.18f,0), (1.732f,.11f), (1.467f,.206f), (1.29f,.369f),
            (1.121f,.514f), (.937f,.661f), (.83f,.787f), (.771f,.862f),
            (.568f,.99f), (.358f,1.138f), (.231f,1.258f), (.044f,1.398f), (0,1.51f)];
        for (int i = 1; i < contact.Length; i++)
        {
            var a = contact[i-1];
            var b = contact[i];
            if (fallen >= b.Fall)
                return Mathf.Lerp(a.Rise, b.Rise, Mathf.Clamp((a.Fall-fallen)/(a.Fall-b.Fall), 0f, 1f));
        }
        return 1.51f;
    }

    internal void Play(string name, bool loop, float speed, double startSeconds, double? loopPhase)
    {
        string? previous = _state.GetCurrentAnimationName();
        bool outgoingCard = previous?.StartsWith("card_", StringComparison.Ordinal) == true;
        bool nextCard = name.StartsWith("card_", StringComparison.Ordinal);
        bool interrupt = (previous is Attack or Cast || outgoingCard) &&
                         (name is Hurt or Death or Attack or Cast || nextCard);
        if (interrupt || (previous == Death && name == Revive))
        {
            // Blend out the hand position already visible on the screen.
            // Continuing the previous draw would lift the weapon through the
            // returning bouquet and run the outgoing event clock past fire.
            using var outgoing = _state.GetCurrent(0);
            outgoing?.SetTimeScale(0f);
        }

        _easeSeconds = 0f;
        _state.SetAnimation(name, loop);
        using var track = _state.GetCurrent(0);
        if (track != null)
        {
            track.SetTimeScale(speed);
            float duration = track.GetAnimationEnd();
            if (loop && duration > 0f)
                track.SetTrackTime((float)(loopPhase.HasValue ? loopPhase.Value * duration : startSeconds % duration));

            if (name == Revive && startSeconds > 0)
                track.SetTrackTime((float)Math.Min(startSeconds, duration));

            // This mix applies bone by bone, from the actual interrupted pose.
            // Keep a hit's windup crisp while allowing posture and clothing time to settle.
            if (previous != null)
            {
                // The held prone pose and frame zero share identical contacts.
                // A second interpolation through setup lifts both boots.
                float transition = previous == Death && name == Revive && startSeconds <= 0
                    ? 0f : GetMixDuration(previous, name, speed);
                if (previous == LowHealth || name == LowHealth || interrupt)
                    _easeSeconds = transition;
                track.SetMixDuration(_easeSeconds > 0f ? transition * 2.8f : transition);
            }
        }

        // Apply the selected pose even when the generic sprite process has already run this frame.
        _state.Update(0f);
        _state.Apply(_skeleton);
    }

    /// <summary>
    /// Shape the native blend without seeking the action, so the card's hit
    /// time and the Spine event stay on the original playback clock. Called
    /// by the parent immediately before the child sprite advances.
    /// </summary>
    internal void EaseTransition(float delta)
    {
        if (_easeSeconds <= 0f || delta <= 0f)
            return;
        using var track = _state.GetCurrent(0);
        if (track == null)
        {
            _easeSeconds = 0f;
            return;
        }

        using var now = track.BoundObject.Call("get_mix_time");
        float elapsed = now.AsSingle() + delta;
        float u = Mathf.Clamp(elapsed / _easeSeconds, 0f, 1f);
        // The engine's blend is elapsed / mixDuration. Reparameterize this
        // ratio with a cubic ease without making mix time negative on frame 1.
        float eased = u * u * (3f - 2f * u);
        track.SetMixDuration(u >= 1f ? _easeSeconds : elapsed / Mathf.Max(eased, 0.000001f));
        if (u >= 1f)
            _easeSeconds = 0f;
    }

    private static float GetMixDuration(string previous, string next, float speed)
    {
        // Match the transition to the prop held by each card's hand.
        static string Group(string id) => id.StartsWith("card_", StringComparison.Ordinal) &&
            Enum.TryParse<Score>(id.AsSpan(5), out var score) ? score.HasFire() ? Attack : Cast : id;
        float seconds = (Group(previous), Group(next)) switch
        {
            (_, "prayer_loop") => 0f,
            (Idle, LowHealth) or (LowHealth, Idle) => 0.39f,
            (Attack or Cast or Hurt, LowHealth) => 0.35f,
            (LowHealth, Death) => 0.255f,
            (_, Death) => 0.18f,
            (Death, Revive) => 0.072f,
            (Revive, LowHealth) => 0.39f,
            (Revive, Idle) => 0.21f,
            (Death, _) => 0.27f,
            // Carry the reaching wrist home before the hit fully takes over.
            // A low-health action also starts from the lowered flowers.
            (Cast, Hurt) => 0.211f,
            (LowHealth, Attack or Cast) => 0.255f,
            (Attack, Hurt) => 0.14f,
            (_, Hurt) => 0.09f,
            (Attack or Cast or Hurt, Idle) => 0.22f,
            _ => 0.14f,
        };
        return seconds / Mathf.Max(1f, speed);
    }

    internal bool ActionComplete()
    {
        using var track = _state.GetCurrent(0);
        return track?.IsComplete() ?? true;
    }
}
