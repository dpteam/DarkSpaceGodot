using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Attractors;

/// <summary>Рекорд/статистика одного Аттрактора (DTO для JSON).</summary>
public sealed class AttractorRecordData
{
    /// <summary>Знаковый индекс −1…−256.</summary>
    public int SignedIndex { get; set; }

    /// <summary>Лучшее время завершённого хардкорного захода, с (0 — нет).</summary>
    public double BestTimeSeconds { get; set; }

    /// <summary>Лучшее время захода без смертей, с (0 — нет).</summary>
    public double BestNoDeathSeconds { get; set; }

    /// <summary>Самая глубокая достигнутая глубина (знаковый индекс, 0 — нет).</summary>
    public int BestDepth { get; set; }

    /// <summary>Число попыток.</summary>
    public int Attempts { get; set; }

    /// <summary>Суммарно смертей.</summary>
    public int DeathsTotal { get; set; }

    /// <summary>Собрано кредитов лута.</summary>
    public long LootCredits { get; set; }

    /// <summary>Время последнего захода, с.</summary>
    public double LastElapsedSeconds { get; set; }

    /// <summary>Смертей в последнем заходе.</summary>
    public int LastDeaths { get; set; }

    /// <summary>Режим последнего захода.</summary>
    public AttractorMode LastMode { get; set; }

    /// <summary>Возвращает нормализованную копию записи.</summary>
    public AttractorRecordData Clamped()
    {
        int signed = Math.Clamp(SignedIndex, -AttractorIndex.Count, -1);
        double noDeath = SanitizeTime(BestNoDeathSeconds);
        double best = SanitizeTime(BestTimeSeconds);
        if (noDeath > 0.0)
        {
            if (best <= 0.0)
            {
                best = noDeath;
            }
            else if (noDeath > best)
            {
                noDeath = best;
            }
        }

        return new AttractorRecordData
        {
            SignedIndex = signed,
            BestTimeSeconds = best,
            BestNoDeathSeconds = noDeath,
            BestDepth = Math.Clamp(BestDepth, -AttractorIndex.Count, 0),
            Attempts = Math.Clamp(Attempts, 0, 1_000_000),
            DeathsTotal = Math.Clamp(DeathsTotal, 0, 10_000_000),
            LootCredits = Math.Clamp(LootCredits, 0L, 1_000_000_000_000L),
            LastElapsedSeconds = SanitizeTime(LastElapsedSeconds),
            LastDeaths = Math.Clamp(LastDeaths, 0, 9999),
            LastMode = LastMode == AttractorMode.Creative ? AttractorMode.Creative : AttractorMode.Hardcore,
        };
    }

    /// <summary>Есть ли рекорд без смертей.</summary>
    public bool HasNoDeathRecord => BestNoDeathSeconds > 0.0;

    private static double SanitizeTime(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 86_400.0) : 0.0;
}

/// <summary>Отчёт нормализации состояния Аттракторов.</summary>
/// <param name="DroppedVisited">Отброшено некорректных/переполненных посещений.</param>
/// <param name="DroppedAnomalies">Отброшено неизвестных/переполненных аномалий.</param>
/// <param name="DroppedRecords">Отброшено некорректных/переполненных рекордов.</param>
/// <param name="DuplicatesRemoved">Удалено дубликатов.</param>
/// <param name="SchemaClamped">Прижата ли версия схемы.</param>
/// <param name="CountersClamped">Прижимались ли счётчики/значения.</param>
/// <param name="ModeSanitized">Исправлен ли режим.</param>
/// <param name="SeedMismatch">Не совпадал ли мировой сид.</param>
public readonly record struct AttractorStateReport(
    int DroppedVisited,
    int DroppedAnomalies,
    int DroppedRecords,
    int DuplicatesRemoved,
    bool SchemaClamped,
    bool CountersClamped,
    bool ModeSanitized,
    bool SeedMismatch);

/// <summary>Итог принятия захода в состояние Аттракторов.</summary>
/// <param name="Outcome">Решение правил контура.</param>
/// <param name="Record">Обновлённая запись или <see langword="null"/>.</param>
/// <param name="NewBestTime">Новый лучший результат по времени.</param>
/// <param name="NewBestNoDeath">Новый рекорд без смертей.</param>
/// <param name="NewlyUnlockedAchievements">Новые необязательные ачивки.</param>
public readonly record struct AttractorRunSubmitResult(
    AttractorRunOutcome Outcome,
    AttractorRecordData? Record,
    bool NewBestTime,
    bool NewBestNoDeath,
    IReadOnlyList<string> NewlyUnlockedAchievements);

