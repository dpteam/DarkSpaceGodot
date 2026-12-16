using System;
using System.Collections.Generic;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Shipyard;

/// <summary>
/// Детерминированный каталог модулей, палитр и эмблем-глифов редактора кораблей Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые данные без внешних ассетов и случайности. Все идентификаторы — стабильные
/// ASCII-строки, пригодные для JSON-сейва и будущей сетевой синхронизации.
/// </para>
/// <para>
/// Корпуса ссылаются на базовые боевые профили <see cref="ShipCombatCatalog"/>, поэтому
/// производные щиты/энергия/тепло совместимы с <c>DarkSpace.Core.Combat</c> без дублирования
/// баланса. Каталог не зависит от генерации мира и не меняет golden/снимок.
/// </para>
/// </remarks>
public static class ShipyardCatalog
{
    /// <summary>Версия каталога модулей (для будущих миграций сейва).</summary>
    public const int CatalogVersion = 1;

    /// <summary>Id лёгкого корпуса «Воробей» (разведчик).</summary>
    public const string ScoutHullId = "hull-sparrow";

    /// <summary>Id корпуса по умолчанию «Смена» (торговец/эталон).</summary>
    public const string DefaultHullId = "hull-shuttle";

    /// <summary>Id корпуса «Кадило» (фрегат).</summary>
    public const string FrigateHullId = "hull-frigate";

    /// <summary>Id корпуса «Око» (крейсер).</summary>
    public const string CruiserHullId = "hull-cruiser";

    /// <summary>Id базовой кабины «Будка» (по умолчанию).</summary>
    public const string DefaultCabinId = "cabin-basic";

    /// <summary>Id бронированной кабины «Бронебудка».</summary>
    public const string ArmoredCabinId = "cabin-armored";

    /// <summary>Id панорамной кабины «Панорама».</summary>
    public const string PanoramicCabinId = "cabin-panoramic";

    /// <summary>Id лёгкого двигателя «Комар».</summary>
    public const string LightEngineId = "engine-sipper";

    /// <summary>Id эталонного двигателя «Змей» (по умолчанию).</summary>
    public const string DefaultEngineId = "engine-kite";

    /// <summary>Id тяжёлого двигателя «Горнило».</summary>
    public const string HeavyEngineId = "engine-hearth";

    /// <summary>Id базовых крыльев «Обрубки» (по умолчанию).</summary>
    public const string DefaultWingsId = "wings-stub";

    /// <summary>Id стреловидных крыльев «Стреловидные».</summary>
    public const string SweptWingsId = "wings-swept";

    /// <summary>Id усиленных крыльев «Усиленные».</summary>
    public const string BracedWingsId = "wings-braced";

    /// <summary>Id векторных крыльев «Векторные».</summary>
    public const string VectorWingsId = "wings-vector";

    /// <summary>Id грузового контейнера.</summary>
    public const string CargoPodId = "util-cargo-pod";

    /// <summary>Id подвесного топливного бака.</summary>
    public const string FuelTankId = "util-fuel-tank";

    /// <summary>Id сканера «Око».</summary>
    public const string ScannerId = "util-scanner";

    /// <summary>Id щитового эмиттера.</summary>
    public const string ShieldEmitterId = "util-shield";

    /// <summary>Id импульсного лазера «Плазма».</summary>
    public const string PulseLaserId = "util-pulse-laser";

    /// <summary>Id режущего луча «Резец».</summary>
    public const string BeamCutterId = "util-beam-cutter";

    /// <summary>Id буксирного захвата.</summary>
    public const string TugClampId = "util-tug-clamp";

    /// <summary>Id буровой навески.</summary>
    public const string DrillRigId = "util-drill-rig";

    /// <summary>Id палитры по умолчанию «Пепел».</summary>
    public const string DefaultPaletteId = "palette-ash";

    /// <summary>Id палитры «Ржавчина».</summary>
    public const string RustPaletteId = "palette-rust";

    /// <summary>Id палитры «Лёд».</summary>
    public const string IcePaletteId = "palette-ice";

