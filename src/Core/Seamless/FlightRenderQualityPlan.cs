using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Параметры рендера <b>основного полёта</b> (<c>SystemFlightView</c>), выведенные из пресета
/// качества мира (<see cref="WorldQualitySettings"/>). Чистое ядро без движка: значения только читаются
/// рендер-слоем полёта, ничего не мутируется.
/// </summary>
/// <remarks>
/// <para>
/// Смысл типа — превратить «декоративные» настройки пресетов в конкретные числа сцены полёта:
/// масштаб 3D-буфера, лимит FPS, тени направленного света, плотность звёзд неба и пыли,
/// сегменты сфер планет/атмосфер, октавы процедурных материалов, число маяков станции и
/// период фоновых обновлений (энергосбережение).
/// </para>
/// <para>
/// Запись (record) сравнивается по значению: смена любого поля означает «пресет изменился» и
/// повод применить план к живой сцене без перезапуска.
/// </para>
/// <para>
/// Значения по умолчанию соответствуют пресету <see cref="WorldQualityPreset.HighSchool"/>,
/// который совпадает с прежним видом полёта (сферы 48×24, 420 частиц пыли, плотность звёзд 0.055),
/// кроме сознательно подключённых настроек (лимит FPS, тени, энергосбережение).
/// </para>
/// </remarks>
public sealed record FlightQualitySettings
{
    /// <summary>Сегменты сферы планеты полёта при детализации объектов 0 (Potato PC).</summary>
    public const int MinPlanetSegments = 24;

    /// <summary>Сегменты сферы планеты полёта при детализации объектов 3 (High School и выше).</summary>
    public const int MaxPlanetSegments = 48;

    /// <summary>Сегменты сферы атмосферной оболочки при качестве атмосферы 0.</summary>
    public const int MinAtmosphereSegments = 24;

    /// <summary>Сегменты сферы атмосферной оболочки при качестве атмосферы 3.</summary>
    public const int MaxAtmosphereSegments = 56;

    /// <summary>Максимальное число частиц пыли полёта (плотность 3, обычное устройство).</summary>
    public const int MaxDustParticles = 560;

    /// <summary>Период фоновых обновлений без энергосбережения (каждый кадр).</summary>
    public const int DefaultBackgroundUpdatePeriod = 1;

    /// <summary>Период фоновых обновлений при <see cref="PowerSaving"/> (через кадр).</summary>
    public const int PowerSavingBackgroundUpdatePeriod = 2;

    /// <summary>true — план построен из реальных настроек (false — прежний вид полёта после сбоя чтения).</summary>
    public bool SettingsAvailable { get; init; } = true;

    /// <summary>Пресет, из которого выведен план (после разрешения <see cref="WorldQualityPreset.Auto"/>).</summary>
    public WorldQualityPreset Preset { get; init; } = WorldQualityPreset.HighSchool;

    /// <summary>Заголовок пресета для журнала (например, «High School»).</summary>
    public string PresetTitle { get; init; } = "High School";

    /// <summary>Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>), учтённый при разрешении.</summary>
    public bool LowSpec { get; init; }

    /// <summary>Масштаб рендера 3D-кадра, % (50..100).</summary>
    public int RenderScalePercent { get; init; } = 100;

    /// <summary>Множитель масштаба 3D-буфера (0.5..1.0) для <c>Viewport.Scaling3DScale</c>.</summary>
    public double RenderScale { get; init; } = 1.0;

    /// <summary>Лимит FPS (0 — без ограничения) для <c>Engine.MaxFps</c>.</summary>
    public int FpsLimit { get; init; } = 120;

    /// <summary>Уровень теней (0 — выключены, 1..3 — режим/дальность направленного света).</summary>
    public int Shadows { get; init; } = 2;

    /// <summary>Число каскадов направленных теней: 0 (выключены), 1, 2 или 4.</summary>
    public int ShadowSplits { get; init; } = 2;

