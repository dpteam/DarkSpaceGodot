using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Gameplay.World;

/// <summary>
/// Геометрия демо-полёта бесшовной сцены в инерциальных координатах AU (double).
/// Заполняется один раз из <see cref="StarSystemModel"/> и детерминированного рельефа.
/// </summary>
public sealed record SeamlessAutopilotGeometry
{
    /// <summary>Центр целевой планеты в момент <c>SimTime</c>, AU.</summary>
    public required Vector3D PlanetCenterAu { get; init; }

    /// <summary>Опорный радиус планеты R, AU.</summary>
    public required double RadiusAu { get; init; }

    /// <summary>Опорный радиус планеты R, км.</summary>
    public required double RadiusKm { get; init; }

    /// <summary>Направление на посадочную площадку от центра планеты.</summary>
    public required Vector3D SiteDir { get; init; }

    /// <summary>Курс посадки (касательный единичный вектор «вперёд»).</summary>
    public required Vector3D HeadingDir { get; init; }

    /// <summary>Правое касательное направление = Heading × SiteDir.</summary>
    public required Vector3D SideRightDir { get; init; }

    /// <summary>Высота рельефа в точке площадки над R, км.</summary>
    public required double SiteTerrainKm { get; init; }

    /// <summary>Радиус поверхности в точке площадки (R + рельеф), AU.</summary>
    public required double SiteSurfaceRadiusAu { get; init; }

    /// <summary>Верх атмосферы над поверхностью, км.</summary>
    public required double AtmoTopKm { get; init; }

    /// <summary>Есть ли станция на орбите целевой планеты (демонстрационный облёт).</summary>
    public required bool HasStation { get; init; }

    /// <summary>Положение станции в момент <c>SimTime</c>, AU.</summary>
    public required Vector3D StationPositionAu { get; init; }

    /// <summary>Радиус дуги облёта станции, км.</summary>
    public required double StationArcRadiusKm { get; init; }

    /// <summary>Полуугол дуги облёта станции, рад.</summary>
    public required double StationArcHalfAngleRad { get; init; }

    /// <summary>Касательное направление дуги облёта станции (единичное).</summary>
    public required Vector3D StationSideDir { get; init; }

    /// <summary>Радиус орбиты станции от центра планеты, км.</summary>
    public required double StationOrbitKm { get; init; }

    /// <summary>Высота начала радиального спуска (после облёта планеты), км.</summary>
    public required double StartAltitudeKm { get; init; }

    /// <summary>Точка обзорной орбитальной позиции (вся система в кадре), AU.</summary>
    public required Vector3D OverviewPositionAu { get; init; }

    /// <summary>Точка, на которую смотрит обзорная камера, AU.</summary>
    public required Vector3D OverviewTargetAu { get; init; }
}

/// <summary>Состояние автопилота в момент демо-времени (чистые данные для рендера).</summary>
/// <param name="CameraPositionAu">Позиция камеры в AU (double).</param>
/// <param name="ShipPositionAu">Позиция корабля в AU (double); совпадает с камерой вне внешнего показа.</param>
/// <param name="Forward">Направление взгляда (мировое, единичное).</param>
/// <param name="Up">Верх камеры (мировое, единичное).</param>
/// <param name="AltitudeKm">Высота камеры/корабля над рельефом площадки, км.</param>
/// <param name="AtmoDensity">Плотность атмосферы у камеры [0, 1].</param>
/// <param name="EntryHeat">Нагрев входа в атмосферу [0, 1].</param>
/// <param name="ShowcaseBlend">Доля внешнего показа посаженного корабля [0, 1].</param>
/// <param name="OverviewShipRigAlpha">Прозрачность орбитального показа корабля [0, 1].</param>
/// <param name="Phase">Название фазы для лога/отладки.</param>
public readonly record struct SeamlessAutoState(
    Vector3D CameraPositionAu,
    Vector3D ShipPositionAu,
    Vector3D Forward,
    Vector3D Up,
    double AltitudeKm,
    double AtmoDensity,
    double EntryHeat,
    double ShowcaseBlend,
    double OverviewShipRigAlpha,
    string Phase);

