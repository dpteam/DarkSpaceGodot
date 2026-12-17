using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Сохраняемая запись уровня понимания теории.</summary>
public sealed class TheoryUnderstandingSaveEntry
{
    /// <summary>Идентификатор теории.</summary>
    public string? TheoryId { get; set; }

    /// <summary>Уровень понимания; при чтении прижимается к диапазону каталога.</summary>
    public int Level { get; set; }
}

/// <summary>Сохраняемая запись прохождения лаборатории.</summary>
public sealed class TheoryLabSaveEntry
{
    /// <summary>Идентификатор активности.</summary>
    public string? LabId { get; set; }

    /// <summary>Лучшая оценка; при чтении прижимается к 0..5.</summary>
    public int BestGrade { get; set; }

    /// <summary>Число попыток; отрицательное значение прижимается к нулю.</summary>
    public int Attempts { get; set; }

    /// <summary>Лучшее качество прохождения 0..1.</summary>
    public double BestPerformance { get; set; }

    /// <summary>Успешна ли последняя попытка.</summary>
    public bool LastSuccess { get; set; }
}

/// <summary>Сохраняемая активная сессия мини-игры.</summary>
public sealed class TheoryLabSessionSaveEntry
{
    /// <summary>Идентификатор активности.</summary>
    public string? LabId { get; set; }

    /// <summary>Текущая фаза; при чтении прижимается к диапазону активности.</summary>
    public int PhaseIndex { get; set; }

    /// <summary>Текущее качество прохождения 0..1.</summary>
    public double Performance { get; set; }

    /// <summary>Номер попытки; отрицательное значение прижимается к нулю.</summary>
    public int AttemptIndex { get; set; }

    /// <summary>Прошедшее игровое время; отрицательное значение прижимается к нулю.</summary>
    public double ElapsedGameSeconds { get; set; }

    /// <summary>Игровое время старта сессии; отрицательное значение прижимается к нулю.</summary>
    public double StartedGameSeconds { get; set; }
}

/// <summary>
/// JSON-сохранение модуля «Струнная физика» Phase 0 (схема 1).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase, инвариантная культура обеспечивается System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </para>
/// <para>
/// При чтении выполняется валидация: версия схемы, известные идентификаторы теорий, узлов и
/// лабораторий, отсутствие дублей и <see langword="null"/>-записей, конечные числа,
/// согласованность пререквизитов разблокированных узлов. Уровни понимания, оценки и фазы
/// прижимаются к допустимым диапазонам. Повреждённые данные дают <see cref="InvalidDataException"/>.
/// </para>
/// </remarks>
public sealed class PhysicsTheorySaveState
{
    /// <summary>Текущая версия схемы модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы структуры сохранения.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Уровни понимания теорий (обязательный список в JSON).</summary>
    public List<TheoryUnderstandingSaveEntry>? Understanding { get; set; }

    /// <summary>Разблокированные узлы древа (обязательный список в JSON).</summary>
    public List<string>? UnlockedNodes { get; set; }

    /// <summary>Записи прохождения лабораторий (обязательный список в JSON).</summary>
    public List<TheoryLabSaveEntry>? Labs { get; set; }

    /// <summary>Активная сессия мини-игры или <see langword="null"/>.</summary>
    public TheoryLabSessionSaveEntry? ActiveLab { get; set; }

