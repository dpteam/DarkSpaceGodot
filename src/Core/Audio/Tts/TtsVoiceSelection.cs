using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Голос, доступный системному движку платформы.</summary>
/// <param name="Id">Идентификатор голоса для передачи в движок.</param>
/// <param name="Language">Код языка в формате <c>lang_Variant</c> (например, <c>ru_RU</c>).</param>
/// <param name="Name">Человекочитаемое имя голоса.</param>
public sealed record TtsSystemVoice(string Id, string Language, string Name);

/// <summary>Чем закончился выбор системного голоса.</summary>
public enum TtsVoiceMatch
{
    /// <summary>Найден сохранённый пользователем голос с нужным языком.</summary>
    Preferred = 0,

    /// <summary>Найден любой голос нужного языка.</summary>
    SameLanguage = 1,

    /// <summary>Голоса нужного языка нет — взят голос другого языка.</summary>
    FallbackOther = 2,

    /// <summary>Голосов нет вообще: вызывающий код должен перейти на процедурный синтез.</summary>
    None = 3,
}

/// <summary>Коды языков и выбор системного голоса с фолбэком.</summary>
/// <remarks>
/// Логика чистая: список голосов приходит из слоя движка как <see cref="TtsSystemVoice"/>,
/// поэтому выбор языка/голоса проверяется unit-тестами без запуска игры.
/// </remarks>
public static class TtsVoiceSelector
{
    /// <summary>Двухбуквенный код языка для системного движка.</summary>
    /// <param name="language">Язык настроек.</param>
    /// <returns><c>ru</c>, <c>en</c>, <c>lt</c>, <c>pl</c> или пустая строка для инопланетного.</returns>
    public static string LanguageCode(TtsLanguage language) => language switch
    {
        TtsLanguage.Russian => "ru",
        TtsLanguage.English => "en",
        TtsLanguage.Lithuanian => "lt",
        TtsLanguage.Polish => "pl",
        _ => string.Empty,
    };

    /// <summary>Совпадает ли код языка голоса с запрошенным (сравнение префикса без регистра).</summary>
    /// <param name="voiceLanguage">Код вида <c>ru_RU</c>.</param>
    /// <param name="language">Запрошенный язык.</param>
    public static bool Matches(string? voiceLanguage, TtsLanguage language)
    {
        string code = LanguageCode(language);
        if (code.Length == 0 || string.IsNullOrWhiteSpace(voiceLanguage))
        {
            return false;
        }

        string trimmed = voiceLanguage.Trim();
        if (trimmed.Length < code.Length || !trimmed.StartsWith(code, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return trimmed.Length == code.Length || trimmed[code.Length] is '_' or '-';
    }

    /// <summary>
    /// Выбирает голос: сначала сохранённый идентификатор с нужным языком, затем любой голос
    /// нужного языка, затем любой доступный голос. Пустой список — <see cref="TtsVoiceMatch.None"/>.
    /// </summary>
    /// <param name="voices">Голоса системного движка (может быть пустым).</param>
    /// <param name="language">Желаемый язык.</param>
    /// <param name="preferredId">Сохранённый пользователем идентификатор голоса.</param>
    /// <param name="match">Чем закончился выбор.</param>
    /// <returns>Идентификатор голоса или <see langword="null"/>.</returns>
    public static string? Select(
        IReadOnlyList<TtsSystemVoice>? voices,
        TtsLanguage language,
        string? preferredId,
        out TtsVoiceMatch match)
    {
        match = TtsVoiceMatch.None;
        if (voices is null || voices.Count == 0)
        {
            return null;
        }

        string preferred = preferredId?.Trim() ?? string.Empty;
        if (preferred.Length > 0)
        {
            for (int i = 0; i < voices.Count; i++)
            {
                TtsSystemVoice voice = voices[i];
                if (string.Equals(voice.Id, preferred, StringComparison.OrdinalIgnoreCase)
                    && Matches(voice.Language, language))
                {
                    match = TtsVoiceMatch.Preferred;
                    return voice.Id;
                }
            }
        }

        for (int i = 0; i < voices.Count; i++)
        {
            if (Matches(voices[i].Language, language))
            {
                match = TtsVoiceMatch.SameLanguage;
                return voices[i].Id;
            }
        }

        match = TtsVoiceMatch.FallbackOther;
        return voices[0].Id;
    }
}