/// <summary>
/// Детерминированный автопилот бесшовного демо: обзор орбиты → межпланетный бросок к станции →
/// облёт станции → облёт планеты к дневной стороне → вход в атмосферу → посадка → показ корабля
/// на поверхности → взлёт → возврат на орбиту. Чистая функция от демо-времени и геометрии.
/// </summary>
public sealed class SeamlessAutopilot
{
    /// <summary>Длительность полного цикла демо, с.</summary>
    public const double LoopDuration = 53.0;

    /// <summary>Конец обзорной орбитальной фазы, с.</summary>
    public const double OverviewEnd = 5.5;

    /// <summary>Конец межпланетного броска к станции, с.</summary>
    public const double DiveEnd = 11.5;

    /// <summary>Конец облёта станции, с.</summary>
    public const double StationEnd = 15.5;

    /// <summary>Конец облёта планеты к точке спуска, с.</summary>
    public const double SwingEnd = 21.5;

    /// <summary>Момент выхода на верх атмосферы при спуске, с.</summary>
    public const double DescentEnd = 27.0;

    /// <summary>Конец прохождения атмосферы, с.</summary>
    public const double EntryEnd = 32.0;

    /// <summary>Момент касания поверхности, с.</summary>
    public const double TouchdownTime = 35.0;

    /// <summary>Начало взлёта, с.</summary>
    public const double SurfaceEnd = 39.5;

    /// <summary>Конец начального отрыва, с.</summary>
    public const double LiftoffEnd = 41.0;

    /// <summary>Конец подъёма через атмосферу, с.</summary>
    public const double AscentAtmoEnd = 46.0;

    /// <summary>Конец подъёма на высокую орбиту, с.</summary>
    public const double AscentOrbitEnd = 49.0;

    private const double ShowcaseInStart = 34.2;
    private const double ShowcaseInEnd = 35.4;
    private const double ShowcaseOutStart = 38.8;
    private const double ShowcaseOutEnd = 40.2;
    private const double ShowcaseCameraBackKm = 0.015;
    private const double ShowcaseCameraUpKm = 0.0085;
    private const double ShowcaseCameraSideKm = 0.0055;
    private const double ShowcaseTargetForwardKm = 0.014;
    private const double ShowcaseTargetUpKm = 0.0025;

    private readonly SeamlessAutopilotGeometry _geometry;
    private readonly double _entryTopAltitudeKm;
    private readonly double _lowAltitudeKm;
    private readonly double _liftoffAltitudeKm;
    private readonly double _descentStartTime;
    private readonly double[] _descentTimes;
    private readonly double[] _descentHeights;
    private readonly double[] _descentSlopes;
    private readonly double[] _ascentTimes;
    private readonly double[] _ascentHeights;
    private readonly double[] _ascentSlopes;

    /// <summary>Создаёт автопилот для заданной геометрии системы.</summary>
    /// <param name="geometry">Геометрия полёта (double, AU/км).</param>
    public SeamlessAutopilot(SeamlessAutopilotGeometry geometry)
    {
        _geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
        _entryTopAltitudeKm = geometry.AtmoTopKm * 1.15;
        _lowAltitudeKm = Math.Max(2.5, geometry.AtmoTopKm * 0.05);
        _liftoffAltitudeKm = Math.Max(1.0, geometry.AtmoTopKm * 0.012);
        _descentStartTime = geometry.HasStation ? SwingEnd : DiveEnd;

        _descentTimes = new[] { _descentStartTime, DescentEnd, EntryEnd, TouchdownTime };
        _descentHeights = new[]
        {
            Math.Log(1.0 + geometry.StartAltitudeKm),
            Math.Log(1.0 + _entryTopAltitudeKm),
            Math.Log(1.0 + _lowAltitudeKm),
            0.0,
        };
        _descentSlopes = BuildMonotoneSlopes(_descentTimes, _descentHeights);
        _descentSlopes[0] = 0.0;
        _descentSlopes[^1] = 0.0;

        _ascentTimes = new[] { SurfaceEnd, LiftoffEnd, AscentAtmoEnd, AscentOrbitEnd };
        _ascentHeights = new[]
        {
            0.0,
            Math.Log(1.0 + _liftoffAltitudeKm),
            Math.Log(1.0 + _entryTopAltitudeKm),
            Math.Log(1.0 + geometry.StartAltitudeKm),
        };
        _ascentSlopes = BuildMonotoneSlopes(_ascentTimes, _ascentHeights);
        _ascentSlopes[0] = 0.0;
        _ascentSlopes[^1] = 0.0;
    }

