using System;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>Тип грозы/шторма на поверхности планеты (выводится из химии облаков).</summary>
/// <remarks>
/// Значения стабильны и входят в производные сиды расписания ударов: менять порядок/номера нельзя
/// без повышения <see cref="StormSaveState.CurrentSchemaVersion"/>. Снимок мира, digest и golden
/// не затрагиваются — это presentation-данные.
/// </remarks>
public enum StormKind
{
    /// <summary>Грозы нет (ясно, вакуум, тонкая дымка или нет облаков).</summary>
    None = 0,

    /// <summary>Конвективная гроза водных/аммиачных облаков (Земля, газовый гигант).</summary>
    Thunderstorm = 1,

    /// <summary>Метановая гроза (Титан): разряды реже земных.</summary>
    MethaneStorm = 2,

    /// <summary>Кислотная буря (серная/хлорная кислота): редкие разряды, ядовитая среда.</summary>
    AcidStorm = 3,

    /// <summary>Пылевая буря (Марс/пустыни): электростатические разряды очень редки.</summary>
    DustStorm = 4,

    /// <summary>Пепельная/металлосиликатная буря вулканических миров: вулканические молнии.</summary>
    AshStorm = 5,

    /// <summary>Снежная буря/метель (ледяные миры): почти без разрядов.</summary>
    Blizzard = 6,

    /// <summary>Плотная фотохимическая дымка с разрядами (хлорные/сернистые миры).</summary>
    HazeStorm = 7,
}

/// <summary>Тип разряда молнии: облако→земля, облако→облако или полосовая вспышка внутри облака.</summary>
public enum LightningStrikeKind
{
    /// <summary>Разряд внутри облака (светится облако, до поверхности не доходит).</summary>
    CloudToCloud = 0,

    /// <summary>Разряд от облака к земле (главный опасный тип).</summary>
    CloudToGround = 1,

    /// <summary>Полосовая вспышка без видимого канала (засветка всей тучи).</summary>
    Sheet = 2,
}

