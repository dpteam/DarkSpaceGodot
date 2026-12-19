using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Интеграция планет-сирот (планемо) в полёт: детерминированная сессия по сиду мира,
// маркеры на карте системы, блипы сканера, скан по Z и заявка находки по F в том же мире.
// Снимок симуляции, сеть и golden не меняются: открытия живут в PlanemoSession.PlanemoJournal.
public partial class SystemFlightView
{
    private PlanemoSession _planemoSession = new();
    private bool _planemoScanHeld;

    /// <summary>
    /// Создаёт сессию планет-сирот для текущего мира. Вызывается после
    /// <c>BuildScene</c>, когда известны мировой сид и модель системы.
    /// </summary>
    private void SetupPlanemos()
    {
        _planemoSession = new PlanemoSession();
        _planemoSession.Reset(_worldSeed);
        ReloadPlanemosForCurrentSystem();
    }

    /// <summary>
    /// Пересчитывает планеты-сироты под текущую систему. Журнал открытий мира сохраняется,
    /// поэтому уже найденные объекты не «забываются» при смене системы на месте.
    /// </summary>
    private void ReloadPlanemosForCurrentSystem()
    {
        _planemoSession.LoadSystem(_worldSeed, _model.System.GalaxyIndex, _model.System.Index);
        SyncPlanemoMap();
        Log.Info(
            "SystemFlightView",
            $"Планеты-сироты системы {_model.System.Index} (галактика {_model.System.GalaxyIndex}): {_planemoSession.Count}.");
    }

    /// <summary>Передаёт карте список планет-сирот, журнал и мировой сид для карточки и маршрута.</summary>
    private void SyncPlanemoMap()
    {
        if (_mapOverlay is null)
        {
            return;
        }

        _mapOverlay.WorldSeed = _worldSeed;
        _mapOverlay.Planemos = _planemoSession.Planemos;
        _mapOverlay.PlanemoLog = _planemoSession.Journal;
    }

    /// <summary>
    /// Покадровое обслуживание: синхронизация карты, блипы сканера и скан по Z.
    /// Z сначала отдаётся диковинкам: если рядом диковинка, планета-сирота не перехватывает клавишу.
    /// </summary>
    private void UpdatePlanemos(SimulationSnapshot present)
    {
        SyncPlanemoMap();
        bool canScan = _planemoSession.Count > 0
            && !_leaving && !_warp.IsTransitioning && !_netDisconnected
            && present.Landing.Phase == LandingPhase.None && !present.Destroyed
            && Controls.AppFocused && Controls.Current == InputContext.Flight;
        bool scanHeld = Input.IsPhysicalKeyPressed(Key.Z);
        bool scanPressed = scanHeld && !_planemoScanHeld;
        _planemoScanHeld = scanHeld;
        if (!scanPressed || !canScan)
        {
            return;
        }

        if (_curiositySession.FindScanCandidate(present.Position, present.SimTime, _curiosityBodyPositions) is not null)
        {
            // Диковинка ближе и уже обработает это же нажатие своим сканом.
            return;
        }

        HandlePlanemoScanKey(present);
    }

    /// <summary>
    /// Сканирование планеты-сироты по Z: открывает объект и показывает, есть ли на нём сигнал.
    /// Что именно лежит на поверхности, остаётся скрытым до заявки находки.
    /// </summary>
    private void HandlePlanemoScanKey(SimulationSnapshot present)
    {
        PlanemoScanOutcome outcome = _planemoSession.TryScanNearest(present.Position, present.SimTime);
        switch (outcome.Kind)
        {
            case PlanemoScanOutcomeKind.Discovered when outcome.Instance is not null:
                _runHud.PushLocalToast(NoticeKind.Success, PlanemoUiText.FormatScanToast(outcome));
                ShowMessage(PlanemoUiText.FormatScanShortMessage(outcome));
                AudioDirector.PlayUi(UiCue.Confirm, -4f);
                Log.Info(
                    "SystemFlightView",
                    $"Планета-сирота открыта: «{outcome.Instance.Name}» ({outcome.Instance.TypeId}), сигнал: {outcome.HasSignal}.");
                break;

            case PlanemoScanOutcomeKind.Rescanned when outcome.Instance is not null:
                _runHud.PushLocalToast(NoticeKind.Info, PlanemoUiText.FormatScanToast(outcome));
                ShowMessage(PlanemoUiText.FormatScanShortMessage(outcome));
                AudioDirector.PlayUi(UiCue.Click, -6f);
                break;

            default:
                ShowMessage("РЯДОМ НЕТ ПЛАНЕТ-СИРОТ (РАДИУС СКАНА "
                    + CuriosityUiText.FormatDistanceAu(PlanemoSession.ScanRadiusAu)
                    + ")");
                AudioDirector.PlayUi(UiCue.Denied, -8f);
                Controls.Vibrate(0.15f, 0f, 0.06f);
                break;
        }
    }

