namespace DarkSpace.Core.Chemistry;

/// <summary>Лимиты и защитные константы химического движка и каталога реакций.</summary>
public static class ChemicalLimits
{
    /// <summary>Максимальная ширина химической сетки.</summary>
    public const int MaxGridDimension = 32;

    /// <summary>Максимальное суммарное число ячеек сетки (защита от взрыва сложности).</summary>
    public const int MaxGridCells = 256;

    /// <summary>Максимальное число различных субстанций в одной ячейке.</summary>
    public const int MaxSpeciesPerCell = 24;

    /// <summary>Максимальное количество одной субстанции в ячейке, моль.</summary>
    public const double MaxAmountMol = 1_000_000.0;

    /// <summary>Минимальная допустимая температура, К.</summary>
    public const double MinTemperatureK = 1.0;

    /// <summary>Максимальная допустимая температура, К.</summary>
    public const double MaxTemperatureK = 10_000.0;

    /// <summary>Стандартная температура 298.15 К.</summary>
    public const double StandardTemperatureK = 298.15;

    /// <summary>Стандартное давление 101.325 кПа.</summary>
    public const double StandardPressureKPa = 101.325;

    /// <summary>Объём ячейки по умолчанию, л (молярный объём газа при 298.15 К и 101.325 кПа).</summary>
    public const double DefaultVolumeLiters = 24.465;

    /// <summary>Минимальный объём ячейки, л.</summary>
    public const double MinVolumeLiters = 0.01;

    /// <summary>Максимальный объём ячейки, л.</summary>
    public const double MaxVolumeLiters = 100_000.0;

    /// <summary>Максимальное число подшагов интегрирования за один вызов шага.</summary>
    public const int MaxSubstepsPerStep = 64;

    /// <summary>Максимальная длительность одного подшага, с.</summary>
    public const double MaxSubstepSeconds = 0.25;

    /// <summary>Максимальное число проходов по правилам за один подшаг.</summary>
    public const int MaxReactionPassesPerSubstep = 4;

    /// <summary>Порог исчезновения порции вещества, моль.</summary>
    public const double EpsilonMol = 1.0e-12;

    /// <summary>Теплоёмкость пустой ячейки (воздух/сосуд), Дж/К.</summary>
    public const double EmptyCellHeatCapacityJPerK = 50.0;

    /// <summary>Теплопроводность между соседними ячейками, Дж/(К·с).</summary>
    public const double DefaultHeatConductanceJPerKPerSecond = 2.0;

    /// <summary>Скорость всплытия газа в соседнюю верхнюю ячейку, 1/с.</summary>
    public const double DefaultGasRiseRatePerSecond = 0.2;

    /// <summary>Порог давления для фиксации взрыва, кПа.</summary>
    public const double ExplosionPressureThresholdKPa = 500.0;

    /// <summary>Универсальная газовая постоянная, кПа·л/(моль·К).</summary>
    public const double GasConstantKPaLPerMolK = 8.314462618;

    /// <summary>Ограничивает температуру допустимым диапазоном; нечисловое значение заменяет стандартным.</summary>
    /// <param name="temperatureK">Температура, К.</param>
    public static double ClampTemperature(double temperatureK)
    {
        if (!double.IsFinite(temperatureK))
        {
            return StandardTemperatureK;
        }

        return System.Math.Clamp(temperatureK, MinTemperatureK, MaxTemperatureK);
    }

    /// <summary>Ограничивает объём ячейки допустимым диапазоном; нечисловое значение заменяет стандартным.</summary>
    /// <param name="volumeLiters">Объём, л.</param>
    public static double ClampVolume(double volumeLiters)
    {
        if (!double.IsFinite(volumeLiters) || volumeLiters <= 0.0)
        {
            return DefaultVolumeLiters;
        }

        return System.Math.Clamp(volumeLiters, MinVolumeLiters, MaxVolumeLiters);
    }

    /// <summary>Ограничивает уровень освещённости диапазоном 0..1.</summary>
    /// <param name="lightLevel01">Уровень света 0..1.</param>
    public static double ClampLight(double lightLevel01)
    {
        if (!double.IsFinite(lightLevel01))
        {
            return 0.0;
        }

        return System.Math.Clamp(lightLevel01, 0.0, 1.0);
    }

    /// <summary>Ограничивает количество вещества диапазоном 0..MaxAmountMol.</summary>
    /// <param name="amountMol">Количество, моль.</param>
    public static double ClampAmount(double amountMol)
    {
        if (!double.IsFinite(amountMol) || amountMol <= 0.0)
        {
            return 0.0;
        }

        return System.Math.Min(amountMol, MaxAmountMol);
    }
}
