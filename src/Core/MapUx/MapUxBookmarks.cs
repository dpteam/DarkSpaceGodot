using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;
using Newtonsoft.Json;

namespace DarkSpace.Core.MapUx;

/// <summary>Вид пользовательской закладки/метки на карте.</summary>
public enum MapUxBookmarkKind
{
    /// <summary>Заметка пилота.</summary>
    Note = 0,

    /// <summary>Ресурсы/добыча.</summary>
    Resource = 1,

    /// <summary>Опасность.</summary>
    Danger = 2,

    /// <summary>Интересный объект.</summary>
    Interesting = 3,
}

/// <summary>Сохранённая закладка узла карты (DTO для JSON).</summary>
public sealed class MapUxBookmarkEntry
{
    /// <summary>Канонический идентификатор узла.</summary>
    public string NodeId { get; set; } = string.Empty;

    /// <summary>Короткая подпись (до 16 символов).</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Вид закладки.</summary>
    public MapUxBookmarkKind Kind { get; set; }
}

/// <summary>Отчёт нормализации UX-настроек карты.</summary>
/// <param name="DroppedBookmarks">Сколько закладок отброшено (некорректный id/неизвестный узел/переполнение).</param>
/// <param name="DuplicateBookmarks">Сколько дубликатов закладок удалено.</param>
/// <param name="SchemaClamped">Была ли прижата версия схемы.</param>
/// <param name="FiltersSanitized">Был ли исправлен набор фильтров.</param>
/// <param name="RadiusClamped">Был ли прижат видимый радиус.</param>
public readonly record struct MapUxPreferencesReport(
    int DroppedBookmarks,
    int DuplicateBookmarks,
    bool SchemaClamped,
    bool FiltersSanitized,
    bool RadiusClamped);

