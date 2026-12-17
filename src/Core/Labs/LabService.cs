using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Хост-сервис научных лабораторий: выдаёт детерминированные сиды сессий, ведёт активную сессию,
/// фиксирует результаты в <see cref="LabSaveState"/> (лучшие счёта, история, открытия, разблокировки,
/// очки исследований) и умеет сохранять/восстанавливать активную сессию.
/// </summary>
/// <remarks>
/// Сервис не меняет мир, инвентарь, экономику или снимки симуляции: награды возвращаются как
/// данные-хуки в <see cref="LabResult.Rewards"/>, а в состоянии сервиса учитываются только
/// суммарные очки исследований и идентификаторы открытий/разблокировок. Ввод в UI идёт через
/// <see cref="ApplyActiveAction"/> и <see cref="StepActiveFrame"/> — представление не мутирует сессию напрямую.
/// </remarks>
public sealed class LabService
{
    /// <summary>Создаёт сервис с новым состоянием и указанным корневым сидом.</summary>
    /// <param name="rootSeed">Корневой сид сессий (по умолчанию <see cref="LabConstants.DefaultRootSeed"/>).</param>
    public LabService(ulong rootSeed = LabConstants.DefaultRootSeed)
    {
        State = new LabSaveState
        {
            SchemaVersion = LabSaveState.CurrentSchemaVersion,
            RootSeed = rootSeed,
        };
    }

