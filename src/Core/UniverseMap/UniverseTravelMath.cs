using System;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Формулы стоимости, времени и риска маршрута карты мироздания.
/// </summary>
/// <remarks>
/// <para>Модель участка маршрута (нога между двумя узлами):</para>
/// <list type="bullet">
/// <item><description><c>jumps = ceil(d / JumpRangeLy)</c> — число прыжков (0 для нулевой дистанции);</description></item>
/// <item><description><c>eff = d / PathShortening</c> — эффективная длина пути; для «частичного обмана
/// скорости света» <c>PathShortening = 2…3</c>, при этом <c>SpeedC</c> остаётся ≤ 1 (предел <c>c</c>
/// не снимается);</description></item>
/// <item><description><c>eta = jumps · JumpChargeSeconds + eff · GameSecondsPerLightYearAtC / SpeedC</c> — игровые секунды;</description></item>
/// <item><description><c>fuel = d · FuelPerLy</c> — топливо в условных единицах;</description></item>
/// <item><description><c>risk = 1 − (1 − RiskPerJump)^jumps</c> — вероятность хотя бы одного инцидента за участок,
/// риски участков объединяются как <c>1 − Π(1 − risk_i)</c>.</description></item>
/// </list>
/// <para>Все функции детерминированы, культура-инвариантны и не используют генераторов случайных чисел.</para>
/// </remarks>
public static class UniverseTravelMath
{
    /// <summary>Вычисляет число прыжков для дистанции при заданной дальности одного прыжка.</summary>
    /// <param name="distanceLy">Дистанция, св. лет.</param>
    /// <param name="jumpRangeLy">Дальность одного прыжка, св. лет (должна быть положительной).</param>
    /// <returns>Число прыжков (0 для дистанции ≤ 0).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если дальность не положительна или не конечна.</exception>
    public static int JumpsFor(double distanceLy, double jumpRangeLy)
    {
        if (!(jumpRangeLy > 0.0) || double.IsInfinity(jumpRangeLy) || double.IsNaN(jumpRangeLy))
        {
            throw new ArgumentOutOfRangeException(nameof(jumpRangeLy), jumpRangeLy, "Дальность прыжка должна быть положительной.");
        }

        if (!(distanceLy > 0.0))
        {
            return 0;
        }

        double raw = Math.Ceiling(distanceLy / jumpRangeLy);
        return raw >= int.MaxValue ? int.MaxValue : (int)raw;
    }

    /// <summary>Эффективная длина пути с учётом сокращения (частичный обман скорости света).</summary>
    /// <param name="distanceLy">Дистанция, св. лет.</param>
    /// <param name="capability">Характеристики корабля (нормализованные).</param>
    /// <returns>Эффективная дистанция, св. лет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="capability"/> равен <see langword="null"/>.</exception>
    public static double EffectiveDistanceFor(double distanceLy, TravelCapability capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        if (!(distanceLy > 0.0))
        {
            return 0.0;
        }

        return distanceLy / capability.PathShortening;
    }

    /// <summary>Расход топлива на участок.</summary>
    /// <param name="distanceLy">Дистанция, св. лет.</param>
    /// <param name="capability">Характеристики корабля (нормализованные).</param>
    /// <returns>Топливо в условных единицах.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="capability"/> равен <see langword="null"/>.</exception>
    public static double FuelFor(double distanceLy, TravelCapability capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        if (!(distanceLy > 0.0))
        {
            return 0.0;
        }

        return distanceLy * capability.FuelPerLy;
    }

    /// <summary>Время участка в игровых секундах.</summary>
    /// <param name="distanceLy">Дистанция, св. лет.</param>
    /// <param name="jumps">Число прыжков участка.</param>
    /// <param name="capability">Характеристики корабля (нормализованные).</param>
    /// <returns>Время в игровых секундах.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="capability"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="jumps"/> отрицателен.</exception>
    public static double EtaFor(double distanceLy, int jumps, TravelCapability capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        if (jumps < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(jumps), jumps, "Число прыжков не может быть отрицательным.");
        }

        if (!(distanceLy > 0.0))
        {
            return 0.0;
        }

        double effectiveDistance = distanceLy / capability.PathShortening;
        return (jumps * capability.JumpChargeSeconds)
            + ((effectiveDistance * UniverseMapConfig.GameSecondsPerLightYearAtC) / capability.SpeedC);
    }

    /// <summary>Риск участка из независимых рисков прыжков.</summary>
    /// <param name="jumps">Число прыжков.</param>
    /// <param name="riskPerJump">Риск одного прыжка в диапазоне [0; 1).</param>
    /// <returns>Вероятность хотя бы одного инцидента в диапазоне [0; 1).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если число прыжков отрицательно или риск вне [0; 1).</exception>
    public static double RiskFor(int jumps, double riskPerJump)
    {
        if (jumps < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(jumps), jumps, "Число прыжков не может быть отрицательным.");
        }

        if (!(riskPerJump >= 0.0) || riskPerJump >= 1.0 || double.IsNaN(riskPerJump))
        {
            throw new ArgumentOutOfRangeException(nameof(riskPerJump), riskPerJump, "Риск прыжка должен быть в диапазоне [0; 1).");
        }

        if (jumps == 0 || riskPerJump == 0.0)
        {
            return 0.0;
        }

        return 1.0 - Math.Pow(1.0 - riskPerJump, jumps);
    }

    /// <summary>Объединяет два независимых риска: <c>1 − (1 − a)(1 − b)</c>.</summary>
    /// <param name="first">Первый риск в диапазоне [0; 1).</param>
    /// <param name="second">Второй риск в диапазоне [0; 1).</param>
    /// <returns>Суммарный риск.</returns>
    public static double CombineRisk(double first, double second)
    {
        double a = Clamp01(first);
        double b = Clamp01(second);
        return 1.0 - ((1.0 - a) * (1.0 - b));
    }

    private static double Clamp01(double value)
    {
        if (double.IsNaN(value) || value < 0.0)
        {
            return 0.0;
        }

        return value > 1.0 ? 1.0 : value;
    }
}
