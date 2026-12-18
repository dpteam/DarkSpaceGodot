using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Labs;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

// Интеграция научных лабораторий в свободный хаб станции: видимая стойка «НАУЧНЫЙ ПОСТ» в зале
// (см. StationHubView.Labs.cs) открывает модальную панель LabMinigamePanel. Сессии идут на
// детерминированном фиксированном шаге 30 Гц (LabConstants.FixedDeltaSeconds), результаты
// применяются один раз через LabTerminalBridge и сохраняются в user://laboratories.json.
public sealed partial class StationHubController
{
    private const string LabLogCategory = "StationHubLabs";

    private LabMinigamePanel _labs = null!;
    private LabTerminalBridge _labBridge = null!;
    private string _labBanner = string.Empty;
    private bool _labTornDown;

    /// <summary>Открыта ли панель научных лабораторий (модалка поверх хаба).</summary>
    public bool IsLabPanelOpen => _labs is not null && _labs.IsOpen;

    /// <summary>Мост лабораторий: состояние, история результатов, очки исследований и кредиты.</summary>
    public LabTerminalBridge LabBridge => _labBridge;

    /// <summary>
    /// Создаёт панель лабораторий и подключает её к хабу. В предрейсовом хабе награды в кредитах
    /// зачисляются в кошелёк <see cref="GameContext"/>; в доке кредиты принадлежат симуляции,
    /// поэтому там только показываются в отчёте, а очки/чертежи всё равно сохраняются.
    /// </summary>
    private void SetupLabTerminal()
    {
        _labBridge = _dockedMode
            ? LabTerminalStore.Load(_worldSeed)
            : LabTerminalStore.Load(_worldSeed, AddHubCredits);

        // Панель получает тот же LabService, что и мост: очки, открытия и история не расходятся.
        _labs = new LabMinigamePanel(_labBridge.Service) { Name = "HubLabs" };
        _uiLayer.AddChild(_labs);
        _labs.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _labs.Visible = false;
        _labs.Closed += OnLabPanelClosed;
        _labs.SessionCompleted += OnLabSessionCompleted;
        Log.Info(LabLogCategory, $"Терминал лабораторий готов: история {_labBridge.HistoryCount}, очки {_labBridge.Service.State.TotalResearchPoints}.");
    }

    private static bool AddHubCredits(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return false;
        }

        GameContext.AddHubCredits(amount);
        return true;
    }

    /// <summary>Отписывает панель от событий и сохраняет состояние лабораторий (идемпотентно).</summary>
    private void DisposeLabTerminal()
    {
        if (_labTornDown || _labs is null)
        {
            return;
        }

        _labTornDown = true;
        _labs.Closed -= OnLabPanelClosed;
        _labs.SessionCompleted -= OnLabSessionCompleted;

        // Незавершённый эксперимент не сохраняем: панель умеет только начать сессию заново,
        // поэтому «зависший» снимок в файле был бы мёртвым грузом.
        if (_labBridge.Service.ActiveSession is not null)
        {
            _labBridge.Service.AbortActiveSession();
            Log.Info(LabLogCategory, "Незавершённая сессия лаборатории прервана при закрытии хаба.");
        }

        LabTerminalStore.Save(_labBridge);
    }

    /// <summary>
    /// Пробует открыть панель лабораторий по интерактивной точке хаба.
    /// </summary>
    /// <param name="item">Сработавшая точка взаимодействия.</param>
    /// <returns><see langword="true"/>, если точка — научный терминал (обработана здесь).</returns>
    private bool TryOpenLabTerminal(HubInteractable item)
    {
        if (!string.Equals(item.Id, StationHubView.ScienceTerminalId, StringComparison.Ordinal))
        {
            return false;
        }

        OpenLabTerminal();
        return true;
    }

    private void OpenLabTerminal()
    {
        if (_disposed || _labs is null || _labs.IsOpen
            || _dialogue.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _saveSlots.IsOpen || _megaMap.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _labBridge.Open();
        _labs.Open();
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnLabPanelClosed()
    {
        if (_disposed)
        {
            return;
        }

        _labBridge.Close();
        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying && !_hub.IsLaunching)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        LabTerminalStore.Save(_labBridge);
        if (_labBanner.Length > 0)
        {
            // Тост показываем после закрытия панели: во время модалки HUD хаба скрыт.
            _hub.ShowBanner(_labBanner);
            _labBanner = string.Empty;
        }

        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnLabSessionCompleted(LabResult result)
    {
        if (_disposed)
        {
            return;
        }

        LabRewardApplication? application = _labBridge.ApplyResult(result);
        if (application is null)
        {
            return;
        }

        LabTerminalStore.Save(_labBridge);
        _labBanner = "НАУКА · " + LabTerminalBridge.FormatApplication(application);
        AudioDirector.PlayUi(application.Outcome == LabOutcome.Success ? UiCue.Confirm : UiCue.Click, -3f);
        Log.Info(
            LabLogCategory,
            $"{LabTerminalBridge.FormatApplication(application)}; впервые: {application.Applied}; "
            + $"кредиты зачислены: {application.CreditsApplied} ({application.Credits:0}); "
            + $"чертежи: {application.Blueprints.Count}; история: {_labBridge.HistoryCount}.");
    }
}