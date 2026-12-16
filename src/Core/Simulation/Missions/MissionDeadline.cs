using System;
using System.Globalization;

namespace DarkSpace.Core.Simulation.Missions;

/// <summary>
/// Форматирование и пороги сроков контрактов: единый источник для ядра и UI.
/// </summary>
/// <remarks>
/// <para>
/// Сроки контрактов измеряются в игровых секундах <see cref="WorldSimulation.SimTime"/>; ни
/// <see cref="DateTime"/>, ни локаль здесь не используются, поэтому формат одинаков на любой машине.
/// </para>
/// <para>
/// Пороги предупреждения считаются как доля срока с абсолютным минимумом: контракт на 10 минут
/// предупреждает о спешке не за 60, а за 150 секунд, иначе предупреждение приходило бы «на последней
/// секунде» и игрок не успевал вернуться на станцию.
/// </para>
/// </remarks>
public static class MissionDeadline
{
    /// <summary>Абсолютный минимум предупреждения «срок истекает», с.</summary>
    public const double WarningMinSeconds = 60.0;

    /// <summary>Доля срока, с которой начинается предупреждение (0.25).</summary>
    public const double WarningFraction = 0.25;

    /// <summary>Абсолютный минимум красного/срочного порога, с.</summary>
    public const double UrgentMinSeconds = 30.0;

    /// <summary>Доля срока, с которой начинается срочный режим (0.10).</summary>
    public const double UrgentFraction = 0.10;

    /// <summary>Срочность срока контракта.</summary>
    public enum Level
    {
        /// <summary>Времени достаточно.</summary>
        Normal = 0,

        /// <summary>Срок подходит к концу: пора возвращаться на станцию.</summary>
        Warning = 1,

        /// <summary>Срок истекает: сдача под угрозой.</summary>
        Urgent = 2,

        /// <summary>Срок уже истёк.</summary>
        Expired = 3,
    }

    /// <summary>Остаток срока активного контракта, с (не отрицательный).</summary>
    /// <param name="mission">Активный контракт.</param>
    /// <param name="simTime">Текущее модельное время, с.</param>
    /// <returns>Остаток в секундах, 0 если срок уже истёк.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="mission"/> равен <see langword="null"/>.</exception>
    public static double Remaining(MissionState mission, double simTime)
    {
        ArgumentNullException.ThrowIfNull(mission);
        if (!double.IsFinite(simTime))
        {
            return 0.0;
        }

        double remaining = mission.DeadlineSimTime - simTime;
        return double.IsFinite(remaining) ? Math.Max(0.0, remaining) : 0.0;
    }

    /// <summary>Порог предупреждения для срока заданной длительности, с.</summary>
    /// <param name="deadlineSeconds">Полный срок контракта, с.</param>
    /// <returns><c>max(60 с, 25 % срока)</c>.</returns>
    public static double WarningThreshold(double deadlineSeconds)
        => Math.Max(WarningMinSeconds, FiniteOrZero(deadlineSeconds) * WarningFraction);

    /// <summary>Срочный порог для срока заданной длительности, с.</summary>
    /// <param name="deadlineSeconds">Полный срок контракта, с.</param>
    /// <returns><c>max(30 с, 10 % срока)</c>.</returns>
    public static double UrgentThreshold(double deadlineSeconds)
        => Math.Max(UrgentMinSeconds, FiniteOrZero(deadlineSeconds) * UrgentFraction);

    /// <summary>Определяет уровень срочности по остатку и полному сроку.</summary>
    /// <param name="remainingSeconds">Остаток срока, с.</param>
    /// <param name="deadlineSeconds">Полный срок контракта, с.</param>
    /// <returns>Уровень срочности для цвета и подсказок UI.</returns>
    public static Level LevelFor(double remainingSeconds, double deadlineSeconds)
    {
        double remaining = FiniteOrZero(remainingSeconds);
        if (remaining <= 0.0)
        {
            return Level.Expired;
        }

        if (remaining <= UrgentThreshold(deadlineSeconds))
        {
            return Level.Urgent;
        }

        return remaining <= WarningThreshold(deadlineSeconds) ? Level.Warning : Level.Normal;
    }

    /// <summary>Форматирует срок как <c>мм:сс</c> (округление вверх до целой секунды).</summary>
    /// <param name="seconds">Секунды (отрицательные трактуются как 0).</param>
    /// <returns>Строка вида <c>07:30</c>.</returns>
    public static string Format(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(FiniteOrZero(seconds) - 1e-9));
        int minutes = total / 60;
        int remainder = total % 60;
        return minutes.ToString("00", CultureInfo.InvariantCulture)
            + ":"
            + remainder.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Форматирует срок «по-человечески»: минуты для длинных сроков, секунды для коротких.
    /// </summary>
    /// <param name="seconds">Секунды (отрицательные трактуются как 0).</param>
    /// <returns><c>10 мин</c>, <c>4 мин</c> или <c>45 с</c>.</returns>
    public static string FormatSpan(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(FiniteOrZero(seconds) - 1e-9));
        if (total < 60)
        {
            return total.ToString(CultureInfo.InvariantCulture) + " с";
        }

        // Минуты округляются вверх: «≈7 мин» не должно занижать запас времени.
        int minutes = (total + 59) / 60;
        return minutes.ToString(CultureInfo.InvariantCulture) + " мин";
    }

    /// <summary>Собирает подпись срока предложения: <c>срок 07:30 (≈8 мин)</c>.</summary>
    /// <param name="deadlineSeconds">Полный срок контракта, с.</param>
    /// <returns>Текст для карточки доски, брифинга или уведомления.</returns>
    public static string Describe(double deadlineSeconds)
        => "срок " + Format(deadlineSeconds) + " (≈" + FormatSpan(deadlineSeconds) + ")";

    /// <summary>Короткая подпись остатка: <c>осталось 04:12 (≈4 мин)</c>.</summary>
    /// <param name="remainingSeconds">Остаток срока, с.</param>
    /// <returns>Текст для HUD, панели контракта и трекера.</returns>
    public static string DescribeRemaining(double remainingSeconds)
        => "осталось " + Format(remainingSeconds) + " (≈" + FormatSpan(remainingSeconds) + ")";

    private static double FiniteOrZero(double value) => double.IsFinite(value) ? value : 0.0;
}