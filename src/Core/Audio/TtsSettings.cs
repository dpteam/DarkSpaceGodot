using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Audio;

/// <summary>Режим озвучки бортового компьютера и уведомлений.</summary>
public enum TtsMode
{
    /// <summary>Системный движок платформы (голоса ОС), с фолбэком на процедурный синтез.</summary>
    System = 0,

    /// <summary>Процедурный формантный синтез <c>SpeechSynth</c> — всегда доступен.</summary>
    Procedural = 1,

    /// <summary>Инопланетный голос: фонемы языка расы через процедурный синтез.</summary>
    Alien = 2,
}

/// <summary>Язык озвучки и предпочтения системного голоса.</summary>
public enum TtsLanguage
{
    /// <summary>Русский.</summary>
    Russian = 0,

    /// <summary>Английский.</summary>
    English = 1,

    /// <summary>Литовский.</summary>
    Lithuanian = 2,

    /// <summary>Польский.</summary>
    Polish = 3,

    /// <summary>Инопланетный (фонемы процедурного языка).</summary>
    Alien = 4,
}

/// <summary>Размер строки субтитров.</summary>
public enum TtsSubtitleSize
{
    /// <summary>Обычный (11 px в сетке 640×480).</summary>
    Normal = 0,

    /// <summary>Крупный (13 px) — для чтения с дивана.</summary>
    Large = 1,
}

/// <summary>
/// Пользовательские настройки озвучки (TTS) и субтитров. Живут аддитивной секцией
/// <c>tts</c> в существующем <c>settings.json</c>.
/// </summary>
/// <remarks>
/// <para>
/// Модель чистая: не знает о движке, системе и сети. <see cref="Normalize"/> приводит
/// числовые поля к безопасным диапазонам и заменяет NaN/∞ значениями по умолчанию.
/// Старый файл без секции получает значения, заданные инициализаторами (озвучка включена,
/// процедурный режим, русский язык, субтитры включены, «только важное» включено).
/// </para>
/// <para>
/// Расширенные настройки — словарь <see cref="Categories"/> по категориям
/// <see cref="TtsCategory"/>: включена ли категория, тип голоса и переопределение голоса/пресета.
/// <see cref="ImportantOnly"/> сохранён для совместимости и является зеркалом
/// <c>!Categories["flightFlavor"].Enabled</c>: <c>true</c> — флейвор выключен, <c>false</c> — включён.
/// Старый JSON без секции <c>categories</c> поэтому по-прежнему работает: <c>importantOnly: false</c>
/// включает флейвор, а отсутствие поля оставляет флейвор выключенным.
/// </para>
/// </remarks>
public sealed class TtsSettings
{
    /// <summary>Значение по умолчанию для громкости голоса.</summary>
    public const float DefaultVolume = 0.8f;

    /// <summary>Значение по умолчанию для скорости речи.</summary>
    public const float DefaultRate = 1.0f;

    /// <summary>Значение по умолчанию для высоты голоса.</summary>
    public const float DefaultPitch = 1.0f;

    private const int MaxVoiceIdLength = 64;

    private Dictionary<string, TtsCategorySettings> _categories = TtsCategoryCatalog.CreateDefaults();

    /// <summary>Включена ли озвучка (выключение глушит и субтитры очереди).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Режим синтеза (<see cref="TtsMode"/>).</summary>
    public TtsMode Mode { get; set; } = TtsMode.Procedural;

    /// <summary>Язык озвучки; для процедурного режима влияет на выбор голоса/тембра.</summary>
    public TtsLanguage Language { get; set; } = TtsLanguage.Russian;

    /// <summary>Идентификатор голоса: пресет процедурного синтеза или голос системного движка.</summary>
    public string VoiceId { get; set; } = "ship_ai";

    /// <summary>Громкость голоса (0..1).</summary>
    public float Volume { get; set; } = DefaultVolume;

    /// <summary>Скорость речи (0.5..2).</summary>
    public float Rate { get; set; } = DefaultRate;

