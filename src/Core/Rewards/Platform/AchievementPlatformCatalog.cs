using System;
using System.Collections.Generic;
using DarkSpace.Core.Text;

namespace DarkSpace.Core.Rewards.Platform;

/// <summary>
/// Стабильное отображение достижений Dark Space в платформенную битовую маску.
/// </summary>
/// <remarks>
/// <para>
/// Индексы задаются порядком каталога, а не <see cref="string.GetHashCode()"/>: порядок каталога
/// детерминирован, одинаков на всех машинах и не зависит от рандомизации строк в .NET.
/// Дополнительно каждый идентификатор получает 32-битный стабильный ключ
/// <see cref="StableStringHash"/> — для платформ, которым нужен числовой ключ.
/// </para>
/// <para>
/// Ёмкость маски ограничена <see cref="MaxAchievementCount"/> (64 бита). По умолчанию мост
/// отображает основные достижения (<see cref="AchievementCategory.Main"/>), потому что
/// платформенные API обычно лимитированы и не должны получать рофлы и хардкор.
/// </para>
/// </remarks>
public sealed class AchievementPlatformCatalog
{
    /// <summary>Максимум достижений в одной платформенной маске.</summary>
    public const int MaxAchievementCount = 64;

    private const int MinStableKeyCount = 1;

    private static readonly Lazy<AchievementPlatformCatalog> DefaultCatalog =
        new(CreateDefault, isThreadSafe: true);

    private readonly string[] _ids;
    private readonly Dictionary<string, int> _indexById;
    private readonly Dictionary<uint, int> _indexByStableKey;
    private readonly HashSet<uint> _ambiguousStableKeys;

    private AchievementPlatformCatalog(string[] ids)
    {
        _ids = ids;
        _indexById = new Dictionary<string, int>(ids.Length, StringComparer.Ordinal);
        _indexByStableKey = new Dictionary<uint, int>(ids.Length);
        _ambiguousStableKeys = new HashSet<uint>();

        for (int index = 0; index < ids.Length; index++)
        {
            string id = ids[index];
            _indexById.Add(id, index);

            uint key = StableStringHash.Compute32(id);
            if (_indexByStableKey.ContainsKey(key) || _ambiguousStableKeys.Contains(key))
            {
                // Коллизия FNV-1a: числовой ключ неоднозначен, поэтому по нему не разрешаем.
                _indexByStableKey.Remove(key);
                _ambiguousStableKeys.Add(key);
            }
            else
            {
                _indexByStableKey.Add(key, index);
            }
        }

        Ids = Array.AsReadOnly(ids);
    }

    /// <summary>Платформенный каталог по умолчанию: основные достижения Dark Space.</summary>
    public static AchievementPlatformCatalog Default => DefaultCatalog.Value;

    /// <summary>Идентификаторы в порядке индексов маски.</summary>
    public IReadOnlyList<string> Ids { get; }

    /// <summary>Количество достижений в маске (не больше <see cref="MaxAchievementCount"/>).</summary>
    public int Count => _ids.Length;

    /// <summary>
    /// Создаёт каталог из определений достижений, сохраняя порядок перечисления.
    /// </summary>
    /// <param name="definitions">Определения достижений; берутся первые <paramref name="capacity"/>.</param>
    /// <param name="capacity">Ёмкость маски от 1 до <see cref="MaxAchievementCount"/>.</param>
    /// <returns>Новый неизменяемый каталог.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definitions"/> равно <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="capacity"/> вне допустимого диапазона.</exception>
    /// <exception cref="ArgumentException">Если идентификаторы пусты или повторяются.</exception>
    public static AchievementPlatformCatalog Create(
        IEnumerable<AchievementDefinition> definitions,
        int capacity = MaxAchievementCount)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ValidateCapacity(capacity);
        var ids = new List<string>();
        foreach (AchievementDefinition definition in definitions)
        {
            if (definition is null)
            {
                throw new ArgumentException("Определение достижения не может быть null.", nameof(definitions));
            }

            ids.Add(definition.Id);
            if (ids.Count >= capacity)
            {
                break;
            }
        }

