using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Disasters;

/// <summary>Описание действия экипажа, применимого к бедствию.</summary>
/// <param name="Action">Вид действия.</param>
/// <param name="Code">Стабильный машиночитаемый код действия.</param>
/// <param name="Title">Краткое название действия на русском.</param>
/// <param name="Description">Пояснение для экипажа/журнала.</param>
/// <param name="RequiresPower">Требуется ли энергия реактора.</param>
public sealed record DisasterActionDefinition(
    DisasterActionKind Action,
    string Code,
    string Title,
    string Description,
    bool RequiresPower);

/// <summary>
/// Неизменяемое описание типа бедствия «Течи»: категория, тяжесть, отсеки, скорости,
/// пороги тревог и доступные действия экипажа.
/// </summary>
public sealed class DisasterDefinition
{
    /// <summary>Минимальная длительность телеграфа, секунды.</summary>
    public const double MinTelegraphSeconds = 1.0;

    /// <summary>Максимальная длительность телеграфа, секунды.</summary>
    public const double MaxTelegraphSeconds = 120.0;

    /// <summary>Максимальный кулдаун, секунды.</summary>
    public const int MaxCooldownSeconds = 3600;

    /// <summary>Максимальная длительность активной фазы, секунды.</summary>
    public const double MaxDurationSeconds = 300.0;

