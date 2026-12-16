using System;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Инварианты единого масштабного слоя представления: физические размеры корабля/станции/планет,
/// угловые размеры, сжатие далёких тел к дальней плоскости и честные форматы HUD.
/// </summary>
public sealed class CosmicScaleTests
{
    private const double AuKm = ScaleModelV2.AuKm;
    private const double IceRadiusKm = 24_592.0;
    private const double StationOrbitKm = 915_345.0;
    private const double FarRatioMax = 2.0e5;
    private const double StartNearKm = 0.005;
    private const double StartFarKm = 1_000.0;
    private const double VerticalFovDeg = 78.0;
    private const double ViewportHeightPx = 480.0;

    [Fact]
    public void Constants_ModelScale_IsRealTwentyMeterShip()
    {
        V2TestKit.Close(0.020, CosmicScale.ShipLengthKm, 1e-12, "длина корабля 20 м");
        V2TestKit.Close(4.70, CosmicScale.DockedShipModelLengthUnits, 1e-12);
        V2TestKit.Close(
            CosmicScale.ShipLengthKm,
            CosmicScale.DockedShipModelLengthUnits * CosmicScale.DockedShipModelScaleKmPerUnit,
            1e-12,
            "масштаб модели даёт ровно 20 м");
        // Станция 2 км: корабль 20 м — в 100 раз меньше радиуса станции.
        double stationRadiusKm = ScaleModelV2.StationRadiusKm;
        V2TestKit.Close(2.0, stationRadiusKm, 1e-12);
        Assert.True(stationRadiusKm / CosmicScale.ShipLengthKm >= 100.0);
        // Раньше модель в полёте масштабировалась 0.075 → ~352.5 м; теперь 0.004255 → 20 м.
        V2TestKit.Close(352.5, 0.075 * CosmicScale.DockedShipModelLengthUnits * 1000.0, 1.0);
        Assert.True(CosmicScale.DockedShipModelScaleKmPerUnit < 0.005);
    }