    /// <summary>Id палитры «Угли».</summary>
    public const string EmberPaletteId = "palette-ember";

    /// <summary>Id эмблемы по умолчанию «Печать Архитектора».</summary>
    public const string DefaultEmblemId = "emblem-arch";

    /// <summary>Id эмблемы «Знак Ордена».</summary>
    public const string OrderEmblemId = "emblem-order";

    /// <summary>Id эмблемы «Узел Синдиката».</summary>
    public const string SyndicateEmblemId = "emblem-syndicate";

    /// <summary>Id эмблемы «Коготь Кланов».</summary>
    public const string ClansEmblemId = "emblem-clans";

    private static readonly string[] AllHullIds =
    {
        ScoutHullId,
        DefaultHullId,
        FrigateHullId,
        CruiserHullId,
    };

    private static readonly string[] ScoutAndTraderHulls = { ScoutHullId, DefaultHullId };

    private static readonly string[] ScoutTraderFrigateHulls = { ScoutHullId, DefaultHullId, FrigateHullId };

    private static readonly string[] TraderFrigateCruiserHulls = { DefaultHullId, FrigateHullId, CruiserHullId };

    private static readonly string[] FrigateCruiserHulls = { FrigateHullId, CruiserHullId };

    private static readonly string[] ScoutFrigateCruiserHulls = { ScoutHullId, FrigateHullId, CruiserHullId };

    private static readonly IReadOnlyList<HullModule> HullsValue = BuildHulls();
    private static readonly IReadOnlyList<CabinModule> CabinsValue = BuildCabins();
    private static readonly IReadOnlyList<EngineModule> EnginesValue = BuildEngines();
    private static readonly IReadOnlyList<WingsModule> WingsValue = BuildWings();
    private static readonly IReadOnlyList<UtilityModule> UtilitiesValue = BuildUtilities();
    private static readonly IReadOnlyList<PaintPalette> PalettesValue = BuildPalettes();
    private static readonly IReadOnlyList<EmblemGlyph> EmblemsValue = BuildEmblems();
    private static readonly IReadOnlyList<ShipModule> AllModulesValue = BuildAllModules();
    private static readonly Dictionary<string, ShipModule> ModulesByIdValue = BuildModuleIndex(AllModulesValue);
    private static readonly Dictionary<string, PaintPalette> PalettesByIdValue = BuildPaletteIndex(PalettesValue);
    private static readonly Dictionary<string, EmblemGlyph> EmblemsByIdValue = BuildEmblemIndex(EmblemsValue);

    /// <summary>Все корпуса каталога (4 класса).</summary>
    public static IReadOnlyList<HullModule> Hulls => HullsValue;

    /// <summary>Все кабины каталога.</summary>
    public static IReadOnlyList<CabinModule> Cabins => CabinsValue;

    /// <summary>Все двигатели каталога.</summary>
    public static IReadOnlyList<EngineModule> Engines => EnginesValue;

    /// <summary>Все крылья каталога.</summary>
    public static IReadOnlyList<WingsModule> Wings => WingsValue;

    /// <summary>Всё навесное оборудование каталога.</summary>
    public static IReadOnlyList<UtilityModule> Utilities => UtilitiesValue;

    /// <summary>Все модули одним списком (корпуса, кабины, двигатели, крылья, оборудование).</summary>
    public static IReadOnlyList<ShipModule> AllModules => AllModulesValue;

    /// <summary>Все палитры окраски.</summary>
    public static IReadOnlyList<PaintPalette> Palettes => PalettesValue;

    /// <summary>Все эмблемы-глифы.</summary>
    public static IReadOnlyList<EmblemGlyph> Emblems => EmblemsValue;

    /// <summary>Индекс всех модулей по Id (ordinal).</summary>
    public static IReadOnlyDictionary<string, ShipModule> ModulesById => ModulesByIdValue;

    /// <summary>Индекс палитр по Id (ordinal).</summary>
    public static IReadOnlyDictionary<string, PaintPalette> PalettesById => PalettesByIdValue;

