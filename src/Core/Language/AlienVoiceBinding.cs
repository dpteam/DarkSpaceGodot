using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Audio.Tts;

namespace DarkSpace.Core.Language;

/// <summary>
/// Привязка голосового профиля инопланетного языка к процедурному TTS: готовый
/// <see cref="VoiceProfile"/>, запросы <see cref="SpeechRequest"/> и русское описание параметров.
/// </summary>
/// <remarks>
/// <para>
/// Обёртка не реализует синтез и не зависит от Godot: <see cref="Voice"/> — голосовые данные
/// языка, <see cref="TtsProfile"/> — нормализованный профиль для <c>DarkSpace.Core.Audio.Tts</c>
/// (через <see cref="AlienTtsSpeech.ToVoiceProfile"/>). Один и тот же язык всегда даёт одинаковую
/// привязку; <see cref="CreateRequest(string)"/> кладёт в запрос фонемную строку с паузами,
/// ударениями и вопросительной интонацией.
/// </para>
/// <para>
/// Для будущей интеграции с UI/озвучкой NPC: <see cref="Describe"/> даёт короткую строку
/// параметров для панели, <see cref="EstimateDurationMs"/> — оценку длительности без синтеза.
/// </para>
/// </remarks>
/// <param name="Voice">Голосовой профиль языка.</param>
/// <param name="TtsProfile">Нормализованный профиль для процедурного синтезатора.</param>
public sealed record AlienVoiceBinding(
    AlienVoiceProfile Voice,
    VoiceProfile TtsProfile)
{
    /// <summary>Сид языка/голоса.</summary>
    public ulong LanguageSeed => Voice.Seed;

    /// <summary>Строит привязку из языка (голос берётся из <see cref="AlienLanguage.Voice"/>).</summary>
    /// <param name="language">Язык (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="language"/> равен <see langword="null"/>.</exception>
    public static AlienVoiceBinding FromLanguage(AlienLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return FromProfile(language.Voice);
    }

    /// <summary>Строит привязку из голосового профиля языка.</summary>
    /// <param name="voice">Голосовой профиль (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="voice"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если профиль голоса некорректен.</exception>
    public static AlienVoiceBinding FromProfile(AlienVoiceProfile voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        voice.Validate();
        VoiceProfile ttsProfile = AlienTtsSpeech.ToVoiceProfile(voice);
        return new AlienVoiceBinding(voice, ttsProfile);
    }

    /// <summary>Проверяет согласованность привязки.</summary>
    /// <exception cref="AlienLanguageException">Если голос или TTS-профиль некорректен.</exception>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Voice);
        ArgumentNullException.ThrowIfNull(TtsProfile);
        Voice.Validate();
        if (!string.Equals(TtsProfile.Id, "alien_" + Voice.Character, StringComparison.Ordinal))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "TTS-профиль не соответствует характеру голоса языка.");
        }
    }

    /// <summary>Строит запрос процедурного синтеза для alien-текста.</summary>
    /// <param name="alienText">Alien-текст (можно с вопросительным знаком в конце).</param>
    /// <exception cref="AlienLanguageException">Если текст пуст или не декодируется голосом.</exception>
    public SpeechRequest CreateRequest(string alienText)
    {
        AlienSpeakableUtterance utterance = Voice.Speak(alienText);
        SpeechRequest request = SpeechRequest.FromPhonemes(utterance.Text, TtsProfile, LanguageSeed);
        request.Intonation = utterance.Question ? IntonationMode.Question : IntonationMode.Statement;
        return request;
    }

    /// <summary>Строит запрос синтеза для фразы книги фраз (с учётом вопросительной интонации).</summary>
    /// <param name="entry">Фраза книги фраз.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если фраза не декодируется голосом.</exception>
    public SpeechRequest CreateRequest(AlienPhrasebookEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        SpeechRequest request = SpeechRequest.FromPhonemes(entry.Phonemes, TtsProfile, LanguageSeed);
        request.Intonation = entry.IsQuestion ? IntonationMode.Question : IntonationMode.Statement;
        return request;
    }

    /// <summary>Оценивает длительность озвучки alien-текста в миллисекундах без синтеза.</summary>
    /// <param name="alienText">Alien-текст.</param>
    /// <exception cref="AlienLanguageException">Если текст пуст или не декодируется голосом.</exception>
    public int EstimateDurationMs(string alienText) => Voice.Speak(alienText).EstimatedDurationMs;

    /// <summary>Возвращает русское описание голоса для интерфейса.</summary>
    public string Describe()
    {
        var builder = new StringBuilder(160);
        builder.Append("Голос: ").Append(VoiceCharacterName(Voice.Character));
        builder.Append(" · артикуляция: ").Append(ArticulationName(Voice.Articulation));
        builder.Append(" · ").Append(Voice.PitchHz.ToString("0", CultureInfo.InvariantCulture)).Append(" Гц");
        builder.Append(" · темп ×").Append(Voice.Speed.ToString("0.00", CultureInfo.InvariantCulture));
        builder.Append(" · ").Append(Voice.SampleRate.ToString(CultureInfo.InvariantCulture)).Append(" Гц");
        return builder.ToString();
    }

    /// <summary>Возвращает стабильную подпись привязки для тестов детерминизма.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(160);
        builder.Append(LanguageSeed.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append((int)Voice.Character);
        builder.Append('|');
        builder.Append((int)Voice.Articulation);
        builder.Append('|');
        AppendFloat(builder, Voice.PitchHz);
        AppendFloat(builder, Voice.PitchRangeSemitones);
        AppendFloat(builder, Voice.Speed);
        AppendFloat(builder, Voice.Mouth);
        AppendFloat(builder, Voice.Throat);
        AppendFloat(builder, Voice.VibratoHz);
        AppendFloat(builder, Voice.VibratoDepth);
        AppendFloat(builder, Voice.Breath);
        AppendFloat(builder, Voice.Noise);
        AppendFloat(builder, Voice.Intonation);
        AppendFloat(builder, Voice.Growl);
        AppendFloat(builder, Voice.Whisper);
        AppendFloat(builder, Voice.Singing);
        builder.Append('|');
        builder.Append(Voice.PauseMs.ToString(CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(Voice.ShortPauseMs.ToString(CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(Voice.SampleRate.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(TtsProfile.Id);
        AppendFloat(builder, TtsProfile.BasePitchHz);
        AppendFloat(builder, TtsProfile.Speed);
        AppendFloat(builder, TtsProfile.Mouth);
        AppendFloat(builder, TtsProfile.Throat);
        AppendFloat(builder, TtsProfile.Vibrato);
        AppendFloat(builder, TtsProfile.Growl);
        AppendFloat(builder, TtsProfile.Breathiness);
        return builder.ToString();
    }

    /// <summary>Русское название характера голоса.</summary>
    /// <param name="character">Характер голоса.</param>
    public static string VoiceCharacterName(AlienVoiceCharacter character) => character switch
    {
        AlienVoiceCharacter.Neutral => "нейтральный",
        AlienVoiceCharacter.Growl => "рычащий",
        AlienVoiceCharacter.Whisper => "шёпот",
        AlienVoiceCharacter.Chant => "певучий",
        AlienVoiceCharacter.Buzz => "жужжащий",
        AlienVoiceCharacter.Warble => "вибрирующий",
        AlienVoiceCharacter.Click => "щелкающий",
        AlienVoiceCharacter.Resonant => "гулкий",
        _ => "неизвестный",
    };

    /// <summary>Русское название типа артикуляции.</summary>
    /// <param name="articulation">Тип артикуляции.</param>
    public static string ArticulationName(AlienVoiceArticulation articulation) => articulation switch
    {
        AlienVoiceArticulation.Humanlike => "человекоподобная",
        AlienVoiceArticulation.Wide => "широкая",
        AlienVoiceArticulation.Narrow => "узкая",
        AlienVoiceArticulation.Beak => "клюв",
        AlienVoiceArticulation.Mandible => "жвалы",
        AlienVoiceArticulation.Synthetic => "синтетическая",
        AlienVoiceArticulation.Membrane => "мембрана",
        AlienVoiceArticulation.Dual => "двойной тракт",
        _ => "неизвестная",
    };

    private static void AppendFloat(StringBuilder builder, float value)
    {
        builder.Append(',');
        builder.Append(value.ToString("0.####", CultureInfo.InvariantCulture));
    }
}
