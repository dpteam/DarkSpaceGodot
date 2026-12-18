using System.Collections;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Text;

/// <summary>
/// Словарь строковых ключей без учёта регистра (<see cref="StringComparer.OrdinalIgnoreCase"/>)
/// с сохранением порядка вставки.
/// </summary>
/// <remarks>
/// <para>
/// Порядок ключей задаётся отдельным списком вставки, а не хеш-таблицей: <see cref="Keys"/>,
/// <see cref="Values"/> и <see cref="Pairs"/> всегда идут в порядке добавления ключей.
/// Хеш-коды строк не используются ни для порядка, ни для идентичности — только хеш-таблица
/// самого <see cref="Dictionary{TKey,TValue}"/> для поиска.
/// </para>
/// <para>
/// Сравнение ключей — OrdinalIgnoreCase, поэтому «Alpha», «alpha» и «ALPHA» — один ключ,
/// а исходное написание сохраняется первым добавленным вариантом.
/// </para>
/// </remarks>
/// <typeparam name="T">Тип значения.</typeparam>
public sealed class CaseInsensitiveStringMap<T> : IEnumerable<KeyValuePair<string, T>>
{
    private readonly Dictionary<string, T> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _order = [];
    private ReadOnlyCollection<string>? _keysView;

    /// <summary>Количество ключей в карте.</summary>
    public int Count => _order.Count;

    /// <summary>Ключи в порядке вставки (только чтение).</summary>
    public IReadOnlyList<string> Keys => _keysView ??= _order.AsReadOnly();

    /// <summary>Значения в порядке вставки ключей.</summary>
    public IReadOnlyList<T> Values
    {
        get
        {
            var values = new T[_order.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = _values[_order[i]];
            }

            return values;
        }
    }

    /// <summary>Пары «ключ–значение» в порядке вставки ключей.</summary>
    public IReadOnlyList<KeyValuePair<string, T>> Pairs
    {
        get
        {
            var pairs = new KeyValuePair<string, T>[_order.Count];
            for (int i = 0; i < pairs.Length; i++)
            {
                string key = _order[i];
                pairs[i] = new KeyValuePair<string, T>(key, _values[key]);
            }

            return pairs;
        }
    }

    /// <summary>Значение по ключу; установка добавляет ключ или перезаписывает значение.</summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    public T this[string key]
    {
        get => Get(key);
        set => Set(key, value);
    }

    /// <summary>
    /// Добавляет новую пару. Дубликат ключа (в любом регистре) — ошибка.
    /// </summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <param name="value">Значение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="key"/> — <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если ключ уже есть в карте.</exception>
    public void Add(string key, T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.TryAdd(key, value))
        {
            throw new ArgumentException(
                $"Ключ «{key}» уже есть в карте (сравнение OrdinalIgnoreCase).", nameof(key));
        }

        _order.Add(key);
    }

    /// <summary>
    /// Пробует добавить пару: <see langword="false"/>, если такой ключ уже есть (значение не меняется).
    /// </summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <param name="value">Значение.</param>
    public bool TryAdd(string key, T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.TryAdd(key, value))
        {
            return false;
        }

        _order.Add(key);
        return true;
    }

    /// <summary>
    /// Устанавливает значение: добавляет ключ в конец или перезаписывает существующий
    /// (позиция и написание ключа сохраняются).
    /// </summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <param name="value">Значение.</param>
    public void Set(string key, T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryAdd(key, value))
        {
            _order.Add(key);
            return;
        }

        _values[key] = value;
    }

    /// <summary>Возвращает значение по ключу.</summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <exception cref="KeyNotFoundException">Если ключа нет.</exception>
    public T Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out T? value))
        {
            return value!;
        }

        throw new KeyNotFoundException($"Ключ «{key}» не найден (сравнение OrdinalIgnoreCase).");
    }

    /// <summary>Возвращает значение по ключу или <paramref name="fallback"/>, если ключа нет.</summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <param name="fallback">Значение по умолчанию.</param>
    public T Value(string key, T fallback)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out T? value))
        {
            return value!;
        }

        return fallback;
    }

    /// <summary>
    /// Возвращает значение по ключу или <see langword="null"/>, если ключа нет.
    /// Для значимых типов используйте <see cref="TryGet"/>.
    /// </summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    public T? Maybe(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out T? value))
        {
            return value!;
        }

        return default;
    }

    /// <summary>Пробует получить значение по ключу.</summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <param name="value">Найденное значение или <see langword="default"/>.</param>
    public bool TryGet(string key, out T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.TryGetValue(key, out value!);
    }

    /// <summary>Проверяет наличие ключа без учёта регистра.</summary>
    /// <param name="key">Ключ.</param>
    public bool ContainsKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.ContainsKey(key);
    }

    /// <summary>
    /// Удаляет ключ и возвращает его значение.
    /// </summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <exception cref="KeyNotFoundException">Если ключа нет.</exception>
    public T Take(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out T? value))
        {
            RemoveFromOrder(key);
            _values.Remove(key);
            return value!;
        }

        throw new KeyNotFoundException($"Ключ «{key}» не найден (сравнение OrdinalIgnoreCase).");
    }

    /// <summary>Удаляет ключ, если он есть.</summary>
    /// <param name="key">Ключ без учёта регистра.</param>
    /// <returns><see langword="true"/>, если ключ был удалён.</returns>
    public bool Remove(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.Remove(key))
        {
            return false;
        }

        RemoveFromOrder(key);
        return true;
    }

    /// <summary>
    /// Вливает другую карту: существующие ключи перезаписываются, новые добавляются в конец
    /// в порядке источника.
    /// </summary>
    /// <param name="other">Карта-источник.</param>
    public void Merge(CaseInsensitiveStringMap<T> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        foreach (KeyValuePair<string, T> pair in other.Pairs)
        {
            Set(pair.Key, pair.Value);
        }
    }

    /// <summary>
    /// Вливает набор пар: существующие ключи перезаписываются, новые добавляются в конец.
    /// </summary>
    /// <param name="entries">Пары «ключ–значение».</param>
    public void Merge(IEnumerable<KeyValuePair<string, T>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        foreach (KeyValuePair<string, T> pair in entries)
        {
            Set(pair.Key, pair.Value);
        }
    }

    /// <summary>Очищает карту.</summary>
    public void Clear()
    {
        _values.Clear();
        _order.Clear();
    }

    /// <summary>Перечисляет пары в порядке вставки ключей.</summary>
    public IEnumerator<KeyValuePair<string, T>> GetEnumerator()
    {
        for (int i = 0; i < _order.Count; i++)
        {
            string key = _order[i];
            yield return new KeyValuePair<string, T>(key, _values[key]);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Удаляет ключ из списка порядка вставки (O(n), карты конфигураций короткие).</summary>
    private void RemoveFromOrder(string key)
    {
        for (int i = 0; i < _order.Count; i++)
        {
            if (string.Equals(_order[i], key, StringComparison.OrdinalIgnoreCase))
            {
                _order.RemoveAt(i);
                return;
            }
        }
    }
}