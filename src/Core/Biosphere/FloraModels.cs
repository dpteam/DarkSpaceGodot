using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;

namespace DarkSpace.Core.Biosphere;

/// <summary>Определение вида флоры из каталога.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор вида.</param>
/// <param name="NameRu">Русское название вида.</param>
/// <param name="Kind">Архетип флоры.</param>
/// <param name="Form">Жизненная форма.</param>
/// <param name="Weight">Базовый вес выбора при прочих равных.</param>
/// <param name="MinTemperatureC">Минимальная температура произрастания, °C.</param>
/// <param name="MaxTemperatureC">Максимальная температура произрастания, °C.</param>
/// <param name="MinHumidity01">Минимальная влажность климата (0..1).</param>
/// <param name="PrefersHumidity01">Предпочитаемая влажность (0..1).</param>
/// <param name="HeightMinMeters">Минимальная высота взрослого растения, м.</param>
/// <param name="HeightMaxMeters">Максимальная высота взрослого растения, м.</param>
/// <param name="CanopyMinMeters">Минимальный радиус кроны, м.</param>
/// <param name="CanopyMaxMeters">Максимальный радиус кроны, м.</param>
/// <param name="TrunkRadiusMinMeters">Минимальный радиус ствола, м.</param>
/// <param name="TrunkRadiusMaxMeters">Максимальный радиус ствола, м.</param>
/// <param name="Shade01">Базовая плотность тени (0..1).</param>
/// <param name="Cover01">Базовая защита/укрытие (0..1).</param>
/// <param name="HarvestResourceId">Идентификатор собираемого ресурса.</param>
/// <param name="HarvestYieldMin">Минимальный выход ресурса.</param>
/// <param name="HarvestYieldMax">Максимальный выход ресурса.</param>
/// <param name="SoundId">Идентификатор профиля звука.</param>
/// <param name="ScentId">Идентификатор запаха.</param>
/// <param name="SummerColor">Летний цвет листвы/кроны.</param>
/// <param name="AutumnColor">Осенний цвет.</param>
/// <param name="BlossomColor">Цвет цветения/акцента.</param>
public sealed record FloraSpeciesDefinition(
    string Id,
    string NameRu,
    FloraKind Kind,
    FloraForm Form,
    int Weight,
    double MinTemperatureC,
    double MaxTemperatureC,
    double MinHumidity01,
    double PrefersHumidity01,
    double HeightMinMeters,
    double HeightMaxMeters,
    double CanopyMinMeters,
    double CanopyMaxMeters,
    double TrunkRadiusMinMeters,
    double TrunkRadiusMaxMeters,
    double Shade01,
    double Cover01,
    string HarvestResourceId,
    int HarvestYieldMin,
    int HarvestYieldMax,
    string SoundId,
    string ScentId,
    RgbColor SummerColor,
    RgbColor AutumnColor,
    RgbColor BlossomColor)
{
    /// <summary>Относится ли вид к подлеску (кустарник/трава/мелкий гриб).</summary>
    public bool IsUnderstory => Form is FloraForm.Shrub or FloraForm.Grass or FloraForm.Fungus;

    /// <summary>Является ли вид деревом (включая грибные и папоротниковые деревья).</summary>
    public bool IsTree => !IsUnderstory;
}

/// <summary>Климат и пригодность планеты для флоры, выведенные из атмосферы и биома.</summary>
public sealed record FloraClimate
{
    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Климатическая поправка/биом.</summary>
    public AtmosphereBiome Biome { get; init; } = AtmosphereBiome.Auto;

    /// <summary>Температура поверхности, °C.</summary>
    public double TemperatureC { get; init; }

    /// <summary>Давление у поверхности, кПа.</summary>
    public double PressureKPa { get; init; }

    /// <summary>Гравитация поверхности в земных g.</summary>
    public double SurfaceGravityG { get; init; } = 1.0;

