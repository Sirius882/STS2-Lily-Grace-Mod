using System;
using System.Collections.Generic;
using System.Linq;
using Lily.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Core;

/// <summary>
/// 莉莉未完待续内容的可扩展注册中心（用于隔离缺失的策划文档：专有卡牌.md / 大西洋雪松遗物.md / 美术资源等）。
/// Central extensibility registry leaving clean attachment points for incomplete design specs
/// (`专有卡牌.md`, `大西洋雪松遗物.md`, character art/animations, and external monster stat packs).
/// </summary>
public static class LilyContentRegistry
{
    private static readonly List<Func<Player, IEnumerable<RelicModel>>> AtlasCedarRelicProviders = new();
    private static Func<IEnumerable<CardModel>>? _startingDeckProvider;

    /// <summary>
    /// 覆盖默认初始卡组（待 专有卡牌.md 补全后由卡牌模块注入）。
    /// Overrides the starter deck once `专有卡牌.md` defines Lily's exclusive cards.
    /// </summary>
    public static void RegisterStartingDeckProvider(Func<IEnumerable<CardModel>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _startingDeckProvider = provider;
    }

    /// <summary>
    /// 获取当前初始卡组（对应 角色基础.md：Strike*2, Defend*2, Smell*1, Recover*1, Surprise Strike*1, Sleepy Perfume*1）。
    /// </summary>
    public static IEnumerable<CardModel> GetStartingDeck()
    {
        if (_startingDeckProvider != null)
        {
            return _startingDeckProvider();
        }

        return new CardModel[]
        {
            ModelDb.Card<LilyStrike>(),
            ModelDb.Card<LilyStrike>(),
            ModelDb.Card<LilyDefend>(),
            ModelDb.Card<LilyDefend>(),
            ModelDb.Card<LilySmell>(),
            ModelDb.Card<LilyRecover>(),
            ModelDb.Card<LilySurpriseStrike>(),
            ModelDb.Card<LilySleepyPerfume>()
        };
    }

    /// <summary>
    /// 向大西洋雪松专属池注册遗物类型（供 策划/莉莉/大西洋雪松遗物.md 后续填入）。
    /// Registers a relic type into Atlas Cedar's dedicated selection pool.
    /// </summary>
    public static void RegisterAtlasCedarRelic<TRelic>() where TRelic : RelicModel
    {
        AtlasCedarRelicProviders.Add(_ => new[] { ModelDb.Relic<TRelic>() });
    }

    /// <summary>
    /// 向大西洋雪松专属池注册自定义候选提供器。
    /// Registers a custom dynamic relic provider for Atlas Cedar.
    /// </summary>
    public static void RegisterAtlasCedarProvider(Func<Player, IEnumerable<RelicModel>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        AtlasCedarRelicProviders.Add(provider);
    }

    /// <summary>
    /// 查询玩家当前可从大西洋雪松专属池中选取的所有遗物（去重且排除已拥有的不可堆叠遗物）。
    /// Queries available relics currently registered in Atlas Cedar's pool for the given player.
    /// </summary>
    public static IReadOnlyList<RelicModel> GetAvailableAtlasCedarRelics(Player player)
    {
        List<RelicModel> candidates = new();
        HashSet<ModelId> seen = new();
        foreach (Func<Player, IEnumerable<RelicModel>> provider in AtlasCedarRelicProviders)
        {
            foreach (RelicModel relic in provider(player))
            {
                if (!seen.Add(relic.Id))
                {
                    continue;
                }
                if (!relic.IsStackable && player.Relics.Any(r => r.Id == relic.Id))
                {
                    continue;
                }
                candidates.Add(relic);
            }
        }
        return candidates;
    }

    /// <summary>
    /// 是否已配置至少一件大西洋雪松专属遗物。
    /// </summary>
    public static bool HasAtlasCedarPoolEntries => AtlasCedarRelicProviders.Count > 0;
}