    /// <summary>Индекс эмблем по Id (ordinal).</summary>
    public static IReadOnlyDictionary<string, EmblemGlyph> EmblemsById => EmblemsByIdValue;

    /// <summary>Находит модуль любого типа по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор модуля.</param>
    public static ShipModule? FindModule(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return ModulesByIdValue.TryGetValue(id, out ShipModule? module) ? module : null;
    }

    /// <summary>Находит корпус по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор корпуса.</param>
    public static HullModule? FindHull(string? id) => FindModule(id) as HullModule;

    /// <summary>Находит кабину по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор кабины.</param>
    public static CabinModule? FindCabin(string? id) => FindModule(id) as CabinModule;

    /// <summary>Находит двигатель по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор двигателя.</param>
    public static EngineModule? FindEngine(string? id) => FindModule(id) as EngineModule;

    /// <summary>Находит крылья по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор крыльев.</param>
    public static WingsModule? FindWings(string? id) => FindModule(id) as WingsModule;

    /// <summary>Находит навесной модуль по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор модуля.</param>
    public static UtilityModule? FindUtility(string? id) => FindModule(id) as UtilityModule;

    /// <summary>Находит палитру по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор палитры.</param>
    public static PaintPalette? FindPalette(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return PalettesByIdValue.TryGetValue(id, out PaintPalette? palette) ? palette : null;
    }

    /// <summary>Находит эмблему по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор эмблемы.</param>
    public static EmblemGlyph? FindEmblem(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return EmblemsByIdValue.TryGetValue(id, out EmblemGlyph? emblem) ? emblem : null;
    }

    /// <summary>Возвращает двигатель по умолчанию, совместимый с указанным корпусом.</summary>
    /// <param name="hullId">Идентификатор корпуса.</param>
    /// <returns>Id двигателя; для неизвестного корпуса — <see cref="DefaultEngineId"/>.</returns>
    public static string DefaultEngineForHull(string? hullId)
        => string.Equals(hullId, CruiserHullId, StringComparison.Ordinal) ? HeavyEngineId : DefaultEngineId;

