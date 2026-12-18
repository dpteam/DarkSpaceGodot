using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.UI;
using DarkSpace.Core.Versioning;

namespace DarkSpace.Core.Photo;

/// <summary>Именованные пределы альбома фоторежима (без магических чисел в UI).</summary>
public static class PhotoAlbumLimits
{
    /// <summary>Максимум кадров в альбоме за сессию.</summary>
    public const int MaxEntries = 24;

    /// <summary>Максимальная длина подписи кадра.</summary>
    public const int MaxCaptionLength = 96;

    /// <summary>Максимальная длина названия места.</summary>
    public const int MaxPlaceLength = 48;

    /// <summary>Максимальная длина метки времени кадра.</summary>
    public const int MaxTimeLength = 24;

    /// <summary>Максимальная длина имени файла кадра.</summary>
    public const int MaxFileNameLength = 96;

    /// <summary>Максимальный размер JSON альбома при чтении, символы (защита от мусора).</summary>
    public const int MaxJsonChars = 65536;
}

/// <summary>
/// Метаданные одного кадра альбома: место, время, сид мира, подпись и стиль кадра.
/// Строки нормализуются (<see cref="PhotoAlbumCatalog.Normalize"/>), чтобы UI не ломался
/// на пустых значениях, управляющих символах и слишком длинных подписях.
/// </summary>
/// <param name="FileName">Имя файла сохранённого PNG (уникально в альбоме).</param>
/// <param name="Place">Место съёмки: система и ориентир.</param>
/// <param name="TimeLabel">Метка времени от UI-слоя (ядро системные часы не читает).</param>
/// <param name="Caption">Подпись кадра из каталога подписей или пользовательская.</param>
/// <param name="WorldSeed">Сид мира на момент съёмки.</param>
/// <param name="Pose">Поза колобка в кадре.</param>
/// <param name="Filter">Экранный фильтр кадра.</param>
/// <param name="Frame">Рамка кадра.</param>
/// <param name="Sticker">Стикер кадра.</param>
/// <param name="Logo">Режим логотипа на кадре.</param>
/// <param name="PoseStamp">Был ли включён штамп позы.</param>
public sealed record PhotoAlbumEntry(
    string FileName,
    string Place,
    string TimeLabel,
    string Caption,
    ulong WorldSeed,
    PhotoPoseId Pose,
    PhotoFilter Filter,
    PhotoFrameStyle Frame,
    PhotoStickerKind Sticker,
    PhotoLogoMode Logo,
    bool PoseStamp);

/// <summary>
/// Нормализация, JSON и текст публикации альбома фоторежима. Детерминированы: порядок ключей
/// фиксирован, культура инвариантна, системное время и случайность не используются.
/// </summary>
public static class PhotoAlbumCatalog
{
    /// <summary>Версия схемы JSON альбома.</summary>
    public const int SchemaVersion = 1;

    /// <summary>Заглушка места, если ориентир неизвестен.</summary>
    public const string UnknownPlace = "НЕИЗВЕСТНОЕ МЕСТО";

    /// <summary>Заглушка метки времени, если UI её не передал.</summary>
    public const string UnknownTime = "—";

    /// <summary>Заглушка имени файла для некорректного ввода.</summary>
    public const string UnknownFileName = "darkspace_shot.png";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Нейтральные метаданные: используются, если входные данные полностью отсутствуют.</summary>
    public static PhotoAlbumEntry Default => new(
        string.Empty,
        UnknownPlace,
        UnknownTime,
        string.Empty,
        0UL,
        PhotoPoseCatalog.DefaultPose,
        PhotoFilter.Normal,
        PhotoFrameCatalog.DefaultFrame,
        PhotoFrameCatalog.DefaultSticker,
        PhotoFrameCatalog.DefaultLogo,
        true);

    /// <summary>Проверяет, что у записи есть пригодное имя файла (без него кадр не опознать).</summary>
    /// <param name="entry">Запись альбома.</param>
    public static bool IsValid(PhotoAlbumEntry? entry)
        => entry is not null && !string.IsNullOrWhiteSpace(entry.FileName);

