using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Labs;

/// <summary>Сводка результатов по одному виду лаборатории.</summary>
public sealed class LabBestScore
{
    /// <summary>Вид лаборатории.</summary>
    public LabKind Kind { get; set; }

    /// <summary>Лучший счёт (0..1000).</summary>
    public int BestScore { get; set; }

    /// <summary>Всего завершённых сессий этого вида.</summary>
    public int Sessions { get; set; }

    /// <summary>Успешных сессий.</summary>
    public int Successes { get; set; }

    /// <summary>Частичных результатов.</summary>
    public int Partials { get; set; }

    /// <summary>Провалов.</summary>
    public int Fails { get; set; }

    /// <summary>Возвращает копию сводки.</summary>
    public LabBestScore Clone() => new()
    {
        Kind = Kind,
        BestScore = BestScore,
        Sessions = Sessions,
        Successes = Successes,
        Partials = Partials,
        Fails = Fails,
    };

    /// <summary>Нормализует поля сводки с клампом в допустимые диапазоны.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = LabKind.ParticleAccelerator;
        }

        BestScore = Math.Clamp(BestScore, 0, LabConstants.MaxScore);
        Sessions = Math.Clamp(Sessions, 0, LabConstants.MaxCounter);
        Successes = Math.Clamp(Successes, 0, LabConstants.MaxCounter);
        Partials = Math.Clamp(Partials, 0, LabConstants.MaxCounter);
        Fails = Math.Clamp(Fails, 0, LabConstants.MaxCounter);
    }
}

/// <summary>Снимок активной (незавершённой) сессии для сохранения: конфигурация, кадр и журнал команд.</summary>
public sealed class LabActiveSession
{
    /// <summary>Конфигурация сессии.</summary>
    public LabSessionConfig Config { get; set; } = new();

    /// <summary>Кадр, на котором сохранена сессия.</summary>
    public int Frame { get; set; }

    /// <summary>Журнал команд сессии.</summary>
    public List<LabTimedAction> Actions { get; set; } = new();