    /// <summary>Влажность климата (0..1).</summary>
    public double Humidity01 { get; init; }

    /// <summary>Молярная доля паров воды.</summary>
    public double H2OFraction { get; init; }

    /// <summary>Молярная доля углекислого газа.</summary>
    public double Co2Fraction { get; init; }

    /// <summary>Молярная доля кислорода.</summary>
    public double O2Fraction { get; init; }

    /// <summary>Оценка пригодности для фотосинтеза (0..1).</summary>
    public double PhotosynthesisScore01 { get; init; }

    /// <summary>Оценка пригодности для жизни (0..1).</summary>
    public double HabitabilityScore01 { get; init; }

    /// <summary>Индекс токсичности атмосферы (0..1).</summary>
    public double Toxicity01 { get; init; }

    /// <summary>Индекс коррозивности атмосферы (0..1).</summary>
    public double Corrosivity01 { get; init; }

    /// <summary>Доля радиации, доходящая до поверхности (0..1).</summary>
    public double RadiationTransmission01 { get; init; }

    /// <summary>Безвоздушный ли мир.</summary>
    public bool IsAirless { get; init; }

    /// <summary>Есть ли твёрдая поверхность.</summary>
    public bool HasSolidSurface { get; init; } = true;

    /// <summary>Температурная пригодность (0..1).</summary>
    public double TemperatureSuitability01 { get; init; }

    /// <summary>Атмосферная пригодность (давление, O2, CO2, фотосинтез, токсичность; 0..1).</summary>
    public double AtmosphereSuitability01 { get; init; }

    /// <summary>Итоговая плотность растительности/лесов (0..1).</summary>
    public double Density01 { get; init; }

    /// <summary>Класс плотности: barren / sparse / woodland / forest / dense-forest.</summary>
    public string DensityClass { get; init; } = "barren";
}

/// <summary>Экземпляр дерева, подлеска или травы на участке поверхности.</summary>
public sealed record TreeInstance
{
    /// <summary>Стабильный идентификатор экземпляра.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Идентификатор вида из <see cref="FloraCatalog"/>.</summary>
    public string SpeciesId { get; init; } = string.Empty;

    /// <summary>Архетип вида.</summary>
    public FloraKind Kind { get; init; }

    /// <summary>Жизненная форма.</summary>
    public FloraForm Form { get; init; }

    /// <summary>Идентификатор патча, в котором растёт экземпляр.</summary>
    public string PatchId { get; init; } = string.Empty;

    /// <summary>Локальная координата X, м.</summary>
    public double X { get; init; }

    /// <summary>Локальная координата Z, м.</summary>
    public double Z { get; init; }

    /// <summary>Высота земли в точке, м.</summary>
    public double GroundHeightMeters { get; init; }

    /// <summary>Высота растения, м.</summary>
    public double HeightMeters { get; init; }

    /// <summary>Радиус кроны, м.</summary>
    public double CanopyRadiusMeters { get; init; }

    /// <summary>Радиус ствола, м.</summary>
    public double TrunkRadiusMeters { get; init; }

    /// <summary>Радиус коллизии для игрока (0 у травы), м.</summary>
    public double CollisionRadiusMeters { get; init; }

    /// <summary>Плотность тени (0..1).</summary>
    public double Shade01 { get; init; }

    /// <summary>Укрытие/скрытность (0..1).</summary>
    public double Cover01 { get; init; }

    /// <summary>Относится ли экземпляр к подлеску.</summary>
    public bool IsUnderstory { get; init; }

    /// <summary>Растёт ли на опушке (поляна/тропа).</summary>
    public bool IsEdge { get; init; }

    /// <summary>Можно ли собрать ресурс.</summary>
    public bool IsHarvestable { get; init; }

    /// <summary>Идентификатор собираемого ресурса (пусто, если не собирается).</summary>
    public string HarvestResourceId { get; init; } = string.Empty;

