using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Событие мира, которое дневник может превратить в запись: тип, время, место, участники,
/// источник, опасность, исход и подсказка важности.
/// </summary>
/// <remarks>
/// <para>
/// Событие — чистая неизменяемая запись, которую формируют другие системы (A-Life, СМИ,
/// достижения, питомцы, контракты, кооператив). Дневник не требует конкретного класса мира:
/// достаточно заполнить поля и вызвать <see cref="DiaryState.RecordEvent"/>.
/// </para>
/// <para>
/// <see cref="SourceKey"/> — строковый ключ источника («contract:12», «npc:meeting:44»).
/// Вместе с <see cref="SourceEventId"/> он даёт стабильный <see cref="Fingerprint"/> для
/// дедупа. Если ключа нет, отпечаток учитывает часовой интервал, поэтому повторные сигналы
/// одного и того же события в течение часа не создают вторую запись.
/// </para>
/// </remarks>
public sealed record DiaryEvent
{
    /// <summary>Максимальная длина темы события, символы.</summary>
    public const int MaxSubjectLength = 160;

    /// <summary>Максимальная длина названия предмета, символы.</summary>
    public const int MaxItemNameLength = 64;

    /// <summary>Максимальное число тегов события.</summary>
    public const int MaxEventTags = 8;

    /// <summary>Длина окна дедупа по умолчанию без ключа источника, секунды (1 час).</summary>
    public const long DefaultTimeBucketSeconds = 3_600L;

    /// <summary>Тип события.</summary>
    public required DiaryEventKind Kind { get; init; }

    /// <summary>Игровая секунда события.</summary>
    public required long GameSecond { get; init; }

    /// <summary>Место события.</summary>
    public required DiaryPlace Place { get; init; }

    /// <summary>Тема события: краткая фраза для шаблонов («стыковка с грузовозом»).</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>Участники события (имена NPC, питомцев, кораблей).</summary>
    public IReadOnlyList<string> Participants { get; init; } = Array.Empty<string>();

    /// <summary>Теги события для фильтров.</summary>
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    /// <summary>Источник события.</summary>
    public DiaryEventSource Source { get; init; } = DiaryEventSource.World;

    /// <summary>Строковый ключ источника (пустая строка — нет).</summary>
    public string SourceKey { get; init; } = string.Empty;

    /// <summary>Идентификатор события мира (0 — нет).</summary>
    public ulong SourceEventId { get; init; }

    /// <summary>Опасность 0…5.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Итог события.</summary>
    public DiaryEventOutcome Outcome { get; init; } = DiaryEventOutcome.Neutral;

    /// <summary>Подсказка важности от источника события.</summary>
    public DiaryImportance ImportanceHint { get; init; } = DiaryImportance.Minor;

    /// <summary>Уточнённая оценка важности 0…100.</summary>
    public int ImportanceScore { get; init; }

    /// <summary>Число события (кредиты, дистанция, счёт) или 0.</summary>
    public long NumberA { get; init; }

    /// <summary>Второе число события или 0.</summary>
    public long NumberB { get; init; }

    /// <summary>Название предмета, артефакта или корабля (пустая строка — нет).</summary>
    public string ItemName { get; init; } = string.Empty;

    /// <summary>Сид события (0 — вычислить из мирового сида и ключа).</summary>
    public ulong Seed { get; init; }

    /// <summary>Создаёт событие с профилями важности и оценки по типу.</summary>
    /// <param name="kind">Тип события.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место события (может быть <see langword="null"/> — вселенная).</param>
    /// <param name="subject">Тема события (необязательно).</param>
    /// <param name="source">Источник события.</param>
    /// <param name="dangerLevel">Опасность 0…5.</param>
    /// <param name="outcome">Итог события.</param>
    /// <param name="importance">Важность или <see langword="null"/> — профиль типа.</param>
    /// <param name="importanceScore">Оценка важности или −1 — из важности.</param>
    /// <param name="participants">Участники (необязательно).</param>
    /// <param name="tags">Теги (необязательно).</param>
    /// <param name="sourceKey">Ключ источника (необязательно).</param>
    /// <param name="sourceEventId">Идентификатор события мира (0 — нет).</param>
    /// <param name="numberA">Число события или 0.</param>
    /// <param name="numberB">Второе число события или 0.</param>
    /// <param name="itemName">Название предмета (необязательно).</param>
    /// <param name="seed">Сид события (0 — вычислить).</param>
    public static DiaryEvent Create(
        DiaryEventKind kind,
        long gameSecond,
        DiaryPlace? place = null,
        string? subject = null,
        DiaryEventSource source = DiaryEventSource.World,
        int dangerLevel = 0,
        DiaryEventOutcome outcome = DiaryEventOutcome.Neutral,
        DiaryImportance? importance = null,
        int importanceScore = -1,
        IEnumerable<string>? participants = null,
        IEnumerable<string>? tags = null,
        string? sourceKey = null,
        ulong sourceEventId = 0UL,
        long numberA = 0L,
        long numberB = 0L,
        string? itemName = null,
        ulong seed = 0UL)
    {
        DiaryImportance resolved = importance ?? DiaryTemplateLibrary.Profile(kind).Importance;
        int score = importanceScore >= 0
            ? importanceScore
            : DiaryEntry.ImportanceToScore(resolved);
        return new DiaryEvent
        {
            Kind = kind,
            GameSecond = gameSecond,
            Place = place ?? DiaryPlace.Empty,
            Subject = subject ?? string.Empty,
            Participants = DiaryEntry.NormalizeList(participants, DiaryEntry.MaxParticipants, DiaryEntry.MaxParticipantLength),
            Tags = DiaryEntry.NormalizeList(tags, MaxEventTags, DiaryEntry.MaxTagLength),
            Source = source,
            SourceKey = sourceKey ?? string.Empty,
            SourceEventId = sourceEventId,
            DangerLevel = dangerLevel,
            Outcome = outcome,
            ImportanceHint = resolved,
            ImportanceScore = score,
            NumberA = numberA,
            NumberB = numberB,
            ItemName = itemName ?? string.Empty,
            Seed = seed,
        };
    }