    /// <summary>Возвращает копию снимка.</summary>
    public LabActiveSession Clone()
    {
        var copy = new LabActiveSession
        {
            Config = (Config ?? new LabSessionConfig()).Clone(),
            Frame = Frame,
        };
        if (Actions is not null)
        {
            for (int i = 0; i < Actions.Count; i++)
            {
                if (Actions[i] is not null)
                {
                    copy.Actions.Add(Actions[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует снимок: конфигурацию, кадр и журнал команд (клампы, фильтрация, стабильная сортировка).</summary>
    public void Normalize()
    {
        if (Config is null)
        {
            Config = new LabSessionConfig();
        }

        Config.Normalize();
        Frame = Math.Clamp(Frame, 0, Config.MaxFrames);
        Actions = LabSessionFactory.NormalizeActions(Actions, Frame);
    }
}

/// <summary>
/// Сохраняемое состояние научных лабораторий (JSON schema 1): лучшие результаты, история,
/// открытия, разблокировки, очки исследований и снимок активной сессии (для детерминированного
/// восстановления повторным проигрыванием команд).
/// </summary>
/// <remarks>
/// Схема версионируется отдельно от <c>SaveGame</c>/<c>SimulationSnapshot</c> и не меняет golden-снимки.
/// <see cref="FromJson"/> отвергает пустой/повреждённый JSON и чужую версию схемы через
/// <see cref="InvalidDataException"/>; <see cref="TryFromJson"/> не бросает.
/// </remarks>
public sealed class LabSaveState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы (0 — не задана; актуальная версия — <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Корневой сид сессий лабораторий.</summary>
    public ulong RootSeed { get; set; } = LabConstants.DefaultRootSeed;

    /// <summary>Всего запущено сессий (используется в выводе сидов).</summary>
    public int SessionsStarted { get; set; }

    /// <summary>Накопленные очки исследований (данные; мир может учитывать их отдельно).</summary>
    public int TotalResearchPoints { get; set; }

    /// <summary>Общий лучший счёт по всем лабораториям (0..1000).</summary>
    public int BestScore { get; set; }

    /// <summary>Лучшие результаты по видам лабораторий.</summary>
    public List<LabBestScore> BestScores { get; set; } = new();

    /// <summary>Идентификаторы совершённых открытий.</summary>
    public List<string> DiscoveredIds { get; set; } = new();

    /// <summary>Идентификаторы разблокировок/достижений (чертежи, достижения).</summary>
    public List<string> UnlockedIds { get; set; } = new();

    /// <summary>Последние результаты сессий (не более <see cref="LabConstants.MaxHistory"/>).</summary>
    public List<LabResult> History { get; set; } = new();

    /// <summary>Снимок активной сессии или <see langword="null"/>.</summary>
    public LabActiveSession? ActiveSession { get; set; }

    /// <summary>Сериализует состояние в JSON схемы 1 (с нормализацией копии).</summary>
    public string ToJson() => LabJson.Serialize(Clamped());

    /// <summary>Разбирает и нормализует JSON состояния схемы 1.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <returns>Состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static LabSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON сохранения лабораторий.");
        }

        try
        {
            LabSaveState? state = LabJson.Deserialize<LabSaveState>(json);
            if (state is null)
            {
                throw new InvalidDataException("JSON сохранения лабораторий не содержит объекта.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException($"Несовместимая версия схемы сохранения лабораторий: {state.SchemaVersion}.");
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON сохранения лабораторий повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("JSON сохранения лабораторий имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out LabSaveState? state)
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

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public LabSaveState Clamped()
    {
        var copy = new LabSaveState
        {
            SchemaVersion = SchemaVersion,
            RootSeed = RootSeed,
            SessionsStarted = SessionsStarted,
            TotalResearchPoints = TotalResearchPoints,
            BestScore = BestScore,
            ActiveSession = ActiveSession?.Clone(),
        };
        if (BestScores is not null)
        {
            for (int i = 0; i < BestScores.Count; i++)
            {
                if (BestScores[i] is not null)
                {
                    copy.BestScores.Add(BestScores[i].Clone());
                }
            }
        }

        if (DiscoveredIds is not null)
        {
            copy.DiscoveredIds = new List<string>(DiscoveredIds);
        }

        if (UnlockedIds is not null)
        {
            copy.UnlockedIds = new List<string>(UnlockedIds);
        }

        if (History is not null)
        {
            for (int i = 0; i < History.Count; i++)
            {
                if (History[i] is not null)
                {
                    copy.History.Add(History[i].Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует состояние: версии, счётчики, сводки, открытия, разблокировки, историю и активную сессию.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        SessionsStarted = Math.Clamp(SessionsStarted, 0, LabConstants.MaxCounter);
        TotalResearchPoints = Math.Clamp(TotalResearchPoints, 0, LabConstants.MaxCounter);
        BestScore = Math.Clamp(BestScore, 0, LabConstants.MaxScore);

        var bestByKind = new SortedDictionary<int, LabBestScore>();
        if (BestScores is not null)
        {
            for (int i = 0; i < BestScores.Count; i++)
            {
                LabBestScore? entry = BestScores[i];
                if (entry is null)
                {
                    continue;
                }

                entry.Normalize();
                if (!bestByKind.ContainsKey((int)entry.Kind))
                {
                    bestByKind[(int)entry.Kind] = entry;
                }
            }
        }

        BestScores = new List<LabBestScore>(bestByKind.Values);

        DiscoveredIds = NormalizeKnownIds(DiscoveredIds, LabConstants.MaxDiscoveries, IsKnownDiscovery);
        UnlockedIds = NormalizeKnownIds(UnlockedIds, LabConstants.MaxUnlocked, LabCatalog.IsKnownUnlock);

        var history = new List<LabResult>();
        if (History is not null)
        {
            for (int i = 0; i < History.Count; i++)
            {
                LabResult? result = History[i];
                if (result is null)
                {
                    continue;
                }

                LabResult clone = result.Clamped();
                history.Add(clone);
            }
        }

        if (history.Count > LabConstants.MaxHistory)
        {
            history.RemoveRange(0, history.Count - LabConstants.MaxHistory);
        }

        History = history;

        if (ActiveSession is not null)
        {
            ActiveSession.Normalize();
        }
    }

    private static bool IsKnownDiscovery(string id) => LabDiscoveryCatalog.TryGet(id, out _);

    private static List<string> NormalizeKnownIds(List<string>? source, int maxCount, Func<string, bool> isValid)
    {
        var result = new List<string>();
        if (source is null)
        {
            return result;
        }

        for (int i = 0; i < source.Count && result.Count < maxCount; i++)
        {
            string? id = source[i];
            if (string.IsNullOrWhiteSpace(id) || id.Length > LabConstants.MaxIdLength)
            {
                continue;
            }

            if (!isValid(id) || result.Contains(id))
            {
                continue;
            }

            result.Add(id);
        }

        return result;
    }
}