    /// <summary>Количество ресурса при сборе (0, если не собирается).</summary>
    public int HarvestYield { get; init; }

    /// <summary>Идентификатор звукового профиля.</summary>
    public string SoundId { get; init; } = string.Empty;

    /// <summary>Идентификатор запаха.</summary>
    public string ScentId { get; init; } = string.Empty;

    /// <summary>Детерминированный вариант окраски/формы (0..1).</summary>
    public double Variant01 { get; init; }

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; init; }
}

/// <summary>Точка полилинии тропы/коридора в локальных координатах, м.</summary>
/// <param name="X">Координата X, м.</param>
/// <param name="Z">Координата Z, м.</param>
public readonly record struct FloraPoint(double X, double Z);

/// <summary>Лесной патч/островок/поляна/тропа/опушка/коридор для стриминга и LOD.</summary>
public sealed record FloraPatch
{
    /// <summary>Стабильный идентификатор патча.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Тип патча.</summary>
    public FloraPatchKind Kind { get; init; }

    /// <summary>Центр патча по X, м.</summary>
    public double CenterX { get; init; }

    /// <summary>Центр патча по Z, м.</summary>
    public double CenterZ { get; init; }

    /// <summary>Радиус патча (или полуширина коридора), м.</summary>
    public double RadiusMeters { get; init; }

    /// <summary>Длина коридора/тропы (0 для круглых патчей), м.</summary>
    public double LengthMeters { get; init; }

    /// <summary>Доминирующий вид патча (пусто для поляны/тропы).</summary>
    public string DominantSpeciesId { get; init; } = string.Empty;

    /// <summary>Число деревьев в патче.</summary>
    public int TreeCount { get; init; }

    /// <summary>Число экземпляров подлеска в патче.</summary>
    public int UnderstoryCount { get; init; }

    /// <summary>Локальная плотность патча (0..1).</summary>
    public double Density01 { get; init; }

    /// <summary>Граница патча по X (мин).</summary>
    public double BoundsMinX { get; init; }

    /// <summary>Граница патча по X (макс).</summary>
    public double BoundsMaxX { get; init; }

    /// <summary>Граница патча по Z (мин).</summary>
    public double BoundsMinZ { get; init; }

    /// <summary>Граница патча по Z (макс).</summary>
    public double BoundsMaxZ { get; init; }

    /// <summary>Полилиния тропы/коридора (пустая для круглых патчей).</summary>
    public IReadOnlyList<FloraPoint> Path { get; init; } = Array.Empty<FloraPoint>();

    /// <summary>Сид патча.</summary>
    public ulong Seed { get; init; }
}

/// <summary>Лесная тропа (полилиния с шириной).</summary>
public sealed record FloraTrail
{
    /// <summary>Идентификатор тропы.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Ширина тропы, м.</summary>
    public double WidthMeters { get; init; }

    /// <summary>Длина тропы, м.</summary>
    public double LengthMeters { get; init; }

    /// <summary>Точки полилинии.</summary>
    public IReadOnlyList<FloraPoint> Path { get; init; } = Array.Empty<FloraPoint>();
}

/// <summary>Сезонная палитра и модификаторы флоры.</summary>
public sealed record FloraSeasonPalette
{
    /// <summary>Сезон.</summary>
    public FloraSeason Season { get; init; }

    /// <summary>Цвет крон.</summary>
    public RgbColor CanopyColor { get; init; }

    /// <summary>Цвет подлеска/травы.</summary>
    public RgbColor UnderstoryColor { get; init; }

    /// <summary>Акцентный цвет (цветы/плоды/осенние листья).</summary>
    public RgbColor AccentColor { get; init; }

    /// <summary>Доля опавшей листвы (0..1).</summary>
    public double LeafDrop01 { get; init; }

    /// <summary>Интенсивность цветения (0..1).</summary>
    public double Bloom01 { get; init; }

    /// <summary>Снежный покров (0..1).</summary>
    public double SnowCover01 { get; init; }