    /// <summary>
    /// Нормализует запись: обрезает и чистит строки, подменяет неизвестные enum-значения
    /// детерминированными значениями по умолчанию. <see langword="null"/> даёт <see cref="Default"/>.
    /// </summary>
    /// <param name="entry">Запись альбома или <see langword="null"/>.</param>
    public static PhotoAlbumEntry Normalize(PhotoAlbumEntry? entry)
    {
        if (entry is null)
        {
            return Default;
        }

        return entry with
        {
            FileName = Sanitize(entry.FileName, PhotoAlbumLimits.MaxFileNameLength, UnknownFileName),
            Place = Sanitize(entry.Place, PhotoAlbumLimits.MaxPlaceLength, UnknownPlace),
            TimeLabel = Sanitize(entry.TimeLabel, PhotoAlbumLimits.MaxTimeLength, UnknownTime),
            Caption = Sanitize(entry.Caption, PhotoAlbumLimits.MaxCaptionLength, string.Empty),
            Pose = PhotoPoseCatalog.IsDefined(entry.Pose) ? entry.Pose : PhotoPoseCatalog.DefaultPose,
            Filter = Enum.IsDefined(entry.Filter) ? entry.Filter : PhotoFilter.Normal,
            Frame = Enum.IsDefined(entry.Frame) ? entry.Frame : PhotoFrameCatalog.DefaultFrame,
            Sticker = Enum.IsDefined(entry.Sticker) ? entry.Sticker : PhotoFrameCatalog.DefaultSticker,
            Logo = Enum.IsDefined(entry.Logo) ? entry.Logo : PhotoFrameCatalog.DefaultLogo,
        };
    }

    /// <summary>
    /// Строит человекочитаемое место съёмки: «СИСТЕМА · ориентир». Пустые части пропускаются,
    /// полностью пустой вход даёт <see cref="UnknownPlace"/>.
    /// </summary>
    /// <param name="systemName">Название системы.</param>
    /// <param name="detail">Ориентир: планета, станция, курс.</param>
    public static string FormatPlace(string? systemName, string? detail)
    {
        string system = Sanitize(systemName, PhotoAlbumLimits.MaxPlaceLength, string.Empty);
        string extra = Sanitize(detail, PhotoAlbumLimits.MaxPlaceLength, string.Empty);
        if (system.Length == 0 && extra.Length == 0)
        {
            return UnknownPlace;
        }

        if (system.Length == 0)
        {
            return extra;
        }

        return extra.Length == 0 ? system : system + " · " + extra;
    }

