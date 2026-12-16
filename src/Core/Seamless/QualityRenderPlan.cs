using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Параметры рендера и генерации бесшовной сцены, выведенные из пресета качества мира
/// (<see cref="WorldQualitySettings"/>). Чистое ядро без движка: значения только читаются адаптером.
/// </summary>
/// <remarks>
/// <para>
/// Смысл типа — превратить «декоративные» настройки пресетов в конкретные числа для сцены:
/// сегменты сфер/LOD, число звёзд неба (порог появления в шейдере), плотность пыли, тени,
/// масштаб рендера, лимит FPS, октавы планет/туманности/облаков, сегменты и полосы террейна,
/// число камней/огней/маяков, дальность объектов, бюджеты генерации и ОЗУ, энергосбережение.
/// </para>
/// <para>
/// Детерминизм: все значения — целые/дробные без культуры, зависят только от полей настроек.
/// Равенство записей сравнивает все параметры по значению (никаких массивов внутри).
/// </para>
/// </remarks>
public sealed record SeamlessRenderSettings
{
    /// <summary>Минимум сегментов сферы планеты (самый грубый LOD).</summary>
    public const int MinPlanetSegments = 12;

    /// <summary>Максимум сегментов сферы планеты (ближний LOD).</summary>
    public const int MaxPlanetSegments = 128;

    /// <summary>Минимальное число колец террейна.</summary>
    public const int MinTerrainRings = 8;

    /// <summary>Максимальное число колец террейна.</summary>
    public const int MaxTerrainRings = 64;

    /// <summary>Минимальное число сегментов террейна.</summary>
    public const int MinTerrainSegments = 16;

    /// <summary>Максимальное число сегментов террейна.</summary>
    public const int MaxTerrainSegments = 256;

    /// <summary>Порог появления мелких звёзд в небе при 800 звёздах (эталон High School).</summary>
    public const double ReferenceStarPresence = 0.972;

    /// <summary>Порог появления ярких звёзд в небе при 800 звёздах (эталон High School).</summary>
    public const double ReferenceBrightStarPresence = 0.993;

    /// <summary>Число звёзд, для которого калиброваны пороги появления.</summary>
    public const int ReferenceStarCount = 800;

    /// <summary>Нижняя граница порога появления звёзд (максимум звёзд — DPT Quantum PC2).</summary>
    public const double MinStarPresence = 0.90;

    /// <summary>Верхняя граница порога появления звёзд (почти пустое небо).</summary>
    public const double MaxStarPresence = 0.9995;

    /// <summary>Бюджет ОЗУ, ниже которого ближний LOD-меш планеты не строится, МБ.</summary>
    public const int NearLodRamThresholdMb = 96;

    /// <summary>Оценка «стоимости» одной единицы бюджета стриминга в треугольниках меш-задач.</summary>
    public const int TrianglesPerStreamingUnit = 4096;

    /// <summary>Пресет, из которого выведены параметры (после разрешения <c>Auto</c>).</summary>
    public WorldQualityPreset Preset { get; init; } = WorldQualityPreset.HighSchool;

    /// <summary>Заголовок пресета для журнала/HUD (например, «High School»).</summary>
    public string PresetTitle { get; init; } = "High School";

    /// <summary>Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>), учтённый при разрешении.</summary>
    public bool LowSpec { get; init; }

    /// <summary>Масштаб рендера 3D-кадра, % (50..100).</summary>
    public int RenderScalePercent { get; init; } = 100;

    /// <summary>Множитель масштаба рендера (0.5..1.0) для <c>Viewport.Scaling3DScale</c>.</summary>
    public double RenderScale { get; init; } = 1.0;

    /// <summary>Лимит FPS (0 — без ограничения) для <c>Engine.MaxFps</c>.</summary>
    public int FpsLimit { get; init; } = 120;

