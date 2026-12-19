using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Интеграция «Диковинок космоса» Phase 0 в полёт: детерминированная генерация по сиду системы,
// 3D-билборды и HUD-маркеры, сканирование по Z, тосты открытий, данные для карты системы.
// Golden/снимок/сеть не меняются: журнал открытий живёт в сессионной памяти CuriosityRuntime.
public partial class SystemFlightView
{
    private CuriositySession _curiositySession = new();
    private CuriosityFlightOverlay? _curiosityOverlay;
    private readonly List<MeshInstance3D> _curiosityNodes = new();
    private readonly List<CuriosityInstance> _curiositySpaceItems = new();
    private Vector3D[] _curiosityBodyPositions = Array.Empty<Vector3D>();
    private bool _curiosityScanHeld;

    /// <summary>
    /// Создаёт оверлей маркеров и 3D-билборды диковинок для текущей системы. Вызывается после
    /// <c>BuildScene</c>, когда готовы <c>_hudLayer</c>, <c>_model</c> и мировой сид.
    /// </summary>
    private void SetupCuriosities()
    {
        _curiosityOverlay = new CuriosityFlightOverlay { Name = "CuriosityOverlay", Visible = false };
        _curiosityOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudLayer.AddChild(_curiosityOverlay);
        // Под прицелом/текстом HUD, но над 3D-сценой и эффектами варпа (индекс 0).
        _hudLayer.MoveChild(_curiosityOverlay, Math.Min(1, _hudLayer.GetChildCount() - 1));

        _curiositySession = CuriosityRuntime.ForWorld(_worldSeed);
        ReloadCuriositiesForCurrentSystem();
    }

    /// <summary>
    /// Перезагружает диковинки под текущую систему после смены системы на месте: журнал
    /// открытий мира сохраняется, 3D-билборды прежней системы безопасно удаляются и строятся заново.
    /// </summary>
    private void ReloadCuriositiesForCurrentSystem()
    {
        _curiositySession.LoadSystem(_worldSeed, _model.System.GalaxyIndex, _model.System.Index);
        _curiosityBodyPositions = Array.Empty<Vector3D>();
        BuildCuriosityNodes();
        if (_mapOverlay is not null)
        {
            _mapOverlay.Curiosities = _curiositySession.Curiosities;
            _mapOverlay.DiscoveryLog = _curiositySession.Log;
        }

        Log.Info(
            "SystemFlightView",
            $"Диковинки системы {_model.System.Index} (галактика {_model.System.GalaxyIndex}): {_curiositySession.Count}.");
    }

    /// <summary>Создаёт процедурные low-poly билборды для космических диковинок текущей системы.</summary>
    private void BuildCuriosityNodes()
    {
        for (int i = 0; i < _curiosityNodes.Count; i++)
        {
            MeshInstance3D old = _curiosityNodes[i];
            if (!GodotObject.IsInstanceValid(old))
            {
                continue;
            }

            old.Visible = false;
            old.GetParent()?.RemoveChild(old);
            old.QueueFree();
        }

        _curiosityNodes.Clear();
        _curiositySpaceItems.Clear();
        for (int i = 0; i < _curiositySession.Count; i++)
        {
            CuriosityInstance item = _curiositySession.Curiosities[i];
            if (item.Kind != CuriosityKind.SpaceObject || !item.HasStarOrbit)
            {
                continue;
            }

            Color color = CuriosityRarityColor(item.Rarity);
            var material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(color.R, color.G, color.B, 0.55f),
                DisableReceiveShadows = true,
            };
            var node = new MeshInstance3D
            {
                Name = $"Curiosity_{i}",
                Mesh = new QuadMesh { Size = new Vector2(1.0f, 1.0f) },
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(node);
            _curiosityNodes.Add(node);
            _curiositySpaceItems.Add(item);
        }
    }

    private static Color CuriosityRarityColor(CuriosityRarity rarity) => rarity switch
    {
        CuriosityRarity.Legendary => new Color(1.0f, 0.38f, 0.82f),
        CuriosityRarity.Rare => new Color(1.0f, 0.78f, 0.28f),
        _ => new Color(0.42f, 0.95f, 0.95f),
    };