    /// <summary>
    /// Чистит строку: убирает управляющие символы, сжимает пробелы, обрезает по длине.
    /// Пустой результат заменяется <paramref name="fallback"/>.
    /// </summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="maxLength">Максимальная длина результата.</param>
    /// <param name="fallback">Значение для пустого входа.</param>
    public static string Sanitize(string? text, int maxLength, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text) || maxLength <= 0)
        {
            return fallback;
        }

        var builder = new StringBuilder(Math.Min(text.Length, maxLength));
        bool previousSpace = false;
        foreach (char ch in text)
        {
            char normalized = char.IsControl(ch) ? ' ' : ch;
            if (normalized == ' ')
            {
                if (previousSpace || builder.Length == 0)
                {
                    continue;
                }

                previousSpace = true;
            }
            else
            {
                previousSpace = false;
            }

            builder.Append(normalized);
            if (builder.Length >= maxLength)
            {
                break;
            }
        }

        string trimmed = builder.ToString().TrimEnd();
        return trimmed.Length == 0 ? fallback : trimmed;
    }

    /// <summary>Сериализует альбом в JSON camelCase (порядок ключей фиксирован).</summary>
    /// <param name="entries">Записи альбома (каждая нормализуется).</param>
    public static string WriteJson(IEnumerable<PhotoAlbumEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var documents = new List<AlbumEntryDocument>();
        foreach (PhotoAlbumEntry entry in entries)
        {
            PhotoAlbumEntry normalized = Normalize(entry);
            documents.Add(ToDocument(normalized));
        }

        var document = new AlbumDocument
        {
            Schema = SchemaVersion,
            Entries = documents,
        };

        return JsonSerializer.Serialize(document, JsonOptions);
    }

    /// <summary>
    /// Читает альбом из JSON: проверяет схему и предел записей, нормализует поля, пропускает
    /// записи без имени файла и дубликаты имён. Ошибка описывается в <paramref name="error"/>.
    /// </summary>
    /// <param name="json">JSON альбома.</param>
    /// <param name="entries">Прочитанные записи (пусто при ошибке).</param>
    /// <param name="error">Описание ошибки или пустая строка.</param>
    public static bool TryParseJson(
        string? json,
        out IReadOnlyList<PhotoAlbumEntry> entries,
        out string error)
    {
        entries = Array.Empty<PhotoAlbumEntry>();
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Пустой JSON альбома.";
            return false;
        }

        if (json.Length > PhotoAlbumLimits.MaxJsonChars)
        {
            error = "JSON альбома слишком большой.";
            return false;
        }

        AlbumDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<AlbumDocument>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            error = "Повреждённый JSON альбома: " + ex.Message;
            return false;
        }
        catch (NotSupportedException ex)
        {
            error = "Неподдерживаемый JSON альбома: " + ex.Message;
            return false;
        }

        if (document is null)
        {
            error = "Пустой документ альбома.";
            return false;
        }

        if (document.Schema != SchemaVersion)
        {
            error = $"Неподдерживаемая схема альбома: {document.Schema}.";
            return false;
        }

        List<AlbumEntryDocument>? documents = document.Entries;
        if (documents is null)
        {
            entries = Array.Empty<PhotoAlbumEntry>();
            error = string.Empty;
            return true;
        }

        if (documents.Count > PhotoAlbumLimits.MaxEntries)
        {
            error = $"Слишком много кадров в альбоме: {documents.Count}.";
            return false;
        }

        var result = new List<PhotoAlbumEntry>(documents.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlbumEntryDocument item in documents)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.FileName))
            {
                continue;
            }

            PhotoAlbumEntry entry = Normalize(FromDocument(item));
            if (!seen.Add(entry.FileName))
            {
                continue;
            }

            result.Add(entry);
        }

        entries = result;
        error = string.Empty;
        return true;
    }

    private static AlbumEntryDocument ToDocument(PhotoAlbumEntry entry) => new()
    {
        FileName = entry.FileName,
        Place = entry.Place,
        Time = entry.TimeLabel,
        Caption = entry.Caption,
        WorldSeed = entry.WorldSeed,
        Pose = PhotoPoseCatalog.Find(entry.Pose)?.Id ?? PhotoPoseCatalog.Default.Id,
        Filter = FilterId(entry.Filter),
        Frame = PhotoFrameCatalog.FrameId(entry.Frame),
        Sticker = PhotoFrameCatalog.StickerId(entry.Sticker),
        Logo = PhotoFrameCatalog.LogoId(entry.Logo),
        PoseStamp = entry.PoseStamp,
    };

    private static PhotoAlbumEntry FromDocument(AlbumEntryDocument item) => new(
        item.FileName ?? string.Empty,
        item.Place ?? string.Empty,
        item.Time ?? string.Empty,
        item.Caption ?? string.Empty,
        item.WorldSeed,
        PhotoPoseCatalog.FindById(item.Pose) is { } pose ? (PhotoPoseId)pose.Index : PhotoPoseCatalog.DefaultPose,
        ParseFilter(item.Filter),
        PhotoFrameCatalog.ParseFrame(item.Frame),
        PhotoFrameCatalog.ParseSticker(item.Sticker),
        PhotoFrameCatalog.ParseLogo(item.Logo),
        item.PoseStamp ?? true);

    private static string FilterId(PhotoFilter filter)
    {
        string name = Enum.IsDefined(filter) ? filter.ToString() : PhotoFilter.Normal.ToString();
        return name.ToLowerInvariant();
    }

    private static PhotoFilter ParseFilter(string? id)
        => Enum.TryParse(id, ignoreCase: true, out PhotoFilter filter) && Enum.IsDefined(filter)
            ? filter
            : PhotoFilter.Normal;

    private sealed class AlbumDocument
    {
        public int Schema { get; set; }

        public List<AlbumEntryDocument>? Entries { get; set; }
    }

    private sealed class AlbumEntryDocument
    {
        public string? FileName { get; set; }

        public string? Place { get; set; }

        public string? Time { get; set; }

        public string? Caption { get; set; }

        public ulong WorldSeed { get; set; }

        public string? Pose { get; set; }

        public string? Filter { get; set; }

        public string? Frame { get; set; }

        public string? Sticker { get; set; }

        public string? Logo { get; set; }

        public bool? PoseStamp { get; set; }
    }
}

