using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Station.Nav;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Навигация по станции в 3D: маркер-маяк над следующей зоной реального маршрута, подпись
// «цель · расстояние · ярус» и строка подсказки HUD. Всё строится процедурно в той же сцене —
// без отдельных сцен, загрузок, шторок и телепортов: игрок идёт пешком по существующим проёмам.
public partial class StationHubView
{
    private const float NavBeaconBobMeters = 0.07f;
    private const float NavBeaconBobSpeed = 2.2f;
    private const float NavBeaconSpinDegreesPerSecond = 95.0f;
    private const float NavRefreshSeconds = 0.18f;

    private Node3D? _navBeacon;
    private MeshInstance3D? _navBeaconCore;
    private MeshInstance3D? _navBeaconRing;
    private Label3D? _navBeaconLabel;
    private string _navTargetZone = string.Empty;
    private string _navTargetLabel = string.Empty;
    private int _navTargetRoomId = -1;
    private string _navHintLine = string.Empty;
    private StationHubWaypoint? _navNextWaypoint;
    private float _navBeaconPhase;
    private float _navRefreshTimer;
    private readonly List<StationHubWaypoint> _navWaypoints = new();

    /// <summary>Есть ли активная цель ведения по станции.</summary>
    public bool HasNavigationTarget => _navTargetZone.Length > 0;

    /// <summary>Зона-цель ведения (идентификатор схемы хаба) или пустая строка.</summary>
    public string NavigationTargetZone => _navTargetZone;

    /// <summary>Подпись цели ведения для HUD.</summary>
    public string NavigationTargetLabel => _navTargetLabel;

    /// <summary>Комната мега-плана, к которой ведёт навигация (или -1).</summary>
    public int NavigationTargetRoomId => _navTargetRoomId;

    /// <summary>Подсказка HUD по текущему маршруту («→ БАР · 14 м · КОРИДОР»).</summary>
    public string NavigationHintLine => _navHintLine;

    /// <summary>Waypoint-маршрут по реальной геометрии сцены (пусто, если ведение выключено).</summary>
    public IReadOnlyList<StationHubWaypoint> NavigationWaypoints => _navWaypoints;

    /// <summary>
    /// Включает ведение к комнате мега-плана: комната переводится в зону реальной схемы хаба,
    /// маршрут строится по существующим проёмам сцены.
    /// </summary>
    /// <param name="roomId">Идентификатор комнаты мега-плана.</param>
    /// <param name="label">Подпись цели для HUD (или <see langword="null"/> — имя комнаты).</param>
    /// <returns><see langword="true"/>, если цель найдена в текущей геометрии хаба.</returns>
    public bool SetNavigationTarget(int roomId, string? label)
    {
        string zone = ResolveNavigationZone(roomId);
        if (zone.Length == 0)
        {
            return false;
        }

        string title = string.IsNullOrWhiteSpace(label)
            ? _megaAnnexPlan?.FindRoom(roomId)?.Name ?? zone
            : label!;
        return SetNavigationTargetZone(zone, title, roomId);
    }

    /// <summary>
    /// Включает ведение к зоне реальной схемы хаба (например, из режима «СХЕМА ХАБА»).
    /// </summary>
    /// <param name="zoneId">Идентификатор зоны <see cref="CurrentRoomId"/>.</param>
    /// <param name="label">Подпись цели для HUD.</param>
    /// <returns><see langword="true"/>, если зона есть в схеме «как построено».</returns>
    public bool SetNavigationTargetZone(string zoneId, string? label)
    {
        HubAreaSpec? area = _hubScheme?.FindAreaByZone(zoneId);
        if (area is null)
        {
            return false;
        }

        return SetNavigationTargetZone(area.ZoneId, string.IsNullOrWhiteSpace(label) ? area.Title : label!, area.MegaRoomId);
    }

    /// <summary>Сбрасывает цель ведения и прячет маркер (безопасно повторно).</summary>
    public void ClearNavigationTarget()
    {
        _navTargetZone = string.Empty;
        _navTargetLabel = string.Empty;
        _navTargetRoomId = -1;
        _navHintLine = string.Empty;
        _navNextWaypoint = null;
        _navWaypoints.Clear();
        if (_navBeacon != null && GodotObject.IsInstanceValid(_navBeacon))
        {
            _navBeacon.Visible = false;
        }
    }