    /// <summary>Создаёт сервис поверх существующего состояния (состояние клампится и копируется).</summary>
    /// <param name="state">Сохраняемое состояние лабораторий.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public LabService(LabSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state.Clamped();
    }

    /// <summary>Сохраняемое состояние (JSON schema 1).</summary>
    public LabSaveState State { get; }

    /// <summary>Текущая активная сессия или <see langword="null"/>.</summary>
    public LabSession? ActiveSession { get; private set; }

    /// <summary>Последний завершённый результат (до запуска/восстановления следующей сессии).</summary>
    public LabResult? LastResult { get; private set; }

    /// <summary>Есть ли активная (незавершённая) сессия.</summary>
    public bool HasActiveSession => ActiveSession is not null && !ActiveSession.IsFinished;

    /// <summary>
    /// Выводит следующий детерминированный сид сессии для вида лаборатории и варианта.
    /// Зависит от корневого сида, слага лаборатории, счётчика запущенных сессий и варианта.
    /// </summary>
    /// <param name="kind">Вид лаборатории.</param>
    /// <param name="variant">Вариант эксперимента (клампится в 0..999).</param>
    /// <returns>Детерминированный сид.</returns>
    public ulong NextSeed(LabKind kind, int variant = 0)
    {
        int clampedVariant = Math.Clamp(variant, 0, LabConstants.MaxVariant);
        return LabSeeds.Derive(
            State.RootSeed,
            "lab-session-" + LabCatalog.Slug(kind),
            unchecked((ulong)State.SessionsStarted),
            unchecked((ulong)clampedVariant));
    }

    /// <summary>
    /// Запускает новую сессию лаборатории с детерминированным сидом; сложность, вариант и лимит
    /// времени клампятся. Предыдущая активная сессия должна быть завершена или прервана.
    /// </summary>
    /// <param name="kind">Вид лаборатории.</param>
    /// <param name="difficulty">Сложность (клампится в 1..3).</param>
    /// <param name="timeLimitSeconds">Лимит времени, секунды (<see langword="null"/> — 30 с; клампится в 5..120).</param>
    /// <param name="variant">Вариант эксперимента (клампится в 0..999).</param>
    /// <returns>Новая активная сессия.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="kind"/> — неизвестный вид лаборатории.</exception>
    /// <exception cref="InvalidOperationException">Если уже есть незавершённая активная сессия.</exception>
    public LabSession StartSession(LabKind kind, int difficulty = LabConstants.DefaultDifficulty, double? timeLimitSeconds = null, int variant = 0)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид лаборатории.");
        }

        if (ActiveSession is not null && !ActiveSession.IsFinished)
        {
            throw new InvalidOperationException("Уже есть активная сессия лаборатории.");
        }

        if (ActiveSession is { IsFinished: true })
        {
            CompleteActiveSession();
        }

        int clampedVariant = Math.Clamp(variant, 0, LabConstants.MaxVariant);
        ulong seed = NextSeed(kind, clampedVariant);
        var config = new LabSessionConfig
        {
            Kind = kind,
            Seed = seed,
            Difficulty = difficulty,
            TimeLimitSeconds = timeLimitSeconds ?? LabConstants.DefaultTimeLimitSeconds,
            Variant = clampedVariant,
        };
        config.Normalize();
        State.SessionsStarted = Math.Min(LabConstants.MaxCounter, State.SessionsStarted + 1);
        State.ActiveSession = null;
        LastResult = null;
        ActiveSession = LabSessionFactory.Create(config);
        return ActiveSession;
    }

    /// <summary>
    /// Продвигает активную сессию на один кадр; если сессия завершилась, автоматически фиксирует результат.
    /// </summary>
    /// <returns><see langword="true"/>, если шаг выполнен.</returns>
    public bool StepActiveFrame()
    {
        LabSession? session = ActiveSession;
        if (session is null || session.IsFinished)
        {
            return false;
        }

        session.StepFrame();
        if (session.IsFinished)
        {
            CompleteActiveSession();
        }

        return true;
    }

    /// <summary>
    /// Применяет команду к активной сессии; если команда завершила сессию, автоматически фиксирует результат.
    /// </summary>
    /// <param name="action">Команда.</param>
    /// <returns><see langword="true"/>, если команда обработана.</returns>
    public bool ApplyActiveAction(LabAction action)
    {
        LabSession? session = ActiveSession;
        if (session is null || session.IsFinished)
        {
            return false;
        }

        bool applied = session.ApplyAction(action);
        if (applied && session.IsFinished)
        {
            CompleteActiveSession();
        }

        return applied;
    }

    /// <summary>
    /// Фиксирует завершённую активную сессию: собирает <see cref="LabResult"/>, обновляет историю,
    /// лучшие счета, открытия, разблокировки и очки исследований, очищает активную сессию.
    /// </summary>
    /// <returns>Результат или <see langword="null"/>, если активной сессии нет или она ещё не завершена.</returns>
    public LabResult? CompleteActiveSession()
    {
        LabSession? session = ActiveSession;
        if (session is null || !session.IsFinished)
        {
            return null;
        }

        LabResult result = session.BuildResult();
        Commit(result);
        LastResult = result;
        ActiveSession = null;
        State.ActiveSession = null;
        return result;
    }

    /// <summary>Прерывает активную сессию без фиксации результата (результат и награды не начисляются).</summary>
    /// <returns><see langword="true"/>, если сессия была прервана.</returns>
    public bool AbortActiveSession()
    {
        if (ActiveSession is null)
        {
            return false;
        }

        ActiveSession = null;
        State.ActiveSession = null;
        return true;
    }

    /// <summary>Сохраняет снимок активной сессии в <see cref="LabSaveState.ActiveSession"/> (или очищает его).</summary>
    public void CaptureActiveSession()
    {
        LabSession? session = ActiveSession;
        if (session is null || session.IsFinished)
        {
            State.ActiveSession = null;
            return;
        }

        var snapshot = new LabActiveSession
        {
            Config = session.Config.Clamped(),
            Frame = session.Frame,
        };
        IReadOnlyList<LabTimedAction> log = session.ActionLog;
        for (int i = 0; i < log.Count; i++)
        {
            snapshot.Actions.Add(log[i].Clone());
        }

        snapshot.Normalize();
        State.ActiveSession = snapshot;
    }

    /// <summary>
    /// Восстанавливает активную сессию из <see cref="LabSaveState.ActiveSession"/>, повторно проигрывая
    /// журнал команд и шаги до сохранённого кадра. Если восстановленная сессия уже завершена, результат
    /// фиксируется сразу.
    /// </summary>
    /// <returns><see langword="true"/>, если снимок активной сессии был и сессия восстановлена.</returns>
    public bool RestoreActiveSession()
    {
        LabActiveSession? snapshot = State.ActiveSession;
        if (snapshot is null)
        {
            ActiveSession = null;
            return false;
        }

        LabActiveSession normalized = snapshot.Clone();
        normalized.Normalize();
        LabSession session = LabSessionFactory.Restore(normalized.Config, normalized.Frame, normalized.Actions);
        ActiveSession = session;
        State.ActiveSession = null;
        LastResult = null;
        if (session.IsFinished)
        {
            CompleteActiveSession();
        }

        return true;
    }

    /// <summary>Сводка лучших результатов по виду лаборатории или <see langword="null"/>.</summary>
    /// <param name="kind">Вид лаборатории.</param>
    public LabBestScore? GetBest(LabKind kind)
    {
        for (int i = 0; i < State.BestScores.Count; i++)
        {
            if (State.BestScores[i].Kind == kind)
            {
                return State.BestScores[i];
            }
        }

        return null;
    }

    /// <summary>Лучший счёт по виду лаборатории (0, если сессий не было).</summary>
    /// <param name="kind">Вид лаборатории.</param>
    public int GetBestScore(LabKind kind) => GetBest(kind)?.BestScore ?? 0;

    /// <summary>Проверяет, совершено ли открытие в этом состоянии.</summary>
    /// <param name="discoveryId">Идентификатор открытия.</param>
    public bool IsDiscovered(string discoveryId) => State.DiscoveredIds.Contains(discoveryId);

    /// <summary>Проверяет, получена ли разблокировка/достижение в этом состоянии.</summary>
    /// <param name="unlockId">Идентификатор разблокировки.</param>
    public bool IsUnlocked(string unlockId) => State.UnlockedIds.Contains(unlockId);

    private void Commit(LabResult result)
    {
        LabResult copy = result.Clamped();
        State.History.Add(copy);
        while (State.History.Count > LabConstants.MaxHistory)
        {
            State.History.RemoveAt(0);
        }

        LabBestScore? entry = null;
        for (int i = 0; i < State.BestScores.Count; i++)
        {
            if (State.BestScores[i].Kind == copy.Kind)
            {
                entry = State.BestScores[i];
                break;
            }
        }

        if (entry is null)
        {
            entry = new LabBestScore { Kind = copy.Kind };
            State.BestScores.Add(entry);
            State.BestScores.Sort(static (left, right) => left.Kind.CompareTo(right.Kind));
        }

        entry.Sessions = Math.Min(LabConstants.MaxCounter, entry.Sessions + 1);
        switch (copy.Outcome)
        {
            case LabOutcome.Success:
                entry.Successes = Math.Min(LabConstants.MaxCounter, entry.Successes + 1);
                break;
            case LabOutcome.Partial:
                entry.Partials = Math.Min(LabConstants.MaxCounter, entry.Partials + 1);
                break;
            default:
                entry.Fails = Math.Min(LabConstants.MaxCounter, entry.Fails + 1);
                break;
        }

        if (copy.Score > entry.BestScore)
        {
            entry.BestScore = copy.Score;
        }

        if (copy.Score > State.BestScore)
        {
            State.BestScore = copy.Score;
        }

        for (int i = 0; i < copy.Discoveries.Count; i++)
        {
            string id = copy.Discoveries[i];
            if (State.DiscoveredIds.Count < LabConstants.MaxDiscoveries && !State.DiscoveredIds.Contains(id))
            {
                State.DiscoveredIds.Add(id);
            }
        }

        for (int i = 0; i < copy.Rewards.Count; i++)
        {
            LabRewardHook hook = copy.Rewards[i];
            if (string.Equals(hook.Kind, LabRewardKinds.ResearchPoints, StringComparison.Ordinal))
            {
                State.TotalResearchPoints = Math.Min(LabConstants.MaxCounter, State.TotalResearchPoints + Math.Max(0, hook.Amount));
            }
            else if (string.Equals(hook.Kind, LabRewardKinds.Blueprint, StringComparison.Ordinal)
                || string.Equals(hook.Kind, LabRewardKinds.Achievement, StringComparison.Ordinal))
            {
                if (State.UnlockedIds.Count < LabConstants.MaxUnlocked
                    && LabCatalog.IsKnownUnlock(hook.Id)
                    && !State.UnlockedIds.Contains(hook.Id))
                {
                    State.UnlockedIds.Add(hook.Id);
                }
            }
        }
    }
}