    /// <summary>Высота голоса (0.5..2; 1 — как в профиле).</summary>
    public float Pitch { get; set; } = DefaultPitch;

    /// <summary>Показывать субтитры произносимых фраз.</summary>
    public bool SubtitlesEnabled { get; set; } = true;

    /// <summary>Размер субтитров.</summary>
    public TtsSubtitleSize SubtitleSize { get; set; } = TtsSubtitleSize.Normal;

    /// <summary>
    /// Озвучивать только важное. Совместимый алиас: <see langword="true"/> эквивалентно
    /// выключенной категории <see cref="TtsCategory.FlightFlavor"/>.
    /// </summary>
    public bool ImportantOnly
    {
        get => !GetCategory(TtsCategory.FlightFlavor).Enabled;
        set => GetCategory(TtsCategory.FlightFlavor).Enabled = !value;
    }

    /// <summary>Озвучивать подсказки ведения («куда лететь»).</summary>
    public bool AnnounceGuidance { get; set; } = true;

    /// <summary>Дублировать инопланетный оригинал строкой субтитра (для режима «Инопланетный»).</summary>
    public bool ShowAlienOriginal { get; set; } = true;

    /// <summary>
    /// Расширенные настройки по категориям: ключ — <see cref="TtsCategoryCatalog.Key"/>,
    /// значение — включённость, тип голоса и переопределение голоса.
    /// </summary>
    /// <remarks>
    /// Сериализуется последним свойством, чтобы при чтении JSON категории имели приоритет
    /// над совместимым полем <c>importantOnly</c>. <see cref="Normalize"/> удаляет неизвестные
    /// и дублирующиеся ключи и восстанавливает недостающие категории по умолчанию.
    /// </remarks>
    [JsonPropertyOrder(100)]
    public Dictionary<string, TtsCategorySettings> Categories
    {
        get => _categories ??= TtsCategoryCatalog.CreateDefaults();
        set
        {
            _categories = new Dictionary<string, TtsCategorySettings>(StringComparer.Ordinal);
            if (value is null)
            {
                return;
            }

            foreach (KeyValuePair<string, TtsCategorySettings> pair in value)
            {
                if (pair.Key is null || pair.Value is null)
                {
                    continue;
                }

                _categories[pair.Key] = pair.Value;
            }
        }
    }

    /// <summary>Возвращает переопределения указанной категории (создаёт запись по умолчанию при отсутствии).</summary>
    /// <param name="category">Категория TTS.</param>
    /// <returns>Живой объект настроек категории; для неизвестного enum — временный объект по умолчанию.</returns>
    public TtsCategorySettings GetCategory(TtsCategory category)
    {
        if (!TtsCategoryCatalog.IsDefined(category))
        {
            return new TtsCategorySettings();
        }

        _categories ??= TtsCategoryCatalog.CreateDefaults();
        string key = TtsCategoryCatalog.Key(category);
        if (!_categories.TryGetValue(key, out TtsCategorySettings? settings) || settings is null)
        {
            settings = TtsCategoryCatalog.CreateDefaultSettings(category);
            _categories[key] = settings;
        }

        return settings;
    }

    /// <summary>Возвращает независимую копию настроек (категории копируются глубоко).</summary>
    public TtsSettings Clone()
    {
        var copy = new TtsSettings
        {
            Enabled = Enabled,
            Mode = Mode,
            Language = Language,
            VoiceId = VoiceId,
            Volume = Volume,
            Rate = Rate,
            Pitch = Pitch,
            SubtitlesEnabled = SubtitlesEnabled,
            SubtitleSize = SubtitleSize,
            AnnounceGuidance = AnnounceGuidance,
            ShowAlienOriginal = ShowAlienOriginal,
        };
        copy._categories = new Dictionary<string, TtsCategorySettings>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, TtsCategorySettings> pair in Categories)
        {
            if (pair.Value is null)
            {
                continue;
            }

            copy._categories[pair.Key] = pair.Value.Clone();
        }

        if (copy._categories.Count == 0)
        {
            copy._categories = TtsCategoryCatalog.CreateDefaults();
        }