    /// <summary>Дальность направленных теней в рендер-единицах полосы (км в P).</summary>
    public float ShadowMaxDistance { get; init; } = 600.0f;

    /// <summary>Число звёзд неба из настроек (100..2000).</summary>
    public int StarCount { get; init; } = 800;

    /// <summary>Плотность звёзд для юниформы <c>star_density</c> шейдера <c>space_sky</c>.</summary>
    public double StarDensity { get; init; } = 0.055;

    /// <summary>Число частиц пыли полёта (MultiMesh инстансов).</summary>
    public int DustParticles { get; init; } = 420;

    /// <summary>Детализация объектов (0..3) — сегменты сфер и тор станции.</summary>
    public int ObjectDetail { get; init; } = 3;

    /// <summary>Множитель дальности отрисовки объектов (0.25..2.0) для LOD-политики бесшовного мира.</summary>
    public double ObjectDistanceScale { get; init; } = 1.5;

    /// <summary>Сегменты сферы планеты в полёте.</summary>
    public int PlanetSegments { get; init; } = MaxPlanetSegments;

    /// <summary>Кольца сферы планеты в полёте.</summary>
    public int PlanetRings { get; init; } = 24;

    /// <summary>Сегменты сферы атмосферной оболочки планеты.</summary>
    public int AtmosphereSegments { get; init; } = MaxPlanetSegments;

    /// <summary>Кольца сферы атмосферной оболочки планеты.</summary>
    public int AtmosphereRings { get; init; } = 24;

    /// <summary>Кольца тора орбитальной станции.</summary>
    public int StationRingRings { get; init; } = 48;

    /// <summary>Сегменты профиля тора орбитальной станции.</summary>
    public int StationRingSegments { get; init; } = 12;

    /// <summary>Детализация текстур/процедурных материалов (0..3).</summary>
    public int TextureDetail { get; init; } = 2;

    /// <summary>Число октав FBM планетных шейдеров (2..4; 0 — не задавать).</summary>
    public int PlanetOctaves { get; init; } = 3;

    /// <summary>Качество океанического шейдера (0..2): октавы воды/облаков.</summary>
    public int OceanQuality { get; init; } = 2;

    /// <summary>Качество кратеров каменистой планеты (1..4).</summary>
    public int CraterQuality { get; init; } = 2;

    /// <summary>true — шейдер неба работает в щадящем режиме <c>low_spec</c>.</summary>
    public bool LowSpecShaders { get; init; }

    /// <summary>Качество атмосферы (0..3) — сегменты оболочки.</summary>
    public int AtmosphereQuality { get; init; } = 2;

    /// <summary>Плотность частиц/эффектов (0..3) — маяки станции и мигающие огни корабля.</summary>
    public int Particles { get; init; } = 2;

    /// <summary>Сколько маяков орбитальной станции видно (0/2/4/4).</summary>
    public int StationBeacons { get; init; } = 4;

    /// <summary>Показывать ли мигающие огни пристыкованного корабля.</summary>
    public bool ShowShipBlinkLights { get; init; } = true;

    /// <summary>Энергосбережение: фоновые юниформы обновляются реже.</summary>
    public bool PowerSaving { get; init; }

    /// <summary>Период фоновых обновлений в кадрах (1 — каждый кадр, 2 — через кадр).</summary>
    public int BackgroundUpdatePeriod { get; init; } = DefaultBackgroundUpdatePeriod;

