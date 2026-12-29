using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Patches;

[HarmonyPatch(typeof(CombatRoom), nameof(CombatRoom.EnterInternal))]
    internal static class CombatRoomPreBattleCharismaPatch
    {
        private static readonly System.Threading.AsyncLocal<CombatRoom?> ActiveEnterRoom = new();
        internal static readonly System.Threading.AsyncLocal<bool> SkipMonsterPreloadForPreFinishedCombat = new();

        [HarmonyPrefix]
        private static bool Prefix(
            CombatRoom __instance,
            IRunState? runState,
            bool isRestoringRoomStackBase,
            ref Task __result)
        {
            if (ActiveEnterRoom.Value == __instance || isRestoringRoomStackBase || __instance.IsPreFinished)
            {
                return true;
            }

            IRunState? resolvedRunState = runState ?? RunManager.Instance?.DebugOnlyGetState();
            if (resolvedRunState == null)
            {
                return true;
            }

            __result = RunPreBattleCharismaThenEnterAsync(__instance, resolvedRunState, isRestoringRoomStackBase);
            return false;
        }

        private static async Task RunPreBattleCharismaThenEnterAsync(
            CombatRoom room,
            IRunState runState,
            bool isRestoringRoomStackBase)
        {
            bool skipped = await LilyCharismaSystem.TryResolvePreBattleCharismaAsync(room, runState, isRestoringRoomStackBase);
            CombatRoom? prev = ActiveEnterRoom.Value;
            bool prevSkipPreload = SkipMonsterPreloadForPreFinishedCombat.Value;
            ActiveEnterRoom.Value = room;
            SkipMonsterPreloadForPreFinishedCombat.Value = prevSkipPreload || skipped || room.IsPreFinished;
            try
            {
                await room.EnterInternal(runState, isRestoringRoomStackBase);
            }
            finally
            {
                ActiveEnterRoom.Value = prev;
                SkipMonsterPreloadForPreFinishedCombat.Value = prevSkipPreload;
            }
            if (skipped)
            {
                await LilyCharismaSystem.FinalizePreBattleCharismaPostEnterAsync(room, runState);
            }
        }
    }

    /// <summary>
    /// 战前魅力检定直接跳过战斗时，StartPreFinishedCombat 仅创建背景与空房间界面（不生成敌方节点）。
    /// 此补丁跳过预加载所有跳过敌人的 Spine/贴图资产以及全量 Unload + GC.Collect 阻塞，显著提升 CCbB 响应速度。
    /// </summary>
    [HarmonyPatch(typeof(PreloadManager), nameof(PreloadManager.LoadRoomCombatAssets))]
    internal static class PreFinishedCombatFastPreloadPatch
    {
        private static readonly System.Reflection.MethodInfo? GetBackgroundAssetsMethod =
            AccessTools.Method(typeof(EncounterModel), "GetBackgroundAssets", new[] { typeof(ActModel), typeof(MegaCrit.Sts2.Core.Random.Rng) });

        [HarmonyPrefix]
        private static bool Prefix(EncounterModel encounter, IRunState runState, ref Task __result)
        {
            if (!CombatRoomPreBattleCharismaPatch.SkipMonsterPreloadForPreFinishedCombat.Value)
            {
                return true;
            }
            if (TestMode.IsOn || !PreloadManager.Enabled)
            {
                __result = Task.CompletedTask;
                return false;
            }

            __result = LoadMinimalFinishedCombatAssetsAsync(encounter, runState);
            return false;
        }

        private static async Task LoadMinimalFinishedCombatAssetsAsync(EncounterModel encounter, IRunState runState)
        {
            PreloadManager.Cache.UnloadMissedCacheAssets();
            IReadOnlySet<string> loaded = PreloadManager.Cache.GetLoadedCacheAssets();
            HashSet<string> needed = new(NCombatRoom.AssetPaths, StringComparer.Ordinal);

            if (GetBackgroundAssetsMethod?.Invoke(
                    encounter,
                    new object[] { runState.Act, NCombatRoom.GenerateBackgroundRngForCurrentPoint(runState) }) is BackgroundAssets bgAssets)
            {
                foreach (string path in bgAssets.AssetPaths)
                {
                    needed.Add(path);
                }
            }
            else if (runState.Act != null)
            {
                BackgroundAssets fallbackBg = runState.Act.GenerateBackgroundAssets(NCombatRoom.GenerateBackgroundRngForCurrentPoint(runState));
                foreach (string path in fallbackBg.AssetPaths)
                {
                    needed.Add(path);
                }
            }

            List<string> missing = needed.Where(p => !string.IsNullOrEmpty(p) && !loaded.Contains(p)).ToList();
            if (missing.Count == 0)
            {
                return;
            }

            if (NAssetLoader.Instance == null)
            {
                return;
            }

            AssetLoadingSession session = PreloadManager.Cache.CreateSession("Combat Room Light", missing);
            await NAssetLoader.Instance.LoadInTheBackground(session);
            await session.WaitForCompletion();
        }
    }

    [HarmonyPatch(typeof(RewardsSet))]
    internal static class Nat20DoubleLootPatch
    {
        private static readonly ConditionalWeakTable<RewardsSet, object> DuplicatedSets = new();
        private static readonly ConditionalWeakTable<GoldReward, object> DoubledGold = new();
        private static readonly System.Reflection.MethodInfo? GoldAmountSetMethod =
            AccessTools.Property(typeof(GoldReward), nameof(GoldReward.Amount))?.GetSetMethod(nonPublic: true);

        private static readonly System.Reflection.PropertyInfo? CardOptionCountProp =
            AccessTools.Property(typeof(CardReward), "OptionCount");

        [HarmonyPatch(nameof(RewardsSet.WithRewardsFromRoom))]
        [HarmonyPostfix]
        private static void WithRewardsFromRoomPostfix(RewardsSet __result, AbstractRoom room)
        {
            if (!LilyCharismaSystem.HasNat20DoubleLoot(room))
            {
                return;
            }
            if (DuplicatedSets.TryGetValue(__result, out _))
            {
                return;
            }
            DuplicatedSets.Add(__result, new object());

            List<Reward> original = __result.Rewards.ToList();
            foreach (Reward reward in original)
            {
                if (reward is CardReward cardReward)
                {
                    int optionCount = CardOptionCountProp?.GetValue(cardReward) is int cnt && cnt > 0 ? cnt : 3;
                    CardReward extraCard = new(
                        CardCreationOptions.ForRoom(__result.Player, room.RoomType),
                        optionCount,
                        __result.Player);
                    __result.Rewards.Add(extraCard);
                }
                else if (reward is RelicReward relicReward)
                {
                    RelicReward extraRelic = relicReward.Rarity == RelicRarity.None
                        ? new RelicReward(__result.Player)
                        : new RelicReward(relicReward.Rarity, __result.Player);
                    __result.Rewards.Add(extraRelic);
                }
            }
        }

        [HarmonyPatch(nameof(RewardsSet.GenerateWithoutOffering))]
        [HarmonyPostfix]
        private static void GenerateWithoutOfferingPostfix(RewardsSet __instance, ref Task __result)
        {
            if (!LilyCharismaSystem.HasNat20DoubleLoot(__instance.Room))
            {
                return;
            }
            __result = DoubleGoldAfterPopulateAsync(__instance, __result);
        }

        [HarmonyPatch(nameof(RewardsSet.Offer))]
        [HarmonyPostfix]
        private static void OfferPostfix(RewardsSet __instance, ref Task __result)
        {
            if (!LilyCharismaSystem.HasNat20DoubleLoot(__instance.Room))
            {
                return;
            }
            __result = DoubleGoldAfterPopulateAsync(__instance, __result);
        }

        private static async Task DoubleGoldAfterPopulateAsync(RewardsSet set, Task innerTask)
        {
            await innerTask;
            foreach (GoldReward gold in set.Rewards.OfType<GoldReward>())
            {
                if (gold.IsPopulated && !DoubledGold.TryGetValue(gold, out _))
                {
                    DoubledGold.Add(gold, new object());
                    GoldAmountSetMethod?.Invoke(gold, new object[] { gold.Amount * 2 });
                }
            }
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
    internal static class InBattleCharismaAfterDeathPatch
    {
        [HarmonyPostfix]
        private static void Postfix(
            IRunState runState,
            ICombatState? combatState,
            Creature creature,
            CardModel? source,
            bool wasRemovalPrevented,
            float deathAnimLength,
            ref Task __result)
        {
            if (wasRemovalPrevented ||
                combatState == null ||
                creature.Side != CombatSide.Enemy ||
                creature.Monster == null ||
                LilyCharismaSystem.ShouldSkipAfterDeathCharisma(creature) ||
                SilentKillDeathSuppressionPatch.IsSilentKill(creature))
            {
                return;
            }
            __result = ChainAfterDeathAsync(__result, runState, combatState, creature, wasRemovalPrevented);
        }

        private static async Task ChainAfterDeathAsync(
            Task original,
            IRunState runState,
            ICombatState combatState,
            Creature deadCreature,
            bool wasRemovalPrevented)
        {
            await original;
            await LilyCharismaSystem.ResolveInBattleCharismaOnEnemyDeathAsync(
                runState,
                combatState,
                deadCreature,
                wasRemovalPrevented);
        }
    }

    [HarmonyPatch(typeof(AttackCommand), "GetPossibleTargets")]
    internal static class AttackCommandPossibleTargetsPatch
    {
        private static readonly AccessTools.FieldRef<AttackCommand, ICombatState?> CombatStateRef =
            AccessTools.FieldRefAccess<AttackCommand, ICombatState?>("_combatState");

        [HarmonyPostfix]
        private static void Postfix(AttackCommand __instance, ref IReadOnlyList<Creature> __result)
        {
            if (__instance.ModelSource is CardModel ||
                __instance.Attacker?.Monster == null ||
                __instance.IsSingleTargeted)
            {
                return;
            }

            ICombatState? combatState = CombatStateRef(__instance) ?? __instance.Attacker.CombatState;
            if (combatState == null)
            {
                return;
            }
            if (__instance.Attacker.Monster is Lily.Monsters.LilyPhantomComrade phantom &&
                phantom.CurrentChosenTarget is { IsAlive: true, IsHittable: true } chosen)
            {
                __result = new List<Creature> { chosen };
                return;
            }
            if (LilySummonSystem.IsSummonedAlly(__instance.Attacker) ||
                LilySummonSystem.IsPhantomAlly(__instance.Attacker) ||
                __instance.Attacker.Side == CombatSide.Player)
            {
                // 安魂召唤物与旧友幻影作为玩家侧友方攻击时，攻击目标指向存活的敌方
                __result = combatState.HittableEnemies.ToList();
                return;
            }

            if (__instance.Attacker?.Side == CombatSide.Enemy && __instance.TargetSide == CombatSide.Player)
            {
                // 若玩家方场上存在安魂召唤物或旧友幻影，让敌方攻击也同步包含这些友方召唤物（同时保持莉莉本人受击判定独立）
                List<Creature> allies = combatState.Allies
                    .Where(c => LilySummonSystem.IsSummonedAlly(c) || LilySummonSystem.IsPhantomAlly(c))
                    .Where(c => c.IsAlive && c.IsHittable)
                    .ToList();

                if (allies.Count > 0)
                {
                    List<Creature> combined = __result.ToList();
                    foreach (Creature ally in allies)
                    {
                        if (!combined.Contains(ally))
                        {
                            combined.Add(ally);
                        }
                    }
                    __result = combined;
                }
            }
        }
    }

    [HarmonyPatch(typeof(AttackCommand), "ExecuteInternal")]
    internal static class AttackCommandExecutePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(AttackCommand __instance, PlayerChoiceContext? choiceContext, ref Task __result)
        {
            if (!LilyAttackPipeline.ShouldInterceptAttackCommand(__instance))
            {
                return true;
            }
            __result = LilyAttackPipeline.ExecuteCustomAttackCommandAsync(__instance, choiceContext);
            return false;
        }
    }

    [HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.PerformMove))]
    internal static class MonsterPerformMovePatch
    {
        private static readonly System.Threading.AsyncLocal<MonsterModel?> ActivePerformMove = new();
        internal static readonly System.Threading.AsyncLocal<Player?> ActiveAllySpawnerOwner = new();

        [HarmonyPrefix]
        private static bool Prefix(MonsterModel __instance, ref Task __result)
        {
            if (__instance.Creature?.Side == CombatSide.Player)
            {
                __result = ExecuteSummonedAllyMoveAsync(__instance);
                return false;
            }

            if (ActivePerformMove.Value == __instance || __instance.Creature?.Side != CombatSide.Enemy)
            {
                return true;
            }

            __result = RunEnemyMoveWithContextAsync(__instance);
            return false;
        }

        private static async Task RunEnemyMoveWithContextAsync(MonsterModel monster)
        {
            MonsterModel? prev = ActivePerformMove.Value;
            ActivePerformMove.Value = monster;
            using (LilyCombatSourceContext.EnterEnemyAction(monster.Creature))
            {
                try
                {
                    await monster.PerformMove();
                }
                finally
                {
                    ActivePerformMove.Value = prev;
                }
            }
        }

        private static readonly System.Reflection.PropertyInfo? IsPerformingMoveProp =
            AccessTools.Property(typeof(MonsterModel), nameof(MonsterModel.IsPerformingMove));

        private static async Task ExecuteSummonedAllyMoveAsync(MonsterModel monster)
        {
            ICombatState? combatState = monster.CombatState;
            if (combatState == null || monster.Creature.IsDead)
            {
                return;
            }

            await Cmd.CustomScaledWait(0.1f, 0.2f);
            IsPerformingMoveProp?.SetValue(monster, true);
            MoveState move = monster.NextMove;
            IReadOnlyList<Creature> targets = combatState.HittableEnemies.ToList();

            Log.Info($"[Lily Summon] Ally {monster.Id.Entry} performing move {move.Id}");
            // 仅含 StatusIntent 的敌人行动会尝试往目标 Player 牌库塞牌，EscapeIntent 会使友方逃离战斗，均需安全跳过
            bool isPureStatusMove = move.Intents.Count > 0 && move.Intents.All(i => i is MegaCrit.Sts2.Core.MonsterMoves.Intents.StatusIntent);
            bool isEscapeMove = move.Intents.Count > 0 && move.Intents.Any(i => i is MegaCrit.Sts2.Core.MonsterMoves.Intents.EscapeIntent);
            bool hasStatusIntent = move.Intents.Any(i => i is MegaCrit.Sts2.Core.MonsterMoves.Intents.StatusIntent);
            try
            {
                if (isPureStatusMove || isEscapeMove)
                {
                    await Cmd.CustomScaledWait(0.1f, 0.2f);
                }
                else
                {
                    Player? prevSpawner = ActiveAllySpawnerOwner.Value;
                    ActiveAllySpawnerOwner.Value = monster.Creature.PetOwner ?? combatState.Players.FirstOrDefault();
                    try
                    {
                        await move.PerformMove(targets);
                    }
                    catch (Exception ex) when (ex is NullReferenceException or ArgumentNullException)
                    {
                        // 部分敌方行动（如 StatusIntent 塞牌、ThievingHopper.ThieveryMove 窃牌等）直接以 target.Player 访问玩家牌库，目标为敌方怪物时缺乏 Player 上下文，安全跳过剩余步骤
                        Log.Info($"[Lily Summon] Ally {monster.Id.Entry} skipped player-dependent move step ({move.Id}, status={hasStatusIntent}, {ex.GetType().Name}) against enemy target.");
                    }
                    catch (InvalidOperationException ex) when (ex.Message.Contains("Sequence contains no elements", StringComparison.Ordinal))
                    {
                        // 部分群聚型怪物行动（如 TwoTailedRat.CallForBackup）在收尾时假设 Enemies 中仍有同类，安全跳过仅限敌方统计的尾步
                        Log.Info($"[Lily Summon] Ally {monster.Id.Entry} skipped enemy-only post-step ({move.Id}): {ex.Message}");
                    }
                    finally
                    {
                        ActiveAllySpawnerOwner.Value = prevSpawner;
                    }
                }
                monster.MoveStateMachine?.OnMovePerformed(move);
                CombatManager.Instance.History.MonsterPerformedMove(combatState, monster, move, targets);
            }
            finally
            {
                IsPerformingMoveProp?.SetValue(monster, false);
            }

            if (monster.Creature.IsDead && combatState.Allies.Contains(monster.Creature))
            {
                foreach (PowerModel p in monster.Creature.Powers.ToList())
                {
                    await PowerCmd.Remove(p);
                }
                combatState.RemoveCreature(monster.Creature);
            }
            await Cmd.CustomScaledWait(0.1f, 0.3f);
        }
    }

    /// <summary>
    /// 友方召唤怪物（如 Fogmog/LivingFog/Ovicopter/Fabricator/TheObscura/TwoTailedRat）执行衍生召唤时，
    /// 将新生成单位强制改写到玩家方宠物队列并清空敌方 EncounterSlot，防止以敌方槽位生成时因 NCombatRoom.EncounterSlots 缺失崩溃。
    /// </summary>
    [HarmonyPatch(typeof(CombatState), nameof(CombatState.CreateCreature), typeof(MonsterModel), typeof(CombatSide), typeof(string))]
    internal static class AllySpawnerCreateCreaturePatch
    {
        [HarmonyPrefix]
        private static void Prefix(MonsterModel monster, ref CombatSide side, ref string? slot)
        {
            if (MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null && monster != null)
            {
                side = CombatSide.Player;
                slot = null;
            }
        }
    }

    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Add), typeof(Creature))]
    internal static class AllySpawnerCreatureAddPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature creature, ref Task __result)
        {
            if (MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value is Player owner &&
                creature != null &&
                creature.IsMonster &&
                creature.Side == CombatSide.Player &&
                creature.PetOwner == null)
            {
                creature.SlotName = null;
                __result = AddSpawnedAllyMinionAsync(creature, owner);
                return false;
            }
            return true;
        }

        private static async Task AddSpawnedAllyMinionAsync(Creature creature, Player owner)
        {
            LilySummonSystem.MarkAllySpawnedMinion(creature);
            LilySummonSystem.AllyMusicSuppressionDepth.Value++;
            try
            {
                await PlayerCmd.AddPet(creature, owner);
            }
            finally
            {
                LilySummonSystem.AllyMusicSuppressionDepth.Value--;
            }
            if (creature.CombatState != null)
            {
                await LilySummonSystem.PrepareSpawnedAllyPetAsync(creature, creature.CombatState);
            }
            Log.Info($"[Lily Summon] Ally spawner added minion pet {creature.Monster?.Id.Entry} for player {owner.NetId}.");
        }
    }

    /// <summary>
    /// 友方召唤物执行攻击/技能期间，若击杀或伤害敌方怪物并触发敌方自身钩子
    /// （如 异蛙寄生虫 InfestedPower.AfterDeath 分裂 4 只扭动虫），
    /// 暂时清空 ActiveAllySpawnerOwner，防止敌方分裂/受击召唤物被误判为友方衍生随从并强行转到玩家侧。
    /// </summary>
    internal static class EnemyReactionSpawnerSuppressionPatch
    {
        [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeDeath))]
        internal static class BeforeDeathPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Creature creature, out (bool Saved, Player? Owner) __state)
            {
                if (creature?.Side == CombatSide.Enemy && MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null)
                {
                    __state = (true, MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value);
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = null;
                }
                else
                {
                    __state = (false, null);
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer((bool Saved, Player? Owner) __state)
            {
                if (__state.Saved)
                {
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = __state.Owner;
                }
            }
        }

        [HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
        internal static class AfterDeathPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Creature creature, out (bool Saved, Player? Owner) __state)
            {
                if (creature?.Side == CombatSide.Enemy && MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null)
                {
                    __state = (true, MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value);
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = null;
                }
                else
                {
                    __state = (false, null);
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer((bool Saved, Player? Owner) __state)
            {
                if (__state.Saved)
                {
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = __state.Owner;
                }
            }
        }

        [HarmonyPatch(typeof(Hook), nameof(Hook.AfterDamageReceived))]
        internal static class AfterDamageReceivedPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Creature target, out (bool Saved, Player? Owner) __state)
            {
                if (target?.Side == CombatSide.Enemy && MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null)
                {
                    __state = (true, MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value);
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = null;
                }
                else
                {
                    __state = (false, null);
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer((bool Saved, Player? Owner) __state)
            {
                if (__state.Saved)
                {
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = __state.Owner;
                }
            }
        }

        [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCurrentHpChanged))]
        internal static class AfterCurrentHpChangedPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Creature creature, out (bool Saved, Player? Owner) __state)
            {
                if (creature?.Side == CombatSide.Enemy && MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null)
                {
                    __state = (true, MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value);
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = null;
                }
                else
                {
                    __state = (false, null);
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer((bool Saved, Player? Owner) __state)
            {
                if (__state.Saved)
                {
                    MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value = __state.Owner;
                }
            }
        }
    }

    /// <summary>
    /// 友方召唤精英/首领（如 BygoneEffigy.WakeMove、WaterfallGiant、Queen、KnowledgeDemon 等）在非对应房间类型内
    /// 执行招式、入场或退场清理时，屏蔽仅限敌方房间/特定 Boss 音轨的 TriggerEliteSecondPhase / UpdateMusicParameter 调用，
    /// 防止 InvalidOperationException 或 FMOD 参数缺失错误（如 knowledge_demon_progress）。
    /// </summary>
    [HarmonyPatch(typeof(NRunMusicController))]
    internal static class AllyRoomMusicGuardPatch
    {
        private static readonly AccessTools.FieldRef<NRunMusicController, Node?> MusicProxyRef =
            AccessTools.FieldRefAccess<NRunMusicController, Node?>("_proxy");

        private static readonly Dictionary<string, string> BossProgressTrackByParam = new(StringComparer.OrdinalIgnoreCase)
        {
            ["aeonglass_progress"] = "event:/music/act3_boss_aeonglass",
            ["kaiser_crab_progress"] = "event:/music/act2_boss_kaiser_crab",
            ["the_kin_progress"] = "event:/music/act1_boss_the_kin",
            ["knowledge_demon_progress"] = "event:/music/act2_boss_knowledge_demon",
            ["lagavulin_progress"] = "event:/music/act1_b_boss_lagavulin_matriarch",
            ["queen_progress"] = "event:/music/act3_boss_queen",
            ["soulfysh_progress"] = "event:/music/act1_b_boss_soul_fysh",
            ["beckon"] = "event:/music/act1_b_boss_soul_fysh",
            ["test_subject_progress"] = "event:/music/act3_boss_test_subject",
            [TheInsatiable.TheInsatiableTrackName] = "event:/music/act2_boss_the_insatiable",
            ["vantom_progress"] = "event:/music/act1_boss_vantom",
            ["waterfall_giant_progress"] = "event:/music/act1_b_boss_waterfall_giant"
        };

        private static bool ShouldSuppress()
        {
            return MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null ||
                   LilySummonSystem.AllyMusicSuppressionDepth.Value > 0;
        }

        private static bool CanApplyMusicParameter(NRunMusicController controller, string? label)
        {
            if (string.IsNullOrEmpty(label))
            {
                return false;
            }

            Node? proxy = MusicProxyRef(controller);
            if (proxy == null || !GodotObject.IsInstanceValid(proxy))
            {
                return false;
            }

            Variant musicEv = proxy.Get("_musicEv");
            if (musicEv.VariantType == Variant.Type.Nil)
            {
                return false;
            }

            if (BossProgressTrackByParam.TryGetValue(label, out string? requiredTrack))
            {
                string currentTrack = proxy.Get("_currentTrack").AsString();
                if (!string.Equals(currentTrack, requiredTrack, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        [HarmonyPatch(nameof(NRunMusicController.TriggerEliteSecondPhase))]
        [HarmonyPrefix]
        private static bool TriggerEliteSecondPhasePrefix()
        {
            if (ShouldSuppress())
            {
                Log.Info("[Lily Summon] Suppressed TriggerEliteSecondPhase for summoned ally outside elite music context.");
                return false;
            }
            return true;
        }

        [HarmonyPatch(nameof(NRunMusicController.UpdateMusicParameter))]
        [HarmonyPrefix]
        private static bool UpdateMusicParameterPrefix(NRunMusicController __instance, string label)
        {
            if (ShouldSuppress())
            {
                return false;
            }
            return CanApplyMusicParameter(__instance, label);
        }
    }

    /// <summary>
    /// 维持多回合昏沉（LilyDazedPower / LilySentenceDazePower）在回合交替 PrepareForNextTurn 时仍显示为 STUNNED，
    /// 并保留刚掷出的后续招式作为 FollowUpStateId，确保敌人醒来后恢复正确意图。
    /// </summary>
    [HarmonyPatch(typeof(Creature), nameof(Creature.PrepareForNextTurn))]
    internal static class CreaturePrepareForNextTurnDazePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature __instance)
        {
            if (__instance == null || !__instance.IsAlive || __instance.Monster == null || __instance.CombatState == null)
            {
                return;
            }
            if (!__instance.HasPower<LilyDazedPower>() && !__instance.HasPower<LilySentenceDazePower>())
            {
                return;
            }
            if (string.Equals(__instance.Monster.NextMove.Id, "STUNNED", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string? plannedNextMoveId = __instance.Monster.NextMove.Id;
            _ = CreatureCmd.Stun(__instance, plannedNextMoveId);
            NCreature? creatureNode = __instance.GetCreatureNode();
            if (creatureNode != null)
            {
                TaskHelper.RunSafely(creatureNode.RefreshIntents());
            }
        }
    }

    /// <summary>
    /// 在战斗结束 DetachCreatures / 战斗内 RemoveCreature 调用怪物 BeforeRemovedFromRoom() 前，
    /// 对己方召唤物或玩家侧怪物启用音乐参数屏蔽，防止诸如 KnowledgeDemon.BeforeRemovedFromRoom 修改 Boss 音轨参数报错。
    /// </summary>
    [HarmonyPatch(typeof(CombatManager), "RemoveCreature", typeof(Creature), typeof(CombatState))]
    internal static class AllyCreatureRemoveMusicGuardPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Creature? creature, out bool __state)
        {
            __state = creature != null &&
                      creature.IsMonster &&
                      (creature.Side == CombatSide.Player ||
                       LilySummonSystem.IsSummonedAllyOrSpawnedMinion(creature) ||
                       LilySummonSystem.IsPhantomAlly(creature));
            if (__state)
            {
                LilySummonSystem.AllyMusicSuppressionDepth.Value++;
            }
        }

        [HarmonyFinalizer]
        private static void Finalizer(bool __state)
        {
            if (__state)
            {
                LilySummonSystem.AllyMusicSuppressionDepth.Value--;
            }
        }
    }

    /// <summary>
    /// 防止安魂召唤物执行敌方逃跑机制（如 ThievingHopper / FatGremlin）脱离玩家宠物列表并进入 _escapedCreatures。
    /// </summary>
    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Escape))]
    internal static class AllyNoEscapePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature creature, ref Task __result)
        {
            if (LilySummonSystem.IsSummonedAllyOrSpawnedMinion(creature) || LilySummonSystem.IsPhantomAlly(creature))
            {
                Log.Info($"[Lily Summon] Prevented summoned ally {creature.Name} from escaping combat.");
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnEnd))]
    internal static class SummonedAlliesTurnHookPatch
    {
        [HarmonyPostfix]
        private static void Postfix(
            ICombatState combatState,
            CombatSide side,
            IEnumerable<Creature> participants,
            ref Task __result)
        {
            if (side != CombatSide.Player)
            {
                return;
            }
            if (!combatState.Allies.Any(c => LilySummonSystem.IsSummonedAllyOrSpawnedMinion(c) || LilySummonSystem.IsPhantomAlly(c)))
            {
                return;
            }
            __result = ChainAlliedTurnsAsync(__result, combatState);
        }

        private static async Task ChainAlliedTurnsAsync(Task original, ICombatState combatState)
        {
            await original;
            await LilySummonSystem.ExecuteAlliedMonsterTurnsAsync(combatState);
        }
    }

    /// <summary>
    /// 兜底防护：若 StartTurn 的 creaturesStartingTurn 快照中有单位在 BeforeSideTurnStart 中阵亡并被 RemoveCreature(unattach:true) 置空 CombatState，
    /// 避免其后执行 ClearBlock() -> Hook.ShouldClearBlock(null, ...) 在 IterateCombatHookListeners 抛出空引用异常卡死回合循环。
    /// </summary>
    [HarmonyPatch(typeof(Creature), nameof(Creature.AfterTurnStart))]
    internal static class CreatureAfterTurnStartNullCombatGuardPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, ref Task __result)
        {
            if (__instance.CombatState == null)
            {
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PowerCmd), nameof(PowerCmd.Apply),
        typeof(PlayerChoiceContext), typeof(PowerModel), typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel), typeof(bool))]
    internal static class SavingThrowPowerDebuffPatch
    {
        private static bool IsPlayerOnlyPower(PowerModel power)
        {
            return power is MegaCrit.Sts2.Core.Models.Powers.TangledPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.HexPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.RingingPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.ChainsOfBindingPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.SmoggyPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.SurroundedPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.DampenPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.AmnesiaPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.ConfusedPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.NoDrawPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.NoEnergyGainPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.MindRotPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.EnnuiPower ||
                   power is MegaCrit.Sts2.Core.Models.Powers.WasteAwayPower;
        }

        [HarmonyPrefix]
        private static bool Prefix(
            PowerModel power,
            Creature target,
            decimal amount,
            Creature? applier,
            CardModel? cardSource,
            ref Task __result)
        {
            // 非玩家目标（如敌方怪物或召唤随从）没有牌库与卡组状态，不能挂载依赖 Owner.Player.PlayerCombatState 的 debuff（否则 AfterApplied / AfterRemoved 会 NRE 卡死回合）
            if (target.Player == null && IsPlayerOnlyPower(power))
            {
                Log.Info($"[Lily Summon] Skipped player-only power {power.Id.Entry} on non-player target {target.Name}.");
                __result = Task.CompletedTask;
                return false;
            }
            // 友方召唤物执行原版敌方行动期间，屏蔽偷钱/流沙/逃跑等仅限敌方遭遇战的能力挂载（防止偷窃玩家金币或对敌方触发 NRE）
            if (MonsterPerformMovePatch.ActiveAllySpawnerOwner.Value != null &&
                (power is MegaCrit.Sts2.Core.Models.Powers.ThieveryPower or
                    MegaCrit.Sts2.Core.Models.Powers.SwipePower or
                    MegaCrit.Sts2.Core.Models.Powers.EscapeArtistPower or
                    MegaCrit.Sts2.Core.Models.Powers.SandpitPower or
                    MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower))
            {
                Log.Info($"[Lily Summon] Skipped enemy-encounter power {power.Id.Entry} during ally monster move.");
                __result = Task.CompletedTask;
                return false;
            }
            // 若已有可叠加实例，PowerCmd.Apply 会转调 ModifyAmount，统一交由 ModifyAmountPatch 进行一次豁免判定
            if (PowerCmd.FindExistingInstanceForStacking(power, target, applier) != null)
            {
                return true;
            }
            if (LilySavingThrowSystem.TryNegateEnemyDebuff(power, target, amount, applier, cardSource))
            {
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PowerCmd), nameof(PowerCmd.ModifyAmount))]
    internal static class SavingThrowPowerModifyAmountPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(
            PlayerChoiceContext choiceContext,
            PowerModel power,
            decimal offset,
            Creature? applier,
            CardModel? cardSource,
            ref Task<int> __result)
        {
            if (CombatManager.Instance.IsEnding || power.Owner == null)
            {
                return true;
            }
            if (!LilySavingThrowSystem.IsEnemyDebuff(power, offset))
            {
                return true;
            }
            if (LilySavingThrowSystem.TryNegateEnemyDebuff(power, power.Owner, offset, applier, cardSource))
            {
                __result = Task.FromResult(power.Amount);
                return false;
            }
            return true;
        }
    }

    internal static class SavingThrowPileResultHelper
    {
        internal static IReadOnlyList<CardPileAddResult> BuildNegatedResults(
            IEnumerable<CardModel> negatedCards,
            PileType targetPile)
        {
            return negatedCards.Select(c => new CardPileAddResult
            {
                success = false,
                cardAdded = c,
                oldPile = c.Pile,
                targetPile = targetPile,
                modifyingModels = null
            }).ToList();
        }

        internal static async Task<IReadOnlyList<CardPileAddResult>> MergeResultsAsync(
            Task<IReadOnlyList<CardPileAddResult>> innerTask,
            IReadOnlyList<CardPileAddResult> extraNegatedResults)
        {
            IReadOnlyList<CardPileAddResult> inner = await innerTask;
            List<CardPileAddResult> merged = new(inner.Count + extraNegatedResults.Count);
            merged.AddRange(inner);
            merged.AddRange(extraNegatedResults);
            return merged;
        }
    }

    [HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.AddGeneratedCardsToCombat))]
    internal static class SavingThrowGeneratedCardPatch
    {
        internal static readonly ConditionalWeakTable<CardModel, object> CheckedCards = new();

        [HarmonyPrefix]
        private static bool Prefix(
            ref IEnumerable<CardModel> cards,
            PileType newPileType,
            Player? creator,
            ref Task<IReadOnlyList<CardPileAddResult>> __result,
            out IReadOnlyList<CardPileAddResult>? __state)
        {
            __state = null;
            List<CardModel> original = cards.ToList();
            if (original.Count == 0)
            {
                return true;
            }

            List<CardModel> kept = new(original.Count);
            List<CardModel> negated = new();

            foreach (CardModel card in original)
            {
                if (!CheckedCards.TryGetValue(card, out _))
                {
                    CheckedCards.Add(card, new object());
                    if (LilySavingThrowSystem.TryNegateEnemyCardAddition(card, newPileType, creator))
                    {
                        negated.Add(card);
                        continue;
                    }
                }
                kept.Add(card);
            }

            if (negated.Count == 0)
            {
                cards = original;
                return true;
            }

            IReadOnlyList<CardPileAddResult> negatedResults = SavingThrowPileResultHelper.BuildNegatedResults(negated, newPileType);
            if (kept.Count == 0)
            {
                __result = Task.FromResult(negatedResults);
                return false;
            }

            __state = negatedResults;
            cards = kept;
            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(
            IReadOnlyList<CardPileAddResult>? __state,
            ref Task<IReadOnlyList<CardPileAddResult>> __result)
        {
            if (__state != null && __state.Count > 0)
            {
                __result = SavingThrowPileResultHelper.MergeResultsAsync(__result, __state);
            }
        }
    }

    [HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.Add),
        typeof(IEnumerable<CardModel>), typeof(CardPile), typeof(CardPilePosition), typeof(AbstractModel), typeof(bool), typeof(bool))]
    internal static class SavingThrowDirectPileAddPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(
            ref IEnumerable<CardModel> cards,
            CardPile newPile,
            ref Task<IReadOnlyList<CardPileAddResult>> __result,
            out IReadOnlyList<CardPileAddResult>? __state)
        {
            __state = null;
            if (!LilyCombatSourceContext.HasEnemySource)
            {
                return true;
            }

            List<CardModel> original = cards.ToList();
            if (original.Count == 0)
            {
                return true;
            }

            List<CardModel> kept = new(original.Count);
            List<CardModel> negated = new();

            foreach (CardModel card in original)
            {
                if (card.Pile != null ||
                    SavingThrowGeneratedCardPatch.CheckedCards.TryGetValue(card, out _))
                {
                    kept.Add(card);
                    continue;
                }
                SavingThrowGeneratedCardPatch.CheckedCards.Add(card, new object());

                if (LilySavingThrowSystem.TryNegateEnemyCardAddition(card, newPile.Type, explicitCreator: null))
                {
                    negated.Add(card);
                    continue;
                }
                kept.Add(card);
            }

            if (negated.Count == 0)
            {
                cards = original;
                return true;
            }

            IReadOnlyList<CardPileAddResult> negatedResults = SavingThrowPileResultHelper.BuildNegatedResults(negated, newPile.Type);
            if (kept.Count == 0)
            {
                __result = Task.FromResult(negatedResults);
                return false;
            }

            __state = negatedResults;
            cards = kept;
            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(
            IReadOnlyList<CardPileAddResult>? __state,
            ref Task<IReadOnlyList<CardPileAddResult>> __result)
        {
            if (__state != null && __state.Count > 0)
            {
                __result = SavingThrowPileResultHelper.MergeResultsAsync(__result, __state);
            }
        }
    }

    [HarmonyPatch(typeof(CardReward), nameof(CardReward.OnSkipped))]
    internal static class AtlasCedarCardRewardSkippedPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CardReward __instance)
        {
            AtlasCedar.OnPlayerSkippedCardReward(__instance.Player);
        }
    }

    [HarmonyPatch(typeof(Player), "PopulateStartingRelics")]
    internal static class LilyPopulateStartingRelicsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player __instance)
        {
            if (__instance.Character is not Lily.Core.Lily)
            {
                return;
            }
            if (__instance.Relics.OfType<WitheredLily>().FirstOrDefault() is not { KitGranted: false } withered)
            {
                return;
            }
            List<RelicModel> kit = withered.BuildMissingStarterKitRelics(__instance);
            withered.MarkKitGranted();
            foreach (RelicModel relic in kit)
            {
                relic.FloorAddedToDeck = 1;
                MegaCrit.Sts2.Core.Saves.SaveManager.Instance.MarkRelicAsSeen(relic);
                __instance.AddRelicInternal(relic, -1, silent: true);
            }
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
    internal static class CardPlayHealerContextPatch
    {
        [HarmonyPrefix]
        private static void Prefix(CardModel __instance, out IDisposable? __state)
        {
            __state = __instance.Owner?.Character is Lily.Core.Lily
                ? LilyCombatSourceContext.EnterHealer(__instance.Owner)
                : null;
        }

        [HarmonyPostfix]
        private static void Postfix(IDisposable? __state, ref Task __result)
        {
            if (__state != null)
            {
                __result = DisposeAfterAsync(__result, __state);
            }
        }

        private static async Task DisposeAfterAsync(Task original, IDisposable scope)
        {
            try
            {
                await (original ?? Task.CompletedTask);
            }
            finally
            {
                scope.Dispose();
            }
        }
    }

    internal static class SilentKillDeathSuppressionPatch
    {
        private sealed class Scope : IDisposable
        {
            private readonly Creature _creature;
            private bool _disposed;

            public Scope(Creature creature) => _creature = creature;

            public void Dispose()
            {
                if (!_disposed)
                {
                    SilentKillCreatures.Remove(_creature);
                    _disposed = true;
                }
            }
        }

        private static readonly ConditionalWeakTable<Creature, object> SilentKillCreatures = new();

        public static bool IsSilentKill(Creature? creature) =>
            creature != null && SilentKillCreatures.TryGetValue(creature, out _);

        public static IDisposable EnterSilentKill(Creature creature)
        {
            SilentKillCreatures.AddOrUpdate(creature, new object());
            return new Scope(creature);
        }

        [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeDeath))]
        internal static class BeforeDeathPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Creature creature, ref Task __result)
            {
                if (IsSilentKill(creature))
                {
                    __result = Task.CompletedTask;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
        internal static class AfterDeathPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Creature creature, ref Task __result)
            {
                if (IsSilentKill(creature))
                {
                    __result = Task.CompletedTask;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Hook), nameof(Hook.ShouldCreatureBeRemovedFromCombatAfterDeath))]
        internal static class ShouldRemovePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Creature creature, ref bool __result)
            {
                if (IsSilentKill(creature) ||
                    LilySummonSystem.IsSummonedAlly(creature) ||
                    (creature.IsMonster && creature.Side == CombatSide.Player))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }
    }

    /// <summary>
    /// 防止安魂召唤物（如 Infested/SteamEruption/Adaptable/Stock/Surprise）或被静默击杀的单位阻碍战斗结束判定。
    /// </summary>
    [HarmonyPatch(typeof(Hook), nameof(Hook.ShouldStopCombatFromEnding))]
    internal static class ShouldStopCombatFromEndingSummonGuardPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ICombatState combatState, ref bool __result)
        {
            if (!combatState.Players.Any(p => p.Character is Lily.Core.Lily) &&
                !combatState.Allies.Any(c => c.IsMonster))
            {
                return true;
            }

            foreach (AbstractModel item in combatState.IterateHookListeners())
            {
                if (item is PowerModel pm && pm.Owner != null &&
                    (LilySummonSystem.IsSummonedAlly(pm.Owner) ||
                     (pm.Owner.IsMonster && pm.Owner.Side == CombatSide.Player) ||
                     SilentKillDeathSuppressionPatch.IsSilentKill(pm.Owner) ||
                     (pm.Owner.IsDead && !combatState.ContainsCreature(pm.Owner))))
                {
                    continue;
                }
                if (item.ShouldStopCombatFromEnding())
                {
                    __result = true;
                    return false;
                }
            }

            __result = false;
            return false;
        }
    }

    /// <summary>
    /// 莉莉卡池中部分（稀有度, 卡牌类型）组合不足 3 张（例如普通/罕见/稀有攻击各有 2 张），
    /// 在 TheFutureOfPotions 等指定子池抽 3 张奖励卡的事件/机制中自动按实际可用唯一候选数量收束并补充稀有度回退，防止 InvalidOperationException 崩溃。
    /// </summary>
    [HarmonyPatch(typeof(CardFactory))]
    internal static class LilyCardFactoryRewardFallbackPatch
    {
        private static readonly CardRarity[] FallbackPriority =
        {
            CardRarity.Rare,
            CardRarity.Uncommon,
            CardRarity.Common,
            CardRarity.Basic
        };

        [HarmonyPatch(nameof(CardFactory.CreateForReward), typeof(Player), typeof(int), typeof(CardCreationOptions))]
        [HarmonyPrefix]
        private static void CreateForRewardPrefix(Player player, ref int cardCount, ref CardCreationOptions options)
        {
            if (player?.Character is not Lily.Core.Lily || cardCount <= 0)
            {
                return;
            }

            CardCreationOptions effective = Hook.ModifyCardRewardCreationOptions(player.RunState, player, options);
            List<CardModel> candidates = effective
                .GetPossibleCards(player)
                .Where(c => c.IsAllowedInRun(player.RunState))
                .ToList();
            if (effective.RarityOdds == CardRarityOddsType.Uniform)
            {
                candidates = candidates
                    .Where(c => c.Rarity != CardRarity.Basic && c.Rarity != CardRarity.Ancient)
                    .ToList();
            }

            int distinctCount = candidates.Distinct().Count();
            if (distinctCount == 0 && effective.CardPoolFilter != null)
            {
                Log.Warn($"[Lily CardFactory] Reward query produced 0 candidates (odds={effective.RarityOdds}); clearing narrow filter to avoid crash.");
                options = options.WithFilter(_ => true);
                effective = Hook.ModifyCardRewardCreationOptions(player.RunState, player, options);
                candidates = effective
                    .GetPossibleCards(player)
                    .Where(c => c.IsAllowedInRun(player.RunState))
                    .ToList();
                if (effective.RarityOdds == CardRarityOddsType.Uniform)
                {
                    candidates = candidates
                        .Where(c => c.Rarity != CardRarity.Basic && c.Rarity != CardRarity.Ancient)
                        .ToList();
                }
                distinctCount = candidates.Distinct().Count();
            }

            if (distinctCount > 0 && distinctCount < cardCount)
            {
                Log.Info($"[Lily CardFactory] Clamping reward cardCount {cardCount} -> {distinctCount} to fit narrow pool (odds={effective.RarityOdds}).");
                cardCount = distinctCount;
            }
        }

        [HarmonyPatch("RollForRarity", typeof(Player), typeof(CardCreationOptions), typeof(HashSet<CardRarity>))]
        [HarmonyPostfix]
        private static void RollForRarityPostfix(Player player, HashSet<CardRarity> allowedRarities, ref CardRarity __result)
        {
            if (__result == CardRarity.None &&
                player?.Character is Lily.Core.Lily &&
                allowedRarities != null &&
                allowedRarities.Count > 0)
            {
                __result = allowedRarities
                    .OrderByDescending(r => Array.IndexOf(FallbackPriority, r))
                    .First();
            }
        }
    }

    /// <summary>
    /// Bug 9 fix: TheArchitect.DefineDialogues() only populates Dialogue for vanilla characters,
    /// leaving Dialogue == null for Lily. GenerateInitialOptions() guards Dialogue == null,
    /// but WinRun() accesses Dialogue.EndAttackers unconditionally and throws NullReferenceException.
    /// Run the standard attack sequence (ArchitectAttackers.Both) and RunManager.WinRun() when Dialogue is null.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Models.Events.TheArchitect), "WinRun")]
    internal static class TheArchitectNullDialogueWinRunPatch
    {
        private static readonly System.Reflection.PropertyInfo? DialogueProperty =
            AccessTools.Property(typeof(MegaCrit.Sts2.Core.Models.Events.TheArchitect), "Dialogue");

        private static readonly System.Reflection.MethodInfo? AnimPlayerAttackMethod =
            AccessTools.Method(
                typeof(MegaCrit.Sts2.Core.Models.Events.TheArchitect),
                "AnimPlayerAttackIfNecessary",
                new[] { typeof(MegaCrit.Sts2.Core.Entities.Ancients.ArchitectAttackers) });

        private static readonly System.Reflection.MethodInfo? AnimArchitectAttackMethod =
            AccessTools.Method(
                typeof(MegaCrit.Sts2.Core.Models.Events.TheArchitect),
                "AnimArchitectAttackIfNecessary",
                new[] { typeof(MegaCrit.Sts2.Core.Entities.Ancients.ArchitectAttackers) });

        private static readonly System.Reflection.MethodInfo? SetEventStateMethod =
            AccessTools.Method(
                typeof(EventModel),
                "SetEventState",
                new[]
                {
                    typeof(MegaCrit.Sts2.Core.Localization.LocString),
                    typeof(System.Collections.Generic.IEnumerable<MegaCrit.Sts2.Core.Events.EventOption>)
                });

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Events.TheArchitect __instance,
            ref System.Threading.Tasks.Task __result)
        {
            if (__instance.Owner?.Character is not Lily.Core.Lily)
                return true;

            if (WatchForwardRelic.HasWarrant(__instance.Owner))
            {
                __result = Visuals.Eleven.Finish(__instance, () => SetEventStateMethod?.Invoke(
                    __instance, new object[]
                    {
                        new MegaCrit.Sts2.Core.Localization.LocString("ancients", "PROCEED.description"),
                        Array.Empty<MegaCrit.Sts2.Core.Events.EventOption>()
                    }));
                return false;
            }

            if (DialogueProperty?.GetValue(__instance) != null)
                return true;

            Log.Info("[Lily] TheArchitect Dialogue is null for Lily; executing fallback WinRun sequence.");
            __result = WinRunFallbackAsync(__instance);
            return false;
        }

        private static async System.Threading.Tasks.Task WinRunFallbackAsync(
            MegaCrit.Sts2.Core.Models.Events.TheArchitect architect)
        {
            if (MegaCrit.Sts2.Core.Context.LocalContext.IsMe(architect.Owner))
            {
                if (AnimPlayerAttackMethod?.Invoke(
                        architect,
                        new object[] { MegaCrit.Sts2.Core.Entities.Ancients.ArchitectAttackers.Both }) is System.Threading.Tasks.Task playerTask)
                {
                    await playerTask;
                }

                if (AnimArchitectAttackMethod?.Invoke(
                        architect,
                        new object[] { MegaCrit.Sts2.Core.Entities.Ancients.ArchitectAttackers.Both }) is System.Threading.Tasks.Task architectTask)
                {
                    await architectTask;
                }

                await RunManager.Instance.WinRun();
            }

            SetEventStateMethod?.Invoke(
                architect,
                new object[]
                {
                    new MegaCrit.Sts2.Core.Localization.LocString("ancients", "PROCEED.description"),
                    Array.Empty<MegaCrit.Sts2.Core.Events.EventOption>()
                });
        }
    }

    /// <summary>
    /// 1) 防止敌方攻击带 PersonalHivePower 的召唤友方（如 Entomancer）或非 Osty 友方召唤物攻击带 PersonalHivePower 的敌人时，
    /// 因 dealer.Player 为空传入 CreateCard&lt;Dazed&gt;(null) 导致 CardPileCmd.AddGeneratedCardsToCombat 抛出 NRE。
    /// 2) 敌方 PersonalHivePower 在玩家/召唤物回合反塞眩晕牌时补挂敌方行动上下文（CurrentEnemyActor = power.Owner），
    /// 避免豁免检定因缺少来源敌人误用 DC 0 与 adv 0 而几乎必然抵消。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower.AfterDamageReceived))]
    internal static class PersonalHivePowerNullDealerGuardPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower __instance,
            PlayerChoiceContext choiceContext,
            Creature target,
            [HarmonyArgument(2)] DamageResult damageResult,
            ValueProp props,
            ref Creature? dealer,
            CardModel? cardSource,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0)
            {
                return true;
            }
            if (dealer is not Creature d || !props.IsPoweredAttack())
            {
                return true;
            }
            if (d.Player == null)
            {
                if (d.PetOwner?.Creature is Creature petOwnerCreature && petOwnerCreature.Player != null)
                {
                    dealer = petOwnerCreature;
                }
                else
                {
                    __result = Task.CompletedTask;
                    return false;
                }
            }
            if (__instance.Owner?.Side == CombatSide.Enemy && target == __instance.Owner)
            {
                __result = RunWithEnemyContextAsync(__instance, choiceContext, target, damageResult, props, dealer, cardSource);
                return false;
            }
            return true;
        }

        private static async Task RunWithEnemyContextAsync(
            MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower power,
            PlayerChoiceContext choiceContext,
            Creature target,
            DamageResult damageResult,
            ValueProp props,
            Creature dealer,
            CardModel? cardSource)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyAction(power.Owner))
            {
                try
                {
                    await power.AfterDamageReceived(choiceContext, target, damageResult, props, dealer, cardSource);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// 敌方 WitheringPresencePower（永世沙漏）在玩家出牌时反塞 Wither，补挂敌方行动上下文。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.WitheringPresencePower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.WitheringPresencePower.AfterCardPlayed))]
    internal static class WitheringPresencePowerContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.WitheringPresencePower __instance,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0 || __instance.Owner?.Side != CombatSide.Enemy)
            {
                return true;
            }
            __result = RunAsync(__instance, choiceContext, cardPlay);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Powers.WitheringPresencePower power,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyAction(power.Owner))
            {
                try
                {
                    await power.AfterCardPlayed(choiceContext, cardPlay);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// 敌方 VitalSparkPower（感染棱柱）在玩家打出 Tainted 卡牌时施加 TaintedPower（applier=null），补挂敌方行动上下文。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.VitalSparkPower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.VitalSparkPower.AfterCardPlayed))]
    internal static class VitalSparkPowerContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.VitalSparkPower __instance,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0 || __instance.Owner?.Side != CombatSide.Enemy)
            {
                return true;
            }
            __result = RunAsync(__instance, choiceContext, cardPlay);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Powers.VitalSparkPower power,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyAction(power.Owner))
            {
                try
                {
                    await power.AfterCardPlayed(choiceContext, cardPlay);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// 敌方 PainfulStabsPower 在攻击命中时反塞 Wound（creator=null），补挂敌方行动上下文（覆盖非 PerformMove 触发路径）。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.PainfulStabsPower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.PainfulStabsPower.AfterAttack))]
    internal static class PainfulStabsPowerContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.PainfulStabsPower __instance,
            PlayerChoiceContext choiceContext,
            AttackCommand command,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0 || __instance.Owner?.Side != CombatSide.Enemy)
            {
                return true;
            }
            __result = RunAsync(__instance, choiceContext, command);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Powers.PainfulStabsPower power,
            PlayerChoiceContext choiceContext,
            AttackCommand command)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyAction(power.Owner))
            {
                try
                {
                    await power.AfterAttack(choiceContext, command);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// Dread 支配能力 AeonglassDominionPower（永世沙漏）在玩家抽牌前塞 Wither（creator=null），补挂对应 Boss 上下文。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.AeonglassDominionPower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.AeonglassDominionPower.BeforeHandDraw))]
    internal static class AeonglassDominionPowerContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.AeonglassDominionPower __instance,
            Player player,
            PlayerChoiceContext choiceContext,
            ICombatState combatState,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0)
            {
                return true;
            }
            __result = RunAsync(__instance, player, choiceContext, combatState);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Powers.AeonglassDominionPower power,
            Player player,
            PlayerChoiceContext choiceContext,
            ICombatState combatState)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyMonsterContext(ModelDb.Monster<Aeonglass>()))
            {
                try
                {
                    await power.BeforeHandDraw(player, choiceContext, combatState);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// Dread 支配能力 LagavulinMatriarchDominionPower（乐加维林族母）在玩家回合结束降低力量/敏捷（applier=null），补挂对应 Boss 上下文。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.LagavulinMatriarchDominionPower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.LagavulinMatriarchDominionPower.AfterSideTurnEnd))]
    internal static class LagavulinMatriarchDominionPowerContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.LagavulinMatriarchDominionPower __instance,
            PlayerChoiceContext choiceContext,
            CombatSide side,
            IEnumerable<Creature> participants,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0)
            {
                return true;
            }
            __result = RunAsync(__instance, choiceContext, side, participants);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Powers.LagavulinMatriarchDominionPower power,
            PlayerChoiceContext choiceContext,
            CombatSide side,
            IEnumerable<Creature> participants)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyMonsterContext(ModelDb.Monster<LagavulinMatriarch>()))
            {
                try
                {
                    await power.AfterSideTurnEnd(choiceContext, side, participants);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// Dread 支配能力 YouAreMinePower（女王）在玩家第 2 回合开始施加虚弱/易伤/脆弱（applier=null），补挂对应 Boss 上下文。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Powers.YouAreMinePower),
        nameof(MegaCrit.Sts2.Core.Models.Powers.YouAreMinePower.AfterPlayerTurnStart))]
    internal static class YouAreMinePowerContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Powers.YouAreMinePower __instance,
            PlayerChoiceContext choiceContext,
            Player player,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0)
            {
                return true;
            }
            __result = RunAsync(__instance, choiceContext, player);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Powers.YouAreMinePower power,
            PlayerChoiceContext choiceContext,
            Player player)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyMonsterContext(ModelDb.Monster<Queen>()))
            {
                try
                {
                    await power.AfterPlayerTurnStart(choiceContext, player);
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }

    /// <summary>
    /// Dread 支配能力 SoulFyshDominion（灵魂异鱼）在进入战斗时向抽牌堆塞 Beckon（creator=null），补挂对应 Boss 上下文。
    /// </summary>
    [HarmonyPatch(
        typeof(MegaCrit.Sts2.Core.Models.Dread.Dominions.SoulFyshDominion),
        "AfterPlayersEnteredCombat")]
    internal static class SoulFyshDominionContextPatch
    {
        private static readonly System.Threading.AsyncLocal<int> ReentryDepth = new();
        private static readonly System.Reflection.MethodInfo TargetMethod =
            AccessTools.Method(typeof(MegaCrit.Sts2.Core.Models.Dread.Dominions.SoulFyshDominion), "AfterPlayersEnteredCombat")
            ?? throw new MissingMethodException(typeof(MegaCrit.Sts2.Core.Models.Dread.Dominions.SoulFyshDominion).FullName, "AfterPlayersEnteredCombat");

        [HarmonyPrefix]
        private static bool Prefix(
            MegaCrit.Sts2.Core.Models.Dread.Dominions.SoulFyshDominion __instance,
            IReadOnlyList<Player> players,
            ref Task __result)
        {
            if (ReentryDepth.Value > 0)
            {
                return true;
            }
            __result = RunAsync(__instance, players);
            return false;
        }

        private static async Task RunAsync(
            MegaCrit.Sts2.Core.Models.Dread.Dominions.SoulFyshDominion dominion,
            IReadOnlyList<Player> players)
        {
            ReentryDepth.Value++;
            using (LilyCombatSourceContext.EnterEnemyMonsterContext(ModelDb.Monster<SoulFysh>()))
            {
                try
                {
                    if (TargetMethod.Invoke(dominion, new object[] { players }) is Task task)
                    {
                        await task;
                    }
                }
                finally
                {
                    ReentryDepth.Value--;
                }
            }
        }
    }
