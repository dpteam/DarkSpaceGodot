namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Лимиты, допуски и единицы алхимического модуля Phase 0.
/// </summary>
/// <remarks>
/// Все клампы собраны здесь, чтобы генератор, движок и JSON использовали одни и те же границы.
/// Единицы: температура — кельвины, давление — килопаскали, плотность — кг/м³,
/// ценность — кредиты за единицу ресурса, доли (энергия/чистота/риск) — 0..1.
/// </remarks>
public static class AlchemyLimits
{
    /// <summary>Минимальная температура опыта, К.</summary>
    public const double MinTemperatureK = 1.0;

    /// <summary>Максимальная температура опыта, К.</summary>
    public const double MaxTemperatureK = 10_000.0;

    /// <summary>Стандартная температура, К.</summary>
    public const double StandardTemperatureK = 298.15;

    /// <summary>Минимальное давление опыта, кПа.</summary>
    public const double MinPressureKPa = 0.0;

    /// <summary>Максимальное давление опыта, кПа.</summary>
    public const double MaxPressureKPa = 1_000_000.0;

    /// <summary>Стандартное давление, кПа.</summary>
    public const double StandardPressureKPa = 101.325;

    /// <summary>Максимальная длина имени ресурса.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Минимальная длина имени ресурса.</summary>
    public const int MinNameLength = 3;

    /// <summary>Максимальная длина машинного идентификатора ресурса.</summary>
    public const int MaxSlugLength = 96;

    /// <summary>Максимальная длина лорного описания ресурса.</summary>
    public const int MaxDescriptionLength = 400;

    /// <summary>Максимальная длина текста эффекта.</summary>
    public const int MaxEffectTextLength = 80;

    /// <summary>Максимальная длина строки происхождения.</summary>
    public const int MaxOriginDetailLength = 160;

    /// <summary>Максимальное число эффектов у одного ресурса.</summary>
    public const int MaxEffects = 4;

    /// <summary>Минимальное число первоэлементов в ресурсе.</summary>
    public const int MinElements = 2;

    /// <summary>Максимальное число первоэлементов в ресурсе.</summary>
    public const int MaxElements = 3;

    /// <summary>Максимальная ценность единицы ресурса, кредиты.</summary>
    public const double MaxUnitValue = 1_000_000.0;

    /// <summary>Минимальная ценность единицы ресурса, кредиты.</summary>
    public const double MinUnitValue = 0.1;

    /// <summary>Минимальная плотность ресурса, кг/м³.</summary>
    public const double MinDensityKgPerM3 = 0.01;

    /// <summary>Максимальная плотность ресурса, кг/м³.</summary>
    public const double MaxDensityKgPerM3 = 20_000.0;

    /// <summary>Максимальное число известных ресурсов в состоянии.</summary>
    public const int MaxStateResources = 4_096;

    /// <summary>Максимальный размер стека ресурса.</summary>
    public const int MaxStack = 9_999;

    /// <summary>Размер стека ресурса по умолчанию (совместим с инвентарём).</summary>
    public const int DefaultStack = 50;

    /// <summary>Минимальный вес единицы ресурса, кг.</summary>
    public const double MinUnitWeightKg = 0.05;

    /// <summary>Максимальный вес единицы ресурса, кг.</summary>
    public const double MaxUnitWeightKg = 25.0;

    /// <summary>Максимальное суммарное давление взрыва, кПа.</summary>
    public const double MaxExplosionPressureKPa = 5_000.0;

    /// <summary>Битовая маска всех допустимых тегов <see cref="ElementTag"/>.</summary>
    public const int AllTagsMask = 2_047;

    /// <summary>База взрывного давления, кПа.</summary>
    public const double ExplosionPressureBaseKPa = 300.0;

    /// <summary>Приводит долю к диапазону 0..1; NaN трактуется как 0.</summary>
    /// <param name="value">Исходное значение.</param>
    public static double Clamp01(double value)
    {
        if (double.IsNaN(value))
        {
            return 0.0;
        }

        return double.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Приводит температуру к допустимому диапазону; NaN даёт стандартную температуру.</summary>
    /// <param name="temperatureK">Температура, К.</param>
    public static double ClampTemperature(double temperatureK)
    {
        if (double.IsNaN(temperatureK))
        {
            return StandardTemperatureK;
        }

        return double.Clamp(temperatureK, MinTemperatureK, MaxTemperatureK);
    }

    /// <summary>Приводит давление к допустимому диапазону; NaN даёт стандартное давление.</summary>
    /// <param name="pressureKPa">Давление, кПа.</param>
    public static double ClampPressure(double pressureKPa)
    {
        if (double.IsNaN(pressureKPa))
        {
            return StandardPressureKPa;
        }

        return double.Clamp(pressureKPa, MinPressureKPa, MaxPressureKPa);
    }

    /// <summary>Приводит ценность к допустимому диапазону; NaN/∞ дают минимум.</summary>
    /// <param name="value">Ценность, кредиты.</param>
    public static double ClampValue(double value)
    {
        if (!double.IsFinite(value))
        {
            return MinUnitValue;
        }

        return double.Clamp(value, MinUnitValue, MaxUnitValue);
    }

    /// <summary>Приводит плотность к допустимому диапазону; NaN даёт минимум.</summary>
    /// <param name="densityKgPerM3">Плотность, кг/м³.</param>
    public static double ClampDensity(double densityKgPerM3)
    {
        if (double.IsNaN(densityKgPerM3))
        {
            return MinDensityKgPerM3;
        }

        return double.Clamp(densityKgPerM3, MinDensityKgPerM3, MaxDensityKgPerM3);
    }
}