    /// <summary>Компактное описание плана для журнала (без культуры, стабильный порядок полей).</summary>
    /// <returns>Строка вида «High School | render 100% | FPS 120 | тени 2x2 d=600 …».</returns>
    public string Describe()
    {
        var text = new StringBuilder(256);
        text.Append(PresetTitle);
        text.Append(LowSpec ? " (LowSpec)" : string.Empty);
        text.Append(SettingsAvailable ? string.Empty : " (фолбэк: прежний вид)");
        text.Append(CultureInfo.InvariantCulture, $" | render {RenderScalePercent}%");
        text.Append(CultureInfo.InvariantCulture, $" | FPS {(FpsLimit == 0 ? "без лимита" : FpsLimit.ToString(CultureInfo.InvariantCulture))}");
        text.Append(CultureInfo.InvariantCulture, $" | тени {Shadows}x{ShadowSplits} d={ShadowMaxDistance:0}");
        text.Append(CultureInfo.InvariantCulture, $" | звёзды {StarCount} ({StarDensity:0.0000}) пыль {DustParticles}");
        text.Append(CultureInfo.InvariantCulture, $" | сфера {PlanetSegments}x{PlanetRings} атмосфера {AtmosphereSegments}x{AtmosphereRings}");
        text.Append(CultureInfo.InvariantCulture, $" | октавы {PlanetOctaves} океан {OceanQuality} кратеры {CraterQuality} текстуры {TextureDetail}");
        text.Append(CultureInfo.InvariantCulture, $" | тор {StationRingRings}x{StationRingSegments} маяки {StationBeacons}");
        text.Append(CultureInfo.InvariantCulture, $" | объекты {ObjectDetail} дальность {ObjectDistanceScale:0.00}");
        text.Append(PowerSaving ? $" | энергосбережение (обновления 1/{BackgroundUpdatePeriod})" : string.Empty);
        return text.ToString();
    }
}

/// <summary>
/// Чистое отображение настроек качества мира (<see cref="WorldQualitySettings"/>) в параметры
/// рендера основного полёта (<see cref="FlightQualitySettings"/>).
/// </summary>
/// <remarks>
/// <para>
/// Единственный вход — <see cref="SeamlessQualityBinding"/>: он уже разрешает
/// <see cref="WorldQualityPreset.Auto"/> под устройство, держит LowSpec-минимумы звёзд/пыли и
/// безопасный фолбэк при недоступных настройках. Поэтому план полёта и LOD-политика бесшовного
/// мира всегда считаются из одних и тех же чисел (нет второй таблицы звёзд/пыли).
/// </para>
/// <para>
/// <b>LowSpec не ухудшается:</b> на слабом устройстве плотность звёзд и число частиц пыли остаются
/// прежними (0.055 и 240 — из <see cref="SeamlessQualityBinding"/>), октавы планет/кратеров/океана
/// держатся на прежних значениях шейдеров, а из пресета применяются только те рычаги, которые
/// дают реальную экономию: масштаб 3D-буфера, лимит FPS, тени, сегменты сфер и маяки.
/// </para>
/// <para>
/// Детерминизм: значения — целые/дробные без культуры и без времени; два вызова с одинаковым
/// входом дают равные записи.
/// </para>
/// </remarks>
public static class FlightRenderQualityPlan
{
    /// <summary>Сегменты сферы планеты, соответствующие <see cref="FlightQualitySettings.MaxPlanetSegments"/>.</summary>
    public const int ReferencePlanetSegments = 48;

    /// <summary>Кольца сферы планеты, соответствующие <see cref="ReferencePlanetSegments"/>.</summary>
    public const int ReferencePlanetRings = 24;

    /// <summary>Сегменты сферы атмосферы, соответствующие прежнему виду полёта.</summary>
    public const int ReferenceAtmosphereSegments = 48;

    /// <summary>Кольца сферы атмосферы, соответствующие прежнему виду полёта.</summary>
    public const int ReferenceAtmosphereRings = 24;

    /// <summary>Кольца тора станции, соответствующие прежнему виду полёта.</summary>
    public const int ReferenceStationRingRings = 48;

    /// <summary>Сегменты тора станции, соответствующие прежнему виду полёта.</summary>
    public const int ReferenceStationRingSegments = 12;

    /// <summary>Октавы планетных шейдеров по умолчанию (значение юниформы в шейдере).</summary>
    public const int DefaultPlanetOctaves = 3;

    /// <summary>Качество океанического шейдера по умолчанию (значение юниформы в шейдере).</summary>
    public const int DefaultOceanQuality = 2;