    /// <summary>Создаёт описание бедствия с проверкой инвариантов каталога.</summary>
    /// <param name="id">Стабильный идентификатор.</param>
    /// <param name="kind">Тип бедствия.</param>
    /// <param name="title">Название на русском.</param>
    /// <param name="category">Категория.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="minSeverity">Минимальная допустимая тяжесть.</param>
    /// <param name="maxSeverity">Максимальная допустимая тяжесть.</param>
    /// <param name="weight">Базовый вес 1..100.</param>
    /// <param name="compartments">Допустимые отсеки.</param>
    /// <param name="telegraphSeconds">Длительность телеграфа.</param>
    /// <param name="cooldownSeconds">Кулдаун после запуска.</param>
    /// <param name="durationSeconds">Длительность активной фазы (0 — до устранения).</param>
    /// <param name="impactIntervalSeconds">Интервал ударов для метеоритного обстрела (0 — не используется).</param>
    /// <param name="baseRatePerSecond">Базовая скорость основного эффекта.</param>
    /// <param name="spreadRatePerSecond">Скорость распространения/вторичного эффекта.</param>
    /// <param name="magnitude">Базовая величина (первичный импульс/урон).</param>
    /// <param name="alarmMetric">Метрика тревоги/эскалации.</param>
    /// <param name="warningThreshold">Порог предупреждения (чем больше, тем хуже).</param>
    /// <param name="criticalThreshold">Критический порог (чем больше, тем хуже).</param>
    /// <param name="telegraphText">Текст телеграфа.</param>
    /// <param name="description">Лор/пояснение.</param>
    /// <param name="actions">Доступные действия экипажа.</param>
    public DisasterDefinition(
        string id,
        DisasterKind kind,
        string title,
        DisasterCategory category,
        DisasterRarity rarity,
        DisasterSeverity minSeverity,
        DisasterSeverity maxSeverity,
        int weight,
        ShipCompartmentMask compartments,
        double telegraphSeconds,
        int cooldownSeconds,
        double durationSeconds,
        double impactIntervalSeconds,
        double baseRatePerSecond,
        double spreadRatePerSecond,
        double magnitude,
        DisasterAlarmMetric alarmMetric,
        double warningThreshold,
        double criticalThreshold,
        string telegraphText,
        string description,
        DisasterActionDefinition[] actions)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Идентификатор бедствия не может быть пустым.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название бедствия не может быть пустым.", nameof(title));
        }

        if (string.IsNullOrWhiteSpace(telegraphText) || string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Тексты бедствия не могут быть пустыми.", nameof(telegraphText));
        }

        if (minSeverity > maxSeverity)
        {
            throw new ArgumentOutOfRangeException(nameof(minSeverity), minSeverity, "Минимальная тяжесть выше максимальной.");
        }

        if (weight is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "Вес бедствия должен быть в диапазоне 1..100.");
        }

        if (compartments == ShipCompartmentMask.None)
        {
            throw new ArgumentException("Бедствие должно затрагивать хотя бы один отсек.", nameof(compartments));
        }

        if (telegraphSeconds < MinTelegraphSeconds || telegraphSeconds > MaxTelegraphSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(telegraphSeconds), telegraphSeconds, "Недопустимая длительность телеграфа.");
        }

        if (cooldownSeconds < 0 || cooldownSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(cooldownSeconds), cooldownSeconds, "Недопустимый кулдаун.");
        }

        if (durationSeconds < 0.0 || durationSeconds > MaxDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds), durationSeconds, "Недопустимая длительность активной фазы.");
        }

        if (impactIntervalSeconds < 0.0 || impactIntervalSeconds > MaxDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(impactIntervalSeconds), impactIntervalSeconds, "Недопустимый интервал ударов.");
        }

        if (baseRatePerSecond < 0.0 || spreadRatePerSecond < 0.0 || magnitude < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseRatePerSecond), baseRatePerSecond, "Скорости и величина не могут быть отрицательными.");
        }

        if (warningThreshold < 0.0 || criticalThreshold < warningThreshold)
        {
            throw new ArgumentOutOfRangeException(nameof(criticalThreshold), criticalThreshold, "Пороги тревог должны быть неотрицательны и упорядочены.");
        }

        if (actions is null || actions.Length == 0)
        {
            throw new ArgumentException("У бедствия должны быть действия экипажа.", nameof(actions));
        }

        Id = id;
        Kind = kind;
        Title = title;
        Category = category;
        Rarity = rarity;
        MinSeverity = minSeverity;
        MaxSeverity = maxSeverity;
        Weight = weight;
        Compartments = compartments;
        TelegraphSeconds = telegraphSeconds;
        CooldownSeconds = cooldownSeconds;
        DurationSeconds = durationSeconds;
        ImpactIntervalSeconds = impactIntervalSeconds;
        BaseRatePerSecond = baseRatePerSecond;
        SpreadRatePerSecond = spreadRatePerSecond;
        Magnitude = magnitude;
        AlarmMetric = alarmMetric;
        WarningThreshold = warningThreshold;
        CriticalThreshold = criticalThreshold;
        TelegraphText = telegraphText;
        Description = description;
        Actions = Array.AsReadOnly(actions);
    }

    /// <summary>Стабильный идентификатор бедствия.</summary>
    public string Id { get; }

    /// <summary>Тип бедствия.</summary>
    public DisasterKind Kind { get; }

    /// <summary>Название на русском.</summary>
    public string Title { get; }

    /// <summary>Категория.</summary>
    public DisasterCategory Category { get; }

    /// <summary>Редкость.</summary>
    public DisasterRarity Rarity { get; }

    /// <summary>Минимальная допустимая тяжесть.</summary>
    public DisasterSeverity MinSeverity { get; }

    /// <summary>Максимальная допустимая тяжесть.</summary>
    public DisasterSeverity MaxSeverity { get; }

    /// <summary>Базовый вес в выборе директора.</summary>
    public int Weight { get; }

    /// <summary>Допустимые отсеки.</summary>
    public ShipCompartmentMask Compartments { get; }

    /// <summary>Длительность телеграфа, секунды.</summary>
    public double TelegraphSeconds { get; }

    /// <summary>Кулдаун после запуска, секунды.</summary>
    public int CooldownSeconds { get; }

    /// <summary>Длительность активной фазы для временных бедствий (0 — до устранения).</summary>
    public double DurationSeconds { get; }

    /// <summary>Интервал ударов метеоритного обстрела, секунды.</summary>
    public double ImpactIntervalSeconds { get; }

    /// <summary>Базовая скорость основного эффекта (масштабируется тяжестью).</summary>
    public double BaseRatePerSecond { get; }

    /// <summary>Скорость распространения/вторичного эффекта.</summary>
    public double SpreadRatePerSecond { get; }

    /// <summary>Базовая величина первичного импульса/урона.</summary>
    public double Magnitude { get; }

    /// <summary>Метрика тревоги/эскалации (чем больше, тем хуже).</summary>
    public DisasterAlarmMetric AlarmMetric { get; }

    /// <summary>Порог предупреждения метрики.</summary>
    public double WarningThreshold { get; }

    /// <summary>Критический порог метрики.</summary>
    public double CriticalThreshold { get; }

    /// <summary>Текст телеграфа (до начала активной фазы).</summary>
    public string TelegraphText { get; }

    /// <summary>Лор/пояснение.</summary>
    public string Description { get; }

    /// <summary>Доступные действия экипажа.</summary>
    public IReadOnlyList<DisasterActionDefinition> Actions { get; }
}

