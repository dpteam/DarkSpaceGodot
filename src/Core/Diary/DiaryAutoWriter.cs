using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>Настройки автозаписи: включение, болтливость, лимиты, кулдауны и дедуп.</summary>
public sealed class DiaryAutoWriterConfig
{
    /// <summary>Включена ли автозапись.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Болтливость дневника (меняется настройкой в панели дневника).</summary>
    public DiaryVerbosity Verbosity { get; set; } = DiaryVerbosity.Normal;

    /// <summary>Максимум автозаписей за скользящий час.</summary>
    public int MaxEntriesPerHour { get; init; } = 6;

    /// <summary>Окно дедупа по отпечатку события, секунды.</summary>
    public long DedupWindowSeconds { get; init; } = 21_600L;

    /// <summary>Сколько отпечатков помнить вне хранилища (после ротации).</summary>
    public int MaxRememberedFingerprints { get; init; } = 128;

    /// <summary>Переопределения кулдаунов по типам событий, секунды.</summary>
    public IReadOnlyDictionary<DiaryEventKind, long>? CooldownOverrides { get; init; }

    /// <summary>Возвращает кулдаун типа события (переопределение или значение по умолчанию).</summary>
    /// <param name="kind">Тип события.</param>
    public long CooldownSeconds(DiaryEventKind kind)
    {
        if (CooldownOverrides != null && CooldownOverrides.TryGetValue(kind, out long custom))
        {
            return Math.Max(0L, custom);
        }

        return DefaultCooldownSeconds(kind);
    }

    /// <summary>Кулдаун по умолчанию: редкое и драматичное пишется без задержки.</summary>
    /// <param name="kind">Тип события.</param>
    public static long DefaultCooldownSeconds(DiaryEventKind kind) => kind switch
    {
        DiaryEventKind.AllyDeath => 0L,
        DiaryEventKind.PetDeath => 0L,
        DiaryEventKind.CrewDeath => 0L,
        DiaryEventKind.Artifact => 0L,
        DiaryEventKind.Rescue => 0L,
        DiaryEventKind.WarDeclared => 0L,
        DiaryEventKind.PeaceSigned => 0L,
        DiaryEventKind.Alliance => 0L,
        DiaryEventKind.Betrayal => 0L,
        DiaryEventKind.SecretSystem => 0L,
        DiaryEventKind.ShipLoss => 0L,
        DiaryEventKind.CoopEvent => 300L,
        DiaryEventKind.Achievement => 600L,
        DiaryEventKind.Danger => 600L,
        DiaryEventKind.FunnyIncident => 900L,
        DiaryEventKind.RareFind => 900L,
        DiaryEventKind.Discovery => 1_200L,
        DiaryEventKind.Meeting => 3_600L,
        DiaryEventKind.ContractSigned => 1_800L,
        DiaryEventKind.ContractFailed => 3_600L,
        DiaryEventKind.PersonalRecord => 1_800L,
        DiaryEventKind.Anomaly => 1_800L,
        DiaryEventKind.Trade => 1_800L,
        DiaryEventKind.ShipPurchase => 7_200L,
        _ => 1_800L,
    };
}

/// <summary>Итог попытки автозаписи с разбором оценки интересности.</summary>
/// <param name="Status">Итог.</param>
/// <param name="Entry">Созданная запись или <see langword="null"/>.</param>
/// <param name="Interest">Оценка интересности или <see langword="null"/>, если событие отсечено раньше.</param>
/// <param name="Fingerprint">Отпечаток события.</param>
public sealed record DiaryWriteResult(
    DiaryWriteStatus Status,
    DiaryEntry? Entry,
    DiaryInterest? Interest,
    ulong Fingerprint)
{
    /// <summary>Была ли создана запись.</summary>
    public bool Written => Status == DiaryWriteStatus.Written;
}

/// <summary>Сохранённый кулдаун типа события.</summary>
/// <param name="Kind">Тип события.</param>
/// <param name="LastSecond">Игровая секунда последней записи.</param>
public readonly record struct DiaryCooldown(DiaryEventKind Kind, long LastSecond);