    /// <summary>Качество кратеров по умолчанию (значение юниформы в шейдере).</summary>
    public const int DefaultCraterQuality = 2;

    private static readonly FlightQualitySettings LegacyValue = CreateLegacy(lowSpec: false);

    private static readonly FlightQualitySettings DefaultValue = FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

    /// <summary>Эталонный план полёта (High School, обычное устройство) — используется по умолчанию.</summary>
    public static FlightQualitySettings Default => DefaultValue;

    /// <summary>
    /// Прежний вид полёта (до подключения пресетов): 100% 3D-буфера, без лимита FPS, без теней,
    /// сферы 48×24, атмосфера 48×24, тор 48×12, четыре маяка, шейдеры на значениях по умолчанию.
    /// </summary>
    /// <param name="lowSpec">true — профиль слабого устройства (океан в экономном режиме, как раньше).</param>
    /// <returns>План с <see cref="FlightQualitySettings.SettingsAvailable"/> = false и прежними числами.</returns>
    public static FlightQualitySettings Legacy(bool lowSpec) => lowSpec ? CreateLegacy(true) : LegacyValue;

    /// <summary>
    /// Строит план из готовой привязки качества (полёт уже прочитал настройки и держит
    /// <see cref="SeamlessQualityBinding"/> для бесшовного мира).
    /// </summary>
    /// <param name="binding">Привязка качества мира (не <see langword="null"/>).</param>
    /// <returns>Параметры рендера полёта; при недоступных настройках — <see cref="Legacy"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="binding"/> равен <see langword="null"/>.</exception>
    public static FlightQualitySettings From(SeamlessQualityBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (!binding.SettingsAvailable)
        {
            return Legacy(binding.LowSpec);
        }

        int detail = Math.Clamp(
            binding.ObjectDetail,
            WorldQualitySettings.MinObjectDetail,
            WorldQualitySettings.MaxObjectDetail);
        int texture = Math.Clamp(
            binding.TextureDetail,
            WorldQualitySettings.MinTextureDetail,
            WorldQualitySettings.MaxTextureDetail);
        int atmosphere = Math.Clamp(
            binding.AtmosphereQuality,
            WorldQualitySettings.MinAtmosphereQuality,
            WorldQualitySettings.MaxAtmosphereQuality);
        int particles = Math.Clamp(binding.Particles, WorldQualitySettings.MinParticles, WorldQualitySettings.MaxParticles);
        int shadows = Math.Clamp(binding.Shadows, WorldQualitySettings.MinShadows, WorldQualitySettings.MaxShadows);
        int starCount = Math.Clamp(binding.StarCount, WorldQualitySettings.MinStarCount, WorldQualitySettings.MaxStarCount);
        int renderScale = Math.Clamp(
            binding.RenderScale,
            WorldQualitySettings.MinRenderScale,
            WorldQualitySettings.MaxRenderScale);
        int fpsLimit = Math.Clamp(binding.FpsLimit, WorldQualitySettings.MinFpsLimit, WorldQualitySettings.MaxFpsLimit);

        (int planetSegments, int planetRings) = PlanetSphere(detail);
        (int atmosphereSegments, int atmosphereRings) = AtmosphereSphere(atmosphere);
        (int ringRings, int ringSegments) = StationRing(detail);

        bool lowSpec = binding.LowSpec;
        return new FlightQualitySettings
        {
            SettingsAvailable = true,
            Preset = binding.Preset,
            PresetTitle = WorldQualityPresets.Get(binding.Preset).Title,
            LowSpec = lowSpec,
            RenderScalePercent = renderScale,
            RenderScale = renderScale / 100.0,
            FpsLimit = fpsLimit,
            Shadows = shadows,
            ShadowSplits = ShadowSplits(shadows),
            ShadowMaxDistance = ShadowMaxDistance(shadows),
            StarCount = starCount,
            StarDensity = binding.StarDensity(lowSpec),
            DustParticles = binding.DustParticleCount(lowSpec),
            ObjectDetail = detail,
            ObjectDistanceScale = binding.ObjectDistanceScale,
            PlanetSegments = planetSegments,
            PlanetRings = planetRings,
            AtmosphereSegments = atmosphereSegments,
            AtmosphereRings = atmosphereRings,
            StationRingRings = ringRings,
            StationRingSegments = ringSegments,
            TextureDetail = texture,
            // LowSpec держит прежние октавы: экономия идёт через сферы/тени/масштаб, а не через вид планет.
            PlanetOctaves = lowSpec ? DefaultPlanetOctaves : PlanetOctaves(texture),
            OceanQuality = lowSpec ? 0 : OceanQuality(texture),
            CraterQuality = lowSpec ? DefaultCraterQuality : CraterQuality(texture),
            LowSpecShaders = lowSpec || (atmosphere == WorldQualitySettings.MinAtmosphereQuality && texture <= 1),
            AtmosphereQuality = atmosphere,
            Particles = particles,
            StationBeacons = StationBeacons(particles),
            ShowShipBlinkLights = particles > 0,
            PowerSaving = binding.PowerSaving,
            BackgroundUpdatePeriod = BackgroundUpdatePeriod(binding.PowerSaving),
        };
    }

