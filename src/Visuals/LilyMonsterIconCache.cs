using System;
using System.Collections.Generic;
using Godot;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace Lily.Visuals;

/// <summary>
/// 动态捕获并缓存怪物外观贴图（用于安魂收服遗物 <c>LilyCapturedEnemyRelic</c> 的图标与大图）。
/// 首次查询立即返回初始化占位贴图，随后通过离屏 <c>SubViewport</c> 捕获实体闲置外观，
/// 并原地更新同一组 <c>ImageTexture</c> 实例以支持顶部栏、图鉴、悬浮放大与粒子特效。
/// </summary>
public static class LilyMonsterIconCache
{
    public const int SmallIconSize = 128;
    public const int BigIconSize = 256;

    private const int ViewportSize = 512;
    private const string KaiserCrabVisualsPath = "res://scenes/creature_visuals/kaiser_crab_boss.tscn";
    private const string FallbackSmallPath = "res://lily/images/relics/captured_enemy.png";
    private const string FallbackOutlinePath = "res://lily/images/relics/captured_enemy_outline.png";
    private const string FallbackBigPath = "res://lily/images/relics/big/captured_enemy.png";

    internal sealed class MonsterIconEntry
    {
        public required string Key { get; init; }
        public required string MonsterIdEntry { get; init; }
        public required ImageTexture SmallIcon { get; init; }
        public required ImageTexture OutlineIcon { get; init; }
        public required ImageTexture BigIcon { get; init; }
        public bool CaptureQueuedOrDone { get; set; }
        public bool CaptureSucceeded { get; set; }
    }

    private sealed class CaptureRequest
    {
        public required MonsterModel Monster { get; init; }
        public required MonsterIconEntry Entry { get; init; }
    }

    private static readonly Dictionary<string, MonsterIconEntry> Entries = new(StringComparer.Ordinal);
    private static readonly Queue<CaptureRequest> PendingCaptures = new();
    private static readonly List<WeakReference<Node>> LiveRelicNodes = new();
    private static bool _isProcessingQueue;
    private static bool _phobiaHooked;

    private static Image? _fallbackSmallImage;
    private static Image? _fallbackOutlineImage;
    private static Image? _fallbackBigImage;

    internal static void RegisterLiveNode(Node relicNode)
    {
        if (!GodotObject.IsInstanceValid(relicNode))
        {
            return;
        }

        for (int i = LiveRelicNodes.Count - 1; i >= 0; i--)
        {
            if (!LiveRelicNodes[i].TryGetTarget(out Node? existing) || !GodotObject.IsInstanceValid(existing))
            {
                LiveRelicNodes.RemoveAt(i);
            }
            else if (ReferenceEquals(existing, relicNode))
            {
                return;
            }
        }

        LiveRelicNodes.Add(new WeakReference<Node>(relicNode));
    }

    internal static void Prefetch(string monsterIdEntry)
    {
        if (string.IsNullOrWhiteSpace(monsterIdEntry))
        {
            return;
        }

        MonsterModel? monster = LilySummonSystem.ResolveMonsterModel(monsterIdEntry);
        if (monster != null)
        {
            _ = GetOrRequest(monster);
        }
    }

    internal static bool TryGetTextures(
        string monsterIdEntry,
        out Texture2D smallIcon,
        out Texture2D outlineIcon,
        out Texture2D bigIcon)
    {
        smallIcon = null!;
        outlineIcon = null!;
        bigIcon = null!;

        if (string.IsNullOrWhiteSpace(monsterIdEntry))
        {
            return false;
        }

        MonsterModel? monster = LilySummonSystem.ResolveMonsterModel(monsterIdEntry);
        if (monster == null)
        {
            return false;
        }

        MonsterIconEntry entry = GetOrRequest(monster);
        smallIcon = entry.SmallIcon;
        outlineIcon = entry.OutlineIcon;
        bigIcon = entry.BigIcon;
        return true;
    }