/// <summary>
/// Сохраняемое UX-состояние карты мироздания: фильтры, закладки и последний видимый радиус.
/// Формат — camelCase JSON с инвариантной культурой и версией схемы.
/// </summary>
public sealed class MapUxPreferences
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число закладок.</summary>
    public const int MaxBookmarks = 64;

    /// <summary>Максимальная длина подписи закладки.</summary>
    public const int MaxLabelLength = 16;

    /// <summary>Максимальная длина идентификатора узла.</summary>
    public const int MaxNodeIdLength = 128;

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид, к которому относятся настройки.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Активный набор фильтров слоёв/оверлеев.</summary>
    public MapUxFilter Filters { get; set; } = MapUxFilters.Default;

    /// <summary>Видимый радиус карты, св. лет.</summary>
    public double VisibleRadiusLy { get; set; } = UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy);

    /// <summary>Режим карты: объёмный 3D или плоский 2D (сохраняется как опция).</summary>
    public UniverseMapViewMode ViewMode { get; set; } = UniverseMapViewMode.Volumetric3D;

    /// <summary>Поворот объёмного вида, градусы (в 2D-режиме не применяется, но сохраняется).</summary>
    public double YawDegrees { get; set; } = UniverseMapNavigator.DefaultYawDegrees;

    /// <summary>Наклон объёмного вида, градусы (в 2D-режиме не применяется, но сохраняется).</summary>
    public double PitchDegrees { get; set; } = UniverseMapNavigator.DefaultPitchDegrees;

    /// <summary>Закладки узлов.</summary>
    public List<MapUxBookmarkEntry> Bookmarks { get; set; } = new();

    /// <summary>Сериализует нормализованную копию настроек в детерминированный JSON.</summary>
    /// <returns>JSON camelCase с инвариантной культурой.</returns>
    public string ToJson()
    {
        MapUxPreferences normalized = Normalize(null, out _);
        return JsonConvert.SerializeObject(normalized, MapUxJson.Settings);
    }

    /// <summary>Десериализует настройки из JSON без нормализации содержимого.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Настройки как они записаны.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, даёт null или версия схемы новее текущей.</exception>
    public static MapUxPreferences FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые настройки карты мироздания.");
        }

        MapUxPreferences? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<MapUxPreferences>(json, MapUxJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Настройки карты мироздания повреждены.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Настройки карты мироздания не содержат объекта.");
        }

        if (parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Версия схемы UX карты {parsed.SchemaVersion} новее поддерживаемой {CurrentSchemaVersion}.");
        }

        return parsed;
    }

    /// <summary>
    /// Возвращает нормализованную безопасную копию настроек и отчёт об исправлениях.
    /// </summary>
    /// <param name="map">Карта для проверки существования узлов; <see langword="null"/> — только синтаксис id.</param>
    /// <param name="report">Отчёт о нормализации.</param>
    /// <returns>Безопасная копия настроек.</returns>
    public MapUxPreferences Normalize(UniverseMapModel? map, out MapUxPreferencesReport report)
    {
        bool schemaClamped = SchemaVersion != CurrentSchemaVersion;
        int schema = SchemaVersion < 1 ? 1 : SchemaVersion > CurrentSchemaVersion ? CurrentSchemaVersion : SchemaVersion;

        MapUxFilter sanitizedFilters = MapUxFilters.Sanitize(Filters);
        bool filtersSanitized = sanitizedFilters != Filters;

        double radius = UniverseMapLod.SanitizeRadius(VisibleRadiusLy);
        bool radiusClamped = double.IsNaN(VisibleRadiusLy) || double.IsInfinity(VisibleRadiusLy)
            || Math.Abs(radius - VisibleRadiusLy) > 1e-9;

        var bookmarks = new List<MapUxBookmarkEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int dropped = 0;
        int duplicates = 0;
        if (Bookmarks is not null)
        {
            for (int i = 0; i < Bookmarks.Count; i++)
            {
                MapUxBookmarkEntry? entry = Bookmarks[i];
                if (entry is null)
                {
                    dropped++;
                    continue;
                }

                string? id = SanitizeNodeId(entry.NodeId);
                if (id is null || (map is not null && map.GetNode(id) is null))
                {
                    dropped++;
                    continue;
                }

                if (!seen.Add(id))
                {
                    duplicates++;
                    continue;
                }

                if (bookmarks.Count >= MaxBookmarks)
                {
                    dropped++;
                    seen.Remove(id);
                    continue;
                }

                MapUxBookmarkKind kind = Enum.IsDefined(typeof(MapUxBookmarkKind), entry.Kind)
                    ? entry.Kind
                    : MapUxBookmarkKind.Note;
                bookmarks.Add(new MapUxBookmarkEntry
                {
                    NodeId = id,
                    Label = SanitizeLabel(entry.Label),
                    Kind = kind,
                });
            }
        }

        report = new MapUxPreferencesReport(dropped, duplicates, schemaClamped, filtersSanitized, radiusClamped);
        return new MapUxPreferences
        {
            SchemaVersion = schema,
            WorldSeed = WorldSeed,
            Filters = sanitizedFilters,
            VisibleRadiusLy = radius,
            ViewMode = UniverseMapViewModes.Sanitize(ViewMode),
            YawDegrees = UniverseMapViewModes.NormalizeYaw(YawDegrees, UniverseMapNavigator.DefaultYawDegrees),
            PitchDegrees = UniverseMapViewModes.ClampPitch(PitchDegrees, UniverseMapNavigator.DefaultPitchDegrees),
            Bookmarks = bookmarks,
        };
    }

    /// <summary>Очищает/ограничивает подпись закладки (без управляющих символов).</summary>
    /// <param name="label">Исходная подпись.</param>
    /// <returns>Подпись длиной не более <see cref="MaxLabelLength"/>.</returns>
    public static string SanitizeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return string.Empty;
        }

        var chars = new List<char>(MaxLabelLength);
        string trimmed = label.Trim();
        for (int i = 0; i < trimmed.Length && chars.Count < MaxLabelLength; i++)
        {
            char c = trimmed[i];
            if (!char.IsControl(c))
            {
                chars.Add(c);
            }
        }

        return new string(chars.ToArray()).Trim();
    }

    internal static string? SanitizeNodeId(string? nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            return null;
        }

        string trimmed = nodeId.Trim();
        if (trimmed.Length > MaxNodeIdLength)
        {
            return null;
        }

        return UniverseNodeId.TryParse(trimmed, out _) ? trimmed : null;
    }
}

/// <summary>Операции с закладками/метками в <see cref="MapUxPreferences"/>.</summary>
public static class MapUxBookmarks
{
    /// <summary>Проверяет, есть ли закладка на узле.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <returns><see langword="true"/>, если узел отмечен.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static bool IsBookmarked(MapUxPreferences preferences, string? nodeId)
        => Find(preferences, nodeId) is not null;