    /// <summary>Уровень теней (0 — выключены, 1..3 — режим/дальность направленного света).</summary>
    public int Shadows { get; init; } = 2;

    /// <summary>Число каскадов направленных теней: 1, 2 или 4.</summary>
    public int ShadowSplits { get; init; } = 2;

    /// <summary>Максимальная дальность теней в рендер-единицах.</summary>
    public float ShadowMaxDistance { get; init; } = 600.0f;

    /// <summary>Число звёзд неба (100..2000) — целевое значение из настроек.</summary>
    public int StarCount { get; init; } = 800;

    /// <summary>Порог появления мелких звёзд в шейдере неба (меньше — больше звёзд).</summary>
    public double StarPresenceThreshold { get; init; } = ReferenceStarPresence;

    /// <summary>Порог появления ярких звёзд в шейдере неба.</summary>
    public double BrightStarPresenceThreshold { get; init; } = ReferenceBrightStarPresence;

    /// <summary>Яркость звёзд неба (1 — эталон).</summary>
    public double StarBrightness { get; init; } = 1.0;

    /// <summary>Множитель плотности пыли/туманности в небе (0 — без пыли, 1 — эталон).</summary>
    public double DustAmount { get; init; } = 1.0;

    /// <summary>Число октав туманности/Млечного Пути в шейдере неба (1..3).</summary>
    public int NebulaOctaves { get; init; } = 2;

    /// <summary>Число октав облачного слоя в шейдере неба (1..3).</summary>
    public int CloudOctaves { get; init; } = 3;

    /// <summary>Детализация объектов (0..3): сегменты сфер, камни, полосы орбит, маяки.</summary>
    public int ObjectDetail { get; init; } = 3;

    /// <summary>Дальность отрисовки объектов, % (25..200).</summary>
    public int ObjectDistancePercent { get; init; } = 150;

    /// <summary>Множитель дальности объектов (0.25..2.0) для порогов LOD/видимости.</summary>
    public double ObjectDistanceScale { get; init; } = 1.5;

    /// <summary>Сегменты дальнего LOD планеты.</summary>
    public int FarSegments { get; init; } = 40;

    /// <summary>Кольца дальнего LOD планеты.</summary>
    public int FarRings { get; init; } = 20;

    /// <summary>Сегменты среднего LOD планеты.</summary>
    public int MidSegments { get; init; } = 64;

    /// <summary>Кольца среднего LOD планеты.</summary>
    public int MidRings { get; init; } = 32;

    /// <summary>Сегменты ближнего LOD планеты.</summary>
    public int NearSegments { get; init; } = 96;

    /// <summary>Кольца ближнего LOD планеты.</summary>
    public int NearRings { get; init; } = 48;

    /// <summary>Сегменты сферы атмосферной оболочки.</summary>
    public int AtmosphereSegments { get; init; } = 56;

    /// <summary>Кольца сферы атмосферной оболочки.</summary>
    public int AtmosphereRings { get; init; } = 28;

    /// <summary>Качество атмосферы (0..3) как индекс шейдера/LOD.</summary>
    public int AtmosphereQuality { get; init; } = 2;

    /// <summary>Рекомендуемое число шагов атмосферы (8..24) из настроек.</summary>
    public int AtmosphereSteps { get; init; } = 16;

    /// <summary>true — шейдеры (небо, планета, террейн) работают в щадящем режиме <c>low_spec</c>.</summary>
    public bool LowSpecShaders { get; init; }

    /// <summary>Детализация текстур (0..3): октавы процедурных материалов и туманности.</summary>
    public int TextureDetail { get; init; } = 2;

    /// <summary>Число октав шейдера планеты (2..5).</summary>
    public int PlanetOctaves { get; init; } = 4;

    /// <summary>Land LOD (0..4): детализация поверхности/рельефа.</summary>
    public int LandLod { get; init; } = 3;

    /// <summary>Детализация террейна (0..3).</summary>
    public int TerrainDetail { get; init; } = 2;

