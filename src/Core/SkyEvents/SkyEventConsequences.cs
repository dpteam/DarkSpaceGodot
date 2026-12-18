using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Newtonsoft.Json;

namespace DarkSpace.Core.SkyEvents;

/// <summary>Вид данным-хука последствия события неба (что мир/игрок может предложить или получить).</summary>
public enum SkyConsequenceHookKind
{
    /// <summary>Хука нет (только визуальные/средовые эффекты).</summary>
    None = 0,

    /// <summary>Находка в воронке/на грунте: предметы с ожогового следа.</summary>
    Loot = 1,

    /// <summary>Разбор обломков: металл и редкие детали.</summary>
    Salvage = 2,

    /// <summary>Торговый контакт: цена/сбыт груза у пролетающего борта или станции.</summary>
    Trade = 3,

    /// <summary>Встреча у площадки: патруль, пираты, «Сектанты».</summary>
    Encounter = 4,

    /// <summary>Помощь: припасы спускаемой капсулы.</summary>
    Aid = 5,

    /// <summary>Сигнал/ретрансляция: спутник или борт снимает помехи.</summary>
    Signal = 6,
}

/// <summary>Результат загрузки сохранённого состояния последствий событий неба.</summary>
public enum SkyConsequenceLoadStatus
{
    /// <summary>Данные целы и загружены как есть.</summary>
    Ok = 0,

    /// <summary>Данные загружены, но часть полей пришлось ограничить/выбросить.</summary>
    Repaired = 1,

    /// <summary>Пустая строка: возвращено пустое состояние.</summary>
    Empty = 2,

    /// <summary>Данные повреждены и не читаются: возвращено пустое состояние.</summary>
    Corrupt = 3,
}

/// <summary>
/// Правило последствий для одного типа события неба: урон, доза, видимость, помехи, щит, а также
/// шанс и содержимое хука награды/встречи.
/// </summary>
/// <remarks>
/// Профиль — чистые данные без ссылок на движок и время. Он задаёт «сырые» скорости на единицу
/// интенсивности события; масштабирование по укрытию, защите, биому и длительности шага делает
/// <see cref="SkyEventConsequences"/>.
/// </remarks>
public sealed record SkyConsequenceProfile
{
    /// <summary>Максимальный прямой урон, единиц здоровья в секунду.</summary>
    public const double MaxDamagePerSecond = 20.0;

    /// <summary>Максимальный разовый урон от удара (болид/обломок), единиц здоровья.</summary>
    public const double MaxBurstDamage = 24.0;

    /// <summary>Максимальная токсичная/радиационная скорость, единиц груза/дозы в секунду.</summary>
    public const double MaxDosePerSecond = 2.0;

    /// <summary>Максимальная скорость разряда щита, единиц заряда в секунду.</summary>
    public const double MaxShieldDrainPerSecond = 8.0;

    /// <summary>Максимум предметов в одном хуке (защита от раздутого лута).</summary>
    public const int MaxItems = 10;

    /// <summary>Минимальная доля окна события до реакции (удар не может случиться в самом начале).</summary>
    public const double MinFraction = 0.05;

    /// <summary>Максимальная доля окна события до реакции (реакция не может уехать за конец окна).</summary>
    public const double MaxFraction = 0.95;

    /// <summary>Минимальный множитель цены торгового хука.</summary>
    public const double MinPriceFactor = 0.5;

    /// <summary>Максимальный множитель цены торгового хука.</summary>
    public const double MaxPriceFactor = 2.0;

    /// <summary>Тип события, к которому относится правило.</summary>
    public SkyEventKind Kind { get; init; }

    /// <summary>Действует ли правило только на поверхности (в орбите — только визуал).</summary>
    public bool GroundOnly { get; init; }

    /// <summary>Прямой урон в секунду при интенсивности 1 и полной незащищённости.</summary>
    public double DamagePerSecond { get; init; }

    /// <summary>Разовый урон при попадании (удар болида/обломка/камня).</summary>
    public double ImpactBurstDamage { get; init; }

    /// <summary>Шанс попадания события-удара, базисные пункты 0..10000 (0 — удара нет).</summary>
    public int ImpactChanceBasisPoints { get; init; }

    /// <summary>Доля окна события до момента удара (0.05..0.95).</summary>
    public double ImpactFraction { get; init; } = 0.45;

    /// <summary>Токсичная нагрузка в секунду при интенсивности 1.</summary>
    public double ToxicityPerSecond { get; init; }

    /// <summary>Радиационная доза в секунду при интенсивности 1.</summary>
    public double RadiationPerSecond { get; init; }

    /// <summary>Доля экранирования фона сиянием 0..1 (снижает внешний радиационный фон).</summary>
    public double RadiationShielding01 { get; init; }

    /// <summary>Видимость при интенсивности 1 (1 — ясно, меньше — хуже).</summary>
    public double Visibility01 { get; init; } = 1.0;

    /// <summary>Освещённость при интенсивности 1 (1 — норма, меньше — темнее, больше — вспышка).</summary>
    public double Light01 { get; init; } = 1.0;

    /// <summary>Сдвиг температуры площадки при интенсивности 1, °C.</summary>
    public double TemperatureDeltaC { get; init; }

    /// <summary>Помехи связи 0..1 при интенсивности 1.</summary>
    public double SignalInterference01 { get; init; }

    /// <summary>Риск сбоя электроники 0..1 при интенсивности 1.</summary>
    public double ElectronicsRisk01 { get; init; }

    /// <summary>Разряд щита в секунду при интенсивности 1 (0 — щит не тратится).</summary>
    public double ShieldDrainPerSecond { get; init; }

    /// <summary>Вид хука награды/встречи, который может выдать событие.</summary>
    public SkyConsequenceHookKind HookKind { get; init; }

    /// <summary>Шанс хука, базисные пункты 0..10000.</summary>
    public int HookChanceBasisPoints { get; init; }

    /// <summary>Доля окна события до выдачи хука (0.05..0.95).</summary>
    public double HookFraction { get; init; } = 0.5;

    /// <summary>Идентификатор предмета хука (0 — предмет не выдаётся).</summary>
    public int HookItemId { get; init; }

    /// <summary>Минимальное количество предметов хука.</summary>
    public int HookMinItems { get; init; }

    /// <summary>Максимальное количество предметов хука.</summary>
    public int HookMaxItems { get; init; }

    /// <summary>Идентификатор бонусного предмета хука (0 — бонуса нет).</summary>
    public int BonusItemId { get; init; }

    /// <summary>Шанс бонусного предмета, базисные пункты 0..10000.</summary>
    public int BonusChanceBasisPoints { get; init; }

    /// <summary>Множитель цены торгового хука (0.5..2.0; меньше 1 — скидка).</summary>
    public double TradePriceFactor { get; init; } = 1.0;

    /// <summary>Текст предупреждения для HUD (пустой, если событие не требует реакции).</summary>
    public string WarningText { get; init; } = string.Empty;