    /// <summary>Проверяет, совместим ли модуль с корпусом по списку совместимости.</summary>
    /// <param name="module">Модуль.</param>
    /// <param name="hull">Корпус.</param>
    public static bool IsCompatibleWithHull(ShipModule module, HullModule hull)
    {
        if (module is HullModule)
        {
            return string.Equals(module.Id, hull.Id, StringComparison.Ordinal);
        }

        if (module is UtilityModule utility)
        {
            bool maskAllowed = (hull.AllowedUtilityKinds & ShipyardRules.MaskOf(utility.Kind)) != 0;
            if (!maskAllowed)
            {
                return false;
            }
        }

        if (module.CompatibleHullIds.Count == 0)
        {
            return true;
        }

        for (int i = 0; i < module.CompatibleHullIds.Count; i++)
        {
            if (string.Equals(module.CompatibleHullIds[i], hull.Id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<ShipModule> BuildAllModules()
    {
        var modules = new List<ShipModule>(
            HullsValue.Count + CabinsValue.Count + EnginesValue.Count + WingsValue.Count + UtilitiesValue.Count);
        modules.AddRange(HullsValue);
        modules.AddRange(CabinsValue);
        modules.AddRange(EnginesValue);
        modules.AddRange(WingsValue);
        modules.AddRange(UtilitiesValue);
        return modules.AsReadOnly();
    }

    private static Dictionary<string, ShipModule> BuildModuleIndex(IReadOnlyList<ShipModule> modules)
    {
        var index = new Dictionary<string, ShipModule>(modules.Count, StringComparer.Ordinal);
        foreach (ShipModule module in modules)
        {
            module.Validate();
            if (!index.TryAdd(module.Id, module))
            {
                throw new InvalidOperationException($"В каталоге кораблей повторяется Id модуля «{module.Id}».");
            }
        }

        foreach (ShipModule module in modules)
        {
            for (int i = 0; i < module.CompatibleHullIds.Count; i++)
            {
                string hullId = module.CompatibleHullIds[i];
                if (!index.TryGetValue(hullId, out ShipModule? hull) || hull is not HullModule)
                {
                    throw new InvalidOperationException(
                        $"Модуль «{module.Id}» ссылается на неизвестный корпус «{hullId}».");
                }
            }
        }

        return index;
    }

    private static Dictionary<string, PaintPalette> BuildPaletteIndex(IReadOnlyList<PaintPalette> palettes)
    {
        var index = new Dictionary<string, PaintPalette>(palettes.Count, StringComparer.Ordinal);
        foreach (PaintPalette palette in palettes)
        {
            palette.Validate();
            if (!index.TryAdd(palette.Id, palette))
            {
                throw new InvalidOperationException($"В каталоге палитр повторяется Id «{palette.Id}».");
            }
        }

        return index;
    }

    private static Dictionary<string, EmblemGlyph> BuildEmblemIndex(IReadOnlyList<EmblemGlyph> emblems)
    {
        var index = new Dictionary<string, EmblemGlyph>(emblems.Count, StringComparer.Ordinal);
        foreach (EmblemGlyph emblem in emblems)
        {
            emblem.Validate();
            if (!index.TryAdd(emblem.Id, emblem))
            {
                throw new InvalidOperationException($"В каталоге эмблем повторяется Id «{emblem.Id}».");
            }
        }

        return index;
    }

    private static IReadOnlyList<HullModule> BuildHulls()
    {
        var hulls = new[]
        {
            new HullModule
            {
                Id = ScoutHullId,
                Name = "«Воробей»",
                Description = "Лёгкое шасси разведчика: быстрый разгон и острый руль, но мало слотов и тонкая броня.",
                Cost = 1400.0,
                DryMass = 10.0,
                ShipClass = ShipType.Scout,
                CombatProfileId = ShipCombatCatalog.FreeClanRustClawId,
                UtilitySlots = 2,
                MaxDryMass = 40.0,
                MaxCost = 12000.0,
                BaseCargoCapacity = 18,
                BaseFuelCapacity = 30.0,
                SpeedMultiplier = 1.15,
                ManeuverMultiplier = 1.20,
                StabilityMultiplier = 0.95,
                AllowedUtilityKinds = UtilityKindMask.Cargo | UtilityKindMask.FuelTank | UtilityKindMask.Scanner
                    | UtilityKindMask.Shield | UtilityKindMask.Weapon,
            },
            new HullModule
            {
                Id = DefaultHullId,
                Name = "«Смена»",
                Description = "Эталонное шасси торговца: вместительный трюм, ровные характеристики и четыре слота.",
                Cost = 4200.0,
                DryMass = 26.0,
                ShipClass = ShipType.Trader,
                CombatProfileId = ShipCombatCatalog.SyndicateQuietId,
                UtilitySlots = 4,
                MaxDryMass = 72.0,
                MaxCost = 14000.0,
                BaseCargoCapacity = 50,
                BaseFuelCapacity = 50.0,
                SpeedMultiplier = 1.0,
                ManeuverMultiplier = 1.0,
                StabilityMultiplier = 1.0,
                AllowedUtilityKinds = UtilityKindMask.Cargo | UtilityKindMask.FuelTank | UtilityKindMask.Scanner
                    | UtilityKindMask.Shield | UtilityKindMask.Tug | UtilityKindMask.Drill,
            },
            new HullModule
            {
                Id = FrigateHullId,
                Name = "«Кадило»",
                Description = "Фрегат: броня, щиты и оружейные слоты; требует тяжёлого двигателя для боевого хода.",
                Cost = 7000.0,
                DryMass = 34.0,
                ShipClass = ShipType.Frigate,
                CombatProfileId = ShipCombatCatalog.OrderCenserId,
                UtilitySlots = 4,
                MaxDryMass = 110.0,
                MaxCost = 24000.0,
                BaseCargoCapacity = 25,
                BaseFuelCapacity = 60.0,
                SpeedMultiplier = 0.92,
                ManeuverMultiplier = 0.88,
                StabilityMultiplier = 1.15,
                AllowedUtilityKinds = UtilityKindMask.Cargo | UtilityKindMask.FuelTank | UtilityKindMask.Scanner
                    | UtilityKindMask.Shield | UtilityKindMask.Weapon,
            },
            new HullModule
            {
                Id = CruiserHullId,
                Name = "«Око»",
                Description = "Тяжёлый крейсер «Архитектора-16»: пять слотов, максимальная масса и все виды навески.",
                Cost = 11000.0,
                DryMass = 48.0,
                ShipClass = ShipType.Cruiser,
                CombatProfileId = ShipCombatCatalog.ArchitectInquisitionId,
                UtilitySlots = 5,
                MaxDryMass = 170.0,
                MaxCost = 40000.0,
                BaseCargoCapacity = 30,
                BaseFuelCapacity = 80.0,
                SpeedMultiplier = 0.82,
                ManeuverMultiplier = 0.72,
                StabilityMultiplier = 1.30,
                AllowedUtilityKinds = UtilityKindMask.All,
            },
        };

        return Array.AsReadOnly(hulls);
    }

    private static IReadOnlyList<CabinModule> BuildCabins()
    {
        var cabins = new[]
        {
            new CabinModule
            {
                Id = DefaultCabinId,
                Name = "«Будка»",
                Description = "Базовая герметичная кабина без излишеств.",
                Cost = 900.0,
                DryMass = 6.0,
                CompatibleHullIds = AllHullIds,
            },
            new CabinModule
            {
                Id = ArmoredCabinId,
                Name = "«Бронебудка»",
                Description = "Усиленные рёбра и бронестекло: больше прочности и брони, тяжелее.",
                Cost = 2100.0,
                DryMass = 11.0,
                CompatibleHullIds = AllHullIds,
                ArmorBonus = 0.08,
                MaxHullBonus = 30.0,
            },
            new CabinModule
            {
                Id = PanoramicCabinId,
                Name = "«Панорама»",
                Description = "Стеклянный колпак: легче, лучше обзор и захват цели, но крейсеру не по размеру.",
                Cost = 1700.0,
                DryMass = 5.0,
                CompatibleHullIds = ScoutTraderFrigateHulls,
                EvasionBonus = 0.02,
                LockRangeBonus = 150.0,
                LockRateBonus = 0.05,
            },
        };

        return Array.AsReadOnly(cabins);
    }

    private static IReadOnlyList<EngineModule> BuildEngines()
    {
        var engines = new[]
        {
            new EngineModule
            {
                Id = LightEngineId,
                Name = "«Комар»",
                Description = "Лёгкий экономичный двигатель для разведчиков и курьеров.",
                Cost = 1800.0,
                DryMass = 7.0,
                CompatibleHullIds = ScoutAndTraderHulls,
                Thrust = 0.28,
                ExhaustVelocity = 0.56,
                MaxSpeed = 0.026,
            },
            new EngineModule
            {
                Id = DefaultEngineId,
                Name = "«Змей»",
                Description = "Эталонный маршевый двигатель: тяга 0.45, v_e 0.54, предел 0.02 AU/с.",
                Cost = 3200.0,
                DryMass = 12.0,
                CompatibleHullIds = ScoutTraderFrigateHulls,
                Thrust = 0.45,
                ExhaustVelocity = 0.54,
                MaxSpeed = 0.02,
            },
            new EngineModule
            {
                Id = HeavyEngineId,
                Name = "«Горнило»",
                Description = "Тяжёлая силовая установка фрегатов и крейсеров: много тяги, скромный v_e.",
                Cost = 7600.0,
                DryMass = 22.0,
                CompatibleHullIds = FrigateCruiserHulls,
                Thrust = 0.95,
                ExhaustVelocity = 0.50,
                MaxSpeed = 0.018,
            },
        };

        return Array.AsReadOnly(engines);
    }

    private static IReadOnlyList<WingsModule> BuildWings()
    {
        var wings = new[]
        {
            new WingsModule
            {
                Id = DefaultWingsId,
                Name = "«Обрубки»",
                Description = "Эталонные короткие крылья: без штрафов и бонусов.",
                Cost = 700.0,
                DryMass = 6.0,
                CompatibleHullIds = AllHullIds,
                TurnMultiplier = 1.0,
                SpeedMultiplier = 1.0,
                StabilityMultiplier = 1.0,
            },
            new WingsModule
            {
                Id = SweptWingsId,
                Name = "«Стреловидные»",
                Description = "Стреловидные крылья: выше скорость и разворот, чуть меньше устойчивости.",
                Cost = 1400.0,
                DryMass = 9.0,
                CompatibleHullIds = ScoutTraderFrigateHulls,
                TurnMultiplier = 1.15,
                SpeedMultiplier = 1.05,
                StabilityMultiplier = 0.90,
            },
            new WingsModule
            {
                Id = BracedWingsId,
                Name = "«Усиленные»",
                Description = "Жёсткие крылья с гироскопами: устойчивость и прочность ценой манёвренности.",
                Cost = 1900.0,
                DryMass = 14.0,
                CompatibleHullIds = TraderFrigateCruiserHulls,
                TurnMultiplier = 0.92,
                SpeedMultiplier = 0.95,
                StabilityMultiplier = 1.25,
            },
            new WingsModule
            {
                Id = VectorWingsId,
                Name = "«Векторные»",
                Description = "Гибкие векторные плоскости: максимальный разворот для лёгких и тяжёлых корпусов.",
                Cost = 2600.0,
                DryMass = 8.0,
                CompatibleHullIds = ScoutFrigateCruiserHulls,
                TurnMultiplier = 1.25,
                SpeedMultiplier = 1.0,
                StabilityMultiplier = 1.10,
            },
        };

        return Array.AsReadOnly(wings);
    }

    private static IReadOnlyList<UtilityModule> BuildUtilities()
    {
        var pulse = new WeaponBlueprint
        {
            Id = PulseLaserId,
            Name = "Импульс «Плазма»",
            Kind = WeaponKind.PulseLaser,
            Damage = 20.0,
            MinRange = 0.0,
            OptimalRange = 250.0,
            MaxRange = 800.0,
            FiringArcDegrees = 22.0,
            CooldownSeconds = 0.40,
            EnergyCost = 8.0,
            HeatPerUse = 5.0,
            AmmoMax = -1,
            BaseAccuracy = 0.85,
            RangeFalloff = 0.35,
            ShieldBleedFraction = 0.05,
        };
        var beam = new WeaponBlueprint
        {
            Id = BeamCutterId,
            Name = "Луч «Резец»",
            Kind = WeaponKind.BeamLaser,
            Damage = 14.0,
            MinRange = 0.0,
            OptimalRange = 220.0,
            MaxRange = 700.0,
            FiringArcDegrees = 14.0,
            CooldownSeconds = 0.50,
            EnergyCost = 8.0,
            HeatPerUse = 4.0,
            AmmoMax = -1,
            BaseAccuracy = 0.93,
            RangeFalloff = 0.30,
            ShieldBleedFraction = 0.10,
        };

        var utilities = new[]
        {
            new UtilityModule
            {
                Id = CargoPodId,
                Name = "Грузовой контейнер",
                Description = "Подвесной контейнер: +15 к трюму, смещение к корме.",
                Cost = 600.0,
                DryMass = 4.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Cargo,
                CargoBonus = 15,
                BalanceOffset = -1,
            },
            new UtilityModule
            {
                Id = FuelTankId,
                Name = "Подвесной бак",
                Description = "Дополнительный бак: +20 топлива.",
                Cost = 500.0,
                DryMass = 3.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.FuelTank,
                FuelBonus = 20.0,
            },
            new UtilityModule
            {
                Id = ScannerId,
                Name = "Сканер «Око»",
                Description = "Дальний сканер: +400 к дальности и +0.15 к скорости захвата.",
                Cost = 900.0,
                DryMass = 2.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Scanner,
                LockRangeBonus = 400.0,
                LockRateBonus = 0.15,
            },
            new UtilityModule
            {
                Id = ShieldEmitterId,
                Name = "Щитовой эмиттер",
                Description = "Дополнительный щитовой контур: +25 ёмкости на сектор и +1.5 регенерации.",
                Cost = 1800.0,
                DryMass = 6.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Shield,
                ShieldCapacityBonus = 25.0,
                ShieldRegenBonus = 1.5,
            },
            new UtilityModule
            {
                Id = PulseLaserId,
                Name = "Импульсный лазер «Плазма»",
                Description = "Оружейный модуль: импульсный лазер в носовом секторе.",
                Cost = 1500.0,
                DryMass = 4.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Weapon,
                BalanceOffset = 1,
                Weapon = pulse,
            },
            new UtilityModule
            {
                Id = BeamCutterId,
                Name = "Режущий луч «Резец»",
                Description = "Оружейный модуль: непрерывный луч с высоким пробоем щита.",
                Cost = 2200.0,
                DryMass = 5.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Weapon,
                BalanceOffset = 1,
                Weapon = beam,
            },
            new UtilityModule
            {
                Id = TugClampId,
                Name = "Буксирный захват",
                Description = "Буксирная навеска для работы с грузом на орбите; смещение к корме.",
                Cost = 1400.0,
                DryMass = 5.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Tug,
                BalanceOffset = -1,
            },
            new UtilityModule
            {
                Id = DrillRigId,
                Name = "Буровая навеска",
                Description = "Буровая навеска для добычи на поверхности; смещение к корме.",
                Cost = 1900.0,
                DryMass = 7.0,
                CompatibleHullIds = Array.Empty<string>(),
                Kind = UtilityKind.Drill,
                BalanceOffset = -1,
            },
        };

        return Array.AsReadOnly(utilities);
    }

    private static IReadOnlyList<PaintPalette> BuildPalettes()
    {
        var palettes = new[]
        {
            new PaintPalette
            {
                Id = DefaultPaletteId,
                Name = "Пепел",
                Description = "Сдержанный серый корпус с тёплой костяной подсветкой и рыжим акцентом.",
                Colors = new[] { 0x2B2F36u, 0x8A9199u, 0xD9D4C7u, 0xC24B2Au },
            },
            new PaintPalette
            {
                Id = RustPaletteId,
                Name = "Ржавчина",
                Description = "Бурый металл, выжженная охра и бирюзовая заплата.",
                Colors = new[] { 0x3A2520u, 0x9C5A3Cu, 0xD9A066u, 0x5FA8A0u },
            },
            new PaintPalette
            {
                Id = IcePaletteId,
                Name = "Лёд",
                Description = "Холодный синий, сталь и мятный блик.",
                Colors = new[] { 0x1E2A38u, 0x5C7FA3u, 0xC7DCE8u, 0x7FD1C1u },
            },
            new PaintPalette
            {
                Id = EmberPaletteId,
                Name = "Угли",
                Description = "Тёмный уголь, бордовый подпал и янтарный огонь.",
                Colors = new[] { 0x2A1B1Bu, 0x7A2E2Eu, 0xE3A148u, 0xF2E6D0u },
            },
        };

        return Array.AsReadOnly(palettes);
    }

    private static IReadOnlyList<EmblemGlyph> BuildEmblems()
    {
        var emblems = new[]
        {
            new EmblemGlyph
            {
                Id = DefaultEmblemId,
                Name = "Печать Архитектора",
                Glyph = "◈",
                Description = "Ромб с внутренним контуром — знак машинного порядка.",
            },
            new EmblemGlyph
            {
                Id = OrderEmblemId,
                Name = "Знак Ордена",
                Glyph = "☩",
                Description = "Крест Хранителей: дисциплина и очередь на приём.",
            },
            new EmblemGlyph
            {
                Id = SyndicateEmblemId,
                Name = "Узел Синдиката",
                Glyph = "∞",
                Description = "Бесконечная накладная: груз идёт, пока идёт сделка.",
            },
            new EmblemGlyph
            {
                Id = ClansEmblemId,
                Name = "Коготь Кланов",
                Glyph = "▲",
                Description = "Острый треугольник Свободных Кланов.",
            },
        };

        return Array.AsReadOnly(emblems);
    }
}