    /// <summary>Находит закладку по идентификатору узла.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <returns>Запись закладки или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static MapUxBookmarkEntry? Find(MapUxPreferences preferences, string? nodeId)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        if (string.IsNullOrEmpty(nodeId) || preferences.Bookmarks is null)
        {
            return null;
        }

        for (int i = 0; i < preferences.Bookmarks.Count; i++)
        {
            if (string.Equals(preferences.Bookmarks[i].NodeId, nodeId, StringComparison.Ordinal))
            {
                return preferences.Bookmarks[i];
            }
        }

        return null;
    }

    /// <summary>Добавляет закладку или обновляет существующую.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="label">Подпись (пустая — имя узла из карты или пусто).</param>
    /// <param name="kind">Вид закладки.</param>
    /// <param name="map">Карта для проверки существования узла и имени (необязательно).</param>
    /// <returns><see langword="true"/>, если закладка добавлена/обновлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static bool Set(
        MapUxPreferences preferences,
        string nodeId,
        string? label,
        MapUxBookmarkKind kind,
        UniverseMapModel? map = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        string? id = MapUxPreferences.SanitizeNodeId(nodeId);
        if (id is null)
        {
            return false;
        }

        UniverseNode? node = map?.GetNode(id);
        if (map is not null && node is null)
        {
            return false;
        }

        preferences.Bookmarks ??= new List<MapUxBookmarkEntry>();
        string cleanedLabel = MapUxPreferences.SanitizeLabel(label);
        if (cleanedLabel.Length == 0 && node is not null)
        {
            cleanedLabel = MapUxPreferences.SanitizeLabel(node.Name);
        }

        MapUxBookmarkKind safeKind = Enum.IsDefined(typeof(MapUxBookmarkKind), kind) ? kind : MapUxBookmarkKind.Note;
        MapUxBookmarkEntry? existing = Find(preferences, id);
        if (existing is not null)
        {
            existing.Label = cleanedLabel;
            existing.Kind = safeKind;
            return true;
        }

        if (preferences.Bookmarks.Count >= MapUxPreferences.MaxBookmarks)
        {
            return false;
        }

        preferences.Bookmarks.Add(new MapUxBookmarkEntry { NodeId = id, Label = cleanedLabel, Kind = safeKind });
        return true;
    }

    /// <summary>Удаляет закладку узла.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <returns><see langword="true"/>, если закладка была и удалена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static bool Remove(MapUxPreferences preferences, string? nodeId)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        if (string.IsNullOrEmpty(nodeId) || preferences.Bookmarks is null)
        {
            return false;
        }

        for (int i = 0; i < preferences.Bookmarks.Count; i++)
        {
            if (string.Equals(preferences.Bookmarks[i].NodeId, nodeId, StringComparison.Ordinal))
            {
                preferences.Bookmarks.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    /// <summary>Переключает закладку: добавляет с видом «заметка» или удаляет.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="label">Подпись новой закладки.</param>
    /// <param name="map">Карта для проверки узла (необязательно).</param>
    /// <returns><see langword="true"/>, если узел теперь отмечен.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static bool Toggle(
        MapUxPreferences preferences,
        string nodeId,
        string? label = null,
        UniverseMapModel? map = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        if (IsBookmarked(preferences, nodeId))
        {
            Remove(preferences, nodeId);
            return false;
        }

        return Set(preferences, nodeId, label, MapUxBookmarkKind.Note, map) && IsBookmarked(preferences, nodeId);
    }

    /// <summary>Циклически меняет вид существующей закладки: заметка → ресурс → опасность → интересно.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="kind">Новый вид закладки.</param>
    /// <returns><see langword="true"/>, если закладка найдена и вид изменён.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static bool CycleKind(MapUxPreferences preferences, string? nodeId, out MapUxBookmarkKind kind)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        kind = MapUxBookmarkKind.Note;
        MapUxBookmarkEntry? entry = Find(preferences, nodeId);
        if (entry is null)
        {
            return false;
        }

        int count = Enum.GetValues<MapUxBookmarkKind>().Length;
        int next = ((int)entry.Kind + 1) % count;
        entry.Kind = (MapUxBookmarkKind)next;
        kind = entry.Kind;
        return true;
    }

    /// <summary>Форматирует число закладок для строки статуса.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <returns>Строка вида «закладок: 3».</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public static string CountLabel(MapUxPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        int count = preferences.Bookmarks?.Count ?? 0;
        return "закладок: " + count.ToString(CultureInfo.InvariantCulture);
    }
}