/// <summary>Сохранённый недавний отпечаток события.</summary>
/// <param name="Fingerprint">Отпечаток.</param>
/// <param name="Second">Игровая секунда.</param>
public readonly record struct DiaryRecentFingerprint(ulong Fingerprint, long Second);

/// <summary>
/// Превращает события мира в автозаписи с антиспамом, дедупом и кулдаунами.
/// </summary>
/// <remarks>
/// <para>
/// Порядок проверок: включённость → корректность → дедуп по отпечатку → кулдаун типа →
/// лимит записей в час → оценка интересности → рассказчик → запись. Событие наблюдается
/// марковской цепью и тогда, когда запись не создаётся (кроме дубля): мир продолжается,
/// и цепь должна это помнить. Крупные и очень опасные события обходят порог интересности,
/// но не дедуп и не лимиты.
/// </para>
/// <para>
/// Все решения детерминированы: время берётся из события, варианты текста — из сида,
/// порядок проверок фиксирован. Кулдауны и недавние отпечатки сохраняются вместе с дневником.
/// </para>
/// </remarks>
public sealed class DiaryAutoWriter
{
    /// <summary>Окно лимита записей, секунды (скользящий час).</summary>
    public const long RateWindowSeconds = 3_600L;

    private readonly List<long> _writeSeconds = new(16);
    private readonly List<DiaryRecentFingerprint> _recent = new(16);
    private readonly long[] _lastWriteSecond;

    /// <summary>Создаёт писатель с настройками.</summary>
    /// <param name="config">Настройки (по умолчанию обычная болтливость).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public DiaryAutoWriter(DiaryAutoWriterConfig? config = null)
    {
        Config = config ?? new DiaryAutoWriterConfig();
        if (Config.MaxEntriesPerHour < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(config),
                Config.MaxEntriesPerHour,
                "Лимит записей не может быть отрицательным.");
        }

        if (Config.DedupWindowSeconds < 0L)
        {
            throw new ArgumentOutOfRangeException(
                nameof(config),
                Config.DedupWindowSeconds,
                "Окно дедупа не может быть отрицательным.");
        }