    internal static bool HasCapturedMonsterIcon(string monsterIdEntry)
    {
        if (string.IsNullOrWhiteSpace(monsterIdEntry))
        {
            return false;
        }

        string key = BuildCacheKey(monsterIdEntry);
        return Entries.TryGetValue(key, out MonsterIconEntry? entry) && entry.CaptureSucceeded;
    }

    internal static Image? TryGetSmallImageCopy(string monsterIdEntry)
    {
        string key = BuildCacheKey(monsterIdEntry);
        if (Entries.TryGetValue(key, out MonsterIconEntry? entry) && entry.CaptureSucceeded)
        {
            return entry.SmallIcon.GetImage();
        }
        return null;
    }

    private static MonsterIconEntry GetOrRequest(MonsterModel monster)
    {
        EnsurePhobiaHooked();
        string key = BuildCacheKey(monster.Id.Entry);
        if (!Entries.TryGetValue(key, out MonsterIconEntry? entry))
        {
            EnsureFallbackImages();
            entry = new MonsterIconEntry
            {
                Key = key,
                MonsterIdEntry = monster.Id.Entry,
                SmallIcon = CreateTextureCopy(_fallbackSmallImage!, SmallIconSize),
                OutlineIcon = CreateTextureCopy(_fallbackOutlineImage!, SmallIconSize),
                BigIcon = CreateTextureCopy(_fallbackBigImage!, BigIconSize)
            };
            Entries[key] = entry;
        }

        if (!entry.CaptureQueuedOrDone && CanUseGpuCapture())
        {
            entry.CaptureQueuedOrDone = true;
            PendingCaptures.Enqueue(new CaptureRequest
            {
                Monster = monster,
                Entry = entry
            });
            EnsureCapturePumpRunning();
        }

        return entry;
    }

    private static string BuildCacheKey(string monsterIdEntry)
    {
        bool phobia = false;
        try
        {
            phobia = SaveManager.Instance?.PrefsSave?.PhobiaMode == true;
        }
        catch
        {
        }
        return $"{monsterIdEntry}::phobia={(phobia ? 1 : 0)}";
    }