    /// <summary>Верхняя граница атмосферного участка (1.15·hTop), км.</summary>
    public double EntryTopAltitudeKm => _entryTopAltitudeKm;

    /// <summary>Высота начала финального захода, км.</summary>
    public double LowAltitudeKm => _lowAltitudeKm;

    /// <summary>Высота начального отрыва, км.</summary>
    public double LiftoffAltitudeKm => _liftoffAltitudeKm;

    /// <summary>
    /// Вычисляет состояние автопилота в момент <paramref name="timeSeconds"/> (цикл по модулю
    /// <see cref="LoopDuration"/>). Детерминировано, без обращений к движку и системным часам.
    /// </summary>
    /// <param name="timeSeconds">Демо-время, с.</param>
    public SeamlessAutoState Evaluate(double timeSeconds)
    {
        double t = timeSeconds % LoopDuration;
        if (t < 0.0)
        {
            t += LoopDuration;
        }

        SeamlessAutopilotGeometry g = _geometry;

        if (t < OverviewEnd)
        {
            Vector3D pos = OverviewPosition(t);
            (Vector3D fwd, Vector3D up) = OverviewOrientation(t, pos);
            return new SeamlessAutoState(pos, pos, fwd, up, double.MaxValue / 8.0, 0.0, 0.0, 0.0, 1.0, "ОРБИТА");
        }

        if (t < DiveEnd)
        {
            double u = (t - OverviewEnd) / (DiveEnd - OverviewEnd);
            double s = SeamlessDeterministic.SmoothStep(0.0, 1.0, u);
            Vector3D from = OverviewPosition(OverviewEnd);
            Vector3D to = DiveTargetPosition();
            Vector3D pos = LogInterpolateAround(from, to, s);
            (Vector3D ovFwd, Vector3D ovUp) = OverviewOrientation(OverviewEnd, from);
            (Vector3D toFwd, Vector3D toUp) = DiveTargetOrientation();
            double blend = SeamlessDeterministic.SmoothStep(0.08, 0.86, u);
            Vector3D fwd = SeamlessDeterministic.SlerpDirection(ovFwd, toFwd, blend);
            Vector3D up = SeamlessDeterministic.SlerpDirection(ovUp, toUp, blend);
            double alt = EstimateAltitudeKm(pos);
            double rig = 1.0 - SeamlessDeterministic.SmoothStep(0.0, 0.20, u);
            string phase = g.HasStation ? "ПЕРЕХОД К СТАНЦИИ" : "ПЕРЕХОД К ПЛАНЕТЕ";
            return new SeamlessAutoState(pos, pos, fwd, up, alt, AtmoDensityFor(alt), 0.0, 0.0, rig, phase);
        }

        if (g.HasStation && t < StationEnd)
        {
            double u = (t - DiveEnd) / (StationEnd - DiveEnd);
            double angle = SeamlessDeterministic.Lerp(-g.StationArcHalfAngleRad, g.StationArcHalfAngleRad, u);
            Vector3D pos = StationArcPosition(angle);
            (Vector3D fwd, Vector3D up) = StationLookOrientation(pos);
            double alt = EstimateAltitudeKm(pos);
            return new SeamlessAutoState(pos, pos, fwd, up, alt, AtmoDensityFor(alt), 0.0, 0.0, 0.0, "СТАНЦИЯ НА ОРБИТЕ");
        }

        if (g.HasStation && t < SwingEnd)
        {
            double swingU = (t - StationEnd) / (SwingEnd - StationEnd);
            double s = SeamlessDeterministic.SmoothStep(0.0, 1.0, swingU);
            Vector3D from = StationArcPosition(g.StationArcHalfAngleRad);
            Vector3D to = RadialPosition(g.StartAltitudeKm);
            Vector3D pos = LogInterpolateAround(from, to, s);

            (Vector3D stationFwd, Vector3D stationUp) = StationLookOrientation(from);
            (Vector3D siteFwd, Vector3D siteUp) = SiteLookOrientation(pos);
            double startBlend = SeamlessDeterministic.SmoothStep(0.0, 0.35, swingU);
            Vector3D fwd = SeamlessDeterministic.SlerpDirection(stationFwd, siteFwd, startBlend);
            Vector3D up = SeamlessDeterministic.SlerpDirection(stationUp, siteUp, startBlend);
            (Vector3D radialFwd, Vector3D radialUp) = RadialOrientation(g.StartAltitudeKm);
            double endBlend = SeamlessDeterministic.SmoothStep(0.72, 1.0, swingU);
            fwd = SeamlessDeterministic.SlerpDirection(fwd, radialFwd, endBlend);
            up = SeamlessDeterministic.SlerpDirection(up, radialUp, endBlend);
            double alt = EstimateAltitudeKm(pos);
            return new SeamlessAutoState(pos, pos, fwd, up, alt, AtmoDensityFor(alt), 0.0, 0.0, 0.0, "ОБЛЁТ ПЛАНЕТЫ");
        }

        if (t < TouchdownTime)
        {
            double h = DescentAltitude(t);
            Vector3D shipPos = RadialPosition(h);
            (Vector3D fwd, Vector3D up) = RadialOrientation(h);
            Vector3D pos = shipPos;
            double showcase = ApplyShowcase(t, shipPos, ref pos, ref fwd, ref up);
            double alt = SeamlessDeterministic.Lerp(h, ShowcaseCameraUpKm, showcase);
            double density = AtmoDensityFor(alt);
            double heat = HeatShape(density);
            string phase;
            if (t < DescentEnd)
            {
                phase = "СПУСК С ОРБИТЫ";
            }
            else if (t < EntryEnd)
            {
                phase = "ВХОД В АТМОСФЕРУ";
            }
            else
            {
                phase = showcase > 0.25 ? "ЗАХОД НА ПОСАДКУ" : "СНИЖЕНИЕ";
            }

            return new SeamlessAutoState(pos, shipPos, fwd, up, alt, density, heat, showcase, 0.0, phase);
        }

        if (t < SurfaceEnd)
        {
            Vector3D shipPos = RadialPosition(0.0);
            (Vector3D fwd, Vector3D up) = RadialOrientation(0.0);
            Vector3D pos = shipPos;
            double showcase = ApplyShowcase(t, shipPos, ref pos, ref fwd, ref up);
            double alt = SeamlessDeterministic.Lerp(0.0, ShowcaseCameraUpKm, showcase);
            double density = AtmoDensityFor(alt);
            return new SeamlessAutoState(pos, shipPos, fwd, up, alt, density, 0.0, showcase, 0.0, "ПОВЕРХНОСТЬ");
        }

        if (t < AscentOrbitEnd)
        {
            double h = AscentAltitude(t);
            Vector3D shipPos = RadialPosition(h);
            (Vector3D fwd, Vector3D up) = RadialOrientation(h);
            Vector3D pos = shipPos;
            double showcase = ApplyShowcase(t, shipPos, ref pos, ref fwd, ref up);
            double alt = SeamlessDeterministic.Lerp(h, ShowcaseCameraUpKm, showcase);
            double density = AtmoDensityFor(alt);
            double heat = HeatShape(density) * 0.42;
            string phase = t < LiftoffEnd
                ? "ОТРЫВ ОТ ПОВЕРХНОСТИ"
                : t < AscentAtmoEnd ? "ВЫХОД ИЗ АТМОСФЕРЫ" : "ПОДЪЁМ НА ОРБИТУ";
            return new SeamlessAutoState(pos, shipPos, fwd, up, alt, density, heat, showcase, 0.0, phase);
        }

        double u2 = (t - AscentOrbitEnd) / (LoopDuration - AscentOrbitEnd);
        double s2 = SeamlessDeterministic.SmoothStep(0.0, 1.0, u2);
        Vector3D start = RadialPosition(g.StartAltitudeKm);
        Vector3D endPos = OverviewPosition(t);
        Vector3D outPos = start + ((endPos - start) * s2);
        (Vector3D startFwd, Vector3D startUp) = RadialOrientation(g.StartAltitudeKm);
        (Vector3D endFwd, Vector3D endUp) = OverviewOrientation(t, endPos);
        double blend2 = SeamlessDeterministic.SmoothStep(0.08, 0.88, u2);
        Vector3D outFwd = SeamlessDeterministic.SlerpDirection(startFwd, endFwd, blend2);
        Vector3D outUp = SeamlessDeterministic.SlerpDirection(startUp, endUp, blend2);
        double rigAlpha = SeamlessDeterministic.SmoothStep(0.62, 1.0, u2);
        return new SeamlessAutoState(outPos, outPos, outFwd, outUp, double.MaxValue / 8.0, 0.0, 0.0, 0.0, rigAlpha, "ВОЗВРАТ НА ОРБИТУ");
    }