        return copy;
    }

    /// <summary>Приводит значения к допустимым диапазонам, валидным перечислениям и каноническому каталогу категорий.</summary>
    public void Normalize()
    {
        Mode = Enum.IsDefined(Mode) ? Mode : TtsMode.Procedural;
        Language = Enum.IsDefined(Language) ? Language : TtsLanguage.Russian;
        SubtitleSize = Enum.IsDefined(SubtitleSize) ? SubtitleSize : TtsSubtitleSize.Normal;
        VoiceId = NormalizeId(VoiceId);
        Volume = Finite(Volume, DefaultVolume, 0f, 1f);
        Rate = Finite(Rate, DefaultRate, 0.5f, 2f);
        Pitch = Finite(Pitch, DefaultPitch, 0.5f, 2f);
        _categories = CanonicalizeCategories(_categories);
    }

    /// <summary>Сравнивает все поля настроек, включая категории, без учёта ссылочной идентичности.</summary>
    /// <param name="other">Другие настройки или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если значения совпадают.</returns>
    public bool ValueEquals(TtsSettings? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        if (Enabled != other.Enabled
            || Mode != other.Mode
            || Language != other.Language
            || !string.Equals(VoiceId, other.VoiceId, StringComparison.Ordinal)
            || !Volume.Equals(other.Volume)
            || !Rate.Equals(other.Rate)
            || !Pitch.Equals(other.Pitch)
            || SubtitlesEnabled != other.SubtitlesEnabled
            || SubtitleSize != other.SubtitleSize
            || AnnounceGuidance != other.AnnounceGuidance
            || ShowAlienOriginal != other.ShowAlienOriginal)
        {
            return false;
        }

        for (int i = 0; i < TtsCategoryCatalog.Count; i++)
        {
            TtsCategory category = TtsCategoryCatalog.All[i].Category;
            TtsCategorySettings a = GetCategory(category);
            TtsCategorySettings b = other.GetCategory(category);
            if (a.Enabled != b.Enabled
                || a.VoiceMode != b.VoiceMode
                || !string.Equals(a.VoiceId, b.VoiceId, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, TtsCategorySettings> CanonicalizeCategories(
        Dictionary<string, TtsCategorySettings>? source)
    {
        var result = new Dictionary<string, TtsCategorySettings>(StringComparer.Ordinal);
        for (int i = 0; i < TtsCategoryCatalog.Count; i++)
        {
            TtsCategoryInfo info = TtsCategoryCatalog.All[i];
            TtsCategorySettings? found = FindCategoryEntry(source, info);
            TtsCategorySettings entry = found?.Clone() ?? TtsCategoryCatalog.CreateDefaultSettings(info.Category);
            entry.Normalize();
            result[info.Key] = entry;
        }

        return result;
    }

    private static TtsCategorySettings? FindCategoryEntry(
        Dictionary<string, TtsCategorySettings>? source,
        TtsCategoryInfo info)
    {
        if (source is null || source.Count == 0)
        {
            return null;
        }

        TtsCategorySettings? found = null;
        string? bestKey = null;
        bool bestExact = false;
        foreach (KeyValuePair<string, TtsCategorySettings> pair in source)
        {
            if (pair.Value is null
                || !TtsCategoryCatalog.TryParseKey(pair.Key, out TtsCategory parsed)
                || parsed != info.Category)
            {
                continue;
            }

            bool exact = string.Equals(pair.Key, info.Key, StringComparison.Ordinal);
            if (found is null
                || (exact && !bestExact)
                || (exact == bestExact && string.CompareOrdinal(pair.Key, bestKey) < 0))
            {
                found = pair.Value;
                bestKey = pair.Key;
                bestExact = exact;
            }
        }

        return found;
    }

    private static string NormalizeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return "ship_ai";
        }

        string trimmed = id.Trim();
        return trimmed.Length > MaxVoiceIdLength ? trimmed.Substring(0, MaxVoiceIdLength) : trimmed;
    }

    private static float Finite(float value, float fallback, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