    /// <summary>Краткое русское описание сезона.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Детерминированно вычисляет палитру сезона для биома и сида.</summary>
    /// <param name="season">Сезон.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="seed">Детерминированный сид.</param>
    /// <param name="density01">Плотность растительности (0..1).</param>
    public static FloraSeasonPalette Resolve(FloraSeason season, PlanetType planetType, ulong seed, double density01)
    {
        double jitter = ((seed >> 11) % 1000) / 1000.0;
        double density = Math.Clamp(double.IsFinite(density01) ? density01 : 0.0, 0.0, 1.0);
        RgbColor canopy;
        RgbColor understory;
        RgbColor accent;
        double leafDrop;
        double bloom;
        double snow;
        string summary;

        (RgbColor summerCanopy, RgbColor summerGround) = BiomeBaseColors(planetType);
        switch (season)
        {
            case FloraSeason.Spring:
                canopy = summerCanopy.Lerp(new RgbColor(0.48f, 0.72f, 0.34f), 0.35f);
                understory = summerGround.Lerp(new RgbColor(0.56f, 0.78f, 0.38f), 0.45f);
                accent = new RgbColor(0.94f, 0.62f, 0.76f);
                leafDrop = 0.02;
                bloom = Math.Clamp(0.55 + (0.35 * density), 0.0, 1.0);
                snow = planetType == PlanetType.Ice ? 0.45 : 0.05;
                summary = "Пробуждение: цветение, мягкий свет, первые листья.";
                break;
            case FloraSeason.Autumn:
                canopy = summerCanopy.Lerp(new RgbColor(0.86f, 0.46f, 0.18f), 0.55f + (float)(0.25 * jitter));
                understory = summerGround.Lerp(new RgbColor(0.72f, 0.52f, 0.22f), 0.5f);
                accent = new RgbColor(0.92f, 0.36f, 0.14f);
                leafDrop = Math.Clamp(0.35 + (0.35 * density), 0.0, 1.0);
                bloom = 0.08;
                snow = planetType == PlanetType.Ice ? 0.25 : 0.0;
                summary = "Листопад: тёплая охра, грибы и лесные запахи.";
                break;
            case FloraSeason.Winter:
                canopy = summerCanopy.Lerp(new RgbColor(0.52f, 0.58f, 0.62f), 0.55f);
                understory = summerGround.Lerp(new RgbColor(0.66f, 0.72f, 0.76f), 0.55f);
                accent = new RgbColor(0.78f, 0.86f, 0.94f);
                leafDrop = Math.Clamp(0.55 + (0.35 * density), 0.0, 1.0);
                bloom = 0.0;
                snow = planetType is PlanetType.Ice or PlanetType.Rocky ? 0.7 : 0.35;
                summary = "Тишина: голые ветви, снег/иней, редкие звуки.";
                break;
            default:
                canopy = summerCanopy.Lerp(new RgbColor(0.22f, 0.46f, 0.22f), 0.25f);
                understory = summerGround.Lerp(new RgbColor(0.32f, 0.54f, 0.24f), 0.3f);
                accent = new RgbColor(0.95f, 0.82f, 0.38f);
                leafDrop = 0.0;
                bloom = Math.Clamp(0.2 + (0.3 * density), 0.0, 1.0);
                snow = 0.0;
                summary = "Полноцвет: густые кроны, тень, птицы и насекомые.";
                break;
        }

        float hueShift = (float)((jitter - 0.5) * 0.08);
        canopy = Shift(canopy, hueShift);
        understory = Shift(understory, -hueShift * 0.5f);
        return new FloraSeasonPalette
        {
            Season = season,
            CanopyColor = canopy,
            UnderstoryColor = understory,
            AccentColor = accent,
            LeafDrop01 = leafDrop,
            Bloom01 = bloom,
            SnowCover01 = snow,
            Summary = summary,
        };
    }