/// <summary>Точка в метрах сцены поверхности (без Godot: чистое ядро).</summary>
/// <param name="X">Смещение вдоль X, метры.</param>
/// <param name="Y">Высота, метры (0 — уровень площадки).</param>
/// <param name="Z">Смещение вдоль Z, метры.</param>
public readonly record struct StormPoint3(double X, double Y, double Z)
{
    /// <summary>Начало координат (центр посадочной площадки, уровень земли).</summary>
    public static StormPoint3 Zero => new(0.0, 0.0, 0.0);

    /// <summary>Длина вектора от начала координат, метры.</summary>
    public double Length => Math.Sqrt((X * X) + (Y * Y) + (Z * Z));

    /// <summary>Расстояние до другой точки, метры.</summary>
    /// <param name="other">Вторая точка.</param>
    public double DistanceTo(in StormPoint3 other)
    {
        double dx = X - other.X;
        double dy = Y - other.Y;
        double dz = Z - other.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Расстояние по горизонтали (без высоты), метры.</summary>
    /// <param name="other">Вторая точка.</param>
    public double HorizontalDistanceTo(in StormPoint3 other)
    {
        double dx = X - other.X;
        double dz = Z - other.Z;
        return Math.Sqrt((dx * dx) + (dz * dz));
    }

    /// <summary>Линейная интерполяция точек (t клампится в [0, 1]).</summary>
    /// <param name="other">Вторая точка.</param>
    /// <param name="t">Доля второй точки.</param>
    public StormPoint3 Lerp(in StormPoint3 other, double t)
    {
        double k = Math.Clamp(double.IsFinite(t) ? t : 0.0, 0.0, 1.0);
        return new StormPoint3(
            X + ((other.X - X) * k),
            Y + ((other.Y - Y) * k),
            Z + ((other.Z - Z) * k));
    }
}

/// <summary>
/// Детерминированный профиль грозы на поверхности: тип, интенсивность, облачный слой для объёмного
/// рендера, частота и геометрия разрядов, цвета облаков/вспышек и бюджеты шагов луч-марша.
/// </summary>
/// <remarks>
/// <para>
/// Профиль выводится из <see cref="LandingAtmosphereLook"/> (состав атмосферы → облака → погода) и
/// сида, поэтому на одном и том же мире он одинаков на снижении, касании, поверхности и взлёте.
/// В вакууме без атмосферы и в ясную погоду профиль равен <see cref="None"/>: разрядов нет.
/// </para>
/// <para>
/// Все высоты — метры сцены поверхности (художественная шкала участка), а не физические километры;
/// исходные километры остаются в <see cref="LandingAtmosphereLook.CloudBaseKm"/>/<see cref="LandingAtmosphereLook.CloudTopKm"/>.
/// </para>
/// </remarks>
public readonly record struct StormProfile
{
    /// <summary>Максимальное число шагов луч-марша для качественного тира (High).</summary>
    public const int MaxRaymarchSteps = 32;

    /// <summary>Минимальное число шагов луч-марша на LowSpec (слои/спрайты).</summary>
    public const int MinLowSpecSteps = 4;

    /// <summary>Максимальное число шагов луч-марша на LowSpec.</summary>
    public const int MaxLowSpecSteps = 8;

    /// <summary>Порог активности молний, ниже которого разрядов нет (0.12).</summary>
    public const float LightningThreshold = 0.12f;

    /// <summary>Минимальное покрытие неба облаками для грозы (0.12): в ясную погоду разрядов нет.</summary>
    public const float MinCloudCoverage = 0.12f;

    /// <summary>
    /// Пустой профиль (нет грозы): <see cref="Kind"/> = <see cref="StormKind.None"/>, но поля слоя
    /// заполнены нейтральными значениями, чтобы JSON/клампы были валидны без особых веток.
    /// </summary>
    public static StormProfile None => new()
    {
        Kind = StormKind.None,
        DensityMultiplier = StormModel.ReferenceDensityMultiplier,
        CloudBaseMeters = 340.0f,
        CloudLayerMeters = 180.0f,
        ExtentMeters = 900.0f,
        DangerRadiusMeters = 60.0f,
        CloudColor = new RgbColor(0.62f, 0.66f, 0.74f),
        ShadowColor = new RgbColor(0.20f, 0.23f, 0.30f),
        FlashColor = StormModel.ReferenceBoltColor,
    };

    /// <summary>Тип грозы/шторма.</summary>
    public StormKind Kind { get; init; }

    /// <summary>Интенсивность бури [0, 1] (из <see cref="AtmosphereWeather.StormIntensity01"/> и облаков).</summary>
    public float Intensity01 { get; init; }

    /// <summary>Активность молний [0, 1] с поправкой на химию облаков.</summary>
    public float Lightning01 { get; init; }

    /// <summary>Покрытие неба штормовым слоем [0, 1].</summary>
    public float Coverage01 { get; init; }

    /// <summary>Плотность штормового слоя [0, 1].</summary>
    public float Density01 { get; init; }

    /// <summary>Множитель плотности для луч-марша (референс: 6.5).</summary>
    public float DensityMultiplier { get; init; }

    /// <summary>Нижняя граница объёмного слоя, метры сцены.</summary>
    public float CloudBaseMeters { get; init; }

    /// <summary>Толщина объёмного слоя, метры сцены.</summary>
    public float CloudLayerMeters { get; init; }

    /// <summary>Радиус (полуразмер по X/Z) штормового слоя, метры сцены.</summary>
    public float ExtentMeters { get; init; }

    /// <summary>Цвет облаков штормового слоя.</summary>
    public RgbColor CloudColor { get; init; }

    /// <summary>Цвет затенённой части облака (рассеяние в тени).</summary>
    public RgbColor ShadowColor { get; init; }

    /// <summary>Цвет разряда/вспышки (референс: 0.30, 0.60, 1.00).</summary>
    public RgbColor FlashColor { get; init; }

    /// <summary>Средняя частота ударов, штук в минуту (0 — разрядов нет).</summary>
    public float StrikeRatePerMinute { get; init; }

    /// <summary>Доля ударов «облако → земля» среди всех разрядов [0, 1].</summary>
    public float GroundStrikeChance01 { get; init; }

    /// <summary>Радиус, внутри которого удар считается «рядом» (опасность/предупреждение), метры.</summary>
    public float DangerRadiusMeters { get; init; }

    /// <summary>Скорость ветра сцены по X, м/с (смещение шума и наклон осадков).</summary>
    public float WindX { get; init; }

    /// <summary>Скорость ветра сцены по Z, м/с.</summary>
    public float WindZ { get; init; }

    /// <summary>Верхняя граница объёмного слоя, метры сцены.</summary>
    public float CloudTopMeters => CloudBaseMeters + CloudLayerMeters;

    /// <summary>Есть ли активная гроза (облака есть, тип не <see cref="StormKind.None"/>).</summary>
    public bool IsActive
        => Kind != StormKind.None && Coverage01 >= MinCloudCoverage && Density01 > 0.05f;

    /// <summary>Есть ли разряды (активная гроза + молнии выше порога + ненулевая частота).</summary>
    public bool HasLightning
        => IsActive && Lightning01 >= LightningThreshold && StrikeRatePerMinute > 0.0f;

    /// <summary>Средний интервал между ударами, секунды (0 — разрядов нет).</summary>
    public double MeanStrikeIntervalSeconds
        => HasLightning ? 60.0 / Math.Max(StrikeRatePerMinute, 0.01f) : 0.0;

    /// <summary>Число шагов луч-марша под качественный тир (LowSpec — 4…8, High — 12…32).</summary>
    /// <param name="lowSpec">Щадящий режим (слабые устройства, H700).</param>
    public int SuggestedRaymarchSteps(bool lowSpec)
        => lowSpec
            ? Math.Clamp((int)Math.Round(MinLowSpecSteps + (4.0 * Intensity01)), MinLowSpecSteps, MaxLowSpecSteps)
            : Math.Clamp((int)Math.Round(12.0 + (20.0 * Intensity01)), 12, MaxRaymarchSteps);

    /// <summary>Число шагов теневого прохода (0 — без него, только вертикальная аппроксимация).</summary>
    /// <param name="lowSpec">Щадящий режим.</param>
    public int SuggestedLightSteps(bool lowSpec) => lowSpec ? 0 : (Intensity01 >= 0.5f ? 6 : 4);

    /// <summary>Число октав шума (LowSpec — 2, High — 3…4).</summary>
    /// <param name="lowSpec">Щадящий режим.</param>
    public int SuggestedOctaves(bool lowSpec) => lowSpec ? 2 : (Intensity01 >= 0.6f ? 4 : 3);

    /// <summary>Мягко ограничивает поля профиля согласованными диапазонами (внешние данные/JSON).</summary>
    public StormProfile Clamped()
    {
        if (!IsKindDefined(Kind))
        {
            return None;
        }

        float intensity = Clamp01(Intensity01);
        float lightning = Clamp01(Lightning01);
        float coverage = Clamp01(Coverage01);
        float density = Clamp01(Density01);
        if (coverage < MinCloudCoverage || density <= 0.05f)
        {
            return None;
        }

        float baseMeters = ClampRange(CloudBaseMeters, 340.0f, 950.0f);
        float layerMeters = ClampRange(CloudLayerMeters, 160.0f, 620.0f);
        float extent = ClampRange(ExtentMeters, 600.0f, 1600.0f);
        float rate = lightning < LightningThreshold
            ? 0.0f
            : ClampRange(StrikeRatePerMinute, 0.0f, 6.0f);
        return this with
        {
            Intensity01 = intensity,
            Lightning01 = lightning,
            Coverage01 = coverage,
            Density01 = density,
            DensityMultiplier = ClampRange(DensityMultiplier, 1.0f, 12.0f),
            CloudBaseMeters = baseMeters,
            CloudLayerMeters = layerMeters,
            ExtentMeters = extent,
            CloudColor = ClampColor(CloudColor),
            ShadowColor = ClampColor(ShadowColor),
            FlashColor = ClampColor(FlashColor),
            StrikeRatePerMinute = rate,
            GroundStrikeChance01 = Clamp01(GroundStrikeChance01),
            DangerRadiusMeters = ClampRange(DangerRadiusMeters, 10.0f, 400.0f),
            WindX = ClampRange(WindX, -160.0f, 160.0f),
            WindZ = ClampRange(WindZ, -160.0f, 160.0f),
        };
    }

    private static bool IsKindDefined(StormKind kind) => kind is >= StormKind.None and <= StormKind.HazeStorm;

    private static RgbColor ClampColor(RgbColor color)
        => new(Clamp01(color.R), Clamp01(color.G), Clamp01(color.B));

    private static float Clamp01(float value) => float.IsFinite(value) ? Math.Clamp(value, 0.0f, 1.0f) : 0.0f;

    private static float ClampRange(float value, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : min;
}

/// <summary>
/// Детерминированный вывод штормового профиля из атмосферного паспорта: химия облаков задаёт тип грозы,
/// частоту и цвет разрядов, состав/погода — интенсивность, ветер и опасность.
/// </summary>
/// <remarks>
/// Чистая функция без состояния, часов и Godot: результат зависит только от
/// <see cref="LandingAtmosphereLook"/> и сида (направление ветра). В вакууме, без облаков или при
/// покрытии неба ниже <see cref="StormProfile.MinCloudCoverage"/> возвращается <see cref="StormProfile.None"/>.
/// </remarks>
public static class StormModel
{
    /// <summary>Плотность штормового слоя из референса (densityMultiplier = 6.5).</summary>
    public const float ReferenceDensityMultiplier = 6.5f;

    /// <summary>Минимальная интенсивность бури для появления грозы (0.22).</summary>
    public const float MinStormIntensity = 0.22f;

    /// <summary>Цвет разряда из референса (0.30, 0.60, 1.00) — водные/аммиачные миры.</summary>
    public static RgbColor ReferenceBoltColor => new(0.30f, 0.60f, 1.00f);

    private static readonly RgbColor SlateCloud = new(0.30f, 0.33f, 0.40f);

    /// <summary>Правила одного типа грозы: множитель молний, потолок частоты, доля ударов в землю, цвет.</summary>
    private readonly record struct KindRules(
        StormKind Kind,
        double LightningScale,
        double MaxStrikesPerMinute,
        double GroundChance01,
        RgbColor BoltColor);

    /// <summary>Выводит штормовой профиль из атмосферного паспорта и сида.</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты (состав/облака/погода).</param>
    /// <param name="seed">Сид представления планеты (направление ветра и рисунок облаков).</param>
    public static StormProfile Derive(in LandingAtmosphereLook atmosphere, ulong seed)
    {
        if (!atmosphere.HasAtmosphere || atmosphere.CloudKind == AtmosphereCloudType.None)
        {
            return StormProfile.None;
        }

        double coverage = Clamp01(atmosphere.CloudCoverage01);
        if (coverage < StormProfile.MinCloudCoverage)
        {
            return StormProfile.None;
        }

        KindRules rules = RulesFor(atmosphere.CloudKind);
        if (rules.Kind == StormKind.None)
        {
            return StormProfile.None;
        }

        double density = Clamp01(atmosphere.CloudDensity01);
        double product = coverage * density;
        double storm = Clamp01(Math.Max(atmosphere.Storm01, product));
        if (storm < MinStormIntensity)
        {
            return StormProfile.None;
        }

        double dustRisk = Clamp01(atmosphere.DustStormRisk01);
        double lightning = Clamp01(atmosphere.Lightning01) * rules.LightningScale;
        if (rules.Kind is StormKind.DustStorm or StormKind.AshStorm or StormKind.Blizzard)
        {
            // Электростатика пыли/пепла: слабые разряды даже там, где конвективной грозы нет.
            // Пылевая буря даёт очень редкие удары (порядка одного в несколько минут).
            lightning = Clamp01(lightning + (0.16 * dustRisk * (rules.Kind == StormKind.DustStorm ? 1.0 : 0.4)));
        }

        double rate = lightning < StormProfile.LightningThreshold
            ? 0.0
            : Math.Min(rules.MaxStrikesPerMinute, 0.18 + (5.0 * Math.Pow(lightning, 1.2)));
        rate *= 0.55 + (0.45 * storm);

        float stormLayer = (float)Math.Clamp(
            180.0 + (420.0 * density * (0.5 + (0.5 * storm))),
            160.0,
            620.0);
        RgbColor cloudColor = atmosphere.CloudColor.Lerp(SlateCloud, (float)(0.25 + (0.45 * storm)));
        double windAngle = WindAngle(seed);
        double windSpeed = Math.Clamp(atmosphere.WindSpeedMps, 0.4f, 120.0f) * (0.6 + (0.4 * storm));

        var profile = new StormProfile
        {
            Kind = rules.Kind,
            Intensity01 = (float)storm,
            Lightning01 = (float)lightning,
            Coverage01 = (float)Math.Clamp(0.38 + (0.62 * Math.Max(product, storm)), 0.0, 1.0),
            Density01 = (float)Math.Clamp(0.35 + (0.65 * Math.Max(density, storm)), 0.0, 1.0),
            DensityMultiplier = ReferenceDensityMultiplier,
            CloudBaseMeters = atmosphere.CloudVisualBaseMeters,
            CloudLayerMeters = stormLayer,
            ExtentMeters = (float)Math.Clamp(900.0 + (500.0 * storm), 600.0, 1600.0),
            CloudColor = cloudColor,
            ShadowColor = cloudColor.Darkened(0.45f),
            FlashColor = rules.BoltColor,
            StrikeRatePerMinute = (float)rate,
            GroundStrikeChance01 = (float)rules.GroundChance01,
            DangerRadiusMeters = (float)Math.Clamp(45.0 + (135.0 * lightning), 10.0, 400.0),
            WindX = (float)(Math.Cos(windAngle) * windSpeed),
            WindZ = (float)(Math.Sin(windAngle) * windSpeed),
        };
        return profile.Clamped();
    }

    /// <summary>Тип грозы по химии основного облачного слоя (None — грозы нет).</summary>
    /// <param name="cloud">Тип облачного слоя.</param>
    public static StormKind KindFor(AtmosphereCloudType cloud) => RulesFor(cloud).Kind;

    /// <summary>Цвет разряда по химии облачного слоя (референс — голубой, кислотный — жёлто-зелёный).</summary>
    /// <param name="cloud">Тип облачного слоя.</param>
    public static RgbColor BoltColorFor(AtmosphereCloudType cloud) => RulesFor(cloud).BoltColor;

    private static KindRules RulesFor(AtmosphereCloudType cloud) => cloud switch
    {
        // Вода и аммиак — классическая конвективная гроза (Земля, газовые гиганты).
        AtmosphereCloudType.Water => new KindRules(StormKind.Thunderstorm, 1.00, 5.0, 0.62, ReferenceBoltColor),
        AtmosphereCloudType.Ammonia => new KindRules(StormKind.Thunderstorm, 0.85, 4.5, 0.55, new RgbColor(0.42f, 0.66f, 1.00f)),
        // Метан Титана: разряды реже и холоднее по цвету.
        AtmosphereCloudType.Methane => new KindRules(StormKind.MethaneStorm, 0.65, 3.0, 0.50, new RgbColor(0.36f, 0.70f, 1.00f)),
        // Серная кислота Венеры: пелена жёлто-белая, разряды жёлто-зелёные и редкие.
        AtmosphereCloudType.SulfuricAcid => new KindRules(StormKind.AcidStorm, 0.45, 1.1, 0.40, new RgbColor(0.52f, 0.82f, 0.44f)),
        // Вулканический пепел: вулканические молнии тёплого оттенка.
        AtmosphereCloudType.VolcanicAsh => new KindRules(StormKind.AshStorm, 0.50, 1.2, 0.45, new RgbColor(0.92f, 0.70f, 0.44f)),
        AtmosphereCloudType.MetalSilicate => new KindRules(StormKind.AshStorm, 0.40, 0.9, 0.35, new RgbColor(0.70f, 0.55f, 0.95f)),
        // Пыль Марса: электростатические разряды очень редки.
        AtmosphereCloudType.Dust => new KindRules(StormKind.DustStorm, 0.25, 0.30, 0.25, new RgbColor(0.62f, 0.74f, 1.00f)),
        // Ледяные перистые: метель почти без разрядов.
        AtmosphereCloudType.IceCirrus => new KindRules(StormKind.Blizzard, 0.20, 0.25, 0.30, new RgbColor(0.62f, 0.86f, 1.00f)),
        // Фотохимическая дымка (хлор/сера): редкие разряды в пелене.
        AtmosphereCloudType.PhotochemicalHaze => new KindRules(StormKind.HazeStorm, 0.35, 0.60, 0.35, new RgbColor(0.60f, 0.78f, 1.00f)),
        _ => new KindRules(StormKind.None, 0.0, 0.0, 0.0, ReferenceBoltColor),
    };

    private static double WindAngle(ulong seed)
    {
        ulong mixed = SeedHelper.Combine(seed, "storm-surface-wind");
        double unit = (mixed >> 11) * (1.0 / 9007199254740992.0);
        return unit * Math.PI * 2.0;
    }

    private static double Clamp01(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}