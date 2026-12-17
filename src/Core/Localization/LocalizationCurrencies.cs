using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Описание валюты для форматирования: код и символы по языкам.
/// </summary>
public sealed class LocalizationCurrency
{
    private readonly ReadOnlyDictionary<GameLanguage, string> _symbols;

    /// <summary>Создаёт описание валюты.</summary>
    /// <param name="code">Короткий код валюты (например, <c>CR</c>).</param>
    /// <param name="symbols">Символы по языкам.</param>
    /// <exception cref="ArgumentException">Код пуст или не задан хотя бы один символ.</exception>
    public LocalizationCurrency(string code, IReadOnlyDictionary<GameLanguage, string> symbols)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Currency code must not be empty.", nameof(code));
        }

        ArgumentNullException.ThrowIfNull(symbols);
        var copy = new Dictionary<GameLanguage, string>();
        foreach (KeyValuePair<GameLanguage, string> pair in symbols)
        {
            if (!LocalizationLanguages.IsDefined(pair.Key) || string.IsNullOrWhiteSpace(pair.Value))
            {
                throw new ArgumentException($"Currency '{code}' has an invalid symbol entry.", nameof(symbols));
            }

            copy[pair.Key] = pair.Value;
        }

        Code = code;
        _symbols = new ReadOnlyDictionary<GameLanguage, string>(copy);
    }

    /// <summary>Код валюты.</summary>
    public string Code { get; }

    /// <summary>Символы валюты по языкам.</summary>
    public IReadOnlyDictionary<GameLanguage, string> Symbols => _symbols;

    /// <summary>Возвращает символ валюты для языка или <see langword="null"/>.</summary>
    /// <param name="language">Язык.</param>
    public string? GetSymbol(GameLanguage language)
        => _symbols.TryGetValue(language, out string? symbol) ? symbol : null;
}

/// <summary>
/// Встроенный детерминированный справочник валют игры.
/// </summary>
public static class LocalizationCurrencies
{
    /// <summary>Код игровых кредитов.</summary>
    public const string CreditsCode = "CR";

    private static readonly IReadOnlyDictionary<string, LocalizationCurrency> ByCode =
        new Dictionary<string, LocalizationCurrency>(StringComparer.OrdinalIgnoreCase)
        {
            [CreditsCode] = new LocalizationCurrency(
                CreditsCode,
                new Dictionary<GameLanguage, string>
                {
                    [GameLanguage.Ru] = "кр.",
                    [GameLanguage.En] = "CR",
                    [GameLanguage.Lt] = "kr.",
                    [GameLanguage.Pl] = "kr.",
                }),
        };

    /// <summary>Игровые кредиты.</summary>
    public static LocalizationCurrency Credits => ByCode[CreditsCode];

    /// <summary>Ищет валюту по коду без учёта регистра.</summary>
    /// <param name="code">Код валюты.</param>
    /// <param name="currency">Найденное описание.</param>
    /// <returns><see langword="true"/>, если валюта найдена.</returns>
    public static bool TryGet(string? code, out LocalizationCurrency currency)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            currency = null!;
            return false;
        }

        return ByCode.TryGetValue(code.Trim(), out currency!);
    }

    /// <summary>Возвращает валюту по коду или бросает исключение.</summary>
    /// <param name="code">Код валюты.</param>
    /// <exception cref="ArgumentException">Валюта не найдена.</exception>
    public static LocalizationCurrency Get(string code)
    {
        if (!TryGet(code, out LocalizationCurrency currency))
        {
            throw new ArgumentException($"Unknown currency code '{code}'.", nameof(code));
        }

        return currency;
    }
}