    /// <summary>
    /// Строит план из пользовательских настроек (может быть <see langword="null"/> — тогда прежний вид).
    /// </summary>
    /// <param name="quality">Настройки качества мира.</param>
    /// <param name="lowSpec">Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    /// <returns>Параметры рендера полёта.</returns>
    public static FlightQualitySettings From(WorldQualitySettings? quality, bool lowSpec)
        => From(SeamlessQualityBinding.Get(quality, lowSpec));

    /// <summary>
    /// Строит план из канонических значений пресета, не трогая пользовательские настройки
    /// (стартовый пресет из аргументов командной строки).
    /// </summary>
    /// <param name="preset">Пресет (для <see cref="WorldQualityPreset.Auto"/> — авто-выбор под устройство).</param>
    /// <param name="lowSpec">Профиль слабого устройства.</param>
    /// <returns>Параметры рендера полёта.</returns>
    public static FlightQualitySettings FromPreset(WorldQualityPreset preset, bool lowSpec)
    {
        WorldQualityPreset concrete = WorldQualityPresets.ResolvePreset(preset, lowSpec);
        WorldQualitySettings values = WorldQualityPresets.Get(concrete).Values.Clone();
        values.Preset = concrete;
        values.Normalize();
        return From(values, lowSpec);
    }

    /// <summary>Сегменты и кольца сферы планеты полёта для детализации объектов.</summary>
    /// <param name="objectDetail">Детализация объектов (0..3).</param>
    /// <returns>Пара «сегменты, кольца»: 24×12 (0) … 48×24 (3, прежний вид полёта).</returns>
    public static (int Segments, int Rings) PlanetSphere(int objectDetail) => objectDetail switch
    {
        <= 0 => (FlightQualitySettings.MinPlanetSegments, 12),
        1 => (32, 16),
        2 => (40, 20),
        _ => (ReferencePlanetSegments, ReferencePlanetRings),
    };

    /// <summary>Сегменты и кольца сферы атмосферной оболочки для качества атмосферы.</summary>
    /// <param name="atmosphereQuality">Качество атмосферы (0..3).</param>
    /// <returns>Пара «сегменты, кольца»: 24×12 (0), 32×16 (1), 48×24 (2, прежний вид), 56×28 (3).</returns>
    public static (int Segments, int Rings) AtmosphereSphere(int atmosphereQuality) => atmosphereQuality switch
    {
        <= 0 => (FlightQualitySettings.MinAtmosphereSegments, 12),
        1 => (32, 16),
        2 => (ReferenceAtmosphereSegments, ReferenceAtmosphereRings),
        _ => (FlightQualitySettings.MaxAtmosphereSegments, 28),
    };