        if (Config.MaxRememberedFingerprints < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(config),
                Config.MaxRememberedFingerprints,
                "Число отпечатков не может быть отрицательным.");
        }

        _lastWriteSecond = new long[Enum.GetValues<DiaryEventKind>().Length];
        Array.Fill(_lastWriteSecond, -1L);
    }

    /// <summary>Настройки автозаписи.</summary>
    public DiaryAutoWriterConfig Config { get; }

    /// <summary>Сколько автозаписей создано этим писателем за сессию.</summary>
    public long WrittenTotal { get; private set; }

    /// <summary>Сколько событий отсечено за сессию (любая причина, кроме записи).</summary>
    public long SuppressedTotal { get; private set; }

    /// <summary>Сбрасывает состояние кулдаунов, отпечатков и лимитов.</summary>
    public void Reset()
    {
        Array.Fill(_lastWriteSecond, -1L);
        _recent.Clear();
        _writeSeconds.Clear();
        WrittenTotal = 0L;
        SuppressedTotal = 0L;
    }

    /// <summary>Возвращает сохранённые кулдауны (только инициализированные типы).</summary>
    public IReadOnlyList<DiaryCooldown> CaptureCooldowns()
    {
        var result = new List<DiaryCooldown>(_lastWriteSecond.Length);
        for (int i = 0; i < _lastWriteSecond.Length; i++)
        {
            if (_lastWriteSecond[i] >= 0L && Enum.IsDefined(typeof(DiaryEventKind), i))
            {
                result.Add(new DiaryCooldown((DiaryEventKind)i, _lastWriteSecond[i]));
            }
        }

        return result.ToArray();
    }

    /// <summary>Возвращает недавние отпечатки событий.</summary>
    public IReadOnlyList<DiaryRecentFingerprint> CaptureRecentFingerprints() => _recent.ToArray();

    /// <summary>Восстанавливает кулдауны из сохранения.</summary>
    /// <param name="cooldowns">Кулдауны (может быть <see langword="null"/>).</param>
    public void RestoreCooldowns(IEnumerable<DiaryCooldown>? cooldowns)
    {
        Array.Fill(_lastWriteSecond, -1L);
        if (cooldowns == null)
        {
            return;
        }

        foreach (DiaryCooldown cooldown in cooldowns)
        {
            int index = (int)cooldown.Kind;
            if (index < 0 || index >= _lastWriteSecond.Length || !Enum.IsDefined(typeof(DiaryEventKind), cooldown.Kind))
            {
                continue;
            }

            long second = Math.Max(0L, cooldown.LastSecond);
            if (second > _lastWriteSecond[index])
            {
                _lastWriteSecond[index] = second;
            }
        }
    }

    /// <summary>Восстанавливает недавние отпечатки событий.</summary>
    /// <param name="fingerprints">Отпечатки (может быть <see langword="null"/>).</param>
    public void RestoreRecentFingerprints(IEnumerable<DiaryRecentFingerprint>? fingerprints)
    {
        _recent.Clear();
        if (fingerprints == null)
        {
            return;
        }

        foreach (DiaryRecentFingerprint fingerprint in fingerprints)
        {
            if (fingerprint.Fingerprint == 0UL || _recent.Count >= Config.MaxRememberedFingerprints)
            {
                continue;
            }

            _recent.Add(new DiaryRecentFingerprint(fingerprint.Fingerprint, Math.Max(0L, fingerprint.Second)));
        }
    }

    /// <summary>Восстанавливает секунды записей для скользящего лимита.</summary>
    /// <param name="writeSeconds">Игровые секунды автозаписей (может быть <see langword="null"/>).</param>
    public void RestoreWriteSeconds(IEnumerable<long>? writeSeconds)
    {
        _writeSeconds.Clear();
        if (writeSeconds == null)
        {
            return;
        }

        foreach (long second in writeSeconds)
        {
            if (_writeSeconds.Count >= 64)
            {
                break;
            }

            _writeSeconds.Add(Math.Max(0L, second));
        }
    }

    /// <summary>Возвращает секунды автозаписей для сохранения лимита.</summary>
    public IReadOnlyList<long> CaptureWriteSeconds() => _writeSeconds.ToArray();

    /// <summary>
    /// Пытается превратить событие мира в автозапись.
    /// </summary>
    /// <param name="evt">Событие мира.</param>
    /// <param name="store">Хранилище записей.</param>
    /// <param name="model">Марковская цепь истории событий.</param>
    /// <param name="interest">Модель интересности.</param>
    /// <param name="narrator">Рассказчик.</param>
    /// <param name="tone">Тон дневника.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public DiaryWriteResult TryWrite(
        DiaryEvent evt,
        DiaryStore store,
        DiaryMarkovModel model,
        DiaryInterestingnessModel interest,
        DiaryNarrator narrator,
        DiaryTone tone,
        ulong worldSeed)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(interest);
        ArgumentNullException.ThrowIfNull(narrator);

        DiaryEvent normalized;
        try
        {
            normalized = evt.Normalized();
            normalized.Validate();
        }
        catch (ArgumentException)
        {
            SuppressedTotal++;
            return new DiaryWriteResult(DiaryWriteStatus.Invalid, null, null, 0UL);
        }

        ulong fingerprint = normalized.Fingerprint(worldSeed);
        if (!Config.Enabled)
        {
            SuppressedTotal++;
            return new DiaryWriteResult(DiaryWriteStatus.Disabled, null, null, fingerprint);
        }

        long now = normalized.GameSecond;
        if (IsDuplicate(store, fingerprint, now))
        {
            SuppressedTotal++;
            return new DiaryWriteResult(DiaryWriteStatus.Duplicate, null, null, fingerprint);
        }

        int kindIndex = (int)normalized.Kind;
        long last = _lastWriteSecond[kindIndex];
        if (last >= 0L && now - last < Config.CooldownSeconds(normalized.Kind))
        {
            model.Observe(normalized.Kind);
            SuppressedTotal++;
            return new DiaryWriteResult(DiaryWriteStatus.Cooldown, null, null, fingerprint);
        }

        if (Config.MaxEntriesPerHour > 0 && CountWritesInWindow(now) >= Config.MaxEntriesPerHour)
        {
            model.Observe(normalized.Kind);
            SuppressedTotal++;
            return new DiaryWriteResult(DiaryWriteStatus.RateLimited, null, null, fingerprint);
        }

        DiaryInterest score = interest.Score(normalized, store, model, worldSeed);
        model.Observe(normalized.Kind);
        if (!interest.IsInteresting(score, Config.Verbosity, normalized))
        {
            SuppressedTotal++;
            return new DiaryWriteResult(DiaryWriteStatus.NotInteresting, null, score, fingerprint);
        }

        DiaryNarration narration = narrator.Narrate(normalized, tone, worldSeed);
        int importanceScore = normalized.ImportanceScore;
        if (score.Score01 >= 0.60)
        {
            importanceScore = Math.Max(importanceScore, 55);
        }

        DiaryImportance importance = normalized.ImportanceHint >= DiaryImportance.Major
            ? normalized.ImportanceHint
            : DiaryEntry.ScoreToImportance(Math.Max(importanceScore, DiaryEntry.ImportanceToScore(normalized.ImportanceHint)));

        var entry = new DiaryEntry
        {
            Id = store.ReserveId(),
            Kind = DiaryEntryKind.Auto,
            Title = narration.Title,
            Text = narration.Text,
            Tags = narration.Tags,
            IsPinned = false,
            Importance = importance,
            ImportanceScore = Math.Max(importanceScore, DiaryEntry.ImportanceToScore(importance)),
            Tone = tone,
            Mood = narration.Mood,
            GameSecond = now,
            Place = normalized.Place,
            Participants = normalized.Participants,
            Source = normalized.Source,
            SourceEventId = normalized.SourceEventId,
            EventKind = normalized.Kind,
            SourceNote = normalized.SourceKey,
            ScreenshotRef = string.Empty,
            RecordingRef = string.Empty,
            Interest01 = score.Score01,
            Fingerprint = fingerprint,
            Seed = narration.Seed,
        };

        DiaryEntry stored = store.Add(entry);
        _lastWriteSecond[kindIndex] = now;
        _writeSeconds.Add(now);
        RememberFingerprint(fingerprint, now);
        WrittenTotal++;
        return new DiaryWriteResult(DiaryWriteStatus.Written, stored, score, fingerprint);
    }

    private bool IsDuplicate(DiaryStore store, ulong fingerprint, long now)
    {
        if (fingerprint == 0UL)
        {
            return false;
        }

        DiaryEntry? existing = store.FindByFingerprint(fingerprint);
        if (existing != null && Math.Abs(now - existing.GameSecond) <= Config.DedupWindowSeconds)
        {
            return true;
        }

        for (int i = _recent.Count - 1; i >= 0; i--)
        {
            DiaryRecentFingerprint recent = _recent[i];
            if (recent.Fingerprint == fingerprint && Math.Abs(now - recent.Second) <= Config.DedupWindowSeconds)
            {
                return true;
            }
        }

        return false;
    }

    private int CountWritesInWindow(long now)
    {
        // Список короткий (≤64), поэтому чистим и считаем одним проходом без LINQ.
        int kept = 0;
        for (int i = 0; i < _writeSeconds.Count; i++)
        {
            if (now - _writeSeconds[i] < RateWindowSeconds)
            {
                _writeSeconds[kept++] = _writeSeconds[i];
            }
        }

        if (kept < _writeSeconds.Count)
        {
            _writeSeconds.RemoveRange(kept, _writeSeconds.Count - kept);
        }

        return _writeSeconds.Count;
    }

    private void RememberFingerprint(ulong fingerprint, long second)
    {
        if (Config.MaxRememberedFingerprints <= 0)
        {
            return;
        }

        _recent.Add(new DiaryRecentFingerprint(fingerprint, second));
        while (_recent.Count > Config.MaxRememberedFingerprints)
        {
            _recent.RemoveAt(0);
        }
    }
}