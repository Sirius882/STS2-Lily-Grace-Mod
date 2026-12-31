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
    private bool _hasCapturedStats;
    private int _capturedAct;
    private int _capturedAc;
    private int _capturedAttackBonus;
    private int _capturedSaveBonus;
    private int _capturedDcModifier;
    private bool _capturedHasDc;
    private int _capturedAdv;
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

    [SavedProperty]
    public bool HasCapturedStats
    {
        get => _hasCapturedStats;
        set
        {
            AssertMutable();
            _hasCapturedStats = value;
        }
    }

    [SavedProperty]
    public int CapturedAct
    {
        get => _capturedAct;
        set
        {
            AssertMutable();
            _capturedAct = Math.Max(0, value);
        }
    }

    [SavedProperty]
    public int CapturedAc
    {
        get => _capturedAc;
        set
        {
            AssertMutable();
            _capturedAc = value;
        }
    }

    [SavedProperty]
    public int CapturedAttackBonus
    {
        get => _capturedAttackBonus;
        set
        {
            AssertMutable();
            _capturedAttackBonus = value;
        }
    }

    [SavedProperty]
    public int CapturedSaveBonus
    {
        get => _capturedSaveBonus;
        set
        {
            AssertMutable();
            _capturedSaveBonus = value;
        }
    }

    [SavedProperty]
    public int CapturedDcModifier
    {
        get => _capturedDcModifier;
        set
        {
            AssertMutable();
            _capturedDcModifier = value;
        }
    }

    [SavedProperty]
    public bool CapturedHasDc
    {
        get => _capturedHasDc;
        set
        {
            AssertMutable();
            _capturedHasDc = value;
        }
    }

    [SavedProperty]
    public int CapturedAdv
    {
        get => _capturedAdv;
        set
        {
            AssertMutable();
            _capturedAdv = value;
        }
    }

    public void StoreCapturedProfile(LilyCreatureCombatProfile profile, int capturedAct)
    {
        AssertMutable();
        _hasCapturedStats = true;
        _capturedAct = Math.Max(0, capturedAct);
        _capturedAc = profile.ArmorClass;
        _capturedAttackBonus = profile.AttackBonus;
        _capturedSaveBonus = profile.SaveBonus;
        _capturedDcModifier = profile.DcModifier;
        _capturedHasDc = profile.HasDc;
        _capturedAdv = profile.Adv;
    }

    /// <summary>
    /// 解析该安魂遗物召唤物使用的基础属性快照（含收服当时的跨幕补正；兼容未记录快照的旧存档）。
    /// </summary>
    public LilyCreatureCombatProfile ResolveEffectiveProfile()
    {
        MonsterModel? template = LilySummonSystem.ResolveMonsterModel(CapturedMonsterIdEntry);
        LilyCreatureCombatProfile baseProfile = LilyEnemyStatsDatabase.GetProfile(template);
        if (_hasCapturedStats)
        {
            return baseProfile with
            {
                ArmorClass = _capturedAc,
                AttackBonus = _capturedAttackBonus,
                SaveBonus = _capturedSaveBonus,
                DcModifier = _capturedDcModifier,
                HasDc = _capturedHasDc,
                Adv = _capturedAdv
            };
        }
        if (_capturedAct > 0)
        {
            return LilyEnemyStatsDatabase.ApplyCrossActScaling(baseProfile, _capturedAct);
        }
        return baseProfile;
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

    public static LilyCapturedEnemyRelic CreateForEnemy(Creature enemy, int? actNumberOverride = null)
    {
        LilyCapturedEnemyRelic relic = (LilyCapturedEnemyRelic)ModelDb.Relic<LilyCapturedEnemyRelic>().ToMutable();
        int maxHp = Math.Max(1, enemy.MaxHp);
        relic.CapturedMonsterIdEntry = enemy.Monster?.Id.Entry ?? string.Empty;
        relic.CapturedMonsterName = enemy.Name;
        relic.CapturedMaxHp = maxHp;
        relic.StoredHp = maxHp;
        int currentAct = actNumberOverride ?? LilyEnemyStatsDatabase.ResolveCurrentAct(enemy);
        LilyCreatureCombatProfile snapshot = LilyEnemyStatsDatabase.GetProfile(enemy.Monster, currentAct);
        relic.StoreCapturedProfile(snapshot, currentAct);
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
        LilyCreatureCombatProfile baseProfile = LilyEnemyStatsDatabase.GetProfile(monster);
        relic.StoreCapturedProfile(baseProfile, baseProfile.BaseAct ?? 0);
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