    private static (RgbColor Canopy, RgbColor Ground) BiomeBaseColors(PlanetType planetType) => planetType switch
    {
        PlanetType.Jungle => (new RgbColor(0.10f, 0.38f, 0.16f), new RgbColor(0.20f, 0.48f, 0.18f)),
        PlanetType.Oceanic => (new RgbColor(0.16f, 0.42f, 0.20f), new RgbColor(0.28f, 0.52f, 0.24f)),
        PlanetType.Desert => (new RgbColor(0.42f, 0.44f, 0.22f), new RgbColor(0.56f, 0.54f, 0.30f)),
        PlanetType.Ice => (new RgbColor(0.34f, 0.46f, 0.44f), new RgbColor(0.48f, 0.58f, 0.56f)),
        PlanetType.Volcanic => (new RgbColor(0.28f, 0.22f, 0.18f), new RgbColor(0.36f, 0.28f, 0.20f)),
        PlanetType.Toxic => (new RgbColor(0.34f, 0.40f, 0.18f), new RgbColor(0.42f, 0.48f, 0.24f)),
        PlanetType.Exotic => (new RgbColor(0.36f, 0.28f, 0.48f), new RgbColor(0.44f, 0.38f, 0.54f)),
        _ => (new RgbColor(0.22f, 0.40f, 0.22f), new RgbColor(0.32f, 0.46f, 0.26f)),
    };

    private static RgbColor Shift(RgbColor color, float amount)
        => new(
            Math.Clamp(color.R + amount, 0.0f, 1.0f),
            Math.Clamp(color.G - (amount * 0.5f), 0.0f, 1.0f),
            Math.Clamp(color.B + (amount * 0.25f), 0.0f, 1.0f));
}