    /// <summary>Высота спуска в момент t ∈ [descentStart, TouchdownTime], км над рельефом площадки.</summary>
    /// <param name="timeSeconds">Демо-время, с.</param>
    public double DescentAltitude(double timeSeconds)
    {
        double t = Math.Clamp(timeSeconds, _descentTimes[0], _descentTimes[^1]);
        double logged = EvaluateHermite(_descentTimes, _descentHeights, _descentSlopes, t);
        return Math.Max(0.0, Math.Exp(logged) - 1.0);
    }

    /// <summary>Высота подъёма в момент t ∈ [SurfaceEnd, AscentOrbitEnd], км над рельефом площадки.</summary>
    /// <param name="timeSeconds">Демо-время, с.</param>
    public double AscentAltitude(double timeSeconds)
    {
        double t = Math.Clamp(timeSeconds, _ascentTimes[0], _ascentTimes[^1]);
        double logged = EvaluateHermite(_ascentTimes, _ascentHeights, _ascentSlopes, t);
        return Math.Max(0.0, Math.Exp(logged) - 1.0);
    }

    /// <summary>Позиция на радиальной траектории для высоты h над рельефом площадки.</summary>
    /// <param name="altitudeKm">Высота над рельефом площадки, км.</param>
    public Vector3D RadialPosition(double altitudeKm)
    {
        SeamlessAutopilotGeometry g = _geometry;
        double radiusAu = g.SiteSurfaceRadiusAu + (Math.Max(0.0, altitudeKm) / ScaleModelV2.AuKm);
        return g.PlanetCenterAu + (g.SiteDir * radiusAu);
    }