    private static bool CanUseGpuCapture()
    {
        try
        {
            return NGame.Instance != null &&
                   GodotObject.IsInstanceValid(NGame.Instance) &&
                   NGame.Instance.IsInsideTree() &&
                   !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static void EnsurePhobiaHooked()
    {
        if (_phobiaHooked || NGame.Instance == null || !GodotObject.IsInstanceValid(NGame.Instance))
        {
            return;
        }

        _phobiaHooked = true;
        try
        {
            NGame.Instance.Connect(NGame.SignalName.PhobiaModeToggled, Callable.From(() => NotifyLiveNodes("*")));
        }
        catch
        {
        }
    }

    private static void EnsureCapturePumpRunning()
    {
        if (_isProcessingQueue || !CanUseGpuCapture())
        {
            return;
        }

        _isProcessingQueue = true;
        TaskHelper.RunSafely(ProcessCaptureQueueAsync());
    }

    private static async System.Threading.Tasks.Task ProcessCaptureQueueAsync()
    {
        try
        {
            while (PendingCaptures.Count > 0)
            {
                if (!CanUseGpuCapture())
                {
                    PendingCaptures.Clear();
                    return;
                }

                CaptureRequest req = PendingCaptures.Dequeue();
                try
                {
                    await CaptureSingleMonsterAsync(req.Monster, req.Entry);
                }
                catch (Exception ex)
                {
                    Log.Warn($"[LilyMonsterIconCache] Failed capturing icon for '{req.Monster.Id.Entry}': {ex.Message}");
                }
            }
        }
        finally
        {
            _isProcessingQueue = false;
            if (PendingCaptures.Count > 0 && CanUseGpuCapture())
            {
                EnsureCapturePumpRunning();
            }
        }
    }

    private static async System.Threading.Tasks.Task CaptureSingleMonsterAsync(
        MonsterModel canonicalMonster,
        MonsterIconEntry entry)
    {
        Image? raw = await RenderMonsterViewportImageAsync(canonicalMonster, hideParticles: true);
        Rect2I? bounds = raw != null ? FindVisibleBounds(raw) : null;

        // If hiding particles yielded an empty image (e.g. particle-only custom creature), retry with particles enabled.
        if (bounds == null)
        {
            raw = await RenderMonsterViewportImageAsync(canonicalMonster, hideParticles: false);
            bounds = raw != null ? FindVisibleBounds(raw) : null;
        }

        if (raw == null || bounds == null)
        {
            Log.Warn($"[LilyMonsterIconCache] Captured empty image for '{canonicalMonster.Id.Entry}'.");
            return;
        }

        Image bigImg = BuildNormalizedSquareIcon(raw, bounds.Value, BigIconSize);
        Image smallImg = (Image)bigImg.Duplicate();
        smallImg.Resize(SmallIconSize, SmallIconSize, Image.Interpolation.Lanczos);
        Image outlineImg = BuildDilatedOutline(smallImg, radius: 3);

        entry.BigIcon.SetImage(bigImg);
        entry.SmallIcon.SetImage(smallImg);
        entry.OutlineIcon.SetImage(outlineImg);
        entry.CaptureSucceeded = true;

        Log.Info($"[LilyMonsterIconCache] Captured '{canonicalMonster.Id.Entry}' bounds={bounds.Value}");
        NotifyLiveNodes(entry.MonsterIdEntry);
    }

    private static async System.Threading.Tasks.Task<Image?> RenderMonsterViewportImageAsync(
        MonsterModel canonicalMonster,
        bool hideParticles)
    {
        if (!CanUseGpuCapture())
        {
            return null;
        }

        SubViewport viewport = new()
        {
            Size = new Vector2I(ViewportSize, ViewportSize),
            TransparentBg = true,
            World2D = new World2D(),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            RenderTargetClearMode = SubViewport.ClearMode.Always,
            GuiDisableInput = true
        };

        try
        {
            Node2D rootContainer = new();
            viewport.AddChild(rootContainer);
            NGame.Instance!.AddChild(viewport);

            bool spawnedSpecial = false;
            if (canonicalMonster is Crusher or Rocket)
            {
                spawnedSpecial = TrySetupKaiserCrabVisual(rootContainer, isCrusher: canonicalMonster is Crusher, hideParticles);
            }

            if (!spawnedSpecial)
            {
                SetupStandardMonsterVisual(rootContainer, canonicalMonster, hideParticles);
            }

            SceneTree tree = NGame.Instance.GetTree();
            await NGame.Instance.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await RenderingServer.Singleton.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            if (!GodotObject.IsInstanceValid(viewport))
            {
                return null;
            }

            Image? img = viewport.GetTexture()?.GetImage();
            if (img == null || img.IsEmpty())
            {
                return null;
            }

            if (img.GetFormat() != Image.Format.Rgba8)
            {
                img.Convert(Image.Format.Rgba8);
            }
            return img;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(viewport))
            {
                viewport.QueueFree();
            }
        }
    }

    private static void SetupStandardMonsterVisual(
        Node2D rootContainer,
        MonsterModel canonicalMonster,
        bool hideParticles)
    {
        MonsterModel mutable = (MonsterModel)canonicalMonster.ToMutable();
        uint seed = HashFnv1a(canonicalMonster.Id.Entry);
        mutable.Rng = new Rng(seed);
        mutable.RunRng = new RunRngSet(new Rng(seed));
        try
        {
            // 部分怪物（如 PhantasmalGardener.SetupSkins）会在渲染皮肤时访问 Creature.SlotName
            _ = new Creature(mutable, CombatSide.Enemy, "first");
            mutable.SetUpForCombat();
        }
        catch
        {
        }

        NCreatureVisuals visuals = mutable.CreateVisuals();
        rootContainer.AddChild(visuals);

        visuals.UpdatePhobiaMode(mutable);
        visuals.SetUpSkin(mutable);

        if (visuals.SpineBody != null)
        {
            try
            {
                _ = mutable.GenerateAnimator(visuals.SpineBody);
                MegaAnimationState? animState = visuals.SpineBody.GetAnimationState();
                using MegaTrackEntry? track = animState?.GetCurrent(0);
                if (track != null)
                {
                    track.SetTrackTime(0f);
                    animState!.Update(0.05f);
                    MegaSkeleton? skeleton = visuals.SpineBody.GetSkeleton();
                    if (skeleton != null)
                    {
                        animState.Apply(skeleton);
                    }
                }
            }
            catch
            {
            }
        }

        if (hideParticles)
        {
            HideParticlesRecursive(visuals);
        }

        Rect2 boundsRect = visuals.Bounds != null && visuals.Bounds.Size.X > 8f && visuals.Bounds.Size.Y > 8f
            ? new Rect2(visuals.Bounds.Position, visuals.Bounds.Size)
            : new Rect2(-180f, -320f, 360f, 320f);

        float maxDim = Mathf.Max(boundsRect.Size.X, boundsRect.Size.Y);
        float fitScale = Mathf.Clamp(300f / Mathf.Max(48f, maxDim), 0.1f, 3.5f);
        float totalScale = visuals.DefaultScale * fitScale;
        visuals.Scale = Vector2.One * totalScale;

        Vector2 boundsCenter = boundsRect.Position + boundsRect.Size * 0.5f;
        visuals.Position = new Vector2(ViewportSize * 0.5f, ViewportSize * 0.5f) - boundsCenter * totalScale;
    }

    private static bool TrySetupKaiserCrabVisual(Node2D rootContainer, bool isCrusher, bool hideParticles)
    {
        PackedScene? scene = ResourceLoader.Load<PackedScene>(KaiserCrabVisualsPath, null, ResourceLoader.CacheMode.Reuse);
        if (scene == null)
        {
            return false;
        }

        Node2D? instance = scene.InstantiateOrNull<Node2D>(PackedScene.GenEditState.Disabled);
        if (instance == null)
        {
            return false;
        }

        rootContainer.AddChild(instance);
        Node2D? spineNode = instance.GetNodeOrNull<Node2D>("Visuals");
        if (spineNode != null)
        {
            try
            {
                MegaSprite spine = new(spineNode);
                MegaAnimationState? state = spine.GetAnimationState();
                state?.SetAnimation("body/idle_loop", loop: true, 0);
                state?.SetAnimation("left/idle_loop", loop: true, 1);
                state?.SetAnimation("right/idle_loop", loop: true, 2);
                state?.Update(0.05f);
                MegaSkeleton? skeleton = spine.GetSkeleton();
                if (skeleton != null)
                {
                    state?.Apply(skeleton);
                }
            }
            catch
            {
            }
        }

        if (hideParticles)
        {
            HideParticlesRecursive(instance);
        }

        // Frame the left claw (Crusher) or right claw (Rocket) cleanly inside 512x512 with zero edge clipping.
        instance.Scale = new Vector2(0.18f, 0.18f);
        instance.Position = isCrusher
            ? new Vector2(ViewportSize * 0.5f + 45f, ViewportSize * 0.5f + 10f)
            : new Vector2(ViewportSize * 0.5f - 45f, ViewportSize * 0.5f + 10f);
        return true;
    }

    private static void HideParticlesRecursive(Node node)
    {
        if (node is GpuParticles2D gpu)
        {
            gpu.Emitting = false;
            gpu.Visible = false;
        }
        else if (node is CpuParticles2D cpu)
        {
            cpu.Emitting = false;
            cpu.Visible = false;
        }

        foreach (Node child in node.GetChildren())
        {
            HideParticlesRecursive(child);
        }
    }

    private static Rect2I? FindVisibleBounds(Image img)
    {
        Rect2I? tight = ScanAlphaBounds(img, minAlphaByte: 24);
        return tight ?? ScanAlphaBounds(img, minAlphaByte: 4);
    }

    private static Rect2I? ScanAlphaBounds(Image img, int minAlphaByte)
    {
        int w = img.GetWidth();
        int h = img.GetHeight();
        byte[] data = img.GetData();
        int stride = w * 4;
        if (data.Length < stride * h)
        {
            return null;
        }

        int minX = w;
        int minY = h;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < h; y++)
        {
            int rowOffset = y * stride;
            for (int x = 0; x < w; x++)
            {
                if (data[rowOffset + x * 4 + 3] >= minAlphaByte)
                {
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
        {
            return null;
        }

        return new Rect2I(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static Image BuildNormalizedSquareIcon(Image raw, Rect2I bounds, int targetSize)
    {
        int maxSide = Mathf.Max(bounds.Size.X, bounds.Size.Y);
        int paddedSide = Mathf.Max(16, Mathf.CeilToInt(maxSide * 1.12f));

        int centerX = bounds.Position.X + bounds.Size.X / 2;
        int centerY = bounds.Position.Y + bounds.Size.Y / 2;
        int srcLeft = centerX - paddedSide / 2;
        int srcTop = centerY - paddedSide / 2;

        int rawW = raw.GetWidth();
        int rawH = raw.GetHeight();
        byte[] srcData = raw.GetData();
        byte[] dstData = new byte[paddedSide * paddedSide * 4];

        int clipX0 = Mathf.Max(0, srcLeft);
        int clipY0 = Mathf.Max(0, srcTop);
        int clipX1 = Mathf.Min(rawW, srcLeft + paddedSide);
        int clipY1 = Mathf.Min(rawH, srcTop + paddedSide);

        for (int sy = clipY0; sy < clipY1; sy++)
        {
            int dy = sy - srcTop;
            int srcRow = sy * rawW * 4;
            int dstRow = dy * paddedSide * 4;
            for (int sx = clipX0; sx < clipX1; sx++)
            {
                int si = srcRow + sx * 4;
                byte aByte = srcData[si + 3];
                if (aByte == 0)
                {
                    continue;
                }

                int di = dstRow + (sx - srcLeft) * 4;
                byte rByte = srcData[si];
                byte gByte = srcData[si + 1];
                byte bByte = srcData[si + 2];

                // SubViewport TransparentBg stores alpha-premultiplied RGB; un-premultiply softly for TextureRect.
                if (aByte < 255)
                {
                    float invA = 255f / Math.Max(5, (int)aByte);
                    rByte = (byte)Math.Clamp((int)(rByte * invA + 0.5f), 0, 255);
                    gByte = (byte)Math.Clamp((int)(gByte * invA + 0.5f), 0, 255);
                    bByte = (byte)Math.Clamp((int)(bByte * invA + 0.5f), 0, 255);
                }

                dstData[di] = rByte;
                dstData[di + 1] = gByte;
                dstData[di + 2] = bByte;
                dstData[di + 3] = aByte;
            }
        }

        Image square = Image.CreateFromData(paddedSide, paddedSide, false, Image.Format.Rgba8, dstData);
        square.Resize(targetSize, targetSize, Image.Interpolation.Lanczos);
        return square;
    }

    private static Image BuildDilatedOutline(Image smallImg, int radius)
    {
        int w = smallImg.GetWidth();
        int h = smallImg.GetHeight();
        byte[] srcData = smallImg.GetData();
        byte[] outData = new byte[w * h * 4];
        byte[] maxAlphaMap = new byte[w * h];
        int rSq = radius * radius;

        // 仅遍历源图非透明像素并用圆盘偏移扩散（大多数边缘空白像素可直接跳过，与全邻域最大值扫描结果完全等价）
        List<(int Dx, int Dy)> diskOffsets = new((2 * radius + 1) * (2 * radius + 1));
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (dx * dx + dy * dy <= rSq)
                {
                    diskOffsets.Add((dx, dy));
                }
            }
        }

        int stride = w * 4;
        for (int sy = 0; sy < h; sy++)
        {
            int srcRow = sy * stride;
            for (int sx = 0; sx < w; sx++)
            {
                byte a = srcData[srcRow + sx * 4 + 3];
                if (a <= 2)
                {
                    continue;
                }

                foreach ((int dx, int dy) in diskOffsets)
                {
                    int nx = sx + dx;
                    int ny = sy + dy;
                    if ((uint)nx >= (uint)w || (uint)ny >= (uint)h)
                    {
                        continue;
                    }
                    int oi = ny * w + nx;
                    if (a > maxAlphaMap[oi])
                    {
                        maxAlphaMap[oi] = a;
                    }
                }
            }
        }

        for (int i = 0; i < maxAlphaMap.Length; i++)
        {
            byte maxAlpha = maxAlphaMap[i];
            if (maxAlpha <= 2)
            {
                continue;
            }
            int di = i * 4;
            outData[di] = 255;
            outData[di + 1] = 255;
            outData[di + 2] = 255;
            outData[di + 3] = (byte)Math.Clamp((int)(maxAlpha * 0.9f), 0, 255);
        }

        return Image.CreateFromData(w, h, false, Image.Format.Rgba8, outData);
    }

    private static void NotifyLiveNodes(string monsterIdEntry)
    {
        for (int i = LiveRelicNodes.Count - 1; i >= 0; i--)
        {
            if (!LiveRelicNodes[i].TryGetTarget(out Node? node) || !GodotObject.IsInstanceValid(node))
            {
                LiveRelicNodes.RemoveAt(i);
                continue;
            }

            if (!node.IsInsideTree())
            {
                continue;
            }

            if (node is MegaCrit.Sts2.Core.Nodes.Relics.NRelic nRelic)
            {
                if (monsterIdEntry == "*" ||
                    (Lily.Patches.LilyUiAndMapPatches.TryGetCapturedMonsterId(nRelic, out string? id) &&
                     string.Equals(id, monsterIdEntry, StringComparison.Ordinal)))
                {
                    Lily.Patches.LilyUiAndMapPatches.RefreshCapturedRelicNodeVisuals(nRelic);
                }
            }
            else if (node is MegaCrit.Sts2.Core.Nodes.Cards.NCard nCard &&
                     nCard.Model is Lily.Cards.LilyMetasInterventionMonsterChoice choice &&
                     choice.SelectedMonster != null &&
                     (monsterIdEntry == "*" ||
                      string.Equals(choice.SelectedMonster.Id.Entry, monsterIdEntry, StringComparison.Ordinal)))
            {
                Lily.Patches.LilyVisualPatches.MonsterChoiceCardPortraitPatch.RefreshChoiceCardPortrait(nCard);
            }
        }
    }

    private static void EnsureFallbackImages()
    {
        _fallbackSmallImage ??= LoadResizedFallback(FallbackSmallPath, SmallIconSize);
        _fallbackOutlineImage ??= LoadResizedFallback(FallbackOutlinePath, SmallIconSize);
        _fallbackBigImage ??= LoadResizedFallback(FallbackBigPath, BigIconSize);
    }

    private static Image LoadResizedFallback(string path, int targetSize)
    {
        try
        {
            Texture2D? tex = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
            Image? img = tex?.GetImage();
            if (img != null && !img.IsEmpty())
            {
                Image copy = (Image)img.Duplicate();
                if (copy.IsCompressed())
                {
                    copy.Decompress();
                }
                if (copy.GetFormat() != Image.Format.Rgba8)
                {
                    copy.Convert(Image.Format.Rgba8);
                }
                if (copy.GetWidth() != targetSize || copy.GetHeight() != targetSize)
                {
                    copy.Resize(targetSize, targetSize, Image.Interpolation.Bilinear);
                }
                return copy;
            }
        }
        catch
        {
        }

        return Image.CreateEmpty(targetSize, targetSize, false, Image.Format.Rgba8);
    }

    private static ImageTexture CreateTextureCopy(Image src, int targetSize)
    {
        Image copy = (Image)src.Duplicate();
        if (copy.GetWidth() != targetSize || copy.GetHeight() != targetSize)
        {
            copy.Resize(targetSize, targetSize, Image.Interpolation.Bilinear);
        }
        return ImageTexture.CreateFromImage(copy);
    }

    private static uint HashFnv1a(string text)
    {
        uint hash = 2166136261u;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return hash == 0 ? 1u : hash;
    }
}
