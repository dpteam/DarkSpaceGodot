using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Audio;

/// <summary>Категория TTS-событий: что именно озвучивает бортовой компьютер.</summary>
/// <remarks>
/// Значения стабильны и сериализуются в <c>settings.json</c> строковыми ключами
/// (см. <see cref="TtsCategoryCatalog.Key"/>). Порядок enum совпадает с порядком
/// строк в расширенной панели настроек.
/// </remarks>
public enum TtsCategory
{
    /// <summary>Критические события полёта: топливо, разрушение корпуса, отказы автопилота и опасности.</summary>
    FlightCritical = 0,

    /// <summary>Важные события полёта: стыковка, посадка, взлёт, смена системы, контракты, заправка.</summary>
    FlightImportant = 1,

    /// <summary>Флейвор полёта: информационные и атмосферные уведомления.</summary>
    FlightFlavor = 2,

    /// <summary>Ведение «куда лететь»: шаги маршрута и подсказки цели.</summary>
    Guidance = 3,

    /// <summary>Достижения.</summary>
    Achievements = 4,

    /// <summary>Сохранение и загрузка (быстрое сохранение, слоты, ошибки записи/чтения).</summary>
    Saves = 5,

    /// <summary>Розыск: сканы, отказы в стыковке, изменение уровня розыска.</summary>
    Wanted = 6,

    /// <summary>Хоррор и страх: паника, «кирпичи» (зарезервировано для будущих событий).</summary>
    HorrorFear = 7,

    /// <summary>Дневник и СМИ: записи дневника, новости, медиа-события (зарезервировано).</summary>
    DiaryMedia = 8,

    /// <summary>Реплики NPC и диалоги станции (зарезервировано).</summary>
    NpcDialogue = 9,
}

/// <summary>Тип голоса для отдельной категории озвучки.</summary>
public enum TtsVoiceMode
{
    /// <summary>Как в глобальных настройках TTS (<see cref="TtsSettings.Mode"/>).</summary>
    Auto = 0,

    /// <summary>Системный TTS платформы с фолбэком на процедурный синтез.</summary>
    System = 1,

    /// <summary>Процедурный формантный синтез <c>SpeechSynth</c>.</summary>
    Procedural = 2,

    /// <summary>Инопланетный голос расы (процедурный синтез по фонемам языка).</summary>
    Alien = 3,
}

/// <summary>Пользовательские переопределения озвучки одной категории.</summary>
/// <remarks>
/// Пустой <see cref="VoiceId"/> означает «взять глобальный <see cref="TtsSettings.VoiceId"/>».
/// <see cref="VoiceMode"/> равный <see cref="TtsVoiceMode.Auto"/> означает «взять глобальный
/// <see cref="TtsSettings.Mode"/>». Модель чистая, нормализуется методом <see cref="Normalize"/>.
/// </remarks>
public sealed class TtsCategorySettings
{
    /// <summary>Озвучивать ли события этой категории (включая субтитры).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Тип голоса категории; <see cref="TtsVoiceMode.Auto"/> — глобальный режим.</summary>
    public TtsVoiceMode VoiceMode { get; set; } = TtsVoiceMode.Auto;

    /// <summary>
    /// Идентификатор голоса/пресета категории (≤ 64 символов). Пустая строка — глобальный голос;
    /// для инопланетного режима не используется (голос всегда выводится из расы мира).
    /// </summary>
    public string VoiceId { get; set; } = string.Empty;

    /// <summary>Возвращает независимую копию переопределений категории.</summary>
    public TtsCategorySettings Clone() => new()
    {
        Enabled = Enabled,
        VoiceMode = VoiceMode,
        VoiceId = VoiceId,
    };

    /// <summary>Чинит неизвестный enum типа голоса и нормализует идентификатор голоса.</summary>
    public void Normalize()
    {
        VoiceMode = Enum.IsDefined(VoiceMode) ? VoiceMode : TtsVoiceMode.Auto;
        VoiceId = NormalizeVoiceId(VoiceId);
    }

    /// <summary>Нормализует идентификатор голоса категории: пустой/пробельный — <c>""</c>, иначе trim и лимит 64 символа.</summary>
    /// <param name="id">Исходный идентификатор (может быть <see langword="null"/>).</param>
    /// <returns>Нормализованный идентификатор.</returns>
    public static string NormalizeVoiceId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return string.Empty;
        }

        string trimmed = id.Trim();
        return trimmed.Length > 64 ? trimmed.Substring(0, 64) : trimmed;
    }
}

/// <summary>Описание категории TTS для каталога и UI.</summary>
/// <param name="Category">Значение enum.</param>
/// <param name="Key">Стабильный ключ в JSON (camelCase).</param>
/// <param name="Title">Русское название для UI.</param>
/// <param name="Description">Короткое описание для UI.</param>
/// <param name="DefaultEnabled">Включена ли категория по умолчанию.</param>
public sealed record TtsCategoryInfo(
    TtsCategory Category,
    string Key,
    string Title,
    string Description,
    bool DefaultEnabled);

/// <summary>
/// Каталог категорий TTS-событий: русские названия/описания, порядок, ключи JSON
/// и значения по умолчанию.
/// </summary>
/// <remarks>
/// Каталог статический и детерминированный. По умолчанию выключен только флейвор
/// (<see cref="TtsCategory.FlightFlavor"/>), что совпадает с прежним поведением
/// <see cref="TtsSettings.ImportantOnly"/>; остальные категории, включая зарезервированные
/// под будущие события, включены.
/// </remarks>
public static class TtsCategoryCatalog
{
    /// <summary>Максимальное число категорий (для массивов-фильтров очереди).</summary>
    public const int MaxCategoryCount = 10;

