using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Exotic;

/// <summary>
/// Детерминированный каталог экзотических объектов Phase 0: чёрные дыры, пульсары/магнетары,
/// кварковая звезда, газовые гиганты и активные звёзды классов O..M.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые неизменяемые данные без внешних ассетов, случайных значений и обращений
/// ко времени системы. Массы, радиусы и гравитационные параметры согласованы с
/// <see cref="ScaleModelV2"/>: для газового гиганта берутся радиус и плотность
/// <see cref="PlanetType.GasGiant"/>, для активных звёзд — радиус и масса
/// <see cref="ScaleModelV2.Star(SpectralClass)"/>, для чёрных дыр радиус горизонта вычисляется
/// как <c>2GM/c²</c> из массы.
/// </para>
/// <para>
/// Периоды вращения компактных объектов заданы в игровых секундах и подобраны наблюдаемыми
/// в игровом масштабе (физический период 0.033 с при κ = 52 596 был бы 6e-7 игровой с и
/// не мог бы быть разрешён тиком 1/60 с); это явная игровая условность, отмеченная в документации.
/// </para>
/// </remarks>
public static class ExoticCatalog
{
    /// <summary>Идентификатор чёрной дыры звёздной массы с аккреционным диском.</summary>
    public const string BlackHoleStellarId = "bh-stellar";

    /// <summary>Идентификатор массивной чёрной дыры с аккреционным диском.</summary>
    public const string BlackHoleMassiveId = "bh-massive";

    /// <summary>Идентификатор сверхмассивной чёрной дыры с холодным диском.</summary>
    public const string BlackHoleSupermassiveId = "bh-supermassive";

    /// <summary>Идентификатор «спящей» чёрной дыры без аккреции.</summary>
    public const string BlackHoleDormantId = "bh-dormant";

    /// <summary>Идентификатор пульсара с умеренным периодом.</summary>
    public const string PulsarCrabId = "pulsar-crab";

    /// <summary>Идентификатор миллисекундного пульсара.</summary>
    public const string PulsarMillisecondId = "pulsar-millisecond";

    /// <summary>Идентификатор магнетара с сильным полем.</summary>
    public const string MagnetarId = "magnetar-prime";

    /// <summary>Идентификатор кварковой (странной) звезды.</summary>
    public const string QuarkStarId = "quark-star";

    /// <summary>Идентификатор газового гиганта юпитерианского типа.</summary>
    public const string GasGiantJupiterId = "gas-giant-jupiter";

    /// <summary>Идентификатор горячего газового гиганта.</summary>
    public const string GasGiantHotId = "gas-giant-hot";

    /// <summary>Идентификатор активной звезды класса O.</summary>
    public const string StarOId = "star-o";

    /// <summary>Идентификатор активной звезды класса B.</summary>
    public const string StarBId = "star-b";

    /// <summary>Идентификатор активной звезды класса A.</summary>
    public const string StarAId = "star-a";

    /// <summary>Идентификатор активной звезды класса F.</summary>
    public const string StarFId = "star-f";

    /// <summary>Идентификатор активной звезды класса G.</summary>
    public const string StarGId = "star-g";

    /// <summary>Идентификатор активной звезды класса K.</summary>
    public const string StarKId = "star-k";

    /// <summary>Идентификатор активной звезды класса M.</summary>
    public const string StarMId = "star-m";

    private static readonly IReadOnlyList<ExoticObjectDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, ExoticObjectDefinition> ByIdValue = BuildIndex();

    /// <summary>Все определения каталога в стабильном порядке.</summary>
    public static IReadOnlyList<ExoticObjectDefinition> All => AllValue;

    /// <summary>Индекс определений по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, ExoticObjectDefinition> ById => ByIdValue;

