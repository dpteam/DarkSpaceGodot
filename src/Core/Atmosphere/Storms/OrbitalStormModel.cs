using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>Тип грозы/шторма на сфере планеты, выведенный из химии облачного слоя.</summary>
public enum OrbitalStormKind
{
    /// <summary>Гроз нет (вакуум, безоблачный мир, тонкая дымка).</summary>
    None = 0,

    /// <summary>Водная конвективная гроза (землеподобные миры): самые частые молнии.</summary>
    Electric = 1,

    /// <summary>Сернокислотная гроза (Венера): плотный непрозрачный слой, разряды в кислотной взвеси.</summary>
    Acid = 2,

    /// <summary>Метановая гроза (Титан): редкие разряды в метановой дымке.</summary>
    Methane = 3,

    /// <summary>Аммиачная гроза газовых гигантов: полосы и долгоживущие циклоны.</summary>
    Ammonia = 4,

    /// <summary>Пылевая буря: видимая с орбиты пелена, молний практически нет.</summary>
    Dust = 5,

    /// <summary>Пепловая/вулканическая буря: тёмные клубы, редкие вулканические разряды.</summary>
    Ash = 6,

    /// <summary>Фотохимическая дымка (Титан/хлорные миры): ровный слой без конвекции.</summary>
    Haze = 7,
}

/// <summary>Один центр бури/циклона на сфере планеты (пятно с вращением).</summary>
/// <param name="LatitudeDeg">Широта центра, градусы (−90…90).</param>
/// <param name="LongitudeDeg">Долгота центра, градусы (−180…180).</param>
/// <param name="RadiusDeg">Радиус пятна в градусах дуги (4…40).</param>
/// <param name="Strength01">Сила закрутки/контраст пятна (0…1).</param>
/// <param name="SpinSign">Направление вращения: −1 или +1 (в Северном и Южном полушариях противоположны).</param>
public readonly record struct OrbitalStormCell(
    double LatitudeDeg,
    double LongitudeDeg,
    double RadiusDeg,
    double Strength01,
    double SpinSign);

/// <summary>
/// Детерминированный «паспорт» грозы/шторма облачного слоя планеты для вида с орбиты.
/// </summary>
/// <remarks>
/// <para>
/// Чистые данные без движка, времени и состояния: строятся из сида и уже готовых выводов состава
/// атмосферы (<see cref="AtmosphereCloudProfile"/> — химия/цвет/плотность/покрытие облаков,
/// <see cref="AtmosphereWeather"/> — молнии/буря/пыль). Тот же состав, что видит поверхность,
/// даёт и орбитальный вид; <c>SimulationSnapshot</c>, digest и golden не участвуют.
/// </para>
/// <para>
/// Разделение ответственности: профиль отвечает на вопрос «есть ли гроза и насколько она сильна»,
/// расписание вспышек — <see cref="OrbitalStormModel.SampleLightning"/>, бюджет рендера —
/// <see cref="OrbitalStormQuality"/>.
/// </para>
/// </remarks>
public sealed record OrbitalStormProfile
{
    /// <summary>Максимум вспышек в минуту (потолок формулы частоты, чтобы грозы оставались редкими).</summary>
    public const double MaxFlashesPerMinute = 60.0;

    /// <summary>Минимальная активность молний, ниже которой разрядов нет (ясная погода).</summary>
    public const double MinLightning01 = 0.06;

    /// <summary>Минимальное покрытие облаками для облачного слоя (тоньше — слой не рисуется).</summary>
    public const double MinCloudCoverage01 = 0.05;

    /// <summary>Минимальная непрозрачность облачного слоя (тоньше — слой не рисуется).</summary>
    public const double MinCloudOpacity01 = 0.04;

    /// <summary>Минимальное покрытие облаками для конвективной грозы.</summary>
    public const double MinLightningCoverage01 = 0.18;