    private static readonly TtsCategoryInfo[] Categories =
    {
        new(
            TtsCategory.FlightCritical,
            "flightCritical",
            "Критические события полёта",
            "Топливо, разрушение корпуса, отказы автопилота/посадки и опасности.",
            true),
        new(
            TtsCategory.FlightImportant,
            "flightImportant",
            "Важные события полёта",
            "Стыковка, посадка, взлёт, смена системы, контракты и заправка.",
            true),
        new(
            TtsCategory.FlightFlavor,
            "flightFlavor",
            "Флейвор и заметки",
            "Информационные и атмосферные уведомления; по умолчанию выключено.",
            false),
        new(
            TtsCategory.Guidance,
            "guidance",
            "Ведение «куда лететь»",
            "Подсказки следующего шага маршрута и цели.",
            true),
        new(
            TtsCategory.Achievements,
            "achievements",
            "Достижения",
            "Разблокировка достижений.",
            true),
        new(
            TtsCategory.Saves,
            "saves",
            "Сохранение и загрузка",
            "Быстрое сохранение, слоты, ошибки записи и чтения.",
            true),
        new(
            TtsCategory.Wanted,
            "wanted",
            "Розыск",
            "Сканы, отказы в стыковке и изменение уровня розыска.",
            true),
        new(
            TtsCategory.HorrorFear,
            "horrorFear",
            "Хоррор и страх",
            "Страх, паника и «кирпичи» (зарезервировано для будущих событий).",
            true),
        new(
            TtsCategory.DiaryMedia,
            "diaryMedia",
            "Дневник и СМИ",
            "Записи дневника, новости и медиа-события (зарезервировано).",
            true),
        new(
            TtsCategory.NpcDialogue,
            "npcDialogue",
            "Реплики NPC",
            "Диалоги NPC станции и «Вестника» (зарезервировано).",
            true),
    };

    /// <summary>Все категории в стабильном порядке отображения.</summary>
    public static IReadOnlyList<TtsCategoryInfo> All => Categories;

    /// <summary>Число категорий в каталоге.</summary>
    public static int Count => Categories.Length;

    /// <summary>Проверяет, является ли значение допустимой категорией каталога.</summary>
    /// <param name="category">Проверяемое значение.</param>
    public static bool IsDefined(TtsCategory category)
    {
        int index = (int)category;
        return index >= 0 && index < Categories.Length && Categories[index].Category == category;
    }

    /// <summary>Возвращает описание категории; для неизвестного значения — первую категорию каталога.</summary>
    /// <param name="category">Категория.</param>
    public static TtsCategoryInfo Get(TtsCategory category)
    {
        if (IsDefined(category))
        {
            return Categories[(int)category];
        }

        return Categories[0];
    }

    /// <summary>Пытается получить описание категории без фолбэка.</summary>
    /// <param name="category">Категория.</param>
    /// <param name="info">Описание или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если категория есть в каталоге.</returns>
    public static bool TryGet(TtsCategory category, out TtsCategoryInfo? info)
    {
        if (IsDefined(category))
        {
            info = Categories[(int)category];
            return true;
        }

        info = null;
        return false;
    }

    /// <summary>Стабильный ключ категории для <c>settings.json</c> (camelCase).</summary>
    /// <param name="category">Категория.</param>
    public static string Key(TtsCategory category) => Get(category).Key;

    /// <summary>Возвращает русское название типа голоса для UI.</summary>
    /// <param name="mode">Тип голоса категории.</param>
    public static string VoiceModeTitle(TtsVoiceMode mode) => mode switch
    {
        TtsVoiceMode.System => "Системный",
        TtsVoiceMode.Procedural => "Процедурный",
        TtsVoiceMode.Alien => "Инопланетный",
        _ => "Авто",
    };

    /// <summary>
    /// Разбирает ключ категории из JSON (camelCase, имя enum или номер без учёта регистра).
    /// </summary>
    /// <param name="key">Строковый ключ.</param>
    /// <param name="category">Распознанная категория.</param>
    /// <returns><see langword="true"/>, если ключ соответствует категории каталога.</returns>
    public static bool TryParseKey(string? key, out TtsCategory category)
    {
        category = default;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        string trimmed = key.Trim();
        for (int i = 0; i < Categories.Length; i++)
        {
            TtsCategoryInfo info = Categories[i];
            if (string.Equals(trimmed, info.Key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, info.Category.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                category = info.Category;
                return true;
            }
        }

        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric)
            && Enum.IsDefined(typeof(TtsCategory), numeric))
        {
            var parsed = (TtsCategory)numeric;
            if (IsDefined(parsed))
            {
                category = parsed;
                return true;
            }
        }

        return false;
    }

    /// <summary>Создаёт словарь категорий со значениями по умолчанию.</summary>
    public static Dictionary<string, TtsCategorySettings> CreateDefaults()
    {
        var result = new Dictionary<string, TtsCategorySettings>(StringComparer.Ordinal);
        for (int i = 0; i < Categories.Length; i++)
        {
            TtsCategoryInfo info = Categories[i];
            result[info.Key] = CreateDefaultSettings(info.Category);
        }

        return result;
    }

    /// <summary>Создаёт переопределения категории по умолчанию (пустой голос, режим Авто).</summary>
    /// <param name="category">Категория.</param>
    public static TtsCategorySettings CreateDefaultSettings(TtsCategory category)
    {
        TtsCategoryInfo info = Get(category);
        return new TtsCategorySettings
        {
            Enabled = info.DefaultEnabled,
            VoiceMode = TtsVoiceMode.Auto,
            VoiceId = string.Empty,
        };
    }
}