    /// <summary>Проверяет инварианты правила; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если числовое поле вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если идентификаторы предметов/текст некорректны.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Неизвестный тип события неба.");
        }

        RequireRange(DamagePerSecond, 0.0, MaxDamagePerSecond, nameof(DamagePerSecond));
        RequireRange(ImpactBurstDamage, 0.0, MaxBurstDamage, nameof(ImpactBurstDamage));
        RequireBasisPoints(ImpactChanceBasisPoints, nameof(ImpactChanceBasisPoints));
        RequireRange(ImpactFraction, MinFraction, MaxFraction, nameof(ImpactFraction));
        RequireRange(ToxicityPerSecond, 0.0, MaxDosePerSecond, nameof(ToxicityPerSecond));
        RequireRange(RadiationPerSecond, 0.0, MaxDosePerSecond, nameof(RadiationPerSecond));
        RequireRange(RadiationShielding01, 0.0, 1.0, nameof(RadiationShielding01));
        RequireRange(Visibility01, 0.05, 1.0, nameof(Visibility01));
        RequireRange(Light01, 0.05, 1.5, nameof(Light01));
        RequireRange(TemperatureDeltaC, -100.0, 100.0, nameof(TemperatureDeltaC));
        RequireRange(SignalInterference01, 0.0, 1.0, nameof(SignalInterference01));
        RequireRange(ElectronicsRisk01, 0.0, 1.0, nameof(ElectronicsRisk01));
        RequireRange(ShieldDrainPerSecond, 0.0, MaxShieldDrainPerSecond, nameof(ShieldDrainPerSecond));
        RequireBasisPoints(HookChanceBasisPoints, nameof(HookChanceBasisPoints));
        RequireRange(HookFraction, MinFraction, MaxFraction, nameof(HookFraction));
        RequireRange(TradePriceFactor, MinPriceFactor, MaxPriceFactor, nameof(TradePriceFactor));
        RequireBasisPoints(BonusChanceBasisPoints, nameof(BonusChanceBasisPoints));

        if (ImpactBurstDamage > 0.0 && ImpactChanceBasisPoints == 0)
        {
            throw new ArgumentException("Разовый урон задан без шанса попадания.", nameof(ImpactBurstDamage));
        }

        if (HookKind == SkyConsequenceHookKind.None)
        {
            if (HookChanceBasisPoints != 0 || HookItemId != 0 || HookMinItems != 0 || HookMaxItems != 0
                || BonusItemId != 0 || BonusChanceBasisPoints != 0)
            {
                throw new ArgumentException("У события без хука не должно быть параметров награды.", nameof(HookKind));
            }
        }
        else
        {
            if (HookChanceBasisPoints <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(HookChanceBasisPoints),
                    HookChanceBasisPoints,
                    "У хука должен быть положительный шанс.");
            }

            if (HookMinItems < 0 || HookMaxItems > MaxItems || HookMaxItems < HookMinItems)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(HookMaxItems),
                    HookMaxItems,
                    $"Количество предметов хука должно быть 0..{MaxItems} и не меньше минимума.");
            }

            if (HookItemId != 0 && !ItemDefs.TryGet(HookItemId, out _))
            {
                throw new ArgumentException($"Неизвестный предмет хука id={HookItemId}.", nameof(HookItemId));
            }

            if (HookItemId == 0 && HookMaxItems > 0)
            {
                throw new ArgumentException("Количество предметов задано без идентификатора предмета.", nameof(HookItemId));
            }
        }

        if (BonusItemId != 0)
        {
            if (!ItemDefs.TryGet(BonusItemId, out _))
            {
                throw new ArgumentException($"Неизвестный бонусный предмет хука id={BonusItemId}.", nameof(BonusItemId));
            }

            if (BonusChanceBasisPoints <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(BonusChanceBasisPoints),
                    BonusChanceBasisPoints,
                    "У бонусного предмета должен быть положительный шанс.");
            }
        }
        else if (BonusChanceBasisPoints != 0)
        {
            throw new ArgumentException("Шанс бонуса задан без бонусного предмета.", nameof(BonusChanceBasisPoints));
        }
    }

    /// <summary>Есть ли у профиля постоянное вредное воздействие (урон/доза/помехи/свет/температура).</summary>
    public bool HasHazard =>
        DamagePerSecond > 0.0
        || ImpactBurstDamage > 0.0
        || ToxicityPerSecond > 0.0
        || RadiationPerSecond > 0.0
        || Visibility01 < 1.0
        || Light01 != 1.0
        || TemperatureDeltaC != 0.0
        || SignalInterference01 > 0.0
        || ElectronicsRisk01 > 0.0
        || ShieldDrainPerSecond > 0.0
        || RadiationShielding01 > 0.0;

    private static void RequireRange(double value, double min, double max, string name)
    {
        if (!double.IsFinite(value) || value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Значение должно быть {min}..{max}.");
        }
    }

    private static void RequireBasisPoints(int value, string name)
    {
        if (value is < 0 or > 10000)
        {
            throw new ArgumentOutOfRangeException(name, value, "Шанс задаётся в базисных пунктах 0..10000.");
        }
    }
}

/// <summary>Таблица правил последствий по типам событий неба (чистые детерминированные константы).</summary>
public static class SkyConsequenceRules
{
    /// <summary>Версия таблицы правил (входит в JSON состояния как справка).</summary>
    public const int RulesetVersion = 1;

    private static readonly SkyConsequenceProfile NeutralProfile = CreateNeutral();

    /// <summary>Все правила в стабильном порядке (по одному на каждый тип события).</summary>
    public static IReadOnlyList<SkyConsequenceProfile> All { get; } = ValidateAll(new SkyConsequenceProfile[]
    {
        new()
        {
            Kind = SkyEventKind.MeteorShower,
            GroundOnly = true,
            ImpactChanceBasisPoints = 1200,
            ImpactFraction = 0.5,
            ImpactBurstDamage = 4.0,
            HookKind = SkyConsequenceHookKind.Loot,
            HookChanceBasisPoints = 5500,
            HookFraction = 0.5,
            HookItemId = ItemDefs.IronOreId,
            HookMinItems = 1,
            HookMaxItems = 2,
            BonusItemId = ItemDefs.RareEarthMetalsId,
            BonusChanceBasisPoints = 1500,
            WarningText = "Звёздопад: редкие камни долетают до грунта.",
        },
        new()
        {
            Kind = SkyEventKind.Bolide,
            GroundOnly = true,
            DamagePerSecond = 2.5,
            ImpactChanceBasisPoints = 9000,
            ImpactFraction = 0.4,
            ImpactBurstDamage = 16.0,
            Visibility01 = 0.95,
            Light01 = 1.12,
            TemperatureDeltaC = 0.5,
            SignalInterference01 = 0.1,
            ElectronicsRisk01 = 0.05,
            HookKind = SkyConsequenceHookKind.Loot,
            HookChanceBasisPoints = 6500,
            HookFraction = 0.4,
            HookItemId = ItemDefs.IronOreId,
            HookMinItems = 1,
            HookMaxItems = 3,
            BonusItemId = ItemDefs.RareEarthMetalsId,
            BonusChanceBasisPoints = 2500,
            WarningText = "Болид: ударная волна и ожог грунта — держитесь от скал.",
        },
        new()
        {
            Kind = SkyEventKind.AsteroidPass,
            GroundOnly = true,
            ImpactChanceBasisPoints = 2500,
            ImpactFraction = 0.5,
            ImpactBurstDamage = 5.0,
            HookKind = SkyConsequenceHookKind.Loot,
            HookChanceBasisPoints = 3200,
            HookFraction = 0.5,
            HookItemId = ItemDefs.NickelId,
            HookMinItems = 1,
            HookMaxItems = 2,
            BonusItemId = ItemDefs.RareEarthMetalsId,
            BonusChanceBasisPoints = 1000,
            WarningText = "Астероид: осколки могут лечь на грунт.",
        },
        new()
        {
            Kind = SkyEventKind.ShipTrade,
            HookKind = SkyConsequenceHookKind.Trade,
            HookChanceBasisPoints = 8500,
            HookFraction = 0.35,
            TradePriceFactor = 0.85,
            WarningText = "Торговый борт над площадкой: возможен обмен и сброс груза.",
        },
        new()
        {
            Kind = SkyEventKind.ShipPatrol,
            HookKind = SkyConsequenceHookKind.Encounter,
            HookChanceBasisPoints = 6000,
            HookFraction = 0.4,
            WarningText = "Патруль над участком: готовьте документы и не пускайте оружие в небо.",
        },
        new()
        {
            Kind = SkyEventKind.ShipPirate,
            Visibility01 = 0.97,
            SignalInterference01 = 0.15,
            ElectronicsRisk01 = 0.15,
            HookKind = SkyConsequenceHookKind.Encounter,
            HookChanceBasisPoints = 7500,
            HookFraction = 0.35,
            WarningText = "Пиратский борт: глушит связь и присматривается к складу.",
        },
        new()
        {
            Kind = SkyEventKind.ShipCult,
            SignalInterference01 = 0.3,
            HookKind = SkyConsequenceHookKind.Encounter,
            HookChanceBasisPoints = 5500,
            HookFraction = 0.4,
            WarningText = "«Сектанты» вещают на всех частотах: не отвечайте.",
        },
        new()
        {
            Kind = SkyEventKind.SatellitePass,
            HookKind = SkyConsequenceHookKind.Signal,
            HookChanceBasisPoints = 4500,
            HookFraction = 0.5,
            WarningText = "Спутник над головой: ретрансляция сигнала.",
        },
        new()
        {
            Kind = SkyEventKind.StationPass,
            HookKind = SkyConsequenceHookKind.Trade,
            HookChanceBasisPoints = 8000,
            HookFraction = 0.4,
            TradePriceFactor = 0.9,
            WarningText = "Станция над горизонтом: док открыт, цены сходные.",
        },
        new()
        {
            Kind = SkyEventKind.Aurora,
            GroundOnly = true,
            RadiationShielding01 = 0.6,
            TemperatureDeltaC = -2.0,
            SignalInterference01 = 0.55,
            ElectronicsRisk01 = 0.15,
            WarningText = "Сияние: магнитный щит ослабляет фон, но связь и электроника шумят.",
        },
        new()
        {
            Kind = SkyEventKind.DustStorm,
            GroundOnly = true,
            ToxicityPerSecond = 0.12,
            Visibility01 = 0.25,
            Light01 = 0.7,
            TemperatureDeltaC = -1.0,
            SignalInterference01 = 0.4,
            ElectronicsRisk01 = 0.1,
            WarningText = "Пылевая стена: видимость падает, фильтры забиваются.",
        },
        new()
        {
            Kind = SkyEventKind.AcidStorm,
            GroundOnly = true,
            DamagePerSecond = 1.2,
            ToxicityPerSecond = 0.45,
            RadiationPerSecond = 0.08,
            Visibility01 = 0.35,
            Light01 = 0.8,
            SignalInterference01 = 0.3,
            ElectronicsRisk01 = 0.2,
            WarningText = "Кислотная буря: коррозия и токсины — уходите в корабль.",
        },
        new()
        {
            Kind = SkyEventKind.TideSurge,
            GroundOnly = true,
            Visibility01 = 0.9,
            Light01 = 0.9,
            TemperatureDeltaC = -1.0,
            WarningText = "Прилив: уровень жидкости поднимается, берег отрезает путь.",
        },
        new()
        {
            Kind = SkyEventKind.Eclipse,
            GroundOnly = true,
            Visibility01 = 0.85,
            Light01 = 0.2,
            TemperatureDeltaC = -12.0,
            WarningText = string.Empty,
        },
        new()
        {
            Kind = SkyEventKind.SolarFlare,
            RadiationPerSecond = 0.55,
            Light01 = 1.06,
            TemperatureDeltaC = 1.0,
            SignalInterference01 = 0.85,
            ElectronicsRisk01 = 0.7,
            ShieldDrainPerSecond = 4.0,
            WarningText = "Вспышка звезды: щит садится, электроника под ударом — в тень или в корабль.",
        },
        new()
        {
            Kind = SkyEventKind.DebrisFall,
            GroundOnly = true,
            DamagePerSecond = 1.8,
            ImpactChanceBasisPoints = 7000,
            ImpactFraction = 0.45,
            ImpactBurstDamage = 7.0,
            Visibility01 = 0.9,
            ElectronicsRisk01 = 0.1,
            HookKind = SkyConsequenceHookKind.Salvage,
            HookChanceBasisPoints = 7200,
            HookFraction = 0.45,
            HookItemId = ItemDefs.CopperId,
            HookMinItems = 1,
            HookMaxItems = 3,
            BonusItemId = ItemDefs.RareEarthMetalsId,
            BonusChanceBasisPoints = 3000,
            WarningText = "Падающие обломки: держитесь дальше от трасс падения.",
        },
        new()
        {
            Kind = SkyEventKind.DescentCapsule,
            GroundOnly = true,
            HookKind = SkyConsequenceHookKind.Aid,
            HookChanceBasisPoints = 9000,
            HookFraction = 0.6,
            HookItemId = ItemDefs.OxygenCartridgeId,
            HookMinItems = 1,
            HookMaxItems = 2,
            BonusItemId = ItemDefs.GiftBoxId,
            BonusChanceBasisPoints = 2000,
            WarningText = "Капсула садится в стороне: на маяк стоит сходить.",
        },
    });