    /// <summary>Минимальная непрозрачность облачного слоя для конвективной грозы.</summary>
    public const double MinLightningOpacity01 = 0.12;

    /// <summary>Пустой профиль: облаков и гроз нет.</summary>
    public static OrbitalStormProfile None { get; } = new();

    /// <summary>Детерминированный сид профиля (производный от сида планеты).</summary>
    public ulong Seed { get; init; }

    /// <summary>Тип грозы/шторма.</summary>
    public OrbitalStormKind Kind { get; init; }

    /// <summary>Химия основного облачного слоя.</summary>
    public AtmosphereCloudType CloudKind { get; init; }

    /// <summary>Цвет облаков (display-referred RGB).</summary>
    public AtmosphereColor CloudColor { get; init; } = AtmosphereColor.White;

    /// <summary>Цвет основания/тени облаков (нижняя часть слоя, плотные ядра).</summary>
    public AtmosphereColor CloudBaseColor { get; init; } = AtmosphereColor.Black;

    /// <summary>Цвет терминатора/закатной подсветки облаков.</summary>
    public AtmosphereColor SunsetColor { get; init; } = new(1.0, 0.62, 0.34);

    /// <summary>Цвет разряда (голубой по референсу).</summary>
    public AtmosphereColor BoltColor { get; init; } = new(0.62, 0.82, 1.0);

    /// <summary>Плотность облачного слоя (0…1).</summary>
    public double CloudDensity01 { get; init; }

    /// <summary>Покрытие сферы облаками (0…1).</summary>
    public double CloudCoverage01 { get; init; }

    /// <summary>Непрозрачность слоя: плотность × покрытие (0…1).</summary>
    public double CloudOpacity01 { get; init; }

    /// <summary>Интенсивность бурь (0…1).</summary>
    public double Storm01 { get; init; }

    /// <summary>Активность молний (0…1) из <see cref="AtmosphereWeather"/>.</summary>
    public double Lightning01 { get; init; }

    /// <summary>Риск пылевых/пепельных бурь (0…1).</summary>
    public double Dust01 { get; init; }

    /// <summary>Средняя частота вспышек, штук в минуту (0 — разрядов нет).</summary>
    public double FlashesPerMinute { get; init; }

    /// <summary>Естественное число одновременных разрядов (1…3), до обрезки качеством.</summary>
    public int NaturalBoltCount { get; init; }

    /// <summary>Ячейки бурь/циклонов (пятна с вращением), в порядке силы.</summary>
    public IReadOnlyList<OrbitalStormCell> Cells { get; init; } = Array.Empty<OrbitalStormCell>();

    /// <summary>Стиль облачного рисунка для шейдера: 0 водный, 1 кислотный, 2 метановый, 3 полосы газового гиганта, 4 пыль, 5 пепел.</summary>
    public int CloudStyle { get; init; }

    /// <summary>Есть ли облачный слой, который стоит рисовать.</summary>
    public bool HasClouds
        => CloudKind != AtmosphereCloudType.None
            && CloudCoverage01 >= MinCloudCoverage01
            && CloudOpacity01 >= MinCloudOpacity01;

    /// <summary>Есть ли электрическая активность (молнии): только конвективные облака; пыль, пепел и дымка без разрядов.</summary>
    public bool HasLightning => Kind is OrbitalStormKind.Electric or OrbitalStormKind.Acid
        or OrbitalStormKind.Methane or OrbitalStormKind.Ammonia;

    /// <summary>Нужно ли вообще рисовать грозовой слой (облака или буря).</summary>
    public bool IsActive => HasClouds && (FlashesPerMinute > 0.0 || Storm01 >= 0.25 || Dust01 >= 0.35);

    /// <summary>Признак опасной погоды для сканера/HUD (0…1): буря, молнии, пыль.</summary>
    public double Risk01
    {
        get
        {
            double risk = Math.Max(Storm01, Math.Max(Lightning01, Dust01));
            if (!HasClouds)
            {
                return 0.0;
            }

            return Clamp01(risk);
        }
    }

