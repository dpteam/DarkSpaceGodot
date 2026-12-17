using System;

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
/// Модель чистая: не знает о движке, системе и сети. <see cref="Normalize"/> приводит
/// числовые поля к безопасным диапазонам и заменяет NaN/∞ значениями по умолчанию.
/// Старый файл без секции получает значения, заданные инициализаторами (озвучка включена,
/// процедурный режим, русский язык, субтитры включены, «только важное» включено).
/// </remarks>
public sealed class TtsSettings
{
    /// <summary>Значение по умолчанию для громкости голоса.</summary>
    public const float DefaultVolume = 0.8f;

    /// <summary>Значение по умолчанию для скорости речи.</summary>
    public const float DefaultRate = 1.0f;

    /// <summary>Значение по умолчанию для высоты голоса.</summary>
    public const float DefaultPitch = 1.0f;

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

    /// <summary>Озвучивать только важное (критичные предупреждения и события, без флейвора).</summary>
    public bool ImportantOnly { get; set; } = true;

    /// <summary>Озвучивать подсказки ведения («куда лететь»).</summary>
    public bool AnnounceGuidance { get; set; } = true;

    /// <summary>Дублировать инопланетный оригинал строкой субтитра (для режима «Инопланетный»).</summary>
    public bool ShowAlienOriginal { get; set; } = true;

    /// <summary>Возвращает независимую копию настроек.</summary>
    public TtsSettings Clone() => new()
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
        ImportantOnly = ImportantOnly,
        AnnounceGuidance = AnnounceGuidance,
        ShowAlienOriginal = ShowAlienOriginal,
    };

    /// <summary>Приводит значения к допустимым диапазонам и валидным перечислениям.</summary>
    public void Normalize()
    {
        Mode = Enum.IsDefined(Mode) ? Mode : TtsMode.Procedural;
        Language = Enum.IsDefined(Language) ? Language : TtsLanguage.Russian;
        SubtitleSize = Enum.IsDefined(SubtitleSize) ? SubtitleSize : TtsSubtitleSize.Normal;
        VoiceId = NormalizeId(VoiceId);
        Volume = Finite(Volume, DefaultVolume, 0f, 1f);
        Rate = Finite(Rate, DefaultRate, 0.5f, 2f);
        Pitch = Finite(Pitch, DefaultPitch, 0.5f, 2f);
    }

    private static string NormalizeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return "ship_ai";
        }

        string trimmed = id.Trim();
        return trimmed.Length > 64 ? trimmed.Substring(0, 64) : trimmed;
    }

    private static float Finite(float value, float fallback, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
