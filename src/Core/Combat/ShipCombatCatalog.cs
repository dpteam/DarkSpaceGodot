using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Combat;

/// <summary>
/// Детерминированный каталог боевых профилей кораблей Dark Space (Phase 0).
/// </summary>
/// <remarks>
/// Содержит четыре класса-архетипа по фракциям лора: Орден Хранителей (фрегат, 3 сектора щита),
/// Синдикат Пустоты (торговец-контрабандист, 4 сектора, сильный ECM), Свободные Кланы
/// (пиратский разведчик, быстрый и хрупкий) и «Око Архитектора» (крейсер, тяжёлый луч).
/// Каталог не зависит от генерации мира и не меняет golden/снимок.
/// </remarks>
public static class ShipCombatCatalog
{
    /// <summary>Версия каталога боевых профилей (для будущих миграций сейва).</summary>
    public const int CatalogVersion = 1;

    /// <summary>Id профиля «Кадило Ордена» (Орден Хранителей).</summary>
    public const string OrderCenserId = "order-censer";

    /// <summary>Id профиля «Тихий барыш» (Синдикат Пустоты).</summary>
    public const string SyndicateQuietId = "syndicate-quiet";

    /// <summary>Id профиля «Ржавый коготь» (Свободные Кланы, пираты).</summary>
    public const string FreeClanRustClawId = "freeclan-rustclaw";

    /// <summary>Id профиля «Око Архитектора» (Архитектор).</summary>
    public const string ArchitectInquisitionId = "architect-inquisition";

    private static readonly IReadOnlyList<ShipCombatProfile> Profiles = BuildProfiles();
    private static readonly Dictionary<string, ShipCombatProfile> Index = BuildIndex(Profiles);

    /// <summary>Все боевые профили каталога (только чтение).</summary>
    public static IReadOnlyList<ShipCombatProfile> All => Profiles;