    /// <summary>
    /// Возвращает правило для типа события; для неизвестного значения — нейтральное правило
    /// (без вреда и хуков), чтобы битое состояние не ломало шаг.
    /// </summary>
    /// <param name="kind">Тип события неба.</param>
    public static SkyConsequenceProfile For(SkyEventKind kind)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Kind == kind)
            {
                return All[i];
            }
        }

        return NeutralProfile;
    }

    private static SkyConsequenceProfile CreateNeutral() => new()
    {
        Kind = SkyEventKind.MeteorShower,
        GroundOnly = false,
    };

    private static IReadOnlyList<SkyConsequenceProfile> ValidateAll(SkyConsequenceProfile[] profiles)
    {
        if (profiles.Length != Enum.GetValues<SkyEventKind>().Length)
        {
            throw new InvalidOperationException("Таблица последствий должна покрывать все типы событий неба.");
        }

        var seen = new HashSet<SkyEventKind>();
        for (int i = 0; i < profiles.Length; i++)
        {
            profiles[i].Validate();
            if (!seen.Add(profiles[i].Kind))
            {
                throw new InvalidOperationException($"Правило для типа {profiles[i].Kind} задано дважды.");
            }
        }

        return profiles;
    }
}

/// <summary>Текущие последствия активного события неба: скорости вреда/помех и сдвиги среды.</summary>
/// <param name="Active">Активно ли событие с ненулевой интенсивностью.</param>
/// <param name="Kind">Тип события.</param>
/// <param name="EventId">Детерминированный идентификатор события.</param>
/// <param name="Title">Название события.</param>
/// <param name="Intensity01">Интенсивность 0..1 на момент шага.</param>
/// <param name="DangerLevel">Уровень опасности 0..3.</param>
/// <param name="DamagePerSecond">Прямой урон в секунду после укрытия/защиты/биома.</param>
/// <param name="ToxicityPerSecond">Токсичная нагрузка в секунду.</param>
/// <param name="RadiationPerSecond">Радиационная доза в секунду.</param>
/// <param name="RadiationShielding01">Экранирование внешнего фона сиянием 0..1.</param>
/// <param name="Visibility01">Видимость 0..1 (1 — ясно).</param>
/// <param name="Light01">Освещённость (1 — норма, меньше — темнее).</param>
/// <param name="TemperatureDeltaC">Сдвиг температуры, °C.</param>
/// <param name="SignalInterference01">Помехи связи 0..1.</param>
/// <param name="ElectronicsRisk01">Риск сбоя электроники 0..1.</param>
/// <param name="ShieldDrainPerSecond">Разряд щита в секунду.</param>
public readonly record struct SkyConsequenceModifiers(
    bool Active,
    SkyEventKind Kind,
    ulong EventId,
    string Title,
    double Intensity01,
    int DangerLevel,
    double DamagePerSecond,
    double ToxicityPerSecond,
    double RadiationPerSecond,
    double RadiationShielding01,
    double Visibility01,
    double Light01,
    double TemperatureDeltaC,
    double SignalInterference01,
    double ElectronicsRisk01,
    double ShieldDrainPerSecond)
{
    /// <summary>Нейтральные последствия (события нет: видимость и свет в норме, вреда нет).</summary>
    public static SkyConsequenceModifiers Neutral { get; } = new(
        false,
        (SkyEventKind)(-1),
        0UL,
        string.Empty,
        0.0,
        0,
        0.0,
        0.0,
        0.0,
        0.0,
        1.0,
        1.0,
        0.0,
        0.0,
        0.0,
        0.0);
}

/// <summary>Входные условия наблюдателя для расчёта последствий (укрытие, защита, щит).</summary>
/// <param name="Shelter01">Укрытие 0..1 (1 — внутри корабля/убежища, 0 — под открытым небом).</param>
/// <param name="Protection01">Защита скафандра/фильтров 0..1.</param>
/// <param name="ShieldOnline">Включён ли щит (только он тратит заряд и глохнет от вспышки).</param>
public readonly record struct SkyConsequenceInput(double Shelter01, double Protection01, bool ShieldOnline)
{
    /// <summary>Условия по умолчанию: под открытым небом, без защиты, щит включён.</summary>
    public static SkyConsequenceInput Default { get; } = new(0.0, 0.0, true);

    /// <summary>
    /// Ограничивает входные значения 0..1; нечисловые значения трактуются как полная защита,
    /// чтобы битый ввод не превращался в урон.
    /// </summary>
    public SkyConsequenceInput Clamped()
    {
        double shelter = double.IsFinite(Shelter01) ? Math.Clamp(Shelter01, 0.0, 1.0) : 1.0;
        double protection = double.IsFinite(Protection01) ? Math.Clamp(Protection01, 0.0, 1.0) : 1.0;
        return new SkyConsequenceInput(shelter, protection, ShieldOnline);
    }
}

/// <summary>
/// Данные-хук последствия: что мир/игрок может получить или с чем столкнуться. Хук ничего не
/// меняет сам: инвентарь, торговля и встречи применяют его отдельно, по своим правилам.
/// </summary>
public sealed record SkyConsequenceHook
{
    /// <summary>Детерминированный идентификатор хука (выводится из события и вида хука).</summary>
    public ulong Id { get; init; }

    /// <summary>Вид хука.</summary>
    public SkyConsequenceHookKind Kind { get; init; }

    /// <summary>Идентификатор события-источника.</summary>
    public ulong EventId { get; init; }

    /// <summary>Идентификатор типа события из каталога.</summary>
    public string EventTypeId { get; init; } = string.Empty;

    /// <summary>Игровая секунда выдачи хука.</summary>
    public double Second { get; init; }

    /// <summary>Идентификатор предмета (0 — хук без предмета).</summary>
    public int ItemId { get; init; }

    /// <summary>Количество предметов (0 — хук без предмета).</summary>
    public int Amount { get; init; }

    /// <summary>Идентификатор бонусного предмета (0 — бонуса нет).</summary>
    public int BonusItemId { get; init; }

    /// <summary>Количество бонусных предметов.</summary>
    public int BonusAmount { get; init; }

    /// <summary>Уровень опасности события 0..3.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Множитель цены для торгового хука (1 — без изменений).</summary>
    public double PriceFactor { get; init; } = 1.0;

    /// <summary>Роль корабля для встреч/торговли (иначе <see langword="null"/>).</summary>
    public SkyEventShipRole? ShipRole { get; init; }

