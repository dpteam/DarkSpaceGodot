using System;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Характеристики корабля для расчёта маршрутов: технология, дальность, топливо, скорость и риск.
/// </summary>
/// <remarks>
/// <para>
/// Неизменяемый набор параметров, который передаётся в планировщик маршрутов. Перед расчётом
/// вызывается <see cref="Normalized"/>: он прижимает значения к безопасным диапазонам и
/// гарантирует инвариант «предел скорости света не снят, пока не изучен <see cref="JumpTech.PhysicsHack"/>»
/// (<c>SpeedC ≤ 1</c> для <see cref="JumpTech.Standard"/> и <see cref="JumpTech.PartialLightCheat"/>).
/// </para>
/// <para>
/// JSON-сериализация — camelCase, инвариантная культура, версия схемы <see cref="CurrentSchemaVersion"/>.
/// <see cref="FromJson"/> бросает <see cref="InvalidDataException"/> на пустых/повреждённых данных
/// и на версии схемы новее текущей.
/// </para>
/// </remarks>
public sealed record TravelCapability
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Минимальная дальность прыжка, св. лет.</summary>
    public const double MinJumpRangeLy = 0.1;

    /// <summary>Максимальная дальность прыжка, св. лет.</summary>
    public const double MaxJumpRangeLy = 1_000_000_000.0;

    /// <summary>Максимальное сокращение пути «частичным обманом скорости света» (×3).</summary>
    public const double MaxPathShortening = 3.0;

    /// <summary>Максимальный допустимый риск маршрута по умолчанию.</summary>
    public const double DefaultMaxRisk = 0.35;

    /// <summary>Технология путешествий.</summary>
    public JumpTech Tech { get; init; } = JumpTech.Standard;

    /// <summary>Максимальная дальность одного прыжка, св. лет.</summary>
    public double JumpRangeLy { get; init; } = 12.0;

    /// <summary>Ёмкость топливного бака, условные единицы.</summary>
    public double FuelCapacity { get; init; } = 120.0;

    /// <summary>Расход топлива на световой год, условные единицы на св. год.</summary>
    public double FuelPerLy { get; init; } = 1.0;

    /// <summary>Сокращение эффективной длины пути (1 — без сокращения, до 3 у «частичного обмана»).</summary>
    public double PathShortening { get; init; } = 1.0;

    /// <summary>Локальная скорость в долях скорости света; выше 1 допустима только при «взломе физики».</summary>
    public double SpeedC { get; init; } = 1.0;

    /// <summary>Время зарядки/подготовки одного прыжка, игровые секунды.</summary>
    public double JumpChargeSeconds { get; init; } = 30.0;

    /// <summary>Риск одного прыжка в диапазоне [0; 1).</summary>
    public double RiskPerJump { get; init; } = 0.004;

    /// <summary>Максимальный допустимый суммарный риск маршрута в диапазоне [0; 1].</summary>
    public double MaxRisk { get; init; } = DefaultMaxRisk;

    /// <summary>Обязательный неснижаемый резерв топлива в долях бака [0; 0.9].</summary>
    public double FuelReserveFraction { get; init; } = 0.1;

    /// <summary>Бюджет времени на маршрут в игровых секундах; <see langword="null"/> — без ограничения.</summary>
    public double? MaxTravelSeconds { get; init; }

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Проверяет, изучена ли технология не ниже требуемой.</summary>
    /// <param name="required">Требуемая технология.</param>
    /// <returns><see langword="true"/>, если технология корабля не ниже требуемой.</returns>
    public bool HasTech(JumpTech required) => (int)Tech >= (int)required;

    /// <summary>
    /// Возвращает нормализованную копию: значения прижаты к допустимым диапазонам, инвариант
    /// предела скорости света соблюдён, версия схемы не выше текущей.
    /// </summary>
    /// <returns>Безопасная копия характеристик.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если значение <see cref="Tech"/> не определено в перечислении.</exception>
    public TravelCapability Normalized()
    {
        if (!Enum.IsDefined(typeof(JumpTech), Tech))
        {
            throw new ArgumentOutOfRangeException(nameof(Tech), Tech, "Неизвестная технология путешествий.");
        }

        bool physicsHack = Tech == JumpTech.PhysicsHack;
        double speed = Clamp(SpeedC, 0.01, 1_000_000.0);
        if (!physicsHack && speed > 1.0)
        {
            // Пока «взлом физики» не изучен, локальный предел скорости света не снимается.
            speed = 1.0;
        }

        double pathShortening = physicsHack ? 1.0 : Clamp(PathShortening, 1.0, MaxPathShortening);
        double? maxTravel = MaxTravelSeconds;
        if (maxTravel is { } limit)
        {
            if (double.IsNaN(limit) || limit <= 0.0)
            {
                maxTravel = null;
            }
            else
            {
                maxTravel = Clamp(limit, 1.0, 1_000_000_000_000.0);
            }
        }

        return new TravelCapability
        {
            Tech = Tech,
            JumpRangeLy = Clamp(JumpRangeLy, MinJumpRangeLy, MaxJumpRangeLy),
            FuelCapacity = Clamp(FuelCapacity, 0.0, 1_000_000_000_000.0),
            FuelPerLy = Clamp(FuelPerLy, 0.000001, 1_000_000.0),
            PathShortening = pathShortening,
            SpeedC = speed,
            JumpChargeSeconds = Clamp(JumpChargeSeconds, 0.0, 86_400.0),
            RiskPerJump = Clamp(RiskPerJump, 0.0, 0.999),
            MaxRisk = Clamp(MaxRisk, 0.0, 1.0),
            FuelReserveFraction = Clamp(FuelReserveFraction, 0.0, 0.9),
            MaxTravelSeconds = maxTravel,
            SchemaVersion = SchemaVersion < 1 ? 1 : (SchemaVersion > CurrentSchemaVersion ? CurrentSchemaVersion : SchemaVersion),
        };
    }

    /// <summary>Сериализует характеристики в JSON (camelCase, инвариантная культура).</summary>
    /// <returns>Детерминированная JSON-строка.</returns>
    public string ToJson()
    {
        TravelCapability normalized = Normalized();
        return JsonConvert.SerializeObject(normalized, UniverseMapJson.Settings);
    }

    /// <summary>Десериализует и нормализует характеристики из JSON.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Нормализованные характеристики.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, даёт null или версия схемы новее текущей.</exception>
    public static TravelCapability FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые данные характеристик корабля.");
        }

        TravelCapability? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<TravelCapability>(json, UniverseMapJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Данные характеристик корабля повреждены.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Данные характеристик корабля не содержат объекта.");
        }

        if (parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Версия схемы характеристик корабля {parsed.SchemaVersion} новее поддерживаемой {CurrentSchemaVersion}.");
        }

        if (!Enum.IsDefined(typeof(JumpTech), parsed.Tech))
        {
            throw new InvalidDataException($"Неизвестная технология путешествий: {(int)parsed.Tech}.");
        }

        return parsed.Normalized();
    }

    private static double Clamp(double value, double min, double max)
    {
        if (double.IsNaN(value))
        {
            return min;
        }

        if (value < min)
        {
            return min;
        }

        return value > max ? max : value;
    }
}