    /// <summary>
    /// Обновляет 3D-билборды диковинок в орбитальной полосе: позиция по кеплеровой орбите
    /// (floating origin), размер — угловой минимум ~0.012 рад с пульсацией от SimTime.
    /// </summary>
    private void UpdateCuriosityScene(
        SimulationSnapshot s,
        FlightRenderBand band,
        double unitsPerAu,
        bool overlayOpaque,
        bool orbitBand)
    {
        if (_curiosityNodes.Count == 0)
        {
            return;
        }

        bool show = !overlayOpaque && orbitBand;
        for (int i = 0; i < _curiosityNodes.Count; i++)
        {
            MeshInstance3D node = _curiosityNodes[i];
            if (!show || i >= _curiositySpaceItems.Count)
            {
                node.Visible = false;
                continue;
            }

            CuriosityInstance item = _curiositySpaceItems[i];
            Vector3D rel = item.PositionAt(s.SimTime) - s.Position;
            double distance = rel.Length;
            if (!double.IsFinite(distance))
            {
                node.Visible = false;
                continue;
            }

            node.Visible = true;
            node.Position = ToGodot(SeamlessRenderAu(item.PositionAt(s.SimTime)) * unitsPerAu);
            double pulse = 0.85 + (0.15 * Math.Sin((s.SimTime * 1.7) + ((item.Seed % 97UL) * 0.1)));
            double baseSize = Math.Max(item.RadiusAu * 4.0, distance * 0.012);
            double size = Math.Clamp(baseSize * pulse, 0.0005, 2.0) * unitsPerAu;
            node.Scale = Vector3.One * (float)size;
        }
    }

    /// <summary>Скрывает/показывает 3D-билборды диковинок вместе с остальным миром полёта.</summary>
    private void SetCuriosityWorldVisible(bool visible)
    {
        for (int i = 0; i < _curiosityNodes.Count; i++)
        {
            _curiosityNodes[i].Visible = visible;
        }
    }

    private void FillCuriosityBodyPositions(double timeSeconds)
    {
        int bodyCount = _model.BodyCount;
        if (_curiosityBodyPositions.Length != bodyCount)
        {
            _curiosityBodyPositions = new Vector3D[bodyCount];
        }

        for (int i = 0; i < bodyCount; i++)
        {
            _curiosityBodyPositions[i] = _model.BodyPosition(i, timeSeconds);
        }
    }

    /// <summary>
    /// Покадровое обслуживание диковинок: проекция маркеров в оверлей, данные карты,
    /// опрос клавиши сканирования Z и всплывающие уведомления об открытиях.
    /// </summary>
    private void UpdateCuriosities(SimulationSnapshot present)
    {
        _mapOverlay.Curiosities = _curiositySession.Curiosities;
        _mapOverlay.DiscoveryLog = _curiositySession.Log;

        FillCuriosityBodyPositions(present.SimTime);
        bool visible = _curiosityOverlay is not null
            && !_leaving && !_warp.IsTransitioning && !_netDisconnected
            && present.Landing.Phase == LandingPhase.None && !present.Destroyed
            && HudOverlayPolicy.FlightMarkersVisible(_overlayStack)
            && _curiositySession.Count > 0;
        if (_curiosityOverlay is not null)
        {
            _curiosityOverlay.Visible = visible;
        }

        if (visible)
        {
            Vector2 viewport = GetViewport().GetVisibleRect().Size;
            if (viewport.X < 1.0f || viewport.Y < 1.0f)
            {
                viewport = new Vector2(640.0f, 480.0f);
            }

            IReadOnlyList<CuriosityDistance> ranked = _curiositySession.RankByDistance(
                present.Position,
                present.SimTime,
                _curiosityBodyPositions);
            CuriosityDistance? candidate = _curiositySession.FindScanCandidate(
                present.Position,
                present.SimTime,
                _curiosityBodyPositions);
            _curiosityOverlay!.Present(present, _camera, _currentBand, viewport, ranked, candidate);
        }

        bool scanHeld = Input.IsPhysicalKeyPressed(Key.Z);
        bool scanPressed = scanHeld && !_curiosityScanHeld;
        _curiosityScanHeld = scanHeld;
        if (!scanPressed || !visible || !Controls.AppFocused || Controls.Current != InputContext.Flight)
        {
            return;
        }

        HandleCuriosityScanKey(present);
    }

