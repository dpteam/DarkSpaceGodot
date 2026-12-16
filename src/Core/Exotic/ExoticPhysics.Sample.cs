using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Exotic;

public static partial class ExoticPhysics
{
    /// <summary>
    /// Возвращает полный срез физики объекта в точке <paramref name="positionAu"/>
    /// (относительно центра объекта) и момент времени <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение точки относительно центра объекта, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <returns>Детерминированный снимок полей и опасностей.</returns>
    public static ExoticSample SampleAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double timeSeconds)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));

        double distance = positionAu.Length;
        double surfaceRadius = SurfaceRadiusAu(definition);
        Vector3D gravity = GravityAt(definition, positionAu);
        double gravityMagnitude = gravity.Length;
        double g = ScaleModelV2.StandardGravity;
        double tidal = TidalAccelerationAcrossShip(definition, positionAu);
        double flux = RadiationFluxAt(definition, positionAu, timeSeconds);
        double flare = FlareIntensityAt(definition, timeSeconds);
        double windDensity = StellarWindDensityAt(definition, positionAu);
        double windPressure = StellarWindPressureAt(definition, positionAu);
        double magnetic = MagneticFieldAt(definition, positionAu);
        double diskPeak = AccretionDiskPeakTemperature(definition);

        double diskTemperature = 0.0;
        ExoticColor diskColor = ExoticColor.Black;
        if (definition.Kind == ExoticObjectKind.BlackHole && IsInAccretionDisk(definition, positionAu))
        {
            double cylindrical = System.Math.Sqrt((positionAu.X * positionAu.X) + (positionAu.Y * positionAu.Y));
            diskTemperature = AccretionDiskTemperature(definition, cylindrical);
            diskColor = diskTemperature > 0.0 ? BlackbodyColor(diskTemperature) : ExoticColor.Black;
        }

        bool insideAtmosphere = IsInsideAtmosphereRadius(definition, positionAu);
        double atmosphereDensity = insideAtmosphere ? AtmosphereDensityAt(definition, positionAu) : 0.0;
        double atmospherePressure = insideAtmosphere ? AtmospherePressureAt(definition, positionAu) : 0.0;
        bool insideHorizon = definition.Kind == ExoticObjectKind.BlackHole && distance <= HorizonRadiusAu(definition);

        return new ExoticSample
        {
            DefinitionId = definition.Id,
            Kind = definition.Kind,
            RelativePositionAu = positionAu,
            DistanceAu = distance,
            AltitudeAu = distance - surfaceRadius,
            SurfaceRadiusAu = surfaceRadius,
            GravityAcceleration = gravity,
            GravityMagnitudeAuS2 = gravityMagnitude,
            GravityG = gravityMagnitude / g,
            TidalTensor = TidalTensorAt(definition, positionAu),
            TidalAccelerationAuS2 = tidal,
            TidalAccelerationG = tidal / g,
            RadiationFluxWPerM2 = flux,
            DoseRateSvPerGameSecond = flux * DoseRateSvPerGameSecondPerFlux,
            PulsePhase = PulsePhase(definition, timeSeconds),
            BeamVisibility = BeamVisibilityAt(definition, positionAu, timeSeconds),
            FlareIntensity01 = flare,
            MagneticFieldTesla = magnetic,
            DiskTemperatureKelvin = diskTemperature,
            DiskPeakTemperatureKelvin = diskPeak,
            DiskColor = diskColor,
            AtmosphereDensityKgM3 = atmosphereDensity,
            AtmospherePressurePascal = atmospherePressure,
            StellarWindDensityKgM3 = windDensity,
            StellarWindPressurePascal = windPressure,
            InsideAtmosphere = insideAtmosphere,
            InsideHorizon = insideHorizon,
            HazardFlags = HazardFlagsAt(definition, positionAu, timeSeconds),
            HazardLevel = HazardLevelAt(definition, positionAu, timeSeconds),
        };
    }

    /// <summary>
    /// Возвращает срез физики экземпляра объекта в мировой точке и момент времени:
    /// позиция экземпляра вычисляется по его орбите/локальной позиции, затем вызывается
    /// <see cref="SampleAt(ExoticObjectDefinition, Vector3D, double)"/> для относительной позиции.
    /// </summary>
    /// <param name="instance">Экземпляр экзотического объекта с определением из каталога.</param>
    /// <param name="worldPositionAu">Мировая позиция точки, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static ExoticSample SampleAt(
        ExoticObjectInstance instance,
        Vector3D worldPositionAu,
        double timeSeconds)
    {
        System.ArgumentNullException.ThrowIfNull(instance);
        RequireFiniteVector(worldPositionAu, nameof(worldPositionAu));
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        ExoticObjectDefinition definition = ExoticCatalog.Get(instance.DefinitionId);
        double sampleTime = timeSeconds + instance.TimeOffsetSeconds;
        Vector3D center = instance.PositionAt(timeSeconds);
        return SampleAt(definition, worldPositionAu - center, sampleTime);
    }
}
