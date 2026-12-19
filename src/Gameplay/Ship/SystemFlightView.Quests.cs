using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Quests;
using DarkSpace.UI.Gameplay.Quests;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Проводка журнала заданий в полёте и паузе: панель поверх HUD, горячая клавиша F3,
/// HUD-плашка с текущей отслеживаемой целью и пункт «Журнал заданий» в меню паузы.
/// </summary>
/// <remarks>
/// <para>
/// Панель — представление: она поднимает события, а этот partial вызывает <see cref="QuestRuntime"/>
/// (ядро + банк наград из <c>GameContext</c>) и обновляет журнал. Пока журнал открыт,
/// <see cref="AnyModalOpen"/> возвращает <see langword="true"/>, поэтому полётный ввод и
/// симуляция тикают без команд игрока (как у рынка/карты), но время идёт.
/// </para>
/// <para>
/// Пункт паузы нужен для геймпада/мыши: он закрывает паузу и открывает тот же журнал,
/// что и F3 — без второй копии логики открытия.
/// </para>
/// </remarks>
public partial class SystemFlightView
{
    private QuestRuntime? _questRuntime;
    private QuestJournalPanel _questJournal = null!;
    private QuestHudPrompt _questHud = null!;
    private QuestJournalHotkey _questHotkey = null!;

    /// <summary>Журнал заданий открыт в полёте (для тестов/интеграторов).</summary>
    public bool IsQuestJournalOpen => _questJournal is not null && _questJournal.IsOpen;

    /// <summary>Рантайм заданий полёта (общий с хабом станции).</summary>
    public QuestRuntime? QuestRuntime => _questRuntime;

    private void SetupQuestUi()
    {
        _questRuntime = QuestRuntimeHost.Ensure(_worldSeed);

        _questJournal = new QuestJournalPanel { Name = "QuestJournal", Visible = false };
        _hudLayer.AddChild(_questJournal);
        _questJournal.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _questJournal.AcceptRequested += OnFlightQuestAcceptRequested;
        _questJournal.TrackRequested += OnFlightQuestTrackRequested;
        _questJournal.AbandonRequested += OnFlightQuestAbandonRequested;
        _questJournal.ReturnToNpcRequested += OnFlightQuestReturnRequested;
        _questJournal.Closed += OnFlightQuestJournalClosed;

        _questHud = new QuestHudPrompt { Name = "QuestHudPrompt", Placement = QuestHudPlacement.Flight };
        _hudFrame.AddChild(_questHud);
        _questHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _questHud.Attach(_questRuntime);
        _questHud.CanShow = CanShowFlightQuestHud;
        _questHud.SimTimeProvider = () => LatestSnapshot?.SimTime ?? 0.0;

        _questHotkey = new QuestJournalHotkey
        {
            Name = "QuestJournalHotkey",
            CanToggle = CanToggleFlightQuestJournal,
            IsOpen = () => _questJournal.IsOpen,
            Toggle = ToggleFlightQuestJournal,
        };
        _hudLayer.AddChild(_questHotkey);

        _pauseMenu.QuestJournalRequested += OnPauseQuestJournalRequested;
    }

    private bool CanShowFlightQuestHud()
        => !_leaving
            && !_summaryOpen
            && !_pauseOpen
            && !_photoOpen
            && !_dockedHubOpen
            && !_netDisconnected
            && !AnyModalOpen();

    private bool CanToggleFlightQuestJournal()
    {
        if (_questJournal.IsOpen)
        {
            return true;
        }

        return !_leaving
            && !_warp.IsTransitioning
            && !_summaryOpen
            && !_pauseOpen
            && !_photoOpen
            && !_dockedHubOpen
            && !_netDisconnected
            && !ShipInteriorOpen
            && !AnyModalOpen();
    }

    private void ToggleFlightQuestJournal()
    {
        if (_questJournal.IsOpen)
        {
            _questJournal.Close();
            return;
        }

        OpenFlightQuestJournal();
    }

    /// <summary>Открывает журнал заданий в полёте (то же, что F3 или пункт паузы).</summary>
    /// <returns><see langword="true"/>, если журнал открыт.</returns>
    public bool OpenFlightQuestJournal()
    {
        if (!CanToggleFlightQuestJournal())
        {
            return false;
        }

        QuestRuntime runtime = _questRuntime ??= QuestRuntimeHost.Ensure(_worldSeed);
        runtime.AdvanceTime(LatestSnapshot?.SimTime ?? 0.0);
        runtime.OpenJournal();
        _questJournal.Open(runtime.Log, runtime.SimTime);
        SyncHudOverlayPolicy();
        return _questJournal.IsOpen;
    }

    /// <summary>Закрывает журнал заданий в полёте, если он открыт.</summary>
    public void CloseFlightQuestJournal()
    {
        if (_questJournal is not null && _questJournal.IsOpen)
        {
            _questJournal.Close();
        }
    }

    private void OnFlightQuestJournalClosed()
    {
        _questRuntime?.CloseJournal();
        SyncHudOverlayPolicy();
    }

    private void OnPauseQuestJournalRequested()
    {
        ClosePauseMenu();
        OpenFlightQuestJournal();
    }

    private void OnFlightQuestAcceptRequested(QuestEntry entry)
    {
        QuestRuntime runtime = _questRuntime ??= QuestRuntimeHost.Ensure(_worldSeed);
        QuestResult result = runtime.Accept(entry.InstanceId);
        _questJournal.SetNotice(result.Message, warning: !result.Success);
    }

    private void OnFlightQuestTrackRequested(QuestEntry entry)
    {
        QuestRuntime runtime = _questRuntime ??= QuestRuntimeHost.Ensure(_worldSeed);
        QuestResult result = runtime.Track(entry.InstanceId);
        _questJournal.SetNotice(result.Message, warning: !result.Success);
    }

    private void OnFlightQuestAbandonRequested(QuestEntry entry)
    {
        QuestRuntime runtime = _questRuntime ??= QuestRuntimeHost.Ensure(_worldSeed);
        QuestResult result = runtime.Abandon(entry.InstanceId);
        _questJournal.SetNotice(result.Message, warning: !result.Success);
    }

    private void OnFlightQuestReturnRequested(QuestEntry entry, string choiceId)
    {
        QuestRuntime runtime = _questRuntime ??= QuestRuntimeHost.Ensure(_worldSeed);
        QuestResult result = runtime.ReturnToNpc(entry.InstanceId, choiceId);
        string notice = string.IsNullOrEmpty(result.NpcReply) ? result.Message : result.NpcReply;
        _questJournal.SetNotice(notice, warning: !result.Success);
        if (result.Reward is { IsEmpty: false })
        {
            AudioDirector.PlayUi(UiCue.Confirm, -4f);
        }
    }
}