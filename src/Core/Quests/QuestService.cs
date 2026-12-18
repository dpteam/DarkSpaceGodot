using System;
using System.Collections.Generic;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Quests;

/// <summary>
/// Сервис заданий Phase 1: предложение, принятие, прогресс, сдача, провал, оставление,
/// отслеживание, возврат к NPC, таймеры, награды/последствия и ветвление цепочек.
/// </summary>
/// <remarks>
/// <para>
/// Сервис — чистое ядро без движка/сети: он хранит <see cref="QuestLog"/>, возвращает
/// <see cref="QuestResult"/> с данными наград/последствий, а применение к инвентарю,
/// репутации, отношениям, СМИ и дневнику выполняет интегратор. Время передаётся явно.
/// </para>
/// <para>
/// <b>Песочница.</b> Если сервис создан с включённой <see cref="SandboxConfig"/>, журнал
/// помечается изолированным (<see cref="QuestLog.SandboxIsolated"/>), а кредиты, предметы,
/// репутация, отношения, достижения, титулы и разблокировки не начисляются (как требуется
/// изоляцией прогресса песочницы). <see cref="SandboxFeature.AnyMission"/> снимает проверку
/// требований при принятии. Флаги/выборы/переходы цепочек и текстовые данные остаются данными сессии.
/// </para>
/// </remarks>
public sealed class QuestService
{
    private readonly SandboxConfig? _sandbox;

    /// <summary>Создаёт сервис заданий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="sandbox">Конфигурация песочницы или null (обычная игра).</param>
    public QuestService(ulong worldSeed, SandboxConfig? sandbox = null)
    {
        WorldSeed = worldSeed;
        _sandbox = sandbox;
        Log = new QuestLog
        {
            WorldSeed = worldSeed,
            SandboxIsolated = sandbox is { IsEnabled: true },
        };
    }

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Журнал заданий.</summary>
    public QuestLog Log { get; }

    /// <summary>Активна ли изоляция песочницы.</summary>
    public bool IsSandboxIsolated => Log.SandboxIsolated;

    /// <summary>Текущее игровое время сервиса, с.</summary>
    public double SimTime => Log.SimTime;

    /// <summary>Разрешены ли любые миссии песочницы (AnyMission) и активна ли игровая песочница.</summary>
    public bool AnyMissionAllowed => _sandbox is { IsEnabled: true } && _sandbox.Rules.AllowsAny(SandboxFeature.AnyMission);

    /// <summary>
    /// Добавляет предложение в журнал. Повторный id записи отклоняется; журнал ограничен
    /// <see cref="QuestLimits.MaxEntries"/> (при переполнении вытесняется самая старая закрытая запись).
    /// </summary>
    /// <param name="offer">Предложение.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult Offer(QuestOffer offer, double simTime)
    {
        if (offer is null)
        {
            return QuestResult.Fail("null-offer", "Пустое предложение задания.");
        }

        QuestOffer copy = offer.Clone();
        copy.Normalize();
        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        if (Log.Find(copy.OfferId) is not null)
        {
            return QuestResult.Fail("duplicate", "Предложение с таким id уже есть в журнале.");
        }

        if (copy.Definition.Repeat == QuestRepeatMode.Unique && HasCompletedDefinition(copy.Definition.Id, string.Empty))
        {
            return QuestResult.Fail("already-completed", "Это уникальное задание уже завершено.");
        }

        if (copy.Definition.Repeat != QuestRepeatMode.Unique && HasActiveCooldown(copy.Definition.Id, now))
        {
            return QuestResult.Fail("cooldown", "Повтор задания ещё на кулдауне.");
        }

        if (Log.Entries.Count >= QuestLimits.MaxEntries)
        {
            int pruneIndex = FindOldestClosedIndex();
            if (pruneIndex < 0)
            {
                return QuestResult.Fail("journal-full", "Журнал заданий переполнен: слишком много открытых записей.");
            }

            Log.Entries.RemoveAt(pruneIndex);
        }

        var entry = QuestEntry.FromOffer(copy, QuestStatus.Offered, 0.0);
        entry.OfferedAtSimTime = now;
        entry.Status = QuestStatus.Offered;
        entry.AcceptedAtSimTime = 0.0;
        entry.DeadlineSimTime = 0.0;
        Log.Entries.Add(entry);
        return QuestResult.Ok(entry, "Доступно задание: " + entry.Definition.Title, "offered");
    }

    /// <summary>Принимает предложенное или отложенное задание.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="context">Контекст игрока/мира для проверки требований (null — не проверять по контексту).</param>
    public QuestResult Accept(string instanceId, double simTime, QuestContext? context = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is not (QuestStatus.Offered or QuestStatus.Deferred))
        {
            return QuestResult.Fail("not-offer", "Принять можно только доступное или отложенное задание.", entry);
        }

        if (entry.Definition.Repeat == QuestRepeatMode.Unique && HasCompletedDefinition(entry.DefinitionId, entry.InstanceId))
        {
            return QuestResult.Fail("already-completed", "Это уникальное задание уже завершено.", entry);
        }

