using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Law;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Уровни розыска Phase 1: локальная сессия розыска, HUD-индикатор, отказы в стыковке,
// предупреждения патруля/охраны, экран «Розыск» в паузе и аддитивное сохранение.
// Симуляция, снимок, digest и golden не меняются: розыск — presentation-состояние сессии.
public partial class SystemFlightView
{
    private const double WantedHudRefreshSeconds = 0.25;
    private const int WantedDockRefusalLevel = 3;
    private const int WantedGuardWarningLevel = 2;

    private WantedSession? _wantedSession;
    private WantedUiModel? _wantedModel;
    private string? _wantedRestoreJson;
    private double _wantedHudTimer;
    private PauseMenuPanel? _wantedHookedPanel;

    /// <summary>Локальная сессия розыска текущего рейса (создаётся один раз на сцену полёта).</summary>
    public WantedSession? Wanted => _wantedSession;

    /// <summary>
    /// Создаёт (или восстанавливает из профиля) локальную сессию розыска. Вызывается из
    /// <c>_Ready</c> после выбора системы, чтобы юрисдикция соответствовала стартовой системе.
    /// </summary>
    private void InitializeWanted()
    {
        try
        {
            GameSession session = GameContext.GetOrCreate();
            _wantedRestoreJson ??= session.InitialWantedJson;
        }
        catch (Exception ex)
        {
            Log.Warning("SystemFlightView", $"Профиль для розыска недоступен: {ex.Message}");
        }

        if (WantedSession.TryRestore(_wantedRestoreJson, _galaxyIndex, _systemIndex, out WantedSession? restored)
            && restored is not null)
        {
            _wantedSession = restored;
            Log.Info("SystemFlightView",
                $"Розыск восстановлен: уровень {restored.Level}, юрисдикция {restored.Jurisdiction}.");
        }
        else
        {
            _wantedSession = WantedSession.Create(_worldSeed, _galaxyIndex, _systemIndex);
            Log.Info("SystemFlightView",
                $"Розыск создан: юрисдикция {_wantedSession.Jurisdiction}, сид {_worldSeed}.");
        }

        _wantedModel = _wantedSession.Describe();
        _wantedHudTimer = 0.0;
    }

    /// <summary>Сбрасывает локальный розыск (новая смена/«Ещё рейс»): он не наследуется между рейсами.</summary>
    private void ResetWantedForNewRun()
    {
        _wantedSession = WantedSession.Create(_worldSeed, _galaxyIndex, _systemIndex);
        _wantedModel = null;
        _wantedHudTimer = 0.0;
        if (_runHud is not null)
        {
            _runHud.Wanted = null;
        }
    }

    /// <summary>
    /// Продвигает часы розыска игровыми секундами и разбирает уведомления (рост/затухание/скан).
    /// </summary>
    /// <param name="delta">Реальный шаг кадра, с.</param>
    private void AdvanceWanted(double delta)
    {
        if (_wantedSession is null)
        {
            return;
        }

        _wantedSession.Advance(delta);
        if (_wantedSession.TryConsumeScan(out string scanMessage))
        {
            ShowMessage(scanMessage.ToUpperInvariant());
        }

        DrainWantedNotices();
    }

    private void DrainWantedNotices()
    {
        if (_wantedSession is null)
        {
            return;
        }

        var notices = _wantedSession.DrainNotices();
        if (notices.Count == 0)
        {
            return;
        }

        string last = string.Empty;
        for (int i = 0; i < notices.Count; i++)
        {
            WantedSessionNotice notice = notices[i];
            NoticeKind kind = notice.Kind switch
            {
                WantedNoticeKind.Good => NoticeKind.Success,
                WantedNoticeKind.Warning => NoticeKind.Warning,
                WantedNoticeKind.Danger => NoticeKind.Danger,
                _ => NoticeKind.Info,
            };
            _runHud.PushLocalToast(kind, notice.Text);
            last = notice.Text;
            AnnounceTts(
                "wanted",
                notice.Text,
                kind == NoticeKind.Danger ? TtsPriority.Critical : TtsPriority.Important,
                TtsCategory.Wanted);
        }

        if (last.Length > 0)
        {
            ShowMessage(last.ToUpperInvariant());
        }

        WantedChanged();
        Log.Info("SystemFlightView", $"Розыск: уровень {_wantedSession.Level}, событий {notices.Count}.");
    }

    /// <summary>Пересчитывает модель и будит HUD/панель после изменения розыска.</summary>
    private void WantedChanged()
    {
        _wantedHudTimer = 0.0;
        _wantedModel = _wantedSession?.Describe();
        if (_runHud is not null)
        {
            _runHud.Wanted = RunHudOverlay.WantedBadge.FromModel(_wantedModel);
        }

        if (_wantedHookedPanel is not null && GodotObject.IsInstanceValid(_wantedHookedPanel))
        {
            _wantedHookedPanel.RefreshWanted();
        }
    }

    /// <summary>Обновляет индикатор розыска в полётном HUD (не чаще четырёх раз в секунду).</summary>
    /// <param name="delta">Реальный шаг кадра, с.</param>
    private void UpdateWantedHud(double delta)
    {
        if (_wantedSession is null)
        {
            return;
        }

        _wantedHudTimer -= delta;
        if (_wantedHudTimer > 0.0)
        {
            return;
        }

        _wantedHudTimer = WantedHudRefreshSeconds;
        _wantedModel = _wantedSession.Describe();
        _runHud.Wanted = RunHudOverlay.WantedBadge.FromModel(_wantedModel);
    }

    /// <summary>Строка розыска для статуса хаба станции («Розыск 2/5 · В розыске»).</summary>
    private string? WantedHubLine() => _wantedModel?.HubLine;

