using System;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Определение валюты в каталоге: код, название, символ, точность и базовая стоимость.
/// </summary>
/// <remarks>
/// Класс — чистые данные для каталога, сейва и сети. Базовая стоимость задана в кредитах
/// за одну крупную единицу валюты; курс к кредитам и другим валютам рассчитывает
/// <see cref="ExchangeRateEngine"/> с учётом фракции, экономики, системы, инфляции и
/// торговых связей. <see cref="Normalize"/> приводит поля к допустимым диапазонам.
/// </remarks>
public sealed class CurrencyDefinition
{
    /// <summary>Уникальный буквенно-цифровой код валюты (2–8 символов, верхний регистр).</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Числовой идентификатор валюты (для сети и старых таблиц).</summary>
    public int NumericId { get; set; }

    /// <summary>Отображаемое название валюты.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Короткий символ валюты для UI (1–4 символа).</summary>
    public string Symbol { get; set; } = string.Empty;

    /// <summary>Число знаков после запятой (0..8).</summary>
    public int Decimals { get; set; } = 2;

    /// <summary>Тип валюты.</summary>
    public CurrencyKind Kind { get; set; } = CurrencyKind.Local;

    /// <summary>Фракция-эмитент или <see langword="null"/> для нейтральной валюты.</summary>
    public FactionType? IssuerFaction { get; set; }

    /// <summary>Система-эмитент (-1 — нет привязки).</summary>
    public int IssuerSystem { get; set; } = -1;

    /// <summary>Станция-эмитент (0 — нет привязки).</summary>
    public ulong IssuerStation { get; set; }

    /// <summary>Базовая стоимость одной крупной единицы в кредитах.</summary>
    public decimal BaseCredits { get; set; } = 1m;

    /// <summary>Базовая годовая инфляция в базисных пунктах (10000 = 100%).</summary>
    public int AnnualInflationBps { get; set; } = 120;

    /// <summary>Можно ли обменивать валюту на кредиты и обратно.</summary>
    public bool IsConvertibleToCredits { get; set; } = true;

    /// <summary>Является ли валюта законным платёжным средством.</summary>
    public bool IsLegalTender { get; set; } = true;

    /// <summary>Принимают ли валюту Сектанты (пираты).</summary>
    public bool AcceptedBySectants { get; set; }

    /// <summary>Короткое лорное описание валюты.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Проверяет формат кода валюты.</summary>
    /// <param name="code">Проверяемый код.</param>
    public static bool IsValidCode(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return false;
        }

        if (code.Length < CurrencyLimits.MinCodeLength || code.Length > CurrencyLimits.MaxCodeLength)
        {
            return false;
        }

        for (int i = 0; i < code.Length; i++)
        {
            char c = code[i];
            bool ok = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Нормализует код: обрезает пробелы и переводит в верхний регистр инвариантно.</summary>
    /// <param name="code">Исходный код.</param>
    public static string NormalizeCode(string? code)
        => string.IsNullOrWhiteSpace(code) ? string.Empty : code.Trim().ToUpperInvariant();

    /// <summary>Нормализует поля определения на месте, фиксируя изменения флагом.</summary>
    /// <returns><see langword="true"/>, если хотя бы одно поле было изменено.</returns>
    public bool Normalize()
    {
        bool changed = false;
        string normalizedCode = NormalizeCode(Code);
        if (!string.Equals(normalizedCode, Code, StringComparison.Ordinal))
        {
            Code = normalizedCode;
            changed = true;
        }

        string name = (Name ?? string.Empty).Trim();
        if (name.Length > CurrencyLimits.MaxNameLength)
        {
            name = name[..CurrencyLimits.MaxNameLength];
        }

        if (name.Length == 0 && normalizedCode.Length > 0)
        {
            name = normalizedCode;
        }

        if (!string.Equals(name, Name, StringComparison.Ordinal))
        {
            Name = name;
            changed = true;
        }

        string symbol = (Symbol ?? string.Empty).Trim();
        if (symbol.Length > CurrencyLimits.MaxSymbolLength)
        {
            symbol = symbol[..CurrencyLimits.MaxSymbolLength];
        }

        if (symbol.Length == 0 && normalizedCode.Length > 0)
        {
            symbol = normalizedCode[..Math.Min(3, normalizedCode.Length)];
        }

        if (!string.Equals(symbol, Symbol, StringComparison.Ordinal))
        {
            Symbol = symbol;
            changed = true;
        }

        int decimals = Math.Clamp(Decimals, 0, CurrencyLimits.MaxDecimals);
        if (decimals != Decimals)
        {
            Decimals = decimals;
            changed = true;
        }

        if (!Enum.IsDefined(typeof(CurrencyKind), Kind))
        {
            Kind = CurrencyKind.Local;
            changed = true;
        }

        if (IssuerFaction is not null && !Enum.IsDefined(typeof(FactionType), IssuerFaction.Value))
        {
            IssuerFaction = null;
            changed = true;
        }

        int issuerSystem = IssuerSystem < 0 ? -1 : Math.Min(IssuerSystem, 4095);
        if (issuerSystem != IssuerSystem)
        {
            IssuerSystem = issuerSystem;
            changed = true;
        }

        decimal baseCredits = BaseCredits;
        if (baseCredits < 0.000001m)
        {
            baseCredits = 0.000001m;
        }
        else if (baseCredits > 1_000_000_000m)
        {
            baseCredits = 1_000_000_000m;
        }

        if (baseCredits != BaseCredits)
        {
            BaseCredits = baseCredits;
            changed = true;
        }

        int inflation = Math.Clamp(AnnualInflationBps, 0, 100_000);
        if (inflation != AnnualInflationBps)
        {
            AnnualInflationBps = inflation;
            changed = true;
        }

        string description = (Description ?? string.Empty).Trim();
        if (description.Length > CurrencyLimits.MaxDescriptionLength)
        {
            description = description[..CurrencyLimits.MaxDescriptionLength];
        }

        if (!string.Equals(description, Description, StringComparison.Ordinal))
        {
            Description = description;
            changed = true;
        }

        return changed;
    }

    /// <summary>Создаёт глубокую копию определения.</summary>
    public CurrencyDefinition Clone() => new()
    {
        Code = Code,
        NumericId = NumericId,
        Name = Name,
        Symbol = Symbol,
        Decimals = Decimals,
        Kind = Kind,
        IssuerFaction = IssuerFaction,
        IssuerSystem = IssuerSystem,
        IssuerStation = IssuerStation,
        BaseCredits = BaseCredits,
        AnnualInflationBps = AnnualInflationBps,
        IsConvertibleToCredits = IsConvertibleToCredits,
        IsLegalTender = IsLegalTender,
        AcceptedBySectants = AcceptedBySectants,
        Description = Description,
    };

    /// <summary>Форматирует сумму в минорных единицах с символом и точностью валюты.</summary>
    /// <param name="amountMinor">Сумма в минорных единицах.</param>
    public string Format(long amountMinor)
    {
        decimal major = CurrencyMath.MinorToMajor(amountMinor, Decimals);
        string format = Decimals > 0 ? "F" + Decimals.ToString(CultureInfo.InvariantCulture) : "F0";
        return major.ToString(format, CultureInfo.InvariantCulture) + " " + (Symbol.Length > 0 ? Symbol : Code);
    }
}
