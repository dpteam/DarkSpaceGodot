using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Diary;

/// <summary>Отчёт о загрузке/миграции сохранения дневника.</summary>
/// <param name="Status">Статус загрузки (<see cref="DiaryLoadStatus"/>).</param>
/// <param name="FromSchemaVersion">Версия схемы в исходном JSON (0 — поле отсутствовало).</param>
/// <param name="ToSchemaVersion">Версия схемы после загрузки.</param>
/// <param name="ContentVersion">Версия контента.</param>
/// <param name="RulesetVersion">Версия правил.</param>
/// <param name="Entries">Число записей после загрузки.</param>
/// <param name="FutureSchemaClamped">Схема из будущего была ограничена текущей.</param>
/// <param name="LegacyEntriesUpgraded">Старые записи без полей Phase 1 (цвет/глава/ссылки) были обновлены значениями по умолчанию.</param>
/// <param name="Migrated">Потребовалась ли миграция или ремонт.</param>
/// <param name="Issues">Замечания валидатора (пусто у здорового состояния).</param>
public sealed record DiaryMigrationReport(
    DiaryLoadStatus Status,
    int FromSchemaVersion,
    int ToSchemaVersion,
    int ContentVersion,
    int RulesetVersion,
    int Entries,
    bool FutureSchemaClamped,
    bool LegacyEntriesUpgraded,
    bool Migrated,
    IReadOnlyList<string> Issues)
{
    /// <summary>Краткая строка отчёта для лога/теста.</summary>
    public string Summary
    {
        get
        {
            string migrated = Migrated ? "migrated" : "clean";
            return Status + " v" + FromSchemaVersion.ToString(CultureInfo.InvariantCulture)
                + "->v" + ToSchemaVersion.ToString(CultureInfo.InvariantCulture)
                + " entries=" + Entries.ToString(CultureInfo.InvariantCulture)
                + " " + migrated
                + (Issues.Count > 0 ? " issues=" + Issues.Count.ToString(CultureInfo.InvariantCulture) : string.Empty);
        }
    }
}

/// <summary>
/// Загрузка, валидация и миграция JSON-сохранения дневника (schema 1).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DiarySaveState"/> остаётся единственным местом сериализации и ремонта полей.
/// Этот класс добавляет явный отчёт о миграции: определяет исходную версию схемы (включая
/// старые файлы без <c>schemaVersion</c> и файлы будущих версий), помечает записи, созданные
/// до Phase 1 (без цвета/главы/ссылок), и проверяет загруженный дневник инвариантами
/// <see cref="DiarySaveValidator"/>.
/// </para>
/// <para>
/// Старые записи читаются без потерь: новые поля получают значения по умолчанию
/// (<see cref="DiaryNoteColor.Default"/>, пустые глава и ссылки). Файлы будущих версий
/// ограничиваются текущей схемой и помечаются <see cref="DiaryMigrationReport.FutureSchemaClamped"/>;
/// повреждённый JSON даёт пустой дневник со статусом <see cref="DiaryLoadStatus.Corrupt"/>.
/// </para>
/// </remarks>
public static class DiaryMigration
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = DiarySaveState.CurrentSchemaVersion;

    /// <summary>Загружает дневник из JSON с отчётом о миграции и валидацией.</summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="report">Отчёт о загрузке.</param>
    /// <param name="config">Внешние настройки автозаписи (необязательно).</param>
    /// <returns>Загруженный дневник; никогда не <see langword="null"/>.</returns>
    public static DiaryState Load(
        string? json,
        ulong worldSeed,
        out DiaryMigrationReport report,
        DiaryAutoWriterConfig? config = null)
    {
        bool hadSchemaField = false;
        int rawVersion = CurrentSchemaVersion;
        bool legacyEntries = false;
        bool parsed = false;
        if (!string.IsNullOrWhiteSpace(json))
        {
            hadSchemaField = json.IndexOf("\"schemaVersion\"", StringComparison.Ordinal) >= 0;
            try
            {
                DiarySaveState raw = DiarySaveState.FromJson(json);
                rawVersion = raw.SchemaVersion;
                parsed = true;
                legacyEntries = raw.Entries != null
                    && raw.Entries.Count > 0
                    && json.IndexOf("\"chapter\"", StringComparison.Ordinal) < 0;
            }
            catch (InvalidDataException)
            {
                parsed = false;
            }
        }

        DiaryLoadStatus status = DiaryState.TryLoad(json, worldSeed, out DiaryState state, config);
        IReadOnlyList<string> issues = DiarySaveValidator.Validate(state);
        int fromVersion = parsed ? (hadSchemaField ? rawVersion : 0) : 0;
        bool future = parsed && rawVersion > CurrentSchemaVersion;
        bool migrated = status == DiaryLoadStatus.Repaired
            || future
            || (status == DiaryLoadStatus.Ok && (fromVersion != CurrentSchemaVersion || legacyEntries));
        report = new DiaryMigrationReport(
            status,
            fromVersion,
            CurrentSchemaVersion,
            DiarySeeds.ContentVersion,
            DiarySeeds.RulesetVersion,
            state.Store.Count,
            future,
            legacyEntries,
            migrated,
            issues);
        return state;
    }

    /// <summary>Проверяет JSON без возврата дневника (удобно для валидации файла перед загрузкой).</summary>
    /// <param name="json">JSON.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="status">Статус загрузки.</param>
    /// <returns>Список замечаний (пусто у корректного сохранения).</returns>
    public static IReadOnlyList<string> ValidateJson(string? json, ulong worldSeed, out DiaryLoadStatus status)
    {
        DiaryState.TryLoad(json, worldSeed, out DiaryState state);
        status = DiarySaveState.TryLoad(json, out _);
        IReadOnlyList<string> issues = DiarySaveValidator.Validate(state);
        if (status == DiaryLoadStatus.Corrupt)
        {
            return AppendIssue(issues, "JSON повреждён или пуст.");
        }

        return issues;
    }

    /// <summary>Сохраняет дневник в детерминированный JSON schema 1.</summary>
    /// <param name="state">Дневник.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string Save(DiaryState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.ToJson();
    }

    /// <summary>Строка миграции для лога: версия, количество записей, статус.</summary>
    /// <param name="report">Отчёт.</param>
    public static string Describe(DiaryMigrationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Summary;
    }

    private static IReadOnlyList<string> AppendIssue(IReadOnlyList<string> issues, string issue)
    {
        if (issues.Count == 0)
        {
            return new[] { issue };
        }

        var list = new List<string>(issues.Count + 1);
        list.AddRange(issues);
        list.Add(issue);
        return list.ToArray();
    }
}