    /// <summary>Ориентация (взгляд/верх) при радиальном спуске или подъёме на высоте h.</summary>
    /// <param name="altitudeKm">Высота над рельефом площадки, км.</param>
    public (Vector3D Forward, Vector3D Up) RadialOrientation(double altitudeKm)
    {
        SeamlessAutopilotGeometry g = _geometry;
        double s1 = Math.Pow(SeamlessDeterministic.SmoothStep(_lowAltitudeKm, g.AtmoTopKm, altitudeKm), 0.62);
        double s2 = SeamlessDeterministic.SmoothStep(g.AtmoTopKm, Math.Max(g.AtmoTopKm * 4.0, _lowAltitudeKm * 40.0), altitudeKm);
        double pitchDeg = 4.0 + (44.0 * s1) + (40.0 * s2);
        double pitch = pitchDeg * Math.PI / 180.0;
        Vector3D forward = ((g.HeadingDir * Math.Cos(pitch)) - (g.SiteDir * Math.Sin(pitch))).Normalized();
        Vector3D up = ((g.SiteDir * Math.Cos(pitch)) + (g.HeadingDir * Math.Sin(pitch))).Normalized();
        return (forward, up);
    }

    /// <summary>Плотность атмосферы для высоты над рельефом площадки (0 — вакуум, 1 — у поверхности).</summary>
    /// <param name="altitudeKm">Высота, км.</param>
    public double AtmoDensityFor(double altitudeKm)
    {
        double h = Math.Max(0.0, altitudeKm);
        double top = _geometry.AtmoTopKm;
        if (top <= 0.0 || h >= top)
        {
            return 0.0;
        }

        return Math.Pow(1.0 - (h / top), 1.35);
    }

