using System;
using System.Globalization;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Детерминированное форматирование чисел, процентов, дат и валют для RU / EN / LT / PL.
/// </summary>
/// <remarks>
/// Все форматы заданы явными таблицами (разделители, названия месяцев, шаблоны дат) и не
/// зависят от системной культуры или ICU: одинаковый вход даёт одинаковый выход на любой ОС.
/// Группировка разрядов в RU/LT/PL использует неразрывный пробел (<c>U+00A0</c>).
/// </remarks>
public static class LocalizationFormatter
{
    /// <summary>Максимальное число знаков после запятой для <see cref="FormatNumber"/>.</summary>
    public const int MaxDecimalPlaces = 8;

    private const string GroupSpace = "\u00A0";

    private static readonly NumberFormatInfo RuFormat = CreateNumberFormat(",", GroupSpace);
    private static readonly NumberFormatInfo EnFormat = CreateNumberFormat(".", ",");
    private static readonly NumberFormatInfo LtFormat = CreateNumberFormat(",", GroupSpace);
    private static readonly NumberFormatInfo PlFormat = CreateNumberFormat(",", GroupSpace);

    private static readonly string[] RuMonthsGenitive =
    {
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря",
    };

    private static readonly string[] RuMonthsNominative =
    {
        "январь", "февраль", "март", "апрель", "май", "июнь",
        "июль", "август", "сентябрь", "октябрь", "ноябрь", "декабрь",
    };