/// <summary>Текст публикации кадра: место, подпись, стиль и сид мира.</summary>
public static class PhotoShareText
{
    /// <summary>
    /// Собирает многострочный текст для буфера обмена/соцсетей. Детерминирован и не содержит
    /// системного времени: всё берётся из нормализованной записи альбома.
    /// </summary>
    /// <param name="entry">Запись альбома.</param>
    public static string Build(PhotoAlbumEntry? entry)
    {
        if (entry is null)
        {
            return string.Empty;
        }

        PhotoAlbumEntry item = PhotoAlbumCatalog.Normalize(entry);
        var builder = new StringBuilder(160);
        builder.Append(PhotoBranding.Wordmark).Append(' ').Append(GameVersion.Version)
            .Append(" · ").Append(item.Place)
            .Append(" · ").Append(item.TimeLabel);
        if (item.Caption.Length > 0)
        {
            builder.Append('\n').Append(item.Caption);
        }

        builder.Append('\n')
            .Append("ПОЗА: ").Append(PhotoPoseCatalog.ShortLabel(item.Pose))
            .Append(" · ФИЛЬТР: ").Append(PhotoModeCatalog.FilterTitle(item.Filter))
            .Append(" · РАМКА: ").Append(PhotoFrameCatalog.FrameTitle(item.Frame).ToUpperInvariant());
        if (item.Sticker != PhotoStickerKind.None)
        {
            builder.Append(" · СТИКЕР: ").Append(PhotoFrameCatalog.StickerTitle(item.Sticker).ToUpperInvariant());
        }

        builder.Append('\n').Append("СИД МИРА: ").Append(item.WorldSeed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.Append('\n').Append(PhotoBranding.ShareTag).Append(" #фоторежим");
        return builder.ToString();
    }
}

/// <summary>
/// Детерминированный каталог подписей кадра. Подписи не зависят от даты и праздников:
/// это нейтральные фразы фоторежима, которые можно переключать в галерее.
/// </summary>
public static class PhotoCaptionCatalog
{
    /// <summary>Пустая подпись — значение по умолчанию.</summary>
    public const string Default = "";

    /// <summary>Все подписи каталога в фиксированном порядке.</summary>
    public static readonly string[] Items =
    {
        Default,
        "ТИХО. ТОЛЬКО ЗВЁЗДЫ И МЫ.",
        "СМЕНА ПРИНЯТА.",
        "ЗДЕСЬ БЫЛ КОЛОБОК.",
        "КРАСИВО УХОДИМ.",
        "КОСМОС СЕГОДНЯ ДОБРЫЙ.",
        "СНЯТО НА ПЛЁНКУ БОРТОВОГО ЖУРНАЛА.",
        "НЕ РАЗБУДИ АРХИТЕКТОРА.",
    };

    /// <summary>Число подписей в каталоге.</summary>
    public static int Count => Items.Length;

    /// <summary>
    /// Переключает подпись по кругу. Неизвестная подпись трактуется как пустая,
    /// чтобы ручной текст не терялся молча при первом нажатии, но и не ломал порядок.
    /// </summary>
    /// <param name="current">Текущая подпись.</param>
    /// <param name="step">Шаг переключения.</param>
    public static string Cycle(string? current, int step)
    {
        if (Items.Length == 0)
        {
            return Default;
        }

        int index = 0;
        if (!string.IsNullOrEmpty(current))
        {
            for (int i = 0; i < Items.Length; i++)
            {
                if (string.Equals(Items[i], current, StringComparison.Ordinal))
                {
                    index = i;
                    break;
                }
            }
        }

        int wrapped = (((index + step) % Items.Length) + Items.Length) % Items.Length;
        return Items[wrapped];
    }
}