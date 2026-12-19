using System;

namespace DarkSpace.Core.Inventory;

/// <summary>Состояние скафандра и выживания игрока на поверхности планеты.</summary>
public sealed class SurvivalState
{
    /// <summary>Максимальное здоровье.</summary>
    public const double MaxHealthValue = 100.0;

    /// <summary>Максимальный запас кислорода по умолчанию (секунды).</summary>
    public const double DefaultMaxOxygenSeconds = 600.0;

    /// <summary>Максимальная энергия скафандра по умолчанию.</summary>
    public const double DefaultMaxSuitEnergy = 100.0;

    /// <summary>Нормальная температура тела, °C.</summary>
    public const double NormalBodyTemperatureC = 36.6;

    /// <summary>Максимальная учитываемая заражённость, Бк (как в ядре радиации).</summary>
    public const double MaxContaminationBq = 1.0e15;

    /// <summary>Текущее здоровье 0..100.</summary>
    public double Health { get; set; } = MaxHealthValue;

    /// <summary>Запас кислорода в секундах 0..<see cref="MaxOxygenSeconds"/>.</summary>
    public double OxygenSeconds { get; set; } = DefaultMaxOxygenSeconds;

    /// <summary>Максимальный запас кислорода (секунды).</summary>
    public double MaxOxygenSeconds { get; set; } = DefaultMaxOxygenSeconds;

    /// <summary>Энергия скафандра 0..<see cref="MaxSuitEnergy"/>.</summary>
    public double SuitEnergy { get; set; } = DefaultMaxSuitEnergy;

    /// <summary>Максимальная энергия скафандра.</summary>
    public double MaxSuitEnergy { get; set; } = DefaultMaxSuitEnergy;

    /// <summary>Накопленная доза радиации 0..100 (единица = 10 мЗв, шкала дозиметра).</summary>
    public double RadiationDose { get; set; }

    /// <summary>Радиационная заражённость скафандра/тела, Бк (дезактивация снижает).</summary>
    public double ContaminationBq { get; set; }

    /// <summary>Ощущаемая температура тела, °C.</summary>
    public double BodyTemperatureC { get; set; } = NormalBodyTemperatureC;

    /// <summary>Работает ли «Конвертор воздуха» в последнем тике.</summary>
    public bool AirConverterActive { get; set; }

    /// <summary>Герметичен ли скафандр (нет дыхательной смеси из конвертера).</summary>
    public bool SuitSealed { get; set; } = true;

    /// <summary>Сколько раз игрока эвакуировали после смерти.</summary>
    public int EvacuationCount { get; set; }

    /// <summary>Причина последней смерти/эвакуации.</summary>
    public SurvivalDeathCause LastDeathCause { get; set; } = SurvivalDeathCause.None;

    /// <summary>Приводит все значения к допустимым диапазонам (используется после загрузки и тика).</summary>
    public void Clamp()
    {
        if (!double.IsFinite(MaxOxygenSeconds) || MaxOxygenSeconds <= 0)
        {
            MaxOxygenSeconds = DefaultMaxOxygenSeconds;
        }

        MaxOxygenSeconds = Math.Clamp(MaxOxygenSeconds, 60.0, 3600.0);

        if (!double.IsFinite(MaxSuitEnergy) || MaxSuitEnergy <= 0)
        {
            MaxSuitEnergy = DefaultMaxSuitEnergy;
        }

        MaxSuitEnergy = Math.Clamp(MaxSuitEnergy, 1.0, 500.0);

        Health = double.IsFinite(Health) ? Math.Clamp(Health, 0.0, MaxHealthValue) : MaxHealthValue;
        OxygenSeconds = double.IsFinite(OxygenSeconds) ? Math.Clamp(OxygenSeconds, 0.0, MaxOxygenSeconds) : 0.0;
        SuitEnergy = double.IsFinite(SuitEnergy) ? Math.Clamp(SuitEnergy, 0.0, MaxSuitEnergy) : 0.0;
        RadiationDose = double.IsFinite(RadiationDose) ? Math.Clamp(RadiationDose, 0.0, 100.0) : 0.0;
        ContaminationBq = double.IsFinite(ContaminationBq) ? Math.Clamp(ContaminationBq, 0.0, MaxContaminationBq) : 0.0;
        BodyTemperatureC = double.IsFinite(BodyTemperatureC)
            ? Math.Clamp(BodyTemperatureC, -50.0, 80.0)
            : NormalBodyTemperatureC;
        EvacuationCount = Math.Clamp(EvacuationCount, 0, 1_000_000);
        if (!Enum.IsDefined(LastDeathCause))
        {
            LastDeathCause = SurvivalDeathCause.None;
        }
    }
}

/// <summary>Потерянный при эвакуации стак (или его часть).</summary>
/// <param name="ItemId">Идентификатор предмета.</param>
/// <param name="Count">Сколько единиц потеряно.</param>
public sealed record EvacuatedLoss(int ItemId, int Count);

/// <summary>Итог смерти и эвакуации на корабль (fail-forward).</summary>
/// <param name="EvacuationCount">Номер эвакуации.</param>
/// <param name="Cause">Причина смерти.</param>
/// <param name="LostPercent">Процент потерянных ресурсов (25–50).</param>
/// <param name="Lost">Список потерянных стаков.</param>
/// <param name="Message">Сообщение с шуткой для ленты/журнала.</param>
public sealed record EvacuationReport(
    int EvacuationCount,
    SurvivalDeathCause Cause,
    int LostPercent,
    IReadOnlyList<EvacuatedLoss> Lost,
    string Message);

/// <summary>Результат одного тика выживания.</summary>
/// <param name="Valid">Был ли тик применён (ложно для газового гиганта/некорректного dt).</param>
/// <param name="AirConverterActive">Работал ли конвертер воздуха.</param>
/// <param name="FilterActive">Учитывался ли фильтр скафандра.</param>
/// <param name="HeaterActive">Работал ли обогрев от энергии.</param>
/// <param name="CoolerActive">Работало ли охлаждение от энергии.</param>
/// <param name="OxygenUsed">Потрачено кислорода за тик, секунды.</param>
/// <param name="EnergyUsed">Потрачено энергии за тик.</param>
/// <param name="HealthDamage">Полученный урон здоровью за тик.</param>
/// <param name="RadiationGain">Полученная доза радиации за тик.</param>
/// <param name="DeathCause">Причина смерти в этом тике (или None).</param>
/// <param name="Evacuated">Произошла ли смерть с эвакуацией в этом тике.</param>
/// <param name="Evacuation">Отчёт об эвакуации или <see langword="null"/>.</param>
/// <param name="Message">Текст события (пустой, если всё штатно).</param>
public sealed record SurvivalTickResult(
    bool Valid,
    bool AirConverterActive,
    bool FilterActive,
    bool HeaterActive,
    bool CoolerActive,
    double OxygenUsed,
    double EnergyUsed,
    double HealthDamage,
    double RadiationGain,
    SurvivalDeathCause DeathCause,
    bool Evacuated,
    EvacuationReport? Evacuation,
    string Message);
