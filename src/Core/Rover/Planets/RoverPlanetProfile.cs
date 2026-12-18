using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>Опасность биома, с которой роверу приходится жить на поверхности.</summary>
[Flags]
public enum RoverBiomeHazard
{
    /// <summary>Опасностей нет: идеальная (и потому подозрительная) площадка.</summary>
    None = 0,

    /// <summary>Пыль и мелкий песок: забивает фильтры, снижает сцепление.</summary>
    Dust = 1 << 0,

    /// <summary>Жара: перегревает электронику и батарею.</summary>
    Heat = 1 << 1,

    /// <summary>Холод: сажает батарею, дубеет смазка.</summary>
    Cold = 1 << 2,

    /// <summary>Ил и мокрая грязь: буксуют колёса, забиваются соты.</summary>
    Silt = 1 << 3,

    /// <summary>Споры и биомасса: цепляются за фильтры и разъедают уплотнения.</summary>
    Spore = 1 << 4,

    /// <summary>Пепел: абразивная пыль с подогревом.</summary>
    Ash = 1 << 5,

    /// <summary>Кислота: травит корпус и разъёмы.</summary>
    Acid = 1 << 6,

    /// <summary>Токсичный туман: требует защиты дыхания и контактов.</summary>
    Toxic = 1 << 7,

    /// <summary>Радиация: медленно убивает электронику.</summary>
    Radiation = 1 << 8,

    /// <summary>Аномалия: непредсказуемая, но детерминированная порча систем.</summary>
    Anomaly = 1 << 9,

    /// <summary>Все известные опасности (для валидации масок).</summary>
    All = Dust | Heat | Cold | Silt | Spore | Ash | Acid | Toxic | Radiation | Anomaly,
}

/// <summary>
/// Биомная навеска ровера (апгрейды поверхности). Отдельная от <see cref="RoverUpgrade"/>:
/// базовые апгрейды ставятся на любой планете, навеска — под конкретную среду.
/// </summary>
[Flags]
public enum RoverPlanetKit
{
    /// <summary>Навески нет.</summary>
    None = 0,

    /// <summary>Пылевой фильтр: пыль, пепел и ил меньше вредят сцеплению и расходу.</summary>
    DustFilter = 1 << 0,

    /// <summary>Термокожух: снижает урон от жары и холода.</summary>
    ThermalShell = 1 << 1,

    /// <summary>Радиационная облицовка: снижает урон от радиации и аномалий.</summary>
    RadiationLiner = 1 << 2,

    /// <summary>Кислотостойкое покрытие: снижает урон от кислоты, токсинов и спор.</summary>
    AcidCoating = 1 << 3,

    /// <summary>Усиленный бур: глубже пробивает грунт и быстрее выбирает породу.</summary>
    DeepAuger = 1 << 4,

    /// <summary>Все известные навески.</summary>
    All = DustFilter | ThermalShell | RadiationLiner | AcidCoating | DeepAuger,
}

/// <summary>
/// Детерминированный профиль ровера для биома: сцепление, управляемость, скорость,
/// расход батареи, груз, бурение, пыль и опасности среды.
/// </summary>
/// <remarks>
/// <para>
/// Профиль — чистые данные: никаких генераторов случайных чисел, времени и БД. Значения
/// складываются с базовой моделью <see cref="RoverConfig"/> и таблицей
/// <c>RoverSurfaces</c> (сцепление/шероховатость по типу планеты), а не заменяют их.
/// </para>
/// <para>
/// Диапазоны полей проверяются <see cref="Validate"/>; каталог
/// <see cref="RoverPlanetCatalog"/> валидирует все профили при первом обращении.
/// </para>
/// </remarks>
public sealed record RoverPlanetProfile
{
    /// <summary>Тип планеты, к которому относится профиль.</summary>
    public required PlanetType Type { get; init; }

    /// <summary>Русское название биома для HUD.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Множитель сцепления/тяги относительно базовой модели (0.2–1.5).</summary>
    public double GripMultiplier { get; init; } = 1.0;

    /// <summary>Множитель скорости поворота руля (0.3–1.5).</summary>
    public double HandlingMultiplier { get; init; } = 1.0;

    /// <summary>Множитель максимальной скорости вперёд и назад (0.4–1.5).</summary>
    public double SpeedMultiplier { get; init; } = 1.0;