    [Fact]
    public void PlanetSizeClasses_FollowPhysicalRadiiAndOrdering()
    {
        Assert.Equal(PlanetSizeClass.Dwarf, CosmicScale.ClassifyPlanet(PlanetType.Rocky));
        Assert.Equal(PlanetSizeClass.Terrestrial, CosmicScale.ClassifyPlanet(PlanetType.Oceanic));
        Assert.Equal(PlanetSizeClass.Terrestrial, CosmicScale.ClassifyPlanet(PlanetType.Desert));
        Assert.Equal(PlanetSizeClass.Terrestrial, CosmicScale.ClassifyPlanet(PlanetType.Volcanic));
        Assert.Equal(PlanetSizeClass.SuperEarth, CosmicScale.ClassifyPlanet(PlanetType.Jungle));
        Assert.Equal(PlanetSizeClass.SuperEarth, CosmicScale.ClassifyPlanet(PlanetType.Exotic));
        Assert.Equal(PlanetSizeClass.IceGiant, CosmicScale.ClassifyPlanet(PlanetType.Ice));
        Assert.Equal(PlanetSizeClass.GasGiant, CosmicScale.ClassifyPlanet(PlanetType.GasGiant));

        double rocky = ScaleModelV2.Planet(PlanetType.Rocky).RadiusKm;
        double earth = ScaleModelV2.Planet(PlanetType.Oceanic).RadiusKm;
        double jungle = ScaleModelV2.Planet(PlanetType.Jungle).RadiusKm;
        double ice = ScaleModelV2.Planet(PlanetType.Ice).RadiusKm;
        double gas = ScaleModelV2.Planet(PlanetType.GasGiant).RadiusKm;
        Assert.True(rocky < earth && earth < jungle && jungle < ice && ice < gas);

        Assert.Equal(CosmicScale.ClassifyPlanetRadius(rocky), CosmicScale.ClassifyPlanet(PlanetType.Rocky));
        foreach (PlanetSizeClass value in Enum.GetValues<PlanetSizeClass>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CosmicScale.PlanetClassName(value)));
        }
    }

    [Fact]
    public void HostIcePlanetAtStation_IsVisibleDisk_AndShipIsNegligible()
    {
        // Хозяин станции из стартовой системы: ледяной гигант 24 592 км, орбита станции 915 345 км.
        double planetAngularDeg = CosmicScale.AngularDiameterDegrees(StationOrbitKm, IceRadiusKm);
        V2TestKit.Close(3.078, planetAngularDeg, 0.01, "угловой диаметр планеты на орбите станции");
        double planetPx = CosmicScale.ScreenDiameterPixels(StationOrbitKm, IceRadiusKm, VerticalFovDeg, ViewportHeightPx);
        V2TestKit.Close(15.95, planetPx, 0.2, "диск планеты ~16 логических px (32 px при 1280×960)");
        Assert.InRange(planetPx, 12.0, 24.0);

        // Корабль 20 м на той же дистанции — на 5–6 порядков меньше планеты по углу.
        double shipRadiusKm = CosmicScale.ShipLengthKm * 0.5;
        double shipAngularDeg = CosmicScale.AngularDiameterDegrees(StationOrbitKm, shipRadiusKm);
        Assert.True(planetAngularDeg / shipAngularDeg > 1.0e5);
        V2TestKit.Close(0.0, shipAngularDeg, 1.0e-5);

        // В доке камера отходит на 2 км от центра корабля; модель (0.51 км снаружи швартовного порта)
        // оказывается в 1.49 км от камеры: песчинка ~0.77° меньше диска планеты 3.08°.
        double shipAtDockDeg = CosmicScale.AngularDiameterDegrees(1.49, shipRadiusKm);
        V2TestKit.Close(0.769, shipAtDockDeg, 0.01);
        Assert.True(shipAtDockDeg < planetAngularDeg, "даже в доке корабль меньше диска планеты на небе");
        Assert.True(shipAtDockDeg < 1.0);
    }

    [Fact]
    public void PlanetAtApproach_FillsReasonablePartOfFov()
    {
        // 5 радиусов: планета уже заметно крупнее станции на небе.
        double at5R = CosmicScale.AngularDiameterDegrees(5.0 * IceRadiusKm, IceRadiusKm);
        V2TestKit.Close(23.07, at5R, 0.05, "2·asin(1/5)");
        double px5R = CosmicScale.ScreenDiameterPixels(5.0 * IceRadiusKm, IceRadiusKm, VerticalFovDeg, ViewportHeightPx);
        Assert.True(px5R > 100.0, "на 5R диск планеты занимает >100 px по высоте 480");

        // 1.5 радиуса: поверхность закрывает огромную часть обзора.
        double at15R = CosmicScale.AngularDiameterDegrees(1.5 * IceRadiusKm, IceRadiusKm);
        V2TestKit.Close(83.62, at15R, 0.1, "2·asin(1/1.5)");
        Assert.True(at15R > VerticalFovDeg * 0.9, "на 1.5R планета перекрывает почти весь вертикальный FOV");
        double coverage = Math.Min(1.0, at15R / VerticalFovDeg);
        Assert.InRange(coverage, 0.9, 1.0);
    }

    [Fact]
    public void PlaceBody_AtDock_CompressesToFarWithoutChangingAngularSize()
    {
        double planetAngular = CosmicScale.AngularDiameterDegrees(StationOrbitKm, IceRadiusKm);
        BodyPlacement placement = CosmicScale.PlaceBody(
            StationOrbitKm,
            IceRadiusKm,
            StartFarKm,
            CosmicScale.PlanetFrontFarFraction);

        Assert.True(placement.Compressed);
        Assert.InRange(placement.CompressionFactor, 1e-5, 1e-2);
        V2TestKit.Close(
            CosmicScale.PlanetFrontFarFraction * StartFarKm,
            placement.NearSurfaceKm,
            1e-9,
            "ближняя точка сферы ложится на 0.85·far");
        Assert.True(placement.FarSurfaceKm <= StartFarKm + 1e-9, "сфера целиком впереди far-плоскости");
        Assert.True(placement.NearSurfaceKm > StartNearKm * 10.0, "сжатая сфера не проваливается в near");
        V2TestKit.Close(planetAngular, placement.AngularDiameterDegrees, 1e-9, "угловой размер сохранён");

        // Направление на центр не меняется: сжатие — умножение на положительный коэффициент.
        V2TestKit.Close(StationOrbitKm * placement.CompressionFactor, placement.DistanceKm, 1e-9);
        V2TestKit.Close(IceRadiusKm * placement.CompressionFactor, placement.VisualRadiusKm, 1e-9);
        V2TestKit.Close(1.0, placement.DistanceKm / placement.VisualRadiusKm / (StationOrbitKm / IceRadiusKm), 1e-12);
    }

    [Fact]
    public void PlaceBody_KeepsRealScaleWhenBodyFitsFar()
    {
        // 5R от планеты: near=20 км, far=2·R_Hill (3.66 млн км) — планета влезает без сжатия.
        double distance = 5.0 * IceRadiusKm;
        BodyPlacement nearPlanet = CosmicScale.PlaceBody(
            distance,
            IceRadiusKm,
            3_661_380.0,
            CosmicScale.PlanetFrontFarFraction);
        Assert.False(nearPlanet.Compressed);
        Assert.Equal(1.0, nearPlanet.CompressionFactor);
        Assert.Equal(distance, nearPlanet.DistanceKm);
        Assert.Equal(IceRadiusKm, nearPlanet.VisualRadiusKm);
        V2TestKit.Close(23.07, nearPlanet.AngularDiameterDegrees, 0.05);

        // У поверхности (высота 20 м): ближняя точка впереди far, сжатие не нужно и опасно для near.
        double surfaceDistance = IceRadiusKm + 0.02;
        BodyPlacement atSurface = CosmicScale.PlaceBody(
            surfaceDistance,
            IceRadiusKm,
            1_000.0,
            CosmicScale.PlanetFrontFarFraction);
        Assert.False(atSurface.Compressed);
        Assert.Equal(surfaceDistance, atSurface.DistanceKm);
        Assert.Equal(IceRadiusKm, atSurface.VisualRadiusKm);
    }

    [Fact]
    public void NearSurface_AltitudeSweep_NeverCompressesPlanet()
    {
        // При любой высоте над поверхностью far из near планетарной полосы (ratio 2·10⁵) покрывает
        // ближнюю точку сферы: планета не сжимается и near остаётся корректным.
        foreach (double altitudeKm in new[] { 0.02, 0.1, 1.0, 10.0, 100.0, 1_000.0, 10_000.0 })
        {
            double clearance = altitudeKm;
            double near = CosmicScale.PlanetNearKm(clearance, 0.005, 20.0, 0.02);
            double nominalFar = CosmicScale.PlanetFarKm(0.012235, 3.0e6, 2.0e8);
            double far = CosmicScale.ClampFarByRatioKm(nominalFar, near, FarRatioMax);
            double distance = IceRadiusKm + altitudeKm;
            BodyPlacement placement = CosmicScale.PlaceBody(
                distance,
                IceRadiusKm,
                far,
                CosmicScale.PlanetFrontFarFraction);
            Assert.False(placement.Compressed, $"alt={altitudeKm} км не должно сжимать планету");
            Assert.Equal(distance, placement.DistanceKm);
            Assert.Equal(IceRadiusKm, placement.VisualRadiusKm);
            Assert.True(distance - IceRadiusKm > near, $"alt={altitudeKm}: поверхность за near");
            Assert.True(far <= nominalFar + 1e-6, $"alt={altitudeKm}: far не выше номинала");
            Assert.True(far <= near * FarRatioMax + 1e-6, $"alt={altitudeKm}: far/near в пределах 2·10⁵");
        }
    }

    [Fact]
    public void StationDockClipping_RatioSafe_AndPlanetFitsCompressed()
    {
        // Док: зазор до поверхности станции 0.25 км → near = clamp(0.02·0.25, 0.005, 20) = 0.005 км.
        double near = CosmicScale.PlanetNearKm(0.25, 0.005, 20.0, 0.02);
        V2TestKit.Close(StartNearKm, near, 1e-12);
        double nominalFar = CosmicScale.PlanetFarKm(0.012235, 3.0e6, 2.0e8);
        double far = CosmicScale.ClampFarByRatioKm(nominalFar, near, FarRatioMax);
        V2TestKit.Close(StartFarKm, far, 1e-9, "far поджат до 1000 км для 24-битной глубины/light culler");
        Assert.True(far / near <= FarRatioMax + 1e-6);
        Assert.True(far < StationOrbitKm, "реальная планета за пределами far — нужен impostor/сжатие");

        BodyPlacement placement = CosmicScale.PlaceBody(
            StationOrbitKm,
            IceRadiusKm,
            far,
            CosmicScale.PlanetFrontFarFraction);
        Assert.True(placement.Compressed);
        Assert.True(placement.FarSurfaceKm <= far);
        Assert.True(placement.NearSurfaceKm >= 0.85 * far - 1e-9);

        // Оценка шага 24-битной глубины у сжатой планеты меньше её диаметра — силуэт не рвётся.
        double depthStep = CosmicScale.DepthResolutionKm(placement.DistanceKm, near);
        Assert.True(depthStep < placement.VisualRadiusKm * 2.0);
    }

    [Fact]
    public void StarPlacement_FitsFar_AndStaysBehindCompressedPlanet()
    {
        double starDistanceKm = 0.35 * AuKm;
        double starRadiusKm = ScaleModelV2.StarRadius(SpectralClass.M) * AuKm;
        double planetAngular = CosmicScale.AngularDiameterDegrees(StationOrbitKm, IceRadiusKm);
        double starAngular = CosmicScale.AngularDiameterDegrees(starDistanceKm, starRadiusKm);

        BodyPlacement planet = CosmicScale.PlaceBody(
            StationOrbitKm,
            IceRadiusKm,
            StartFarKm,
            CosmicScale.PlanetFrontFarFraction);
        BodyPlacement star = CosmicScale.PlaceBody(
            starDistanceKm,
            starRadiusKm,
            StartFarKm,
            CosmicScale.StarFrontFarFraction);

        Assert.True(star.Compressed);
        Assert.True(star.FarSurfaceKm <= StartFarKm + 1e-9);
        V2TestKit.Close(CosmicScale.StarFrontFarFraction * StartFarKm, star.NearSurfaceKm, 1e-9);
        V2TestKit.Close(starAngular, star.AngularDiameterDegrees, 1e-9, "угловой диск звезды сохранён");
        Assert.True(star.AngularDiameterDegrees < 1.0, "M-карлик с 0.35 а.е. — маленький диск < 1°");
        Assert.True(planet.AngularDiameterDegrees > star.AngularDiameterDegrees * 3.0);
        Assert.True(
            star.NearSurfaceKm > planet.FarSurfaceKm,
            "звезда глубже сжатой планеты — окклюзия планета перед звездой корректна");
    }

    [Fact]
    public void PlacementSweep_IsContinuous_NoScalePop()
    {
        // При росте far (например, при удалении от станции) сжатая планета плавно возвращается
        // к реальной дистанции/радиусу: угловой размер постоянен, скачка видимого радиуса нет.
        double referenceAngular = CosmicScale.AngularDiameterDegrees(StationOrbitKm, IceRadiusKm);
        double previousVisualRadius = 0.0;
        foreach (double farKm in new[] { 1_000.0, 2_000.0, 10_000.0, 100_000.0, 500_000.0, 900_000.0, 1_100_000.0, 3_661_380.0 })
        {
            BodyPlacement placement = CosmicScale.PlaceBody(
                StationOrbitKm,
                IceRadiusKm,
                farKm,
                CosmicScale.PlanetFrontFarFraction);
            V2TestKit.Close(referenceAngular, placement.AngularDiameterDegrees, 1e-9);
            Assert.True(placement.FarSurfaceKm <= Math.Max(farKm, StationOrbitKm + IceRadiusKm) + 1e-6);
            if (farKm >= 1_100_000.0)
            {
                Assert.False(placement.Compressed, $"far={farKm}: планета уже помещается без сжатия");
                V2TestKit.Close(StationOrbitKm, placement.DistanceKm, 1e-9);
            }
            else
            {
                Assert.True(placement.Compressed, $"far={farKm}: планета сжата");
            }

            if (previousVisualRadius > 0.0)
            {
                // Радиус растёт монотонно с far, без обратного скачка на границе сжатия.
                Assert.True(placement.VisualRadiusKm >= previousVisualRadius - 1e-9);
            }

            previousVisualRadius = placement.VisualRadiusKm;
        }

        // Звезда в P тоже непрерывно масштабируется вместе с far и сохраняет угловой диск.
        double starDistanceKm = 0.35 * AuKm;
        double starRadiusKm = ScaleModelV2.StarRadius(SpectralClass.M) * AuKm;
        double starAngular = CosmicScale.AngularDiameterDegrees(starDistanceKm, starRadiusKm);
        foreach (double farKm in new[] { 1_000.0, 10_000.0, 3_000_000.0, 3_661_380.0 })
        {
            BodyPlacement star = CosmicScale.PlaceBody(
                starDistanceKm,
                starRadiusKm,
                farKm,
                CosmicScale.StarFrontFarFraction);
            V2TestKit.Close(starAngular, star.AngularDiameterDegrees, 1e-9);
            Assert.True(star.FarSurfaceKm <= farKm + 1e-6);
        }
    }

    [Fact]
    public void Formatting_MatchesHonestPhysicalUnits()
    {
        Assert.Equal("—", CosmicScale.FormatDistanceAu(-1.0));
        Assert.Equal("—", CosmicScale.FormatDistanceAu(double.NaN));
        Assert.Equal("—", CosmicScale.FormatDistanceAu(double.PositiveInfinity));
        Assert.Equal("1.5 км", CosmicScale.FormatDistanceAu(1.0e-8));
        Assert.Equal("14960 км", CosmicScale.FormatDistanceAu(1.0e-4));
        Assert.Equal("915345 км", CosmicScale.FormatDistanceAu(StationOrbitKm / AuKm));
        Assert.Equal("0.050 а.е.", CosmicScale.FormatDistanceAu(0.05));
        Assert.Equal("1.000 а.е.", CosmicScale.FormatDistanceAu(1.0));
        Assert.Equal("15.00 а.е.", CosmicScale.FormatDistanceAu(15.0));

        Assert.Equal("0.0200 а.е./с", CosmicScale.FormatSpeedAu(0.02, false));
        Assert.Equal("1.00 а.е./с", CosmicScale.FormatSpeedAu(1.0, true));
        Assert.Equal("0.000 а.е./с", CosmicScale.FormatDeltaVAu(-1.0));
        Assert.Equal("91.0 км", CosmicScale.FormatAltitudeKm(91.0));
        Assert.Equal("0.0 км", CosmicScale.FormatAltitudeKm(-5.0));

        // Честная скорость: 0.02 а.е./игровую секунду = 56.9 км/с в физической эквивалентности (κ).
        V2TestKit.Close(56.88, ScaleModelV2.PhysicalKmPerSecond(0.02), 0.01);
    }

    [Fact]
    public void PlacementAndFormatting_AreDeterministic()
    {
        BodyPlacement first = CosmicScale.PlaceBody(StationOrbitKm, IceRadiusKm, StartFarKm, CosmicScale.PlanetFrontFarFraction);
        BodyPlacement second = CosmicScale.PlaceBody(StationOrbitKm, IceRadiusKm, StartFarKm, CosmicScale.PlanetFrontFarFraction);
        Assert.Equal(first, second);
        Assert.Equal(CosmicScale.FormatDistanceAu(0.005), CosmicScale.FormatDistanceAu(0.005));
        Assert.Equal(CosmicScale.AngularDiameterDegrees(StationOrbitKm, IceRadiusKm), CosmicScale.AngularDiameterDegrees(StationOrbitKm, IceRadiusKm));
    }

    [Fact]
    public void CoreCosmicScaleSource_DoesNotUseForbiddenApis()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "DarkSpace.sln")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }

        Assert.NotNull(dir);
        string file = Path.Combine(dir!, "src", "Core", "Systems", "Orbital", "CosmicScale.cs");
        Assert.True(File.Exists(file), "CosmicScale.cs должен существовать");
        string text = File.ReadAllText(file);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "System.Random",
            "new Random",
            "Guid.NewGuid",
            "GetHashCode",
            "Console.WriteLine",
            "GD.Print",
            "Thread.Sleep",
            ".Result",
            ".Wait(",
        };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }
    }
}
