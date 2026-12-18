using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Настройки панели чтения: закладки, режим заголовка, сортировка, вкладка и архив.
/// </summary>
/// <remarks>
/// <para>
/// Закладки и режимы — часть игрока, а не мира: они не входят в снимок симуляции, не влияют на
/// физику/экономику и не ломают golden. Подписки живут в <see cref="MediaFeed"/> и сохраняются
/// вместе с <see cref="MediaState"/>, поэтому здесь не дублируются.
/// </para>
/// <para>
/// Набор закладок хранится отсортированным по возрастанию идентификатора и ограничен
/// <see cref="MaxBookmarks"/>; JSON детерминирован, культура не зависит от ОС.
/// </para>
/// </remarks>
public sealed class MediaReaderPreferences
{
    /// <summary>Максимальное число закладок.</summary>
    public const int MaxBookmarks = 256;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    private readonly List<ulong> _bookmarks = new(MaxBookmarks);

    /// <summary>Создаёт настройки для мира.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public MediaReaderPreferences(ulong worldSeed)
    {
        WorldSeed = worldSeed;
    }

    /// <summary>Мировой сид, к которому относятся закладки.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Режим заголовка: перевод или инопланетный оригинал.</summary>
    public MediaReaderTitleMode TitleMode { get; private set; } = MediaReaderTitleMode.Translated;

    /// <summary>Порядок сортировки ленты.</summary>
    public MediaReaderSort Sort { get; private set; } = MediaReaderSort.Feed;

    /// <summary>Последняя открытая вкладка.</summary>
    public MediaReaderTab Tab { get; private set; } = MediaReaderTab.Feed;

    /// <summary>Показывать устаревшие выпуски (архив газеты).</summary>
    public bool IncludeExpired { get; private set; } = true;

    /// <summary>Число закладок.</summary>
    public int BookmarkCount => _bookmarks.Count;

    /// <summary>Статья в закладках.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    public bool IsBookmarked(ulong articleId) => _bookmarks.BinarySearch(articleId) >= 0;

    /// <summary>Добавляет закладку.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    /// <returns><see langword="true"/>, если закладка добавлена.</returns>
    public bool AddBookmark(ulong articleId)
    {
        if (_bookmarks.Count >= MaxBookmarks)
        {
            return false;
        }

        int index = _bookmarks.BinarySearch(articleId);
        if (index >= 0)
        {
            return false;
        }

        _bookmarks.Insert(~index, articleId);
        return true;
    }

    /// <summary>Удаляет закладку.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    /// <returns><see langword="true"/>, если закладка была.</returns>
    public bool RemoveBookmark(ulong articleId)
    {
        int index = _bookmarks.BinarySearch(articleId);
        if (index < 0)
        {
            return false;
        }

        _bookmarks.RemoveAt(index);
        return true;
    }

    /// <summary>Переключает закладку.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    /// <returns>Новое состояние закладки.</returns>
    public bool ToggleBookmark(ulong articleId)
    {
        if (IsBookmarked(articleId))
        {
            RemoveBookmark(articleId);
            return false;
        }

        AddBookmark(articleId);
        return IsBookmarked(articleId);
    }

    /// <summary>Удаляет все закладки.</summary>
    public void ClearBookmarks() => _bookmarks.Clear();

    /// <summary>Копия закладок по возрастанию идентификатора.</summary>
    public ulong[] CaptureBookmarks() => _bookmarks.ToArray();

    /// <summary>Задаёт режим заголовка.</summary>
    /// <param name="mode">Режим.</param>
    public void SetTitleMode(MediaReaderTitleMode mode)
    {
        if (Enum.IsDefined(typeof(MediaReaderTitleMode), mode))
        {
            TitleMode = mode;
        }
    }

    /// <summary>Задаёт порядок сортировки.</summary>
    /// <param name="sort">Порядок.</param>
    public void SetSort(MediaReaderSort sort)
    {
        if (Enum.IsDefined(typeof(MediaReaderSort), sort))
        {
            Sort = sort;
        }
    }