/// <summary>
/// Каталог бедствий «Течи» Phase 0: 6 типов с детерминированными параметрами и лором.
/// </summary>
public static class DisasterCatalog
{
    /// <summary>Идентификатор бедствия «Перегрев реактора».</summary>
    public const string ReactorOverheatId = "reactor.overheat";

    /// <summary>Идентификатор бедствия «Разгерметизация/пробоина».</summary>
    public const string HullBreachId = "hull.breach";

    /// <summary>Идентификатор бедствия «Отказ гравитации».</summary>
    public const string GravityFailureId = "gravity.failure";

    /// <summary>Идентификатор бедствия «Пожар в отсеке».</summary>
    public const string FireId = "fire.compartment";

    /// <summary>Идентификатор бедствия «Метеоритный обстрел».</summary>
    public const string MeteorBarrageId = "meteor.barrage";

    /// <summary>Идентификатор бедствия «Радиационная вспышка».</summary>
    public const string RadiationFlashId = "radiation.flash";

    private static readonly DisasterDefinition[] DefinitionArray = BuildDefinitions();
    private static readonly Dictionary<DisasterKind, DisasterDefinition> ByKind = BuildIndex();

    /// <summary>Все определения бедствий в стабильном порядке.</summary>
    public static IReadOnlyList<DisasterDefinition> All { get; } = Array.AsReadOnly(DefinitionArray);

    /// <summary>Количество типов бедствий в каталоге.</summary>
    public static int Count => All.Count;

    /// <summary>Возвращает определение по типу бедствия.</summary>
    /// <param name="kind">Тип бедствия.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип не определён.</exception>
    public static DisasterDefinition Get(DisasterKind kind)
    {
        if (!ByKind.TryGetValue(kind, out DisasterDefinition? definition))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип бедствия.");
        }