    /// <summary>Кольца и сегменты тора станции для детализации объектов.</summary>
    /// <param name="objectDetail">Детализация объектов (0..3).</param>
    /// <returns>Пара «кольца, сегменты профиля»: 24×8 (0) … 48×12 (3, прежний вид).</returns>
    public static (int Rings, int Segments) StationRing(int objectDetail) => objectDetail switch
    {
        <= 0 => (24, 8),
        1 => (32, 10),
        2 => (40, 12),
        _ => (ReferenceStationRingRings, ReferenceStationRingSegments),
    };

    /// <summary>Число видимых маяков станции для плотности частиц.</summary>
    /// <param name="particles">Плотность частиц/эффектов (0..3).</param>
    /// <returns>0, 2 или 4 маяка (как в прототипе бесшовной сцены).</returns>
    public static int StationBeacons(int particles) => particles switch
    {
        <= 0 => 0,
        1 => 2,
        _ => 4,
    };

    /// <summary>Число октав FBM планетных шейдеров: текстуры 0 → 2, 1 → 2, 2 → 3 (прежний вид), 3 → 4.</summary>
    /// <param name="textureDetail">Детализация текстур (0..3).</param>
    /// <returns>Октавы в диапазоне 2..4.</returns>
    public static int PlanetOctaves(int textureDetail) => Math.Clamp(textureDetail + 1, 2, 4);

    /// <summary>Качество океанического шейдера: 0 → 0, 1 → 1, 2–3 → 2 (прежний вид).</summary>
    /// <param name="textureDetail">Детализация текстур (0..3).</param>
    /// <returns>Качество 0..2.</returns>
    public static int OceanQuality(int textureDetail) => textureDetail switch
    {
        <= 0 => 0,
        1 => 1,
        _ => 2,
    };

    /// <summary>Качество кратеров каменистой планеты: 0 → 1, 1–2 → 2 (прежний вид), 3 → 3.</summary>
    /// <param name="textureDetail">Детализация текстур (0..3).</param>
    /// <returns>Качество 1..3.</returns>
    public static int CraterQuality(int textureDetail) => textureDetail switch
    {
        <= 0 => 1,
        <= 2 => 2,
        _ => 3,
    };

    /// <summary>Период фоновых обновлений юниформ в кадрах: энергосбережение — через кадр.</summary>
    /// <param name="powerSaving">Включено ли энергосбережение.</param>
    /// <returns>1 (каждый кадр) или 2 (через кадр).</returns>
    public static int BackgroundUpdatePeriod(bool powerSaving)
        => powerSaving
            ? FlightQualitySettings.PowerSavingBackgroundUpdatePeriod
            : FlightQualitySettings.DefaultBackgroundUpdatePeriod;

    /// <summary>Число каскадов теней: 0 → 0 (выключены), 1 → 1, 2 → 2, 3 → 4.</summary>
    /// <param name="shadows">Уровень теней (0..3).</param>
    /// <returns>0, 1, 2 или 4.</returns>
    public static int ShadowSplits(int shadows) => Math.Clamp(shadows, 0, 3) switch
    {
        0 => 0,
        1 => 1,
        2 => 2,
        _ => 4,
    };

    /// <summary>Дальность направленных теней: 0 → 0, 1 → 250, 2 → 600, 3 → 1500 единиц полосы.</summary>
    /// <param name="shadows">Уровень теней (0..3).</param>
    /// <returns>Дальность теней (км в планетарной полосе).</returns>
    public static float ShadowMaxDistance(int shadows) => Math.Clamp(shadows, 0, 3) switch
    {
        0 => 0.0f,
        1 => 250.0f,
        2 => 600.0f,
        _ => 1500.0f,
    };