    /// <summary>Строка «гроза» для сканера/HUD: сила и частота разрядов.</summary>
    public string StormCode => Kind switch
    {
        OrbitalStormKind.Electric => "water-thunderstorm",
        OrbitalStormKind.Acid => "acid-thunderstorm",
        OrbitalStormKind.Methane => "methane-thunderstorm",
        OrbitalStormKind.Ammonia => "ammonia-thunderstorm",
        OrbitalStormKind.Dust => "dust-storm",
        OrbitalStormKind.Ash => "ash-storm",
        OrbitalStormKind.Haze => "photochemical-haze",
        _ => "clear",
    };

    private static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}

/// <summary>Один разряд в кадре: положение на сфере и текущая яркость.</summary>
/// <param name="LatitudeDeg">Широта разряда, градусы (−90…90).</param>
/// <param name="LongitudeDeg">Долгота разряда, градусы (−180…180).</param>
/// <param name="Intensity01">Текущая яркость вспышки (0…1): быстрый фронт и затухание.</param>
/// <param name="Seed01">Форма ломаной линии-разряда (0…1), детерминирована сидом.</param>
public readonly record struct OrbitalLightningBolt(
    double LatitudeDeg,
    double LongitudeDeg,
    double Intensity01,
    double Seed01);

/// <summary>Состояние молний планеты в конкретный момент времени (до 3 разрядов + засветка облаков).</summary>
public readonly record struct OrbitalLightningFrame(
    int BoltCount,
    OrbitalLightningBolt Bolt0,
    OrbitalLightningBolt Bolt1,
    OrbitalLightningBolt Bolt2,
    double Sheet01)
{
    /// <summary>Пустой кадр: разрядов нет, свечения нет.</summary>
    public static OrbitalLightningFrame None => default;

    /// <summary>Есть ли хотя бы один разряд.</summary>
    public bool HasBolt => BoltCount > 0;

    /// <summary>Возвращает разряд по индексу (0…2); вне диапазона — пустой разряд.</summary>
    /// <param name="index">Индекс разряда.</param>
    /// <returns>Разряд или значение по умолчанию.</returns>
    public OrbitalLightningBolt BoltAt(int index) => index switch
    {
        0 => Bolt0,
        1 => Bolt1,
        2 => Bolt2,
        _ => default,
    };

    /// <summary>Самая яркая вспышка кадра (0 — разрядов нет).</summary>
    public double PeakIntensity01
    {
        get
        {
            double peak = 0.0;
            for (int i = 0; i < BoltCount && i < 3; i++)
            {
                peak = Math.Max(peak, BoltAt(i).Intensity01);
            }

            return peak;
        }
    }
}

/// <summary>
/// Детерминированные грозы орбитального вида: профиль из состава атмосферы и расписание вспышек от
/// сида и времени. Никакого состояния, никаких генераторов случайных чисел — только хэши.
/// </summary>
/// <remarks>
/// <para>
/// Модель сознательно дешёвая (presentation-only): полноценного луч-марша по AABB облака на сфере нет.
/// Рисует шейдер по аналитическому полю шума, а «когда и где бьёт молния» решает этот модуль:
/// время нарезано на секундные слоты, в слоте детерминированный хэш решает, есть ли разряд, где он
/// внутри слота, в какой ячейке бури и какой у него профиль затухания. Так вспышки воспроизводимы
/// по сиду и не зависят от частоты кадров.
/// </para>
/// <para>
/// Частота: <c>1.5 + 58 · lightning^1.5</c> вспышек в минуту, с потолком
/// <see cref="OrbitalStormProfile.MaxFlashesPerMinute"/>. Ясная погода, вакуум и тонкая дымка дают ноль.
/// Качество (<see cref="OrbitalStormQuality"/>) дополнительно обрезает частоту и число разрядов,
/// поэтому LowSpec видит редкие одиночные вспышки, а High/DPT — серии из 2–3 разрядов.
/// </para>
/// </remarks>
public static class OrbitalStormModel
{
    /// <summary>Длительность слота расписания вспышек, секунды.</summary>
    public const double SlotSeconds = 1.0;

