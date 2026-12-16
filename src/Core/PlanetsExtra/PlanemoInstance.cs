using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Неизменяемый экземпляр планеты-сироты (планемо), сгенерированный детерминированно от сида мира.
/// </summary>
/// <remarks>
/// <para>
/// Позиция и скорость заданы в системе отсчёта барицентра звезды системы (AU и AU/игровую секунду) на
/// эпоху <c>t = 0</c>. Дрейф в глубоком космосе считается свободным: <c>P(t) = P₀ + V₀·t</c>.
/// Скорость берётся из физической эквивалентности (км/с → AU/игровую секунду через
/// <see cref="ScaleModelV2.SecondsPerGameSecond"/> и <see cref="ScaleModelV2.AuKm"/>), поэтому
/// она согласована с остальной физикой мира.
/// </para>
/// <para>
/// <see cref="Biome"/> совместим с <see cref="PlanetType"/> (посадка, атмосфера, биомные ресурсы),
/// <see cref="Outcome"/> — результат 50/50-броска: полезная находка (<see cref="PlanemoOutcome.Payload"/>)
/// или пустышка/ловушка (<see cref="PlanemoOutcome.Empty"/>).
/// </para>
/// </remarks>
public sealed record PlanemoInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор архетипа из <see cref="PlanemoCatalog"/>.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Идентификатор записи награды/пустышки из каталога.</summary>
    public string RewardId { get; init; } = string.Empty;

    /// <summary>Привязка к пространству (окраина системы или межзвёздный дрейф).</summary>
    public PlanemoAnchor Anchor { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы, рядом с которой найден объект.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Номер слота в системе (0 — основной).</summary>
    public int SlotIndex { get; init; }

    /// <summary>Процедурное имя.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Лорное описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Биом для посадки и биомных ресурсов.</summary>
    public PlanetType Biome { get; init; }

    /// <summary>Редкость.</summary>
    public PlanemoRarity Rarity { get; init; }

    /// <summary>Тип атмосферы (или её отсутствие).</summary>
    public PlanemoAtmosphereKind Atmosphere { get; init; }

    /// <summary>Опасности объекта (набор флагов).</summary>
    public PlanemoHazard Hazards { get; init; }

    /// <summary>Есть ли остаточное тепло.</summary>
    public bool HasResidualHeat { get; init; }

    /// <summary>Есть ли геотермальные зоны (флаг <see cref="PlanemoHazard.Geothermal"/>).</summary>
    public bool HasGeothermalZones => (Hazards & PlanemoHazard.Geothermal) != 0;

    /// <summary>Можно ли садиться на поверхность.</summary>
    public bool IsLandable { get; init; }

    /// <summary>Радиус тела, км.</summary>
    public double RadiusKm { get; init; }

    /// <summary>Радиус тела, AU.</summary>
    public double RadiusAu => ScaleModelV2.KmToAu(RadiusKm);

    /// <summary>Поверхностная гравитация, g.</summary>
    public double SurfaceGravityG { get; init; }

    /// <summary>Средняя температура поверхности, K.</summary>
    public double SurfaceTemperatureKelvin { get; init; }

    /// <summary>Средняя температура поверхности, °C.</summary>
    public double SurfaceTemperatureCelsius => SurfaceTemperatureKelvin - 273.15;

    /// <summary>Радиационный фон у поверхности, мЗв/ч.</summary>
    public double RadiationMillisievertsPerHour { get; init; }

    /// <summary>Геотермальный поток через кору, Вт/м² (0 — геотермальных зон нет).</summary>
    public double GeothermalFluxWattsPerSquareMeter { get; init; }

    /// <summary>Итог 50/50-броска: находка или пустышка.</summary>
    public PlanemoOutcome Outcome { get; init; }

    /// <summary>Тип награды (<see cref="PlanemoRewardKind.None"/> для пустышки).</summary>
    public PlanemoRewardKind RewardKind { get; init; }

    /// <summary>Текст награды/предупреждения.</summary>
    public string RewardText { get; init; } = string.Empty;

    /// <summary>Количество единиц лута (0 для пустышки).</summary>
    public int RewardQuantity { get; init; }

    /// <summary>Идентификатор предмета из <c>ItemDefs</c>; 0 — прямого предмета нет.</summary>
    public int RewardItemId { get; init; }

    /// <summary>Позиция на эпоху t = 0 относительно барицентра системы, AU.</summary>
    public Vector3D PositionAu { get; init; }

    /// <summary>Скорость дрейфа, AU/игровую секунду.</summary>
    public Vector3D VelocityAuPerSecond { get; init; }

    /// <summary>Есть ли Atmosphere (не <see cref="PlanemoAtmosphereKind.None"/>).</summary>
    public bool HasAtmosphere => Atmosphere != PlanemoAtmosphereKind.None;

    /// <summary>Есть ли полезная находка.</summary>
    public bool HasPayload => Outcome == PlanemoOutcome.Payload;

    /// <summary>Расстояние от барицентра системы на эпоху t = 0, AU.</summary>
    public double OrbitRadiusAu => PositionAu.Length;

    /// <summary>Модуль скорости дрейфа, AU/игровую секунду.</summary>
    public double SpeedAuPerSecond => VelocityAuPerSecond.Length;

    /// <summary>Модуль скорости дрейфа в физической эквивалентности, км/с.</summary>
    public double SpeedKmPerSecond => ScaleModelV2.PhysicalKmPerSecond(SpeedAuPerSecond);

    /// <summary>Возвращает позицию в момент времени по свободному дрейфу <c>P₀ + V₀·t</c>.</summary>
    /// <param name="timeSeconds">Игровое время, с (конечное).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D PositionAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds);
        return PositionAu + (VelocityAuPerSecond * timeSeconds);
    }

    /// <summary>Возвращает скорость в момент времени (постоянна при свободном дрейфе).</summary>
    /// <param name="timeSeconds">Игровое время, с (конечное).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D VelocityAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds);
        return VelocityAuPerSecond;
    }

    /// <summary>Расстояние от точки наблюдения до объекта в заданный момент.</summary>
    /// <param name="position">Точка наблюдения, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public double DistanceTo(Vector3D position, double timeSeconds)
        => (PositionAt(timeSeconds) - position).Length;

    /// <summary>Проверяет попадание объекта в сферу сканера.</summary>
    /// <param name="position">Позиция сканера, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="scannerRadiusAu">Радиус сканера, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканера некорректен.</exception>
    public bool IsWithinScannerRadius(Vector3D position, double timeSeconds, double scannerRadiusAu)
    {
        if (!double.IsFinite(scannerRadiusAu) || scannerRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scannerRadiusAu),
                scannerRadiusAu,
                "Радиус сканера должен быть положительным и конечным.");
        }

        return DistanceTo(position, timeSeconds) <= scannerRadiusAu;
    }

    /// <summary>Создаёт снимок объекта с флагом открытия.</summary>
    /// <param name="discovered">Уже ли объект открыт/просканирован.</param>
    public PlanemoSnapshot ToSnapshot(bool discovered = false)
        => new() { Planemo = this, Discovered = discovered };

    private static void RequireFiniteTime(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }
    }
}