        return definition;
    }

    /// <summary>Ищет определение по стабильному идентификатору.</summary>
    /// <param name="id">Идентификатор бедствия.</param>
    /// <returns>Определение или <see langword="null"/>.</returns>
    public static DisasterDefinition? FindById(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < DefinitionArray.Length; i++)
        {
            if (string.Equals(DefinitionArray[i].Id, id, StringComparison.Ordinal))
            {
                return DefinitionArray[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает определение по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор бедствия.</param>
    /// <exception cref="KeyNotFoundException">Если бедствие не найдено.</exception>
    public static DisasterDefinition GetById(string id)
    {
        DisasterDefinition? definition = FindById(id);
        if (definition is null)
        {
            throw new KeyNotFoundException($"Бедствие не найдено: {id}.");
        }

        return definition;
    }

    /// <summary>Возвращает маску одного отсека (для неизвестного значения — <see cref="ShipCompartmentMask.None"/>).</summary>
    /// <param name="kind">Отсек.</param>
    public static ShipCompartmentMask ToMask(ShipCompartmentKind kind) => kind switch
    {
        ShipCompartmentKind.Bridge => ShipCompartmentMask.Bridge,
        ShipCompartmentKind.Reactor => ShipCompartmentMask.Reactor,
        ShipCompartmentKind.Engine => ShipCompartmentMask.Engine,
        ShipCompartmentKind.Airlock => ShipCompartmentMask.Airlock,
        ShipCompartmentKind.Quarters => ShipCompartmentMask.Quarters,
        ShipCompartmentKind.Hold => ShipCompartmentMask.Hold,
        _ => ShipCompartmentMask.None,
    };

    /// <summary>Русское название отсека.</summary>
    /// <param name="kind">Отсек.</param>
    public static string CompartmentTitle(ShipCompartmentKind kind) => kind switch
    {
        ShipCompartmentKind.Bridge => "Мостик",
        ShipCompartmentKind.Reactor => "Реакторный отсек",
        ShipCompartmentKind.Engine => "Двигательный отсек",
        ShipCompartmentKind.Airlock => "Шлюз",
        ShipCompartmentKind.Quarters => "Кубрик",
        ShipCompartmentKind.Hold => "Трюм",
        _ => "Неизвестный отсек",
    };

    /// <summary>Стабильный машинный код отсека.</summary>
    /// <param name="kind">Отсек.</param>
    public static string CompartmentCode(ShipCompartmentKind kind) => kind switch
    {
        ShipCompartmentKind.Bridge => "bridge",
        ShipCompartmentKind.Reactor => "reactor",
        ShipCompartmentKind.Engine => "engine",
        ShipCompartmentKind.Airlock => "airlock",
        ShipCompartmentKind.Quarters => "quarters",
        ShipCompartmentKind.Hold => "hold",
        _ => "unknown",
    };

    /// <summary>Масштаб тяжести (Minor 0.6, Moderate 1.0, Severe 1.5, Critical 2.2).</summary>
    /// <param name="severity">Тяжесть.</param>
    public static double SeverityScale(DisasterSeverity severity) => severity switch
    {
        DisasterSeverity.Minor => 0.6,
        DisasterSeverity.Moderate => 1.0,
        DisasterSeverity.Severe => 1.5,
        DisasterSeverity.Critical => 2.2,
        _ => 1.0,
    };

    /// <summary>Стабильный код действия экипажа.</summary>
    /// <param name="action">Действие.</param>
    public static string ActionCode(DisasterActionKind action) => action switch
    {
        DisasterActionKind.SealCompartment => "seal-compartment",
        DisasterActionKind.DumpHeat => "dump-heat",
        DisasterActionKind.ScramReactor => "scram-reactor",
        DisasterActionKind.RestartReactor => "restart-reactor",
        DisasterActionKind.Extinguish => "extinguish",
        DisasterActionKind.EmergencyOxygen => "emergency-oxygen",
        DisasterActionKind.WeldBreach => "weld-breach",
        DisasterActionKind.RepairCompartment => "repair-compartment",
        DisasterActionKind.Dosimetry => "dosimetry",
        DisasterActionKind.RestartGravity => "restart-gravity",
        _ => "unknown",
    };

    /// <summary>Русское название действия экипажа.</summary>
    /// <param name="action">Действие.</param>
    public static string ActionTitle(DisasterActionKind action) => action switch
    {
        DisasterActionKind.SealCompartment => "Перекрыть отсек",
        DisasterActionKind.DumpHeat => "Сбросить тепло",
        DisasterActionKind.ScramReactor => "Заглушить реактор",
        DisasterActionKind.RestartReactor => "Запустить реактор",
        DisasterActionKind.Extinguish => "Тушить пожар",
        DisasterActionKind.EmergencyOxygen => "Аварийный кислород",
        DisasterActionKind.WeldBreach => "Заварить пробоину",
        DisasterActionKind.RepairCompartment => "Ремонт отсека",
        DisasterActionKind.Dosimetry => "Дозиметрия",
        DisasterActionKind.RestartGravity => "Перезапустить гравитацию",
        _ => "Неизвестное действие",
    };

    /// <summary>Название уровня тревоги на русском.</summary>
    /// <param name="level">Уровень тревоги.</param>
    public static string AlarmLevelTitle(DisasterAlarmLevel level) => level switch
    {
        DisasterAlarmLevel.Normal => "Норма",
        DisasterAlarmLevel.Caution => "Внимание",
        DisasterAlarmLevel.Warning => "Предупреждение",
        DisasterAlarmLevel.Critical => "Критическая тревога",
        _ => "Неизвестно",
    };

    private static Dictionary<DisasterKind, DisasterDefinition> BuildIndex()
    {
        var index = new Dictionary<DisasterKind, DisasterDefinition>();
        for (int i = 0; i < DefinitionArray.Length; i++)
        {
            index[DefinitionArray[i].Kind] = DefinitionArray[i];
        }

        return index;
    }

    private static DisasterActionDefinition[] Actions(params DisasterActionKind[] kinds)
    {
        var result = new DisasterActionDefinition[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            DisasterActionKind action = kinds[i];
            bool requiresPower = action switch
            {
                DisasterActionKind.SealCompartment => false,
                DisasterActionKind.ScramReactor => false,
                DisasterActionKind.RestartReactor => false,
                DisasterActionKind.Extinguish => false,
                DisasterActionKind.Dosimetry => false,
                _ => true,
            };
            result[i] = new DisasterActionDefinition(
                action,
                ActionCode(action),
                ActionTitle(action),
                ActionDescription(action),
                requiresPower);
        }

        return result;
    }

    private static string ActionDescription(DisasterActionKind action) => action switch
    {
        DisasterActionKind.SealCompartment => "Изолирует отсек от распространения пожара, утечки и радиации.",
        DisasterActionKind.DumpHeat => "Аварийно снижает тепло реактора; требует энергии и открытого клапана.",
        DisasterActionKind.ScramReactor => "Глушит реактор: нагрев прекращается, энергия пропадает.",
        DisasterActionKind.RestartReactor => "Запускает заглушенный реактор, если он достаточно остыл.",
        DisasterActionKind.Extinguish => "Сбивает интенсивность пожара в отсеке.",
        DisasterActionKind.EmergencyOxygen => "Подаёт кислород и поднимает давление в отсеке.",
        DisasterActionKind.WeldBreach => "Заваривает активную пробоину, накапливая прогресс ремонта.",
        DisasterActionKind.RepairCompartment => "Восстанавливает целостность повреждённого отсека.",
        DisasterActionKind.Dosimetry => "Измеряет радиацию и включает временное экранирование отсека.",
        DisasterActionKind.RestartGravity => "Перезапускает гравитационный контур после отказа.",
        _ => "Действие экипажа.",
    };

    private static DisasterDefinition[] BuildDefinitions()
    {
        DisasterDefinition[] definitions =
        {
            new(
                ReactorOverheatId,
                DisasterKind.ReactorOverheat,
                "Красная зона: перегрев реактора",
                DisasterCategory.Thermal,
                DisasterRarity.Uncommon,
                DisasterSeverity.Minor,
                DisasterSeverity.Critical,
                10,
                ShipCompartmentMask.Reactor,
                8.0,
                180,
                0.0,
                0.0,
                2.2,
                3.0,
                8.0,
                DisasterAlarmMetric.ReactorHeat,
                70.0,
                90.0,
                "Лампа «ТЕПЛО» желтеет: контур охлаждения просит пощады.",
                "Реактор не против. Реактор просто не хочет быть частью солнца.",
                Actions(
                    DisasterActionKind.DumpHeat,
                    DisasterActionKind.ScramReactor,
                    DisasterActionKind.RestartReactor,
                    DisasterActionKind.SealCompartment,
                    DisasterActionKind.RepairCompartment)),
            new(
                HullBreachId,
                DisasterKind.HullBreach,
                "Свисток в обшивке: разгерметизация",
                DisasterCategory.Pressure,
                DisasterRarity.Common,
                DisasterSeverity.Minor,
                DisasterSeverity.Critical,
                12,
                ShipCompartmentMask.All,
                10.0,
                150,
                0.0,
                0.0,
                6.5,
                0.15,
                0.0,
                DisasterAlarmMetric.PressureLoss,
                55.0,
                75.0,
                "ДАТЧИК ДАВЛЕНИЯ: −12%. Где-то свистит обшивка.",
                "Официально это называется «окном для проветривания». Дышите глубже, но не все сразу.",
                Actions(
                    DisasterActionKind.WeldBreach,
                    DisasterActionKind.SealCompartment,
                    DisasterActionKind.EmergencyOxygen,
                    DisasterActionKind.RepairCompartment)),
            new(
                GravityFailureId,
                DisasterKind.GravityFailure,
                "Пол не обязан существовать",
                DisasterCategory.Gravity,
                DisasterRarity.Uncommon,
                DisasterSeverity.Minor,
                DisasterSeverity.Severe,
                8,
                ShipCompartmentMask.All,
                7.0,
                210,
                0.0,
                0.0,
                0.0,
                0.0,
                0.0,
                DisasterAlarmMetric.GravityLoss,
                50.0,
                80.0,
                "ГРАВИТАЦИЯ: 0.0 g. Предметы и экипаж всплывают.",
                "В невесомости нет верха. Но есть начальство.",
                Actions(
                    DisasterActionKind.RestartGravity,
                    DisasterActionKind.SealCompartment,
                    DisasterActionKind.RepairCompartment)),
            new(
                FireId,
                DisasterKind.Fire,
                "Ересь в проводке: пожар",
                DisasterCategory.Fire,
                DisasterRarity.Common,
                DisasterSeverity.Minor,
                DisasterSeverity.Critical,
                11,
                ShipCompartmentMask.All,
                8.0,
                150,
                0.0,
                0.0,
                0.0,
                2.5,
                18.0,
                DisasterAlarmMetric.Fire,
                20.0,
                50.0,
                "КОНТУР: дым. Пахнет проводкой и планом на смену.",
                "Горит не проводка. Горит ваш план на смену.",
                Actions(
                    DisasterActionKind.Extinguish,
                    DisasterActionKind.SealCompartment,
                    DisasterActionKind.RepairCompartment)),
            new(
                MeteorBarrageId,
                DisasterKind.MeteorBarrage,
                "Каменный дождь: метеоритный обстрел",
                DisasterCategory.Impact,
                DisasterRarity.Rare,
                DisasterSeverity.Moderate,
                DisasterSeverity.Critical,
                6,
                ShipCompartmentMask.All,
                12.0,
                300,
                12.0,
                2.5,
                0.0,
                0.0,
                6.0,
                DisasterAlarmMetric.HullLoss,
                35.0,
                55.0,
                "РОЙ МИКРОМЕТЕОРИТОВ: 12 с. Точечная проверка обшивки.",
                "Это не дождь. Это точечная проверка обшивки.",
                Actions(
                    DisasterActionKind.SealCompartment,
                    DisasterActionKind.WeldBreach,
                    DisasterActionKind.RepairCompartment,
                    DisasterActionKind.EmergencyOxygen)),
            new(
                RadiationFlashId,
                DisasterKind.RadiationFlash,
                "Солнечная проповедь: радиационная вспышка",
                DisasterCategory.Radiation,
                DisasterRarity.Rare,
                DisasterSeverity.Moderate,
                DisasterSeverity.Critical,
                5,
                ShipCompartmentMask.All,
                15.0,
                360,
                18.0,
                0.0,
                7.5,
                0.0,
                0.0,
                DisasterAlarmMetric.Radiation,
                40.0,
                70.0,
                "ВСПЫШКА ЧЕРЕЗ 15 с. Звезда говорит с вами. Желательно — из-за планеты.",
                "Звезда говорит с вами. Желательно — из-за планеты.",
                Actions(
                    DisasterActionKind.Dosimetry,
                    DisasterActionKind.SealCompartment,
                    DisasterActionKind.EmergencyOxygen,
                    DisasterActionKind.RepairCompartment)),
        };

        return definitions;
    }
}