    private static readonly string[] EnMonths =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    };

    private static readonly string[] LtMonthsGenitive =
    {
        "sausio", "vasario", "kovo", "balandžio", "gegužės", "birželio",
        "liepos", "rugpjūčio", "rugsėjo", "spalio", "lapkričio", "gruodžio",
    };

    private static readonly string[] LtMonthsNominative =
    {
        "sausis", "vasaris", "kovas", "balandis", "gegužė", "birželis",
        "liepa", "rugpjūtis", "rugsėjis", "spalis", "lapkritis", "gruodis",
    };

    private static readonly string[] PlMonthsGenitive =
    {
        "stycznia", "lutego", "marca", "kwietnia", "maja", "czerwca",
        "lipca", "sierpnia", "września", "października", "listopada", "grudnia",
    };

    private static readonly string[] PlMonthsNominative =
    {
        "styczeń", "luty", "marzec", "kwiecień", "maj", "czerwiec",
        "lipiec", "sierpień", "wrzesień", "październik", "listopad", "grudzień",
    };

    /// <summary>Форматирует число с разделителями разрядов и фиксированным числом дробных знаков.</summary>
    /// <param name="value">Значение.</param>
    /// <param name="language">Язык форматирования.</param>
    /// <param name="decimalPlaces">Число знаков после запятой (0–8).</param>
    /// <returns>Строка вида <c>1 234,50</c> (RU) или <c>1,234.50</c> (EN).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён или <paramref name="decimalPlaces"/> вне диапазона.</exception>
    public static string FormatNumber(decimal value, GameLanguage language, int decimalPlaces = 0)
    {
        NumberFormatInfo format = GetNumberFormat(language);
        if (decimalPlaces < 0 || decimalPlaces > MaxDecimalPlaces)
        {
            throw new ArgumentOutOfRangeException(
                nameof(decimalPlaces),
                decimalPlaces,
                $"Decimal places must be between 0 and {MaxDecimalPlaces}.");
        }

        string specifier = "N" + decimalPlaces.ToString(CultureInfo.InvariantCulture);
        return value.ToString(specifier, format);
    }

    /// <summary>
    /// Форматирует число как количество (счётчик): целые — без дробной части, дробные —
    /// с числом знаков, реально присутствующих в <paramref name="count"/>.
    /// </summary>
    /// <remarks>
    /// Признак «целое» определяется значением, а не масштабом <see cref="decimal"/>: после
    /// деления/умножения в экономике приходит <c>1.0m</c> или <c>10.00m</c>, и «1,0 корабль»
    /// выглядит ошибкой рядом с формой единственного числа.
    /// </remarks>
    /// <param name="count">Число-количество.</param>
    /// <param name="language">Язык форматирования.</param>
    public static string FormatCount(decimal count, GameLanguage language)
    {
        if (count == decimal.Truncate(count))
        {
            return FormatNumber(count, language, 0);
        }

        string raw = count.ToString(CultureInfo.InvariantCulture);
        int dot = raw.IndexOf('.');
        int decimals = dot < 0 ? 0 : raw.Length - dot - 1;
        if (decimals > MaxDecimalPlaces)
        {
            decimals = MaxDecimalPlaces;
        }

        return FormatNumber(count, language, decimals);
    }

    /// <summary>Форматирует долю как проценты (<c>0.25</c> → <c>25%</c>).</summary>
    /// <param name="ratio">Доля, где 1 = 100%.</param>
    /// <param name="language">Язык форматирования.</param>
    /// <param name="decimalPlaces">Число знаков после запятой.</param>
    public static string FormatPercent(decimal ratio, GameLanguage language, int decimalPlaces = 0)
    {
        string number = FormatNumber(ratio * 100m, language, decimalPlaces);
        string separator = language == GameLanguage.En ? string.Empty : GroupSpace;
        return number + separator + "%";
    }

    /// <summary>Форматирует дату в коротком языковом формате.</summary>
    /// <param name="date">Дата (компоненты времени игнорируются).</param>
    /// <param name="language">Язык форматирования.</param>
    /// <returns>RU/PL: <c>18.12.2026</c>; EN: <c>12/18/2026</c>; LT: <c>2026-12-18</c>.</returns>
    public static string FormatDate(DateTime date, GameLanguage language)
    {
        EnsureLanguage(language);
        string day = date.Day.ToString("00", CultureInfo.InvariantCulture);
        string month = date.Month.ToString("00", CultureInfo.InvariantCulture);
        string year = date.Year.ToString("0000", CultureInfo.InvariantCulture);
        return language switch
        {
            GameLanguage.Ru or GameLanguage.Pl => day + "." + month + "." + year,
            GameLanguage.En => month + "/" + day + "/" + year,
            GameLanguage.Lt => year + "-" + month + "-" + day,
            _ => day + "." + month + "." + year,
        };
    }

    /// <summary>Форматирует дату и время: короткая дата, пробел и время <c>ЧЧ:мм</c> (24 часа).</summary>
    /// <param name="dateTime">Дата и время.</param>
    /// <param name="language">Язык форматирования.</param>
    public static string FormatDateTime(DateTime dateTime, GameLanguage language)
    {
        string time = dateTime.Hour.ToString("00", CultureInfo.InvariantCulture)
            + ":" + dateTime.Minute.ToString("00", CultureInfo.InvariantCulture);
        return FormatDate(dateTime, language) + " " + time;
    }

    /// <summary>Форматирует длинную дату с названием месяца.</summary>
    /// <param name="date">Дата.</param>
    /// <param name="language">Язык форматирования.</param>
    /// <returns>
    /// RU: <c>18 декабря 2026 г.</c>; EN: <c>December 18, 2026</c>;
    /// LT: <c>2026 m. gruodžio 18 d.</c>; PL: <c>18 grudnia 2026 r.</c>.
    /// </returns>
    public static string FormatDateLong(DateTime date, GameLanguage language)
    {
        EnsureLanguage(language);
        string day = date.Day.ToString(CultureInfo.InvariantCulture);
        string year = date.Year.ToString("0000", CultureInfo.InvariantCulture);
        string month = GetMonthName(language, date.Month, genitive: true);
        return language switch
        {
            GameLanguage.Ru => day + " " + month + " " + year + " г.",
            GameLanguage.En => month + " " + day + ", " + year,
            GameLanguage.Lt => year + " m. " + month + " " + day + " d.",
            GameLanguage.Pl => day + " " + month + " " + year + " r.",
            _ => day + " " + month + " " + year,
        };
    }

    /// <summary>Возвращает название месяца (1 — январь, 12 — декабрь).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="month">Номер месяца от 1 до 12.</param>
    /// <param name="genitive">
    /// <see langword="true"/> — родительный падеж для даты («декабря», «gruodžio», «grudnia»);
    /// <see langword="false"/> — именительный («декабрь», «gruodis», «grudzień»).
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён или месяц вне 1..12.</exception>
    public static string GetMonthName(GameLanguage language, int month, bool genitive = true)
    {
        EnsureLanguage(language);
        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be between 1 and 12.");
        }

        int index = month - 1;
        return language switch
        {
            GameLanguage.Ru => genitive ? RuMonthsGenitive[index] : RuMonthsNominative[index],
            GameLanguage.En => EnMonths[index],
            GameLanguage.Lt => genitive ? LtMonthsGenitive[index] : LtMonthsNominative[index],
            GameLanguage.Pl => genitive ? PlMonthsGenitive[index] : PlMonthsNominative[index],
            _ => EnMonths[index],
        };
    }

    /// <summary>Форматирует сумму в игровых кредитах (валюта <see cref="LocalizationCurrencies.CreditsCode"/>).</summary>
    /// <param name="amount">Сумма.</param>
    /// <param name="language">Язык форматирования.</param>
    /// <param name="decimalPlaces">Число знаков после запятой (по умолчанию 2).</param>
    public static string FormatCurrency(decimal amount, GameLanguage language, int decimalPlaces = 2)
        => FormatCurrency(amount, language, LocalizationCurrencies.Credits, decimalPlaces);

    /// <summary>Форматирует сумму в указанной валюте (символ ставится после суммы).</summary>
    /// <param name="amount">Сумма.</param>
    /// <param name="language">Язык форматирования.</param>
    /// <param name="currency">Описание валюты.</param>
    /// <param name="decimalPlaces">Число знаков после запятой (по умолчанию 2).</param>
    /// <exception cref="ArgumentNullException"><paramref name="currency"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Для языка не задан символ валюты.</exception>
    public static string FormatCurrency(
        decimal amount,
        GameLanguage language,
        LocalizationCurrency currency,
        int decimalPlaces = 2)
    {
        ArgumentNullException.ThrowIfNull(currency);
        string? symbol = currency.GetSymbol(language);
        if (symbol is null)
        {
            throw new ArgumentException(
                $"Currency '{currency.Code}' has no symbol for language '{language}'.",
                nameof(currency));
        }

        return FormatNumber(amount, language, decimalPlaces) + " " + symbol;
    }

    private static NumberFormatInfo GetNumberFormat(GameLanguage language)
    {
        EnsureLanguage(language);
        return language switch
        {
            GameLanguage.Ru => RuFormat,
            GameLanguage.En => EnFormat,
            GameLanguage.Lt => LtFormat,
            GameLanguage.Pl => PlFormat,
            _ => EnFormat,
        };
    }

    private static NumberFormatInfo CreateNumberFormat(string decimalSeparator, string groupSeparator)
        => new()
        {
            NumberDecimalSeparator = decimalSeparator,
            NumberGroupSeparator = groupSeparator,
            NumberGroupSizes = new[] { 3 },
            NegativeSign = "-",
            PositiveSign = "+",
            NumberNegativePattern = 1,
            NaNSymbol = "NaN",
            PositiveInfinitySymbol = "+∞",
            NegativeInfinitySymbol = "-∞",
        };

    private static void EnsureLanguage(GameLanguage language)
    {
        if (!LocalizationLanguages.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown game language.");
        }
    }
}