/// <summary>Инварианты сохранённого/загруженного дневника.</summary>
public static class DiarySaveValidator
{
    /// <summary>Проверяет инварианты дневника и возвращает список замечаний.</summary>
    /// <param name="state">Дневник.</param>
    /// <returns>Список замечаний (пусто у корректного дневника).</returns>
    public static IReadOnlyList<string> Validate(DiaryState? state)
    {
        if (state == null)
        {
            return new[] { "Дневник отсутствует." };
        }

        var issues = new List<string>();
        if (!Enum.IsDefined(typeof(DiaryTone), state.Tone))
        {
            issues.Add("Неизвестный тон дневника.");
        }

        if (!Enum.IsDefined(typeof(DiaryVerbosity), state.Verbosity))
        {
            issues.Add("Неизвестная болтливость дневника.");
        }

        if (state.Store.Capacity < DiaryStore.MinCapacity || state.Store.Capacity > DiaryStore.MaxCapacity)
        {
            issues.Add("Ёмкость хранилища вне допустимого диапазона.");
        }

        IReadOnlyList<DiaryEntry> entries = state.Store.CaptureEntries();
        if (entries.Count > state.Store.Capacity)
        {
            issues.Add("Число записей превышает ёмкость хранилища.");
        }

        var ids = new HashSet<ulong>();
        ulong maxId = 0UL;
        for (int i = 0; i < entries.Count; i++)
        {
            DiaryEntry entry = entries[i];
            if (entry == null)
            {
                issues.Add("Запись #" + i.ToString(CultureInfo.InvariantCulture) + " отсутствует.");
                continue;
            }

            if (entry.Id == 0UL)
            {
                issues.Add("Запись #" + i.ToString(CultureInfo.InvariantCulture) + " имеет нулевой идентификатор.");
            }
            else if (!ids.Add(entry.Id))
            {
                issues.Add("Дублирующийся идентификатор записи " + entry.Id.ToString(CultureInfo.InvariantCulture) + ".");
            }

            if (entry.Id > maxId)
            {
                maxId = entry.Id;
            }

            try
            {
                entry.Validate();
            }
            catch (ArgumentException ex)
            {
                issues.Add("Запись " + entry.Id.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message);
            }

            if (entry.Kind == DiaryEntryKind.Auto && entry.Fingerprint == 0UL)
            {
                issues.Add("Автозапись " + entry.Id.ToString(CultureInfo.InvariantCulture) + " без отпечатка.");
            }

            if (entry.Kind == DiaryEntryKind.Manual && entry.Fingerprint != 0UL)
            {
                issues.Add("Ручная запись " + entry.Id.ToString(CultureInfo.InvariantCulture) + " с отпечатком события.");
            }
        }

        if (state.Store.NextId <= maxId)
        {
            issues.Add("Следующий идентификатор не больше максимального.");
        }

        if (state.Markov.Count > DiaryMarkovModel.MaxHistory)
        {
            issues.Add("История марковской цепи превышает лимит.");
        }

        return issues.Count == 0 ? Array.Empty<string>() : issues.ToArray();
    }

    /// <summary>Проверяет, что JSON является корректным сохранением schema 1.</summary>
    /// <param name="json">JSON.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="issues">Замечания валидатора.</param>
    /// <returns><see langword="true"/>, если JSON загрузился без ремонта и без замечаний.</returns>
    public static bool IsHealthy(string? json, ulong worldSeed, out IReadOnlyList<string> issues)
    {
        DiaryLoadStatus status = DiarySaveState.TryLoad(json, out _);
        DiaryState.TryLoad(json, worldSeed, out DiaryState state);
        issues = Validate(state);
        return status == DiaryLoadStatus.Ok && issues.Count == 0;
    }
}
