using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;
using Lily.Core;
using Lily.Mechanics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 经安魂收服的敌方单位遗物实体（支持多实例堆叠共存，各自保存独立的 `stored_hp`、`max_hp` 与怪物 ID）。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class LilyCapturedEnemyRelic : CustomRelicModel
{
    private string _capturedMonsterIdEntry = string.Empty;
    private string _capturedMonsterName = "Enemy";
    private int _storedHp = 1;
    private int _capturedMaxHp = 1;
    private bool _hasBeenSummonedThisCombat;

    public bool HasBeenSummonedThisCombat
    {
        get => _hasBeenSummonedThisCombat;
        set
        {
            AssertMutable();
            _hasBeenSummonedThisCombat = value;
        }
    }

    public override Task BeforeCombatStart()
    {
        _hasBeenSummonedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _hasBeenSummonedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override bool IsStackable => true;

    public override bool ShowCounter => true;

    public override int DisplayAmount => StoredHp;

    [SavedProperty]
    public string CapturedMonsterIdEntry
    {
        get => _capturedMonsterIdEntry;
        set
        {
            AssertMutable();
            _capturedMonsterIdEntry = value ?? string.Empty;
            LilyMonsterIconCache.Prefetch(_capturedMonsterIdEntry);
            RelicIconChanged();
            SyncDynamicVars();
        }
    }

    [SavedProperty]
    public string CapturedMonsterName
    {
        get => _capturedMonsterName;
        set
        {
            AssertMutable();
            _capturedMonsterName = string.IsNullOrWhiteSpace(value) ? "Enemy" : value;
            SyncDynamicVars();
        }
    }

    [SavedProperty]
    public int StoredHp
    {
        get => _storedHp;
        set
        {
            AssertMutable();
            _storedHp = Math.Max(0, value);
            SyncDynamicVars();
            InvokeDisplayAmountChanged();
        }
    }

    [SavedProperty]
    public int CapturedMaxHp
    {
        get => _capturedMaxHp;
        set
        {
            AssertMutable();
            _capturedMaxHp = Math.Max(1, value);
            if (_storedHp > _capturedMaxHp)
            {
                _storedHp = _capturedMaxHp;
            }
            SyncDynamicVars();
            InvokeDisplayAmountChanged();
        }
    }

    public override LocString Title
    {
        get
        {
            LocString inner = new LocString("relics", base.Id.Entry + ".title");
            inner.Add("EnemyName", ResolveDisplayName());
            if (IsWax)
            {
                LocString waxPrefix = MegaCrit.Sts2.Core.Models.Relics.ToyBox.WaxRelicPrefix;
                waxPrefix.Add("Title", inner);
                return waxPrefix;
            }
            return inner;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new StringVar("EnemyName", "Enemy"),
            new IntVar("StoredHp", 1),
            new IntVar("MaxHp", 1)
        };

    public static LilyCapturedEnemyRelic CreateForEnemy(Creature enemy)
    {
        LilyCapturedEnemyRelic relic = (LilyCapturedEnemyRelic)ModelDb.Relic<LilyCapturedEnemyRelic>().ToMutable();
        int maxHp = Math.Max(1, enemy.MaxHp);
        relic.CapturedMonsterIdEntry = enemy.Monster?.Id.Entry ?? string.Empty;
        relic.CapturedMonsterName = enemy.Name;
        relic.CapturedMaxHp = maxHp;
        relic.StoredHp = maxHp;
        return relic;
    }

    public static LilyCapturedEnemyRelic CreateForMonster(MonsterModel monster)
    {
        ArgumentNullException.ThrowIfNull(monster);
        LilyCapturedEnemyRelic relic = (LilyCapturedEnemyRelic)ModelDb.Relic<LilyCapturedEnemyRelic>().ToMutable();
        int maxHp = Math.Max(1, monster.MaxInitialHp);
        string name = monster.Id.Entry;
        try
        {
            name = monster.Title.GetFormattedText();
        }
        catch
        {
        }
        relic.CapturedMonsterIdEntry = monster.Id.Entry;
        relic.CapturedMonsterName = name;
        relic.CapturedMaxHp = maxHp;
        relic.StoredHp = maxHp;
        return relic;
    }

    public void UpdateStoredHp(int remainingHp)
    {
        StoredHp = Math.Clamp(remainingHp, 0, Math.Max(1, CapturedMaxHp));
        if (Owner != null)
        {
            Flash();
        }
    }

    public bool IsMonsterIconReady => LilyMonsterIconCache.HasCapturedMonsterIcon(_capturedMonsterIdEntry);

    internal bool TryGetDynamicIcons(out Texture2D smallIcon, out Texture2D outlineIcon, out Texture2D bigIcon)
    {
        return LilyMonsterIconCache.TryGetTextures(_capturedMonsterIdEntry, out smallIcon, out outlineIcon, out bigIcon);
    }

    private string ResolveDisplayName()
    {
        MonsterModel? resolved = LilySummonSystem.ResolveMonsterModel(CapturedMonsterIdEntry);
        if (resolved != null)
        {
            try
            {
                return resolved.Title.GetFormattedText();
            }
            catch
            {
            }
        }
        return _capturedMonsterName;
    }

    private void SyncDynamicVars()
    {
        if (DynamicVars.ContainsKey("EnemyName"))
        {
            ((StringVar)DynamicVars["EnemyName"]).StringValue = ResolveDisplayName();
        }
        if (DynamicVars.ContainsKey("StoredHp"))
        {
            DynamicVars["StoredHp"].BaseValue = _storedHp;
        }
        if (DynamicVars.ContainsKey("MaxHp"))
        {
            DynamicVars["MaxHp"].BaseValue = _capturedMaxHp;
        }
    }
}
