using System;
using System.Collections.Generic;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Quests;

/// <summary>
/// Интеграционный адаптер заданий: связывает чистый <see cref="QuestService"/> с панелями журнала,
/// панелью личного поручения и хостом (хаб станции, полёт, пауза), поднимая события для HUD.
/// </summary>
/// <remarks>
/// <para>
/// Слой не зависит от движка и не рисует UI. Хост передаёт игровое время через
/// <see cref="AdvanceTime"/>, вызывает <see cref="OpenJournal"/>/<see cref="CloseJournal"/>
/// и операции принятия/отказа/отслеживания/сдачи; адаптер обновляет журнал, применяет
/// награды в <see cref="RewardSink"/> и сообщает о результате событием <see cref="ResultApplied"/>.
/// Так сохраняется правило «UI шлёт интенты, мир решает»: панели лишь поднимают события,
/// а состояние меняет этот адаптер поверх детерминированного ядра.
/// </para>
/// <para>
/// Время передаётся явно и только растёт: <see cref="AdvanceTime"/> тикает <see cref="QuestService.Tick"/>
/// (сроки), поэтому просроченные задания закрываются в том же детерминированном порядке.
/// </para>
/// </remarks>
public sealed class QuestRuntime
{
    private readonly QuestDialogAdapter _dialog;

    /// <summary>Создаёт адаптер заданий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="sandbox">Конфигурация песочницы или <see langword="null"/>.</param>
    /// <param name="rewardSink">Приёмник наград; <see langword="null"/> — награды только логируются событиями.</param>
    public QuestRuntime(ulong worldSeed, SandboxConfig? sandbox = null, IQuestRewardSink? rewardSink = null)
    {
        Service = new QuestService(worldSeed, sandbox);
        _dialog = new QuestDialogAdapter(Service);
        RewardSink = rewardSink;
    }

    /// <summary>Сервис заданий (журнал, принятие, прогресс, сдача).</summary>
    public QuestService Service { get; }

    /// <summary>Адаптер диалога NPC (личные поручения).</summary>
    public QuestDialogAdapter Dialog => _dialog;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed => Service.WorldSeed;

    /// <summary>Журнал заданий для панели.</summary>
    public QuestLog Log => Service.Log;

    /// <summary>Приёмник наград (банк/живые системы).</summary>
    public IQuestRewardSink? RewardSink { get; set; }

    /// <summary>Контекст игрока для проверки требований и флагов выбора.</summary>
    public QuestContext? Context { get; set; }

    /// <summary>Применять награды автоматически при результате с <see cref="QuestResult.Reward"/>.</summary>
    public bool AutoApplyRewards { get; set; } = true;

    /// <summary>Текущее игровое время адаптера, с.</summary>
    public double SimTime { get; private set; }

    /// <summary>Журнал открыт хостом.</summary>
    public bool IsJournalOpen { get; private set; }

    /// <summary>Текущее предложение личного поручения (для повторного открытия панели).</summary>
    public QuestOffer? PendingOffer { get; private set; }

    /// <summary>Последний результат операции (сообщение/код для HUD).</summary>
    public QuestResult? LastResult { get; private set; }

    /// <summary>Последняя запись журнала, к которой относится операция.</summary>
    public QuestEntry? LastEntry => LastResult?.Entry;

    /// <summary>Строка уведомления для панели/HUD.</summary>
    public string LastNotice { get; private set; } = string.Empty;

    /// <summary>Счётчик изменений журнала/состояния (для ленивой перерисовки).</summary>
    public int Revision { get; private set; }

    /// <summary>Журнал открыт.</summary>
    public event Action? JournalOpened;

    /// <summary>Журнал закрыт.</summary>
    public event Action? JournalClosed;

    /// <summary>Любое изменение журнала/состояния (открытие, операция, тик сроков).</summary>
    public event Action? Changed;

    /// <summary>Результат операции задания (код, сообщение, награда, запись).</summary>
    public event Action<QuestResult>? ResultApplied;

    /// <summary>Награда/последствие применены в <see cref="RewardSink"/>.</summary>
    public event Action<QuestRewardApplication>? RewardApplied;

    /// <summary>Сколько заданий сейчас активно (для компактной плашки HUD).</summary>
    public int ActiveCount => CountEntries(active: true, tracked: false, offered: false);

    /// <summary>Сколько активных заданий отслеживается (для компактной плашки HUD).</summary>
    public int TrackedCount => CountEntries(active: false, tracked: true, offered: false);