/// <summary>
/// Сохраняемое состояние Аттракторов: посещения, открытые аномалии, рекорды спидраннера,
/// прогресс Архитектора, режим и необязательные ачивки. JSON схема 1, camelCase, инвариантная
/// культура; битые/чужие данные безопасно нормализуются.
/// </summary>
public sealed class AttractorSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум посещённых Аттракторов.</summary>
    public const int MaxVisited = AttractorIndex.Count;

    /// <summary>Максимум записей рекордов.</summary>
    public const int MaxRecords = 512;

    /// <summary>Максимум открытых типов аномалий.</summary>
    public const int MaxAnomalies = 64;

    /// <summary>Максимум сохранённых id ачивок.</summary>
    public const int MaxUnlockedAchievements = 64;

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Активный режим Аттракторов.</summary>
    public AttractorMode Mode { get; set; } = AttractorMode.Hardcore;

    /// <summary>Уровень развития Архитектора 0…10.</summary>
    public int ArchitectLevel { get; set; }

    /// <summary>Есть ли лицензия/ранг Архитектора.</summary>
    public bool HasArchitectLicense { get; set; }

    /// <summary>Исследовательские очки Архитектора.</summary>
    public long ResearchPoints { get; set; }

    /// <summary>Очищено Аттракторов в хардкоре.</summary>
    public int ClearedAttractors { get; set; }

    /// <summary>Самая глубокая достигнутая глубина (0…−256).</summary>
    public int DeepestDepth { get; set; }

    /// <summary>Посещённые Аттракторы (знаковые индексы −1…−256).</summary>
    public List<int> VisitedIndices { get; set; } = new();

    /// <summary>Открытые типы аномалий (строковые id).</summary>
    public List<string> DiscoveredAnomalyIds { get; set; } = new();

    /// <summary>Рекорды по Аттракорам.</summary>
    public List<AttractorRecordData> Records { get; set; } = new();

    /// <summary>Всего собрано кредитов лута в хардкоре.</summary>
    public long TotalLootCredits { get; set; }

    /// <summary>Счётчик шагов креативного хаоса (детерминированный, без времени).</summary>
    public int CreativeStep { get; set; }

    /// <summary>Разблокированные необязательные ачивки Аттракторов.</summary>
    public List<string> UnlockedAchievementIds { get; set; } = new();

    /// <summary>Возвращает прогресс Архитектора из состояния.</summary>
    public ArchitectProgress GetArchitectProgress()
        => new()
        {
            DevelopmentLevel = Math.Clamp(ArchitectLevel, 0, ArchitectProgress.MaxLevel),
            HasArchitectLicense = HasArchitectLicense,
            ResearchPoints = Math.Max(0L, ResearchPoints),
            ClearedAttractors = Math.Clamp(ClearedAttractors, 0, AttractorIndex.Count),
            DeepestDepth = Math.Clamp(DeepestDepth, -AttractorIndex.Count, 0),
        };

    /// <summary>Записывает прогресс Архитектора в состояние.</summary>
    /// <param name="progress">Прогресс.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public void SetArchitectProgress(ArchitectProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArchitectProgress normalized = progress.Clamped();
        ArchitectLevel = normalized.DevelopmentLevel;
        HasArchitectLicense = normalized.HasArchitectLicense;
        ResearchPoints = normalized.ResearchPoints;
        ClearedAttractors = normalized.ClearedAttractors;
        DeepestDepth = normalized.DeepestDepth;
    }

    /// <summary>Включает/выключает креативный режим (безопасно для сейва).</summary>
    /// <param name="creative">Включить креатив.</param>
    public void SetCreativeMode(bool creative)
    {
        Mode = creative ? AttractorMode.Creative : AttractorMode.Hardcore;
    }

    /// <summary>Отмечает посещение Аттрактора.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns><see langword="true"/>, если индекс корректен.</returns>
    public bool RecordVisit(int signedIndex)
    {
        if (!AttractorIndex.TryFromSigned(signedIndex, out _))
        {
            return false;
        }

        VisitedIndices ??= new List<int>();
        if (VisitedIndices.Count >= MaxVisited && !VisitedIndices.Contains(signedIndex))
        {
            return false;
        }

        if (!VisitedIndices.Contains(signedIndex))
        {
            VisitedIndices.Add(signedIndex);
            VisitedIndices.Sort((a, b) => b.CompareTo(a));
        }

        if (signedIndex < DeepestDepth)
        {
            DeepestDepth = signedIndex;
        }

        return true;
    }

    /// <summary>Отмечает открытие типа аномалии.</summary>
    /// <param name="kind">Тип аномалии.</param>
    /// <returns><see langword="true"/>, если id добавлен впервые.</returns>
    public bool RecordDiscoveredAnomaly(AttractorAnomalyKind kind)
    {
        AttractorAnomalyDefinition definition = AttractorAnomalyCatalog.Get(kind);
        DiscoveredAnomalyIds ??= new List<string>();
        if (DiscoveredAnomalyIds.Contains(definition.Id) || DiscoveredAnomalyIds.Count >= MaxAnomalies)
        {
            return false;
        }

        DiscoveredAnomalyIds.Add(definition.Id);
        return true;
    }

    /// <summary>
    /// Принимает итог захода: хардкорные завершённые заходы обновляют рекорды, лут, глубину и
    /// необязательные ачивки; креативные заходы ничего не портят и не дают рекордов.
    /// </summary>
    /// <param name="result">Итог захода.</param>
    /// <returns>Результат принятия.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="result"/> равен <see langword="null"/>.</exception>
    public AttractorRunSubmitResult SubmitRun(AttractorRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        AttractorRunResult run = result.Clamped();
        AttractorRunOutcome outcome = AttractorSpeedrunRules.Evaluate(run);
        if (!outcome.Accepted || !outcome.CountsForRecords)
        {
            return new AttractorRunSubmitResult(outcome, null, false, false, Array.Empty<string>());
        }

        Records ??= new List<AttractorRecordData>();
        AttractorRecordData? record = null;
        for (int i = 0; i < Records.Count; i++)
        {
            if (Records[i] is not null && Records[i].SignedIndex == run.SignedIndex)
            {
                record = Records[i];
                break;
            }
        }

        if (record is null)
        {
            if (Records.Count >= MaxRecords)
            {
                return new AttractorRunSubmitResult(
                    new AttractorRunOutcome(false, false, false, "ЛИМИТ: журнал рекордов Аттракторов переполнен"),
                    null,
                    false,
                    false,
                    Array.Empty<string>());
            }

            record = new AttractorRecordData { SignedIndex = run.SignedIndex };
            Records.Add(record);
            Records.Sort((a, b) => a.SignedIndex.CompareTo(b.SignedIndex));
        }

        bool newBestTime = record.BestTimeSeconds <= 0.0 || run.ElapsedSeconds < record.BestTimeSeconds;
        if (newBestTime)
        {
            record.BestTimeSeconds = run.ElapsedSeconds;
        }

        // Был ли у Аттрактора рекорд без смертей до этого захода. Счётчик «очищено Аттракторов»
        // считает именно Аттракторы (по одному на запись), а не заходы: раньше он рос на каждом
        // принятом заходе, включая заходы со смертями и повторные, и упирался в предел 256.
        bool wasCleared = record.BestNoDeathSeconds > 0.0;
        bool newBestNoDeath = false;
        if (run.IsNoDeath && (record.BestNoDeathSeconds <= 0.0 || run.ElapsedSeconds < record.BestNoDeathSeconds))
        {
            record.BestNoDeathSeconds = run.ElapsedSeconds;
            newBestNoDeath = true;
        }

        record.Attempts = Math.Clamp(record.Attempts + 1, 0, 1_000_000);
        record.DeathsTotal = Math.Clamp(record.DeathsTotal + run.Deaths, 0, 10_000_000);
        record.LootCredits = Math.Clamp(record.LootCredits + run.LootCredits, 0L, 1_000_000_000_000L);
        record.LastElapsedSeconds = run.ElapsedSeconds;
        record.LastDeaths = run.Deaths;
        record.LastMode = run.Mode;
        if (run.DepthReached < 0 && (record.BestDepth == 0 || run.DepthReached < record.BestDepth))
        {
            record.BestDepth = run.DepthReached;
        }

        RecordVisit(run.SignedIndex);
        if (run.DepthReached < 0)
        {
            RecordVisit(run.DepthReached);
        }

        if (run.DepthReached < DeepestDepth || run.SignedIndex < DeepestDepth)
        {
            DeepestDepth = Math.Min(DeepestDepth == 0 ? 0 : DeepestDepth, Math.Min(run.SignedIndex, run.DepthReached < 0 ? run.DepthReached : run.SignedIndex));
        }

        if (record.BestNoDeathSeconds > 0.0 && !wasCleared)
        {
            // Очистка засчитывается только когда Аттрактор впервые закрыт без смертей.
            ClearedAttractors = Math.Clamp(ClearedAttractors + 1, 0, AttractorIndex.Count);
        }

        TotalLootCredits = Math.Clamp(TotalLootCredits + run.LootCredits, 0L, 1_000_000_000_000L);
        IReadOnlyList<string> unlocked = RefreshAchievements();
        return new AttractorRunSubmitResult(outcome, record, newBestTime, newBestNoDeath, unlocked);
    }

    /// <summary>Пересчитывает необязательные ачивки Аттракторов и возвращает новые id.</summary>
    public IReadOnlyList<string> RefreshAchievements()
    {
        UnlockedAchievementIds ??= new List<string>();
        IReadOnlyList<AttractorAchievementState> states = AttractorAchievementCatalog.Evaluate(this);
        var newly = new List<string>();
        for (int i = 0; i < states.Count; i++)
        {
            AttractorAchievementState state = states[i];
            if (!state.Unlocked || UnlockedAchievementIds.Contains(state.Id) || UnlockedAchievementIds.Count >= MaxUnlockedAchievements)
            {
                continue;
            }

            UnlockedAchievementIds.Add(state.Id);
            newly.Add(state.Id);
        }

        return newly;
    }

    /// <summary>Сериализует нормализованную копию в детерминированный JSON.</summary>
    public string ToJson()
    {
        AttractorSaveState normalized = Normalize(WorldSeed, out _);
        return JsonConvert.SerializeObject(normalized, AttractorJson.Settings);
    }

    /// <summary>Десериализует состояние из JSON (без нормализации содержимого).</summary>
    /// <param name="json">JSON состояния.</param>
    /// <returns>Состояние как записано.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, битый, null или схема новее поддерживаемой.</exception>
    public static AttractorSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние Аттракторов.");
        }

        AttractorSaveState? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<AttractorSaveState>(json, AttractorJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние Аттракторов повреждено.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Состояние Аттракторов не содержит объекта.");
        }

        if (parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                "Версия схемы Аттракторов " + parsed.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " новее поддерживаемой " + CurrentSchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
        }

        return parsed;
    }

    /// <summary>Пытается безопасно разобрать JSON состояния Аттракторов.</summary>
    /// <param name="json">JSON.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON корректен.</returns>
    public static bool TryFromJson(string? json, out AttractorSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            AttractorSaveState parsed = FromJson(json);
            state = parsed.Normalize(parsed.WorldSeed, out _);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>Возвращает нормализованную копию (привязка к мировому сиду из состояния).</summary>
    public AttractorSaveState Clamped() => Normalize(WorldSeed, out _);

    /// <summary>
    /// Нормализует состояние: версия схемы, режим, лимиты, дубликаты, неизвестные id и
    /// некорректные записи безопасно исправляются/отбрасываются.
    /// </summary>
    /// <param name="worldSeed">Ожидаемый мировой сид.</param>
    /// <param name="report">Отчёт нормализации.</param>
    /// <returns>Безопасная копия состояния.</returns>
    public AttractorSaveState Normalize(ulong worldSeed, out AttractorStateReport report)
    {
        bool schemaClamped = SchemaVersion != CurrentSchemaVersion;
        int schema = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion);
        bool seedMismatch = WorldSeed != worldSeed;
        bool modeSanitized = Mode != AttractorMode.Hardcore && Mode != AttractorMode.Creative;
        AttractorMode mode = modeSanitized ? AttractorMode.Hardcore : Mode;

        bool countersClamped = false;
        int level = Math.Clamp(ArchitectLevel, 0, ArchitectProgress.MaxLevel);
        if (level != ArchitectLevel)
        {
            countersClamped = true;
        }

        long research = ResearchPoints;
        if (research < 0 || research > 1_000_000_000_000L)
        {
            countersClamped = true;
            research = Math.Clamp(research, 0L, 1_000_000_000_000L);
        }

        int cleared = ArchitectLevel >= 0 ? Math.Clamp(ClearedAttractors, 0, AttractorIndex.Count) : 0;
        if (cleared != ClearedAttractors)
        {
            countersClamped = true;
        }

        int deepest = Math.Clamp(DeepestDepth, -AttractorIndex.Count, 0);
        if (deepest != DeepestDepth)
        {
            countersClamped = true;
        }

        long totalLoot = TotalLootCredits;
        if (totalLoot < 0 || totalLoot > 1_000_000_000_000L)
        {
            countersClamped = true;
            totalLoot = Math.Clamp(totalLoot, 0L, 1_000_000_000_000L);
        }

        int creativeStep = Math.Max(0, CreativeStep);
        if (creativeStep != CreativeStep)
        {
            countersClamped = true;
        }

        var visited = new List<int>();
        var seenVisited = new HashSet<int>();
        int droppedVisited = 0;
        int duplicates = 0;
        if (VisitedIndices is not null)
        {
            for (int i = 0; i < VisitedIndices.Count; i++)
            {
                int raw = VisitedIndices[i];
                int signed = raw > 0 ? -raw : raw;
                if (!AttractorIndex.TryFromSigned(signed, out _))
                {
                    droppedVisited++;
                    continue;
                }

                if (!seenVisited.Add(signed))
                {
                    duplicates++;
                    continue;
                }

                if (visited.Count >= MaxVisited)
                {
                    droppedVisited++;
                    continue;
                }

                visited.Add(signed);
            }
        }

        visited.Sort((a, b) => b.CompareTo(a));

        var anomalies = new List<string>();
        var seenAnomalies = new HashSet<string>(StringComparer.Ordinal);
        int droppedAnomalies = 0;
        if (DiscoveredAnomalyIds is not null)
        {
            for (int i = 0; i < DiscoveredAnomalyIds.Count; i++)
            {
                AttractorAnomalyDefinition? definition = AttractorAnomalyCatalog.Find(DiscoveredAnomalyIds[i]);
                if (definition is null)
                {
                    droppedAnomalies++;
                    continue;
                }

                if (!seenAnomalies.Add(definition.Id))
                {
                    duplicates++;
                    continue;
                }

                if (anomalies.Count >= MaxAnomalies)
                {
                    droppedAnomalies++;
                    continue;
                }

                anomalies.Add(definition.Id);
            }
        }

        var records = new List<AttractorRecordData>();
        var seenRecords = new HashSet<int>();
        int droppedRecords = 0;
        if (Records is not null)
        {
            for (int i = 0; i < Records.Count; i++)
            {
                AttractorRecordData? entry = Records[i];
                if (entry is null || entry.SignedIndex > -1 || entry.SignedIndex < -AttractorIndex.Count)
                {
                    droppedRecords++;
                    continue;
                }

                if (!seenRecords.Add(entry.SignedIndex))
                {
                    duplicates++;
                    continue;
                }

                if (records.Count >= MaxRecords)
                {
                    droppedRecords++;
                    continue;
                }

                AttractorRecordData clamped = entry.Clamped();
                if (clamped.BestTimeSeconds != entry.BestTimeSeconds
                    || clamped.BestNoDeathSeconds != entry.BestNoDeathSeconds
                    || clamped.BestDepth != entry.BestDepth
                    || clamped.Attempts != entry.Attempts
                    || clamped.DeathsTotal != entry.DeathsTotal
                    || clamped.LootCredits != entry.LootCredits
                    || clamped.LastElapsedSeconds != entry.LastElapsedSeconds
                    || clamped.LastDeaths != entry.LastDeaths
                    || clamped.LastMode != entry.LastMode)
                {
                    countersClamped = true;
                }

                records.Add(clamped);
            }
        }

        records.Sort((a, b) => a.SignedIndex.CompareTo(b.SignedIndex));

        var achievements = new List<string>();
        var seenAchievements = new HashSet<string>(StringComparer.Ordinal);
        if (UnlockedAchievementIds is not null)
        {
            for (int i = 0; i < UnlockedAchievementIds.Count; i++)
            {
                string? id = UnlockedAchievementIds[i];
                if (string.IsNullOrWhiteSpace(id) || AttractorAchievementCatalog.Find(id) is null)
                {
                    continue;
                }

                if (seenAchievements.Add(id) && achievements.Count < MaxUnlockedAchievements)
                {
                    achievements.Add(id);
                }
            }
        }

        report = new AttractorStateReport(
            droppedVisited,
            droppedAnomalies,
            droppedRecords,
            duplicates,
            schemaClamped,
            countersClamped,
            modeSanitized,
            seedMismatch);

        return new AttractorSaveState
        {
            SchemaVersion = schema,
            WorldSeed = worldSeed,
            Mode = mode,
            ArchitectLevel = level,
            HasArchitectLicense = HasArchitectLicense,
            ResearchPoints = research,
            ClearedAttractors = cleared,
            DeepestDepth = deepest,
            VisitedIndices = visited,
            DiscoveredAnomalyIds = anomalies,
            Records = records,
            TotalLootCredits = totalLoot,
            CreativeStep = creativeStep,
            UnlockedAchievementIds = achievements,
        };
    }
}
