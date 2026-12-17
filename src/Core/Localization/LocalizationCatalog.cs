using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Неизменяемый каталог строк локализации: ключ → переводы по языкам.
/// </summary>
/// <remarks>
/// Каталог строится через <see cref="LocalizationCatalogBuilder"/> (или загружается из JSON)
/// и после создания не меняется, поэтому чтение из любого числа потоков безопасно без блокировок.
/// <see cref="Keys"/> отсортированы ординально, что обеспечивает детерминированный обход и экспорт.
/// </remarks>
public sealed class LocalizationCatalog
{
    private readonly ReadOnlyDictionary<string, LocalizationEntry> _entries;
    private readonly string[] _sortedKeys;

    internal LocalizationCatalog(Dictionary<string, LocalizationEntry> entries)
    {
        _entries = new ReadOnlyDictionary<string, LocalizationEntry>(
            new Dictionary<string, LocalizationEntry>(entries, StringComparer.Ordinal));
        _sortedKeys = new string[entries.Count];
        int index = 0;
        foreach (KeyValuePair<string, LocalizationEntry> pair in _entries)
        {
            _sortedKeys[index++] = pair.Key;
        }

        Array.Sort(_sortedKeys, StringComparer.Ordinal);
    }

    /// <summary>Пустой каталог (без ключей).</summary>
    public static LocalizationCatalog Empty { get; } = new(new Dictionary<string, LocalizationEntry>(StringComparer.Ordinal));

    /// <summary>Число ключей в каталоге.</summary>
    public int Count => _entries.Count;

    /// <summary>Все ключи в детерминированном ординальном порядке.</summary>
    public IReadOnlyList<string> Keys => _sortedKeys;

    /// <summary>Проверяет наличие ключа.</summary>
    /// <param name="key">Ключ строки.</param>
    public bool ContainsKey(string key) => !string.IsNullOrEmpty(key) && _entries.ContainsKey(key);

    /// <summary>Пытается получить запись каталога по ключу.</summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="entry">Найденная запись.</param>
    /// <returns><see langword="true"/>, если ключ существует.</returns>
    public bool TryGetEntry(string key, out LocalizationEntry entry)
    {
        if (string.IsNullOrEmpty(key))
        {
            entry = null!;
            return false;
        }

        return _entries.TryGetValue(key, out entry!);
    }

    /// <summary>Возвращает запись каталога или <see langword="null"/>.</summary>
    /// <param name="key">Ключ строки.</param>
    public LocalizationEntry? GetEntry(string key)
        => TryGetEntry(key, out LocalizationEntry entry) ? entry : null;
}
