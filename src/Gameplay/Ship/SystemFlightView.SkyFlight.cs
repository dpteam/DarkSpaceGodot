using System;
using System.Collections.Generic;
using DarkSpace.Core.SkyEvents;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Небо полёта: те же события (DarkSpace.Core.SkyEvents), что видны с площадки, живут и в космосе —
// пролетающий корабль, астероид из пояса, капсула, затмение, вспышка и обломки рисуются
// процедурными low-poly объектами вокруг корабля в общей сцене. Расстояния берутся из масштаба
// текущей полосы (O — а.е., P — км) и поджимаются к near/far камеры, размеры — из углового размера
// события, количество мешей — из SkyEventVisualRules (LowSpec). Ничего не пишется в снимок мира:
// это представление, поэтому golden/детерминизм не затрагиваются.
public partial class SystemFlightView
{
    // Дистанция показа объектов неба в полосе O (а.е.) и P (км): далеко от near, но в far.
    private const float SkyFlightOrbitDistanceAu = 0.02f;
    private const float SkyFlightPlanetDistanceKm = 6.0f;

    // Объект держим не ближе 4 near и не дальше 45 % far: иначе его срежет плоскость отсечения.
    private const float SkyFlightDistanceNearFactor = 4.0f;
    private const float SkyFlightDistanceFarFactor = 0.45f;

    // Полуразмер силуэта корабля в единицах модели (крылья 16, корпус 14): переводит угловой
    // размер в масштаб меша.
    private const float SkyFlightShipModelExtent = 8.0f;

    // Толщина штриха метеора относительно дистанции показа (субпиксель на PS1 не читается).
    private const float SkyFlightStreakThickness01 = 0.0025f;

    // Период мигания навигационного огня корабля, секунды.
    private const float SkyFlightBeaconPeriodSeconds = 1.6f;

    private Node3D? _skyFlightRig;
    private Node3D? _skyFlightMeteorRoot;
    private readonly List<MeshInstance3D> _skyFlightMeteors = new();
    private MeshInstance3D? _skyFlightShip;
    private MeshInstance3D? _skyFlightRock;
    private MeshInstance3D? _skyFlightPoint;
    private MeshInstance3D? _skyFlightCapsule;
    private MeshInstance3D? _skyFlightDisc;
    private MeshInstance3D? _skyFlightFlare;
    private MeshInstance3D? _skyFlightBeacon;

    /// <summary>
    /// Показывает активное событие неба в полёте процедурными объектами и прячет всё, когда в небе
    /// ничего нет. Вызывается каждый кадр из <see cref="UpdateSkyEvents"/> вне посадки.
    /// </summary>
    /// <param name="present">Презентационный снимок текущего кадра.</param>
    /// <param name="primary">Самое заметное активное событие или <see langword="null"/>.</param>
    /// <param name="simTime">Игровое время, секунды.</param>
    private void UpdateSkyFlightVisuals(SimulationSnapshot present, SkyEventInstance? primary, double simTime)
    {
        SkyEventSnapshot? snapshot = primary?.ToSnapshot(simTime);
        SkyEventKind kind = snapshot?.Kind ?? (SkyEventKind)(-1);
        SkyVisualChannel channel = snapshot is null
            ? SkyVisualChannel.None
            : SkyEventVisualRules.ChannelOf(kind);
        bool active = snapshot is { IsActive: true }
            && snapshot.Intensity01 > 0.02
            && channel != SkyVisualChannel.None
            && SkyEventVisualRules.ShowsInSite(kind, SkyEventSite.Orbit);
        if (!active || snapshot is null)
        {
            HideSkyFlightRig();
            return;
        }

        EnsureSkyFlightRig();
        if (_skyFlightRig is null || !IsInstanceValid(_skyFlightRig))
        {
            return;
        }

        _skyFlightRig.Visible = true;
        HideSkyFlightObjects();

        double distance = SkyFlightDisplayDistance();
        float halfSize = SkyFlightHalfSize(distance, snapshot.AngularSizeDeg);
        float intensity = (float)Math.Clamp(snapshot.Intensity01, 0.0, 1.0);
        Vector3 direction = SkyFlightWorldDirection(present.Orientation, snapshot.AzimuthDeg, snapshot.AltitudeDeg);
        Vector3 position = direction * (float)distance;
        // Точка впереди по движению: по ней ориентируется силуэт пролетающего корабля.
        Vector3 ahead = SkyFlightWorldDirection(
            present.Orientation,
            snapshot.AzimuthDeg + snapshot.AngularSpeedDegPerSec,
            snapshot.AltitudeDeg) * (float)distance;

        switch (channel)
        {
            case SkyVisualChannel.Streaks:
                UpdateSkyFlightStreaks(present.Orientation, snapshot, simTime, distance, halfSize);
                break;

            case SkyVisualChannel.ShipModel:
                PlaceSkyFlightShip(position, ahead, halfSize, intensity);
                break;

            case SkyVisualChannel.RockModel:
                PlaceSkyFlightRock(position, halfSize, intensity, snapshot.Id);
                break;

            case SkyVisualChannel.SkyPoint:
                PlaceSkyFlightPoint(position, halfSize * 2.0f, intensity);
                break;

            case SkyVisualChannel.CapsuleModel:
                PlaceSkyFlightCapsule(position, halfSize, intensity);
                break;

            case SkyVisualChannel.DarkDisc:
                PlaceSkyFlightDisc(position, halfSize, intensity);
                break;

            case SkyVisualChannel.SolarFlare:
                PlaceSkyFlightFlare(position, halfSize, intensity);
                break;
        }
    }