        return Create(ids, capacity);
    }

    /// <summary>
    /// Создаёт каталог из готовых идентификаторов (например, для тестового набора).
    /// </summary>
    /// <param name="ids">Идентификаторы в порядке индексов; лишние обрезаются по ёмкости.</param>
    /// <param name="capacity">Ёмкость маски от 1 до <see cref="MaxAchievementCount"/>.</param>
    /// <returns>Новый неизменяемый каталог.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="ids"/> равно <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="capacity"/> вне допустимого диапазона.</exception>
    /// <exception cref="ArgumentException">Если список пуст, содержит пустой или повторяющийся идентификатор.</exception>
    public static AchievementPlatformCatalog Create(
        IEnumerable<string> ids,
        int capacity = MaxAchievementCount)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ValidateCapacity(capacity);

        var selected = new List<string>(capacity);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in ids)
        {
            if (selected.Count >= capacity)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Идентификатор достижения не может быть пустым.", nameof(ids));
            }

            if (!seen.Add(id))
            {
                throw new ArgumentException($"Повтор идентификатора достижения: {id}.", nameof(ids));
            }

            selected.Add(id);
        }

        if (selected.Count == 0)
        {
            throw new ArgumentException("Платформенный каталог не может быть пустым.", nameof(ids));
        }

        return new AchievementPlatformCatalog(selected.ToArray());
    }

    /// <summary>
    /// Пытается получить индекс достижения по стабильному идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор достижения; сравнение порядковое (ordinal).</param>
    /// <param name="index">Индекс маски при успехе; иначе −1.</param>
    /// <returns><see langword="true"/>, если идентификатор известен.</returns>
    public bool TryGetIndex(string? id, out int index)
    {
        index = -1;
        if (string.IsNullOrWhiteSpace(id) || !_indexById.TryGetValue(id, out int found))
        {
            return false;
        }

        index = found;
        return true;
    }

    /// <summary>
    /// Пытается получить индекс по 32-битному стабильному ключу <see cref="StableStringHash"/>.
    /// </summary>
    /// <param name="stableKey">Стабильный ключ, посчитанный по идентификатору.</param>
    /// <param name="index">Индекс маски при успехе; иначе −1.</param>
    /// <returns>
    /// <see langword="true"/>, если ключ однозначно соответствует достижению каталога.
    /// При коллизии хеша возвращается <see langword="false"/>.
    /// </returns>
    public bool TryGetIndexByStableKey(uint stableKey, out int index)
    {
        index = -1;
        if (_ambiguousStableKeys.Contains(stableKey) || !_indexByStableKey.TryGetValue(stableKey, out int found))
        {
            return false;
        }

        index = found;
        return true;
    }

    /// <summary>Возвращает стабильный 32-битный ключ достижения по индексу.</summary>
    /// <param name="index">Индекс маски.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне маски.</exception>
    public uint GetStableKey(int index)
    {
        if ((uint)index >= (uint)_ids.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс вне платформенной маски.");
        }

        return StableStringHash.Compute32(_ids[index]);
    }

    /// <summary>Возвращает идентификатор достижения по индексу.</summary>
    /// <param name="index">Индекс маски.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне маски.</exception>
    public string GetId(int index)
    {
        if ((uint)index >= (uint)_ids.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс вне платформенной маски.");
        }

        return _ids[index];
    }

    private static void ValidateCapacity(int capacity)
    {
        if (capacity < MinStableKeyCount || capacity > MaxAchievementCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                $"Ёмкость платформенной маски должна быть от 1 до {MaxAchievementCount}.");
        }
    }

    private static AchievementPlatformCatalog CreateDefault()
    {
        var ids = new List<string>();
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (definition.Category == AchievementCategory.Main)
            {
                ids.Add(definition.Id);
            }
        }

        return Create(ids, MaxAchievementCount);
    }
}