    /// <summary>Длительность полного импульса разряда (фронт + затухание), секунды.</summary>
    public const double FlashDurationSeconds = 0.42;

    /// <summary>Длительность фронта вспышки, секунды.</summary>
    public const double FlashAttackSeconds = 0.035;

    /// <summary>Постоянная затухания вспышки, секунды.</summary>
    public const double FlashDecaySeconds = 0.11;

    /// <summary>Максимум одновременных разрядов в кадре.</summary>
    public const int MaxBoltsPerFrame = 3;

    /// <summary>Максимум ячеек бурь на сфере.</summary>
    public const int MaxCells = 5;

    /// <summary>Частота мигания внутреннего свечения облака (Гц).</summary>
    public const double SheetFlickerHz = 3.0;

    /// <summary>Соль производного сида профиля (аддитивный слой, не пересекается с другими сидами).</summary>
    private const string SeedSalt = "orbital-storm-v1";

    private const ulong Golden = 0x9E3779B97F4A7C15UL;
    private const double InvPow53 = 1.0 / 9007199254740992.0;

    /// <summary>
    /// Строит профиль грозы из сида планеты и готовых выводов состава атмосферы.
    /// </summary>
    /// <param name="seed">Сид планеты (детерминизм рисунка и расписания).</param>
    /// <param name="clouds">Облачный профиль из состава атмосферы.</param>
    /// <param name="weather">Погода из состава атмосферы (молнии, буря, пыль).</param>
    /// <returns>Детерминированный профиль; <see cref="OrbitalStormProfile.None"/> без облаков.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="clouds"/> или <paramref name="weather"/> равны <see langword="null"/>.</exception>
    public static OrbitalStormProfile Derive(
        ulong seed,
        AtmosphereCloudProfile clouds,
        AtmosphereWeather weather)
    {
        ArgumentNullException.ThrowIfNull(clouds);
        ArgumentNullException.ThrowIfNull(weather);
        if (!clouds.HasClouds)
        {
            return OrbitalStormProfile.None;
        }

        AtmosphereCloudLayer primary = clouds.Primary!;
        OrbitalStormKind kind = KindFor(primary.Kind);
        double coverage = Clamp01(primary.Coverage01);
        double density = Clamp01(primary.Density01);
        double opacity = Clamp01(primary.Opacity01);
        double storm = Clamp01(weather.StormIntensity01);
        double dust = Clamp01(weather.DustStormRisk01);
        double lightning = Clamp01(weather.LightningActivity01);

        bool convective = kind is OrbitalStormKind.Electric or OrbitalStormKind.Acid
            or OrbitalStormKind.Methane or OrbitalStormKind.Ammonia;
        if (!convective
            || coverage < OrbitalStormProfile.MinLightningCoverage01
            || opacity < OrbitalStormProfile.MinLightningOpacity01)
        {
            lightning = 0.0;
        }

        if (lightning < OrbitalStormProfile.MinLightning01)
        {
            lightning = 0.0;
        }

        ulong profileSeed = SeedHelperDerive(seed);
        int cellCount = CellCount(kind, storm, dust, profileSeed);
        OrbitalStormCell[] cells = BuildCells(profileSeed, kind, cellCount, storm, dust);
        double flashesPerMinute = lightning <= 0.0
            ? 0.0
            : Math.Min(
                OrbitalStormProfile.MaxFlashesPerMinute,
                1.5 + (58.0 * Math.Pow(lightning, 1.5)));
        int naturalBolts = lightning <= 0.0
            ? 0
            : Math.Clamp(1 + (int)Math.Round(2.0 * lightning), 1, MaxBoltsPerFrame);

        return new OrbitalStormProfile
        {
            Seed = profileSeed,
            Kind = kind,
            CloudKind = primary.Kind,
            CloudColor = primary.Color,
            CloudBaseColor = primary.Color.Scale(0.72),
            SunsetColor = new AtmosphereColor(
                1.0,
                Math.Clamp(0.42 + (0.25 * primary.Color.G), 0.0, 1.0),
                Math.Clamp(0.20 + (0.25 * primary.Color.B), 0.0, 1.0)),
            BoltColor = BoltColorFor(kind),
            CloudDensity01 = density,
            CloudCoverage01 = coverage,
            CloudOpacity01 = opacity,
            Storm01 = storm,
            Lightning01 = lightning,
            Dust01 = dust,
            FlashesPerMinute = flashesPerMinute,
            NaturalBoltCount = naturalBolts,
            Cells = cells,
            CloudStyle = CloudStyleFor(primary.Kind),
        };
    }