    /// <summary>Готовая строка результата для HUD/журнала.</summary>
    public string Text { get; init; } = string.Empty;
}

/// <summary>Результат одного шага последствий событий неба.</summary>
/// <param name="SimTime">Игровое время шага, секунды.</param>
/// <param name="HasEvent">Было ли на шаге активное событие с последствиями.</param>
/// <param name="Modifiers">Текущие последствия (для нейтрального шага — <see cref="SkyConsequenceModifiers.Neutral"/>).</param>
/// <param name="NewHooks">Хуки, выданные на этом шаге (обычно 0 или 1).</param>
/// <param name="Warnings">Строки предупреждений для HUD (до двух: текст угрозы и сводка эффектов).</param>
/// <param name="Results">Новые строки результатов шага (удар, находка, контакт).</param>
/// <param name="Summary">Сводка эффектов шага (пустая для нейтрального шага).</param>
/// <param name="DamageApplied">Фактически применённый урон за шаг (после клампов).</param>
/// <param name="RadiationApplied">Фактически начисленная доза за шаг.</param>
/// <param name="ToxicityApplied">Фактически начисленная токсичная нагрузка за шаг.</param>
/// <param name="Changed">Изменилось ли состояние на шаге.</param>
public readonly record struct SkyConsequenceStepResult(
    double SimTime,
    bool HasEvent,
    SkyConsequenceModifiers Modifiers,
    IReadOnlyList<SkyConsequenceHook> NewHooks,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Results,
    string Summary,
    double DamageApplied,
    double RadiationApplied,
    double ToxicityApplied,
    bool Changed);

/// <summary>Тексты последствий событий неба для HUD/журнала (детерминированно, инвариантная культура).</summary>
public static class SkyConsequenceText
{
    private const double MinWarnDamage = 0.05;
    private const double MinWarnToxicity = 0.02;
    private const double MinWarnRadiation = 0.02;
    private const double MinWarnShielding = 0.05;
    private const double MinWarnShieldDrain = 0.1;
    private const double MinWarnElectronics = 0.05;
    private const double MaxWarnVisibility = 0.85;
    private const double MaxWarnLight = 0.85;
    private const double MinWarnBrightLight = 1.05;
    private const double MinWarnTemperature = -3.0;
    private const double MinWarnSignal = 0.2;
    private const int MaxWarningParts = 6;

    /// <summary>Числовая сводка эффектов события для HUD (пустая, если эффектов нет).</summary>
    /// <param name="modifiers">Текущие последствия.</param>
    public static string EffectsLine(SkyConsequenceModifiers modifiers)
    {
        if (!modifiers.Active)
        {
            return string.Empty;
        }

        var parts = new List<string>(8);
        Add(parts, modifiers.DamagePerSecond >= MinWarnDamage, "УДАР " + Rate(modifiers.DamagePerSecond, "0.0"));
        Add(parts, modifiers.ToxicityPerSecond >= MinWarnToxicity, "ТОКСИНЫ " + Rate(modifiers.ToxicityPerSecond, "0.00"));
        Add(parts, modifiers.RadiationPerSecond >= MinWarnRadiation, "ФОН +" + Rate(modifiers.RadiationPerSecond, "0.00"));
        Add(parts, modifiers.RadiationShielding01 >= MinWarnShielding, "ФОН −" + Percent(modifiers.RadiationShielding01));
        Add(parts, modifiers.ShieldDrainPerSecond >= MinWarnShieldDrain, "ЩИТ −" + Rate(modifiers.ShieldDrainPerSecond, "0.0"));
        Add(parts, modifiers.ElectronicsRisk01 >= MinWarnElectronics, "ЭЛЕКТРОНИКА " + Percent(modifiers.ElectronicsRisk01));
        Add(parts, modifiers.Visibility01 <= MaxWarnVisibility, "ВИД " + Percent(modifiers.Visibility01));
        Add(
            parts,
            modifiers.Light01 <= MaxWarnLight || modifiers.Light01 >= MinWarnBrightLight,
            "СВЕТ " + Percent(modifiers.Light01));
        Add(parts, modifiers.TemperatureDeltaC <= MinWarnTemperature, "ТЕМП " + Signed(modifiers.TemperatureDeltaC) + "°C");
        Add(parts, modifiers.SignalInterference01 >= MinWarnSignal, "СВЯЗЬ " + Percent(modifiers.SignalInterference01));
        if (parts.Count == 0)
        {
            return string.Empty;
        }

        return Join(parts);
    }

    /// <summary>Доля 0..1 в проценты («25 %»).</summary>
    /// <param name="value01">Доля 0..1.</param>
    public static string Percent(double value01)
    {
        double clamped = double.IsFinite(value01) ? Math.Clamp(value01, 0.0, 1.0) : 0.0;
        return Math.Round(clamped * 100.0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " %";
    }

    /// <summary>Строка результата попадания (воронка, дистанция, направление).</summary>
    /// <param name="primary">Событие-источник.</param>
    /// <param name="profile">Правило события.</param>
    /// <param name="roll">Детерминированный бросок попадания.</param>
    public static string ImpactResult(SkyEventInstance primary, SkyConsequenceProfile profile, ulong roll)
    {
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(profile);
        double azimuth = primary.AzimuthAt(primary.StartSeconds + (primary.DurationSeconds * profile.ImpactFraction));
        int distance = 60 + (int)(roll % 240UL);
        double offset = ((int)((roll >> 16) % 61UL)) - 30.0;
        string direction = SkyEventText.DirectionLabel(azimuth + offset);
        string what = profile.Kind switch
        {
            SkyEventKind.Bolide => "Болид",
            SkyEventKind.DebrisFall => "Обломок",
            SkyEventKind.AsteroidPass => "Осколок астероида",
            _ => "Камень",
        };
        return what + " ударил в " + distance.ToString(CultureInfo.InvariantCulture) + " м " + direction
            + ": воронка, ожог грунта.";
    }

    /// <summary>Строка результата хука (находка, обмен, встреча, сигнал).</summary>
    /// <param name="hook">Выданный хук.</param>
    public static string HookResult(SkyConsequenceHook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        string items = ItemsText(hook.ItemId, hook.Amount, hook.BonusItemId, hook.BonusAmount);
        switch (hook.Kind)
        {
            case SkyConsequenceHookKind.Loot:
                return items.Length > 0 ? "В воронке: " + items + "." : "Воронка от удара: пусто.";

            case SkyConsequenceHookKind.Salvage:
                return items.Length > 0 ? "Среди обломков: " + items + "." : "Обломки разбросаны по грунту.";

            case SkyConsequenceHookKind.Aid:
                return items.Length > 0 ? "Капсула села: " + items + "." : "Капсула села в стороне: маяк активен.";

            case SkyConsequenceHookKind.Trade:
                int discount = (int)Math.Round((1.0 - hook.PriceFactor) * 100.0, MidpointRounding.AwayFromZero);
                string price = discount > 0
                    ? "цены −" + discount.ToString(CultureInfo.InvariantCulture) + " %"
                    : discount < 0
                        ? "наценка +" + (-discount).ToString(CultureInfo.InvariantCulture) + " %"
                        : "цены обычные";
                return (hook.ShipRole == SkyEventShipRole.Trade ? "Торговец на связи: " : "Станция на связи: ")
                    + price + ", можно сбыть груз.";

            case SkyConsequenceHookKind.Encounter:
                return hook.ShipRole switch
                {
                    SkyEventShipRole.Pirate => "Пираты заметили вас: встреча у площадки.",
                    SkyEventShipRole.Patrol => "Патруль вызывает на проверку: приготовьте документы.",
                    SkyEventShipRole.Cult => "«Сектанты» рядом: проповедь слышно у площадки.",
                    _ => "Чужой борт над площадкой: возможна встреча.",
                };

            case SkyConsequenceHookKind.Signal:
                return "Ретранслятор над площадкой: сигнал стабилен, помехи снимаются.";

            default:
                return "Событие неба отмечено в журнале.";
        }
    }

    private static string ItemsText(int itemId, int amount, int bonusItemId, int bonusAmount)
    {
        string main = itemId != 0 && amount > 0
            ? ItemName(itemId) + " ×" + amount.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        string bonus = bonusItemId != 0 && bonusAmount > 0
            ? ItemName(bonusItemId) + " ×" + bonusAmount.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        if (main.Length == 0)
        {
            return bonus;
        }

        return bonus.Length == 0 ? main : main + " + " + bonus;
    }

    private static string ItemName(int itemId)
        => ItemDefs.TryGet(itemId, out ItemDef? definition) ? definition.Name : "предмет #" + itemId.ToString(CultureInfo.InvariantCulture);

    private static string Rate(double value, string format)
        => value.ToString(format, CultureInfo.InvariantCulture) + "/с";

    private static string Signed(double value)
    {
        double rounded = Math.Round(value, MidpointRounding.AwayFromZero);
        return (rounded >= 0.0 ? "+" : string.Empty) + rounded.ToString("0", CultureInfo.InvariantCulture);
    }

    private static void Add(List<string> parts, bool condition, string text)
    {
        if (condition && parts.Count < MaxWarningParts)
        {
            parts.Add(text);
        }
    }

    private static string Join(List<string> parts)
    {
        var builder = new System.Text.StringBuilder();
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(parts[i]);
        }

        return builder.ToString();
    }
}