    /// <summary>Кольца радиального патча террейна.</summary>
    public int TerrainRings { get; init; } = 38;

    /// <summary>Сегменты радиального патча террейна.</summary>
    public int TerrainSegments { get; init; } = 102;

    /// <summary>Октавы рельефа (2..5) из настроек.</summary>
    public int TerrainOctaves { get; init; } = 4;

    /// <summary>Сила микродетали шейдера террейна (0.15..1.0).</summary>
    public double TerrainDetailStrength { get; init; } = 0.71;

    /// <summary>Множитель радиуса патча террейна (0.5..2.0): «полосы» Land LOD.</summary>
    public double TerrainPatchScale { get; init; } = 1.5;

    /// <summary>Число камней вокруг площадки.</summary>
    public int RockCount { get; init; } = 26;

    /// <summary>Число огней посадочной площадки.</summary>
    public int PadLightCount { get; init; } = 8;

    /// <summary>Число маяков орбитальной станции.</summary>
    public int StationBeaconCount { get; init; } = 4;

    /// <summary>Число точек на орбиту (полосы линий орбит).</summary>
    public int OrbitSamples { get; init; } = 96;

    /// <summary>Показывать ли поле камней на поверхности.</summary>
    public bool ShowRockField { get; init; } = true;

    /// <summary>Показывать ли мигающие огни корабля.</summary>
    public bool ShowShipBlinkLights { get; init; } = true;

    /// <summary>Скорость генерации, % (50..200) — множитель бюджета.</summary>
    public int GenerationSpeedPercent { get; init; } = 150;

    /// <summary>Эффективный темп генерации, задач/с.</summary>
    public double GenerationRatePerSecond { get; init; } = 15.0;

    /// <summary>Эффективный бюджет стриминга, единиц на тик.</summary>
    public double StreamingBudgetPerTick { get; init; } = 144.0;

    /// <summary>Лимит одновременно генерируемых задач (чанков).</summary>
    public int ChunkBudget { get; init; } = 16;

    /// <summary>Лимит активных объектов мира.</summary>
    public int MaxActiveObjects { get; init; } = 256;

    /// <summary>Сколько тел рендерить полностью (сфера+атмосфера+маркер) при <see cref="MaxActiveObjects"/>.</summary>
    public int MaxActiveBodies { get; init; } = 85;

    /// <summary>Бюджет ОЗУ под кэши/стриминг, МБ.</summary>
    public int RamBudgetMb { get; init; } = 512;

    /// <summary>Бюджет ОЗУ в байтах.</summary>
    public long RamBudgetBytes { get; init; } = 512L * 1024L * 1024L;

    /// <summary>Энергосбережение: фоновые обновления вдвое реже.</summary>
    public bool PowerSaving { get; init; }

    /// <summary>true — ближний LOD планеты строится (бюджет ОЗУ достаточен).</summary>
    public bool BuildNearLod => RamBudgetMb >= NearLodRamThresholdMb;