    /// <summary>Строит профиль грозы из полного вывода состава атмосферы.</summary>
    /// <param name="seed">Сид планеты.</param>
    /// <param name="environment">Полный анализ состава атмосферы (облака и погода берутся оттуда).</param>
    /// <returns>Детерминированный профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="environment"/> равен <see langword="null"/>.</exception>
    public static OrbitalStormProfile Derive(ulong seed, AtmosphereEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return Derive(seed, environment.Clouds, environment.Weather);
    }

    /// <summary>Тип грозы по химии облачного слоя.</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns>Тип грозы (None — конвекции нет).</returns>
    public static OrbitalStormKind KindFor(AtmosphereCloudType kind) => kind switch
    {
        AtmosphereCloudType.Water => OrbitalStormKind.Electric,
        AtmosphereCloudType.SulfuricAcid => OrbitalStormKind.Acid,
        AtmosphereCloudType.Methane => OrbitalStormKind.Methane,
        AtmosphereCloudType.Ammonia => OrbitalStormKind.Ammonia,
        AtmosphereCloudType.Dust => OrbitalStormKind.Dust,
        AtmosphereCloudType.VolcanicAsh => OrbitalStormKind.Ash,
        AtmosphereCloudType.PhotochemicalHaze => OrbitalStormKind.Haze,
        AtmosphereCloudType.MetalSilicate => OrbitalStormKind.Ash,
        AtmosphereCloudType.IceCirrus => OrbitalStormKind.Haze,
        _ => OrbitalStormKind.None,
    };

    /// <summary>Стиль облачного рисунка для шейдера по химии слоя.</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns>0 водный, 1 кислотный, 2 метановый, 3 полосы газового гиганта, 4 пыль, 5 пепел.</returns>
    public static int CloudStyleFor(AtmosphereCloudType kind) => kind switch
    {
        AtmosphereCloudType.Water => 0,
        AtmosphereCloudType.SulfuricAcid => 1,
        AtmosphereCloudType.Methane => 2,
        AtmosphereCloudType.Ammonia => 3,
        AtmosphereCloudType.Dust => 4,
        AtmosphereCloudType.VolcanicAsh => 5,
        AtmosphereCloudType.MetalSilicate => 5,
        AtmosphereCloudType.PhotochemicalHaze => 2,
        AtmosphereCloudType.IceCirrus => 2,
        _ => 0,
    };

    /// <summary>Цвет разряда по типу грозы (голубой у водных, фиолетово-белый у кислотных, жёлтый у пепла).</summary>
    /// <param name="kind">Тип грозы.</param>
    /// <returns>Цвет в display-referred RGB.</returns>
    public static AtmosphereColor BoltColorFor(OrbitalStormKind kind) => kind switch
    {
        OrbitalStormKind.Acid => new AtmosphereColor(0.80, 0.86, 1.0),
        OrbitalStormKind.Methane => new AtmosphereColor(0.66, 0.86, 1.0),
        OrbitalStormKind.Ammonia => new AtmosphereColor(0.72, 0.84, 1.0),
        OrbitalStormKind.Ash => new AtmosphereColor(1.0, 0.82, 0.52),
        _ => new AtmosphereColor(0.62, 0.82, 1.0),
    };