    /// <summary>Находит профиль по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор профиля.</param>
    public static ShipCombatProfile? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return Index.TryGetValue(id, out ShipCombatProfile? profile) ? profile : null;
    }

    /// <summary>Возвращает профиль по Id.</summary>
    /// <param name="id">Идентификатор профиля.</param>
    /// <exception cref="ArgumentException">Если профиль с таким Id не найден.</exception>
    public static ShipCombatProfile Get(string id)
    {
        if (string.IsNullOrEmpty(id) || !Index.TryGetValue(id, out ShipCombatProfile? profile))
        {
            throw new ArgumentException($"Неизвестный боевой профиль корабля: «{id}».", nameof(id));
        }

        return profile;
    }

    private static Dictionary<string, ShipCombatProfile> BuildIndex(IReadOnlyList<ShipCombatProfile> profiles)
    {
        var index = new Dictionary<string, ShipCombatProfile>(profiles.Count, StringComparer.Ordinal);
        foreach (ShipCombatProfile profile in profiles)
        {
            index.Add(profile.Id, profile);
        }

        return index;
    }

    private static IReadOnlyList<ShipCombatProfile> BuildProfiles()
    {
        var profiles = new[]
        {
            BuildOrderCenser(),
            BuildSyndicateQuiet(),
            BuildFreeClanRustClaw(),
            BuildArchitectInquisition(),
        };

        foreach (ShipCombatProfile profile in profiles)
        {
            profile.Validate();
        }

        return Array.AsReadOnly(profiles);
    }

    private static ShipCombatProfile BuildOrderCenser() => new()
    {
        Id = OrderCenserId,
        Name = "Кадило Ордена",
        Description = "Фрегат Ордена Хранителей: три щитовых сектора, дисциплина огня и луч «Хранителя».",
        ShipClass = ShipType.Frigate,
        Faction = CombatFaction.OrderOfKeepers,
        ThreatRating = 2.1,
        MaxHull = 240.0,
        ArmorMitigation = 0.20,
        ShieldArcCount = 3,
        ShieldCapacityPerArc = 90.0,
        ShieldRegenPerSecond = 5.0,
        ShieldRegenDelaySeconds = 5.0,
        ShieldRegenEnergyPerPoint = 1.6,
        ShieldRegenHeatPerPoint = 0.15,
        PowerPips = 4,
        DefaultEngPips = 1,
        DefaultSysPips = 1,
        DefaultWepPips = 2,
        WepCapacity = 120.0,
        WepRechargePerSecond = 12.0,
        SysCapacity = 100.0,
        SysRechargePerSecond = 10.0,
        EngCapacity = 80.0,
        EngRechargePerSecond = 8.0,
        MaxHeat = 100.0,
        OverheatThreshold = 88.0,
        OverheatLockoutSeconds = 5.0,
        CoolingPerSecond = 14.0,
        EngineHeatPerSecond = 1.2,
        EngineDrainPerSecond = 4.0,
        BaseEvasion = 0.08,
        EvasionPerEngPip = 0.03,
        LockRatePerSecond = 0.7,
        LockDecayPerSecond = 0.5,
        LockConeDegrees = 30.0,
        LockMaxRange = 1500.0,
        EcmDurationSeconds = 4.0,
        EcmCooldownSeconds = 12.0,
        EcmChargesMax = 2,
        Weapons = new[]
        {
            new WeaponBlueprint
            {
                Id = "pulse-censer",
                Name = "Импульс «Кадило»",
                Kind = WeaponKind.PulseLaser,
                Damage = 24.0,
                MinRange = 0.0,
                OptimalRange = 300.0,
                MaxRange = 900.0,
                FiringArcDegrees = 20.0,
                CooldownSeconds = 0.45,
                EnergyCost = 10.0,
                HeatPerUse = 6.0,
                AmmoMax = -1,
                BaseAccuracy = 0.86,
                RangeFalloff = 0.35,
                ShieldBleedFraction = 0.05,
            },
            new WeaponBlueprint
            {
                Id = "beam-keeper",
                Name = "Луч Хранителя",
                Kind = WeaponKind.BeamLaser,
                Damage = 16.0,
                MinRange = 0.0,
                OptimalRange = 250.0,
                MaxRange = 700.0,
                FiringArcDegrees = 12.0,
                CooldownSeconds = 0.5,
                EnergyCost = 9.0,
                HeatPerUse = 4.5,
                AmmoMax = -1,
                BaseAccuracy = 0.94,
                RangeFalloff = 0.30,
                ShieldBleedFraction = 0.10,
            },
            new WeaponBlueprint
            {
                Id = "missile-anathema",
                Name = "Ракета «Анафема»",
                Kind = WeaponKind.MissileLauncher,
                Damage = 95.0,
                MinRange = 100.0,
                OptimalRange = 1400.0,
                MaxRange = 1400.0,
                FiringArcDegrees = 35.0,
                CooldownSeconds = 3.0,
                EnergyCost = 8.0,
                HeatPerUse = 8.0,
                AmmoMax = 4,
                BaseAccuracy = 0.88,
                RangeFalloff = 0.0,
                ShieldBleedFraction = 0.25,
                MissileSpeed = 700.0,
                MissileMinFlightSeconds = 0.6,
            },
        },
    };

    private static ShipCombatProfile BuildSyndicateQuiet() => new()
    {
        Id = SyndicateQuietId,
        Name = "Тихий барыш",
        Description = "Курьер-контрабандист Синдиката Пустоты: четыре сектора щита, три заряда ECM и «Накладная».",
        ShipClass = ShipType.Trader,
        Faction = CombatFaction.VoidSyndicate,
        ThreatRating = 1.8,
        MaxHull = 170.0,
        ArmorMitigation = 0.12,
        ShieldArcCount = 4,
        ShieldCapacityPerArc = 70.0,
        ShieldRegenPerSecond = 5.5,
        ShieldRegenDelaySeconds = 4.5,
        ShieldRegenEnergyPerPoint = 1.4,
        ShieldRegenHeatPerPoint = 0.12,
        PowerPips = 4,
        DefaultEngPips = 2,
        DefaultSysPips = 1,
        DefaultWepPips = 1,
        WepCapacity = 100.0,
        WepRechargePerSecond = 11.0,
        SysCapacity = 90.0,
        SysRechargePerSecond = 9.0,
        EngCapacity = 90.0,
        EngRechargePerSecond = 10.0,
        MaxHeat = 100.0,
        OverheatThreshold = 90.0,
        OverheatLockoutSeconds = 5.0,
        CoolingPerSecond = 15.0,
        EngineHeatPerSecond = 1.0,
        EngineDrainPerSecond = 5.0,
        BaseEvasion = 0.12,
        EvasionPerEngPip = 0.025,
        LockRatePerSecond = 0.6,
        LockDecayPerSecond = 0.6,
        LockConeDegrees = 28.0,
        LockMaxRange = 1400.0,
        EcmDurationSeconds = 5.0,
        EcmCooldownSeconds = 10.0,
        EcmChargesMax = 3,
        Weapons = new[]
        {
            new WeaponBlueprint
            {
                Id = "pulse-commission",
                Name = "Импульс «Комиссия»",
                Kind = WeaponKind.PulseLaser,
                Damage = 18.0,
                MinRange = 0.0,
                OptimalRange = 250.0,
                MaxRange = 800.0,
                FiringArcDegrees = 22.0,
                CooldownSeconds = 0.40,
                EnergyCost = 8.0,
                HeatPerUse = 4.5,
                AmmoMax = -1,
                BaseAccuracy = 0.85,
                RangeFalloff = 0.35,
                ShieldBleedFraction = 0.05,
            },
            new WeaponBlueprint
            {
                Id = "beam-quiet-cargo",
                Name = "Луч «Тихий груз»",
                Kind = WeaponKind.BeamLaser,
                Damage = 13.0,
                MinRange = 0.0,
                OptimalRange = 200.0,
                MaxRange = 650.0,
                FiringArcDegrees = 15.0,
                CooldownSeconds = 0.5,
                EnergyCost = 7.5,
                HeatPerUse = 3.5,
                AmmoMax = -1,
                BaseAccuracy = 0.93,
                RangeFalloff = 0.30,
                ShieldBleedFraction = 0.10,
            },
            new WeaponBlueprint
            {
                Id = "missile-invoice",
                Name = "Ракета «Накладная»",
                Kind = WeaponKind.MissileLauncher,
                Damage = 70.0,
                MinRange = 80.0,
                OptimalRange = 1300.0,
                MaxRange = 1300.0,
                FiringArcDegrees = 32.0,
                CooldownSeconds = 2.5,
                EnergyCost = 6.0,
                HeatPerUse = 6.0,
                AmmoMax = 6,
                BaseAccuracy = 0.86,
                RangeFalloff = 0.0,
                ShieldBleedFraction = 0.20,
                MissileSpeed = 750.0,
                MissileMinFlightSeconds = 0.5,
            },
        },
    };

    private static ShipCombatProfile BuildFreeClanRustClaw() => new()
    {
        Id = FreeClanRustClawId,
        Name = "Ржавый коготь",
        Description = "Пиратский разведчик Свободных Кланов: два импульсных банка, «Абордаж» и высокая уклончивость.",
        ShipClass = ShipType.Scout,
        Faction = CombatFaction.FreeClans,
        ThreatRating = 1.3,
        MaxHull = 120.0,
        ArmorMitigation = 0.08,
        ShieldArcCount = 4,
        ShieldCapacityPerArc = 45.0,
        ShieldRegenPerSecond = 4.5,
        ShieldRegenDelaySeconds = 4.0,
        ShieldRegenEnergyPerPoint = 1.3,
        ShieldRegenHeatPerPoint = 0.1,
        PowerPips = 4,
        DefaultEngPips = 1,
        DefaultSysPips = 1,
        DefaultWepPips = 2,
        WepCapacity = 90.0,
        WepRechargePerSecond = 13.0,
        SysCapacity = 70.0,
        SysRechargePerSecond = 8.0,
        EngCapacity = 85.0,
        EngRechargePerSecond = 10.0,
        MaxHeat = 100.0,
        OverheatThreshold = 86.0,
        OverheatLockoutSeconds = 4.5,
        CoolingPerSecond = 13.5,
        EngineHeatPerSecond = 1.4,
        EngineDrainPerSecond = 4.0,
        BaseEvasion = 0.16,
        EvasionPerEngPip = 0.03,
        LockRatePerSecond = 0.8,
        LockDecayPerSecond = 0.7,
        LockConeDegrees = 32.0,
        LockMaxRange = 1200.0,
        EcmDurationSeconds = 3.0,
        EcmCooldownSeconds = 14.0,
        EcmChargesMax = 1,
        Weapons = new[]
        {
            new WeaponBlueprint
            {
                Id = "pulse-tithe",
                Name = "Импульс «Десятина»",
                Kind = WeaponKind.PulseLaser,
                Damage = 20.0,
                MinRange = 0.0,
                OptimalRange = 200.0,
                MaxRange = 750.0,
                FiringArcDegrees = 24.0,
                CooldownSeconds = 0.38,
                EnergyCost = 8.0,
                HeatPerUse = 6.5,
                AmmoMax = -1,
                BaseAccuracy = 0.82,
                RangeFalloff = 0.40,
                ShieldBleedFraction = 0.05,
            },
            new WeaponBlueprint
            {
                Id = "pulse-scrap",
                Name = "Импульс «Металлолом»",
                Kind = WeaponKind.PulseLaser,
                Damage = 12.0,
                MinRange = 0.0,
                OptimalRange = 150.0,
                MaxRange = 600.0,
                FiringArcDegrees = 26.0,
                CooldownSeconds = 0.32,
                EnergyCost = 5.0,
                HeatPerUse = 4.0,
                AmmoMax = -1,
                BaseAccuracy = 0.80,
                RangeFalloff = 0.45,
                ShieldBleedFraction = 0.05,
            },
            new WeaponBlueprint
            {
                Id = "missile-boarding",
                Name = "Ракета «Абордаж»",
                Kind = WeaponKind.MissileLauncher,
                Damage = 80.0,
                MinRange = 80.0,
                OptimalRange = 1100.0,
                MaxRange = 1100.0,
                FiringArcDegrees = 34.0,
                CooldownSeconds = 2.2,
                EnergyCost = 5.0,
                HeatPerUse = 7.0,
                AmmoMax = 3,
                BaseAccuracy = 0.84,
                RangeFalloff = 0.0,
                ShieldBleedFraction = 0.30,
                MissileSpeed = 650.0,
                MissileMinFlightSeconds = 0.5,
            },
        },
    };

    private static ShipCombatProfile BuildArchitectInquisition() => new()
    {
        Id = ArchitectInquisitionId,
        Name = "Око Архитектора",
        Description = "Крейсер «Архитектора-16»: тяжёлая броня, «Луч Отладки» и «Автоответчик» для очереди на приём.",
        ShipClass = ShipType.Cruiser,
        Faction = CombatFaction.Architect,
        ThreatRating = 3.2,
        MaxHull = 360.0,
        ArmorMitigation = 0.30,
        ShieldArcCount = 4,
        ShieldCapacityPerArc = 110.0,
        ShieldRegenPerSecond = 6.5,
        ShieldRegenDelaySeconds = 5.5,
        ShieldRegenEnergyPerPoint = 1.8,
        ShieldRegenHeatPerPoint = 0.18,
        PowerPips = 4,
        DefaultEngPips = 1,
        DefaultSysPips = 1,
        DefaultWepPips = 2,
        WepCapacity = 140.0,
        WepRechargePerSecond = 13.0,
        SysCapacity = 130.0,
        SysRechargePerSecond = 12.0,
        EngCapacity = 80.0,
        EngRechargePerSecond = 7.0,
        MaxHeat = 100.0,
        OverheatThreshold = 90.0,
        OverheatLockoutSeconds = 6.0,
        CoolingPerSecond = 16.0,
        EngineHeatPerSecond = 1.0,
        EngineDrainPerSecond = 3.0,
        BaseEvasion = 0.04,
        EvasionPerEngPip = 0.02,
        LockRatePerSecond = 0.85,
        LockDecayPerSecond = 0.4,
        LockConeDegrees = 26.0,
        LockMaxRange = 1800.0,
        EcmDurationSeconds = 4.0,
        EcmCooldownSeconds = 15.0,
        EcmChargesMax = 2,
        Weapons = new[]
        {
            new WeaponBlueprint
            {
                Id = "beam-debug",
                Name = "Луч Отладки",
                Kind = WeaponKind.BeamLaser,
                Damage = 22.0,
                MinRange = 0.0,
                OptimalRange = 350.0,
                MaxRange = 1000.0,
                FiringArcDegrees = 10.0,
                CooldownSeconds = 0.6,
                EnergyCost = 11.0,
                HeatPerUse = 5.5,
                AmmoMax = -1,
                BaseAccuracy = 0.96,
                RangeFalloff = 0.25,
                ShieldBleedFraction = 0.10,
            },
            new WeaponBlueprint
            {
                Id = "pulse-autoresponder",
                Name = "Импульс «Автоответчик»",
                Kind = WeaponKind.PulseLaser,
                Damage = 28.0,
                MinRange = 0.0,
                OptimalRange = 350.0,
                MaxRange = 1100.0,
                FiringArcDegrees = 16.0,
                CooldownSeconds = 0.50,
                EnergyCost = 12.0,
                HeatPerUse = 7.0,
                AmmoMax = -1,
                BaseAccuracy = 0.90,
                RangeFalloff = 0.30,
                ShieldBleedFraction = 0.05,
            },
            new WeaponBlueprint
            {
                Id = "missile-catechism",
                Name = "Ракета «Катехизис»",
                Kind = WeaponKind.MissileLauncher,
                Damage = 110.0,
                MinRange = 120.0,
                OptimalRange = 1600.0,
                MaxRange = 1600.0,
                FiringArcDegrees = 30.0,
                CooldownSeconds = 3.5,
                EnergyCost = 10.0,
                HeatPerUse = 9.0,
                AmmoMax = 3,
                BaseAccuracy = 0.90,
                RangeFalloff = 0.0,
                ShieldBleedFraction = 0.25,
                MissileSpeed = 800.0,
                MissileMinFlightSeconds = 0.7,
            },
        },
    };
}
