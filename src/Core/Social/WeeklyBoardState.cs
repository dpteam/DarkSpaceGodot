using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Social;

/// <summary>Запись о прошедшем рейсе на локальной доске почёта.</summary>
public sealed class WeeklyRunRecord
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Сид смены.</summary>
    public ulong RunSeed { get; set; }

    /// <summary>Номер смены (0 для первой).</summary>
    public int RunIndex { get; set; }

    /// <summary>Абсолютный номер недели сходки.</summary>
    public int WeekNumber { get; set; }

    /// <summary>Код недели сходки (например, <c>СХ-2026-W51</c>).</summary>
    public string WeekCode { get; set; } = string.Empty;

    /// <summary>Сид сходки, в которую вписан рейс.</summary>
    public ulong GatheringSeed { get; set; }

    /// <summary>Статус закрытой смены.</summary>
    public RunStatus Status { get; set; }

    /// <summary>Заработано контрактами, кр.</summary>
    public double EarnedCredits { get; set; }

    /// <summary>Квота смены, кр.</summary>
    public double QuotaCredits { get; set; }

    /// <summary>Награды за контракты, кр.</summary>
    public double MissionRewardCredits { get; set; }

    /// <summary>Прибыль торговли, кр.</summary>
    public double TradeProfitCredits { get; set; }

    /// <summary>Выполнено контрактов.</summary>
    public int MissionsCompleted { get; set; }

    /// <summary>Провалено контрактов.</summary>
    public int MissionsFailed { get; set; }

    /// <summary>Длительность смены, с.</summary>
    public double ElapsedSeconds { get; set; }

    /// <summary>Звание смены.</summary>
    public string RankTitle { get; set; } = string.Empty;

    /// <summary>Вид полученной печати признания.</summary>
    public RecognitionSealKind SealKind { get; set; }
}

/// <summary>Запись о сыгранной сходке недели и её лучшем результате.</summary>
public sealed class WeeklyGatheringRecord
{
    /// <summary>Абсолютный номер недели сходки.</summary>
    public int WeekNumber { get; set; }

    /// <summary>Код недели сходки.</summary>
    public string WeekCode { get; set; } = string.Empty;

    /// <summary>Сид сходки.</summary>
    public ulong GatheringSeed { get; set; }

    /// <summary>Название сходки.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Тематика сходки.</summary>
    public GatheringTheme Theme { get; set; }

    /// <summary>Сколько рейсов записано в эту сходку.</summary>
    public int RunsCount { get; set; }

    /// <summary>Лучший заработок контрактами, кр.</summary>
    public double BestEarnedCredits { get; set; }

    /// <summary>Лучшая прибыль торговли, кр.</summary>
    public double BestTradeProfitCredits { get; set; }

    /// <summary>Печать лучшего рейса сходки.</summary>
    public RecognitionSealKind BestSealKind { get; set; }
}