    /// <summary>
    /// Бюджет стриминга/генерации для <see cref="SeamlessGenerationQueue"/>: число задач и чанков
    /// за кадр = <see cref="ChunkBudget"/>, треугольники = «единицы × 4096», память = 1/64 бюджета ОЗУ,
    /// множитель скорости = <see cref="GenerationSpeedPercent"/> / 100, масштаб LOD = дальность объектов.
    /// </summary>
    /// <returns>Нормализованный бюджет стриминга.</returns>
    public SeamlessStreamingBudget ToStreamingBudget()
    {
        int chunkBudget = Math.Clamp(ChunkBudget, 1, 32);
        double units = Math.Max(0.0, StreamingBudgetPerTick);
        double triangles = units * TrianglesPerStreamingUnit;
        if (double.IsNaN(triangles) || triangles < 0.0)
        {
            triangles = 0.0;
        }

        int maxTriangles = triangles >= SeamlessStreamingBudget.MaxTrianglesPerFrameCap
            ? SeamlessStreamingBudget.MaxTrianglesPerFrameCap
            : (int)Math.Round(triangles, MidpointRounding.AwayFromZero);
        long memoryPerFrame = Math.Max(1L, RamBudgetBytes / 64L);
        return new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = chunkBudget,
            MaxChunksPerFrame = chunkBudget,
            MaxTrianglesPerFrame = Math.Max(4096, maxTriangles),
            MaxMemoryBytesPerFrame = memoryPerFrame,
            MaxCachedObjects = Math.Max(8, chunkBudget * 4),
            MaxCachedChunks = Math.Max(8, chunkBudget * 4),
            MaxCachedTriangles = Math.Max(64_000, Math.Max(4096, maxTriangles) * 8),
            MaxCachedMemoryBytes = Math.Max(1L << 20, RamBudgetBytes / 4L),
            GenerationSpeedMultiplier = Math.Clamp(GenerationSpeedPercent, 0, 200) / 100.0,
            LodDetailScale = Math.Clamp(ObjectDistanceScale, SeamlessStreamingBudget.MinLodDetailScale, SeamlessStreamingBudget.MaxLodDetailScale),
        }.Clamped();
    }

    /// <summary>Компактное описание плана для журнала (без культуры, стабильный порядок).</summary>
    /// <returns>Строка вида «High School | render 100% 120FPS | тени 2x2 ...».</returns>
    public string Describe()
    {
        var text = new StringBuilder(320);
        text.Append(PresetTitle);
        text.Append(LowSpec ? " (LowSpec)" : string.Empty);
        text.Append(CultureInfo.InvariantCulture, $" | render {RenderScalePercent}%");
        text.Append(CultureInfo.InvariantCulture, $" | FPS {(FpsLimit == 0 ? "без лимита" : FpsLimit.ToString(CultureInfo.InvariantCulture))}");
        text.Append(CultureInfo.InvariantCulture, $" | тени {Shadows}x{ShadowSplits} d={ShadowMaxDistance:0}");
        text.Append(CultureInfo.InvariantCulture, $" | звёзды {StarCount} порог {StarPresenceThreshold:0.0000}");
        text.Append(CultureInfo.InvariantCulture, $" | пыль {DustAmount:0.00} туманность {NebulaOctaves} облака {CloudOctaves}");
        text.Append(CultureInfo.InvariantCulture, $" | сфера {FarSegments}/{MidSegments}/{NearSegments} атмосфера {AtmosphereSegments} шагов {AtmosphereSteps}");
        text.Append(CultureInfo.InvariantCulture, $" | планета {PlanetOctaves} окт, текстуры {TextureDetail}");
        text.Append(CultureInfo.InvariantCulture, $" | террейн {TerrainRings}x{TerrainSegments} патч x{TerrainPatchScale:0.00} сила {TerrainDetailStrength:0.00}");
        text.Append(CultureInfo.InvariantCulture, $" | объекты детализация {ObjectDetail} дальность {ObjectDistancePercent}% тел {MaxActiveBodies}");
        text.Append(CultureInfo.InvariantCulture, $" | камни {RockCount} огни {PadLightCount} маяки {StationBeaconCount} орбита {OrbitSamples}");
        text.Append(CultureInfo.InvariantCulture, $" | генерация {GenerationRatePerSecond:0.0}/с бюджет {StreamingBudgetPerTick:0} чанков {ChunkBudget}");
        text.Append(CultureInfo.InvariantCulture, $" | ОЗУ {RamBudgetMb} МБ{(BuildNearLod ? string.Empty : " без ближнего LOD")}");
        text.Append(PowerSaving ? " | энергосбережение" : string.Empty);
        return text.ToString();
    }
}