    /// <summary>
    /// Обновляет маршрут и позицию 3D-маркера. Вызывается из кадра прогулки; при смене зоны
    /// маршрут пересобирается по реальным проёмам, а над следующей зоной появляется маяк.
    /// </summary>
    /// <param name="dt">Секунды с прошлого кадра.</param>
    public void UpdateNavigation(float dt)
    {
        if (_navTargetZone.Length == 0 || _hubScheme is null || _player is null)
        {
            if (_navBeacon != null && GodotObject.IsInstanceValid(_navBeacon))
            {
                _navBeacon.Visible = false;
            }

            return;
        }

        _navRefreshTimer -= dt;
        if (_navRefreshTimer <= 0f)
        {
            _navRefreshTimer = NavRefreshSeconds;
            RebuildNavigationRoute();
        }

        bool ambient = _phase == HubPhase.Roam && !_inputBlocked && !_guideOpen && !EmoteWheelOpen && !PhotoSessionOpen;
        StationHubWaypoint? next = _navNextWaypoint;
        if (!ambient || next is null || _navBeacon is null || !GodotObject.IsInstanceValid(_navBeacon))
        {
            if (_navBeacon != null && GodotObject.IsInstanceValid(_navBeacon))
            {
                _navBeacon.Visible = ambient && next is not null;
            }

            return;
        }

        Vector3 playerPos = _player.Position;
        float distance = StationHubWaypoints.DistanceMeters(playerPos.X, playerPos.Y, playerPos.Z, next.X, next.Y, next.Z);
        string direction = StationHubWaypoints.DirectionLabel(playerPos.X, playerPos.Z, next.X, next.Z);
        _navHintLine = distance < 1.6f
            ? $"→ {_navTargetLabel.ToUpperInvariant()} · ВЫ НА МЕСТЕ · T — сброс"
            : $"→ {_navTargetLabel.ToUpperInvariant()} · {distance:0} м · {direction} · {next.Code} · T — сброс";

        _navBeaconPhase += dt;
        float bob = Mathf.Sin(_navBeaconPhase * NavBeaconBobSpeed) * NavBeaconBobMeters;
        _navBeacon.Position = new Vector3(next.X, next.Y + bob, next.Z);
        _navBeacon.Visible = true;
        if (_navBeaconCore is not null)
        {
            _navBeaconCore.RotationDegrees = new Vector3(
                45f,
                _navBeaconPhase * NavBeaconSpinDegreesPerSecond,
                45f);
        }

        if (_navBeaconRing is not null)
        {
            _navBeaconRing.RotationDegrees = new Vector3(90f, 0f, _navBeaconPhase * NavBeaconSpinDegreesPerSecond * 0.6f);
        }

        if (_navBeaconLabel is not null)
        {
            _navBeaconLabel.Text = $"→ {_navTargetLabel}\n{next.StepLabel} · {distance:0} м";
        }
    }

    private bool SetNavigationTargetZone(string zoneId, string label, int roomId)
    {
        if (_hubScheme?.FindAreaByZone(zoneId) is null)
        {
            return false;
        }

        _navTargetZone = zoneId;
        _navTargetLabel = label;
        _navTargetRoomId = roomId;
        _navHintLine = $"→ {label.ToUpperInvariant()}";
        EnsureNavigationBeacon();
        RebuildNavigationRoute();
        return true;
    }

    /// <summary>
    /// Переводит комнату мега-плана в зону схемы хаба: сначала по схеме «как построено»
    /// (реальный якорь), затем по плану привязки и, наконец, по якорю комнаты.
    /// </summary>
    private string ResolveNavigationZone(int roomId)
    {
        if (roomId < 0)
        {
            return string.Empty;
        }

        if (_hubScheme is not null)
        {
            for (int i = 0; i < _hubScheme.Areas.Count; i++)
            {
                HubAreaSpec area = _hubScheme.Areas[i];
                if (area.MegaRoomId == roomId && area.ZoneId.Length > 0)
                {
                    return area.ZoneId;
                }
            }
        }

        if (_megaAnnexHubPlan is not null && roomId < _megaAnnexHubPlan.Rooms.Count)
        {
            string zone = _megaAnnexHubPlan.Rooms[roomId].HubZoneId;
            if (zone.Length > 0)
            {
                return zone;
            }
        }

        return _megaAnnexPlan?.FindRoom(roomId)?.HubRoomId ?? string.Empty;
    }

    /// <summary>Пересобирает waypoint-маршрут от текущей зоны игрока до цели по реальным проёмам.</summary>
    private void RebuildNavigationRoute()
    {
        _navWaypoints.Clear();
        _navNextWaypoint = null;
        if (_hubScheme is null || _navTargetZone.Length == 0)
        {
            return;
        }

        string from = _hubScheme.FindAreaByZone(_currentRoomId)?.AreaId ?? _hubScheme.EntryAreaId;
        string to = _hubScheme.FindAreaByZone(_navTargetZone)?.AreaId ?? string.Empty;
        if (to.Length == 0)
        {
            return;
        }

        IReadOnlyList<StationHubWaypoint> route = StationHubWaypoints.Build(_hubScheme, from, to);
        for (int i = 0; i < route.Count; i++)
        {
            _navWaypoints.Add(route[i]);
        }

        Vector3 playerPos = _player?.Position ?? Vector3.Zero;
        int level = playerPos.Y > 1.4f ? 1 : 0;
        _navNextWaypoint = StationHubWaypoints.Next(_navWaypoints, playerPos.X, playerPos.Z, level);
        if (_navNextWaypoint is null)
        {
            _navHintLine = $"→ {_navTargetLabel.ToUpperInvariant()} · ВЫ НА МЕСТЕ · T — сброс";
        }
    }

    /// <summary>Создаёт процедурный маяк (ромб + кольцо + подпись) один раз в той же сцене.</summary>
    private void EnsureNavigationBeacon()
    {
        if (_navBeacon != null && GodotObject.IsInstanceValid(_navBeacon))
        {
            return;
        }

        if (_world is null)
        {
            return;
        }

        _navBeacon = new Node3D { Name = "NavBeacon", Visible = false };
        _world.AddChild(_navBeacon);
        var beaconColor = new Color(1.0f, 0.74f, 0.30f);
        _navBeaconCore = AddBox(
            _navBeacon,
            "Core",
            Vector3.Zero,
            new Vector3(0.20f, 0.20f, 0.20f),
            Unshaded(beaconColor),
            new Vector3(45f, 0f, 45f));
        if (!PlatformProfile.LowSpec)
        {
            _navBeaconRing = AddTorus(
                _navBeacon,
                "Ring",
                Vector3.Zero,
                0.24f,
                0.30f,
                Unshaded(beaconColor.Darkened(0.15f)),
                new Vector3(90f, 0f, 0f),
                16,
                6);
        }

        _navBeaconLabel = AddLabel(
            _navBeacon,
            "Label",
            new Vector3(0f, 0.62f, 0f),
            string.Empty,
            26,
            0.0032f,
            beaconColor,
            HorizontalAlignment.Center);
        _navBeaconLabel.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        _navBeaconLabel.NoDepthTest = true;
    }
}