    /// <summary>Форма нагрева входа по плотности атмосферы: 0 у краёв, максимум в середине входа.</summary>
    /// <param name="density">Плотность атмосферы [0, 1].</param>
    public static double HeatShape(double density)
        => SeamlessDeterministic.SmoothStep(0.02, 0.22, density) * (1.0 - SeamlessDeterministic.SmoothStep(0.32, 0.78, density));

    private Vector3D DiveTargetPosition()
    {
        SeamlessAutopilotGeometry g = _geometry;
        if (g.HasStation)
        {
            return StationArcPosition(-g.StationArcHalfAngleRad);
        }

        return RadialPosition(g.StartAltitudeKm);
    }

    private (Vector3D Forward, Vector3D Up) DiveTargetOrientation()
    {
        SeamlessAutopilotGeometry g = _geometry;
        if (g.HasStation)
        {
            return StationLookOrientation(StationArcPosition(-g.StationArcHalfAngleRad));
        }

        return RadialOrientation(g.StartAltitudeKm);
    }

    /// <summary>Позиция камеры на дуге облёта станции (угол от радиального направления планеты).</summary>
    /// <param name="angleRad">Угол на дуге, рад.</param>
    public Vector3D StationArcPosition(double angleRad)
    {
        SeamlessAutopilotGeometry g = _geometry;
        Vector3D radial = (g.StationPositionAu - g.PlanetCenterAu).Normalized();
        Vector3D offset = ((radial * Math.Cos(angleRad)) + (g.StationSideDir * Math.Sin(angleRad))) * (g.StationArcRadiusKm / ScaleModelV2.AuKm);
        return g.StationPositionAu + offset;
    }

    private (Vector3D Forward, Vector3D Up) StationLookOrientation(Vector3D cameraPositionAu)
    {
        SeamlessAutopilotGeometry g = _geometry;
        Vector3D forward = (g.StationPositionAu - cameraPositionAu).Normalized();
        Vector3D radial = (cameraPositionAu - g.PlanetCenterAu).Normalized();
        Vector3D up = (radial - (forward * Vector3D.Dot(radial, forward))).Normalized();
        if (up.Length <= 0.0)
        {
            up = new Vector3D(0.0, 1.0, 0.0);
        }

        return (forward, up);
    }

    private (Vector3D Forward, Vector3D Up) SiteLookOrientation(Vector3D cameraPositionAu)
    {
        SeamlessAutopilotGeometry g = _geometry;
        Vector3D siteGround = g.PlanetCenterAu + (g.SiteDir * g.SiteSurfaceRadiusAu);
        Vector3D forward = (siteGround - cameraPositionAu).Normalized();
        Vector3D up = (g.SiteDir - (forward * Vector3D.Dot(g.SiteDir, forward))).Normalized();
        if (up.Length <= 0.0)
        {
            up = g.HeadingDir;
        }

        return (forward, up);
    }

    private Vector3D LogInterpolateAround(Vector3D fromAu, Vector3D toAu, double s)
    {
        SeamlessAutopilotGeometry g = _geometry;
        Vector3D fromRel = fromAu - g.PlanetCenterAu;
        Vector3D toRel = toAu - g.PlanetCenterAu;
        double startDistance = Math.Max(fromRel.Length, 1e-12);
        double endDistance = Math.Max(toRel.Length, 1e-12);
        double distance = startDistance * Math.Pow(endDistance / startDistance, s);
        Vector3D dir = SeamlessDeterministic.SlerpDirection(fromRel.Normalized(), toRel.Normalized(), s);
        return g.PlanetCenterAu + (dir * distance);
    }