    /// <summary>
    /// Проверяет розыск перед стыковкой: при уровне 3+ станция закрывает док.
    /// </summary>
    /// <param name="latest">Актуальный снимок (нужен для названия станции и кредитов).</param>
    /// <returns><see langword="true"/>, если стыковку можно продолжать.</returns>
    private bool PassWantedDockGate(SimulationSnapshot? latest)
    {
        if (_wantedSession is null || latest is null)
        {
            return true;
        }

        _wantedSession.Credits = (long)Math.Max(0.0, latest.Credits);
        _wantedSession.SetContext(latest.DockedStation, latest.StationName);
        if (_wantedSession.CheckDocking(out _))
        {
            return true;
        }

        // Сначала разбираем уведомления (тост с полной причиной), затем строка цели HUD получает
        // короткий отказ: длинный текст не влезает в одну строку и перекрывал бы статус полёта.
        DrainWantedNotices();
        ShowMessage(WantedUiPolicy.ShortDockRefusal(_wantedSession.Law.GetResponsePlan(), _wantedSession.Law.Config.MaxLevel));
        AudioDirector.PlayUi(UiCue.Denied);
        return false;
    }

    /// <summary>
    /// Реакция мира после правонарушения: в доке — охрана/предупреждение/штраф, в полёте — погоня.
    /// </summary>
    private void ApplyWantedWorldReaction()
    {
        if (_wantedSession is null || _wantedModel is null)
        {
            return;
        }

        WantedUiModel model = _wantedModel;
        if (!model.HasWanted)
        {
            return;
        }

        if (_dockedHubOpen && model.Level >= WantedGuardWarningLevel)
        {
            string warning = model.Level >= WantedDockRefusalLevel
                ? "ОХРАНА: док закрыт. Вас просят покинуть станцию, иначе — задержание."
                : "ОХРАНА: " + model.HubLine + ". Ещё одно нарушение — и док закроют.";
            _runHud.PushLocalToast(NoticeKind.Warning, warning);
            ShowMessage(warning.ToUpperInvariant());
        }

        if (!_dockedHubOpen && model.Chase)
        {
            string chase = "ПАТРУЛЬ НАЧАЛ ПОГОНЮ: " + model.HudLine + " · " + model.FineLabel;
            _runHud.PushLocalToast(NoticeKind.Danger, chase);
            ShowMessage(chase.ToUpperInvariant());
        }
    }

    /// <summary>Подключает экран «Розыск» к панели паузы (подписки — один раз на панель).</summary>
    /// <param name="panel">Панель паузы (полётная или докового хаба).</param>
    private void BindWantedToPause(PauseMenuPanel? panel)
    {
        if (panel is null)
        {
            return;
        }

        if (!ReferenceEquals(_wantedHookedPanel, panel))
        {
            if (_wantedHookedPanel is not null && GodotObject.IsInstanceValid(_wantedHookedPanel))
            {
                _wantedHookedPanel.WantedResetRequested -= OnWantedResetRequested;
                _wantedHookedPanel.WantedActionRequested -= OnWantedActionRequested;
            }

            _wantedHookedPanel = panel;
            panel.WantedResetRequested += OnWantedResetRequested;
            panel.WantedActionRequested += OnWantedActionRequested;
        }

        panel.Wanted = _wantedSession;
        panel.WantedDemosEnabled = _netMode == NetSessionMode.Off;
        panel.RefreshWanted();
    }

    private void OnWantedResetRequested(WantedResetMethod method)
    {
        if (_wantedSession is null)
        {
            return;
        }

        FactionId? amnestyFaction = null;
        WantedResetResult result = _wantedSession.TryReset(method, amnestyFaction);
        AudioDirector.PlayUi(result.Status == WantedResetStatus.Applied ? UiCue.Confirm : UiCue.Denied);
        WantedChanged();
        DrainWantedNotices();
        if (result.Status is WantedResetStatus.Applied or WantedResetStatus.Failed)
        {
            ShowMessage(result.Message.ToUpperInvariant());
        }

        Log.Info("SystemFlightView",
            $"Розыск: попытка «{method}» → {result.Status}, уровень {result.LevelBefore}→{result.LevelAfter}.");
    }

    private void OnWantedActionRequested(WantedPlayerAction action)
    {
        if (_wantedSession is null)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
        bool docked = latest?.DockedStation ?? false;
        _wantedSession.Credits = (long)Math.Max(0.0, latest?.Credits ?? 0.0);
        _wantedSession.SetContext(docked, latest?.StationName);
        if (action != WantedPlayerAction.PiracyAttack)
        {
            _wantedSession.InHideout = false;
        }

        WantedIncidentResult incident = _wantedSession.ReportPlayerAction(action);
        AudioDirector.PlayUi(incident.NewLevel > incident.PreviousLevel ? UiCue.Denied : UiCue.Click, -2f);
        WantedChanged();
        DrainWantedNotices();
        ApplyWantedWorldReaction();
        Log.Info("SystemFlightView",
            $"Розыск (демо-действие {action}): {incident.Status}, уровень {incident.PreviousLevel}→{incident.NewLevel}.");
    }

    /// <summary>
    /// Сохраняет розыск в профиль аддитивным блоком <c>SaveGame.Wanted</c> (JSON сессии).
    /// Вызывается при автосохранении вылазки и при явном выходе.
    /// </summary>
    private string? CaptureWantedJson()
    {
        if (_wantedSession is null)
        {
            return null;
        }

        try
        {
            return _wantedSession.CaptureJson();
        }
        catch (Exception ex)
        {
            Log.Warning("SystemFlightView", $"Не удалось сериализовать розыск: {ex.Message}");
            return null;
        }
    }
}