    /// <summary>
    /// Заявка находки планеты-сироты по F, если объект ближе <see cref="PlanemoSession.ClaimRadiusAu"/>.
    /// Возвращает <see langword="true"/>, если клавиша обработана здесь и обычная посадка не нужна.
    /// </summary>
    private bool TryClaimPlanemo(SimulationSnapshot latest)
    {
        if (_planemoSession.Count == 0)
        {
            return false;
        }

        PlanemoClaimOutcome outcome = _planemoSession.TryClaimNearest(latest.Position, latest.SimTime);
        if (outcome.Kind == PlanemoClaimOutcomeKind.NoTargetInRange)
        {
            return false;
        }

        SyncPlanemoMap();
        if (!outcome.IsClaimed)
        {
            _runHud.PushLocalToast(NoticeKind.Warning, PlanemoUiText.FormatClaimToast(outcome));
            ShowMessage(PlanemoUiText.FormatClaimShortMessage(outcome));
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            Controls.Vibrate(0.2f, 0f, 0.08f);
            return true;
        }

        _runHud.PushLocalToast(NoticeKind.Success, PlanemoUiText.FormatClaimToast(outcome));
        ShowMessage(PlanemoUiText.FormatClaimShortMessage(outcome));
        AudioDirector.PlayUi(UiCue.Confirm, -2f);
        if (outcome.Claim is { HasPayload: true, Research: { } research })
        {
            _runHud.PushLocalToast(NoticeKind.Info, "ИССЛЕДОВАНИЕ: " + PlanemoUiText.FormatResearchLine(research));
        }

        if (outcome.Claim?.Contract is { } contract)
        {
            _runHud.PushLocalToast(NoticeKind.Info, "КОНТРАКТ: " + PlanemoUiText.FormatContractLine(contract));
        }

        if (outcome.Claim?.BaseSite is { } baseSite)
        {
            _runHud.PushLocalToast(NoticeKind.Info, "СТОЯНКА: " + PlanemoUiText.FormatBaseLine(baseSite));
        }

        Log.Info(
            "SystemFlightView",
            $"Заявка планеты-сироты «{outcome.Instance?.Name}»: {outcome.Claim?.Outcome}, "
            + $"сумма в журнале: {_planemoSession.Journal.Count}.");
        return true;
    }

    /// <summary>
    /// Есть ли рядом планета-сирота в радиусе скана. Нужно, чтобы Z не выдавал ложное
    /// «диковинок нет», когда нажатие предназначено планемо.
    /// </summary>
    private bool HasPlanemoScanCandidate(SimulationSnapshot present)
        => _planemoSession.Count > 0
            && _planemoSession.FindScanCandidate(present.Position, present.SimTime) is not null;

    /// <summary>Добавляет блипы планет-сирот на сканер <see cref="ShipHud"/> (голубые ромбы).</summary>
    private void AddPlanemoBlips(SimulationSnapshot s)
    {
        if (_planemoSession.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _planemoSession.Count; i++)
        {
            PlanemoInstance item = _planemoSession.Planemos[i];
            Vector3D rel = item.PositionAt(s.SimTime) - s.Position;
            (double forward, double strafe, double lift) local = ShipAxes.WorldToLocal(s.Orientation, rel);
            _hud.Blips.Add(new ShipHud.ScannerBlip(
                (float)local.strafe,
                (float)local.forward,
                (float)local.lift,
                (float)rel.Length,
                local.forward > 0,
                false,
                true));
        }
    }
}