    private double ApplyShowcase(double t, Vector3D shipPos, ref Vector3D pos, ref Vector3D fwd, ref Vector3D up)
    {
        double showIn = SeamlessDeterministic.SmoothStep(ShowcaseInStart, ShowcaseInEnd, t);
        double showOut = SeamlessDeterministic.SmoothStep(ShowcaseOutStart, ShowcaseOutEnd, t);
        double showcase = showIn * (1.0 - showOut);
        if (showcase <= 1e-6)
        {
            return 0.0;
        }

        SeamlessAutopilotGeometry g = _geometry;
        Vector3D camPos = shipPos + ((g.HeadingDir * -ShowcaseCameraBackKm)
            + (g.SiteDir * ShowcaseCameraUpKm)
            + (g.SideRightDir * ShowcaseCameraSideKm)) * (1.0 / ScaleModelV2.AuKm);
        Vector3D target = shipPos + ((g.HeadingDir * ShowcaseTargetForwardKm) + (g.SiteDir * ShowcaseTargetUpKm))
            * (1.0 / ScaleModelV2.AuKm);
        Vector3D showFwd = (target - camPos).Normalized();
        Vector3D showUp = (g.SiteDir - (showFwd * Vector3D.Dot(g.SiteDir, showFwd))).Normalized();
        if (showUp.Length <= 0.0)
        {
            showUp = g.HeadingDir;
        }

        pos = pos + ((camPos - pos) * showcase);
        fwd = SeamlessDeterministic.SlerpDirection(fwd, showFwd, showcase);
        up = SeamlessDeterministic.SlerpDirection(up, showUp, showcase);
        return showcase;
    }

    private double EstimateAltitudeKm(Vector3D positionAu)
    {
        SeamlessAutopilotGeometry g = _geometry;
        double distance = (positionAu - g.PlanetCenterAu).Length * ScaleModelV2.AuKm;
        return Math.Max(0.0, distance - (g.SiteSurfaceRadiusAu * ScaleModelV2.AuKm));
    }

    private Vector3D OverviewPosition(double t)
    {
        double w = Math.Tau * t / LoopDuration;
        Vector3D drift = new(
            0.10 * (Math.Cos(w) - 1.0),
            0.04 * Math.Sin(2.0 * w),
            0.10 * Math.Sin(w));
        return _geometry.OverviewPositionAu + drift;
    }

    private (Vector3D Forward, Vector3D Up) OverviewOrientation(double t, Vector3D positionAu)
    {
        Vector3D forward = (_geometry.OverviewTargetAu - positionAu).Normalized();
        var worldUp = new Vector3D(0.0, 1.0, 0.0);
        Vector3D up = (worldUp - (forward * Vector3D.Dot(worldUp, forward))).Normalized();
        if (up.Length <= 0.0)
        {
            up = new Vector3D(0.0, 0.0, -1.0);
        }

        return (forward, up);
    }

    private static double[] BuildMonotoneSlopes(double[] times, double[] values)
    {
        int n = times.Length;
        var slopes = new double[n];
        if (n < 2)
        {
            return slopes;
        }

        var intervals = new double[n - 1];
        for (int i = 0; i < n - 1; i++)
        {
            intervals[i] = (values[i + 1] - values[i]) / (times[i + 1] - times[i]);
        }

        slopes[0] = intervals[0];
        slopes[n - 1] = intervals[n - 2];
        for (int i = 1; i < n - 1; i++)
        {
            if (intervals[i - 1] * intervals[i] <= 0.0)
            {
                slopes[i] = 0.0;
            }
            else
            {
                double h0 = times[i] - times[i - 1];
                double h1 = times[i + 1] - times[i];
                double w1 = (2.0 * h1) + h0;
                double w2 = h1 + (2.0 * h0);
                slopes[i] = (w1 + w2) / ((w1 / intervals[i - 1]) + (w2 / intervals[i]));
            }
        }

        return slopes;
    }

    private static double EvaluateHermite(double[] times, double[] values, double[] slopes, double t)
    {
        int n = times.Length;
        if (t <= times[0])
        {
            return values[0];
        }

        if (t >= times[n - 1])
        {
            return values[n - 1];
        }

        int i = 0;
        while (i < n - 2 && t > times[i + 1])
        {
            i++;
        }

        double h = times[i + 1] - times[i];
        double u = (t - times[i]) / h;
        double u2 = u * u;
        double u3 = u2 * u;
        double h00 = (2.0 * u3) - (3.0 * u2) + 1.0;
        double h10 = u3 - (2.0 * u2) + u;
        double h01 = (-2.0 * u3) + (3.0 * u2);
        double h11 = u3 - u2;
        return (h00 * values[i]) + (h10 * h * slopes[i]) + (h01 * values[i + 1]) + (h11 * h * slopes[i + 1]);
    }
}
