using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Law;

/// <summary>
/// Сохраняемое состояние модуля права и розыска Phase 0 (DTO для будущего сейва/сети).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой; схема версионируется отдельно от
/// <c>SimulationSnapshot</c> и <c>SaveGame</c>. При загрузке <see cref="Normalize"/> чинит
/// null-коллекции, клампит таймеры/счётчики, отбрасывает невалидные доказательства и
/// восстанавливает сортировку «старые первыми».
/// </remarks>
public sealed class WantedSaveState
{
    /// <summary>Текущая версия схемы сохранения розыска.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей доказательств при загрузке.</summary>
    public const int MaxSavedEvidence = 64;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога права.</summary>
    public int ContentVersion { get; set; } = LawSeeds.ContentVersion;

    /// <summary>Версия правил розыска.</summary>
    public int RulesetVersion { get; set; } = LawSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Текущая юрисдикция.</summary>
    public LawJurisdictionKind Jurisdiction { get; set; } = LawJurisdictionKind.Frontier;

    /// <summary>Состояние заключения.</summary>
    public PrisonStatus PrisonStatus { get; set; } = PrisonStatus.Free;

    /// <summary>Секунда окончания срока заключения.</summary>
    public long DetainedUntilSecond { get; set; }

    /// <summary>Секунда окончания активного поиска.</summary>
    public long SearchWindowUntilSecond { get; set; }

    /// <summary>Секунда последнего правонарушения.</summary>
    public long LastCrimeSecond { get; set; }

    /// <summary>Секунда начала «тишины».</summary>
    public long QuietSinceSecond { get; set; }

    /// <summary>Секунда следующего сканирования.</summary>
    public long NextScanSecond { get; set; }

    /// <summary>Кулдаун взятки.</summary>
    public long BribeCooldownUntilSecond { get; set; }

    /// <summary>Кулдаун смены транспондера.</summary>
    public long TransponderCooldownUntilSecond { get; set; }

    /// <summary>Секунда окончания «слепой зоны» после смены транспондера.</summary>
    public long TransponderGraceUntilSecond { get; set; }

    /// <summary>Кулдаун амнистии.</summary>
    public long AmnestyCooldownUntilSecond { get; set; }

    /// <summary>Секунда последнего успешного сброса.</summary>
    public long LastResetSecond { get; set; }

    /// <summary>Текущий транспондер.</summary>
    public ulong TransponderId { get; set; }

    /// <summary>Счётчик последовательности для производных идентификаторов.</summary>
    public long Sequence { get; set; }

    /// <summary>Число отбытых сроков.</summary>
    public int PrisonRecords { get; set; }

    /// <summary>Всего записанных инцидентов.</summary>
    public int Incidents { get; set; }

    /// <summary>Подавленных инцидентов.</summary>
    public int Suppressed { get; set; }

    /// <summary>Смягчённых инцидентов.</summary>
    public int Mitigated { get; set; }

    /// <summary>Число попыток сброса с броском.</summary>
    public int ResetAttempts { get; set; }

    /// <summary>Задолженность по штрафам.</summary>
    public int FineDueCredits { get; set; }

    /// <summary>Скрыт ли игрок.</summary>
    public bool Hidden { get; set; }

