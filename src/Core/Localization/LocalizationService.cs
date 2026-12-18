using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Потокобезопасный сервис локализации: выбор языка, fallback-цепочка, плюрализация,
/// псевдолокализация и журнал отсутствующих ключей.
/// </summary>
/// <remarks>
/// <para>
/// Сервис хранит неизменяемый снимок <see cref="LocalizationCatalog"/> и атомарно
/// переключает язык/каталог, поэтому <see cref="Get"/> и <see cref="GetPlural"/> можно
/// вызывать из любых потоков без блокировок. Для форматирования используется
/// <see cref="CultureInfo.InvariantCulture"/>; системная культура не читается.
/// </para>
/// <para>
/// Отсутствующий ключ возвращается в виде <c>[?key]</c> (безопасные ASCII-символы)
/// и записывается в <see cref="MissingKeys"/>.
/// </para>
/// </remarks>
public sealed class LocalizationService
{
    private readonly LocalizationMissingKeyTracker _missingKeys = new();
    private LocalizationCatalog _catalog;
    private int _language;
    private int _pseudoLocalized;

    /// <summary>Создаёт сервис для каталога и языка.</summary>
    /// <param name="catalog">Каталог строк.</param>
    /// <param name="language">Начальный язык; по умолчанию <see cref="LocalizationLanguages.DefaultLanguage"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="catalog"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public LocalizationService(
        LocalizationCatalog catalog,
        GameLanguage language = LocalizationLanguages.DefaultLanguage)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        EnsureLanguage(language);
        _catalog = catalog;
        _language = (int)language;
    }

    /// <summary>Текущий язык интерфейса.</summary>
    public GameLanguage Language => (GameLanguage)Volatile.Read(ref _language);

    /// <summary>Текущий снимок каталога.</summary>
    public LocalizationCatalog Catalog => Volatile.Read(ref _catalog);

    /// <summary>Включена ли псевдолокализация результата.</summary>
    public bool PseudoLocalized => Volatile.Read(ref _pseudoLocalized) != 0;

    /// <summary>Журнал отсутствующих ключей.</summary>
    public LocalizationMissingKeyTracker MissingKeys => _missingKeys;

    /// <summary>Атомарно переключает язык интерфейса.</summary>
    /// <param name="language">Новый язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public void SetLanguage(GameLanguage language)
    {
        EnsureLanguage(language);
        Volatile.Write(ref _language, (int)language);
    }

    /// <summary>Атомарно заменяет каталог (например, после горячей загрузки JSON).</summary>
    /// <param name="catalog">Новый каталог.</param>
    /// <exception cref="ArgumentNullException"><paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public void SetCatalog(LocalizationCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Volatile.Write(ref _catalog, catalog);
    }

    /// <summary>Включает или выключает псевдолокализацию результата.</summary>
    /// <param name="enabled"><see langword="true"/> — включить.</param>
    public void SetPseudoLocalized(bool enabled)
        => Volatile.Write(ref _pseudoLocalized, enabled ? 1 : 0);

    /// <summary>Возвращает отформатированную строку по ключу с fallback-цепочкой.</summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="args">Аргументы <see cref="string.Format(IFormatProvider, string, object?)"/>.</param>
    /// <returns>Локализованный текст; при отсутствии ключа — <c>[?key]</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Ключ пустой или состоит из пробелов.</exception>
    public string Get(string key, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Localization key must not be empty.", nameof(key));
        }

        GameLanguage language = Language;
        LocalizationCatalog catalog = Catalog;
        string? template = ResolveTemplate(catalog, key, language);
        if (template is null)
        {
            _missingKeys.Record(new MissingKeyRecord(language, key, IsPlural: false));
            return FormatMissingKey(key);
        }

        object?[] argsValue = args ?? Array.Empty<object?>();
        return FormatTemplate(template, argsValue);
    }

    /// <summary>
    /// Возвращает отформатированную форму множественного числа; <c>{0}</c> — локализованное
    /// по правилам языка число, дополнительные аргументы идут как <c>{1}</c>, <c>{2}</c>…
    /// </summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="count">Число для выбора категории и подстановки в <c>{0}</c>.</param>
    /// <param name="extraArgs">Дополнительные аргументы шаблона.</param>
    /// <returns>Локализованная строка; при отсутствии ключа — <c>[?key]</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Ключ пустой или состоит из пробелов.</exception>
    public string GetPlural(string key, decimal count, params object?[] extraArgs)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Localization key must not be empty.", nameof(key));
        }

        GameLanguage language = Language;
        LocalizationCatalog catalog = Catalog;
        string? template = ResolvePluralTemplate(catalog, key, language, count);
        if (template is null)
        {
            _missingKeys.Record(new MissingKeyRecord(language, key, IsPlural: true));
            return FormatMissingKey(key);
        }

        var args = new object?[1 + (extraArgs?.Length ?? 0)];
        args[0] = LocalizationFormatter.FormatCount(count, language);
        if (extraArgs is not null && extraArgs.Length > 0)
        {
            Array.Copy(extraArgs, 0, args, 1, extraArgs.Length);
        }

        return FormatTemplate(template, args);
    }

    /// <summary>
    /// Пытается получить неформатированный шаблон строки без записи в журнал отсутствующих ключей.
    /// </summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="value">Найденный шаблон (с учётом fallback и псевдолокализации).</param>
    /// <returns><see langword="true"/>, если строка найдена.</returns>
    public bool TryGet(string key, out string value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        string? template = ResolveTemplate(Catalog, key, Language);
        if (template is null)
        {
            value = string.Empty;
            return false;
        }

        value = ApplyPseudo(template);
        return true;
    }

    /// <summary>
    /// Пытается получить неформатированный шаблон плюральной формы без записи в журнал.
    /// </summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="count">Число для выбора категории.</param>
    /// <param name="value">Найденный шаблон (с учётом fallback и псевдолокализации).</param>
    /// <returns><see langword="true"/>, если строка найдена.</returns>
    public bool TryGetPlural(string key, decimal count, out string value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        string? template = ResolvePluralTemplate(Catalog, key, Language, count);
        if (template is null)
        {
            value = string.Empty;
            return false;
        }

        value = ApplyPseudo(template);
        return true;
    }

    /// <summary>Возвращает детерминированный снимок отсутствующих ключей.</summary>
    public IReadOnlyList<MissingKeyRecord> GetMissingKeys() => _missingKeys.GetSnapshot();

    /// <summary>Очищает журнал отсутствующих ключей.</summary>
    public void ClearMissingKeys() => _missingKeys.Clear();

    /// <summary>Формирует безопасный маркер отсутствующего ключа.</summary>
    /// <param name="key">Ключ.</param>
    public static string FormatMissingKey(string key) => "[?" + key + "]";

    private string? ResolveTemplate(LocalizationCatalog catalog, string key, GameLanguage language)
    {
        if (!catalog.TryGetEntry(key, out LocalizationEntry entry))
        {
            return null;
        }

        IReadOnlyList<GameLanguage> chain = LocalizationLanguages.GetFallbackChain(language);
        for (int i = 0; i < chain.Count; i++)
        {
            GameLanguage candidate = chain[i];
            string? text = entry.GetText(candidate);
            if (text is not null)
            {
                return text;
            }

            IReadOnlyDictionary<PluralCategory, string>? forms = entry.GetPluralForms(candidate);
            if (forms is not null && forms.TryGetValue(PluralCategory.Other, out string? other))
            {
                return other;
            }
        }

        return null;
    }

    private static string? ResolvePluralTemplate(
        LocalizationCatalog catalog,
        string key,
        GameLanguage language,
        decimal count)
    {
        if (!catalog.TryGetEntry(key, out LocalizationEntry entry))
        {
            return null;
        }

        IReadOnlyList<GameLanguage> chain = LocalizationLanguages.GetFallbackChain(language);
        for (int i = 0; i < chain.Count; i++)
        {
            GameLanguage candidate = chain[i];
            IReadOnlyDictionary<PluralCategory, string>? forms = entry.GetPluralForms(candidate);
            if (forms is not null)
            {
                PluralCategory category = PluralRules.Select(candidate, count);
                if (forms.TryGetValue(category, out string? exact))
                {
                    return exact;
                }

                // Неполный перевод: лучше универсальная форма языка, чем чужой язык.
                if (forms.TryGetValue(PluralCategory.Other, out string? other))
                {
                    return other;
                }

                continue;
            }

            string? text = entry.GetText(candidate);
            if (text is not null)
            {
                return text;
            }
        }

        return null;
    }

    private string FormatTemplate(string template, object?[] args)
    {
        string prepared = ApplyPseudo(template);
        if (args.Length == 0)
        {
            return prepared;
        }

        try
        {
            return string.Format(CultureInfo.InvariantCulture, prepared, args);
        }
        catch (FormatException)
        {
            // Каталог переводится сообществом и грузится из JSON: лишняя/непарная скобка или
            // {1} без аргумента не должны ронять UI во время отрисовки. Показываем шаблон
            // как есть — плейсхолдеры видны и служат маркером ошибки перевода.
            return prepared;
        }
    }

    private string ApplyPseudo(string template)
        => PseudoLocalized ? PseudoLocalization.Transform(template) : template;

    private static void EnsureLanguage(GameLanguage language)
    {
        if (!LocalizationLanguages.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown game language.");
        }
    }
}
