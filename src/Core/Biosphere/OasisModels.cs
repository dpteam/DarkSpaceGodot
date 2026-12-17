using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Настройки генерации оазисов на дюнной планете (лимиты и шансы).</summary>
public sealed record OasisConfig
{
    /// <summary>Настройки по умолчанию.</summary>
    public static OasisConfig Default { get; } = new();

    /// <summary>Максимум оазисов на планету (0..8).</summary>
    public int MaxSites { get; init; } = 4;

    /// <summary>Максимум рукотворных купольных оазисов (0..8).</summary>
    public int MaxDomed { get; init; } = 3;

    /// <summary>Максимум природных оазисов (0..8).</summary>
    public int MaxNatural { get; init; } = 1;

    /// <summary>Множитель шанса купольных оазисов (0..2).</summary>
    public double DomedChanceScale01 { get; init; } = 1.0;

    /// <summary>Множитель шанса природных оазисов (0..2).</summary>
    public double NaturalChanceScale01 { get; init; } = 1.0;

    /// <summary>Порог экстремальности: при большей экстремальности оазисы не появляются (0..1).</summary>
    public double ExtremityCutoff01 { get; init; } = 0.62;

    /// <summary>Затухание шанса по слотам (0.1..1).</summary>
    public double SlotDecay { get; init; } = 0.82;

    /// <summary>Базовый шанс купольного оазиса в слоте (0..1).</summary>
    public double BaseDomedChance01 { get; init; } = 0.46;

    /// <summary>Базовый шанс природного оазиса в слоте (0..1).</summary>
    public double BaseNaturalChance01 { get; init; } = 0.085;

    /// <summary>Минимальный радиус посадочной площадки купола, м.</summary>
    public double MinLandingPadRadiusMeters { get; init; } = 8.0;

    /// <summary>Максимальный радиус посадочной площадки купола, м.</summary>
    public double MaxLandingPadRadiusMeters { get; init; } = 14.0;

    /// <summary>Мягко приводит настройки к допустимым диапазонам (идемпотентно).</summary>
    public OasisConfig Clamped()
    {
        int maxSites = Math.Clamp(MaxSites, 0, 8);
        int maxDomed = Math.Clamp(MaxDomed, 0, maxSites);
        int maxNatural = Math.Clamp(MaxNatural, 0, maxSites);
        double minPad = ClampFinite(MinLandingPadRadiusMeters, 4.0, 30.0, 8.0);
        double maxPad = Math.Max(minPad, ClampFinite(MaxLandingPadRadiusMeters, 4.0, 30.0, 14.0));
        double cutoff = ClampFinite(ExtremityCutoff01, 0.0, 1.0, 0.62);
        double decay = ClampFinite(SlotDecay, 0.1, 1.0, 0.82);
        double domedScale = ClampFinite(DomedChanceScale01, 0.0, 2.0, 1.0);
        double naturalScale = ClampFinite(NaturalChanceScale01, 0.0, 2.0, 1.0);
        double domedBase = ClampFinite(BaseDomedChance01, 0.0, 1.0, 0.46);
        double naturalBase = ClampFinite(BaseNaturalChance01, 0.0, 1.0, 0.085);
        return new OasisConfig
        {
            MaxSites = maxSites,
            MaxDomed = maxDomed,
            MaxNatural = maxNatural,
            DomedChanceScale01 = domedScale,
            NaturalChanceScale01 = naturalScale,
            ExtremityCutoff01 = cutoff,
            SlotDecay = decay,
            BaseDomedChance01 = domedBase,
            BaseNaturalChance01 = naturalBase,
            MinLandingPadRadiusMeters = minPad,
            MaxLandingPadRadiusMeters = maxPad,
        };
    }

