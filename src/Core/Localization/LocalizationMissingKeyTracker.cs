using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Потокобезопасный журнал отсутствующих ключей, запрошенных через <see cref="LocalizationService"/>.
/// </summary>
/// <remarks>
/// Каждый уникальный набор «язык + ключ + вид запроса» учитывается один раз. Снимок
/// <see cref="GetSnapshot"/> отсортирован детерминированно (язык → ключ → вид запроса),
/// поэтому диагностика и тесты не зависят от порядка обращений из потоков.
/// </remarks>
public sealed class LocalizationMissingKeyTracker
{
    private readonly ConcurrentDictionary<MissingKeyRecord, byte> _records = new();

    /// <summary>Число уникальных отсутствующих ключей в журнале.</summary>
    public int Count => _records.Count;

    /// <summary>Регистрирует отсутствующий ключ.</summary>
    /// <param name="record">Запись о промахе.</param>
    /// <returns><see langword="true"/>, если запись добавлена впервые.</returns>
    public bool Record(MissingKeyRecord record) => _records.TryAdd(record, 0);

    /// <summary>Возвращает детерминированно отсортированный снимок журнала.</summary>
    /// <returns>Список уникальных отсутствующих ключей.</returns>
    public IReadOnlyList<MissingKeyRecord> GetSnapshot()
    {
        List<MissingKeyRecord> snapshot = _records.Keys.ToList();
        snapshot.Sort(CompareRecords);
        return snapshot;
    }

    /// <summary>Очищает журнал.</summary>
    public void Clear() => _records.Clear();

    private static int CompareRecords(MissingKeyRecord left, MissingKeyRecord right)
    {
        int language = ((int)left.Language).CompareTo((int)right.Language);
        if (language != 0)
        {
            return language;
        }

        int key = string.CompareOrdinal(left.Key, right.Key);
        if (key != 0)
        {
            return key;
        }

        return left.IsPlural.CompareTo(right.IsPlural);
    }
}