    /// <summary>Сколько заданий доступно/отложено и ждёт решения игрока.</summary>
    public int OfferedCount => CountEntries(active: false, tracked: false, offered: true);

    /// <summary>Строка состояния журнала для HUD: активных, отслеживаемых и доступных заданий.</summary>
    public string BuildJournalSummary()
    {
        int active = ActiveCount;
        int tracked = TrackedCount;
        int offered = OfferedCount;

        string summary = "АКТИВНЫХ " + active.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " · ОТСЛЕЖИВАЕТСЯ " + tracked.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " / " + QuestLimits.MaxTracked.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (offered > 0)
        {
            summary += " · ДОСТУПНО " + offered.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return summary;
    }

    private int CountEntries(bool active, bool tracked, bool offered)
    {
        int count = 0;
        QuestLog log = Service.Log;
        for (int i = 0; i < log.Entries.Count; i++)
        {
            QuestEntry entry = log.Entries[i];
            if (active && entry.IsActive)
            {
                count++;
            }

            if (tracked && entry.Tracked && entry.IsActive)
            {
                count++;
            }

            if (offered && entry.Status is QuestStatus.Offered or QuestStatus.Deferred)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Первая отслеживаемая метка для HUD или <see langword="null"/>.</summary>
    public QuestWaypoint? TrackedWaypoint()
    {
        List<QuestWaypoint> waypoints = Service.GetTrackedWaypoints();
        return waypoints.Count > 0 ? waypoints[0] : null;
    }

    /// <summary>
    /// Остаток срока первого отслеживаемого активного задания для HUD или 0, если срока нет.
    /// </summary>
    /// <returns>Секунды до истечения (не отрицательные); 0 — задание без срока либо просрочено.</returns>
    public double TrackedDeadlineRemaining()
    {
        QuestLog log = Service.Log;
        for (int i = 0; i < log.Entries.Count; i++)
        {
            QuestEntry entry = log.Entries[i];
            if (entry.Tracked && entry.IsActive && entry.DeadlineSimTime > 0.0)
            {
                return Math.Max(0.0, entry.DeadlineSimTime - SimTime);
            }
        }

        return 0.0;
    }

    /// <summary>
    /// Продвигает игровое время и закрывает просроченные задания (детерминированный порядок журнала).
    /// </summary>
    /// <param name="simTime">Игровое время, с.</param>
    /// <returns>Результаты по истёкшим заданиям.</returns>
    public List<QuestResult> AdvanceTime(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime <= SimTime)
        {
            return new List<QuestResult>();
        }

        SimTime = simTime;
        List<QuestResult> results = Service.Tick(SimTime);
        for (int i = 0; i < results.Count; i++)
        {
            Publish(results[i]);
        }

        Changed?.Invoke();
        return results;
    }

    /// <summary>Открывает журнал заданий.</summary>
    /// <param name="notice">Необязательная строка уведомления.</param>
    public void OpenJournal(string? notice = null)
    {
        if (!string.IsNullOrEmpty(notice))
        {
            LastNotice = notice;
        }

        if (IsJournalOpen)
        {
            Changed?.Invoke();
            return;
        }

        IsJournalOpen = true;
        Revision++;
        JournalOpened?.Invoke();
        Changed?.Invoke();
    }

    /// <summary>Закрывает журнал заданий.</summary>
    public void CloseJournal()
    {
        if (!IsJournalOpen)
        {
            return;
        }

        IsJournalOpen = false;
        Revision++;
        JournalClosed?.Invoke();
        Changed?.Invoke();
    }

    /// <summary>Переключает журнал (горячая клавиша/кнопка).</summary>
    /// <returns><see langword="true"/>, если журнал открыт после вызова.</returns>
    public bool ToggleJournal()
    {
        if (IsJournalOpen)
        {
            CloseJournal();
            return false;
        }

        OpenJournal();
        return true;
    }

    /// <summary>Добавляет предложение в журнал.</summary>
    /// <param name="offer">Предложение задания.</param>
    public QuestResult Offer(QuestOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        PendingOffer = offer.Clone();
        QuestResult result = _dialog.Offer(offer, SimTime);
        Publish(result);
        return result;
    }

    /// <summary>Принимает предложение (при необходимости сначала добавляет его в журнал).</summary>
    /// <param name="offer">Предложение задания.</param>
    public QuestResult AcceptOffer(QuestOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        QuestResult result = _dialog.Accept(offer, SimTime, Context);
        if (result.Success)
        {
            PendingOffer = null;
        }

        Publish(result);
        return result;
    }

    /// <summary>Отклоняет предложение (при необходимости сначала добавляет его в журнал).</summary>
    /// <param name="offer">Предложение задания.</param>
    public QuestResult DeclineOffer(QuestOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        QuestResult result = _dialog.Decline(offer, SimTime);
        PendingOffer = null;
        Publish(result);
        return result;
    }

    /// <summary>Принимает доступное/отложенное задание из журнала.</summary>
    /// <param name="instanceId">Id записи.</param>
    public QuestResult Accept(string instanceId)
    {
        QuestResult result = Service.Accept(instanceId, SimTime, Context);
        Publish(result);
        return result;
    }

    /// <summary>Отклоняет доступное/отложенное задание.</summary>
    /// <param name="instanceId">Id записи.</param>
    public QuestResult Decline(string instanceId)
    {
        QuestResult result = Service.Decline(instanceId, SimTime);
        Publish(result);
        return result;
    }

    /// <summary>Переключает отслеживание активного задания.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="tracked">Желаемое состояние; <see langword="null"/> — переключить.</param>
    public QuestResult Track(string instanceId, bool? tracked = null)
    {
        QuestResult result = Service.Track(instanceId, tracked);
        Publish(result);
        return result;
    }

    /// <summary>Отказывается от задания (для предложения — равносильно отказу).</summary>
    /// <param name="instanceId">Id записи.</param>
    public QuestResult Abandon(string instanceId)
    {
        QuestResult result = Service.Abandon(instanceId, SimTime);
        if (result.Entry is { Status: QuestStatus.Declined })
        {
            PendingOffer = null;
        }

        Publish(result);
        return result;
    }

    /// <summary>Возвращает отчёт NPC и завершает задание (с выбором при сдаче).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="choiceId">Выбранный вариант или пустая строка.</param>
    public QuestResult ReturnToNpc(string instanceId, string? choiceId = null)
    {
        QuestResult result = Service.ReturnToNpc(instanceId, SimTime, choiceId, Context);
        Publish(result);
        return result;
    }

    /// <summary>Завершает задание без привязки к NPC.</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="choiceId">Выбранный вариант или пустая строка.</param>
    public QuestResult Complete(string instanceId, string? choiceId = null)
    {
        QuestResult result = Service.Complete(instanceId, SimTime, choiceId, Context);
        Publish(result);
        return result;
    }

    /// <summary>Продвигает цель задания (хук мира: посещение, добыча, доставка).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="objectiveId">Id цели (пусто — поиск по <paramref name="targetId"/>).</param>
    /// <param name="amount">Прибавка (положительная).</param>
    /// <param name="targetId">Необязательный id цели/места.</param>
    public QuestResult Advance(string instanceId, string objectiveId, int amount, string? targetId = null)
    {
        QuestResult result = Service.Advance(instanceId, objectiveId, amount, SimTime, targetId);
        Publish(result);
        return result;
    }

    /// <summary>Продвигает первую незавершённую цель нужного типа (хук мира).</summary>
    /// <param name="instanceId">Id записи.</param>
    /// <param name="kind">Тип цели.</param>
    /// <param name="amount">Прибавка.</param>
    /// <param name="targetId">Необязательный id цели/места.</param>
    public QuestResult AdvanceKind(string instanceId, QuestObjectiveKind kind, int amount, string? targetId = null)
    {
        QuestResult result = Service.AdvanceKind(instanceId, kind, amount, SimTime, targetId);
        Publish(result);
        return result;
    }

    /// <summary>Экспорт журнала в сохраняемое состояние схемы 1.</summary>
    public QuestSaveState ExportSaveState() => Service.ExportSaveState();

    /// <summary>Заменяет журнал состоянием схемы 1 (загрузка/тесты).</summary>
    /// <param name="state">Состояние журнала.</param>
    public void ImportSaveState(QuestSaveState state)
    {
        Service.ImportSaveState(state);
        SimTime = Math.Max(SimTime, Service.Log.SimTime);
        Revision++;
        Changed?.Invoke();
    }

    private void Publish(QuestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        LastResult = result;
        LastNotice = result.Message;
        Revision++;
        ApplyReward(result);
        ResultApplied?.Invoke(result);
        Changed?.Invoke();
    }

    private void ApplyReward(QuestResult result)
    {
        QuestRewardApplication? reward = result.Reward;
        if (!AutoApplyRewards || reward is null || reward.IsEmpty)
        {
            return;
        }

        RewardSink?.Apply(reward);
        RewardApplied?.Invoke(reward);
    }
}