    private static double ClampFinite(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

/// <summary>Оценка условий дюнной планеты для оазисов (экстремальность, шансы).</summary>
public sealed record OasisClimateEvaluation
{
    /// <summary>Является ли планета дюнной (пустынной).</summary>
    public bool IsDuneWorld { get; init; }

    /// <summary>Температурный стресс (0..1).</summary>
    public double TemperatureStress01 { get; init; }

    /// <summary>Стресс давления (0..1).</summary>
    public double PressureStress01 { get; init; }

    /// <summary>Стресс токсичности/коррозивности (0..1).</summary>
    public double ToxicityStress01 { get; init; }

    /// <summary>Стресс радиации (0..1).</summary>
    public double RadiationStress01 { get; init; }

    /// <summary>Дефицит пригодности для жизни (0..1).</summary>
    public double HabitabilityGap01 { get; init; }

    /// <summary>Итоговая экстремальность (0..1).</summary>
    public double Extremity01 { get; init; }

    /// <summary>Пригодность для оазисов = 1 − экстремальность (0..1).</summary>
    public double Suitability01 { get; init; }

    /// <summary>Влажность/пары воды (0..1).</summary>
    public double Humidity01 { get; init; }

    /// <summary>Шанс купольного оазиса в слоте (0..1).</summary>
    public double DomedChance01 { get; init; }

    /// <summary>Шанс природного оазиса в слоте (0..1).</summary>
    public double NaturalChance01 { get; init; }

    /// <summary>Допускает ли атмосфера оазисы (не смертельная/токсичная).</summary>
    public bool IsAtmosphereAllowed { get; init; }

    /// <summary>Допускает ли климат природный водоём (жидкая вода, нет токсинов).</summary>
    public bool IsNaturalWaterAllowed { get; init; }

    /// <summary>Причина отсутствия оазисов (пусто, если условия подходят).</summary>
    public string BlockReason { get; init; } = string.Empty;
}

/// <summary>Оазис на дюнной планете: рукотворный под куполом или природный.</summary>
public sealed record OasisSite
{
    /// <summary>Стабильный идентификатор.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Тип оазиса (природный/купольный).</summary>
    public OasisKind Kind { get; init; }

    /// <summary>Имя оазиса.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Локальная координата X на карте, м.</summary>
    public double X { get; init; }

    /// <summary>Локальная координата Z на карте, м.</summary>
    public double Z { get; init; }

    /// <summary>Радиус оазиса, м.</summary>
    public double RadiusMeters { get; init; }

    /// <summary>Источник воды.</summary>
    public OasisWaterSource WaterSource { get; init; }

    /// <summary>Есть ли открытый водоём.</summary>
    public bool HasOpenWater { get; init; }

    /// <summary>Флаги функций/удобств.</summary>
    public OasisFeature Features { get; init; }

    /// <summary>Ресурсы оазиса (стабильные ASCII-идентификаторы).</summary>
    public IReadOnlyList<string> Resources { get; init; } = Array.Empty<string>();

    /// <summary>События/активности оазиса.</summary>
    public IReadOnlyList<OasisEventKind> Events { get; init; } = Array.Empty<OasisEventKind>();

    /// <summary>Товары для торговли.</summary>
    public IReadOnlyList<string> TradeGoods { get; init; } = Array.Empty<string>();

    /// <summary>Идентификаторы доступных контрактов.</summary>
    public IReadOnlyList<string> ContractIds { get; init; } = Array.Empty<string>();

    /// <summary>Виды флоры оазиса.</summary>
    public IReadOnlyList<string> FloraSpeciesIds { get; init; } = Array.Empty<string>();

    /// <summary>Притяжение фракций (0..1).</summary>
    public double FactionAttraction01 { get; init; }

    /// <summary>Притяжение караванов (0..1).</summary>
    public double CaravanAttraction01 { get; init; }

    /// <summary>Опасность (0..1).</summary>
    public double Danger01 { get; init; }

    /// <summary>Оценка населения/кочевников.</summary>
    public int PopulationEstimate { get; init; }

    /// <summary>Радиус посадочной площадки, м (0 — площадки нет).</summary>
    public double LandingPadRadiusMeters { get; init; }

    /// <summary>Сигнал для сканера (0..1).</summary>
    public double ScannerSignal01 { get; init; }

    /// <summary>Широта на планете, градусы.</summary>
    public double LatitudeDegrees { get; init; }

    /// <summary>Долгота на планете, градусы.</summary>
    public double LongitudeDegrees { get; init; }

    /// <summary>Сид оазиса.</summary>
    public ulong Seed { get; init; }

    /// <summary>Краткое описание для карты/сканера.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Является ли оазис купольным (рукотворным).</summary>
    public bool IsDomed => Kind == OasisKind.Domed;

    /// <summary>Есть ли указанная функция.</summary>
    /// <param name="feature">Проверяемый флаг.</param>
    public bool HasFeature(OasisFeature feature) => (Features & feature) == feature;
}

/// <summary>План оазисов планеты: оценка условий и список площадок.</summary>
public sealed record OasisPlan
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Сид планеты.</summary>
    public ulong PlanetSeed { get; init; }

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; } = PlanetType.Desert;

    /// <summary>Климатический биом.</summary>
    public AtmosphereBiome Biome { get; init; } = AtmosphereBiome.Auto;

    /// <summary>Является ли планета дюнной.</summary>
    public bool IsDuneWorld { get; init; }

    /// <summary>Оценка условий.</summary>
    public OasisClimateEvaluation Evaluation { get; init; } = new();

    /// <summary>Сгенерированные оазисы.</summary>
    public IReadOnlyList<OasisSite> Sites { get; init; } = Array.Empty<OasisSite>();

    /// <summary>Число купольных оазисов.</summary>
    public int DomedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Sites.Count; i++)
            {
                if (Sites[i].Kind == OasisKind.Domed)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число природных оазисов.</summary>
    public int NaturalCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Sites.Count; i++)
            {
                if (Sites[i].Kind == OasisKind.Natural)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Есть ли оазисы.</summary>
    public bool HasOases => Sites.Count > 0;

    /// <summary>Основной тип оазисов (Domed при наличии купольных, иначе Natural, иначе null).</summary>
    public OasisKind? PrimaryKind
    {
        get
        {
            if (DomedCount > 0)
            {
                return OasisKind.Domed;
            }

            return NaturalCount > 0 ? OasisKind.Natural : null;
        }
    }

    /// <summary>Доля купольных оазисов среди всех (0 при отсутствии оазисов).</summary>
    public double DomedShare01 => Sites.Count == 0 ? 0.0 : DomedCount / (double)Sites.Count;
}