    /// <summary>
    /// Насколько вспышка заметнее на ночной стороне: днём яркие облака «съедают» разряд,
    /// ночью он читается ярким холодным пятном. Возвращает множитель яркости (0.24…1).
    /// </summary>
    /// <param name="daylight01">Освещённость точки (0 — ночь, 1 — полдень).</param>
    /// <returns>Множитель яркости разряда.</returns>
    public static double NightContrast(double daylight01)
    {
        double day = Clamp01(daylight01);
        return 0.24 + (0.76 * Math.Pow(1.0 - day, 1.6));
    }

    /// <summary>
    /// Возвращает состояние молний планеты на момент времени (до 3 разрядов + свечение облака).
    /// </summary>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="simTime">Время мира, секунды (≥ 0; отрицательные значения считаются нулём).</param>
    /// <param name="quality">Бюджет качества (обрезает частоту и число разрядов).</param>
    /// <returns>Детерминированный кадр молний; пустой, если гроз нет или бюджет отключён.</returns>
    public static OrbitalLightningFrame SampleLightning(
        OrbitalStormProfile profile,
        double simTime,
        OrbitalStormQuality quality)
    {
        if (profile is null || !profile.HasLightning || profile.FlashesPerMinute <= 0.0 || !quality.Enabled)
        {
            return OrbitalLightningFrame.None;
        }

        double flashesPerMinute = Math.Min(profile.FlashesPerMinute, quality.MaxFlashesPerMinute);
        if (flashesPerMinute <= 0.0)
        {
            return OrbitalLightningFrame.None;
        }

        int maxBolts = Math.Min(quality.MaxBolts, MaxBoltsPerFrame);
        if (maxBolts <= 0)
        {
            return OrbitalLightningFrame.None;
        }

        double time = double.IsFinite(simTime) && simTime > 0.0 ? simTime : 0.0;
        double ratePerSecond = flashesPerMinute / 60.0;
        long slot = (long)Math.Floor(time / SlotSeconds);

        // Смотрим текущий и предыдущий слот: затухание последнего разряда переходит через границу.
        Span<OrbitalLightningBolt> bolts = stackalloc OrbitalLightningBolt[MaxBoltsPerFrame + 1];
        int count = 0;
        count = CollectSlot(profile, quality, slot - 1, time, ratePerSecond, bolts, count);
        count = CollectSlot(profile, quality, slot, time, ratePerSecond, bolts, count);

        double sheet = SheetGlow(profile, quality, time);
        if (count == 0)
        {
            return new OrbitalLightningFrame(0, default, default, default, sheet);
        }

        // Оставляем самые яркие разряды бюджета (до 3): вспышки в одном слоте — это серия.
        SortByIntensityDescending(bolts, count);
        int take = Math.Min(count, maxBolts);
        return new OrbitalLightningFrame(
            take,
            bolts[0],
            take > 1 ? bolts[1] : default,
            take > 2 ? bolts[2] : default,
            sheet);
    }

    /// <summary>
    /// Внутреннее свечение облака («sheet lightning»): медленное мигание внутри слоя, без разряда.
    /// </summary>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="quality">Бюджет качества (на LowSpec/Off свечение выключено).</param>
    /// <param name="simTime">Время мира, секунды.</param>
    /// <returns>Яркость свечения (0…1).</returns>
    public static double SampleSheetGlow(OrbitalStormProfile profile, OrbitalStormQuality quality, double simTime)
        => profile is null ? 0.0 : SheetGlow(profile, quality, simTime);