/// <summary>
/// Локальная доска почёта и память сходок: сериализуемое состояние с версией схемы.
/// </summary>
/// <remarks>
/// Хранит последние рейсы и сходки, лучшие результаты и печати. Новый рейс вставляется первым;
/// список ограничен <see cref="MaxRuns"/> и <see cref="MaxGatherings"/>. Награды и записи не
/// сгорают: старые недели остаются в памяти, пока не вытеснятся лимитом.
/// </remarks>
public sealed class WeeklyBoardState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум хранимых рейсов.</summary>
    public const int MaxRuns = 40;

    /// <summary>Максимум хранимых сходок.</summary>
    public const int MaxGatherings = 12;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Рейсы от новых к старым.</summary>
    public List<WeeklyRunRecord> Runs { get; set; } = new();

    /// <summary>Сходки от новых к старым.</summary>
    public List<WeeklyGatheringRecord> Gatherings { get; set; } = new();

    /// <summary>Пуста ли доска.</summary>
    [JsonIgnore]
    public bool IsEmpty => Runs.Count == 0 && Gatherings.Count == 0;

    /// <summary>Лучший рейс по заработку контрактами (или <see langword="null"/>).</summary>
    [JsonIgnore]
    public WeeklyRunRecord? BestByEarned => FindBest(run => run.EarnedCredits);

    /// <summary>Лучший рейс по прибыли торговли (или <see langword="null"/>).</summary>
    [JsonIgnore]
    public WeeklyRunRecord? BestByTradeProfit => FindBest(run => run.TradeProfitCredits);

    /// <summary>
    /// Добавляет запись о закрытом рейсе и обновляет сходку.
    /// </summary>
    /// <param name="record">Запись рейса.</param>
    /// <returns><see langword="true"/>, если запись добавлена; <see langword="false"/> для дубля или активной смены.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public bool RecordRun(WeeklyRunRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Status == RunStatus.Active)
        {
            return false;
        }

        for (int i = 0; i < Runs.Count; i++)
        {
            WeeklyRunRecord existing = Runs[i];
            if (existing.WorldSeed == record.WorldSeed
                && existing.RunSeed == record.RunSeed
                && existing.RunIndex == record.RunIndex
                && existing.WeekNumber == record.WeekNumber)
            {
                return false;
            }
        }

        Runs.Insert(0, record);
        while (Runs.Count > MaxRuns)
        {
            Runs.RemoveAt(Runs.Count - 1);
        }

        UpdateGathering(record);
        return true;
    }

    /// <summary>
    /// Добавляет или заменяет запись о сходке (без увеличения счётчика рейсов).
    /// </summary>
    /// <param name="record">Запись сходки.</param>
    /// <returns><see langword="true"/> всегда (запись сохранена).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public bool RecordGathering(WeeklyGatheringRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        int index = FindGatheringIndex(record.WeekNumber, record.GatheringSeed);
        if (index >= 0)
        {
            Gatherings[index] = record;
            return true;
        }

        Gatherings.Insert(0, record);
        TrimGatherings();
        return true;
    }

    /// <summary>Сериализует состояние в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson()
    {
        SchemaVersion = CurrentSchemaVersion;
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>
    /// Разбирает JSON доски почёта; при ошибке или несовместимой версии схемы возвращает пустое состояние.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="state">Разобранное нормализованное состояние или новое пустое при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и прошёл проверку схемы.</returns>
    public static bool TryFromJson(string? json, out WeeklyBoardState state)
    {
        state = new WeeklyBoardState();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            WeeklyBoardState? parsed = JsonSerializer.Deserialize<WeeklyBoardState>(json, JsonOptions);
            if (parsed is null
                || parsed.SchemaVersion < 1
                || parsed.SchemaVersion > CurrentSchemaVersion)
            {
                return false;
            }

            parsed.Normalize();
            state = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Приводит поля к допустимым значениям: чинит null, отрицательные числа и лимиты.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Runs ??= new List<WeeklyRunRecord>();
        Gatherings ??= new List<WeeklyGatheringRecord>();

        for (int i = Runs.Count - 1; i >= 0; i--)
        {
            WeeklyRunRecord? run = Runs[i];
            if (run is null)
            {
                Runs.RemoveAt(i);
                continue;
            }

            run.WeekCode ??= string.Empty;
            run.RankTitle ??= string.Empty;
            run.EarnedCredits = SanitizeNonNegative(run.EarnedCredits);
            run.QuotaCredits = SanitizeNonNegative(run.QuotaCredits);
            run.MissionRewardCredits = SanitizeNonNegative(run.MissionRewardCredits);
            run.TradeProfitCredits = SanitizeNonNegative(run.TradeProfitCredits);
            run.ElapsedSeconds = SanitizeNonNegative(run.ElapsedSeconds);
            run.MissionsCompleted = Math.Max(0, run.MissionsCompleted);
            run.MissionsFailed = Math.Max(0, run.MissionsFailed);
        }

        for (int i = Gatherings.Count - 1; i >= 0; i--)
        {
            WeeklyGatheringRecord? gathering = Gatherings[i];
            if (gathering is null)
            {
                Gatherings.RemoveAt(i);
                continue;
            }

            gathering.WeekCode ??= string.Empty;
            gathering.Title ??= string.Empty;
            gathering.RunsCount = Math.Max(0, gathering.RunsCount);
            gathering.BestEarnedCredits = SanitizeNonNegative(gathering.BestEarnedCredits);
            gathering.BestTradeProfitCredits = SanitizeNonNegative(gathering.BestTradeProfitCredits);
        }

        while (Runs.Count > MaxRuns)
        {
            Runs.RemoveAt(Runs.Count - 1);
        }

        TrimGatherings();
    }

    private static double SanitizeNonNegative(double value)
        => double.IsFinite(value) && value > 0.0 ? value : 0.0;

    private WeeklyRunRecord? FindBest(Func<WeeklyRunRecord, double> selector)
    {
        WeeklyRunRecord? best = null;
        double bestValue = double.NegativeInfinity;
        for (int i = 0; i < Runs.Count; i++)
        {
            WeeklyRunRecord run = Runs[i];
            double value = selector(run);
            if (double.IsFinite(value) && value > bestValue)
            {
                best = run;
                bestValue = value;
            }
        }

        return best;
    }

    private void UpdateGathering(WeeklyRunRecord record)
    {
        WeeklyGathering? gathering = null;
        try
        {
            gathering = WeeklyGatheringGenerator.Generate(record.WeekNumber, record.WorldSeed);
        }
        catch (ArgumentOutOfRangeException)
        {
            // Битый номер недели не должен ронять запись рейса.
        }

        int index = FindGatheringIndex(record.WeekNumber, record.GatheringSeed);
        if (index < 0)
        {
            var created = new WeeklyGatheringRecord
            {
                WeekNumber = record.WeekNumber,
                WeekCode = string.IsNullOrEmpty(record.WeekCode) ? gathering?.Code ?? string.Empty : record.WeekCode,
                GatheringSeed = record.GatheringSeed,
                Title = gathering?.Title ?? string.Empty,
                Theme = gathering?.Theme ?? GatheringTheme.Trade,
                RunsCount = 1,
                BestEarnedCredits = SanitizeNonNegative(record.EarnedCredits),
                BestTradeProfitCredits = SanitizeNonNegative(record.TradeProfitCredits),
                BestSealKind = record.SealKind,
            };
            Gatherings.Insert(0, created);
            TrimGatherings();
            return;
        }

        WeeklyGatheringRecord existing = Gatherings[index];
        existing.RunsCount++;
        existing.BestTradeProfitCredits = Math.Max(
            existing.BestTradeProfitCredits,
            SanitizeNonNegative(record.TradeProfitCredits));
        if (SanitizeNonNegative(record.EarnedCredits) > existing.BestEarnedCredits)
        {
            existing.BestEarnedCredits = SanitizeNonNegative(record.EarnedCredits);
            existing.BestSealKind = record.SealKind;
        }
    }

    private int FindGatheringIndex(int weekNumber, ulong gatheringSeed)
    {
        for (int i = 0; i < Gatherings.Count; i++)
        {
            if (Gatherings[i].WeekNumber == weekNumber && Gatherings[i].GatheringSeed == gatheringSeed)
            {
                return i;
            }
        }

        return -1;
    }

    private void TrimGatherings()
    {
        while (Gatherings.Count > MaxGatherings)
        {
            Gatherings.RemoveAt(Gatherings.Count - 1);
        }
    }
}
