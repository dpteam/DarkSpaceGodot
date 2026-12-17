using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>Настройки модели интересности и порогов «болтливости».</summary>
/// <remarks>
/// Веса нормируются суммой, поэтому их можно менять без пересчёта шкалы 0…1.
/// <see cref="Threshold"/> задаёт минимальную оценку для каждой «болтливости».
/// </remarks>
public sealed class DiaryInterestingnessConfig
{
    /// <summary>Порог для молчаливого дневника.</summary>
    public double ThresholdQuiet { get; init; } = 0.58;

    /// <summary>Порог для обычного дневника.</summary>
    public double ThresholdNormal { get; init; } = 0.42;

    /// <summary>Порог для болтливого дневника.</summary>
    public double ThresholdGossipy { get; init; } = 0.26;

    /// <summary>Вес новизны (редкость перехода и типа в летописи).</summary>
    public double NoveltyWeight { get; init; } = 0.38;

    /// <summary>Вес контраста с обычным.</summary>
    public double ContrastWeight { get; init; } = 0.22;

    /// <summary>Вес эмоционального веса события.</summary>
    public double EmotionalWeight { get; init; } = 0.28;

    /// <summary>Вес связи с прошлыми записями.</summary>
    public double LinkWeight { get; init; } = 0.12;

    /// <summary>Амплитуда детерминированного шума от сида (0 — без шума).</summary>
    public double JitterAmplitude { get; init; } = 0.03;

    /// <summary>Окно повтора: одинаковый отпечаток внутри окна считается дублем.</summary>
    public long RepeatWindowSeconds { get; init; } = 21_600L;

    /// <summary>Сколько последних записей учитывается в связях.</summary>
    public int LinkWindowEntries { get; init; } = 12;

    /// <summary>Порог интересности для выбранной болтливости.</summary>
    /// <param name="verbosity">Болтливость.</param>
    public double Threshold(DiaryVerbosity verbosity) => verbosity switch
    {
        DiaryVerbosity.Quiet => ThresholdQuiet,
        DiaryVerbosity.Gossipy => ThresholdGossipy,
        _ => ThresholdNormal,
    };
}

/// <summary>Разбор оценки интересности события.</summary>
/// <param name="Score01">Итоговая интересность 0…1.</param>
/// <param name="Novelty01">Новизна 0…1.</param>
/// <param name="Contrast01">Контраст с обычным 0…1.</param>
/// <param name="Emotional01">Эмоциональный вес 0…1.</param>
/// <param name="Link01">Связь с прошлыми записями 0…1.</param>
/// <param name="TransitionBits">Неожиданность перехода в битах.</param>
/// <param name="IsRepeat">Событие повторяет уже записанное в окне повтора.</param>
/// <param name="ModelEmpty">История цепи была пуста (первое событие).</param>
public sealed record DiaryInterest(
    double Score01,
    double Novelty01,
    double Contrast01,
    double Emotional01,
    double Link01,
    double TransitionBits,
    bool IsRepeat,
    bool ModelEmpty);

/// <summary>
/// Оценка «интересности/необычности» события на марковской цепи порядка 1–2.
/// </summary>
/// <remarks>
/// <para>
/// Итоговая оценка — нормированная смесь четырёх сигналов:
/// <list type="bullet">
/// <item>новизна: неожиданность перехода <c>−log2 P(kind)</c> и редкость типа в самой летописи;</item>
/// <item>контраст: насколько тип реже самого вероятного следующего события;</item>
/// <item>эмоциональный вес: профиль типа, опасность, важность и хороший/плохой исход;</item>
/// <item>связь: общие участники, та же система и общие теги с недавними записями.</item>
/// </list>
/// </para>
/// <para>
/// Скучное отсекается порогом болтливости, крупное и опасное проходит всегда. Повтор
/// отпечатка в окне повтора даёт нулевую оценку и флаг <see cref="DiaryInterest.IsRepeat"/>.
/// Шум от сида необязателен, детерминирован и нужен, чтобы две одинаковые по смыслу ситуации
/// в разных мирах чуть различались. Модель не использует глобальный ГПСЧ,
/// системные часы и глобальные идентификаторы.
/// </para>
/// </remarks>
public sealed class DiaryInterestingnessModel
{
    private readonly DiaryInterestingnessConfig _config;

    /// <summary>Создаёт модель с настройками по умолчанию.</summary>
    public DiaryInterestingnessModel()
        : this(new DiaryInterestingnessConfig())
    {
    }

    /// <summary>Создаёт модель с явными настройками.</summary>
    /// <param name="config">Настройки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public DiaryInterestingnessModel(DiaryInterestingnessConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!double.IsFinite(config.JitterAmplitude) || config.JitterAmplitude < 0.0 || config.JitterAmplitude > 0.25)
        {
            throw new ArgumentOutOfRangeException(
                nameof(config),
                config.JitterAmplitude,
                "Амплитуда шума должна быть 0…0.25.");
        }

