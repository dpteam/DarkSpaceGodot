using System;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Язык входа для TTS.</summary>
public enum SpeechLanguage
{
    /// <summary>Определить автоматически (кириллица — русский, иначе английский).</summary>
    Auto,

    /// <summary>Английский текст (правила чтения).</summary>
    English,

    /// <summary>Русский текст (транслитерация в фонемы).</summary>
    Russian,

    /// <summary>Строка фонемных кодов напрямую.</summary>
    PhonemeCodes,
}

/// <summary>Интонационный контур фразы.</summary>
public enum IntonationMode
{
    /// <summary>Определить по пунктуации текста.</summary>
    Auto,

    /// <summary>Ровный тон без подъёмов и спадов.</summary>
    Flat,

    /// <summary>Повествование: общий спад к концу.</summary>
    Statement,

    /// <summary>Вопрос: подъём в конце.</summary>
    Question,

    /// <summary>Восклицание: акцент в начале и спад к концу.</summary>
    Exclamation,
}

/// <summary>Дополнительные параметры одного вызова синтеза.</summary>
public sealed class SpeechOptions
{
    /// <summary>Сид микропросодии и шума.</summary>
    public ulong Seed { get; set; }

    /// <summary>Интонационный контур.</summary>
    public IntonationMode Intonation { get; set; } = IntonationMode.Statement;

    /// <summary>Множитель темпа поверх профиля (0.5..2).</summary>
    public float? RateOverride { get; set; }

    /// <summary>Базовая высота в Гц поверх профиля (50..600).</summary>
    public float? PitchOverride { get; set; }

    /// <summary>Дополнительное усиление, дБ (−24..12).</summary>
    public float? GainDbOverride { get; set; }
}

/// <summary>
/// Запрос на синтез речи: текст или готовая фонемная строка, язык, профиль голоса,
/// переопределения темпа/высоты, интонация и сид.
/// </summary>
/// <remarks>
/// Модель не зависит от движка и сети. Если задан непустой <see cref="Phonemes"/>, он имеет
/// приоритет над <see cref="Text"/>; для чистого фонемного входа используйте
/// <see cref="FromPhonemes"/>. Поля могут быть изменены вызывающим кодом до передачи в
/// <see cref="SpeechSynth.Render"/>.
/// </remarks>
public sealed class SpeechRequest
{
    /// <summary>Текст для преобразования в фонемы.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Готовая фонемная строка (приоритетнее текста).</summary>
    public string Phonemes { get; set; } = string.Empty;

    /// <summary>Язык входа.</summary>
    public SpeechLanguage Language { get; set; } = SpeechLanguage.Auto;

    /// <summary>Профиль голоса; <see langword="null"/> — нейтральный.</summary>
    public VoiceProfile? Profile { get; set; }

    /// <summary>Множитель темпа поверх профиля (0.5..2).</summary>
    public float? RateOverride { get; set; }

    /// <summary>Базовая высота в Гц поверх профиля (50..600).</summary>
    public float? PitchOverride { get; set; }

    /// <summary>Интонационный контур.</summary>
    public IntonationMode Intonation { get; set; } = IntonationMode.Auto;

    /// <summary>Сид микропросодии и шума.</summary>
    public ulong Seed { get; set; }

    /// <summary>Создаёт запрос из текста.</summary>
    /// <param name="text">Текст.</param>
    /// <param name="profile">Профиль голоса (необязательно).</param>
    /// <param name="seed">Сид.</param>
    public static SpeechRequest FromText(string? text, VoiceProfile? profile = null, ulong seed = 0)
        => new()
        {
            Text = text ?? string.Empty,
            Language = SpeechLanguage.Auto,
            Profile = profile,
            Seed = seed,
        };

    /// <summary>Создаёт запрос из готовой фонемной строки.</summary>
    /// <param name="phonemes">Фонемная строка.</param>
    /// <param name="profile">Профиль голоса (необязательно).</param>
    /// <param name="seed">Сид.</param>
    public static SpeechRequest FromPhonemes(string? phonemes, VoiceProfile? profile = null, ulong seed = 0)
        => new()
        {
            Phonemes = phonemes ?? string.Empty,
            Language = SpeechLanguage.PhonemeCodes,
            Profile = profile,
            Seed = seed,
        };
}

/// <summary>Результат синтеза: PCM-буфер и метаданные для кэша/субтитров.</summary>
public sealed class SpeechResult
{
    /// <summary>Создаёт результат.</summary>
    /// <param name="audio">Готовый моно-PCM буфер.</param>
    /// <param name="voiceId">Идентификатор использованного голоса.</param>
    /// <param name="seed">Сид синтеза.</param>
    /// <param name="phonemeCount">Сколько фонем реально озвучено.</param>
    /// <param name="truncated">Была ли фраза обрезана лимитом длительности/числа фонем.</param>
    /// <param name="language">Язык входа.</param>
    /// <param name="intonation">Использованный интонационный контур.</param>
    /// <exception cref="ArgumentNullException"><paramref name="audio"/> равен <see langword="null"/>.</exception>
    public SpeechResult(
        PcmBuffer audio,
        string voiceId,
        ulong seed,
        int phonemeCount,
        bool truncated,
        SpeechLanguage language,
        IntonationMode intonation)
    {
        Audio = audio ?? throw new ArgumentNullException(nameof(audio));
        VoiceId = string.IsNullOrWhiteSpace(voiceId) ? "neutral" : voiceId;
        Seed = seed;
        PhonemeCount = Math.Max(0, phonemeCount);
        Truncated = truncated;
        Language = language;
        Intonation = intonation;
    }

    /// <summary>Готовый моно-PCM буфер (22050 Гц).</summary>
    public PcmBuffer Audio { get; }

    /// <summary>Идентификатор использованного голоса.</summary>
    public string VoiceId { get; }

    /// <summary>Сид синтеза.</summary>
    public ulong Seed { get; }

    /// <summary>Сколько фонем реально озвучено.</summary>
    public int PhonemeCount { get; }

    /// <summary>Фраза обрезана лимитом.</summary>
    public bool Truncated { get; }

    /// <summary>Язык входа.</summary>
    public SpeechLanguage Language { get; }

    /// <summary>Использованный интонационный контур.</summary>
    public IntonationMode Intonation { get; }

    /// <summary>Частота дискретизации, Гц.</summary>
    public int SampleRate => Audio.SampleRate;

    /// <summary>Число кадров.</summary>
    public int Frames => Audio.Frames;

    /// <summary>Длительность, с.</summary>
    public double DurationSeconds => Audio.SampleRate > 0 ? (double)Audio.Frames / Audio.SampleRate : 0.0;

    /// <summary>Сериализует результат в WAV (16-bit PCM) для отладочных дампов.</summary>
    public byte[] ToWavBytes() => PcmWavWriter.ToWavBytes(Audio);
}