    /// <summary>Задаёт последнюю вкладку.</summary>
    /// <param name="tab">Вкладка.</param>
    public void SetTab(MediaReaderTab tab)
    {
        if (Enum.IsDefined(typeof(MediaReaderTab), tab))
        {
            Tab = tab;
        }
    }

    /// <summary>Включает или выключает показ устаревших выпусков.</summary>
    /// <param name="include">Показывать архив.</param>
    public void SetIncludeExpired(bool include) => IncludeExpired = include;

    /// <summary>Создаёт сохраняемое представление настроек.</summary>
    public MediaReaderSaveState CaptureSave() => new()
    {
        SchemaVersion = MediaReaderSaveState.CurrentSchemaVersion,
        WorldSeed = WorldSeed,
        TitleMode = (int)TitleMode,
        Sort = (int)Sort,
        Tab = (int)Tab,
        IncludeExpired = IncludeExpired,
        Bookmarks = new List<ulong>(_bookmarks),
    };

    /// <summary>Восстанавливает настройки из сохраняемого представления с исправлениями.</summary>
    /// <param name="data">Сохраняемые данные (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="data"/> равен <see langword="null"/>.</exception>
    public static MediaReaderPreferences FromSave(MediaReaderSaveState data)
    {
        ArgumentNullException.ThrowIfNull(data);
        MediaReaderSaveState clamped = data.Clamped();
        var preferences = new MediaReaderPreferences(clamped.WorldSeed)
        {
            TitleMode = (MediaReaderTitleMode)clamped.TitleMode,
            Sort = (MediaReaderSort)clamped.Sort,
            Tab = (MediaReaderTab)clamped.Tab,
            IncludeExpired = clamped.IncludeExpired,
        };
        for (int i = 0; i < clamped.Bookmarks.Count; i++)
        {
            preferences._bookmarks.Add(clamped.Bookmarks[i]);
        }

        return preferences;
    }

    /// <summary>Сериализует настройки в детерминированную JSON-строку.</summary>
    /// <param name="preferences">Настройки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static string ToJson(MediaReaderPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        return JsonConvert.SerializeObject(preferences.CaptureSave(), JsonSettings);
    }

    /// <summary>Читает настройки из JSON без исправлений.</summary>
    /// <param name="json">JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст или повреждён.</exception>
    public static MediaReaderPreferences FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые настройки читателя СМИ.");
        }

        try
        {
            MediaReaderSaveState? data = JsonConvert.DeserializeObject<MediaReaderSaveState>(json, JsonSettings);
            if (data == null)
            {
                throw new InvalidDataException("Настройки читателя СМИ не содержат данных.");
            }

            return FromSave(data);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Настройки читателя СМИ повреждены.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить настройки: пустой/битый JSON даёт пустые настройки и типизированный
    /// статус, а частично испорченные поля — <see cref="MediaStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="preferences">Загруженные настройки; никогда не <see langword="null"/>.</param>
    public static MediaStateLoadStatus TryLoad(string? json, out MediaReaderPreferences preferences)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            preferences = new MediaReaderPreferences(0UL);
            return MediaStateLoadStatus.Empty;
        }

        MediaReaderSaveState loaded;
        try
        {
            loaded = JsonConvert.DeserializeObject<MediaReaderSaveState>(json, JsonSettings) ?? new MediaReaderSaveState();
        }
        catch (JsonException)
        {
            preferences = new MediaReaderPreferences(0UL);
            return MediaStateLoadStatus.Corrupt;
        }

        MediaReaderSaveState clamped = loaded.Clamped();
        preferences = FromSave(clamped);
        bool unchanged = string.Equals(
            JsonConvert.SerializeObject(loaded, JsonSettings),
            JsonConvert.SerializeObject(clamped, JsonSettings),
            StringComparison.Ordinal);
        return unchanged ? MediaStateLoadStatus.Ok : MediaStateLoadStatus.Repaired;
    }
}
