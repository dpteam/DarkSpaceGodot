using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Media;

/// <summary>
/// Неизменяемое описание архетипа издания: пулы названий и девизов, стиль, политика проверки,
/// диапазоны репутации, частоты выпусков и порога важности.
/// </summary>
/// <remarks>
/// Каталог — единственный источник шаблонов. Генератор только выбирает элементы пулов
/// детерминированными сидами, поэтому названия и характеры изданий воспроизводимы.
/// </remarks>
public sealed class MediaOutletDefinition
{
    private readonly string[] _nameWords;
    private readonly string[] _namePatterns;
    private readonly string[] _mottos;

    /// <summary>Архетип.</summary>
    public MediaOutletKind Kind { get; }

    /// <summary>Название архетипа для UI и документации.</summary>
    public string Title { get; }

    /// <summary>Краткое описание архетипа.</summary>
    public string Description { get; }

    /// <summary>Предвзятость по умолчанию.</summary>
    public MediaBias DefaultBias { get; }

    /// <summary>Тон по умолчанию.</summary>
    public MediaTone DefaultTone { get; }

    /// <summary>Аудитория по умолчанию.</summary>
    public MediaAudience Audience { get; }

    /// <summary>Дальность по умолчанию.</summary>
    public MediaReach Reach { get; }

    /// <summary>Политика проверки фактов по умолчанию.</summary>
    public MediaVerificationPolicy VerificationPolicy { get; }

    /// <summary>Текстовый префикс логотипа.</summary>
    public string LogoPrefix { get; }

    /// <summary>Пулы слов для названий.</summary>
    public IReadOnlyList<string> NameWords { get; }

    /// <summary>Шаблоны названий с подстановкой <c>{0}</c>.</summary>
    public IReadOnlyList<string> NamePatterns { get; }

    /// <summary>Пулы девизов.</summary>
    public IReadOnlyList<string> Mottos { get; }

    /// <summary>Минимальная репутация.</summary>
    public int MinReputation { get; }

    /// <summary>Максимальная репутация.</summary>
    public int MaxReputation { get; }

    /// <summary>Минимальное доверие.</summary>
    public int MinTrust { get; }

    /// <summary>Максимальное доверие.</summary>
    public int MaxTrust { get; }

    /// <summary>Минимальная сенсационность.</summary>
    public int MinSensationalism { get; }

    /// <summary>Максимальная сенсационность.</summary>
    public int MaxSensationalism { get; }

    /// <summary>Минимальная частота выпусков, игровые секунды.</summary>
    public long MinIntervalSeconds { get; }

    /// <summary>Максимальная частота выпусков, игровые секунды.</summary>
    public long MaxIntervalSeconds { get; }

    /// <summary>Минимальный порог важности.</summary>
    public int MinImportance { get; }

    /// <summary>Максимальный порог важности.</summary>
    public int MaxImportance { get; }

    /// <summary>Шанс промолчать даже о важном событии, промилле 0..1000.</summary>
    public int SilencePermille { get; }

    internal MediaOutletDefinition(
        MediaOutletKind kind,
        string title,
        string description,
        MediaBias defaultBias,
        MediaTone defaultTone,
        MediaAudience audience,
        MediaReach reach,
        MediaVerificationPolicy verificationPolicy,
        string logoPrefix,
        string[] nameWords,
        string[] namePatterns,
        string[] mottos,
        int minReputation,
        int maxReputation,
        int minTrust,
        int maxTrust,
        int minSensationalism,
        int maxSensationalism,
        long minIntervalSeconds,
        long maxIntervalSeconds,
        int minImportance,
        int maxImportance,
        int silencePermille)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(logoPrefix))
        {
            throw new ArgumentException("Архетип издания требует названия и префикса логотипа.", nameof(title));
        }

        if (nameWords is null || nameWords.Length == 0 || namePatterns is null || namePatterns.Length == 0
            || mottos is null || mottos.Length == 0)
        {
            throw new ArgumentException("Пулы названий и девизов не могут быть пустыми.", nameof(nameWords));
        }

        if (minReputation < 0 || maxReputation > 100 || minReputation > maxReputation
            || minTrust < 0 || maxTrust > 100 || minTrust > maxTrust
            || minSensationalism < 0 || maxSensationalism > 100 || minSensationalism > maxSensationalism
            || minImportance < 0 || maxImportance > 1000 || minImportance > maxImportance
            || silencePermille < 0 || silencePermille > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(minReputation), "Диапазоны архетипа издания заданы некорректно.");
        }

        if (minIntervalSeconds < MediaOutlet.MinIntervalSeconds || maxIntervalSeconds > MediaOutlet.MaxIntervalSeconds
            || minIntervalSeconds > maxIntervalSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(minIntervalSeconds), "Частота выпусков архетипа вне диапазона.");
        }

        Kind = kind;
        Title = title;
        Description = description ?? string.Empty;
        DefaultBias = defaultBias;
        DefaultTone = defaultTone;
        Audience = audience;
        Reach = reach;
        VerificationPolicy = verificationPolicy;
        LogoPrefix = logoPrefix;
        _nameWords = (string[])nameWords.Clone();
        _namePatterns = (string[])namePatterns.Clone();
        _mottos = (string[])mottos.Clone();
        NameWords = new ReadOnlyCollection<string>(_nameWords);
        NamePatterns = new ReadOnlyCollection<string>(_namePatterns);
        Mottos = new ReadOnlyCollection<string>(_mottos);
        MinReputation = minReputation;
        MaxReputation = maxReputation;
        MinTrust = minTrust;
        MaxTrust = maxTrust;
        MinSensationalism = minSensationalism;
        MaxSensationalism = maxSensationalism;
        MinIntervalSeconds = minIntervalSeconds;
        MaxIntervalSeconds = maxIntervalSeconds;
        MinImportance = minImportance;
        MaxImportance = maxImportance;
        SilencePermille = silencePermille;
    }
}