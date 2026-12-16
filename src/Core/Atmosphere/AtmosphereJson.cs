using System;
using System.IO;
using System.Globalization;
using DarkSpace.Core.Data;
using Newtonsoft.Json;

namespace DarkSpace.Core.Atmosphere;

/// <summary>
/// Детерминированный JSON round-trip профилей атмосферы, профиля корабля и состояний
/// (версия схемы, строгая проверка, инвариантная культура).
/// </summary>
/// <remarks>
/// Формат: <c>Formatting.None</c>, <c>CultureInfo.InvariantCulture</c>, <c>TypeNameHandling.None</c>,
/// без дат и ГПСЧ. Все поля обязательны; версия схемы должна совпадать с <see cref="CurrentSchemaVersion"/>;
/// нефинитные, отрицательные или логически несогласованные значения отвергаются
/// <see cref="InvalidDataException"/> (битые данные не «лечатся» молча — для мягкой нормализации
/// предназначены <see cref="AtmosphereProfile.Clamped"/> и <see cref="ShipAtmosphereProfile.Clamped"/>).
/// </remarks>
public static class AtmosphereJson
{
    /// <summary>Текущая версия схемы JSON модуля атмосферы.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
        FloatParseHandling = FloatParseHandling.Double,
        DateParseHandling = DateParseHandling.None,
    };

    /// <summary>Сериализует профиль атмосферы в JSON (инвариантная культура).</summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <returns>Детерминированная JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static string ProfileToJson(AtmosphereProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var dto = new AtmosphereProfileDto
        {
            SchemaVersion = CurrentSchemaVersion,
            PlanetType = profile.PlanetType,
            AtmosphereClass = profile.AtmosphereClass,
            CompositionCode = profile.CompositionCode,
            CompositionDescription = profile.CompositionDescription,
            MeanMolarMassGPerMol = profile.MeanMolarMassGPerMol,
            HasAtmosphere = profile.HasAtmosphere,
            HasSolidSurface = profile.HasSolidSurface,
            SurfaceGravityMps2 = profile.SurfaceGravityMps2,
            SurfacePressureKPa = profile.SurfacePressureKPa,
            SurfaceDensityKgM3 = profile.SurfaceDensityKgM3,
            SurfaceTemperatureK = profile.SurfaceTemperatureK,
            LapseRateKPerKm = profile.LapseRateKPerKm,
            TemperatureFloorK = profile.TemperatureFloorK,
            ScaleHeightKm = profile.ScaleHeightKm,
            TopAltitudeKm = profile.TopAltitudeKm,
            TroposphereTopKm = profile.TroposphereTopKm,
            StratosphereTopKm = profile.StratosphereTopKm,
            MesosphereTopKm = profile.MesosphereTopKm,
            EntryHeatCoefficient = profile.EntryHeatCoefficient,
            SurfaceHeatFluxWPerM2 = profile.SurfaceHeatFluxWPerM2,
            SurfaceHeatTransferWPerM2K = profile.SurfaceHeatTransferWPerM2K,
            SurfaceRadiationSvPerHour = profile.SurfaceRadiationSvPerHour,
            SurfaceToxicity = profile.SurfaceToxicity,
            TurbulenceFactor = profile.TurbulenceFactor,
            MaxDepthKm = profile.MaxDepthKm,
        };
        return JsonConvert.SerializeObject(dto, Settings);
    }

    /// <summary>Десериализует и строго проверяет профиль атмосферы.</summary>
    /// <param name="json">JSON, полученный из <see cref="ProfileToJson"/>.</param>
    /// <returns>Восстановленный профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет неверную версию или некорректные поля.</exception>
    public static AtmosphereProfile ProfileFromJson(string json)
    {
        AtmosphereProfileDto dto = Deserialize<AtmosphereProfileDto>(json, "профиль атмосферы");
        ValidateProfile(dto);
        return new AtmosphereProfile
        {
            PlanetType = dto.PlanetType,
            AtmosphereClass = dto.AtmosphereClass,
            CompositionCode = dto.CompositionCode!,
            CompositionDescription = dto.CompositionDescription!,
            MeanMolarMassGPerMol = dto.MeanMolarMassGPerMol,
            HasAtmosphere = dto.HasAtmosphere,
            HasSolidSurface = dto.HasSolidSurface,
            SurfaceGravityMps2 = dto.SurfaceGravityMps2,
            SurfacePressureKPa = dto.SurfacePressureKPa,
            SurfaceDensityKgM3 = dto.SurfaceDensityKgM3,
            SurfaceTemperatureK = dto.SurfaceTemperatureK,
            LapseRateKPerKm = dto.LapseRateKPerKm,
            TemperatureFloorK = dto.TemperatureFloorK,
            ScaleHeightKm = dto.ScaleHeightKm,
            TopAltitudeKm = dto.TopAltitudeKm,
            TroposphereTopKm = dto.TroposphereTopKm,
            StratosphereTopKm = dto.StratosphereTopKm,
            MesosphereTopKm = dto.MesosphereTopKm,
            EntryHeatCoefficient = dto.EntryHeatCoefficient,
            SurfaceHeatFluxWPerM2 = dto.SurfaceHeatFluxWPerM2,
            SurfaceHeatTransferWPerM2K = dto.SurfaceHeatTransferWPerM2K,
            SurfaceRadiationSvPerHour = dto.SurfaceRadiationSvPerHour,
            SurfaceToxicity = dto.SurfaceToxicity,
            TurbulenceFactor = dto.TurbulenceFactor,
            MaxDepthKm = dto.MaxDepthKm,
        };
    }

    /// <summary>Сериализует профиль корабля в JSON.</summary>
    /// <param name="ship">Профиль корабля.</param>
    /// <returns>Детерминированная JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="ship"/> равен <see langword="null"/>.</exception>
    public static string ShipProfileToJson(ShipAtmosphereProfile ship)
    {
        ArgumentNullException.ThrowIfNull(ship);
        var dto = new ShipProfileDto
        {
            SchemaVersion = CurrentSchemaVersion,
            HullMassKg = ship.HullMassKg,
            DragAreaM2 = ship.DragAreaM2,
            DragCoefficient = ship.DragCoefficient,
            HullAreaM2 = ship.HullAreaM2,
            Absorptivity = ship.Absorptivity,
            ThermalCapacityJPerK = ship.ThermalCapacityJPerK,
            MaxHullTemperatureK = ship.MaxHullTemperatureK,
            MinHullTemperatureK = ship.MinHullTemperatureK,
            InitialHullTemperatureK = ship.InitialHullTemperatureK,
            ActiveCoolingPowerW = ship.ActiveCoolingPowerW,
            ActiveHeatingPowerW = ship.ActiveHeatingPowerW,
            ThermalInsulationFactor = ship.ThermalInsulationFactor,
            AblationThresholdWPerM2 = ship.AblationThresholdWPerM2,
            MaxHeatFluxWPerM2 = ship.MaxHeatFluxWPerM2,
            AblationEnergyJPerKg = ship.AblationEnergyJPerKg,
            AblatorMassKg = ship.AblatorMassKg,
            EntryHeatCoupling = ship.EntryHeatCoupling,
            HullDamageRatePerSec = ship.HullDamageRatePerSec,
            HullOverheatDamageRatePerSec = ship.HullOverheatDamageRatePerSec,
            HullColdDamageRatePerSec = ship.HullColdDamageRatePerSec,
            ReinforcedHeatShieldFactor = ship.ReinforcedHeatShieldFactor,
            RadiationToleranceSvPerHour = ship.RadiationToleranceSvPerHour,
            RadiationShieldFactor = ship.RadiationShieldFactor,
            RadiationDamageRatePerSec = ship.RadiationDamageRatePerSec,
            ToxicityTolerance = ship.ToxicityTolerance,
            ToxicFilterFactor = ship.ToxicFilterFactor,
            ToxicityDamageRatePerSec = ship.ToxicityDamageRatePerSec,
            MaxPressureKPa = ship.MaxPressureKPa,
            CrushDamageRatePerSec = ship.CrushDamageRatePerSec,
            BuoyantDensityKgM3 = ship.BuoyantDensityKgM3,
            ReferenceEntrySpeedKmPerSec = ship.ReferenceEntrySpeedKmPerSec,
        };
        return JsonConvert.SerializeObject(dto, Settings);
    }

    /// <summary>Десериализует и строго проверяет профиль корабля.</summary>
    /// <param name="json">JSON, полученный из <see cref="ShipProfileToJson"/>.</param>
    /// <returns>Восстановленный профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет неверную версию или некорректные поля.</exception>
    public static ShipAtmosphereProfile ShipProfileFromJson(string json)
    {
        ShipProfileDto dto = Deserialize<ShipProfileDto>(json, "профиль корабля");
        ValidateShipProfile(dto);
        return new ShipAtmosphereProfile
        {
            HullMassKg = dto.HullMassKg,
            DragAreaM2 = dto.DragAreaM2,
            DragCoefficient = dto.DragCoefficient,
            HullAreaM2 = dto.HullAreaM2,
            Absorptivity = dto.Absorptivity,
            ThermalCapacityJPerK = dto.ThermalCapacityJPerK,
            MaxHullTemperatureK = dto.MaxHullTemperatureK,
            MinHullTemperatureK = dto.MinHullTemperatureK,
            InitialHullTemperatureK = dto.InitialHullTemperatureK,
            ActiveCoolingPowerW = dto.ActiveCoolingPowerW,
            ActiveHeatingPowerW = dto.ActiveHeatingPowerW,
            ThermalInsulationFactor = dto.ThermalInsulationFactor,
            AblationThresholdWPerM2 = dto.AblationThresholdWPerM2,
            MaxHeatFluxWPerM2 = dto.MaxHeatFluxWPerM2,
            AblationEnergyJPerKg = dto.AblationEnergyJPerKg,
            AblatorMassKg = dto.AblatorMassKg,
            EntryHeatCoupling = dto.EntryHeatCoupling,
            HullDamageRatePerSec = dto.HullDamageRatePerSec,
            HullOverheatDamageRatePerSec = dto.HullOverheatDamageRatePerSec,
            HullColdDamageRatePerSec = dto.HullColdDamageRatePerSec,
            ReinforcedHeatShieldFactor = dto.ReinforcedHeatShieldFactor,
            RadiationToleranceSvPerHour = dto.RadiationToleranceSvPerHour,
            RadiationShieldFactor = dto.RadiationShieldFactor,
            RadiationDamageRatePerSec = dto.RadiationDamageRatePerSec,
            ToxicityTolerance = dto.ToxicityTolerance,
            ToxicFilterFactor = dto.ToxicFilterFactor,
            ToxicityDamageRatePerSec = dto.ToxicityDamageRatePerSec,
            MaxPressureKPa = dto.MaxPressureKPa,
            CrushDamageRatePerSec = dto.CrushDamageRatePerSec,
            BuoyantDensityKgM3 = dto.BuoyantDensityKgM3,
            ReferenceEntrySpeedKmPerSec = dto.ReferenceEntrySpeedKmPerSec,
        };
    }

    /// <summary>Сериализует состояние корпуса под опасностями в JSON.</summary>
    /// <param name="state">Состояние корпуса.</param>
    /// <returns>Детерминированная JSON-строка.</returns>
    public static string HazardStateToJson(PlanetHazardState state)
    {
        var dto = new HazardStateDto
        {
            SchemaVersion = CurrentSchemaVersion,
            HullTemperatureK = state.HullTemperatureK,
            HullIntegrity01 = state.HullIntegrity01,
            AblatorMassKg = state.AblatorMassKg,
            IsDestroyed = state.IsDestroyed,
            ElapsedSeconds = state.ElapsedSeconds,
        };
        return JsonConvert.SerializeObject(dto, Settings);
    }

    /// <summary>Десериализует и строго проверяет состояние корпуса.</summary>
    /// <param name="json">JSON, полученный из <see cref="HazardStateToJson"/>.</param>
    /// <returns>Восстановленное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет неверную версию или некорректные поля.</exception>
    public static PlanetHazardState HazardStateFromJson(string json)
    {
        HazardStateDto dto = Deserialize<HazardStateDto>(json, "состояние опасностей");
        RequireFinite(dto.HullTemperatureK, "HullTemperatureK");
        RequireFinite(dto.HullIntegrity01, "HullIntegrity01");
        RequireFinite(dto.AblatorMassKg, "AblatorMassKg");
        RequireFinite(dto.ElapsedSeconds, "ElapsedSeconds");
        if (dto.HullTemperatureK < PlanetHazardModel.MinimumSimulatedTemperatureK || dto.HullTemperatureK > PlanetHazardModel.MaximumSimulatedTemperatureK)
        {
            throw new InvalidDataException("Температура корпуса вне допустимого диапазона.");
        }

        if (dto.HullIntegrity01 < 0.0 || dto.HullIntegrity01 > 1.0)
        {
            throw new InvalidDataException("Целостность корпуса должна быть в [0, 1].");
        }

        if (dto.AblatorMassKg < 0.0)
        {
            throw new InvalidDataException("Масса аблятора не может быть отрицательной.");
        }

        if (dto.ElapsedSeconds < 0.0)
        {
            throw new InvalidDataException("Время экспозиции не может быть отрицательным.");
        }

        if (dto.IsDestroyed && dto.HullIntegrity01 > 1e-9)
        {
            throw new InvalidDataException("Разрушенный корабль должен иметь нулевую целостность.");
        }

        if (!dto.IsDestroyed && dto.HullIntegrity01 <= 1e-12)
        {
            throw new InvalidDataException("Нулевая целостность должна сопровождаться признаком разрушения.");
        }

        return new PlanetHazardState(
            dto.HullTemperatureK,
            dto.HullIntegrity01,
            dto.AblatorMassKg,
            dto.IsDestroyed,
            dto.ElapsedSeconds);
    }

    /// <summary>Сериализует непрерывное состояние бесшовного снижения в JSON.</summary>
    /// <param name="state">Состояние снижения.</param>
    /// <returns>Детерминированная JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string LandingStateToJson(SeamlessLandingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var dto = new LandingStateDto
        {
            SchemaVersion = CurrentSchemaVersion,
            TimeSeconds = state.TimeSeconds,
            Phase = state.Phase,
            IsGoAround = state.IsGoAround,
            AltitudeKm = state.AltitudeKm,
            CenterRadiusKm = state.CenterRadiusKm,
            TerrainElevationKm = state.TerrainElevationKm,
            SurfaceRadiusKm = state.SurfaceRadiusKm,
            DirectionX = state.Direction.X,
            DirectionY = state.Direction.Y,
            DirectionZ = state.Direction.Z,
            LatitudeDeg = state.LatitudeDeg,
            LongitudeDeg = state.LongitudeDeg,
            SpeedKmPerSec = state.SpeedKmPerSec,
            VerticalSpeedKmPerSec = state.VerticalSpeedKmPerSec,
            HorizontalSpeedKmPerSec = state.HorizontalSpeedKmPerSec,
            FlightPathAngleDeg = state.FlightPathAngleDeg,
            DensityKgM3 = state.DensityKgM3,
            PressureKPa = state.PressureKPa,
            TemperatureK = state.TemperatureK,
            Layer = state.Layer,
            InAtmosphere = state.InAtmosphere,
            DynamicPressureKPa = state.DynamicPressureKPa,
            HeatFluxWPerM2 = state.HeatFluxWPerM2,
            DecelerationMps2 = state.DecelerationMps2,
            GForce = state.GForce,
            Turbulence01 = state.Turbulence01,
            PlasmaGlow01 = state.PlasmaGlow01,
            HullTemperatureK = state.HullTemperatureK,
            HullIntegrity01 = state.HullIntegrity01,
            AblatorMassKg = state.AblatorMassKg,
            IsDestroyed = state.IsDestroyed,
        };
        return JsonConvert.SerializeObject(dto, Settings);
    }

    /// <summary>Десериализует и строго проверяет непрерывное состояние бесшовного снижения.</summary>
    /// <param name="json">JSON, полученный из <see cref="LandingStateToJson"/>.</param>
    /// <returns>Восстановленное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет неверную версию или некорректные поля.</exception>
    public static SeamlessLandingState LandingStateFromJson(string json)
    {
        LandingStateDto dto = Deserialize<LandingStateDto>(json, "состояние снижения");
        if (!Enum.IsDefined(typeof(SeamlessFlightPhase), dto.Phase))
        {
            throw new InvalidDataException("Неизвестная фаза бесшовного снижения.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereLayerKind), dto.Layer))
        {
            throw new InvalidDataException("Неизвестный атмосферный слой.");
        }

        RequireFinite(dto.TimeSeconds, "TimeSeconds");
        RequireFinite(dto.AltitudeKm, "AltitudeKm");
        RequireFinite(dto.CenterRadiusKm, "CenterRadiusKm");
        RequireFinite(dto.TerrainElevationKm, "TerrainElevationKm");
        RequireFinite(dto.SurfaceRadiusKm, "SurfaceRadiusKm");
        RequireFinite(dto.DirectionX, "DirectionX");
        RequireFinite(dto.DirectionY, "DirectionY");
        RequireFinite(dto.DirectionZ, "DirectionZ");
        RequireFinite(dto.LatitudeDeg, "LatitudeDeg");
        RequireFinite(dto.LongitudeDeg, "LongitudeDeg");
        RequireFinite(dto.SpeedKmPerSec, "SpeedKmPerSec");
        RequireFinite(dto.VerticalSpeedKmPerSec, "VerticalSpeedKmPerSec");
        RequireFinite(dto.HorizontalSpeedKmPerSec, "HorizontalSpeedKmPerSec");
        RequireFinite(dto.FlightPathAngleDeg, "FlightPathAngleDeg");
        RequireFinite(dto.DensityKgM3, "DensityKgM3");
        RequireFinite(dto.PressureKPa, "PressureKPa");
        RequireFinite(dto.TemperatureK, "TemperatureK");
        RequireFinite(dto.DynamicPressureKPa, "DynamicPressureKPa");
        RequireFinite(dto.HeatFluxWPerM2, "HeatFluxWPerM2");
        RequireFinite(dto.DecelerationMps2, "DecelerationMps2");
        RequireFinite(dto.GForce, "GForce");
        RequireFinite(dto.Turbulence01, "Turbulence01");
        RequireFinite(dto.PlasmaGlow01, "PlasmaGlow01");
        RequireFinite(dto.HullTemperatureK, "HullTemperatureK");
        RequireFinite(dto.HullIntegrity01, "HullIntegrity01");
        RequireFinite(dto.AblatorMassKg, "AblatorMassKg");

        if (dto.TimeSeconds < 0.0 || dto.AltitudeKm < 0.0 || dto.SurfaceRadiusKm <= 0.0 || dto.CenterRadiusKm < dto.SurfaceRadiusKm - 1e-6)
        {
            throw new InvalidDataException("Некорректная геометрия/время состояния снижения.");
        }

        if (dto.TerrainElevationKm < 0.0 || dto.LatitudeDeg < -90.0 || dto.LatitudeDeg > 90.0 || dto.LongitudeDeg < -180.0 || dto.LongitudeDeg > 180.0)
        {
            throw new InvalidDataException("Некорректные координаты/рельеф состояния снижения.");
        }

        Vector3D direction = new(dto.DirectionX, dto.DirectionY, dto.DirectionZ);
        if (!(direction.Length > 0.999 && direction.Length < 1.001))
        {
            throw new InvalidDataException("Направление состояния снижения должно быть единичным.");
        }

        if (dto.SpeedKmPerSec < 0.0 || dto.HorizontalSpeedKmPerSec < 0.0 || dto.DensityKgM3 < 0.0 || dto.PressureKPa < 0.0
            || dto.TemperatureK <= 0.0 || dto.DynamicPressureKPa < 0.0 || dto.HeatFluxWPerM2 < 0.0 || dto.DecelerationMps2 < 0.0 || dto.GForce < 0.0)
        {
            throw new InvalidDataException("Отрицательные физические величины в состоянии снижения.");
        }

        if (dto.Turbulence01 < 0.0 || dto.Turbulence01 > 1.0 || dto.PlasmaGlow01 < 0.0 || dto.PlasmaGlow01 > 1.0)
        {
            throw new InvalidDataException("Нормированные величины состояния снижения вне [0, 1].");
        }

        if (dto.HullTemperatureK < PlanetHazardModel.MinimumSimulatedTemperatureK || dto.HullTemperatureK > PlanetHazardModel.MaximumSimulatedTemperatureK)
        {
            throw new InvalidDataException("Температура корпуса вне допустимого диапазона.");
        }

        if (dto.HullIntegrity01 < 0.0 || dto.HullIntegrity01 > 1.0 || dto.AblatorMassKg < 0.0)
        {
            throw new InvalidDataException("Некорректное состояние корпуса/аблятора.");
        }

        if (dto.IsDestroyed && dto.HullIntegrity01 > 1e-9)
        {
            throw new InvalidDataException("Разрушенный корабль должен иметь нулевую целостность.");
        }

        return new SeamlessLandingState
        {
            TimeSeconds = dto.TimeSeconds,
            Phase = dto.Phase,
            IsGoAround = dto.IsGoAround,
            AltitudeKm = dto.AltitudeKm,
            CenterRadiusKm = dto.CenterRadiusKm,
            TerrainElevationKm = dto.TerrainElevationKm,
            SurfaceRadiusKm = dto.SurfaceRadiusKm,
            Direction = direction,
            LatitudeDeg = dto.LatitudeDeg,
            LongitudeDeg = dto.LongitudeDeg,
            SpeedKmPerSec = dto.SpeedKmPerSec,
            VerticalSpeedKmPerSec = dto.VerticalSpeedKmPerSec,
            HorizontalSpeedKmPerSec = dto.HorizontalSpeedKmPerSec,
            FlightPathAngleDeg = dto.FlightPathAngleDeg,
            DensityKgM3 = dto.DensityKgM3,
            PressureKPa = dto.PressureKPa,
            TemperatureK = dto.TemperatureK,
            Layer = dto.Layer,
            InAtmosphere = dto.InAtmosphere,
            DynamicPressureKPa = dto.DynamicPressureKPa,
            HeatFluxWPerM2 = dto.HeatFluxWPerM2,
            DecelerationMps2 = dto.DecelerationMps2,
            GForce = dto.GForce,
            Turbulence01 = dto.Turbulence01,
            PlasmaGlow01 = dto.PlasmaGlow01,
            HullTemperatureK = dto.HullTemperatureK,
            HullIntegrity01 = dto.HullIntegrity01,
            AblatorMassKg = dto.AblatorMassKg,
            IsDestroyed = dto.IsDestroyed,
        };
    }

    private static T Deserialize<T>(string json, string what)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException($"Пустой JSON: {what}.");
        }

        T? document;
        try
        {
            document = JsonConvert.DeserializeObject<T>(json, Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Повреждённый JSON ({what}).", ex);
        }

        if (document == null)
        {
            throw new InvalidDataException($"JSON не содержит данных ({what}).");
        }

        int version = document switch
        {
            AtmosphereProfileDto profile => profile.SchemaVersion,
            ShipProfileDto ship => ship.SchemaVersion,
            HazardStateDto hazard => hazard.SchemaVersion,
            LandingStateDto landing => landing.SchemaVersion,
            _ => 0,
        };
        if (version != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы ({what}): {version}.");
        }

        return document;
    }

    private static void ValidateProfile(AtmosphereProfileDto dto)
    {
        if (!Enum.IsDefined(typeof(PlanetType), dto.PlanetType))
        {
            throw new InvalidDataException("Неизвестный тип планеты в профиле атмосферы.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereClass), dto.AtmosphereClass))
        {
            throw new InvalidDataException("Неизвестный класс атмосферы в профиле.");
        }

        if (string.IsNullOrWhiteSpace(dto.CompositionCode) || dto.CompositionCode!.Length > 64)
        {
            throw new InvalidDataException("Некорректный код состава атмосферы.");
        }

        if (dto.CompositionDescription is null || dto.CompositionDescription.Length > 512)
        {
            throw new InvalidDataException("Некорректное описание состава атмосферы.");
        }

        RequireFinite(dto.MeanMolarMassGPerMol, "MeanMolarMassGPerMol");
        RequireFinite(dto.SurfaceGravityMps2, "SurfaceGravityMps2");
        RequireFinite(dto.SurfacePressureKPa, "SurfacePressureKPa");
        RequireFinite(dto.SurfaceDensityKgM3, "SurfaceDensityKgM3");
        RequireFinite(dto.SurfaceTemperatureK, "SurfaceTemperatureK");
        RequireFinite(dto.LapseRateKPerKm, "LapseRateKPerKm");
        RequireFinite(dto.TemperatureFloorK, "TemperatureFloorK");
        RequireFinite(dto.ScaleHeightKm, "ScaleHeightKm");
        RequireFinite(dto.TopAltitudeKm, "TopAltitudeKm");
        RequireFinite(dto.TroposphereTopKm, "TroposphereTopKm");
        RequireFinite(dto.StratosphereTopKm, "StratosphereTopKm");
        RequireFinite(dto.MesosphereTopKm, "MesosphereTopKm");
        RequireFinite(dto.EntryHeatCoefficient, "EntryHeatCoefficient");
        RequireFinite(dto.SurfaceHeatFluxWPerM2, "SurfaceHeatFluxWPerM2");
        RequireFinite(dto.SurfaceHeatTransferWPerM2K, "SurfaceHeatTransferWPerM2K");
        RequireFinite(dto.SurfaceRadiationSvPerHour, "SurfaceRadiationSvPerHour");
        RequireFinite(dto.SurfaceToxicity, "SurfaceToxicity");
        RequireFinite(dto.TurbulenceFactor, "TurbulenceFactor");
        RequireFinite(dto.MaxDepthKm, "MaxDepthKm");

        if (dto.SurfaceGravityMps2 < AtmosphereProfile.MinSurfaceGravityMps2 || dto.SurfaceGravityMps2 > AtmosphereProfile.MaxSurfaceGravityMps2)
        {
            throw new InvalidDataException("Гравитация поверхности вне допустимого диапазона.");
        }

        if (dto.SurfaceTemperatureK < AtmosphereProfile.MinSurfaceTemperatureK || dto.SurfaceTemperatureK > AtmosphereProfile.MaxSurfaceTemperatureK)
        {
            throw new InvalidDataException("Температура поверхности вне допустимого диапазона.");
        }

        if (dto.SurfaceHeatFluxWPerM2 < 0.0 || dto.SurfaceHeatTransferWPerM2K < 0.0 || dto.SurfaceRadiationSvPerHour < 0.0
            || dto.SurfaceToxicity < 0.0 || dto.SurfaceToxicity > 10.0 || dto.TurbulenceFactor < 0.0 || dto.TurbulenceFactor > 1.0)
        {
            throw new InvalidDataException("Отрицательные или выходящие за пределы величины поверхности.");
        }

        if (dto.MaxDepthKm < 0.0 || dto.MaxDepthKm > AtmosphereProfile.MaxDepthLimitKm)
        {
            throw new InvalidDataException("Глубина атмосферы вне допустимого диапазона.");
        }

        if (dto.HasSolidSurface && dto.MaxDepthKm != 0.0)
        {
            throw new InvalidDataException("У мира с твёрдой поверхностью не должно быть глубины ниже опорного уровня.");
        }

        if (dto.PlanetType == PlanetType.GasGiant && dto.HasSolidSurface)
        {
            throw new InvalidDataException("Газовый гигант не может иметь твёрдую поверхность.");
        }

        if (dto.HasAtmosphere)
        {
            if (dto.MeanMolarMassGPerMol < 0.2 || dto.MeanMolarMassGPerMol > 500.0)
            {
                throw new InvalidDataException("Молярная масса атмосферы вне допустимого диапазона.");
            }

            if (dto.SurfacePressureKPa <= 0.0 || dto.SurfacePressureKPa > 1.0e7
                || dto.SurfaceDensityKgM3 <= 0.0 || dto.SurfaceDensityKgM3 > 1.0e6)
            {
                throw new InvalidDataException("Давление/плотность атмосферы должны быть положительными и конечными.");
            }

            if (dto.TopAltitudeKm <= 0.0 || dto.TopAltitudeKm > AtmosphereProfile.MaxTopAltitudeKm
                || dto.ScaleHeightKm <= 0.0 || dto.ScaleHeightKm > 1000.0)
            {
                throw new InvalidDataException("Граница атмосферы или шкала высот вне допустимого диапазона.");
            }

            if (dto.LapseRateKPerKm < 0.0 || dto.LapseRateKPerKm > 200.0
                || dto.TemperatureFloorK < 1.0 || dto.TemperatureFloorK > dto.SurfaceTemperatureK)
            {
                throw new InvalidDataException("Температурный профиль атмосферы некорректен.");
            }

            if (dto.EntryHeatCoefficient < 0.0 || dto.EntryHeatCoefficient > 1.0)
            {
                throw new InvalidDataException("Коэффициент нагрева входа вне [0, 1].");
            }

            if (dto.TroposphereTopKm < 0.0 || dto.TroposphereTopKm > dto.StratosphereTopKm
                || dto.StratosphereTopKm > dto.MesosphereTopKm || dto.MesosphereTopKm > dto.TopAltitudeKm)
            {
                throw new InvalidDataException("Границы атмосферных слоёв должны быть упорядочены.");
            }
        }
        else
        {
            if (dto.SurfacePressureKPa != 0.0 || dto.SurfaceDensityKgM3 != 0.0 || dto.MeanMolarMassGPerMol != 0.0
                || dto.ScaleHeightKm != 0.0 || dto.TopAltitudeKm != 0.0 || dto.TroposphereTopKm != 0.0
                || dto.StratosphereTopKm != 0.0 || dto.MesosphereTopKm != 0.0 || dto.EntryHeatCoefficient != 0.0
                || dto.LapseRateKPerKm != 0.0 || dto.TemperatureFloorK != dto.SurfaceTemperatureK)
            {
                throw new InvalidDataException("Безвоздушный профиль должен иметь нулевые параметры атмосферы.");
            }
        }
    }

    private static void ValidateShipProfile(ShipProfileDto dto)
    {
        RequireFinite(dto.HullMassKg, "HullMassKg");
        RequireFinite(dto.DragAreaM2, "DragAreaM2");
        RequireFinite(dto.DragCoefficient, "DragCoefficient");
        RequireFinite(dto.HullAreaM2, "HullAreaM2");
        RequireFinite(dto.Absorptivity, "Absorptivity");
        RequireFinite(dto.ThermalCapacityJPerK, "ThermalCapacityJPerK");
        RequireFinite(dto.MaxHullTemperatureK, "MaxHullTemperatureK");
        RequireFinite(dto.MinHullTemperatureK, "MinHullTemperatureK");
        RequireFinite(dto.InitialHullTemperatureK, "InitialHullTemperatureK");
        RequireFinite(dto.ActiveCoolingPowerW, "ActiveCoolingPowerW");
        RequireFinite(dto.ActiveHeatingPowerW, "ActiveHeatingPowerW");
        RequireFinite(dto.ThermalInsulationFactor, "ThermalInsulationFactor");
        RequireFinite(dto.AblationThresholdWPerM2, "AblationThresholdWPerM2");
        RequireFinite(dto.MaxHeatFluxWPerM2, "MaxHeatFluxWPerM2");
        RequireFinite(dto.AblationEnergyJPerKg, "AblationEnergyJPerKg");
        RequireFinite(dto.AblatorMassKg, "AblatorMassKg");
        RequireFinite(dto.EntryHeatCoupling, "EntryHeatCoupling");
        RequireFinite(dto.HullDamageRatePerSec, "HullDamageRatePerSec");
        RequireFinite(dto.HullOverheatDamageRatePerSec, "HullOverheatDamageRatePerSec");
        RequireFinite(dto.HullColdDamageRatePerSec, "HullColdDamageRatePerSec");
        RequireFinite(dto.ReinforcedHeatShieldFactor, "ReinforcedHeatShieldFactor");
        RequireFinite(dto.RadiationToleranceSvPerHour, "RadiationToleranceSvPerHour");
        RequireFinite(dto.RadiationShieldFactor, "RadiationShieldFactor");
        RequireFinite(dto.RadiationDamageRatePerSec, "RadiationDamageRatePerSec");
        RequireFinite(dto.ToxicityTolerance, "ToxicityTolerance");
        RequireFinite(dto.ToxicFilterFactor, "ToxicFilterFactor");
        RequireFinite(dto.ToxicityDamageRatePerSec, "ToxicityDamageRatePerSec");
        RequireFinite(dto.MaxPressureKPa, "MaxPressureKPa");
        RequireFinite(dto.CrushDamageRatePerSec, "CrushDamageRatePerSec");
        RequireFinite(dto.BuoyantDensityKgM3, "BuoyantDensityKgM3");
        RequireFinite(dto.ReferenceEntrySpeedKmPerSec, "ReferenceEntrySpeedKmPerSec");

        if (dto.HullMassKg <= 0.0 || dto.DragAreaM2 <= 0.0 || dto.DragCoefficient < 0.0 || dto.HullAreaM2 <= 0.0 || dto.ThermalCapacityJPerK <= 0.0)
        {
            throw new InvalidDataException("Некорректные массово-аэродинамические параметры корабля.");
        }

        if (dto.Absorptivity < 0.0 || dto.Absorptivity > 1.0 || dto.EntryHeatCoupling < 0.0 || dto.EntryHeatCoupling > 1.0)
        {
            throw new InvalidDataException("Коэффициенты поглощения/связи нагрева вне [0, 1].");
        }

        if (dto.MaxHullTemperatureK < 200.0 || dto.MaxHullTemperatureK > 10_000.0
            || dto.MinHullTemperatureK < 2.0 || dto.MinHullTemperatureK >= dto.MaxHullTemperatureK
            || dto.InitialHullTemperatureK < 2.0 || dto.InitialHullTemperatureK > 10_000.0)
        {
            throw new InvalidDataException("Некорректные температурные пределы корпуса.");
        }

        if (dto.ActiveCoolingPowerW < 0.0 || dto.ActiveHeatingPowerW < 0.0 || dto.ThermalInsulationFactor <= 0.0 || dto.ThermalInsulationFactor > 1.0)
        {
            throw new InvalidDataException("Некорректные мощности/коэффициент теплоизоляции.");
        }

        if (dto.AblationThresholdWPerM2 < 0.0 || dto.MaxHeatFluxWPerM2 <= 0.0 || dto.AblationThresholdWPerM2 > dto.MaxHeatFluxWPerM2
            || dto.AblationEnergyJPerKg <= 0.0 || dto.AblatorMassKg < 0.0)
        {
            throw new InvalidDataException("Некорректные параметры теплозащиты/абляции.");
        }

        if (dto.HullDamageRatePerSec < 0.0 || dto.HullOverheatDamageRatePerSec < 0.0 || dto.HullColdDamageRatePerSec < 0.0
            || dto.RadiationDamageRatePerSec < 0.0 || dto.ToxicityDamageRatePerSec < 0.0 || dto.CrushDamageRatePerSec < 0.0)
        {
            throw new InvalidDataException("Скорости урона не могут быть отрицательными.");
        }

        if (dto.ReinforcedHeatShieldFactor <= 0.0 || dto.ReinforcedHeatShieldFactor > 1.0
            || dto.RadiationToleranceSvPerHour <= 0.0 || dto.RadiationShieldFactor < 0.0 || dto.RadiationShieldFactor > 1.0
            || dto.ToxicityTolerance <= 0.0 || dto.ToxicFilterFactor < 0.0 || dto.ToxicFilterFactor > 1.0)
        {
            throw new InvalidDataException("Некорректные допуски/коэффициенты защиты.");
        }

        if (dto.MaxPressureKPa <= 0.0 || dto.BuoyantDensityKgM3 <= 0.0 || dto.ReferenceEntrySpeedKmPerSec < 0.0)
        {
            throw new InvalidDataException("Некорректные прочностные/эталонные параметры корабля.");
        }
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException($"Нефинитное значение поля {name}.");
        }
    }

    private sealed class AtmosphereProfileDto
    {
        [JsonProperty(Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty(Required = Required.Always)]
        public PlanetType PlanetType { get; set; }

        [JsonProperty(Required = Required.Always)]
        public AtmosphereClass AtmosphereClass { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string? CompositionCode { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string? CompositionDescription { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MeanMolarMassGPerMol { get; set; }

        [JsonProperty(Required = Required.Always)]
        public bool HasAtmosphere { get; set; }

        [JsonProperty(Required = Required.Always)]
        public bool HasSolidSurface { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceGravityMps2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfacePressureKPa { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceDensityKgM3 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceTemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double LapseRateKPerKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TemperatureFloorK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ScaleHeightKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TopAltitudeKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TroposphereTopKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double StratosphereTopKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MesosphereTopKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double EntryHeatCoefficient { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceHeatFluxWPerM2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceHeatTransferWPerM2K { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceRadiationSvPerHour { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceToxicity { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TurbulenceFactor { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MaxDepthKm { get; set; }
    }

    private sealed class ShipProfileDto
    {
        [JsonProperty(Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullMassKg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DragAreaM2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DragCoefficient { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullAreaM2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double Absorptivity { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ThermalCapacityJPerK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MaxHullTemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MinHullTemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double InitialHullTemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ActiveCoolingPowerW { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ActiveHeatingPowerW { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ThermalInsulationFactor { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double AblationThresholdWPerM2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MaxHeatFluxWPerM2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double AblationEnergyJPerKg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double AblatorMassKg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double EntryHeatCoupling { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullDamageRatePerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullOverheatDamageRatePerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullColdDamageRatePerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ReinforcedHeatShieldFactor { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double RadiationToleranceSvPerHour { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double RadiationShieldFactor { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double RadiationDamageRatePerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ToxicityTolerance { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ToxicFilterFactor { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ToxicityDamageRatePerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double MaxPressureKPa { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double CrushDamageRatePerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double BuoyantDensityKgM3 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ReferenceEntrySpeedKmPerSec { get; set; }
    }

    private sealed class HazardStateDto
    {
        [JsonProperty(Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullTemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullIntegrity01 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double AblatorMassKg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public bool IsDestroyed { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double ElapsedSeconds { get; set; }
    }

    private sealed class LandingStateDto
    {
        [JsonProperty(Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TimeSeconds { get; set; }

        [JsonProperty(Required = Required.Always)]
        public SeamlessFlightPhase Phase { get; set; }

        [JsonProperty(Required = Required.Always)]
        public bool IsGoAround { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double AltitudeKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double CenterRadiusKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TerrainElevationKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SurfaceRadiusKm { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DirectionX { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DirectionY { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DirectionZ { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double LatitudeDeg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double LongitudeDeg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double SpeedKmPerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double VerticalSpeedKmPerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HorizontalSpeedKmPerSec { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double FlightPathAngleDeg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DensityKgM3 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double PressureKPa { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double TemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public AtmosphereLayerKind Layer { get; set; }

        [JsonProperty(Required = Required.Always)]
        public bool InAtmosphere { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DynamicPressureKPa { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HeatFluxWPerM2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double DecelerationMps2 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double GForce { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double Turbulence01 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double PlasmaGlow01 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullTemperatureK { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double HullIntegrity01 { get; set; }

        [JsonProperty(Required = Required.Always)]
        public double AblatorMassKg { get; set; }

        [JsonProperty(Required = Required.Always)]
        public bool IsDestroyed { get; set; }
    }
}