        _config = config;
    }

    /// <summary>Настройки модели.</summary>
    public DiaryInterestingnessConfig Config => _config;

    /// <summary>
    /// Оценивает интересность события по истории цепи, летописи и сиду мира.
    /// </summary>
    /// <param name="evt">Событие мира.</param>
    /// <param name="store">Летопись (для редкости, повтора и связей).</param>
    /// <param name="model">Марковская цепь (история типов событий).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public DiaryInterest Score(DiaryEvent evt, DiaryStore store, DiaryMarkovModel model, ulong worldSeed)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(model);

        DiaryEvent normalized = evt.Normalized();
        normalized.Validate();
        DiaryEventProfile profile = DiaryTemplateLibrary.Profile(normalized.Kind);
        IReadOnlyList<DiaryEntry> entries = store.CaptureEntries();
        ulong fingerprint = normalized.Fingerprint(worldSeed);

        DiaryEntry? repeat = store.FindByFingerprint(fingerprint);
        bool isRepeat = repeat != null
            && Math.Abs(normalized.GameSecond - repeat.GameSecond) <= _config.RepeatWindowSeconds;
        if (isRepeat)
        {
            return new DiaryInterest(0.0, 0.0, 0.0, 0.0, 0.0, model.SurpriseBits(normalized.Kind), true, model.Count == 0);
        }

        double transitionNovelty = model.Novelty01(normalized.Kind);
        int seenOfKind = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].EventKind == normalized.Kind)
            {
                seenOfKind++;
            }
        }

        double storeRarity = 1.0 / (1.0 + seenOfKind);
        double novelty = Math.Clamp((0.7 * transitionNovelty) + (0.3 * storeRarity), 0.0, 1.0);

        double probability = model.TransitionProbability(normalized.Kind);
        double mostLikely = Math.Max(model.MostLikelyProbability(), 1e-9);
        double contrast = Math.Clamp((mostLikely - probability) / mostLikely, 0.0, 1.0);

        double danger = Math.Clamp(normalized.DangerLevel / 5.0, 0.0, 1.0);
        double outcome = normalized.Outcome == DiaryEventOutcome.Neutral ? 0.0 : 1.0;
        double emotional = Math.Clamp(
            (0.45 * profile.Weight01)
            + (0.25 * danger)
            + (0.20 * (normalized.ImportanceScore / 100.0))
            + (0.10 * outcome),
            0.0,
            1.0);

        double link = LinkScore(normalized, entries);
        double weightSum = _config.NoveltyWeight + _config.ContrastWeight + _config.EmotionalWeight + _config.LinkWeight;
        double score = weightSum <= 0.0
            ? 0.0
            : ((novelty * _config.NoveltyWeight)
                + (contrast * _config.ContrastWeight)
                + (emotional * _config.EmotionalWeight)
                + (link * _config.LinkWeight)) / weightSum;

        if (_config.JitterAmplitude > 0.0)
        {
            double ratio = DiarySeeds.Ratio(DiarySeeds.For(
                DiarySeeds.Root(worldSeed),
                DiarySeedPurpose.InterestJitter,
                fingerprint,
                normalized.GameSecond,
                0));
            score += (ratio - 0.5) * 2.0 * _config.JitterAmplitude;
        }

        return new DiaryInterest(
            Math.Clamp(score, 0.0, 1.0),
            novelty,
            contrast,
            emotional,
            link,
            model.SurpriseBits(normalized.Kind),
            false,
            model.Count == 0);
    }

    /// <summary>
    /// Решает, достойно ли событие записи при заданной болтливости.
    /// </summary>
    /// <param name="interest">Оценка интересности.</param>
    /// <param name="verbosity">Болтливость дневника.</param>
    /// <param name="evt">Событие мира.</param>
    /// <remarks>Крупное (Major/Historic) и очень опасное (≥4) событие проходит независимо от оценки.</remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="interest"/> или
/// <paramref name="evt"/> равны <see langword="null"/>.</exception>
    public bool IsInteresting(DiaryInterest interest, DiaryVerbosity verbosity, DiaryEvent evt)
    {
        ArgumentNullException.ThrowIfNull(interest);
        ArgumentNullException.ThrowIfNull(evt);

        if (interest.IsRepeat)
        {
            return false;
        }

        // Первая запись дневника всегда интересна: летопись должна с чего-то начаться.
        if (interest.ModelEmpty)
        {
            return true;
        }

        if (evt.ImportanceHint >= DiaryImportance.Major || evt.DangerLevel >= 4)
        {
            return true;
        }

        return interest.Score01 >= _config.Threshold(verbosity);
    }

    private double LinkScore(DiaryEvent evt, IReadOnlyList<DiaryEntry> entries)
    {
        if (entries.Count == 0 || _config.LinkWindowEntries <= 0)
        {
            return 0.0;
        }

        int start = Math.Max(0, entries.Count - _config.LinkWindowEntries);
        int participantLinks = 0;
        int systemLinks = 0;
        int tagLinks = 0;
        for (int i = start; i < entries.Count; i++)
        {
            DiaryEntry entry = entries[i];
            for (int p = 0; p < evt.Participants.Count; p++)
            {
                if (entry.HasParticipant(evt.Participants[p]))
                {
                    participantLinks++;
                    break;
                }
            }

            if (entry.Place.HasSystem && entry.Place.IsSameSystem(evt.Place))
            {
                systemLinks++;
            }

            for (int t = 0; t < evt.Tags.Count; t++)
            {
                if (entry.HasTag(evt.Tags[t]))
                {
                    tagLinks++;
                    break;
                }
            }
        }

        double participants = Math.Min(1.0, participantLinks / 2.0);
        double system = Math.Min(1.0, systemLinks / 3.0);
        double tags = Math.Min(1.0, tagLinks / 2.0);
        return Math.Clamp((0.5 * participants) + (0.3 * system) + (0.2 * tags), 0.0, 1.0);
    }
}