    private static int CollectSlot(
        OrbitalStormProfile profile,
        OrbitalStormQuality quality,
        long slot,
        double time,
        double ratePerSecond,
        Span<OrbitalLightningBolt> bolts,
        int count)
    {
        if (slot < 0 || count >= bolts.Length)
        {
            return count;
        }

        ulong baseSeed = Mix(profile.Seed, (ulong)slot);
        double gate = Unit01(baseSeed);
        if (gate >= Math.Min(1.0, ratePerSecond))
        {
            return count;
        }

        // Всплеск: в «удачном» слоте возможен второй разряд серии.
        int chain = Unit01(Mix(baseSeed, 0x51ED2701UL)) < Math.Min(0.45, ratePerSecond * 0.9) ? 2 : 1;
        for (int i = 0; i < chain && count < bolts.Length; i++)
        {
            ulong eventSeed = Mix(baseSeed, (ulong)(i + 1) * Golden);
            double offset = Unit01(Mix(eventSeed, 0xA1UL)) * (SlotSeconds - FlashDurationSeconds);
            double startSeconds = (slot * SlotSeconds) + offset;
            double age = time - startSeconds;
            if (age < 0.0 || age > FlashDurationSeconds)
            {
                continue;
            }

            double peak = 0.55 + (0.45 * Unit01(Mix(eventSeed, 0xB2UL)));
            double attack = Math.Min(1.0, age / FlashAttackSeconds);
            double decay = Math.Exp(-age / FlashDecaySeconds);
            double intensity = peak * attack * decay;
            if (intensity < 0.02)
            {
                continue;
            }

            (double lat, double lon) = BoltPosition(profile, eventSeed);
            bolts[count] = new OrbitalLightningBolt(lat, lon, intensity, Unit01(Mix(eventSeed, 0xC3UL)));
            count++;
        }

        return count;
    }

    private static (double LatitudeDeg, double LongitudeDeg) BoltPosition(OrbitalStormProfile profile, ulong eventSeed)
    {
        if (profile.Cells.Count == 0)
        {
            double freeLat = (Unit01(Mix(eventSeed, 0xD4UL)) * 140.0) - 70.0;
            double freeLon = (Unit01(Mix(eventSeed, 0xE5UL)) * 360.0) - 180.0;
            return (freeLat, freeLon);
        }

        double pick = Unit01(Mix(eventSeed, 0xD4UL));
        int cellIndex = (int)Math.Floor(pick * profile.Cells.Count);
        cellIndex = Math.Clamp(cellIndex, 0, profile.Cells.Count - 1);
        OrbitalStormCell cell = profile.Cells[cellIndex];
        double spread = cell.RadiusDeg * 0.72;
        double latJitter = ((Unit01(Mix(eventSeed, 0xE5UL)) * 2.0) - 1.0) * spread;
        double lonJitter = ((Unit01(Mix(eventSeed, 0xF6UL)) * 2.0) - 1.0) * spread;
        double lat = Math.Clamp(cell.LatitudeDeg + latJitter, -85.0, 85.0);
        double lon = WrapLongitude(cell.LongitudeDeg + lonJitter);
        return (lat, lon);
    }

    private static double SheetGlow(OrbitalStormProfile profile, OrbitalStormQuality quality, double simTime)
    {
        if (!quality.SheetGlow || !profile.HasLightning || profile.Lightning01 <= 0.0)
        {
            return 0.0;
        }

        if (!double.IsFinite(simTime) || simTime < 0.0)
        {
            simTime = 0.0;
        }

        // Дважды плавно интерполированный хэш по времени: мигание облака без разряда.
        double t = simTime * SheetFlickerHz;
        long step = (long)Math.Floor(t);
        double frac = t - step;
        double a = Unit01(Mix(profile.Seed ^ 0x5EEDUL, (ulong)Math.Max(0, step)));
        double b = Unit01(Mix(profile.Seed ^ 0x5EEDUL, (ulong)Math.Max(0, step + 1)));
        double smooth = frac * frac * (3.0 - (2.0 * frac));
        double flicker = a + ((b - a) * smooth);
        return Clamp01(profile.Lightning01 * (0.10 + (0.55 * flicker)));
    }