/// <summary>Сгенерированный регион флоры: климат, патчи, тропы, деревья и подлесок.</summary>
public sealed record FloraRegion
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Сид планеты.</summary>
    public ulong PlanetSeed { get; init; }

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Климатический биом.</summary>
    public AtmosphereBiome Biome { get; init; } = AtmosphereBiome.Auto;

    /// <summary>Климат и плотность.</summary>
    public FloraClimate Climate { get; init; } = new();

    /// <summary>Сезон генерации.</summary>
    public FloraSeason Season { get; init; } = FloraSeason.Summer;

    /// <summary>Сезонная палитра.</summary>
    public FloraSeasonPalette SeasonPalette { get; init; } = new();

    /// <summary>Плотность растительности региона (0..1).</summary>
    public double Density01 => Climate.Density01;

    /// <summary>Патчи поверхности.</summary>
    public IReadOnlyList<FloraPatch> Patches { get; init; } = Array.Empty<FloraPatch>();

    /// <summary>Лесные тропы.</summary>
    public IReadOnlyList<FloraTrail> Trails { get; init; } = Array.Empty<FloraTrail>();

    /// <summary>Все экземпляры (деревья и подлесок).</summary>
    public IReadOnlyList<TreeInstance> Trees { get; init; } = Array.Empty<TreeInstance>();

    /// <summary>Число деревьев (без подлеска).</summary>
    public int TreeCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Trees.Count; i++)
            {
                if (!Trees[i].IsUnderstory)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число экземпляров подлеска.</summary>
    public int UnderstoryCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Trees.Count; i++)
            {
                if (Trees[i].IsUnderstory)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число рощ/островков/коридоров (патчи с деревьями).</summary>
    public int GroveCount => CountPatches(p => p.Kind is FloraPatchKind.Grove or FloraPatchKind.Island or FloraPatchKind.Corridor);

    /// <summary>Число полян.</summary>
    public int ClearingCount => CountPatches(p => p.Kind == FloraPatchKind.Clearing);

    /// <summary>Число опушек.</summary>
    public int EdgeCount => CountPatches(p => p.Kind == FloraPatchKind.ForestEdge);

    /// <summary>Есть ли на участке деревья.</summary>
    public bool IsVegetated => TreeCount > 0;

    /// <summary>Максимальная высота дерева в регионе, м (0, если деревьев нет).</summary>
    public double MaxHeightMeters
    {
        get
        {
            double max = 0.0;
            for (int i = 0; i < Trees.Count; i++)
            {
                if (!Trees[i].IsUnderstory && Trees[i].HeightMeters > max)
                {
                    max = Trees[i].HeightMeters;
                }
            }

            return max;
        }
    }

    /// <summary>Число экземпляров указанного архетипа.</summary>
    /// <param name="kind">Архетип флоры.</param>
    public int CountByKind(FloraKind kind)
    {
        int count = 0;
        for (int i = 0; i < Trees.Count; i++)
        {
            if (Trees[i].Kind == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Число уникальных видов, встретившихся в регионе.</summary>
    public int SpeciesCount
    {
        get
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Trees.Count; i++)
            {
                seen.Add(Trees[i].SpeciesId);
            }

            return seen.Count;
        }
    }

    /// <summary>Экземпляры в радиусе от точки (без аллокации списка при пустом результате).</summary>
    /// <param name="x">Координата X, м.</param>
    /// <param name="z">Координата Z, м.</param>
    /// <param name="radiusMeters">Радиус поиска, м.</param>
    public IReadOnlyList<TreeInstance> TreesWithin(double x, double z, double radiusMeters)
    {
        if (!double.IsFinite(x) || !double.IsFinite(z) || !double.IsFinite(radiusMeters) || radiusMeters <= 0.0)
        {
            return Array.Empty<TreeInstance>();
        }

        double r2 = radiusMeters * radiusMeters;
        var result = new List<TreeInstance>();
        for (int i = 0; i < Trees.Count; i++)
        {
            TreeInstance tree = Trees[i];
            double dx = tree.X - x;
            double dz = tree.Z - z;
            if ((dx * dx) + (dz * dz) <= r2)
            {
                result.Add(tree);
            }
        }

        return result;
    }

    private int CountPatches(Func<FloraPatch, bool> predicate)
    {
        int count = 0;
        for (int i = 0; i < Patches.Count; i++)
        {
            if (predicate(Patches[i]))
            {
                count++;
            }
        }

        return count;
    }
}

/// <summary>Настройки генерации региона флоры.</summary>
public sealed record FloraGenerationOptions
{
    /// <summary>Полуразмер участка, м (по умолчанию 96).</summary>
    public double HalfExtentMeters { get; init; } = 96.0;

    /// <summary>Максимум деревьев в регионе (без подлеска).</summary>
    public int MaxTreesPerRegion { get; init; } = 480;

    /// <summary>Максимум лесных патчей.</summary>
    public int MaxGrovePatches { get; init; } = 8;

    /// <summary>Множитель плотности (0.25..2.0).</summary>
    public double DensityScale { get; init; } = 1.0;

    /// <summary>Генерировать ли подлесок.</summary>
    public bool IncludeUnderstory { get; init; } = true;

    /// <summary>Мягко приводит настройки к допустимым диапазонам.</summary>
    public FloraGenerationOptions Clamped()
    {
        double extent = double.IsFinite(HalfExtentMeters) ? Math.Clamp(HalfExtentMeters, 24.0, 512.0) : 96.0;
        int maxTrees = Math.Clamp(MaxTreesPerRegion, 0, 2000);
        int maxPatches = Math.Clamp(MaxGrovePatches, 0, 24);
        double scale = double.IsFinite(DensityScale) ? Math.Clamp(DensityScale, 0.0, 2.0) : 1.0;
        return this with
        {
            HalfExtentMeters = extent,
            MaxTreesPerRegion = maxTrees,
            MaxGrovePatches = maxPatches,
            DensityScale = scale,
        };
    }
}

/// <summary>Бюджет стриминга/LOD флоры для тира качества.</summary>
/// <param name="Tier">Тир качества.</param>
/// <param name="MaxActiveTrees">Максимум активных деревьев.</param>
/// <param name="MaxActiveUnderstory">Максимум активных экземпляров подлеска.</param>
/// <param name="MaxActivePatches">Максимум активных патчей.</param>
/// <param name="LodHighDistanceMeters">Дистанция полного LOD, м.</param>
/// <param name="LodMediumDistanceMeters">Дистанция среднего LOD, м.</param>
/// <param name="LodLowDistanceMeters">Дистанция низкого LOD, м.</param>
/// <param name="CullDistanceMeters">Дистанция отсечения, м.</param>
/// <param name="UnderstoryShare01">Доля подлеска от бюджета (0..1).</param>
/// <param name="ShadowsEnabled">Включены ли тени.</param>
/// <param name="CostPerTree">Условная стоимость активного дерева.</param>
/// <param name="CostPerUnderstory">Условная стоимость подлеска.</param>
/// <param name="BudgetCostPerFrame">Бюджет стоимости на кадр.</param>
public sealed record FloraStreamingBudget(
    FloraQualityTier Tier,
    int MaxActiveTrees,
    int MaxActiveUnderstory,
    int MaxActivePatches,
    double LodHighDistanceMeters,
    double LodMediumDistanceMeters,
    double LodLowDistanceMeters,
    double CullDistanceMeters,
    double UnderstoryShare01,
    bool ShadowsEnabled,
    int CostPerTree,
    int CostPerUnderstory,
    int BudgetCostPerFrame);

/// <summary>Запись плана стриминга для одного экземпляра.</summary>
/// <param name="TreeId">Идентификатор экземпляра.</param>
/// <param name="PatchId">Идентификатор патча.</param>
/// <param name="SpeciesId">Идентификатор вида.</param>
/// <param name="X">Координата X, м.</param>
/// <param name="Z">Координата Z, м.</param>
/// <param name="DistanceMeters">Дистанция до наблюдателя, м.</param>
/// <param name="Lod">Уровень детализации.</param>
/// <param name="IsUnderstory">Подлесок ли это.</param>
/// <param name="ShadowsEnabled">Нужна ли тень на этом LOD.</param>
/// <param name="Cost">Условная стоимость.</param>
public readonly record struct FloraStreamEntry(
    string TreeId,
    string PatchId,
    string SpeciesId,
    double X,
    double Z,
    double DistanceMeters,
    FloraLodLevel Lod,
    bool IsUnderstory,
    bool ShadowsEnabled,
    int Cost);

/// <summary>План стриминга флоры на кадр: активные экземпляры, LOD и стоимость.</summary>
public sealed record FloraStreamingFrame
{
    /// <summary>Использованный бюджет.</summary>
    public FloraStreamingBudget Budget { get; init; } = new(FloraQualityTier.LowSpec, 0, 0, 0, 0, 0, 0, 0, 0, false, 0, 0, 0);

    /// <summary>Активные записи в порядке приоритета.</summary>
    public IReadOnlyList<FloraStreamEntry> Entries { get; init; } = Array.Empty<FloraStreamEntry>();

    /// <summary>Активные патчи (идентификаторы).</summary>
    public IReadOnlyList<string> ActivePatchIds { get; init; } = Array.Empty<string>();

    /// <summary>Число активных деревьев.</summary>
    public int ActiveTreeCount { get; init; }

    /// <summary>Число активных экземпляров подлеска.</summary>
    public int ActiveUnderstoryCount { get; init; }

    /// <summary>Суммарная условная стоимость.</summary>
    public int TotalCost { get; init; }

    /// <summary>Число отсечённых/не поместившихся в бюджет экземпляров.</summary>
    public int CulledCount { get; init; }

    /// <summary>Укладывается ли план в бюджет.</summary>
    public bool WithinBudget { get; init; }
}