    /// <summary>Множитель расхода батареи на тягу, фары, бур и простой (0.5–2.5).</summary>
    public double BatteryDrainMultiplier { get; init; } = 1.0;

    /// <summary>Множитель мощности рекуперации на спуске (0.2–1.5).</summary>
    public double RegenMultiplier { get; init; } = 1.0;

    /// <summary>Множитель лимита веса грузового отсека при выгрузке (1.0–1.5); отсек только расширяется.</summary>
    public double CargoWeightMultiplier { get; init; } = 1.0;

    /// <summary>Дополнительные слоты грузового отсека от экспедиционной компоновки биома (0–8).</summary>
    public int CargoSlotBonus { get; init; }

    /// <summary>Доля рыхлого грунта 0–1: насколько бур углубляется за цикл.</summary>
    public double BurrowFactor { get; init; }

    /// <summary>Предельная глубина бурения в одной точке, метры (0.05–5).</summary>
    public double BurrowMaxDepthMeters { get; init; } = 0.05;

    /// <summary>Множитель накопления пыли на километр и за цикл бура (0–2).</summary>
    public double DustFactor { get; init; }

    /// <summary>Множитель порога опрокидывания по уклону (0.5–1.5).</summary>
    public double RolloverSlopeMultiplier { get; init; } = 1.0;

    /// <summary>Активные опасности биома (битовая маска <see cref="RoverBiomeHazard"/>).</summary>
    public RoverBiomeHazard Hazards { get; init; }

    /// <summary>Базовый урон корпусу от опасностей, процентов в секунду (0–0.1).</summary>
    public double HazardHullPerSecond { get; init; }

    /// <summary>Базовый расход батареи от опасностей, единиц в секунду (0–0.5).</summary>
    public double HazardBatteryPerSecond { get; init; }

    /// <summary>Короткая русская заметка биома для HUD (чёрный юмор, без лора-спойлеров).</summary>
    public required string Note { get; init; }

    /// <summary>Проверяет, что все числовые поля конечны и лежат в документированных границах.</summary>
    /// <exception cref="InvalidOperationException">Если поле выходит за границы или не задано.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(DisplayName))
        {
            throw new InvalidOperationException($"Профиль {Type}: пустое название биома.");
        }

        if (string.IsNullOrWhiteSpace(Note))
        {
            throw new InvalidOperationException($"Профиль {Type}: пустая заметка биома.");
        }

        RequireRange(GripMultiplier, 0.2, 1.5, nameof(GripMultiplier));
        RequireRange(HandlingMultiplier, 0.3, 1.5, nameof(HandlingMultiplier));
        RequireRange(SpeedMultiplier, 0.4, 1.5, nameof(SpeedMultiplier));
        RequireRange(BatteryDrainMultiplier, 0.5, 2.5, nameof(BatteryDrainMultiplier));
        RequireRange(RegenMultiplier, 0.2, 1.5, nameof(RegenMultiplier));
        RequireRange(CargoWeightMultiplier, 1.0, 1.5, nameof(CargoWeightMultiplier));
        RequireRange(BurrowMaxDepthMeters, 0.05, 5.0, nameof(BurrowMaxDepthMeters));
        RequireRange(RolloverSlopeMultiplier, 0.5, 1.5, nameof(RolloverSlopeMultiplier));
        RequireRange(HazardHullPerSecond, 0.0, 0.1, nameof(HazardHullPerSecond));
        RequireRange(HazardBatteryPerSecond, 0.0, 0.5, nameof(HazardBatteryPerSecond));
        RequireRange(DustFactor, 0.0, 2.0, nameof(DustFactor));
        RequireRange(BurrowFactor, 0.0, 1.0, nameof(BurrowFactor));

        if (CargoSlotBonus is < 0 or > 8)
        {
            throw new InvalidOperationException($"Профиль {Type}: CargoSlotBonus вне диапазона 0–8.");
        }

        if ((Hazards & ~RoverBiomeHazard.All) != 0)
        {
            throw new InvalidOperationException($"Профиль {Type}: неизвестные флаги опасностей {Hazards}.");
        }
    }

    private void RequireRange(double value, double minimum, double maximum, string field)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum)
        {
            throw new InvalidOperationException(
                $"Профиль {Type}: {field}={value} вне диапазона {minimum}–{maximum}.");
        }
    }
}