    /// <summary>
    /// Разбирает пресет из аргумента командной строки (русские и английские имена, числовой tier).
    /// </summary>
    /// <param name="text">Значение аргумента (например, <c>potato</c>, <c>high</c>, <c>4</c>).</param>
    /// <param name="preset">Разобранный пресет; при ошибке — <see cref="WorldQualityPreset.Auto"/>.</param>
    /// <returns>true — значение распознано.</returns>
    public static bool TryParsePreset(string? text, out WorldQualityPreset preset)
    {
        preset = WorldQualityPreset.Auto;
        string key = text?.Trim() ?? string.Empty;
        if (key.Length == 0)
        {
            return false;
        }

        if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric)
            && Enum.IsDefined(typeof(WorldQualityPreset), numeric))
        {
            preset = (WorldQualityPreset)numeric;
            return true;
        }

        string lower = key.ToLowerInvariant();
        switch (lower)
        {
            case "auto":
            case "авто":
                preset = WorldQualityPreset.Auto;
                return true;
            case "potato":
            case "potato_pc":
            case "potatopc":
            case "lowspec":
            case "low":
            case "минимум":
                preset = WorldQualityPreset.PotatoPc;
                return true;
            case "anbernic":
            case "ilya":
            case "ilya_anbernic":
            case "ilyaanbernic":
            case "h700":
                preset = WorldQualityPreset.IlyaAnbernic;
                return true;
            case "easy":
            case "низкое":
                preset = WorldQualityPreset.Easy;
                return true;
            case "gadalka":
            case "medium":
            case "normal":
            case "среднее":
                preset = WorldQualityPreset.Gadalka;
                return true;
            case "high":
            case "highschool":
            case "high_school":
            case "высокое":
                preset = WorldQualityPreset.HighSchool;
                return true;
            case "deck":
            case "steamdeck":
            case "steam_deck":
                preset = WorldQualityPreset.SteamDeck;
                return true;
            case "dpt":
            case "quantum":
            case "dptquantumpc2":
            case "dpt_quantum_pc2":
            case "ultra":
            case "максимум":
                preset = WorldQualityPreset.DptQuantumPc2;
                return true;
            default:
                preset = WorldQualityPreset.Auto;
                return false;
        }
    }

    private static FlightQualitySettings CreateLegacy(bool lowSpec) => new()
    {
        SettingsAvailable = false,
        Preset = lowSpec ? WorldQualityPreset.IlyaAnbernic : WorldQualityPreset.HighSchool,
        PresetTitle = WorldQualityPresets.Get(lowSpec ? WorldQualityPreset.IlyaAnbernic : WorldQualityPreset.HighSchool).Title,
        LowSpec = lowSpec,
        RenderScalePercent = WorldQualitySettings.DefaultRenderScale,
        RenderScale = 1.0,
        FpsLimit = 0,
        Shadows = 0,
        ShadowSplits = 0,
        ShadowMaxDistance = 0.0f,
        StarCount = SeamlessQualityBinding.BaseStarCount,
        StarDensity = SeamlessQualityBinding.BaseStarDensity,
        DustParticles = lowSpec
            ? SeamlessQualityBinding.LowSpecDustCount
            : SeamlessQualityBinding.DefaultDustCount,
        ObjectDetail = WorldQualitySettings.DefaultObjectDetail,
        ObjectDistanceScale = 1.0,
        PlanetSegments = ReferencePlanetSegments,
        PlanetRings = ReferencePlanetRings,
        AtmosphereSegments = ReferenceAtmosphereSegments,
        AtmosphereRings = ReferenceAtmosphereRings,
        StationRingRings = ReferenceStationRingRings,
        StationRingSegments = ReferenceStationRingSegments,
        TextureDetail = WorldQualitySettings.DefaultTextureDetail,
        PlanetOctaves = DefaultPlanetOctaves,
        OceanQuality = lowSpec ? 0 : DefaultOceanQuality,
        CraterQuality = DefaultCraterQuality,
        LowSpecShaders = lowSpec,
        AtmosphereQuality = WorldQualitySettings.DefaultAtmosphereQuality,
        Particles = WorldQualitySettings.DefaultParticles,
        StationBeacons = 4,
        ShowShipBlinkLights = true,
        PowerSaving = false,
        BackgroundUpdatePeriod = FlightQualitySettings.DefaultBackgroundUpdatePeriod,
    };
}