using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Приоритет озвучки: чем выше, тем раньше фраза и тем охотнее она перебивает текущую.</summary>
public enum TtsPriority
{
    /// <summary>Флейвор: редкие реплики, курьёзы, атмосферные заметки.</summary>
    Flavor = 0,

    /// <summary>Важное: стыковка, контракты, сохранение, ведение, достижения.</summary>
    Important = 1,

    /// <summary>Критичное: топливо, опасность, розыск, отказ систем.</summary>
    Critical = 2,
}

/// <summary>Сообщение для озвучки и субтитра.</summary>
/// <param name="Key">Стабильный ключ дедупликации (код события, а не весь текст).</param>
/// <param name="Text">Русский текст для синтеза и субтитра.</param>
/// <param name="Priority">Приоритет очереди.</param>
/// <param name="AlienText">Необязательный инопланетный оригинал для второй строки субтитра.</param>
/// <param name="Category">
/// Категория события для расширенных настроек TTS; по умолчанию — важные события полёта
/// (совместимость с прежними вызовами без категории).
/// </param>
public sealed record TtsAnnouncement(
    string Key,
    string Text,
    TtsPriority Priority,
    string? AlienText = null,
    TtsCategory Category = TtsCategory.FlightImportant);

/// <summary>
/// Политика очереди озвучки: дедупликация по ключу, кулдауны, приоритеты, лимит длины,
/// отсечение флейвора в перегрузке и при включённом «только важное».
/// </summary>
/// <remarks>
/// Класс чистый и детерминированный: время передаётся аргументом, внутренний порядок задаётся
/// приоритетом и FIFO, без словарей с нестабильным обходом в решениях. Одинаковый набор
/// вызовов с одинаковым временем всегда даёт одинаковую последовательность фраз.
/// </remarks>
public sealed class TtsAnnouncementQueue
{
    /// <summary>Сколько фраз держим в очереди одновременно.</summary>
    public const int DefaultCapacity = 8;

    /// <summary>Кулдаун повтора критичной фразы, с.</summary>
    public const double CriticalCooldownSeconds = 2.0;

    /// <summary>Кулдаун повтора важной фразы, с.</summary>
    public const double ImportantCooldownSeconds = 6.0;

    /// <summary>Кулдаун повтора флейвора, с.</summary>
    public const double FlavorCooldownSeconds = 20.0;

    private const int CooldownMapLimit = 64;
    private const double CooldownPruneSeconds = 60.0;
    private const int MaxKeyLength = 80;

    private readonly List<TtsAnnouncement> _items = new();
    private readonly Dictionary<string, double> _lastPlayed = new(StringComparer.Ordinal);
    private readonly bool[] _categoryEnabled = CreateAllEnabledCategories();
    private readonly int _capacity;

    /// <summary>Создаёт очередь с заданным лимитом.</summary>
    /// <param name="capacity">Максимум фраз в очереди (не меньше 1).</param>
    public TtsAnnouncementQueue(int capacity = DefaultCapacity)
    {
        _capacity = Math.Max(1, capacity);
    }

    /// <summary>Озвучивать только важное: флейвор отбрасывается.</summary>
    public bool ImportantOnly { get; set; }

    /// <summary>Перегрузка (посадка, бой, критический режим): флейвор отбрасывается, важное — по лимиту.</summary>
    public bool Overloaded { get; set; }

    /// <summary>
    /// Включает или выключает категорию TTS для очереди. Выключенная категория не принимается
    /// в очередь (<see cref="TryEnqueue"/> возвращает <see langword="false"/> и увеличивает
    /// <see cref="RejectedCount"/>). По умолчанию все категории включены.
    /// </summary>
    /// <param name="category">Категория события.</param>
    /// <param name="enabled">Озвучивать ли категорию.</param>
    public void SetCategoryEnabled(TtsCategory category, bool enabled)
    {
        int index = (int)category;
        if (index >= 0 && index < _categoryEnabled.Length)
        {
            _categoryEnabled[index] = enabled;
        }
    }

    /// <summary>Включена ли категория в фильтре очереди.</summary>
    /// <param name="category">Категория события.</param>
    /// <returns><see langword="true"/>, если категория разрешена (неизвестное значение тоже разрешено).</returns>
    public bool IsCategoryEnabled(TtsCategory category)
    {
        int index = (int)category;
        return index < 0 || index >= _categoryEnabled.Length || _categoryEnabled[index];
    }

    /// <summary>Сбрасывает фильтр категорий: все категории включены.</summary>
    public void ResetCategoryFilter()
    {
        for (int i = 0; i < _categoryEnabled.Length; i++)
        {
            _categoryEnabled[i] = true;
        }
    }

    /// <summary>Сколько фраз ждёт в очереди.</summary>
    public int Count => _items.Count;

    /// <summary>Сколько фраз было принято в очередь за время жизни (для QA).</summary>
    public int AcceptedCount { get; private set; }

    /// <summary>Сколько фраз отклонено (дубликат, кулдаун, флейвор, переполнение).</summary>
    public int RejectedCount { get; private set; }