    /// <summary>Возвращает нормализованную копию события (тексты очищены, списки ограничены).</summary>
    public DiaryEvent Normalized() => this with
    {
        Subject = DiarySafety.Sanitize(Subject, MaxSubjectLength),
        ItemName = DiarySafety.Sanitize(ItemName, MaxItemNameLength),
        Participants = DiaryEntry.NormalizeList(Participants, DiaryEntry.MaxParticipants, DiaryEntry.MaxParticipantLength),
        Tags = DiaryEntry.NormalizeList(Tags, MaxEventTags, DiaryEntry.MaxTagLength),
        SourceKey = DiarySafety.Sanitize(SourceKey, 96),
        GameSecond = Math.Max(0L, GameSecond),
        DangerLevel = Math.Clamp(DangerLevel, 0, 5),
        ImportanceScore = Math.Clamp(ImportanceScore, 0, 100),
        Place = Place ?? DiaryPlace.Empty,
    };

    /// <summary>Проверяет инварианты события.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если перечисления или числа вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если строки или списки превышают лимиты.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(typeof(DiaryEventKind), Kind))
        {
            throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Неизвестный тип события.");
        }

        if (!Enum.IsDefined(typeof(DiaryEventSource), Source))
        {
            throw new ArgumentOutOfRangeException(nameof(Source), Source, "Неизвестный источник события.");
        }

        if (!Enum.IsDefined(typeof(DiaryEventOutcome), Outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(Outcome), Outcome, "Неизвестный итог события.");
        }

        if (!Enum.IsDefined(typeof(DiaryImportance), ImportanceHint))
        {
            throw new ArgumentOutOfRangeException(nameof(ImportanceHint), ImportanceHint, "Неизвестная важность события.");
        }

        if (Place == null)
        {
            throw new ArgumentNullException(nameof(Place), "Место события не может быть null.");
        }

        if (GameSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(GameSecond), GameSecond, "Игровая секунда не может быть отрицательной.");
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }

        if (ImportanceScore is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(ImportanceScore), ImportanceScore, "Оценка важности должна быть 0..100.");
        }

        if (Subject != null && Subject.Length > MaxSubjectLength)
        {
            throw new ArgumentException("Тема события слишком длинная.", nameof(Subject));
        }

        if (ItemName != null && ItemName.Length > MaxItemNameLength)
        {
            throw new ArgumentException("Название предмета слишком длинное.", nameof(ItemName));
        }

        if (Participants == null || Participants.Count > DiaryEntry.MaxParticipants)
        {
            throw new ArgumentException("Слишком много участников события.", nameof(Participants));
        }

        if (Tags == null || Tags.Count > MaxEventTags)
        {
            throw new ArgumentException("Слишком много тегов события.", nameof(Tags));
        }
    }

    /// <summary>
    /// Вычисляет стабильный отпечаток события для дедупа.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <remarks>
    /// Отпечаток не зависит от порядка вызовов и системного времени. Ключ источника и
    /// идентификатор события дают стабильность; при их отсутствии учитывается часовой интервал,
    /// чтобы один и тот же сигнал не создавал запись каждый тик.
    /// </remarks>
    public ulong Fingerprint(ulong worldSeed)
    {
        ulong key = SourceKey.Length > 0
            ? SeedHelper.FromString(SourceKey)
            : SeedHelper.FromString(DiaryText.EventKindLabel(Kind) + "|" + Subject);
        ulong entity = DiarySeeds.Mix(key ^ DiarySeeds.Mix((ulong)(uint)Kind + 0x9E3779B97F4A7C15UL));
        entity = DiarySeeds.Mix(entity ^ DiarySeeds.Mix(SourceEventId + 0x9E3779B97F4A7C15UL));
        entity = DiarySeeds.Mix(entity ^ DiarySeeds.Mix(Place.Signature + 0x9E3779B97F4A7C15UL));
        for (int i = 0; i < Participants.Count; i++)
        {
            entity = DiarySeeds.Mix(entity ^ SeedHelper.FromString(Participants[i]));
        }

        bool stable = SourceKey.Length > 0 || SourceEventId != 0UL;
        long epoch = stable ? 0L : GameSecond / DefaultTimeBucketSeconds;
        return DiarySeeds.For(
            DiarySeeds.Root(worldSeed),
            DiarySeedPurpose.EventFingerprint,
            entity,
            epoch,
            0);
    }

    /// <summary>
    /// Возвращает сид события: сохранённый или вычисленный из мирового сида, ключа и времени.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public ulong ResolveSeed(ulong worldSeed)
        => Seed != 0UL
            ? Seed
            : DiarySeeds.For(
                DiarySeeds.Root(worldSeed),
                DiarySeedPurpose.EntrySeed,
                Fingerprint(worldSeed),
                GameSecond,
                0);
}