/// <summary>
/// Чистое отображение настроек качества мира (<see cref="WorldQualitySettings"/>) в
/// <see cref="SeamlessRenderSettings"/>: таблицы сегментов/LOD, пороги звёзд, бюджеты.
/// </summary>
/// <remarks>
/// <para>
/// Формулы подобраны так, чтобы эталонные пресеты давали монотонный рост нагрузки
/// (Potato PC &lt; Илья Anbernic &lt; Easy &lt; Гадалка &lt; High School ≤ Steam Deck ≤ DPT Quantum PC2)
/// и чтобы значения по умолчанию сохраняли прежнее поведение шейдеров: при High School
/// порог звёзд = 0.972, пыль = 1.0, туманность 2 октавы, облака 3 октавы — ровно как в шейдере
/// без юниформ. Отдельные таблицы мешей повторяют прежние уровни демо: индекс 0 ≈ старый LowSpec,
/// 1 ≈ Easy, 2 ≈ старый Normal, 3 ≈ старый High.
/// </para>
/// <para>
/// Класс не мутирует настройки (берёт копию через <see cref="WorldQualitySettings.Resolve"/>)
/// и не бросает исключений на битых значениях: <see cref="WorldQualitySettings.Normalize"/>
/// уже зажал диапазоны.
/// </para>
/// </remarks>
public static class QualityRenderPlan
{
    private static readonly SeamlessRenderSettings DefaultValue = FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

    /// <summary>Эталонный план (High School, обычное устройство) — используется, если настроек нет.</summary>
    public static SeamlessRenderSettings Default => DefaultValue;

    /// <summary>
    /// Строит план из настроек качества мира; <see langword="null"/> даёт эталон авто-выбора
    /// (<c>High School</c>, либо <c>Илья Anbernic</c> при <paramref name="lowSpec"/>).
    /// </summary>
    /// <param name="quality">Текущие настройки качества мира (может быть <see langword="null"/>).</param>
    /// <param name="lowSpec">true — профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    /// <returns>План рендера/генерации.</returns>
    public static SeamlessRenderSettings From(WorldQualitySettings? quality, bool lowSpec)
    {
        if (quality is null)
        {
            return FromPreset(WorldQualityPreset.Auto, lowSpec);
        }

        return FromResolved(quality.Resolve(lowSpec), lowSpec);
    }

    /// <summary>
    /// Строит план из уже разрешённых настроек (копию не делает; значения не меняются).
    /// </summary>
    /// <param name="resolved">Разрешённые настройки (обычно результат <see cref="WorldQualitySettings.Resolve"/>).</param>
    /// <param name="lowSpec">true — профиль слабого устройства.</param>
    /// <returns>План рендера/генерации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="resolved"/> равен <see langword="null"/>.</exception>
    public static SeamlessRenderSettings FromResolved(WorldQualitySettings resolved, bool lowSpec)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        WorldQualityPreset preset = resolved.Preset == WorldQualityPreset.Auto
            ? WorldQualityPresets.ResolvePreset(WorldQualityPreset.Auto, lowSpec)
            : resolved.Preset;

        int detail = Math.Clamp(resolved.ObjectDetail, WorldQualitySettings.MinObjectDetail, WorldQualitySettings.MaxObjectDetail);
        int texture = Math.Clamp(resolved.TextureDetail, WorldQualitySettings.MinTextureDetail, WorldQualitySettings.MaxTextureDetail);
        int atmosphere = Math.Clamp(resolved.AtmosphereQuality, WorldQualitySettings.MinAtmosphereQuality, WorldQualitySettings.MaxAtmosphereQuality);
        int terrain = Math.Clamp(resolved.TerrainDetail, WorldQualitySettings.MinTerrainDetail, WorldQualitySettings.MaxTerrainDetail);
        int landLod = Math.Clamp(resolved.LandLod, WorldQualitySettings.MinLandLod, WorldQualitySettings.MaxLandLod);
        int particles = Math.Clamp(resolved.Particles, WorldQualitySettings.MinParticles, WorldQualitySettings.MaxParticles);
        int dust = Math.Clamp(resolved.DustDensity, WorldQualitySettings.MinDustDensity, WorldQualitySettings.MaxDustDensity);
        int shadows = Math.Clamp(resolved.Shadows, WorldQualitySettings.MinShadows, WorldQualitySettings.MaxShadows);
        int starCount = Math.Clamp(resolved.StarCount, WorldQualitySettings.MinStarCount, WorldQualitySettings.MaxStarCount);
        int ramMb = Math.Clamp(resolved.RamBudgetMb, WorldQualitySettings.MinRamBudgetMb, WorldQualitySettings.MaxRamBudgetMb);