    /// <summary>Число определений в каталоге.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Находит определение по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static ExoticObjectDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out ExoticObjectDefinition? definition) ? definition : null;
    }

    /// <summary>Пытается найти определение по идентификатору.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <param name="definition">Найденное определение или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string id, out ExoticObjectDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out definition);
    }

    /// <summary>Возвращает определение по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public static ExoticObjectDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out ExoticObjectDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Экзотический объект '{id}' не найден в каталоге.");
        }

        return definition;
    }

    private static IReadOnlyDictionary<string, ExoticObjectDefinition> BuildIndex()
    {
        var index = new Dictionary<string, ExoticObjectDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (ExoticObjectDefinition definition in AllValue)
        {
            if (string.IsNullOrWhiteSpace(definition.Id))
            {
                throw new InvalidOperationException("Определение экзотического объекта без идентификатора.");
            }

            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор экзотического объекта: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, ExoticObjectDefinition>(index);
    }

    private static IReadOnlyList<ExoticObjectDefinition> Build()
    {
        var list = new List<ExoticObjectDefinition>
        {
            BlackHole(
                BlackHoleStellarId,
                "Чёрная дыра звёздной массы",
                "Остаток массивной звезды с ярким рентгеновским диском; горизонт и приливная зона смертельны для корабля.",
                10.0,
                1.0e-8,
                20.0,
                0.10,
                ExoticRarity.Rare,
                ExoticHazardLevel.Lethal,
                new ExoticColor(4, 5, 9),
                new ExoticColor(255, 146, 64),
                new ExoticColor(120, 180, 255),
                1.2,
                1.0,
                78.0),
            BlackHole(
                BlackHoleMassiveId,
                "Массивная чёрная дыра",
                "Тяжёлый остаток с горячим диском; приливный радиус заметно ближе к горизонту, чем у звёздной дыры.",
                60.0,
                2.0e-8,
                30.0,
                0.12,
                ExoticRarity.VeryRare,
                ExoticHazardLevel.Lethal,
                new ExoticColor(3, 4, 8),
                new ExoticColor(255, 170, 90),
                new ExoticColor(150, 190, 255),
                1.4,
                1.0,
                72.0),
            BlackHole(
                BlackHoleSupermassiveId,
                "Сверхмассивная чёрная дыра",
                "Гигант в центре системы с холодным оранжевым диском и огромным горизонтом; ISCO измеряется долями AU.",
                4.3e6,
                1.0e-9,
                50.0,
                0.10,
                ExoticRarity.Legendary,
                ExoticHazardLevel.Lethal,
                new ExoticColor(2, 2, 6),
                new ExoticColor(255, 120, 50),
                new ExoticColor(110, 150, 255),
                1.8,
                1.0,
                66.0),
            BlackHole(
                BlackHoleDormantId,
                "Спящая чёрная дыра",
                "Тёмный остаток без аккреционного диска: виден только по линзированию фона, гравитации и приливной зоне.",
                25.0,
                0.0,
                12.0,
                0.10,
                ExoticRarity.Uncommon,
                ExoticHazardLevel.Lethal,
                new ExoticColor(2, 3, 8),
                new ExoticColor(35, 55, 95),
                new ExoticColor(90, 130, 220),
                1.5,
                1.0,
                0.0),
            RotatingCompact(
                PulsarCrabId,
                "Пульсар «Краб»",
                "Нейтронная звезда с наклонной магнитной осью: два противоположных луча периодически освещают наблюдателя.",
                ExoticObjectKind.Pulsar,
                1.4,
                12.0,
                0.75,
                0.15,
                Math.PI / 3.0,
                25.0 * Math.PI / 180.0,
                20.0,
                1.0e8,
                1.0e-2,
                1.0e6,
                ExoticRarity.Rare,
                ExoticHazardLevel.High,
                new ExoticColor(214, 228, 255),
                new ExoticColor(115, 190, 255),
                new ExoticColor(170, 220, 255),
                0.8,
                0.15),
            RotatingCompact(
                PulsarMillisecondId,
                "Миллисекундный пульсар",
                "Быстро вращающийся остаток с узким лучом и высоким темпом импульсов; опасен вблизи из-за радиации.",
                ExoticObjectKind.Pulsar,
                1.6,
                11.0,
                0.42,
                0.40,
                75.0 * Math.PI / 180.0,
                18.0 * Math.PI / 180.0,
                30.0,
                1.0e5,
                2.0e-2,
                5.0e5,
                ExoticRarity.VeryRare,
                ExoticHazardLevel.High,
                new ExoticColor(224, 236, 255),
                new ExoticColor(90, 170, 255),
                new ExoticColor(140, 210, 255),
                0.9,
                0.12),
            RotatingCompact(
                MagnetarId,
                "Магнетар",
                "Нейтронная звезда со сверхсильным магнитным полем: магнитосфера и вспышечные лучи смертельны вблизи.",
                ExoticObjectKind.Magnetar,
                1.5,
                11.0,
                6.0,
                0.20,
                45.0 * Math.PI / 180.0,
                35.0 * Math.PI / 180.0,
                50.0,
                1.0e11,
                5.0e-2,
                2.0e6,
                ExoticRarity.Legendary,
                ExoticHazardLevel.Lethal,
                new ExoticColor(255, 205, 190),
                new ExoticColor(255, 92, 92),
                new ExoticColor(255, 142, 182),
                1.3,
                0.25),
            RotatingCompact(
                QuarkStarId,
                "Кварковая звезда",
                "Гипотетический сверхплотный остаток с кварковым ядром: компактный радиус, слабее пульсарных лучей, но выше плотность.",
                ExoticObjectKind.QuarkStar,
                1.9,
                10.0,
                2.5,
                0.65,
                20.0 * Math.PI / 180.0,
                12.0 * Math.PI / 180.0,
                6.0,
                1.0e7,
                5.0e-3,
                3.0e6,
                ExoticRarity.Legendary,
                ExoticHazardLevel.High,
                new ExoticColor(222, 194, 255),
                new ExoticColor(170, 120, 255),
                new ExoticColor(200, 160, 255),
                1.0,
                0.20),
            GasGiant(
                GasGiantJupiterId,
                "Газовый гигант «Юпитер»",
                "Юпитерианский гигант с водородно-гелиевой атмосферой: гравитация умеренная, но заход в плотные слои разрушает корпус.",
                ScaleModelV2.PlanetMassSolar(PlanetType.GasGiant),
                ScaleModelV2.PlanetRadiusAu(PlanetType.GasGiant),
                125.0,
                0.16,
                27.0,
                1.05,
                ExoticRarity.Common,
                ExoticHazardLevel.Moderate,
                new ExoticColor(212, 180, 140),
                new ExoticColor(196, 120, 80),
                0.25),
            GasGiant(
                GasGiantHotId,
                "Горячий газовый гигант",
                "Раздутый и разогретый гигант рядом со звездой: плотная верхняя атмосфера и сильный нагрев при спуске.",
                ScaleModelV2.PlanetMassSolar(PlanetType.GasGiant) * 2.5,
                ScaleModelV2.PlanetRadiusAu(PlanetType.GasGiant) * 1.15,
                1400.0,
                0.08,
                45.0,
                1.06,
                ExoticRarity.Uncommon,
                ExoticHazardLevel.High,
                new ExoticColor(230, 150, 120),
                new ExoticColor(180, 70, 110),
                0.45),
        };

        list.Add(ActiveStar(
            StarOId,
            "Активная звезда класса O",
            SpectralClass.O,
            2.0e5,
            40_000.0,
            180.0,
            20.0,
            0.10,
            3.0,
            2100.0,
            5.0e-18,
            ExoticRarity.Rare,
            ExoticHazardLevel.Lethal));
        list.Add(ActiveStar(
            StarBId,
            "Активная звезда класса B",
            SpectralClass.B,
            1.0e4,
            20_000.0,
            160.0,
            16.0,
            0.25,
            2.5,
            1500.0,
            5.0e-19,
            ExoticRarity.Rare,
            ExoticHazardLevel.High));
        list.Add(ActiveStar(
            StarAId,
            "Активная звезда класса A",
            SpectralClass.A,
            40.0,
            9_500.0,
            140.0,
            14.0,
            0.35,
            2.0,
            900.0,
            2.0e-20,
            ExoticRarity.Uncommon,
            ExoticHazardLevel.High));
        list.Add(ActiveStar(
            StarFId,
            "Активная звезда класса F",
            SpectralClass.F,
            2.5,
            6_800.0,
            120.0,
            12.0,
            0.50,
            3.0,
            650.0,
            1.5e-20,
            ExoticRarity.Uncommon,
            ExoticHazardLevel.Moderate));
        list.Add(ActiveStar(
            StarGId,
            "Активная звезда класса G",
            SpectralClass.G,
            1.0,
            5_778.0,
            100.0,
            10.0,
            0.15,
            4.0,
            450.0,
            8.0e-21,
            ExoticRarity.Common,
            ExoticHazardLevel.Moderate));
        list.Add(ActiveStar(
            StarKId,
            "Активная звезда класса K",
            SpectralClass.K,
            0.3,
            4_500.0,
            80.0,
            12.0,
            0.60,
            5.0,
            500.0,
            3.0e-20,
            ExoticRarity.Common,
            ExoticHazardLevel.Moderate));
        list.Add(ActiveStar(
            StarMId,
            "Активная звезда класса M",
            SpectralClass.M,
            0.02,
            3_200.0,
            60.0,
            16.0,
            0.30,
            8.0,
            700.0,
            5.0e-19,
            ExoticRarity.Common,
            ExoticHazardLevel.High));

        return new ReadOnlyCollection<ExoticObjectDefinition>(list);
    }

    private static ExoticObjectDefinition BlackHole(
        string id,
        string name,
        string description,
        double massSolar,
        double accretionRateSolarPerGameSecond,
        double diskOuterRadiusRs,
        double diskEfficiency,
        ExoticRarity rarity,
        ExoticHazardLevel danger,
        ExoticColor primaryColor,
        ExoticColor accentColor,
        ExoticColor beamColor,
        double glowScale,
        double lensingStrength,
        double diskTiltDegrees)
    {
        double radiusAu = ExoticPhysics.SchwarzschildRadiusAu(massSolar);
        return new ExoticObjectDefinition
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = ExoticObjectKind.BlackHole,
            Rarity = rarity,
            Danger = danger,
            MassSolar = massSolar,
            RadiusAu = radiusAu,
            Parameters = new ExoticParameters
            {
                AccretionRateSolarPerGameSecond = accretionRateSolarPerGameSecond,
                DiskOuterRadiusRs = diskOuterRadiusRs,
                DiskEfficiency = diskEfficiency,
            },
            Visual = new ExoticVisualHints(
                primaryColor,
                accentColor,
                beamColor,
                glowScale,
                lensingStrength,
                diskTiltDegrees),
        };
    }

    private static ExoticObjectDefinition RotatingCompact(
        string id,
        string name,
        string description,
        ExoticObjectKind kind,
        double massSolar,
        double radiusKm,
        double spinPeriodGameSeconds,
        double spinPhaseAtEpoch,
        double magneticAxisTiltRadians,
        double beamHalfAngleRadians,
        double beamLuminosityFactor,
        double magneticFieldTesla,
        double luminositySolar,
        double surfaceTemperatureKelvin,
        ExoticRarity rarity,
        ExoticHazardLevel danger,
        ExoticColor primaryColor,
        ExoticColor accentColor,
        ExoticColor beamColor,
        double glowScale,
        double lensingStrength)
    {
        return new ExoticObjectDefinition
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = kind,
            Rarity = rarity,
            Danger = danger,
            MassSolar = massSolar,
            RadiusAu = radiusKm / ScaleModelV2.AuKm,
            Parameters = new ExoticParameters
            {
                LuminositySolar = luminositySolar,
                TemperatureKelvin = surfaceTemperatureKelvin,
                SpinPeriodGameSeconds = spinPeriodGameSeconds,
                SpinPhaseAtEpoch = spinPhaseAtEpoch,
                MagneticAxisTiltRadians = magneticAxisTiltRadians,
                BeamHalfAngleRadians = beamHalfAngleRadians,
                BeamLuminosityFactor = beamLuminosityFactor,
                MagneticFieldTesla = magneticFieldTesla,
            },
            Visual = new ExoticVisualHints(
                primaryColor,
                accentColor,
                beamColor,
                glowScale,
                lensingStrength,
                0.0),
        };
    }

    private static ExoticObjectDefinition GasGiant(
        string id,
        string name,
        string description,
        double massSolar,
        double radiusAu,
        double temperatureKelvin,
        double surfaceDensityKgM3,
        double scaleHeightKm,
        double topRadiusFactor,
        ExoticRarity rarity,
        ExoticHazardLevel danger,
        ExoticColor primaryColor,
        ExoticColor accentColor,
        double glowScale)
    {
        return new ExoticObjectDefinition
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = ExoticObjectKind.GasGiant,
            Rarity = rarity,
            Danger = danger,
            MassSolar = massSolar,
            RadiusAu = radiusAu,
            Parameters = new ExoticParameters
            {
                TemperatureKelvin = temperatureKelvin,
                AtmosphereSurfaceDensityKgM3 = surfaceDensityKgM3,
                AtmosphereScaleHeightKm = scaleHeightKm,
                AtmosphereTopRadiusFactor = topRadiusFactor,
            },
            Visual = new ExoticVisualHints(
                primaryColor,
                accentColor,
                accentColor,
                glowScale,
                0.0,
                0.0),
        };
    }

    private static ExoticObjectDefinition ActiveStar(
        string id,
        string name,
        SpectralClass spectralClass,
        double luminositySolar,
        double temperatureKelvin,
        double flareIntervalGameSeconds,
        double flareDurationGameSeconds,
        double flarePhase,
        double flareMultiplier,
        double windSpeedKmPerSec,
        double windDensity1AuKgM3,
        ExoticRarity rarity,
        ExoticHazardLevel danger)
    {
        (double radiusAu, double massSolar) = ScaleModelV2.Star(spectralClass);
        ExoticColor primaryColor = ExoticPhysics.BlackbodyColor(temperatureKelvin);
        return new ExoticObjectDefinition
        {
            Id = id,
            Name = name,
            Description = "Активная звезда с изотропным излучением, звёздным ветром и периодическими вспышками.",
            Kind = ExoticObjectKind.ActiveStar,
            Rarity = rarity,
            Danger = danger,
            MassSolar = massSolar,
            RadiusAu = radiusAu,
            Parameters = new ExoticParameters
            {
                LuminositySolar = luminositySolar,
                TemperatureKelvin = temperatureKelvin,
                StellarWindSpeedKmPerSec = windSpeedKmPerSec,
                StellarWindDensity1AuKgM3 = windDensity1AuKgM3,
                FlareIntervalGameSeconds = flareIntervalGameSeconds,
                FlareDurationGameSeconds = flareDurationGameSeconds,
                FlarePhase = flarePhase,
                FlareMultiplier = flareMultiplier,
            },
            Visual = new ExoticVisualHints(
                primaryColor,
                new ExoticColor(255, 206, 140),
                primaryColor,
                1.5,
                0.05,
                0.0),
        };
    }
}