    /// <summary>Прячет сцену неба полёта (посадка, сброс смены).</summary>
    private void HideSkyFlightRig()
    {
        if (_skyFlightRig is not null && IsInstanceValid(_skyFlightRig))
        {
            _skyFlightRig.Visible = false;
        }
    }

    private void HideSkyFlightObjects()
    {
        for (int i = 0; i < _skyFlightMeteors.Count; i++)
        {
            _skyFlightMeteors[i].Visible = false;
        }

        if (_skyFlightMeteorRoot is not null)
        {
            _skyFlightMeteorRoot.Visible = false;
        }

        if (_skyFlightShip is not null)
        {
            _skyFlightShip.Visible = false;
        }

        if (_skyFlightRock is not null)
        {
            _skyFlightRock.Visible = false;
        }

        if (_skyFlightPoint is not null)
        {
            _skyFlightPoint.Visible = false;
        }

        if (_skyFlightCapsule is not null)
        {
            _skyFlightCapsule.Visible = false;
        }

        if (_skyFlightDisc is not null)
        {
            _skyFlightDisc.Visible = false;
        }

        if (_skyFlightFlare is not null)
        {
            _skyFlightFlare.Visible = false;
        }

        if (_skyFlightBeacon is not null)
        {
            _skyFlightBeacon.Visible = false;
        }
    }