    /// <summary>
    /// Сканирование диковинки по Z: ищет ближайшую находку в радиусе
    /// <see cref="CuriositySession.ScanRadiusAu"/>, пишет журнал сессии и показывает тост.
    /// </summary>
    private void HandleCuriosityScanKey(SimulationSnapshot present)
    {
        if (_curiositySession.Count == 0)
        {
            if (HasPlanemoScanCandidate(present))
            {
                return;
            }

            ShowMessage("В ЭТОЙ СИСТЕМЕ ДИКОВИНОК НЕТ");
            return;
        }

        CuriosityScanOutcome outcome = _curiositySession.TryScanNearest(
            present.Position,
            present.SimTime,
            _curiosityBodyPositions);
        switch (outcome.Kind)
        {
            case CuriosityScanOutcomeKind.Discovered when outcome.Instance is not null && outcome.Result is not null:
                _runHud.PushLocalToast(
                    NoticeKind.Success,
                    CuriosityUiText.FormatScanToast(outcome.Instance, outcome.Result));
                ShowMessage(CuriosityUiText.FormatScanShortMessage(outcome.Instance, outcome.Result));
                AudioDirector.PlayUi(UiCue.Confirm, -4f);
                Log.Info(
                    "SystemFlightView",
                    $"Диковинка открыта: «{outcome.Instance.Name}» ({outcome.Instance.TypeId}), записей в журнале: {_curiositySession.Log.Count}.");
                RecordAchievementCuriosity(outcome.Instance);

                // Секретные находки: место детерминировано мировым сидом и телом диковинки,
                // профиль пилота — локальный, снимок симуляции/golden не меняются.
                SecretDiscoveryReward? secret = SecretCosmeticsRuntime.TryAwardFromDiscovery(_worldSeed, outcome.Instance);
                if (secret is not null)
                {
                    RecordAchievementSecretFinding();
                    _runHud.PushLocalToast(NoticeKind.Success, SecretCosmeticsRuntime.FormatToast(secret.Value));
                    ShowMessage("СЕКРЕТНАЯ НАХОДКА: " + secret.Value.Item.Title.ToUpperInvariant());
                    AudioDirector.PlayUi(UiCue.Confirm, -2f);
                }

                break;

            case CuriosityScanOutcomeKind.Rescanned when outcome.Instance is not null && outcome.Result is not null:
                _runHud.PushLocalToast(
                    NoticeKind.Info,
                    CuriosityUiText.FormatScanToast(outcome.Instance, outcome.Result));
                ShowMessage(CuriosityUiText.FormatScanShortMessage(outcome.Instance, outcome.Result));
                AudioDirector.PlayUi(UiCue.Click, -6f);
                break;

            default:
                // Если рядом планета-сирота, Z принадлежит ей: не показываем ложное «диковинок нет».
                if (HasPlanemoScanCandidate(present))
                {
                    return;
                }

                ShowMessage(
                    "РЯДОМ НЕТ ДИКОВИНОК (РАДИУС СКАНА "
                    + CuriosityUiText.FormatDistanceAu(CuriositySession.ScanRadiusAu)
                    + ")");
                AudioDirector.PlayUi(UiCue.Denied, -8f);
                Controls.Vibrate(0.15f, 0f, 0.06f);
                break;
        }
    }

    /// <summary>Добавляет блипы диковинок на сканер <see cref="ShipHud"/> (золотые ромбы).</summary>
    private void AddCuriosityBlips(SimulationSnapshot s)
    {
        if (_curiositySession.Count == 0)
        {
            return;
        }

        FillCuriosityBodyPositions(s.SimTime);
        for (int i = 0; i < _curiositySession.Count; i++)
        {
            CuriosityInstance item = _curiositySession.Curiosities[i];
            Vector3D position = _curiositySession.PositionOf(item, s.SimTime, _curiosityBodyPositions);
            Vector3D rel = position - s.Position;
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

    /// <summary>Добавляет к строке цели бейдж аномалии планеты-хозяина (если она есть).</summary>
    private string AppendPlanetAnomalyBadge(int bodyIndex, string text)
    {
        CuriosityInstance? anomaly = _curiositySession.FindHostAnomaly(bodyIndex);
        if (anomaly is null)
        {
            return text;
        }

        string mark = _curiositySession.IsDiscovered(anomaly.Id) ? "✓ " : "◇ ";
        return text
            + " · "
            + mark
            + CuriosityUiText.TypeTitle(anomaly.TypeId);
    }

    /// <summary>Обрабатывает клавишу F на карте: циклический переключатель фильтра диковинок.</summary>
    private void HandleCuriosityMapFilterKey()
    {
        // Действие читается через Controls, а не сырым Input: так работают release-гейт после
        // открытия панели, фокус окна и подмена привязок в настройках.
        if (Controls.PressedOnce(InputAction.FlightLand))
        {
            _mapOverlay.CycleFilter();
            AudioDirector.PlayUi(UiCue.Click, -6f);
        }
    }

    /// <summary>Наполняет карту диковинками и гасит эхо клавиши фильтра на границе панели.</summary>
    private void ResetCuriosityMapKeyState()
    {
        _mapOverlay.Curiosities = _curiositySession.Curiosities;
        _mapOverlay.DiscoveryLog = _curiositySession.Log;
        Controls.RequireRelease(InputAction.FlightLand);
    }
}