        (int farSeg, int farRing) = PlanetSphere(detail, 0);
        (int midSeg, int midRing) = PlanetSphere(detail, 1);
        (int nearSeg, int nearRing) = PlanetSphere(detail, 2);
        (int atmoSeg, int atmoRing) = AtmosphereSphere(atmosphere);

        int terrainRings = Math.Clamp(
            12 + (6 * landLod) + (4 * terrain),
            SeamlessRenderSettings.MinTerrainRings,
            SeamlessRenderSettings.MaxTerrainRings);
        int terrainSegments = Math.Clamp(
            24 + (18 * landLod) + (12 * terrain),
            SeamlessRenderSettings.MinTerrainSegments,
            SeamlessRenderSettings.MaxTerrainSegments);

        int fpsLimit = resolved.EffectiveFpsLimit;
        int renderScalePercent = Math.Clamp(resolved.RenderScale, WorldQualitySettings.MinRenderScale, WorldQualitySettings.MaxRenderScale);

        return new SeamlessRenderSettings
        {
            Preset = preset,
            PresetTitle = WorldQualityPresets.Get(preset).Title,
            LowSpec = lowSpec,
            RenderScalePercent = renderScalePercent,
            RenderScale = renderScalePercent / 100.0,
            FpsLimit = fpsLimit,
            Shadows = shadows,
            ShadowSplits = ShadowSplits(shadows),
            ShadowMaxDistance = ShadowMaxDistance(shadows),
            StarCount = starCount,
            StarPresenceThreshold = StarPresence(starCount),
            BrightStarPresenceThreshold = BrightStarPresence(starCount),
            StarBrightness = 1.0,
            DustAmount = DustAmount(dust),
            NebulaOctaves = NebulaOctaves(texture),
            CloudOctaves = CloudOctaves(atmosphere),
            ObjectDetail = detail,
            ObjectDistancePercent = Math.Clamp(resolved.ObjectDistance, WorldQualitySettings.MinObjectDistance, WorldQualitySettings.MaxObjectDistance),
            ObjectDistanceScale = resolved.ObjectDistanceScale,
            FarSegments = farSeg,
            FarRings = farRing,
            MidSegments = midSeg,
            MidRings = midRing,
            NearSegments = nearSeg,
            NearRings = nearRing,
            AtmosphereSegments = atmoSeg,
            AtmosphereRings = atmoRing,
            AtmosphereQuality = atmosphere,
            AtmosphereSteps = resolved.AtmosphereSteps,
            LowSpecShaders = atmosphere == WorldQualitySettings.MinAtmosphereQuality && texture <= 1,
            TextureDetail = texture,
            PlanetOctaves = Math.Clamp(texture + 2, 2, 5),
            LandLod = landLod,
            TerrainDetail = terrain,
            TerrainRings = terrainRings,
            TerrainSegments = terrainSegments,
            TerrainOctaves = resolved.TerrainOctaves,
            TerrainDetailStrength = Math.Clamp(0.20 + (0.18 * terrain) + (0.05 * landLod), 0.15, 1.0),
            TerrainPatchScale = Math.Clamp(0.5 + (0.25 * landLod) + (0.125 * terrain), 0.5, 2.0),
            RockCount = detail switch { 0 => 0, 1 => 8, 2 => 18, _ => 26 },
            PadLightCount = particles switch { 0 => 0, 1 => 4, 2 => 8, _ => 8 },
            StationBeaconCount = particles switch { 0 => 0, 1 => 2, 2 => 4, _ => 4 },
            OrbitSamples = detail switch { 0 => 48, 1 => 64, 2 => 80, _ => 96 },
            ShowRockField = detail > 0,
            ShowShipBlinkLights = particles > 0,
            GenerationSpeedPercent = Math.Clamp(resolved.GenerationSpeed, WorldQualitySettings.MinGenerationSpeed, WorldQualitySettings.MaxGenerationSpeed),
            GenerationRatePerSecond = resolved.EffectiveGenerationRate,
            StreamingBudgetPerTick = resolved.EffectiveStreamingBudget,
            ChunkBudget = Math.Clamp(resolved.ChunkBudget, WorldQualitySettings.MinChunkBudget, WorldQualitySettings.MaxChunkBudget),
            MaxActiveObjects = Math.Clamp(resolved.MaxActiveObjects, WorldQualitySettings.MinMaxActiveObjects, WorldQualitySettings.MaxMaxActiveObjects),
            MaxActiveBodies = Math.Max(1, Math.Clamp(resolved.MaxActiveObjects, WorldQualitySettings.MinMaxActiveObjects, WorldQualitySettings.MaxMaxActiveObjects) / 3),
            RamBudgetMb = ramMb,
            RamBudgetBytes = ramMb * 1024L * 1024L,
            PowerSaving = resolved.PowerSaving,
        };
    }

    /// <summary>
    /// Строит план из пресета (эталонных значений), не трогая пользовательские настройки.
    /// </summary>
    /// <param name="preset">Пресет (для <see cref="WorldQualityPreset.Auto"/> — авто-выбор).</param>
    /// <param name="lowSpec">true — профиль слабого устройства.</param>
    /// <returns>План рендера/генерации.</returns>
    public static SeamlessRenderSettings FromPreset(WorldQualityPreset preset, bool lowSpec)
    {
        WorldQualityPreset concrete = WorldQualityPresets.ResolvePreset(preset, lowSpec);
        WorldQualitySettings values = WorldQualityPresets.Get(concrete).Values.Clone();
        values.Preset = concrete;
        values.Normalize();
        return FromResolved(values, lowSpec);
    }

    /// <summary>Сегменты/кольца сферы планеты для LOD (0 — дальний, 1 — средний, 2 — ближний).</summary>
    /// <param name="detail">Детализация объектов (0..3).</param>
    /// <param name="lod">Индекс LOD 0..2.</param>
    /// <returns>Пара «сегменты, кольца».</returns>
    public static (int Segments, int Rings) PlanetSphere(int detail, int lod) => lod switch
    {
        0 => detail switch { 0 => (24, 12), 1 => (28, 14), 2 => (32, 16), _ => (40, 20) },
        1 => detail switch { 0 => (36, 18), 1 => (40, 20), 2 => (48, 24), _ => (64, 32) },
        _ => detail switch { 0 => (48, 24), 1 => (52, 26), 2 => (64, 32), _ => (96, 48) },
    };

    /// <summary>Сегменты/кольца атмосферной оболочки для качества атмосферы (0..3).</summary>
    /// <param name="atmosphereQuality">Качество атмосферы (0..3).</param>
    /// <returns>Пара «сегменты, кольца».</returns>
    public static (int Segments, int Rings) AtmosphereSphere(int atmosphereQuality) => atmosphereQuality switch
    {
        0 => (24, 12),
        1 => (30, 15),
        2 => (40, 20),
        _ => (56, 28),
    };

    /// <summary>
    /// Порог появления мелких звёзд в шейдере неба: 800 звёзд → 0.972 (эталон),
    /// 100 → 0.9965, 2000 → 0.93; зажат в [0.90; 0.9995].
    /// </summary>
    /// <param name="starCount">Число звёзд (100..2000).</param>
    /// <returns>Порог для юниформы <c>star_threshold</c>.</returns>
    public static double StarPresence(int starCount)
    {
        double count = Math.Clamp(starCount, WorldQualitySettings.MinStarCount, WorldQualitySettings.MaxStarCount);
        double presence = SeamlessRenderSettings.ReferenceStarPresence
            - (0.028 * ((count - SeamlessRenderSettings.ReferenceStarCount) / SeamlessRenderSettings.ReferenceStarCount));
        return Math.Clamp(presence, SeamlessRenderSettings.MinStarPresence, SeamlessRenderSettings.MaxStarPresence);
    }

    /// <summary>Порог появления ярких звёзд: 800 → 0.993, 2000 → 0.9825, 100 → 0.9976.</summary>
    /// <param name="starCount">Число звёзд (100..2000).</param>
    /// <returns>Порог для юниформы <c>bright_threshold</c>.</returns>
    public static double BrightStarPresence(int starCount)
    {
        double count = Math.Clamp(starCount, WorldQualitySettings.MinStarCount, WorldQualitySettings.MaxStarCount);
        double presence = SeamlessRenderSettings.ReferenceBrightStarPresence
            - (0.007 * ((count - SeamlessRenderSettings.ReferenceStarCount) / SeamlessRenderSettings.ReferenceStarCount));
        return Math.Clamp(presence, SeamlessRenderSettings.MinStarPresence, SeamlessRenderSettings.MaxStarPresence);
    }

    /// <summary>Множитель пыли/туманности: 0→0.0, 1→0.5, 2→1.0 (эталон), 3→1.4.</summary>
    /// <param name="dustDensity">Плотность пыли (0..3).</param>
    /// <returns>Множитель для юниформы <c>dust_amount</c>.</returns>
    public static double DustAmount(int dustDensity) => dustDensity switch
    {
        0 => 0.0,
        1 => 0.5,
        2 => 1.0,
        _ => 1.4,
    };

    /// <summary>Число октав туманности/Млечного Пути: текстуры 0–1 → 1, 2 → 2 (эталон), 3 → 3.</summary>
    /// <param name="textureDetail">Детализация текстур (0..3).</param>
    /// <returns>Число октав (1..3).</returns>
    public static int NebulaOctaves(int textureDetail) => textureDetail switch
    {
        <= 1 => 1,
        2 => 2,
        _ => 3,
    };

    /// <summary>Число октав облачного слоя неба: атмосфера 0 → 1, 1 → 2, 2–3 → 3 (эталон).</summary>
    /// <param name="atmosphereQuality">Качество атмосферы (0..3).</param>
    /// <returns>Число октав (1..3).</returns>
    public static int CloudOctaves(int atmosphereQuality) => atmosphereQuality switch
    {
        0 => 1,
        1 => 2,
        _ => 3,
    };

    /// <summary>Число каскадов теней: 0–1 → 0 (выключены), 2 → 2, 3 → 4.</summary>
    /// <param name="shadows">Уровень теней (0..3).</param>
    /// <returns>0, 1, 2 или 4 каскада.</returns>
    public static int ShadowSplits(int shadows) => shadows switch
    {
        0 => 0,
        1 => 1,
        2 => 2,
        _ => 4,
    };

    /// <summary>Дальность направленных теней в рендер-единицах: 0 → 0, 1 → 250, 2 → 600, 3 → 1500.</summary>
    /// <param name="shadows">Уровень теней (0..3).</param>
    /// <returns>Дальность теней.</returns>
    public static float ShadowMaxDistance(int shadows) => shadows switch
    {
        0 => 0.0f,
        1 => 250.0f,
        2 => 600.0f,
        _ => 1500.0f,
    };
}