        if (!AnyMissionAllowed && context is not null && !entry.Definition.Requirements.IsSatisfiedBy(context))
        {
            return QuestResult.Fail("requirements", "Условия задания не выполнены (уровень, репутация, культура, вера или раса).", entry);
        }

        if (Log.ActiveCount >= QuestLimits.MaxActive)
        {
            return QuestResult.Fail("max-active", "Слишком много активных заданий: сначала завершите или отложите часть.", entry);
        }

        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        bool resumed = entry.Status == QuestStatus.Deferred;
        entry.Status = QuestStatus.Active;
        if (!resumed || entry.AcceptedAtSimTime <= 0.0)
        {
            entry.AcceptedAtSimTime = now;
            entry.DeadlineSimTime = entry.Definition.DeadlineSeconds > 0.0 ? now + entry.Definition.DeadlineSeconds : 0.0;
        }

        entry.SyncReadyStatus();
        QuestResult result = QuestResult.Ok(entry, "Задание принято: " + entry.Definition.Title, "accepted");
        result.NpcReply = entry.AcceptLine;
        return result;
    }

    /// <summary>Отклоняет предложенное/отложенное задание (без штрафа).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult Decline(string instanceId, double simTime)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is not (QuestStatus.Offered or QuestStatus.Deferred))
        {
            return QuestResult.Fail("not-offer", "Отклонить можно только доступное или отложенное задание.", entry);
        }

        Log.SimTime = Math.Max(Log.SimTime, QuestMath.TimeOrZero(simTime));
        entry.Status = QuestStatus.Declined;
        entry.Tracked = false;
        entry.CompletedAtSimTime = Math.Max(0.0, QuestMath.TimeOrZero(simTime));
        QuestResult result = QuestResult.Ok(entry, "Задание отклонено: " + entry.Definition.Title, "declined");
        result.NpcReply = entry.DeclineLine;
        return result;
    }

    /// <summary>Откладывает активное/предложенное задание без потери прогресса.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult Defer(string instanceId, double simTime)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is not (QuestStatus.Offered or QuestStatus.Active or QuestStatus.ReadyToReturn))
        {
            return QuestResult.Fail("not-active", "Отложить можно только открытое задание.", entry);
        }

        Log.SimTime = Math.Max(Log.SimTime, QuestMath.TimeOrZero(simTime));
        entry.Status = QuestStatus.Deferred;
        entry.Tracked = false;
        return QuestResult.Ok(entry, "Задание отложено: " + entry.Definition.Title, "deferred");
    }

    /// <summary>Продвигает цель задания по её id.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="objectiveId">Id цели (если пусто — ищется по targetId).</param>
    /// <param name="amount">Сколько добавить (положительное число).</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="targetId">Необязательный id цели/места для поиска.</param>
    public QuestResult Advance(string instanceId, string objectiveId, int amount, double simTime, string? targetId = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is not (QuestStatus.Active or QuestStatus.ReadyToReturn))
        {
            return QuestResult.Fail("not-active", "Задание не активно.", entry);
        }

        if (amount <= 0)
        {
            return QuestResult.Fail("invalid-amount", "Прогресс должен быть положительным.", entry);
        }

        Log.SimTime = Math.Max(Log.SimTime, QuestMath.TimeOrZero(simTime));
        if (entry.IsExpired(SimTime))
        {
            QuestResult expired = Fail(instanceId, SimTime, "Срок истёк.");
            return expired;
        }

        QuestObjectiveProgress? progress = entry.FindProgress(objectiveId);
        if (progress is null && !string.IsNullOrEmpty(targetId) && entry.Definition.Objectives is not null)
        {
            QuestObjectiveProgress? completedMatch = null;
            for (int i = 0; i < entry.Definition.Objectives.Count; i++)
            {
                QuestObjectiveDefinition? def = entry.Definition.Objectives[i];
                if (def is not null && string.Equals(def.TargetId, targetId, StringComparison.Ordinal))
                {
                    QuestObjectiveProgress? candidate = entry.FindProgress(def.Id);
                    if (candidate is not null && !candidate.Completed)
                    {
                        progress = candidate;
                        break;
                    }

                    completedMatch ??= candidate;
                }
            }

            progress ??= completedMatch;
        }

        if (progress is null)
        {
            return QuestResult.Fail("objective-not-found", "Цель задания не найдена.", entry);
        }

        bool becameComplete = progress.Advance(amount);
        if (entry.Status == QuestStatus.Active && entry.AllRequiredComplete())
        {
            entry.Status = QuestStatus.ReadyToReturn;
        }

        string message = becameComplete
            ? "Цель выполнена: " + ObjectiveDescription(entry, progress.ObjectiveId)
            : "Прогресс: " + ObjectiveDescription(entry, progress.ObjectiveId) + " (" + progress.Current + "/" + progress.Required + ")";
        QuestResult result = QuestResult.Ok(entry, message, becameComplete ? "objective-complete" : "advanced");
        if (entry.Status == QuestStatus.ReadyToReturn)
        {
            result.NpcReply = entry.ReturnLine;
            result.Message += ". Задание готово к сдаче.";
        }

        return result;
    }

    /// <summary>Продвигает первую незавершённую цель заданного типа (и/или targetId).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="kind">Тип цели.</param>
    /// <param name="amount">Сколько добавить.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="targetId">Необязательный id цели/места.</param>
    public QuestResult AdvanceKind(string instanceId, QuestObjectiveKind kind, int amount, double simTime, string? targetId = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        QuestObjectiveProgress? progress = entry.FindIncompleteObjective(kind, targetId);
        if (progress is null)
        {
            return QuestResult.Fail("objective-not-found", "Нет подходящей незавершённой цели.", entry);
        }

        return Advance(instanceId, progress.ObjectiveId, amount, simTime, targetId);
    }

    /// <summary>Завершает задание и возвращает данные наград/последствий.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="choiceId">Выбранный вариант при сдаче (если есть выборы).</param>
    /// <param name="context">Контекст для проверки флагов выбора.</param>
    public QuestResult Complete(string instanceId, double simTime, string? choiceId = null, QuestContext? context = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is not (QuestStatus.Active or QuestStatus.ReadyToReturn))
        {
            return QuestResult.Fail("not-active", "Завершить можно только активное задание.", entry);
        }

        if (!entry.AllRequiredComplete())
        {
            return QuestResult.Fail("objectives-incomplete", "Не все обязательные цели выполнены.", entry);
        }

        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        if (entry.IsExpired(now) && entry.Definition.FailOnTimeout)
        {
            return Fail(instanceId, now, "Срок истёк.");
        }

        QuestChoiceDefinition? choice = ResolveChoice(entry, choiceId, context, out QuestResult? choiceFailure);
        if (choiceFailure is not null)
        {
            return choiceFailure;
        }

        var reward = new QuestRewardApplication();
        ApplyBaseReward(entry.Definition.Rewards, reward);
        if (entry.Definition.HasChoices && choice is not null)
        {
            ApplyConsequence(choice.Consequence, reward);
        }

        entry.SelectedChoiceId = choice?.Id ?? string.Empty;
        entry.BranchId = choice?.BranchId ?? string.Empty;
        if (choice is not null)
        {
            entry.OutcomeSummary = choice.Consequence.Summary;
            if (entry.OutcomeSummary.Length == 0)
            {
                entry.OutcomeSummary = choice.Label;
            }
        }

        if (entry.Hooks is not null)
        {
            if (string.IsNullOrEmpty(reward.MediaHeadline))
            {
                reward.MediaHeadline = entry.Hooks.MediaHeadline;
            }

            if (string.IsNullOrEmpty(reward.DiaryEntry))
            {
                reward.DiaryEntry = entry.Hooks.DiaryEntry;
            }

            if (string.IsNullOrEmpty(reward.AchievementId))
            {
                reward.AchievementId = entry.Hooks.AchievementId;
            }
        }

        string chainId = entry.Definition.ChainId;
        if (!string.IsNullOrEmpty(chainId))
        {
            AdvanceChainForQuest(entry, choice, reward, now);
        }

        FinalizeSandboxSuppression(reward);
        entry.NextQuestId = reward.NextQuestId;
        entry.Status = QuestStatus.Completed;
        entry.CompletedAtSimTime = now;
        entry.Tracked = false;
        entry.RepeatCount = QuestMath.Clamp(entry.RepeatCount + 1, 0, 1_000_000);
        entry.RepeatAvailableAtSimTime = entry.Definition.RepeatCooldownSeconds > 0.0
            ? now + entry.Definition.RepeatCooldownSeconds
            : now;
        for (int i = 0; i < entry.Progress.Count; i++)
        {
            if (!entry.Progress[i].Optional)
            {
                entry.Progress[i].Current = entry.Progress[i].Required;
                entry.Progress[i].Completed = true;
            }
        }

        Log.TotalCompleted++;
        QuestResult result = QuestResult.Ok(entry, "Задание завершено: " + entry.Definition.Title, "completed");
        result.Reward = reward;
        result.ChoiceId = entry.SelectedChoiceId;
        result.NextQuestId = reward.NextQuestId;
        result.NpcReply = string.IsNullOrEmpty(entry.ThankLine) ? entry.ReturnLine : entry.ThankLine;
        return result;
    }

    /// <summary>
    /// Возврат к NPC с отчётом: проверяет привязку к NPC и завершает личное поручение/задание
    /// с репликой благодарности и наградами.
    /// </summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="choiceId">Выбранный вариант при сдаче.</param>
    /// <param name="context">Контекст.</param>
    public QuestResult ReturnToNpc(string instanceId, double simTime, string? choiceId = null, QuestContext? context = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        bool hasNpc = entry.IssuerNpcId != 0UL
            || !string.IsNullOrEmpty(entry.IssuerNpcName)
            || entry.Definition.ReturnToNpc
            || entry.Theme is not null
            || entry.Definition.Type == QuestType.PersonalNpc;
        if (!hasNpc)
        {
            return QuestResult.Fail("no-npc", "Это задание не требует возврата к NPC.", entry);
        }

        if (entry.Status is not (QuestStatus.Active or QuestStatus.ReadyToReturn))
        {
            return QuestResult.Fail("not-active", "Задание не активно.", entry);
        }

        if (!entry.AllRequiredComplete())
        {
            return QuestResult.Fail("objectives-incomplete", "Сначала выполните цели задания.", entry);
        }

        QuestResult result = Complete(instanceId, simTime, choiceId, context);
        if (result.Success)
        {
            result.Code = "returned";
            result.Message = "Отчёт принят: " + entry.Definition.Title;
            if (!string.IsNullOrEmpty(entry.ThankLine))
            {
                result.NpcReply = entry.ThankLine;
            }
            else if (!string.IsNullOrEmpty(entry.ReturnLine))
            {
                result.NpcReply = entry.ReturnLine;
            }
        }

        return result;
    }

    /// <summary>Проваливает активное задание и применяет штраф (данные).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="reason">Причина провала.</param>
    public QuestResult Fail(string instanceId, double simTime, string reason)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is not (QuestStatus.Active or QuestStatus.ReadyToReturn))
        {
            return QuestResult.Fail("not-active", "Провалить можно только активное задание.", entry);
        }

        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        QuestRewardApplication reward = BuildPenaltyReward(entry.Definition.Penalty);
        FinalizeSandboxSuppression(reward);
        entry.Status = QuestStatus.Failed;
        entry.CompletedAtSimTime = now;
        entry.FailureReason = QuestMath.Text(reason, QuestLimits.MaxTextLength, "Задание провалено.");
        entry.Tracked = false;
        Log.TotalFailed++;
        QuestResult result = QuestResult.Fail("failed", entry.FailureReason, entry);
        result.Reward = reward;
        return result;
    }

    /// <summary>Оставляет активное задание (возможен штраф по определению; предложение просто отклоняется).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult Abandon(string instanceId, double simTime)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (entry.Status is QuestStatus.Offered or QuestStatus.Deferred)
        {
            return Decline(instanceId, simTime);
        }

        if (entry.Status is not (QuestStatus.Active or QuestStatus.ReadyToReturn))
        {
            return QuestResult.Fail("not-active", "Оставить можно только открытое задание.", entry);
        }

        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        var reward = new QuestRewardApplication();
        QuestPenalty penalty = entry.Definition.Penalty ?? new QuestPenalty();
        if (penalty.RelationDelta < 0)
        {
            reward.RelationDelta = penalty.RelationDelta;
        }
        else if (!penalty.IsEmpty)
        {
            reward.RelationDelta = -2;
        }

        FinalizeSandboxSuppression(reward);
        entry.Status = QuestStatus.Abandoned;
        entry.CompletedAtSimTime = now;
        entry.FailureReason = "Задание оставлено игроком.";
        entry.Tracked = false;
        QuestResult result = QuestResult.Ok(entry, "Задание оставлено: " + entry.Definition.Title, "abandoned");
        result.Reward = reward;
        return result;
    }

    /// <summary>Включает/выключает отслеживание задания (лимит <see cref="QuestLimits.MaxTracked"/>).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="tracked">Желаемое состояние; null — переключить.</param>
    public QuestResult Track(string instanceId, bool? tracked = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        if (!entry.IsActive)
        {
            return QuestResult.Fail("not-active", "Отслеживать можно только активные задания.", entry);
        }

        bool desired = tracked ?? !entry.Tracked;
        if (desired && !entry.Tracked && Log.TrackedCount >= QuestLimits.MaxTracked)
        {
            return QuestResult.Fail("track-limit", "Достигнут лимит отслеживаемых заданий (" + QuestLimits.MaxTracked.ToString(System.Globalization.CultureInfo.InvariantCulture) + ").", entry);
        }

        entry.Tracked = desired;
        return QuestResult.Ok(entry, desired ? "Задание отслеживается." : "Отслеживание снято.", "tracked");
    }

    /// <summary>Переключает избранное в журнале.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="favorite">Желаемое состояние; null — переключить.</param>
    public QuestResult Favorite(string instanceId, bool? favorite = null)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null)
        {
            return QuestResult.Fail("not-found", "Задание не найдено в журнале.");
        }

        entry.Favorite = favorite ?? !entry.Favorite;
        return QuestResult.Ok(entry, entry.Favorite ? "Добавлено в избранное." : "Убрано из избранного.", "favorite");
    }

    /// <summary>
    /// Продвигает время: истёкшие активные задания проваливаются/помечаются просроченными,
    /// возвращается список результатов по каждому истёкшему заданию.
    /// </summary>
    /// <param name="simTime">Новое игровое время, с.</param>
    public List<QuestResult> Tick(double simTime)
    {
        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        var results = new List<QuestResult>();
        var ids = new List<string>();
        for (int i = 0; i < Log.Entries.Count; i++)
        {
            QuestEntry entry = Log.Entries[i];
            if (entry.IsActive && entry.DeadlineSimTime > 0.0 && now >= entry.DeadlineSimTime)
            {
                ids.Add(entry.InstanceId);
            }
        }

        for (int i = 0; i < ids.Count; i++)
        {
            QuestEntry? entry = Log.Find(ids[i]);
            if (entry is null)
            {
                continue;
            }

            string reason = "Срок задания истёк.";
            if (entry.Definition.FailOnTimeout)
            {
                QuestResult fail = Fail(entry.InstanceId, now, reason);
                fail.Code = "expired";
                results.Add(fail);
            }
            else
            {
                QuestRewardApplication reward = BuildPenaltyReward(entry.Definition.Penalty);
                FinalizeSandboxSuppression(reward);
                entry.Status = QuestStatus.Expired;
                entry.CompletedAtSimTime = now;
                entry.FailureReason = reason;
                entry.Tracked = false;
                Log.TotalFailed++;
                QuestResult expired = QuestResult.Fail("expired", reason, entry);
                expired.Reward = reward;
                results.Add(expired);
            }
        }

        return results;
    }

    /// <summary>Запускает цепочку (главы становятся доступными по мере завершения).</summary>
    /// <param name="chainId">Id цепочки.</param>
    public QuestResult StartChain(string chainId)
    {
        QuestChainDefinition? chain = QuestChainCatalog.Get(chainId);
        if (chain is null)
        {
            return QuestResult.Fail("chain-not-found", "Цепочка заданий не найдена.");
        }

        if (Log.FindChain(chain.Id) is not null)
        {
            return QuestResult.Fail("chain-started", "Цепочка уже начата.");
        }

        var state = new QuestChainState { ChainId = chain.Id, Started = true };
        if (chain.Chapters.Count > 0)
        {
            state.CurrentChapterIds.Add(chain.Chapters[0].Id);
        }

        if (Log.Chains.Count >= QuestLimits.MaxChains)
        {
            return QuestResult.Fail("chains-full", "Слишком много цепочек в журнале.");
        }

        Log.Chains.Add(state);
        QuestResult result = QuestResult.Ok(null, "Цепочка начата: " + chain.Title, "chain-started");
        if (chain.Chapters.Count > 0 && chain.Chapters[0].QuestIds.Count > 0)
        {
            result.NextQuestId = chain.Chapters[0].QuestIds[0];
        }

        return result;
    }

    /// <summary>
    /// Явный выбор ветки главы (без завершения задания): фиксирует выбор, применяет последствие
    /// и открывает следующую главу/финал. Возвращает данные последствия.
    /// </summary>
    /// <param name="chainId">Id цепочки.</param>
    /// <param name="chapterId">Id главы.</param>
    /// <param name="branchId">Id ветки.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult ChooseChapterBranch(string chainId, string chapterId, string branchId, double simTime)
    {
        QuestChainDefinition? chain = QuestChainCatalog.Get(chainId);
        if (chain is null)
        {
            return QuestResult.Fail("chain-not-found", "Цепочка заданий не найдена.");
        }

        QuestChapterDefinition? chapter = chain.FindChapter(chapterId);
        if (chapter is null)
        {
            return QuestResult.Fail("chapter-not-found", "Глава не найдена.");
        }

        QuestChapterBranch? branch = chapter.Branches.Find(b => string.Equals(b.Id, branchId, StringComparison.Ordinal));
        if (branch is null)
        {
            return QuestResult.Fail("branch-not-found", "Ветка главы не найдена.");
        }

        QuestChainState? state = Log.FindChain(chain.Id);
        if (state is null)
        {
            state = new QuestChainState { ChainId = chain.Id, Started = true };
            state.CurrentChapterIds.Add(chain.Chapters[0].Id);
            Log.Chains.Add(state);
        }

        if (!state.CurrentChapterIds.Contains(chapterId))
        {
            return QuestResult.Fail("chapter-not-current", "Глава не является текущей в цепочке.");
        }

        double now = QuestMath.TimeOrZero(simTime);
        Log.SimTime = Math.Max(Log.SimTime, now);
        var reward = new QuestRewardApplication();
        ApplyConsequence(branch.Consequence, reward);
        FinalizeSandboxSuppression(reward);
        state.Choices.Add(new QuestChoiceRecord { ChapterId = chapterId, ChoiceId = branch.Id, SimTime = now });
        CompleteChainChapter(state, chain, chapter, branch.NextChapterId, reward);
        QuestResult result = QuestResult.Ok(null, "Выбор зафиксирован: " + branch.Label, "branch-selected");
        result.Reward = reward;
        result.ChoiceId = branch.Id;
        result.NextQuestId = reward.NextQuestId;
        return result;
    }

    /// <summary>Возвращает waypoint-данные для активного задания (метка, якорь, текущая цель).</summary>
    /// <param name="instanceId">Id записи.</param>
    public QuestWaypoint? GetWaypoint(string instanceId)
    {
        QuestEntry? entry = Log.Find(instanceId);
        if (entry is null || !entry.IsActive)
        {
            return null;
        }

        QuestObjectiveProgress? progress = entry.FirstIncompleteRequired();
        if (progress is null)
        {
            for (int i = 0; i < entry.Progress.Count; i++)
            {
                if (!entry.Progress[i].Completed)
                {
                    progress = entry.Progress[i];
                    break;
                }
            }
        }

        QuestObjectiveDefinition? objective = progress is null ? null : entry.Definition.FindObjective(progress.ObjectiveId);
        QuestMarker marker = entry.Definition.Marker?.Clone() ?? new QuestMarker();
        if (objective is not null && objective.TargetId.Length > 0)
        {
            marker.TargetId = objective.TargetId;
        }

        if (objective is not null && objective.TargetName.Length > 0)
        {
            marker.Label = objective.TargetName;
        }

        return new QuestWaypoint
        {
            InstanceId = entry.InstanceId,
            Title = entry.Definition.Title,
            ObjectiveId = progress?.ObjectiveId ?? string.Empty,
            ObjectiveText = objective?.Description ?? string.Empty,
            Marker = marker,
            Tracked = entry.Tracked,
        };
    }

    /// <summary>Все отслеживаемые waypoint-метки (для HUD/карты единого мира).</summary>
    public List<QuestWaypoint> GetTrackedWaypoints()
    {
        var list = new List<QuestWaypoint>();
        for (int i = 0; i < Log.Entries.Count; i++)
        {
            QuestEntry entry = Log.Entries[i];
            if (!entry.Tracked || !entry.IsActive)
            {
                continue;
            }

            QuestWaypoint? waypoint = GetWaypoint(entry.InstanceId);
            if (waypoint is not null)
            {
                list.Add(waypoint);
            }
        }

        return list;
    }

    /// <summary>Экспортирует журнал в сохраняемое состояние (схема 1).</summary>
    public QuestSaveState ExportSaveState()
    {
        var state = new QuestSaveState
        {
            SchemaVersion = QuestSaveState.CurrentSchemaVersion,
            ContentVersion = QuestSeeds.ContentVersion,
            WorldSeed = WorldSeed,
            SimTime = Log.SimTime,
            SandboxIsolated = Log.SandboxIsolated,
            TotalCompleted = Log.TotalCompleted,
            TotalFailed = Log.TotalFailed,
        };
        if (Log.Entries is not null)
        {
            for (int i = 0; i < Log.Entries.Count; i++)
            {
                state.Entries.Add(Log.Entries[i].Clone());
            }
        }

        if (Log.Chains is not null)
        {
            for (int i = 0; i < Log.Chains.Count; i++)
            {
                state.Chains.Add(Log.Chains[i].Clone());
            }
        }

        state.Normalize();
        return state;
    }

    /// <summary>Заменяет журнал нормализованным состоянием из сейва.</summary>
    /// <param name="state">Состояние схемы 1.</param>
    public void ImportSaveState(QuestSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        QuestSaveState normalized = state.Clamped();
        Log.Entries.Clear();
        Log.Chains.Clear();
        if (normalized.Entries is not null)
        {
            for (int i = 0; i < normalized.Entries.Count; i++)
            {
                Log.Entries.Add(normalized.Entries[i].Clone());
            }
        }

        if (normalized.Chains is not null)
        {
            for (int i = 0; i < normalized.Chains.Count; i++)
            {
                Log.Chains.Add(normalized.Chains[i].Clone());
            }
        }

        Log.WorldSeed = normalized.WorldSeed;
        Log.SimTime = normalized.SimTime;
        Log.SandboxIsolated = normalized.SandboxIsolated || (_sandbox is { IsEnabled: true });
        Log.TotalCompleted = normalized.TotalCompleted;
        Log.TotalFailed = normalized.TotalFailed;
        Log.Normalize();
    }

    /// <summary>Восстанавливает сервис из JSON-состояния схемы 1.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="json">JSON схемы 1.</param>
    /// <param name="sandbox">Конфигурация песочницы или null.</param>
    public static QuestService FromJson(ulong worldSeed, string json, SandboxConfig? sandbox = null)
    {
        QuestSaveState state = QuestSaveState.FromJson(json);
        var service = new QuestService(state.WorldSeed == 0UL ? worldSeed : state.WorldSeed, sandbox);
        service.ImportSaveState(state);
        return service;
    }

    private bool HasCompletedDefinition(string definitionId, string exceptInstanceId)
    {
        for (int i = 0; i < Log.Entries.Count; i++)
        {
            QuestEntry entry = Log.Entries[i];
            if (entry.Status == QuestStatus.Completed
                && string.Equals(entry.DefinitionId, definitionId, StringComparison.Ordinal)
                && !string.Equals(entry.InstanceId, exceptInstanceId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasActiveCooldown(string definitionId, double simTime)
    {
        for (int i = 0; i < Log.Entries.Count; i++)
        {
            QuestEntry entry = Log.Entries[i];
            if (entry.Status == QuestStatus.Completed
                && string.Equals(entry.DefinitionId, definitionId, StringComparison.Ordinal)
                && entry.RepeatAvailableAtSimTime > simTime)
            {
                return true;
            }
        }

        return false;
    }

    private int FindOldestClosedIndex()
    {
        for (int i = 0; i < Log.Entries.Count; i++)
        {
            if (!Log.Entries[i].IsOpen)
            {
                return i;
            }
        }

        return -1;
    }

    private static string ObjectiveDescription(QuestEntry entry, string objectiveId)
    {
        QuestObjectiveDefinition? def = entry.Definition.FindObjective(objectiveId);
        return def?.Description ?? objectiveId;
    }

    private QuestChoiceDefinition? ResolveChoice(QuestEntry entry, string? choiceId, QuestContext? context, out QuestResult? failure)
    {
        failure = null;
        if (!entry.Definition.HasChoices)
        {
            return null;
        }

        QuestChoiceDefinition? choice = null;
        if (!string.IsNullOrEmpty(choiceId))
        {
            choice = entry.Definition.FindChoice(choiceId);
            if (choice is null)
            {
                failure = QuestResult.Fail("invalid-choice", "Неизвестный вариант выбора.", entry);
                return null;
            }
        }
        else
        {
            for (int i = 0; i < entry.Definition.Choices.Count; i++)
            {
                QuestChoiceDefinition candidate = entry.Definition.Choices[i];
                if (string.IsNullOrEmpty(candidate.RequiredFlag) || (context is not null && context.HasFlag(candidate.RequiredFlag)))
                {
                    choice = candidate;
                    break;
                }
            }

            if (choice is null)
            {
                failure = QuestResult.Fail("choice-required", "Нужно выбрать вариант при сдаче задания.", entry);
                return null;
            }
        }

        if (!string.IsNullOrEmpty(choice.RequiredFlag) && context is not null && !context.HasFlag(choice.RequiredFlag))
        {
            failure = QuestResult.Fail("choice-locked", "Этот вариант выбора недоступен.", entry);
            return null;
        }

        return choice;
    }

    private static void ApplyBaseReward(QuestReward? source, QuestRewardApplication target)
    {
        if (source is null)
        {
            return;
        }

        target.Credits += source.Credits;
        target.RelationDelta += source.RelationDelta;
        if (!string.IsNullOrEmpty(source.GiftId) && string.IsNullOrEmpty(target.GiftId))
        {
            target.GiftId = source.GiftId;
        }

        if (!string.IsNullOrEmpty(source.AchievementId) && string.IsNullOrEmpty(target.AchievementId))
        {
            target.AchievementId = source.AchievementId;
        }

        if (!string.IsNullOrEmpty(source.Title) && string.IsNullOrEmpty(target.Title))
        {
            target.Title = source.Title;
        }

        if (!string.IsNullOrEmpty(source.UnlockId) && string.IsNullOrEmpty(target.UnlockId))
        {
            target.UnlockId = source.UnlockId;
        }

        if (source.Items is not null)
        {
            for (int i = 0; i < source.Items.Count; i++)
            {
                target.Items.Add(source.Items[i].Clone());
            }
        }

        if (source.Reputation is not null)
        {
            for (int i = 0; i < source.Reputation.Count; i++)
            {
                target.Reputation.Add(source.Reputation[i].Clone());
            }
        }
    }

    private static void ApplyConsequence(QuestConsequence? consequence, QuestRewardApplication target)
    {
        if (consequence is null)
        {
            return;
        }

        target.Credits += consequence.CreditsDelta;
        target.RelationDelta += consequence.RelationDelta;
        target.ReligionDelta += consequence.ReligionDelta;
        if (!string.IsNullOrEmpty(consequence.MediaHeadline))
        {
            target.MediaHeadline = consequence.MediaHeadline;
        }

        if (!string.IsNullOrEmpty(consequence.DiaryEntry))
        {
            target.DiaryEntry = consequence.DiaryEntry;
        }

        if (!string.IsNullOrEmpty(consequence.Flag) && !target.Flags.Contains(consequence.Flag))
        {
            target.Flags.Add(consequence.Flag);
        }

        if (!string.IsNullOrEmpty(consequence.UnlockId))
        {
            target.UnlockId = consequence.UnlockId;
        }

        if (!string.IsNullOrEmpty(consequence.AchievementId))
        {
            target.AchievementId = consequence.AchievementId;
        }

        if (!string.IsNullOrEmpty(consequence.Title))
        {
            target.Title = consequence.Title;
        }

        if (!string.IsNullOrEmpty(consequence.NextQuestId))
        {
            target.NextQuestId = consequence.NextQuestId;
        }

        if (!string.IsNullOrEmpty(consequence.Summary))
        {
            target.Summary = consequence.Summary;
        }

        if (consequence.Reputation is not null)
        {
            for (int i = 0; i < consequence.Reputation.Count; i++)
            {
                target.Reputation.Add(consequence.Reputation[i].Clone());
            }
        }
    }

    /// <summary>Собирает данные штрафа определения в единый вид для провала и просрочки.</summary>
    /// <param name="source">Штраф определения или <see langword="null"/>.</param>
    /// <returns>Данные награды с отрицательными кредитами и остальными полями штрафа.</returns>
    private static QuestRewardApplication BuildPenaltyReward(QuestPenalty? source)
    {
        var reward = new QuestRewardApplication();
        QuestPenalty penalty = source ?? new QuestPenalty();
        reward.Credits = -penalty.Credits;
        reward.RelationDelta = penalty.RelationDelta;
        reward.WantedDelta = penalty.WantedDelta;
        if (penalty.Reputation is not null)
        {
            for (int i = 0; i < penalty.Reputation.Count; i++)
            {
                reward.Reputation.Add(penalty.Reputation[i].Clone());
            }
        }

        return reward;
    }

    private void FinalizeSandboxSuppression(QuestRewardApplication reward)
    {
        if (!IsSandboxIsolated)
        {
            return;
        }

        reward.SuppressedBySandbox = true;
        reward.Credits = 0;
        reward.Items.Clear();
        reward.Reputation.Clear();
        reward.RelationDelta = 0;
        reward.GiftId = string.Empty;
        reward.AchievementId = string.Empty;
        reward.Title = string.Empty;
        reward.UnlockId = string.Empty;
        reward.ReligionDelta = 0;
        reward.WantedDelta = 0;
    }

    private void AdvanceChainForQuest(QuestEntry entry, QuestChoiceDefinition? choice, QuestRewardApplication reward, double simTime)
    {
        QuestChainDefinition? chain = QuestChainCatalog.Get(entry.Definition.ChainId);
        if (chain is null)
        {
            return;
        }

        QuestChapterDefinition? chapter = null;
        for (int i = 0; i < chain.Chapters.Count; i++)
        {
            if (chain.Chapters[i].QuestIds.Contains(entry.DefinitionId))
            {
                chapter = chain.Chapters[i];
                break;
            }
        }

        if (chapter is null)
        {
            return;
        }

        QuestChainState? state = Log.FindChain(chain.Id);
        if (state is null)
        {
            state = new QuestChainState { ChainId = chain.Id, Started = true };
            if (chain.Chapters.Count > 0)
            {
                state.CurrentChapterIds.Add(chain.Chapters[0].Id);
            }

            Log.Chains.Add(state);
        }

        string branchId = choice?.BranchId ?? string.Empty;
        QuestChapterBranch? branch = null;
        if (!string.IsNullOrEmpty(branchId))
        {
            branch = chapter.Branches.Find(b => string.Equals(b.Id, branchId, StringComparison.Ordinal));
        }
        else if (choice is not null && !string.IsNullOrEmpty(choice.Id))
        {
            branch = chapter.Branches.Find(b => string.Equals(b.Id, choice.Id, StringComparison.Ordinal));
        }

        string choiceRecord = choice?.Id ?? branch?.Id ?? string.Empty;
        if (!string.IsNullOrEmpty(choiceRecord))
        {
            state.Choices.Add(new QuestChoiceRecord { ChapterId = chapter.Id, ChoiceId = choiceRecord, SimTime = simTime });
        }

        // Если выбор уже применён из определения задания, последствие ветки не дублируем:
        // ветка задаёт переход и (для явного ChooseChapterBranch) последствие.
        if (branch is not null && choice is null)
        {
            ApplyConsequence(branch.Consequence, reward);
        }

        string nextChapterId = branch?.NextChapterId ?? string.Empty;
        if (string.IsNullOrEmpty(nextChapterId) && branch is null && chapter.NextChapterIds.Count > 0)
        {
            nextChapterId = chapter.NextChapterIds[0];
        }

        CompleteChainChapter(state, chain, chapter, nextChapterId, reward);
    }

    private void CompleteChainChapter(
        QuestChainState state,
        QuestChainDefinition chain,
        QuestChapterDefinition chapter,
        string nextChapterId,
        QuestRewardApplication reward)
    {
        state.Started = true;
        state.CurrentChapterIds.Remove(chapter.Id);
        if (!state.CompletedChapterIds.Contains(chapter.Id))
        {
            state.CompletedChapterIds.Add(chapter.Id);
        }

        for (int i = 0; i < reward.Flags.Count; i++)
        {
            if (!state.Flags.Contains(reward.Flags[i]))
            {
                state.Flags.Add(reward.Flags[i]);
            }
        }

        string resolvedNext = nextChapterId;
        if (string.IsNullOrEmpty(resolvedNext) && chapter.Branches.Count == 0 && chapter.NextChapterIds.Count > 0)
        {
            resolvedNext = chapter.NextChapterIds[0];
        }

        if (!string.IsNullOrEmpty(resolvedNext))
        {
            QuestChapterDefinition? next = chain.FindChapter(resolvedNext);
            if (next is not null)
            {
                if (!state.CurrentChapterIds.Contains(next.Id))
                {
                    state.CurrentChapterIds.Add(next.Id);
                }

                if (string.IsNullOrEmpty(reward.NextQuestId) && next.QuestIds.Count > 0)
                {
                    reward.NextQuestId = next.QuestIds[0];
                }

                return;
            }
        }

        bool hasActiveBranches = chapter.Branches.Count > 0;
        if (!hasActiveBranches && chapter.NextChapterIds.Count == 0)
        {
            // Финал цепочки: без веток и без следующей главы.
        }
        else if (chapter.Branches.Count > 0 && string.IsNullOrEmpty(resolvedNext))
        {
            // Ветка без продолжения — финал.
        }

        if (state.CurrentChapterIds.Count == 0)
        {
            // Награда за всю цепочку выдаётся ровно один раз. Повторное прохождение финальной
            // главы возможно (журнал вытесняет закрытые записи, и «уникальное» задание снова
            // попадает в выдачу), но это не должно начислять 1500 кр за цепочку второй раз.
            bool firstCompletion = !state.Completed;
            state.Completed = true;
            if (firstCompletion)
            {
                ApplyBaseReward(chain.CompletionReward, reward);
            }
        }
    }
}
