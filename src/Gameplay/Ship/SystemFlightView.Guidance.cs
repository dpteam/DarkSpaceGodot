using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Gameplay.Landing;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// «Режим СДВГ» в полёте: визуальное ведение к выбранной цели (маркер/стрелка у края) и нижняя
// строка «Следующий шаг: …». Логика шага и проекции — в чистом ядре (DarkSpace.Core.UI.GuidanceModel).
public partial class SystemFlightView
{
    private static readonly float GuidanceBarY = HudLayoutZones.BottomCenterPrompt.Y + 6.0f;
    private static readonly float GuidanceBarMaxWidth = HudLayoutZones.BottomCenterPrompt.Width;

    private GuidanceOverlay? _guidanceOverlay;

    /// <summary>
    /// Создаёт оверлей ведения в слое HUD первым ребёнком: штатные панели, подсказки и модалки
    /// рисуются поверх него и никогда им не перекрываются. Вызывается из <c>_Ready</c> после <c>SetupM0Ui</c>.
    /// </summary>
    private void SetupGuidanceUi()
    {
        SettingsStore.EnsureLoaded();
        _guidanceOverlay = new GuidanceOverlay
        {
            Name = "GuidanceOverlay",
            BarY = GuidanceBarY,
            BarMaxWidth = GuidanceBarMaxWidth,
            AccentColor = new Color(1.0f, 0.74f, 0.30f),
            MarkerColor = new Color(0.15f, 0.89f, 1.0f),
            Visible = false,
        };
        _hudFrame.AddChild(_guidanceOverlay);
        _guidanceOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// <summary>Быстро прячет оверлей ведения в ранних ветках кадра (пауза, фото, сводка, док-хаб, интерьер).</summary>
    private void SyncGuidanceVisibility()
    {
        if (_guidanceOverlay is null)
        {
            return;
        }

        if (!IsFlightGuidanceAllowed())
        {
            _guidanceOverlay.Clear();
        }
    }

    private bool IsFlightGuidanceAllowed() =>
        !_leaving && !_warp.IsTransitioning && !_netDisconnected && !WheelOpen && WheelGuardTimer <= 0f
        && !_surfaceWalking && (_lastPresentSnapshot?.Landing.Phase ?? LandingPhase.None) == LandingPhase.None
        && HudOverlayPolicy.FlightMarkersVisible(_overlayStack);

    /// <summary>
    /// Пересчитывает шаг ведения и маркер цели по текущему снимку; при выключенном режиме или
    /// занятом HUD оверлей скрывается, а штатный HUD остаётся без изменений.
    /// </summary>
    /// <param name="present">Интерполированный снимок текущего кадра.</param>
    /// <param name="latest">Последний целый снимок (статус контракта).</param>
    private void UpdateGuidance(SimulationSnapshot present, SimulationSnapshot latest)
    {
        if (_guidanceOverlay is null)
        {
            return;
        }

        if (!IsFlightGuidanceAllowed())
        {
            _guidanceOverlay.Clear();
            return;
        }

        SettingsStore.EnsureLoaded();
        FlightGuidanceInput input = BuildFlightGuidanceInput(present, latest, SettingsStore.Current.AdhdMode);
        GuidanceState state = FlightGuidance.Evaluate(input);
        AnnounceGuidanceStep(state);
        GuidanceMarker? marker = null;
        if (state.Visible && state.DestinationKind != GuidanceDestinationKind.None)
        {
            Vector3? world = ResolveGuidanceWorldPoint(present, state);
            if (world is { } targetWorld)
            {
                Vector3 local = _camera.GlobalTransform.AffineInverse() * targetWorld;
                var cameraLocal = new GuidanceVec3(local.X, local.Y, -local.Z);
                // Проекция — в пикселях логического viewport (камера видит фактическое окно),
                // затем переводим маркер в координаты кадра 640×480, где рисует GuidanceOverlay.
                Vector2 viewport = GetViewport().GetVisibleRect().Size;
                if (viewport.X < 1.0f || viewport.Y < 1.0f)
                {
                    viewport = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
                }

                HudFrameTransform frame = UiDesignFrame.ResolveHudFrame(_guidanceOverlay);
                HudRect field = frame.ToViewportRect(HudLayoutZones.FlightMarkerField);
                GuidanceMarker projected = GuidanceProjection.Project(
                    cameraLocal,
                    _camera.Fov,
                    viewport.X,
                    viewport.Y,
                    new GuidanceRect(field.X, field.Y, field.Width, field.Height));
                (float markerX, float markerY) = frame.ToDesign((float)projected.X, (float)projected.Y);
                double angle = Math.Atan2(
                    markerY - (HudLayoutZones.DesignHeight * 0.5),
                    markerX - (HudLayoutZones.DesignWidth * 0.5));
                marker = projected with { X = markerX, Y = markerY, AngleRadians = angle };
            }
        }

        // Ведение к уже выбранной цели не рисует второй маркер/дистанцию: ShipHud уже держит
        // подпись у цели. Строка «Следующий шаг» и подсветка шага остаются.
        if (marker is not null
            && HudOverlayPolicy.IsSameSelectedTarget(
                present.TargetBodyIndex,
                state.DestinationKind == GuidanceDestinationKind.Station,
                state.DestinationBodyIndex,
                WorldSimulation.StationTargetIndex))
        {
            marker = null;
        }

        _guidanceOverlay.Present(state, marker, (float)present.SimTime);
    }

    private FlightGuidanceInput BuildFlightGuidanceInput(SimulationSnapshot present, SimulationSnapshot latest, bool enabled)
    {
        int targetIndex = present.TargetBodyIndex;
        bool targetIsStation = targetIndex == WorldSimulation.StationTargetIndex && _model.HasStation;
        bool targetIsBody = targetIndex >= 0 && targetIndex < _model.BodyCount;
        bool hasTarget = targetIsStation || targetIsBody;
        string stationName = _model.Station?.Name is { Length: > 0 } modelStation
            ? modelStation
            : present.StationName ?? string.Empty;
        double stationDistance = _model.HasStation
            ? _model.DistanceToStation(present.Position, present.SimTime)
            : 0.0;
        string targetName = string.Empty;
        PlanetType targetType = PlanetType.Rocky;
        double targetDistance = 0.0;
        double targetApproach = 0.0;
        if (targetIsStation)
        {
            targetName = stationName.Length > 0 ? stationName : "станция";
            targetDistance = stationDistance;
        }
        else if (targetIsBody)
        {
            SystemBody body = _model.Body(targetIndex);
            targetName = body.Planet.Name;
            targetType = body.Planet.Type;
            targetDistance = _model.DistanceToBody(targetIndex, present.Position, present.SimTime);
            targetApproach = _model.LandingApproachRadius(targetIndex);
        }

        bool classic = CurrentFlightMode == FlightMode.EliteAligned;
        bool missionReady = latest.Mission is { Status: MissionStatus.ReadyToReport };
        bool landingCancellable = LandingPresentation.IsCancellable(present.Landing.Phase, present.Landing.Progress);
        bool fuelEnough = present.Fuel + 1.0e-9 >= LandingFuelReserve;
        return new FlightGuidanceInput
        {
            Enabled = enabled,
            Destroyed = present.Destroyed,
            DockedStation = present.DockedStation,
            StationName = stationName,
            HasStation = _model.HasStation,
            StationDistanceAu = stationDistance,
            StationCaptureRadiusAu = _model.StationCaptureRadius,
            StationDockAssistRadiusAu = classic ? StationDockAssistRadius : 0.0,
            CanAutoNav = classic,
            CanSupercruise = classic,
            AutoNavActive = present.AutoNav.Active,
            Supercruise = present.Supercruise,
            CascadePhase = present.CascadeDrive.Phase,
            LandingPhase = present.Landing.Phase,
            LandingCancellable = landingCancellable,
            LandingBodyIndex = present.Landing.BodyIndex,
            SurfaceWalking = _surfaceWalking,
            HasTarget = hasTarget,
            TargetIsStation = targetIsStation,
            TargetBodyIndex = targetIsBody ? targetIndex : -1,
            TargetName = targetName,
            TargetPlanetType = targetType,
            TargetDistanceAu = targetDistance,
            TargetApproachRadiusAu = targetApproach,
            LandingFuelEnough = fuelEnough,
            MissionReadyToReport = missionReady,
            Device = Controls.HintDevice,
            AsciiOnly = Controls.AsciiFallback,
        };
    }

    private Vector3? ResolveGuidanceWorldPoint(SimulationSnapshot present, GuidanceState state)
    {
        double unitsPerAu = SeamlessUnitsPerAu(_currentBand);
        Vector3D targetAu;
        if (state.DestinationKind == GuidanceDestinationKind.Station)
        {
            if (!_model.HasStation)
            {
                return null;
            }

            targetAu = _model.StationPosition(present.SimTime);
        }
        else if (state.DestinationKind == GuidanceDestinationKind.Body)
        {
            int index = state.DestinationBodyIndex;
            if (index < 0 || index >= _model.BodyCount)
            {
                return null;
            }

            targetAu = _model.BodyPosition(index, present.SimTime);
        }
        else
        {
            return null;
        }

        if (!double.IsFinite(targetAu.X) || !double.IsFinite(targetAu.Y) || !double.IsFinite(targetAu.Z))
        {
            return null;
        }

        // Точка в render-space камеры-в-фокусе из floating origin адаптера (корабль в нуле).
        return ToGodot(SeamlessRenderAu(targetAu) * unitsPerAu);
    }
}
