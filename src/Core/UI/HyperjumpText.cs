using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.UI;

/// <summary>
/// Текстовые подписи FTL-рамки гиперпрыжка: счётчик дистанции, фаза, часы и класс привода.
/// </summary>
/// <remarks>
/// Форматирование культура-инвариантное: разделитель разрядов — обычный пробел, дробная часть —
/// точка. Одинаковые входные данные всегда дают одинаковую строку, поэтому подписи можно
/// проверять unit-тестами и переиспользовать в любом оверлее.
/// </remarks>
public static class HyperjumpText
{
    /// <summary>Подпись единицы дистанции.</summary>
    public const string DistanceUnit = "св. лет";

    /// <summary>Счётчик дистанции: «1 234 / 25 000 св. лет».</summary>
    /// <param name="travelledLy">Пролетённая дистанция, св. лет.</param>
    /// <param name="totalLy">Полная дистанция прыжка, св. лет.</param>
    /// <returns>Готовая строка для FTL-рамки.</returns>
    public static string Counter(double travelledLy, double totalLy)
    {
        double total = Normalize(totalLy);
        double travelled = Math.Clamp(Normalize(travelledLy), 0.0, total);
        return GroupedNumber(travelled) + " / " + GroupedNumber(total) + " " + DistanceUnit;
    }

    /// <summary>Дистанция с разделителем разрядов и единицей измерения.</summary>
    /// <param name="lightYears">Дистанция, св. лет.</param>
    /// <returns>Например, «12 345 св. лет».</returns>
    public static string Distance(double lightYears)
        => GroupedNumber(lightYears) + " " + DistanceUnit;

    /// <summary>Человекочитаемая длительность: «0:42», «12:05», «2:03:11».</summary>
    /// <param name="seconds">Длительность, секунды; отрицательные/NaN считаются нулём.</param>
    /// <returns>Строка часов/минут/секунд без культуры-зависимых разделителей.</returns>
    public static string Clock(double seconds)
    {
        double value = Normalize(seconds);
        long total = (long)Math.Round(value, MidpointRounding.AwayFromZero);
        long hours = total / 3600;
        long minutes = (total % 3600) / 60;
        long secs = total % 60;
        return hours > 0
            ? hours.ToString(CultureInfo.InvariantCulture) + ":"
                + minutes.ToString("00", CultureInfo.InvariantCulture) + ":"
                + secs.ToString("00", CultureInfo.InvariantCulture)
            : minutes.ToString(CultureInfo.InvariantCulture) + ":"
                + secs.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Короткая подпись фазы для FTL-рамки.</summary>
    /// <param name="phase">Текущая фаза перехода.</param>
    /// <returns>Подпись на русском языке (заглавными).</returns>
    public static string PhaseLabel(HyperjumpPhase phase) => phase switch
    {
        HyperjumpPhase.Spooling => "РАСКРУТКА ПРИВОДА",
        HyperjumpPhase.Accelerating => "ВХОД В FTL",
        HyperjumpPhase.Cruising => "СВЕРХСВЕТОВОЙ КОРИДОР",
        HyperjumpPhase.Decelerating => "ТОРМОЖЕНИЕ",
        HyperjumpPhase.Arriving => "ПРИБЫТИЕ",
        _ => "ГОТОВ",
    };

    /// <summary>Подпись класса привода с множителем скорости.</summary>
    /// <param name="multiplier">Множитель скорости относительно обычного привода.</param>
    /// <returns>Например, «ПРИВОД ×2.5».</returns>
    public static string DriveLabel(double multiplier)
    {
        double value = double.IsFinite(multiplier) && multiplier > 0.0 ? multiplier : 1.0;
        string number = value >= 10.0
            ? value.ToString("0", CultureInfo.InvariantCulture)
            : value.ToString("0.#", CultureInfo.InvariantCulture);
        return "ПРИВОД ×" + number;
    }

    private static string GroupedNumber(double value)
    {
        double normalized = Normalize(value);
        string raw = normalized < 100.0
            ? Math.Round(normalized, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture)
            : Math.Round(normalized, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

        int dot = raw.IndexOf('.', StringComparison.Ordinal);
        string integer = dot >= 0 ? raw[..dot] : raw;
        string fraction = dot >= 0 ? raw[dot..] : string.Empty;
        if (integer.Length <= 3)
        {
            return raw;
        }

        var builder = new StringBuilder(integer.Length + (integer.Length / 3) + fraction.Length);
        int lead = integer.Length % 3;
        if (lead > 0)
        {
            builder.Append(integer, 0, lead);
        }

        for (int i = lead; i < integer.Length; i += 3)
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(integer, i, 3);
        }

        builder.Append(fraction);
        return builder.ToString();
    }

    private static double Normalize(double value)
        => double.IsFinite(value) && value > 0.0 ? value : 0.0;
}