/// <summary>Типовые пресеты характеристик корабля для трёх ступеней технологий путешествий.</summary>
/// <remarks>
/// Числа подобраны под масштабы <see cref="UniverseMapConfig"/>: «Старт» покрывает окрестности
/// звезды, «Частичный обман» — галактику, «Взлом физики» — межгалактические маршруты.
/// </remarks>
public static class TravelCapabilityCatalog
{
    /// <summary>Обычный прыжок: 12 св. лет за прыжок, бак 120, скорость не выше c.</summary>
    public static TravelCapability Starter { get; } = new()
    {
        Tech = JumpTech.Standard,
        JumpRangeLy = 12.0,
        FuelCapacity = 120.0,
        FuelPerLy = 1.0,
        PathShortening = 1.0,
        SpeedC = 1.0,
        JumpChargeSeconds = 30.0,
        RiskPerJump = 0.004,
        MaxRisk = 0.35,
        FuelReserveFraction = 0.1,
    };

    /// <summary>
    /// «Частичный обман скорости света»: 30 св. лет за прыжок, эффективная скорость ×2.5
    /// при сохранённом пределе <c>c</c>, бак 900.
    /// </summary>
    public static TravelCapability LightCheat { get; } = new()
    {
        Tech = JumpTech.PartialLightCheat,
        JumpRangeLy = 30.0,
        FuelCapacity = 900.0,
        FuelPerLy = 0.5,
        PathShortening = 2.5,
        SpeedC = 1.0,
        JumpChargeSeconds = 25.0,
        RiskPerJump = 0.005,
        MaxRisk = 0.35,
        FuelReserveFraction = 0.1,
    };

    /// <summary>
    /// «Взлом физики»: снят предел скорости света (5000 c), прыжок 25 млн св. лет,
    /// бак 100 000, повышенный риск межгалактических переходов.
    /// </summary>
    public static TravelCapability PhysicsHack { get; } = new()
    {
        Tech = JumpTech.PhysicsHack,
        JumpRangeLy = 25_000_000.0,
        FuelCapacity = 100_000.0,
        FuelPerLy = 0.002,
        PathShortening = 1.0,
        SpeedC = 5000.0,
        JumpChargeSeconds = 120.0,
        RiskPerJump = 0.02,
        MaxRisk = 0.5,
        FuelReserveFraction = 0.05,
    };

    /// <summary>Возвращает типовой пресет для технологии.</summary>
    /// <param name="tech">Технология путешествий.</param>
    /// <returns>Нормализованный пресет характеристик.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если технология не определена.</exception>
    public static TravelCapability For(JumpTech tech) => tech switch
    {
        JumpTech.Standard => Starter,
        JumpTech.PartialLightCheat => LightCheat,
        JumpTech.PhysicsHack => PhysicsHack,
        _ => throw new ArgumentOutOfRangeException(nameof(tech), tech, "Неизвестная технология путешествий."),
    };
}