    private void EnsureSkyFlightRig()
    {
        if (_skyFlightRig is not null && IsInstanceValid(_skyFlightRig))
        {
            return;
        }

        bool lowSpec = PlatformProfile.LowSpec;
        bool themeLowSpec = FlightQuality.LowSpecShaders;

        _skyFlightRig = new Node3D { Name = "SkyFlightEvents", Visible = false };
        AddChild(_skyFlightRig);
        _skyFlightMeteors.Clear();

        // Штрихи: одна и та же геометрия единичного размера, масштаб задаётся в кадре.
        _skyFlightMeteorRoot = new Node3D { Name = "Streaks", Visible = false };
        _skyFlightRig.AddChild(_skyFlightMeteorRoot);
        StandardMaterial3D streakMaterial = SkyMaterial(
            new Color(1.0f, 0.92f, 0.72f),
            0.95f,
            additive: true,
            billboard: false);
        int streaks = SkyEventVisualRules.StreakCount(SkyEventKind.DebrisFall, lowSpec);
        for (int i = 0; i < streaks; i++)
        {
            var streak = new MeshInstance3D
            {
                Name = $"FlightStreak{i}",
                Mesh = new BoxMesh { Size = Vector3.One },
                // Свой материал на штрих: прозрачность гаснет у каждого по своей фазе.
                MaterialOverride = (StandardMaterial3D)streakMaterial.Duplicate(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            _skyFlightMeteorRoot.AddChild(streak);
            _skyFlightMeteors.Add(streak);
        }

        _skyFlightShip = new MeshInstance3D
        {
            Name = "PassingShip",
            Mesh = BuildSkyShipMesh(),
            MaterialOverride = FlightMaterialTheme.Create(
                FlightSurfaceKind.ShipHull,
                new Color(0.55f, 0.58f, 0.62f),
                themeLowSpec,
                _worldSeed),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightShip);
        TrackThemedMesh(_skyFlightShip, FlightSurfaceKind.ShipHull, new Color(0.55f, 0.58f, 0.62f));

        // Навигационный огонь: маленькая аддитивная точка мигает рядом с корпусом.
        _skyFlightBeacon = new MeshInstance3D
        {
            Name = "NavBeacon",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 4, Rings = 2 },
            MaterialOverride = SkyMaterial(new Color(1.0f, 0.36f, 0.30f), 0.9f, additive: true, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightBeacon);

        _skyFlightRock = new MeshInstance3D
        {
            Name = "PassingRock",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 1.6f, RadialSegments = 6, Rings = 4 },
            MaterialOverride = FlightMaterialTheme.Create(
                FlightSurfaceKind.Asteroid,
                new Color(0.36f, 0.33f, 0.30f),
                themeLowSpec,
                _worldSeed),
            Scale = new Vector3(1.0f, 0.72f, 1.15f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightRock);
        TrackThemedMesh(_skyFlightRock, FlightSurfaceKind.Asteroid, new Color(0.36f, 0.33f, 0.30f));

        _skyFlightPoint = new MeshInstance3D
        {
            Name = "PassingPoint",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 6, Rings = 3 },
            MaterialOverride = SkyMaterial(new Color(0.85f, 0.95f, 1.0f), 0.95f, additive: true, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightPoint);

        _skyFlightCapsule = new MeshInstance3D
        {
            Name = "DescentCapsule",
            Mesh = new CapsuleMesh { Radius = 0.5f, Height = 2.2f, RadialSegments = 8, Rings = 3 },
            MaterialOverride = FlightMaterialTheme.Create(
                FlightSurfaceKind.ShipHull,
                new Color(0.72f, 0.72f, 0.70f),
                themeLowSpec,
                _worldSeed),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightCapsule);
        TrackThemedMesh(_skyFlightCapsule, FlightSurfaceKind.ShipHull, new Color(0.72f, 0.72f, 0.70f));

        _skyFlightDisc = new MeshInstance3D
        {
            Name = "EclipseDisc",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 12, Rings = 5 },
            MaterialOverride = SkyMaterial(new Color(0.02f, 0.02f, 0.03f), 1.0f, additive: false, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightDisc);

        _skyFlightFlare = new MeshInstance3D
        {
            Name = "SolarFlare",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 10, Rings = 5 },
            MaterialOverride = SkyMaterial(new Color(1.0f, 0.94f, 0.72f), 0.8f, additive: true, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyFlightRig.AddChild(_skyFlightFlare);
    }

    /// <summary>
    /// Дистанция показа объектов неба в единицах текущей полосы: базис полосы, но не ближе 4 near
    /// и не дальше 45 % far камеры.
    /// </summary>
    private double SkyFlightDisplayDistance()
    {
        double near = _camera is not null ? Math.Max(_camera.Near, 1e-9) : 1e-4;
        double far = _camera is not null ? _camera.Far : near * 1000.0;
        if (!(far > near))
        {
            far = near * 1000.0;
        }

        double baseDistance = _currentBand == FlightRenderBand.Planet
            ? SkyFlightPlanetDistanceKm
            : SkyFlightOrbitDistanceAu;
        double distance = Math.Max(baseDistance, near * SkyFlightDistanceNearFactor);
        distance = Math.Min(distance, far * SkyFlightDistanceFarFactor);
        return Math.Max(distance, near * 2.0);
    }

    /// <summary>Полуразмер объекта в единицах полосы по угловому размеру события.</summary>
    private static float SkyFlightHalfSize(double distance, double angularSizeDeg)
    {
        double clamped = SkyEventVisualRules.RenderAngularSizeDeg(angularSizeDeg, SkyEventSite.Orbit);
        double half = distance * Math.Tan(clamped * Math.PI / 360.0);
        return (float)Math.Max(half, distance * 0.0015);
    }

    private void UpdateSkyFlightStreaks(
        DarkSpace.Core.Systems.Physics.Quaternion orientation,
        SkyEventSnapshot snapshot,
        double simTime,
        double distance,
        float halfSize)
    {
        if (_skyFlightMeteorRoot is null || _skyFlightMeteors.Count == 0)
        {
            return;
        }

        _skyFlightMeteorRoot.Visible = true;
        double seedShift = (snapshot.Id % 4096UL) * 0.001;
        // Угловая скорость у метеоров — скорость самих штрихов, а не дрейф всего неба: берём базовый
        // азимут начала окна, как и на поверхности.
        double baseAzimuth = snapshot.AzimuthDeg
            - (snapshot.AngularSpeedDegPerSec * Math.Max(0.0, simTime - snapshot.StartSeconds));
        float thickness = Math.Max((float)(distance * SkyFlightStreakThickness01), halfSize * 0.15f);
        for (int i = 0; i < _skyFlightMeteors.Count; i++)
        {
            MeshInstance3D streak = _skyFlightMeteors[i];
            double cycle = 2.4 + ((i % 3) * 0.35);
            double phase = ((simTime + seedShift) / cycle) + (i * 0.37);
            double t = phase - Math.Floor(phase);
            double azimuth = baseAzimuth + (i * 9.0) - 22.0 + (t * 16.0);
            double altitude = Math.Clamp(snapshot.AltitudeDeg + 8.0 - (i * 1.5) - (t * 14.0), 5.0, 88.0);
            Vector3 position = SkyFlightWorldDirection(orientation, azimuth, altitude) * (float)distance;
            Vector3 ahead = SkyFlightWorldDirection(orientation, azimuth + 1.2, altitude - 1.8) * (float)distance;
            float fade = (float)Math.Sin(t * Math.PI);
            float length = Math.Max(halfSize * 5.0f * Math.Max(fade, 0.15f), thickness * 4.0f);
            streak.Visible = true;
            streak.Position = position;
            streak.Scale = new Vector3(thickness, thickness, length);
            if (position.DistanceSquaredTo(ahead) > 1e-12f)
            {
                streak.LookAt(ahead, SkyFlightUpReference(ahead - position));
            }

            if (streak.MaterialOverride is StandardMaterial3D material)
            {
                material.AlbedoColor = new Color(1.0f, 0.92f, 0.72f, 0.2f + (0.8f * fade));
            }
        }
    }

    private void PlaceSkyFlightShip(Vector3 position, Vector3 ahead, float halfSize, float intensity)
    {
        if (_skyFlightShip is null)
        {
            return;
        }

        _skyFlightShip.Visible = true;
        _skyFlightShip.Position = position;
        _skyFlightShip.Scale = Vector3.One * (halfSize / SkyFlightShipModelExtent) * (1.2f + (0.2f * intensity));
        if (position.DistanceSquaredTo(ahead) > 1e-12f)
        {
            // Нос модели — −Z: направляем его по касательной движения, чтобы корабль шёл мимо,
            // а не «висел» лицом к игроку.
            _skyFlightShip.LookAt(ahead, SkyFlightUpReference(ahead - position));
        }

        if (_skyFlightBeacon is null)
        {
            return;
        }

        _skyFlightBeacon.Visible = true;
        _skyFlightBeacon.Position = position + (Vector3.Up * (halfSize * 0.35f));
        float blink = (float)((Math.Sin((_skyAnimTime / SkyFlightBeaconPeriodSeconds) * Math.PI * 2.0) + 1.0) * 0.5);
        _skyFlightBeacon.Scale = Vector3.One * Math.Max(halfSize * 0.35f * blink, 0.0001f);
        if (_skyFlightBeacon.MaterialOverride is StandardMaterial3D beacon)
        {
            beacon.AlbedoColor = new Color(1.0f, 0.36f, 0.30f, 0.25f + (0.75f * blink));
        }
    }

    private void PlaceSkyFlightRock(Vector3 position, float halfSize, float intensity, ulong seed)
    {
        if (_skyFlightRock is null)
        {
            return;
        }

        _skyFlightRock.Visible = true;
        _skyFlightRock.Position = position;
        _skyFlightRock.Scale = new Vector3(1.0f, 0.72f, 1.15f) * (halfSize * (1.0f + (0.15f * intensity)));
        // Кувыркание камня — от сида события: детерминированно и без генератора случайных чисел.
        _skyFlightRock.RotationDegrees = new Vector3(
            (seed % 360UL) * 0.25f,
            (seed % 911UL) * 0.5f,
            (seed % 527UL) * 0.75f);
    }

    private void PlaceSkyFlightPoint(Vector3 position, float radius, float intensity)
    {
        if (_skyFlightPoint is null)
        {
            return;
        }

        _skyFlightPoint.Visible = true;
        _skyFlightPoint.Position = position;
        _skyFlightPoint.Scale = Vector3.One * Math.Max(radius * 0.35f, 0.0001f) * (0.9f + (0.2f * intensity));
    }

    private void PlaceSkyFlightCapsule(Vector3 position, float halfSize, float intensity)
    {
        if (_skyFlightCapsule is null)
        {
            return;
        }

        _skyFlightCapsule.Visible = true;
        _skyFlightCapsule.Position = position;
        _skyFlightCapsule.Scale = Vector3.One * (halfSize * 1.2f * (0.9f + (0.2f * intensity)));
        _skyFlightCapsule.RotationDegrees = new Vector3(0.0f, 0.0f, 0.0f);
    }

    private void PlaceSkyFlightDisc(Vector3 position, float halfSize, float intensity)
    {
        if (_skyFlightDisc is null)
        {
            return;
        }

        _skyFlightDisc.Visible = true;
        _skyFlightDisc.Position = position;
        _skyFlightDisc.Scale = Vector3.One * Math.Max(halfSize, 0.0001f) * (0.92f + (0.08f * intensity));
    }

    private void PlaceSkyFlightFlare(Vector3 position, float halfSize, float intensity)
    {
        if (_skyFlightFlare is null)
        {
            return;
        }

        _skyFlightFlare.Visible = true;
        _skyFlightFlare.Position = position;
        _skyFlightFlare.Scale = Vector3.One * Math.Max(halfSize, 0.0001f) * (1.0f + (0.6f * intensity));
        if (_skyFlightFlare.MaterialOverride is StandardMaterial3D material)
        {
            material.AlbedoColor = new Color(1.0f, 0.95f, 0.74f, 0.35f + (0.55f * intensity));
        }
    }

    /// <summary>
    /// Направление события в мире: азимут 0 — по носу корабля, 90 — справа, как в HUD и на площадке.
    /// </summary>
    private static Vector3 SkyFlightWorldDirection(
        DarkSpace.Core.Systems.Physics.Quaternion orientation,
        double azimuthDeg,
        double altitudeDeg)
        => ToGodot(SkyEventDirections.World(orientation, azimuthDeg, altitudeDeg));

    /// <summary>
    /// Опорный «верх» для <c>LookAt</c>: если объект почти в зените, вертикаль вырождается,
    /// поэтому берём боковую ось — иначе поворот меша не определён.
    /// </summary>
    private static Vector3 SkyFlightUpReference(Vector3 direction)
    {
        Vector3 normalized = direction.LengthSquared() > 1e-12f ? direction.Normalized() : Vector3.Forward;
        return Mathf.Abs(normalized.Y) > 0.98f ? Vector3.Right : Vector3.Up;
    }
}