    private static int CellCount(OrbitalStormKind kind, double storm, double dust, ulong seed)
    {
        double intensity = Math.Max(storm, dust);
        if (kind == OrbitalStormKind.None || intensity < 0.2)
        {
            return 1;
        }

        int cells = 1 + (int)Math.Floor(intensity * 4.0);
        if (kind == OrbitalStormKind.Ammonia)
        {
            // Газовые гиганты держат больше долгоживущих циклонов (БКП и свита).
            cells += 1;
        }

        if (Unit01(Mix(seed, 0x1FUL)) < 0.35)
        {
            cells += 1;
        }

        return Math.Clamp(cells, 1, MaxCells);
    }

    private static OrbitalStormCell[] BuildCells(
        ulong seed,
        OrbitalStormKind kind,
        int count,
        double storm,
        double dust)
    {
        int total = Math.Clamp(count, 1, MaxCells);
        var cells = new OrbitalStormCell[total];
        double baseStrength = Clamp01(Math.Max(storm, dust * 0.8));
        for (int i = 0; i < total; i++)
        {
            ulong salt = (ulong)(i + 1) * Golden;
            double latRange = kind switch
            {
                // Пылевые бури тяготеют к экватору, полосы газовых гигантов — к средним широтам.
                OrbitalStormKind.Dust => 35.0,
                OrbitalStormKind.Ammonia => 55.0,
                _ => 62.0,
            };
            double lat = ((Unit01(Mix(seed, salt | 0x11UL)) * 2.0) - 1.0) * latRange;
            double lon = (Unit01(Mix(seed, salt | 0x22UL)) * 360.0) - 180.0;
            double radius = 8.0 + (Unit01(Mix(seed, salt | 0x33UL)) * 26.0);
            if (kind == OrbitalStormKind.Ammonia)
            {
                radius += 6.0;
            }

            double strength = Clamp01(0.30 + (0.70 * baseStrength) + (0.15 * Unit01(Mix(seed, salt | 0x44UL))));
            double spin = i % 2 == 0 ? -1.0 : 1.0;
            cells[i] = new OrbitalStormCell(lat, lon, radius, strength, spin);
        }

        return cells;
    }

    private static void SortByIntensityDescending(Span<OrbitalLightningBolt> bolts, int count)
    {
        for (int i = 1; i < count; i++)
        {
            OrbitalLightningBolt current = bolts[i];
            int j = i - 1;
            while (j >= 0 && bolts[j].Intensity01 < current.Intensity01)
            {
                bolts[j + 1] = bolts[j];
                j--;
            }

            bolts[j + 1] = current;
        }
    }

    private static ulong SeedHelperDerive(ulong seed)
        => SeedHelper.Combine(seed, SeedSalt);

    private static double WrapLongitude(double degrees)
    {
        double wrapped = degrees % 360.0;
        if (wrapped > 180.0)
        {
            wrapped -= 360.0;
        }
        else if (wrapped < -180.0)
        {
            wrapped += 360.0;
        }

        return wrapped;
    }

    /// <summary>Детерминированный 64-битный хэш пары значений (финализатор SplitMix64).</summary>
    /// <param name="value">Значение.</param>
    /// <param name="salt">Соль/номер слота.</param>
    /// <returns>Хэш.</returns>
    internal static ulong Mix(ulong value, ulong salt)
    {
        ulong x = value + (salt * Golden);
        x ^= x >> 30;
        x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27;
        x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return x;
    }

    /// <summary>Детерминированное число в [0, 1) из хэша (53 значащих бита).</summary>
    /// <param name="hash">Хэш.</param>
    /// <returns>Доля в [0, 1).</returns>
    internal static double Unit01(ulong hash) => (hash >> 11) * InvPow53;

    private static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}