    /// <summary>Создаёт DTO сохранения из состояния модуля.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <returns>Готовое к сериализации сохранение.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static PhysicsTheorySaveState FromState(PhysicsTheoryState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var save = new PhysicsTheorySaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Understanding = new List<TheoryUnderstandingSaveEntry>(),
            UnlockedNodes = new List<string>(),
            Labs = new List<TheoryLabSaveEntry>(),
        };

        foreach (TheoryUnderstandingEntry entry in state.Progress.Understanding)
        {
            save.Understanding.Add(new TheoryUnderstandingSaveEntry
            {
                TheoryId = entry.TheoryId,
                Level = entry.Level,
            });
        }

        foreach (string nodeId in state.Progress.UnlockedNodes)
        {
            save.UnlockedNodes.Add(nodeId);
        }

        foreach (TheoryLabRecord record in state.Labs)
        {
            save.Labs.Add(new TheoryLabSaveEntry
            {
                LabId = record.LabId,
                BestGrade = record.BestGrade,
                Attempts = record.Attempts,
                BestPerformance = record.BestPerformance,
                LastSuccess = record.LastSuccess,
            });
        }

        if (state.ActiveLab is { } active)
        {
            save.ActiveLab = new TheoryLabSessionSaveEntry
            {
                LabId = active.LabId,
                PhaseIndex = active.PhaseIndex,
                Performance = active.Performance,
                AttemptIndex = active.AttemptIndex,
                ElapsedGameSeconds = active.ElapsedGameSeconds,
                StartedGameSeconds = active.StartedGameSeconds,
            };
        }

        return save;
    }

    /// <summary>Восстанавливает состояние модуля с клампом числовых полей.</summary>
    /// <returns>Новое состояние модуля.</returns>
    /// <exception cref="InvalidDataException">Если сохранение повреждено или не прошло валидацию.</exception>
    public PhysicsTheoryState ToState()
    {
        Validate();
        var progress = new TheoryProgress();
        foreach (TheoryUnderstandingSaveEntry entry in Understanding!)
        {
            progress.RestoreUnderstanding(entry.TheoryId!, entry.Level);
        }

        foreach (string nodeId in UnlockedNodes!)
        {
            progress.RestoreNode(nodeId);
        }

        var labs = new List<TheoryLabRecord>(Labs!.Count);
        foreach (TheoryLabSaveEntry entry in Labs)
        {
            labs.Add(new TheoryLabRecord(
                entry.LabId!,
                Math.Clamp(entry.BestGrade, 0, TheoryLabScoring.MaximumGrade),
                Math.Max(0, entry.Attempts),
                TheoryLabScoring.ClampPerformance(entry.BestPerformance),
                entry.LastSuccess));
        }

        TheoryLabSession? active = null;
        if (ActiveLab is { } session)
        {
            TheoryLabActivity activity = TheoryLabCatalog.Get(session.LabId!);
            int lastPhase = Math.Max(0, activity.PhaseCount - 1);
            active = new TheoryLabSession(
                activity.Id,
                Math.Clamp(session.PhaseIndex, 0, lastPhase),
                TheoryLabScoring.ClampPerformance(session.Performance),
                Math.Max(0, session.AttemptIndex),
                TheoryCost.Sanitize(session.ElapsedGameSeconds),
                TheoryCost.Sanitize(session.StartedGameSeconds));
        }

        return PhysicsTheoryState.Restore(progress, labs, active);
    }

    /// <summary>Сериализует сохранение в JSON camelCase.</summary>
    /// <param name="state">Сохранение модуля.</param>
    /// <returns>Детерминированная JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(PhysicsTheorySaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это сохранение в JSON camelCase.</summary>
    /// <returns>Детерминированная JSON-строка.</returns>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON сохранения; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(PhysicsTheorySaveState)"/>.</param>
    /// <returns>Проверенное сохранение.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не прошёл валидацию.</exception>
    public static PhysicsTheorySaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение научного модуля.");
        }

        PhysicsTheorySaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<PhysicsTheorySaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение научного модуля повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение научного модуля имеет неподдерживаемый формат.", ex);
        }

        if (state == null)
        {
            throw new InvalidDataException("Сохранение научного модуля не содержит состояния.");
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON сохранения без исключения.</summary>
    /// <param name="json">JSON сохранения.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и валиден.</returns>
    public static bool TryFromJson(string? json, out PhysicsTheorySaveState? state)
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
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Валидирует сохранение и бросает <see cref="InvalidDataException"/> при ошибке.</summary>
    /// <exception cref="InvalidDataException">Если сохранение повреждено.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы научного модуля: {SchemaVersion}.");
        }

        if (Understanding == null)
        {
            throw new InvalidDataException("Сохранение не содержит списка уровней понимания.");
        }

        if (UnlockedNodes == null)
        {
            throw new InvalidDataException("Сохранение не содержит списка разблокированных узлов.");
        }

        if (Labs == null)
        {
            throw new InvalidDataException("Сохранение не содержит списка лабораторий.");
        }

        var seenTheories = new HashSet<string>(StringComparer.Ordinal);
        foreach (TheoryUnderstandingSaveEntry? entry in Understanding)
        {
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись уровня понимания.");
            }

            string theoryId = RequireIdentifier(entry.TheoryId, "теории");
            if (!TheoryCatalog.TryGet(theoryId, out _))
            {
                throw new InvalidDataException($"Неизвестная теория в сохранении: {theoryId}.");
            }

            if (!seenTheories.Add(theoryId))
            {
                throw new InvalidDataException($"Дублирующаяся теория в сохранении: {theoryId}.");
            }
        }

        var seenNodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? nodeId in UnlockedNodes)
        {
            string id = RequireIdentifier(nodeId, "узла");
            if (!TheoryTree.TryGet(id, out TheoryTechNode? node) || node is null)
            {
                throw new InvalidDataException($"Неизвестный узел в сохранении: {id}.");
            }

            if (!seenNodes.Add(id))
            {
                throw new InvalidDataException($"Дублирующийся узел в сохранении: {id}.");
            }
        }

        foreach (string nodeId in seenNodes)
        {
            TheoryTechNode node = TheoryTree.Get(nodeId);
            foreach (string prerequisite in node.Prerequisites)
            {
                if (!seenNodes.Contains(prerequisite))
                {
                    throw new InvalidDataException(
                        $"Узел {nodeId} разблокирован без пререквизита {prerequisite}.");
                }
            }
        }

        var seenLabs = new HashSet<string>(StringComparer.Ordinal);
        foreach (TheoryLabSaveEntry? entry in Labs)
        {
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись лаборатории.");
            }

            string labId = RequireIdentifier(entry.LabId, "лаборатории");
            if (!TheoryLabCatalog.TryGet(labId, out _))
            {
                throw new InvalidDataException($"Неизвестная лаборатория в сохранении: {labId}.");
            }

            if (!seenLabs.Add(labId))
            {
                throw new InvalidDataException($"Дублирующаяся лаборатория в сохранении: {labId}.");
            }

            if (!double.IsFinite(entry.BestPerformance))
            {
                throw new InvalidDataException($"Неконечное качество лаборатории {labId}.");
            }
        }

        if (ActiveLab is { } active)
        {
            string labId = RequireIdentifier(active.LabId, "активной лаборатории");
            if (!TheoryLabCatalog.TryGet(labId, out _))
            {
                throw new InvalidDataException($"Неизвестная активная лаборатория: {labId}.");
            }

            if (!double.IsFinite(active.Performance)
                || !double.IsFinite(active.ElapsedGameSeconds)
                || !double.IsFinite(active.StartedGameSeconds))
            {
                throw new InvalidDataException("Неконечные числа в активной лаборатории.");
            }
        }
    }

    private static string RequireIdentifier(string? value, string kind)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Пустой идентификатор {kind} в сохранении.");
        }

        return value;
    }
}