    /// <summary>
    /// Пытается поставить фразу в очередь. Выключенная категория и флейвор при
    /// <see cref="ImportantOnly"/> или <see cref="Overloaded"/> отбрасываются; повтор по тому же
    /// ключу (в очереди или раньше кулдауна приоритета) — отклоняется. При переполнении
    /// вытесняется самая старая фраза более низкого приоритета, иначе новая отклоняется.
    /// </summary>
    /// <param name="announcement">Фраза; пустой текст отклоняется.</param>
    /// <param name="now">Монотонное время вызывающего кода, с.</param>
    /// <returns><see langword="true"/>, если фраза принята.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="announcement"/> равен <see langword="null"/>.</exception>
    public bool TryEnqueue(TtsAnnouncement announcement, double now)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        if (string.IsNullOrWhiteSpace(announcement.Text) || !double.IsFinite(now))
        {
            RejectedCount++;
            return false;
        }

        if (!IsCategoryEnabled(announcement.Category))
        {
            RejectedCount++;
            return false;
        }

        if (announcement.Priority == TtsPriority.Flavor && (ImportantOnly || Overloaded))
        {
            RejectedCount++;
            return false;
        }

        string key = NormalizeKey(announcement.Key, announcement.Text);
        double cooldown = CooldownFor(announcement.Priority);
        if (_lastPlayed.TryGetValue(key, out double last) && now - last < cooldown)
        {
            RejectedCount++;
            return false;
        }

        // Тот же код события уже ждёт в очереди: второй раз он ещё не проигран, поэтому кулдаун
        // выше не сработал, но дубликат в очереди — это двойная озвучка одной новости.
        if (ContainsQueuedKey(key))
        {
            RejectedCount++;
            return false;
        }

        if (_items.Count >= _capacity)
        {
            int victim = FindLowestPriorityIndex();
            if (victim < 0 || _items[victim].Priority >= announcement.Priority)
            {
                RejectedCount++;
                return false;
            }

            _items.RemoveAt(victim);
        }

        InsertByPriority(new TtsAnnouncement(
            key,
            announcement.Text,
            announcement.Priority,
            announcement.AlienText,
            announcement.Category));
        AcceptedCount++;
        PruneCooldowns(now);
        return true;
    }

    private static bool[] CreateAllEnabledCategories()
    {
        var enabled = new bool[TtsCategoryCatalog.MaxCategoryCount];
        for (int i = 0; i < enabled.Length; i++)
        {
            enabled[i] = true;
        }

        return enabled;
    }

    /// <summary>Достаёт самую приоритетную фразу (FIFO внутри приоритета).</summary>
    /// <param name="announcement">Извлечённая фраза или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если очередь не пуста.</returns>
    public bool TryDequeue(out TtsAnnouncement? announcement)
    {
        if (_items.Count == 0)
        {
            announcement = null;
            return false;
        }

        announcement = _items[0];
        _items.RemoveAt(0);
        return true;
    }

    /// <summary>Помечает фразу произнесённой: её ключ получает кулдаун.</summary>
    /// <param name="announcement">Произнесённая фраза.</param>
    /// <param name="now">Монотонное время, с.</param>
    public void MarkPlayed(TtsAnnouncement announcement, double now)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        if (!double.IsFinite(now))
        {
            return;
        }

        _lastPlayed[NormalizeKey(announcement.Key, announcement.Text)] = now;
        PruneCooldowns(now);
    }

    /// <summary>Должна ли новая фраза перебить текущую (строго более высокий приоритет).</summary>
    /// <param name="playing">Текущая фраза или <see langword="null"/>.</param>
    /// <param name="next">Кандидат.</param>
    /// <returns><see langword="true"/>, если текущую нужно остановить.</returns>
    public static bool ShouldInterrupt(TtsAnnouncement? playing, TtsAnnouncement next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return playing is not null && next.Priority > playing.Priority;
    }

    /// <summary>Кулдаун для приоритета, с.</summary>
    /// <param name="priority">Приоритет.</param>
    public static double CooldownFor(TtsPriority priority) => priority switch
    {
        TtsPriority.Critical => CriticalCooldownSeconds,
        TtsPriority.Important => ImportantCooldownSeconds,
        _ => FlavorCooldownSeconds,
    };

    /// <summary>Очищает очередь (не сбрасывает кулдауны — антиспам переживает паузу).</summary>
    public void Clear() => _items.Clear();

    /// <summary>Полностью сбрасывает очередь и историю кулдаунов (новая смена/мир).</summary>
    public void Reset()
    {
        _items.Clear();
        _lastPlayed.Clear();
    }

    private static string NormalizeKey(string? key, string text)
    {
        string source = string.IsNullOrWhiteSpace(key) ? text : key.Trim();
        return source.Length > MaxKeyLength ? source.Substring(0, MaxKeyLength) : source;
    }

    private void InsertByPriority(TtsAnnouncement announcement)
    {
        int index = _items.Count;
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Priority < announcement.Priority)
            {
                index = i;
                break;
            }
        }

        _items.Insert(index, announcement);
    }

    private bool ContainsQueuedKey(string key)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (string.Equals(_items[i].Key, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private int FindLowestPriorityIndex()
    {
        if (_items.Count == 0)
        {
            return -1;
        }

        int index = 0;
        for (int i = 1; i < _items.Count; i++)
        {
            if (_items[i].Priority < _items[index].Priority)
            {
                index = i;
            }
        }

        return index;
    }

    private void PruneCooldowns(double now)
    {
        if (_lastPlayed.Count <= CooldownMapLimit)
        {
            return;
        }

        var stale = new List<string>();
        foreach (KeyValuePair<string, double> pair in _lastPlayed)
        {
            if (now - pair.Value > CooldownPruneSeconds)
            {
                stale.Add(pair.Key);
            }
        }

        for (int i = 0; i < stale.Count; i++)
        {
            _lastPlayed.Remove(stale[i]);
        }
    }
}