    /// <summary>Активные доказательства (от старых к новым).</summary>
    public List<WantedEvidence> Evidence { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние модуля розыска.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(WantedSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON состояния розыска.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static WantedSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение розыска.");
        }

        try
        {
            WantedSaveState? state = JsonSerializer.Deserialize<WantedSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение розыска не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы розыска: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение розыска повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение розыска имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и нормализовать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и версия схемы совместима.</returns>
    public static bool TryFromJson(string? json, out WantedSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>Создаёт глубокую нормализованную копию состояния.</summary>
    public WantedSaveState Clone()
    {
        var copy = new WantedSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            CurrentSecond = CurrentSecond,
            Jurisdiction = Jurisdiction,
            PrisonStatus = PrisonStatus,
            DetainedUntilSecond = DetainedUntilSecond,
            SearchWindowUntilSecond = SearchWindowUntilSecond,
            LastCrimeSecond = LastCrimeSecond,
            QuietSinceSecond = QuietSinceSecond,
            NextScanSecond = NextScanSecond,
            BribeCooldownUntilSecond = BribeCooldownUntilSecond,
            TransponderCooldownUntilSecond = TransponderCooldownUntilSecond,
            TransponderGraceUntilSecond = TransponderGraceUntilSecond,
            AmnestyCooldownUntilSecond = AmnestyCooldownUntilSecond,
            LastResetSecond = LastResetSecond,
            TransponderId = TransponderId,
            Sequence = Sequence,
            PrisonRecords = PrisonRecords,
            Incidents = Incidents,
            Suppressed = Suppressed,
            Mitigated = Mitigated,
            ResetAttempts = ResetAttempts,
            FineDueCredits = FineDueCredits,
            Hidden = Hidden,
        };

        if (Evidence is not null)
        {
            for (int i = 0; i < Evidence.Count; i++)
            {
                WantedEvidence? evidence = Evidence[i];
                if (evidence is not null)
                {
                    copy.Evidence.Add(evidence.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>
    /// Нормализует состояние: чинит перечисления, клампит таймеры и счётчики, нормализует
    /// доказательства, сортирует их, отбрасывает дубликаты идентификаторов и лишние записи.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ContentVersion = ContentVersion < 1 ? 1 : ContentVersion;
        RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion;
        CurrentSecond = Math.Max(0L, CurrentSecond);
        if (!Enum.IsDefined(Jurisdiction))
        {
            Jurisdiction = LawJurisdictionKind.Frontier;
        }

        if (!Enum.IsDefined(PrisonStatus))
        {
            PrisonStatus = PrisonStatus.Free;
        }

        long maxMoment = CurrentSecond > long.MaxValue - WantedConfig.MaxTimerSeconds
            ? long.MaxValue
            : CurrentSecond + WantedConfig.MaxTimerSeconds;
        DetainedUntilSecond = ClampSeconds(DetainedUntilSecond, maxMoment);
        SearchWindowUntilSecond = ClampSeconds(SearchWindowUntilSecond, maxMoment);
        LastCrimeSecond = ClampSeconds(LastCrimeSecond, maxMoment);
        QuietSinceSecond = ClampSeconds(QuietSinceSecond, maxMoment);
        NextScanSecond = ClampSeconds(NextScanSecond, maxMoment);
        BribeCooldownUntilSecond = ClampSeconds(BribeCooldownUntilSecond, maxMoment);
        TransponderCooldownUntilSecond = ClampSeconds(TransponderCooldownUntilSecond, maxMoment);
        TransponderGraceUntilSecond = ClampSeconds(TransponderGraceUntilSecond, maxMoment);
        AmnestyCooldownUntilSecond = ClampSeconds(AmnestyCooldownUntilSecond, maxMoment);
        LastResetSecond = ClampSeconds(LastResetSecond, maxMoment);
        Sequence = Math.Max(0L, Sequence);
        PrisonRecords = Math.Clamp(PrisonRecords, 0, 1000);
        Incidents = Math.Clamp(Incidents, 0, int.MaxValue);
        Suppressed = Math.Clamp(Suppressed, 0, int.MaxValue);
        Mitigated = Math.Clamp(Mitigated, 0, int.MaxValue);
        ResetAttempts = Math.Clamp(ResetAttempts, 0, int.MaxValue);
        FineDueCredits = Math.Clamp(FineDueCredits, 0, 2000000);
        if (PrisonStatus == PrisonStatus.Free)
        {
            DetainedUntilSecond = 0L;
        }

        if (TransponderId == 0UL)
        {
            TransponderId = 1UL;
        }

        Evidence ??= new List<WantedEvidence>();
        var accepted = new List<WantedEvidence>(Evidence.Count);
        var ids = new HashSet<ulong>();
        for (int i = 0; i < Evidence.Count; i++)
        {
            WantedEvidence? evidence = Evidence[i];
            if (evidence is null)
            {
                continue;
            }

            evidence.Normalize();
            if (evidence.EvidenceId == 0UL
                || evidence.RemainingMilli <= 0
                || evidence.ExpiresSecond <= evidence.CreatedSecond)
            {
                continue;
            }

            if (!ids.Add(evidence.EvidenceId))
            {
                continue;
            }

            accepted.Add(evidence);
        }

        accepted.Sort(static (left, right) =>
        {
            int bySecond = left.CreatedSecond.CompareTo(right.CreatedSecond);
            return bySecond != 0 ? bySecond : left.EvidenceId.CompareTo(right.EvidenceId);
        });

        if (accepted.Count > MaxSavedEvidence)
        {
            accepted.RemoveRange(0, accepted.Count - MaxSavedEvidence);
        }

        Evidence = accepted;
        if (Evidence.Count == 0 && PrisonStatus != PrisonStatus.Detained)
        {
            FineDueCredits = 0;
        }
    }

    private static long ClampSeconds(long value, long max)
    {
        if (value < 0L)
        {
            return 0L;
        }

        return value > max ? max : value;
    }
}