/// <summary>
/// Сохраняемое состояние последствий событий неба: накопленный урон/доза/токсины, заряд щита,
/// выданные хуки и строки результатов.
/// </summary>
/// <remarks>
/// <para>
/// Сериализуется в JSON инвариантной культуры (как <see cref="SkyEventState"/>). Состояние не
/// входит в <c>SimulationSnapshot</c> и не меняет digest/golden: это аддитивный слой, который
/// можно потерять без последствий для мира.
/// </para>
/// <para>
/// Накопленные величины ограничены сверху, списки — кольцевые (старые записи вытесняются).
/// </para>
/// </remarks>
public sealed class SkyConsequenceState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число разрешённых идентификаторов (хуков/ударов) в истории.</summary>
    public const int MaxResolvedIds = 128;

    /// <summary>Максимальное число идентификаторов попавших ударов в истории.</summary>
    public const int MaxImpactIds = 64;

    /// <summary>Максимум ожидающих хуков в состоянии.</summary>
    public const int MaxPendingHooks = 32;

    /// <summary>Максимум записей результатов в состоянии.</summary>
    public const int MaxResults = 32;

    /// <summary>Максимальная длина текстового поля.</summary>
    public const int MaxTextLength = 160;

    /// <summary>Предел накопленного урона.</summary>
    public const double MaxAccumulatedDamage = 100.0;

    /// <summary>Предел накопленной радиационной дозы.</summary>
    public const double MaxRadiationDose = 100.0;

    /// <summary>Предел накопленной токсичной нагрузки.</summary>
    public const double MaxToxicityLoad = 100.0;

    /// <summary>Предел хранимой температуры площадки, °C.</summary>
    public const double MaxAbsTemperatureC = 200.0;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога событий неба.</summary>
    public int ContentVersion { get; set; } = SkyEventSeeds.ContentVersion;

    /// <summary>Версия таблицы правил последствий.</summary>
    public int RulesetVersion { get; set; } = SkyConsequenceRules.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс планеты (−1, если неизвестна).</summary>
    public int BodyIndex { get; set; } = -1;

    /// <summary>Сид планеты.</summary>
    public ulong PlanetSeed { get; set; }

    /// <summary>Накопленный урон (единицы здоровья), 0..<see cref="MaxAccumulatedDamage"/>.</summary>
    public double DamageTaken { get; set; }

    /// <summary>Накопленная радиационная доза, 0..<see cref="MaxRadiationDose"/>.</summary>
    public double RadiationDose { get; set; }

    /// <summary>Накопленная токсичная нагрузка, 0..<see cref="MaxToxicityLoad"/>.</summary>
    public double ToxicityLoad { get; set; }

    /// <summary>Заряд щита 0..1.</summary>
    public double ShieldCharge { get; set; } = 1.0;

    /// <summary>Текущий сдвиг температуры площадки от событий неба, °C.</summary>
    public double TemperatureC { get; set; }

    /// <summary>Игровая секунда последнего шага.</summary>
    public double LastStepSecond { get; set; }

    /// <summary>Сколько хуков выдано всего.</summary>
    public long HookCount { get; set; }

    /// <summary>Разрешённые идентификаторы (хуки и удары), старые вытесняются.</summary>
    public List<ulong> ResolvedIds { get; set; } = new();

    /// <summary>Идентификаторы ударов, которые попали (для гейта ожогового лута).</summary>
    public List<ulong> ImpactIds { get; set; } = new();

    /// <summary>Ожидающие применения хуки (старые вытесняются).</summary>
    public List<SkyConsequenceHook> PendingHooks { get; set; } = new();

    /// <summary>Последние строки результатов (старые → новые).</summary>
    public List<ResultEntryData> Results { get; set; } = new();

    /// <summary>Создаёт пустое состояние для контекста планеты.</summary>
    /// <param name="context">Контекст планеты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public static SkyConsequenceState Create(SkyEventPlanetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new SkyConsequenceState
        {
            WorldSeed = context.WorldSeed,
            GalaxyIndex = context.GalaxyIndex,
            SystemIndex = context.SystemIndex,
            BodyIndex = context.BodyIndex,
            PlanetSeed = context.PlanetSeed,
        };
    }

    /// <summary>Разрешён ли уже идентификатор (хук или удар).</summary>
    /// <param name="id">Идентификатор.</param>
    public bool HasResolved(ulong id)
    {
        if (id == 0UL || ResolvedIds is null)
        {
            return false;
        }

        for (int i = 0; i < ResolvedIds.Count; i++)
        {
            if (ResolvedIds[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Помечает идентификатор разрешённым (повторный вызов ничего не меняет).</summary>
    /// <param name="id">Идентификатор.</param>
    public void MarkResolved(ulong id)
    {
        if (id == 0UL)
        {
            return;
        }

        ResolvedIds ??= new List<ulong>();
        if (HasResolved(id))
        {
            return;
        }

        ResolvedIds.Add(id);
        TrimFront(ResolvedIds, MaxResolvedIds);
    }

    /// <summary>Попал ли удар с данным идентификатором.</summary>
    /// <param name="id">Идентификатор удара.</param>
    public bool HasImpact(ulong id)
    {
        if (id == 0UL || ImpactIds is null)
        {
            return false;
        }

        for (int i = 0; i < ImpactIds.Count; i++)
        {
            if (ImpactIds[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Помечает удар попавшим (повторный вызов ничего не меняет).</summary>
    /// <param name="id">Идентификатор удара.</param>
    public void MarkImpact(ulong id)
    {
        if (id == 0UL)
        {
            return;
        }

        ImpactIds ??= new List<ulong>();
        if (HasImpact(id))
        {
            return;
        }

        ImpactIds.Add(id);
        TrimFront(ImpactIds, MaxImpactIds);
    }

    /// <summary>Добавляет хук в очередь (с дедупликацией по идентификатору и ограничением размера).</summary>
    /// <param name="hook">Хук.</param>
    /// <returns><see langword="true"/>, если хук добавлен впервые.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="hook"/> равен <see langword="null"/>.</exception>
    public bool AddHook(SkyConsequenceHook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        PendingHooks ??= new List<SkyConsequenceHook>();
        for (int i = 0; i < PendingHooks.Count; i++)
        {
            if (PendingHooks[i] is not null && PendingHooks[i].Id == hook.Id && hook.Id != 0UL)
            {
                return false;
            }
        }

        PendingHooks.Add(hook);
        while (PendingHooks.Count > MaxPendingHooks)
        {
            PendingHooks.RemoveAt(0);
        }

        HookCount = Math.Max(0L, HookCount) + 1L;
        return true;
    }

    /// <summary>
    /// Забирает накопленные хуки из очереди и очищает её: мир/экономика применяют их сами,
    /// ядро последствий ничего не выдаёт напрямую.
    /// </summary>
    /// <returns>Копия очереди хуков (может быть пустой); счётчик <see cref="HookCount"/> не меняется.</returns>
    public IReadOnlyList<SkyConsequenceHook> DrainHooks()
    {
        PendingHooks ??= new List<SkyConsequenceHook>();
        if (PendingHooks.Count == 0)
        {
            return Array.Empty<SkyConsequenceHook>();
        }

        var drained = new List<SkyConsequenceHook>(PendingHooks);
        PendingHooks.Clear();
        return drained;
    }

    /// <summary>Добавляет строку результата с игровой секундой.</summary>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="text">Текст результата.</param>
    public void AddResult(double second, string? text)
    {
        Results ??= new List<ResultEntryData>();
        Results.Add(new ResultEntryData
        {
            Second = double.IsFinite(second) ? Math.Max(0.0, second) : 0.0,
            Text = Trim(text),
        });
        while (Results.Count > MaxResults)
        {
            Results.RemoveAt(0);
        }
    }

    /// <summary>Очищает накопленные последствия и списки, сохраняя привязку к планете.</summary>
    public void Clear()
    {
        DamageTaken = 0.0;
        RadiationDose = 0.0;
        ToxicityLoad = 0.0;
        ShieldCharge = 1.0;
        TemperatureC = 0.0;
        LastStepSecond = 0.0;
        HookCount = 0L;
        ResolvedIds = new List<ulong>();
        ImpactIds = new List<ulong>();
        PendingHooks = new List<SkyConsequenceHook>();
        Results = new List<ResultEntryData>();
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, дедупликация, отброшенные записи).</summary>
    public SkyConsequenceState Clamped()
    {
        var result = new SkyConsequenceState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            RulesetVersion = Math.Max(0, RulesetVersion),
            WorldSeed = WorldSeed,
            GalaxyIndex = Math.Clamp(GalaxyIndex, 0, 255),
            SystemIndex = Math.Max(0, SystemIndex),
            BodyIndex = BodyIndex < -1 ? -1 : BodyIndex,
            PlanetSeed = PlanetSeed,
            DamageTaken = ClampFinite(DamageTaken, 0.0, MaxAccumulatedDamage),
            RadiationDose = ClampFinite(RadiationDose, 0.0, MaxRadiationDose),
            ToxicityLoad = ClampFinite(ToxicityLoad, 0.0, MaxToxicityLoad),
            ShieldCharge = ClampFinite(ShieldCharge, 0.0, 1.0),
            TemperatureC = ClampFinite(TemperatureC, -MaxAbsTemperatureC, MaxAbsTemperatureC),
            LastStepSecond = ClampFinite(LastStepSecond, 0.0, double.MaxValue),
            HookCount = Math.Max(0L, HookCount),
        };

        var seenResolved = new HashSet<ulong>();
        var resolved = new List<ulong>();
        AddUniqueIds(ResolvedIds, resolved, seenResolved, MaxResolvedIds);
        result.ResolvedIds = resolved;

        var seenImpact = new HashSet<ulong>();
        var impacts = new List<ulong>();
        AddUniqueIds(ImpactIds, impacts, seenImpact, MaxImpactIds);
        result.ImpactIds = impacts;

        var seenHooks = new HashSet<ulong>();
        var hooks = new List<SkyConsequenceHook>();
        IReadOnlyList<SkyConsequenceHook> pending = PendingHooks ?? (IReadOnlyList<SkyConsequenceHook>)Array.Empty<SkyConsequenceHook>();
        for (int i = 0; i < pending.Count; i++)
        {
            SkyConsequenceHook? hook = pending[i];
            if (hook is null || (hook.Id != 0UL && !seenHooks.Add(hook.Id)))
            {
                continue;
            }

            hooks.Add(new SkyConsequenceHook
            {
                Id = hook.Id,
                Kind = hook.Kind,
                EventId = hook.EventId,
                EventTypeId = Trim(hook.EventTypeId),
                Second = ClampFinite(hook.Second, 0.0, double.MaxValue),
                ItemId = Math.Max(0, hook.ItemId),
                Amount = Math.Clamp(hook.Amount, 0, SkyConsequenceProfile.MaxItems),
                BonusItemId = Math.Max(0, hook.BonusItemId),
                BonusAmount = Math.Clamp(hook.BonusAmount, 0, SkyConsequenceProfile.MaxItems),
                DangerLevel = Math.Clamp(hook.DangerLevel, 0, 3),
                PriceFactor = ClampFinite(
                    hook.PriceFactor,
                    SkyConsequenceProfile.MinPriceFactor,
                    SkyConsequenceProfile.MaxPriceFactor),
                ShipRole = hook.ShipRole,
                Text = Trim(hook.Text),
            });
        }

        TrimFront(hooks, MaxPendingHooks);
        result.PendingHooks = hooks;

        var results = new List<ResultEntryData>();
        IReadOnlyList<ResultEntryData> entries = Results ?? (IReadOnlyList<ResultEntryData>)Array.Empty<ResultEntryData>();
        for (int i = 0; i < entries.Count; i++)
        {
            ResultEntryData? entry = entries[i];
            if (entry is null || string.IsNullOrWhiteSpace(entry.Text))
            {
                continue;
            }

            results.Add(new ResultEntryData
            {
                Second = ClampFinite(entry.Second, 0.0, double.MaxValue),
                Text = Trim(entry.Text),
            });
        }

        TrimFront(results, MaxResults);
        result.Results = results;
        return result;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние последствий.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SkyConsequenceState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static SkyConsequenceState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние последствий событий неба.");
        }

        try
        {
            SkyConsequenceState? state = JsonConvert.DeserializeObject<SkyConsequenceState>(json, JsonSettings);
            if (state is null)
            {
                throw new InvalidDataException("Состояние последствий событий неба не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние последствий событий неба повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и типизированный
    /// статус, а частично испорченные поля — <see cref="SkyConsequenceLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное (возможно, исправленное) состояние; никогда не <see langword="null"/>.</param>
    public static SkyConsequenceLoadStatus TryLoad(string? json, out SkyConsequenceState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new SkyConsequenceState();
            return SkyConsequenceLoadStatus.Empty;
        }

        SkyConsequenceState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new SkyConsequenceState();
            return SkyConsequenceLoadStatus.Corrupt;
        }

        SkyConsequenceState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(ToJson(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? SkyConsequenceLoadStatus.Ok
            : SkyConsequenceLoadStatus.Repaired;
    }

    private static void AddUniqueIds(List<ulong>? source, List<ulong> target, HashSet<ulong> seen, int max)
    {
        if (source is null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            ulong id = source[i];
            if (id != 0UL && seen.Add(id))
            {
                target.Add(id);
            }
        }

        TrimFront(target, max);
    }

    private static void TrimFront<T>(List<T> list, int max)
    {
        while (list.Count > max)
        {
            list.RemoveAt(0);
        }
    }

    private static double ClampFinite(double value, double min, double max)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : min;

    private static string Trim(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= MaxTextLength ? trimmed : trimmed.Substring(0, MaxTextLength);
    }

    /// <summary>Запись результата события в журнале последствий.</summary>
    public sealed class ResultEntryData
    {
        /// <summary>Игровая секунда.</summary>
        public double Second { get; set; }

        /// <summary>Текст результата.</summary>
        public string Text { get; set; } = string.Empty;
    }
}

/// <summary>
/// Детерминированный расчёт последствий событий неба на поверхности: урон/ожог, токсины, радиация,
/// видимость/свет/температура, помехи/электроника/щит, а также хуки наград и встреч.
/// </summary>
/// <remarks>
/// <para>
/// Ядро чистое и не зависит от движка: оно не меняет <c>SimulationSnapshot</c>, инвентарь, здоровье
/// или экономику. Наружу отдаются только <see cref="SkyConsequenceModifiers"/> и данные-хуки
/// <see cref="SkyConsequenceHook"/>; применение — забота мира/представления.
/// </para>
/// <para>
/// Детерминизм: все броски (попадание удара, шанс и количество лута) выводятся из
/// <see cref="SkyEventInstance.Seed"/> и <see cref="SkyEventInstance.Id"/> через
/// <see cref="SkyEventSeeds.Mix"/>; встроенный ГПСЧ, часы реального времени, глобальные уникальные
/// идентификаторы и строковые хеши не используются.
/// Каждый хук и удар выдаётся ровно один раз за событие и только внутри его окна.
/// </para>
/// <para>
/// Шаг устойчив к большим/отрицательным дельтам: время между шагами ограничено
/// <see cref="MaxStepSeconds"/>, урон и дозы за шаг и суммарно ограничены константами.
/// </para>
/// </remarks>
public sealed class SkyEventConsequences
{
    /// <summary>Максимальная дельта времени, учитываемая за один шаг, секунды.</summary>
    public const double MaxStepSeconds = 0.5;

    /// <summary>Максимальный урон за один шаг (включая удар), единиц здоровья.</summary>
    public const double MaxDamagePerStep = 24.0;

    /// <summary>Максимальная доза/токсичная нагрузка за один шаг.</summary>
    public const double MaxDosePerStep = 2.0;

    /// <summary>Скорость естественного спада радиационной дозы, единиц в секунду.</summary>
    public const double RadiationDecayPerSecond = 0.04;

    /// <summary>Скорость естественного спада токсичной нагрузки, единиц в секунду.</summary>
    public const double ToxicityDecayPerSecond = 0.08;

    /// <summary>Скорость возврата температуры площадки к норме, °C в секунду.</summary>
    public const double TemperatureReturnPerSecond = 2.0;

    /// <summary>Скорость подзарядки щита вне вспышки, доля заряда в секунду.</summary>
    public const double ShieldRechargePerSecond = 0.03;

    /// <summary>Доля урона, остающаяся при полном укрытии (10 %).</summary>
    public const double ShelterDamageFactor = 0.9;

    /// <summary>Доля радиации, остающаяся при полном укрытии (5 %).</summary>
    public const double ShelterRadiationFactor = 0.95;

    /// <summary>Доля урона, остающаяся при полной защите скафандра (40 %).</summary>
    public const double ProtectionDamageFactor = 0.6;

    /// <summary>Доля радиации, остающаяся при полной защите скафандра (50 %).</summary>
    public const double ProtectionRadiationFactor = 0.5;

    /// <summary>Доля риска электроники при включённом щите (40 %).</summary>
    public const double ShieldElectronicsFactor = 0.4;

    /// <summary>Минимальная интенсивность, при которой последствия считаются активными.</summary>
    public const double MinActiveIntensity = 0.01;

    private const ulong ImpactSalt = 0x1A2B3C4D5E6F7081UL;
    private const ulong HookSalt = 0x2B3C4D5E6F708192UL;
    private const ulong BonusSalt = 0x3C4D5E6F708192A3UL;

    private SkyEventPlanetContext _context;
    private readonly SkyConsequenceState _state;
    private bool _hasClock;
    private double _lastStep;

    /// <summary>Создаёт расчёт последствий для контекста планеты.</summary>
    /// <param name="context">Контекст планеты и наблюдателя.</param>
    /// <param name="state">Готовое состояние; <see langword="null"/> — новое пустое. Копируется с клампами.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public SkyEventConsequences(SkyEventPlanetContext context, SkyConsequenceState? state = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Validate();
        _context = context;
        _state = (state ?? SkyConsequenceState.Create(context)).Clamped();
        _lastStep = _state.LastStepSecond;
        _hasClock = _lastStep > 0.0;
    }

    /// <summary>Контекст планеты, для которого считается шаг.</summary>
    public SkyEventPlanetContext Context => _context;

    /// <summary>Текущее состояние последствий (копия; изменяется только шагами).</summary>
    public SkyConsequenceState State => _state;

    /// <summary>
    /// Переключает расчёт на новый контекст (сторона дня, место наблюдения), сохраняя накопленные
    /// последствия: восход солнца или смена наблюдения не должны обнулять дозу и заряд щита.
    /// </summary>
    /// <param name="context">Новый контекст планеты.</param>
    /// <param name="simTime">Текущее игровое время, секунды.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public void Reconfigure(SkyEventPlanetContext context, double simTime)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Validate();
        _context = context;
        _hasClock = double.IsFinite(simTime);
        _lastStep = _hasClock ? Math.Max(0.0, simTime) : 0.0;
        _state.LastStepSecond = _lastStep;
    }

    /// <summary>Сбрасывает расчёт для нового контекста и обнуляет накопленные последствия.</summary>
    /// <param name="context">Новый контекст планеты.</param>
    /// <param name="simTime">Текущее игровое время, секунды.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public void Reset(SkyEventPlanetContext context, double simTime)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Validate();
        _context = context;
        _state.Clear();
        _state.WorldSeed = context.WorldSeed;
        _state.GalaxyIndex = context.GalaxyIndex;
        _state.SystemIndex = context.SystemIndex;
        _state.BodyIndex = context.BodyIndex;
        _state.PlanetSeed = context.PlanetSeed;
        _hasClock = double.IsFinite(simTime);
        _lastStep = _hasClock ? Math.Max(0.0, simTime) : 0.0;
        _state.LastStepSecond = _lastStep;
    }

    /// <summary>
    /// Продвигает последствия на один шаг для активного (самого заметного) события неба.
    /// </summary>
    /// <param name="primary">Активное событие или <see langword="null"/>, если небо спокойно.</param>
    /// <param name="simTime">Игровое время, секунды.</param>
    /// <param name="input">Условия наблюдателя; <see langword="null"/> — <see cref="SkyConsequenceInput.Default"/>.</param>
    /// <returns>Последствия, новые хуки, предупреждения и строки результатов шага.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public SkyConsequenceStepResult Step(SkyEventInstance? primary, double simTime, SkyConsequenceInput? input = null)
    {
        if (!double.IsFinite(simTime))
        {
            throw new ArgumentOutOfRangeException(nameof(simTime), simTime, "Время должно быть конечным.");
        }

        SkyConsequenceInput effective = (input ?? SkyConsequenceInput.Default).Clamped();
        double delta = 0.0;
        if (_hasClock && simTime > _lastStep)
        {
            delta = Math.Min(simTime - _lastStep, MaxStepSeconds);
        }

        _hasClock = true;
        _lastStep = simTime;
        _state.LastStepSecond = simTime;

        // Естественный спад идёт всегда, в том числе под событием: дозиметр/фильтры успевают отдохнуть.
        double doseBefore = _state.RadiationDose;
        double toxicityBefore = _state.ToxicityLoad;
        _state.RadiationDose = Math.Max(0.0, _state.RadiationDose - (RadiationDecayPerSecond * delta));
        _state.ToxicityLoad = Math.Max(0.0, _state.ToxicityLoad - (ToxicityDecayPerSecond * delta));
        bool changed = delta > 0.0
            && (Math.Abs(doseBefore - _state.RadiationDose) > 1e-12
                || Math.Abs(toxicityBefore - _state.ToxicityLoad) > 1e-12);

        SkyConsequenceProfile? profile = null;
        double intensity = 0.0;
        if (primary is not null && primary.IsActiveAt(simTime))
        {
            SkyConsequenceProfile candidate = SkyConsequenceRules.For(primary.Kind);
            if (!(candidate.GroundOnly && !_context.IsGround))
            {
                intensity = Clamp01(primary.IntensityAt(simTime));
                if (intensity >= MinActiveIntensity)
                {
                    profile = candidate;
                }
            }
        }

        if (profile is null || primary is null)
        {
            return NeutralStep(simTime, delta, changed);
        }

        return ActiveStep(primary, profile, intensity, simTime, delta, effective);
    }

    private SkyConsequenceStepResult NeutralStep(double simTime, double delta, bool changed)
    {
        bool shieldCharged = false;
        if (delta > 0.0 && _state.ShieldCharge < 1.0)
        {
            _state.ShieldCharge = Math.Min(1.0, _state.ShieldCharge + (ShieldRechargePerSecond * delta));
            shieldCharged = true;
        }

        bool temperatureReturned = false;
        if (delta > 0.0 && _state.TemperatureC != 0.0)
        {
            double step = TemperatureReturnPerSecond * delta;
            _state.TemperatureC = Math.Abs(_state.TemperatureC) <= step
                ? 0.0
                : _state.TemperatureC - (Math.Sign(_state.TemperatureC) * step);
            temperatureReturned = true;
        }

        return new SkyConsequenceStepResult(
            simTime,
            false,
            SkyConsequenceModifiers.Neutral,
            Array.Empty<SkyConsequenceHook>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            string.Empty,
            0.0,
            0.0,
            0.0,
            changed || shieldCharged || temperatureReturned);
    }

    private SkyConsequenceStepResult ActiveStep(
        SkyEventInstance primary,
        SkyConsequenceProfile profile,
        double intensity,
        double simTime,
        double delta,
        SkyConsequenceInput input)
    {
        PlanetType planetType = _context.PlanetType;
        double exposure = (1.0 - (input.Shelter01 * ShelterDamageFactor))
            * (1.0 - (input.Protection01 * ProtectionDamageFactor));
        double radiationExposure = (1.0 - (input.Shelter01 * ShelterRadiationFactor))
            * (1.0 - (input.Protection01 * ProtectionRadiationFactor));

        double damagePerSecond = ClampRange(
            profile.DamagePerSecond * intensity * exposure * BiomeDamageMultiplier(planetType),
            0.0,
            SkyConsequenceProfile.MaxDamagePerSecond);
        double toxicityPerSecond = ClampRange(
            profile.ToxicityPerSecond * intensity * exposure * BiomeToxicityMultiplier(planetType),
            0.0,
            SkyConsequenceProfile.MaxDosePerSecond);
        double radiationPerSecond = ClampRange(
            profile.RadiationPerSecond * intensity * radiationExposure * BiomeRadiationMultiplier(planetType),
            0.0,
            SkyConsequenceProfile.MaxDosePerSecond);
        double shielding = Clamp01(profile.RadiationShielding01 * intensity);
        double visibility = ClampRange(1.0 - ((1.0 - profile.Visibility01) * intensity), 0.0, 1.0);
        double light = ClampRange(1.0 + ((profile.Light01 - 1.0) * intensity), 0.0, 1.5);
        double temperature = profile.TemperatureDeltaC * intensity;
        double signal = Clamp01(profile.SignalInterference01 * intensity);
        double electronics = Clamp01(
            profile.ElectronicsRisk01 * intensity * (input.ShieldOnline ? ShieldElectronicsFactor : 1.0));
        double shieldDrain = input.ShieldOnline
            ? ClampRange(profile.ShieldDrainPerSecond * intensity, 0.0, SkyConsequenceProfile.MaxShieldDrainPerSecond)
            : 0.0;

        var hooks = new List<SkyConsequenceHook>(1);
        var warnings = new List<string>(2);
        var results = new List<string>(2);

        double damageApplied = ApplyDamage(primary, profile, damagePerSecond, exposure, planetType, simTime, delta, results);
        double radiationApplied = ApplyDose(
            _state.RadiationDose,
            radiationPerSecond,
            delta,
            SkyConsequenceState.MaxRadiationDose,
            out double radiationDose);
        _state.RadiationDose = radiationDose;
        double toxicityApplied = ApplyDose(
            _state.ToxicityLoad,
            toxicityPerSecond,
            delta,
            SkyConsequenceState.MaxToxicityLoad,
            out double toxicityLoad);
        _state.ToxicityLoad = toxicityLoad;
        bool shieldChanged = ApplyShield(shieldDrain, delta, results, primary, simTime);
        bool temperatureChanged = Math.Abs(_state.TemperatureC - temperature) > 1e-9;
        _state.TemperatureC = temperature;

        ApplyHook(primary, profile, simTime, hooks, results);

        var modifiers = new SkyConsequenceModifiers(
            true,
            primary.Kind,
            primary.Id,
            primary.Title,
            intensity,
            Math.Clamp(primary.DangerLevel, 0, 3),
            damagePerSecond,
            toxicityPerSecond,
            radiationPerSecond,
            shielding,
            visibility,
            light,
            temperature,
            signal,
            electronics,
            shieldDrain);

        string summary = SkyConsequenceText.EffectsLine(modifiers);
        if (primary.DangerLevel >= 1 && !string.IsNullOrEmpty(profile.WarningText))
        {
            warnings.Add(profile.WarningText);
        }

        if (summary.Length > 0)
        {
            warnings.Add(summary);
        }

        bool changed = damageApplied > 0.0
            || radiationApplied > 0.0
            || toxicityApplied > 0.0
            || shieldChanged
            || temperatureChanged
            || hooks.Count > 0
            || results.Count > 0;

        return new SkyConsequenceStepResult(
            simTime,
            true,
            modifiers,
            hooks.Count == 0 ? Array.Empty<SkyConsequenceHook>() : hooks,
            warnings.Count == 0 ? Array.Empty<string>() : warnings,
            results.Count == 0 ? Array.Empty<string>() : results,
            summary,
            damageApplied,
            radiationApplied,
            toxicityApplied,
            changed);
    }

    private double ApplyDamage(
        SkyEventInstance primary,
        SkyConsequenceProfile profile,
        double damagePerSecond,
        double exposure,
        PlanetType planetType,
        double simTime,
        double delta,
        List<string> results)
    {
        double burst = 0.0;
        if (profile.ImpactChanceBasisPoints > 0)
        {
            ulong impactId = SkyEventSeeds.Mix(primary.Id ^ ImpactSalt ^ (ulong)(int)primary.Kind);
            if (!_state.HasResolved(impactId))
            {
                double impactSecond = primary.StartSeconds + (primary.DurationSeconds * profile.ImpactFraction);
                if (simTime >= impactSecond)
                {
                    _state.MarkResolved(impactId);
                    ulong roll = SkyEventSeeds.Mix(primary.Seed ^ ImpactSalt ^ (ulong)(int)primary.Kind);
                    if (SkyEventSeeds.BasisPoints(roll) < profile.ImpactChanceBasisPoints)
                    {
                        _state.MarkImpact(impactId);
                        burst = profile.ImpactBurstDamage * exposure * BiomeDamageMultiplier(planetType);
                        string text = SkyConsequenceText.ImpactResult(primary, profile, roll);
                        _state.AddResult(simTime, text);
                        results.Add(text);
                    }
                }
            }
        }

        double raw = (damagePerSecond * delta) + burst;
        double applied = ClampRange(raw, 0.0, MaxDamagePerStep);
        double before = _state.DamageTaken;
        _state.DamageTaken = ClampRange(_state.DamageTaken + applied, 0.0, SkyConsequenceState.MaxAccumulatedDamage);
        return _state.DamageTaken - before;
    }

    private static double ApplyDose(double current, double ratePerSecond, double delta, double max, out double updated)
    {
        double applied = ClampRange(ratePerSecond * delta, 0.0, MaxDosePerStep);
        if (applied <= 0.0)
        {
            updated = current;
            return 0.0;
        }

        updated = ClampRange(current + applied, 0.0, max);
        return updated - current;
    }

    private bool ApplyShield(double drainPerSecond, double delta, List<string> results, SkyEventInstance primary, double simTime)
    {
        if (drainPerSecond > 0.0 && delta > 0.0)
        {
            double before = _state.ShieldCharge;
            _state.ShieldCharge = Clamp01(_state.ShieldCharge - (drainPerSecond * delta));
            if (before > 0.0 && _state.ShieldCharge <= 0.0)
            {
                string text = "Щит разряжен вспышкой: " + primary.Title.ToLowerInvariant() + ".";
                _state.AddResult(simTime, text);
                results.Add(text);
            }

            return Math.Abs(_state.ShieldCharge - before) > 1e-12;
        }

        if (delta > 0.0 && _state.ShieldCharge < 1.0)
        {
            _state.ShieldCharge = Math.Min(1.0, _state.ShieldCharge + (ShieldRechargePerSecond * delta));
            return true;
        }

        return false;
    }

    private void ApplyHook(
        SkyEventInstance primary,
        SkyConsequenceProfile profile,
        double simTime,
        List<SkyConsequenceHook> hooks,
        List<string> results)
    {
        if (profile.HookKind == SkyConsequenceHookKind.None)
        {
            return;
        }

        // Ожоговый лут/разбор имеет смысл только если удар действительно попал.
        if (profile.ImpactChanceBasisPoints > 0)
        {
            ulong impactId = SkyEventSeeds.Mix(primary.Id ^ ImpactSalt ^ (ulong)(int)primary.Kind);
            if (!_state.HasImpact(impactId))
            {
                return;
            }
        }

        ulong hookId = SkyEventSeeds.Mix(primary.Id ^ HookSalt ^ (ulong)(int)profile.HookKind);
        if (_state.HasResolved(hookId))
        {
            return;
        }

        double hookSecond = primary.StartSeconds + (primary.DurationSeconds * profile.HookFraction);
        if (simTime < hookSecond || simTime >= primary.EndSeconds)
        {
            return;
        }

        _state.MarkResolved(hookId);
        ulong roll = SkyEventSeeds.Mix(primary.Seed ^ HookSalt ^ (ulong)(int)profile.HookKind);
        if (SkyEventSeeds.BasisPoints(roll) >= profile.HookChanceBasisPoints)
        {
            return;
        }

        int itemId = 0;
        int amount = 0;
        int bonusItemId = 0;
        int bonusAmount = 0;
        if ((profile.HookKind is SkyConsequenceHookKind.Loot or SkyConsequenceHookKind.Salvage or SkyConsequenceHookKind.Aid)
            && profile.HookItemId != 0)
        {
            itemId = profile.HookItemId;
            int span = profile.HookMaxItems - profile.HookMinItems + 1;
            amount = span <= 1
                ? profile.HookMinItems
                : profile.HookMinItems + (int)((roll >> 20) % (ulong)span);
            amount = Math.Clamp(amount, 0, SkyConsequenceProfile.MaxItems);
            if (profile.BonusItemId != 0 && profile.BonusChanceBasisPoints > 0)
            {
                ulong bonusRoll = SkyEventSeeds.Mix(roll ^ BonusSalt);
                if (SkyEventSeeds.BasisPoints(bonusRoll) < profile.BonusChanceBasisPoints)
                {
                    bonusItemId = profile.BonusItemId;
                    bonusAmount = 1;
                }
            }
        }

        var hook = new SkyConsequenceHook
        {
            Id = hookId,
            Kind = profile.HookKind,
            EventId = primary.Id,
            EventTypeId = primary.TypeId,
            Second = simTime,
            ItemId = itemId,
            Amount = amount,
            BonusItemId = bonusItemId,
            BonusAmount = bonusAmount,
            DangerLevel = Math.Clamp(primary.DangerLevel, 0, 3),
            PriceFactor = profile.TradePriceFactor,
            ShipRole = profile.HookKind is SkyConsequenceHookKind.Trade or SkyConsequenceHookKind.Encounter
                ? primary.ShipRole
                : null,
        };
        string text = SkyConsequenceText.HookResult(hook);
        hook = hook with { Text = text };
        if (!_state.AddHook(hook))
        {
            return;
        }

        _state.AddResult(simTime, text);
        hooks.Add(hook);
        results.Add(text);
    }

    private static double BiomeDamageMultiplier(PlanetType type) => type switch
    {
        PlanetType.Volcanic => 1.25,
        PlanetType.Toxic => 1.15,
        _ => 1.0,
    };

    private static double BiomeToxicityMultiplier(PlanetType type) => type switch
    {
        PlanetType.Toxic => 1.6,
        PlanetType.Jungle => 1.15,
        PlanetType.Radioactive => 1.25,
        PlanetType.Oceanic => 1.0,
        _ => 1.0,
    };

    private static double BiomeRadiationMultiplier(PlanetType type) => type switch
    {
        PlanetType.Radioactive => 2.0,
        PlanetType.Exotic => 1.3,
        PlanetType.Toxic => 1.2,
        _ => 1.0,
    };

    private static double Clamp01(double value) => ClampRange(value, 0.0, 1.0);

    private static double ClampRange(double value, double min, double max)
    {
        if (!double.IsFinite(value))
        {
            return min;
        }

        return value < min ? min : value > max ? max : value;
    }
}
