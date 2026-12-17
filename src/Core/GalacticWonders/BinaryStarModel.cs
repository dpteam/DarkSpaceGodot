using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Неизменяемое описание типа двойной звезды из каталога.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор типа.</param>
/// <param name="Type">Тип пары (MM/GG/OO/MG/MO/GO).</param>
/// <param name="Primary">Спектральный класс первого компонента.</param>
/// <param name="Secondary">Спектральный класс второго компонента.</param>
/// <param name="Weight">Вес появления в базисных пунктах (сумма по каталогу — 10000).</param>
/// <param name="Name">Отображаемое имя типа.</param>
/// <param name="Description">Краткое лорное/физическое описание.</param>
/// <param name="PrimaryColor">Цвет первого компонента.</param>
/// <param name="SecondaryColor">Цвет второго компонента.</param>
public sealed record BinaryStarDefinition(
    string Id,
    BinaryStarType Type,
    SpectralClass Primary,
    SpectralClass Secondary,
    int Weight,
    string Name,
    string Description,
    WonderColor PrimaryColor,
    WonderColor SecondaryColor)
{
    /// <summary>Является ли комбинация редкой (OO или GO).</summary>
    public bool IsRareCombination => Type is BinaryStarType.OO or BinaryStarType.GO;
}

/// <summary>Детерминированная модель двойной звезды: массы, орбита, затмения и приливы.</summary>
/// <remarks>
/// <para>
/// Пара рассматривается как задача двух тел вокруг общего барицентра. Большая полуось
/// относительной орбиты <see cref="SeparationAu"/>, период — третий закон Кеплера
/// <c>T = 2π·√(a³/μ)</c>, где <c>μ = μ☉·(M₁ + M₂)</c> в игровых единицах
/// (<see cref="ScaleModelV2.MuSun"/>). Позиции компонентов — аналитический Кеплер
/// (<see cref="OrbitalMechanics"/>) с масштабом масс; их сумма всегда равна нулю.
/// </para>
/// <para>
/// Затмения — геометрическая аппроксимация: линия наблюдения совпадает с осью +Z,
/// проекция относительного радиус-вектора на плоскость XY сравнивается с суммой радиусов.
/// Приливное ускорение на поверхности компонента — <c>2·μ_comp·R/a³</c> в единицах g⊕;
/// предел Роша — <c>R·∛(2·M/M_comp)</c>. Модель не учитывает вращение звёзд, перенос массы
/// и релятивистские эффекты.
/// </para>
/// </remarks>
public sealed record BinaryStarOrbit
{
    /// <summary>Сид, из которого построена модель.</summary>
    public ulong Seed { get; init; }

    /// <summary>Тип пары.</summary>
    public BinaryStarType Type { get; init; }

    /// <summary>Спектральный класс первого компонента.</summary>
    public SpectralClass Primary { get; init; }

    /// <summary>Спектральный класс второго компонента.</summary>
    public SpectralClass Secondary { get; init; }

    /// <summary>Масса первого компонента, M☉.</summary>
    public double PrimaryMassSolar { get; init; }

    /// <summary>Масса второго компонента, M☉.</summary>
    public double SecondaryMassSolar { get; init; }

    /// <summary>Суммарная масса, M☉.</summary>
    public double CombinedMassSolar => PrimaryMassSolar + SecondaryMassSolar;

    /// <summary>Суммарный гравитационный параметр, AU³/с².</summary>
    public double CombinedMu => ScaleModelV2.MuSun * CombinedMassSolar;

    /// <summary>Радиус первого компонента, AU.</summary>
    public double PrimaryRadiusAu { get; init; }

    /// <summary>Радиус второго компонента, AU.</summary>
    public double SecondaryRadiusAu { get; init; }

    /// <summary>Большая полуось относительной орбиты (разделение), AU.</summary>
    public double SeparationAu { get; init; }

    /// <summary>Эксцентриситет относительной орбиты (0 ≤ e &lt; 1).</summary>
    public double Eccentricity { get; init; }

    /// <summary>Наклон орбиты к плоскости эклиптики, радианы.</summary>
    public double InclinationRadians { get; init; }

    /// <summary>Долгота восходящего узла, радианы.</summary>
    public double LongitudeOfAscendingNodeRadians { get; init; }

    /// <summary>Аргумент перицентра, радианы.</summary>
    public double ArgumentOfPeriapsisRadians { get; init; }

    /// <summary>Средняя аномалия на эпоху, радианы.</summary>
    public double MeanAnomalyAtEpochRadians { get; init; }

    /// <summary>Орбитальный период пары, игровые секунды.</summary>
    public double PeriodSeconds { get; init; }

    /// <summary>Радиус орбиты первого компонента вокруг барицентра, AU.</summary>
    public double PrimaryBarycenterRadiusAu { get; init; }

    /// <summary>Радиус орбиты второго компонента вокруг барицентра, AU.</summary>
    public double SecondaryBarycenterRadiusAu { get; init; }

    /// <summary>Глубина затмения 0..1 (0 — затмений нет).</summary>
    public double EclipseDepth { get; init; }

    /// <summary>Длительность затмения, игровые секунды (0 — затмений нет).</summary>
    public double EclipseDurationSeconds { get; init; }

    /// <summary>Доля орбитального периода, приходящаяся на затмение, 0..0.5.</summary>
    public double EclipseFraction { get; init; }

    /// <summary>Есть ли у пары геометрические затмения.</summary>
    public bool Eclipses => EclipseDepth > 0.0;

    /// <summary>Приливное ускорение на поверхности первого компонента, g⊕.</summary>
    public double TidalAccelerationPrimaryG { get; init; }

    /// <summary>Приливное ускорение на поверхности второго компонента, g⊕.</summary>
    public double TidalAccelerationSecondaryG { get; init; }

    /// <summary>Предел Роша для первого компонента, AU.</summary>
    public double RocheLimitAu { get; init; }

    /// <summary>Устойчива ли пара вне предела Роша.</summary>
    public bool RocheStable => SeparationAu > RocheLimitAu;

    /// <summary>Цвет первого компонента.</summary>
    public WonderColor PrimaryColor { get; init; }

    /// <summary>Цвет второго компонента.</summary>
    public WonderColor SecondaryColor { get; init; }

    /// <summary>Визуальный контраст пары 0..100 (евклидово расстояние цветов).</summary>
    public int VisualContrast { get; init; }

    /// <summary>Редкая ли комбинация (OO/GO).</summary>
    public bool IsRareCombination => Type is BinaryStarType.OO or BinaryStarType.GO;

    /// <summary>Положение первого компонента относительно барицентра, AU.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D PrimaryPositionAt(double timeSeconds)
        => RelativePositionAt(timeSeconds) * (-SecondaryMassSolar / CombinedMassSolar);

    /// <summary>Положение второго компонента относительно барицентра, AU.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D SecondaryPositionAt(double timeSeconds)
        => RelativePositionAt(timeSeconds) * (PrimaryMassSolar / CombinedMassSolar);

    /// <summary>Относительное положение второго компонента вокруг первого, AU.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D RelativePositionAt(double timeSeconds)
        => OrbitalMechanics.PositionAt(RelativeOrbit(), timeSeconds);

    /// <summary>Относительная скорость второго компонента вокруг первого, AU/с.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D RelativeVelocityAt(double timeSeconds)
        => OrbitalMechanics.VelocityAt(RelativeOrbit(), timeSeconds);

    /// <summary>
    /// Фактор затмения в момент времени: 0 — вне затмения, до <see cref="EclipseDepth"/> в максимуме.
    /// </summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public double EclipseFactorAt(double timeSeconds)
    {
        if (!Eclipses)
        {
            return 0.0;
        }

        Vector3D relative = RelativePositionAt(timeSeconds);
        double projected = Math.Sqrt((relative.X * relative.X) + (relative.Y * relative.Y));
        double sumRadius = PrimaryRadiusAu + SecondaryRadiusAu;
        if (projected >= sumRadius)
        {
            return 0.0;
        }

        return EclipseDepth * (1.0 - (projected / sumRadius));
    }

    /// <summary>Создаёт кеплеровы элементы относительной орбиты для <see cref="OrbitalMechanics"/>.</summary>
    public OrbitData RelativeOrbit()
        => new(
            -1,
            SeparationAu,
            Eccentricity,
            InclinationRadians,
            LongitudeOfAscendingNodeRadians,
            ArgumentOfPeriapsisRadians,
            MeanAnomalyAtEpochRadians,
            PeriodSeconds,
            Seed);
}

/// <summary>Каталог шести типов двойных звёзд с весами и цветами компонентов.</summary>
public static class BinaryStarCatalog
{
    /// <summary>Идентификатор пары M + M.</summary>
    public const string MmId = "binary-mm";

    /// <summary>Идентификатор пары G + G.</summary>
    public const string GgId = "binary-gg";

    /// <summary>Идентификатор пары O + O.</summary>
    public const string OoId = "binary-oo";

    /// <summary>Идентификатор пары M + G.</summary>
    public const string MgId = "binary-mg";

    /// <summary>Идентификатор пары M + O.</summary>
    public const string MoId = "binary-mo";

    /// <summary>Идентификатор пары G + O.</summary>
    public const string GoId = "binary-go";

    /// <summary>Суммарный вес каталога в базисных пунктах.</summary>
    public const int TotalWeight = 10_000;

    private static readonly IReadOnlyList<BinaryStarDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, BinaryStarDefinition> ByIdValue = BuildIndex();
    private static readonly IReadOnlyDictionary<BinaryStarType, BinaryStarDefinition> ByTypeValue = BuildTypeIndex();

    /// <summary>Все определения каталога в стабильном порядке.</summary>
    public static IReadOnlyList<BinaryStarDefinition> All => AllValue;

    /// <summary>Индекс определений по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, BinaryStarDefinition> ById => ByIdValue;

    /// <summary>Индекс определений по типу пары (только чтение).</summary>
    public static IReadOnlyDictionary<BinaryStarType, BinaryStarDefinition> ByType => ByTypeValue;

    /// <summary>Число типов в каталоге.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Возвращает вес типа в базисных пунктах.</summary>
    /// <param name="type">Тип пары.</param>
    /// <exception cref="KeyNotFoundException">Если тип отсутствует в каталоге.</exception>
    public static int WeightOf(BinaryStarType type) => GetByType(type).Weight;

    /// <summary>Находит определение по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static BinaryStarDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out BinaryStarDefinition? definition) ? definition : null;
    }

    /// <summary>Пытается найти определение по идентификатору.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <param name="definition">Найденное определение или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string id, out BinaryStarDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out definition);
    }

    /// <summary>Возвращает определение по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public static BinaryStarDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out BinaryStarDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Тип двойной звезды '{id}' не найден в каталоге.");
        }

        return definition;
    }

    /// <summary>Возвращает определение по типу пары.</summary>
    /// <param name="type">Тип пары.</param>
    /// <exception cref="KeyNotFoundException">Если тип отсутствует в каталоге.</exception>
    public static BinaryStarDefinition GetByType(BinaryStarType type)
    {
        if (!ByTypeValue.TryGetValue(type, out BinaryStarDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Тип двойной звезды '{type}' не найден в каталоге.");
        }

        return definition;
    }

    /// <summary>
    /// Пытается определить канонический тип пары по двум классам (порядок компонентов важен).
    /// </summary>
    /// <param name="primary">Первый компонент.</param>
    /// <param name="secondary">Второй компонент.</param>
    /// <param name="type">Найденный тип пары.</param>
    public static bool TryGetType(SpectralClass primary, SpectralClass secondary, out BinaryStarType type)
    {
        type = (primary, secondary) switch
        {
            (SpectralClass.M, SpectralClass.M) => BinaryStarType.MM,
            (SpectralClass.G, SpectralClass.G) => BinaryStarType.GG,
            (SpectralClass.O, SpectralClass.O) => BinaryStarType.OO,
            (SpectralClass.M, SpectralClass.G) => BinaryStarType.MG,
            (SpectralClass.M, SpectralClass.O) => BinaryStarType.MO,
            (SpectralClass.G, SpectralClass.O) => BinaryStarType.GO,
            _ => default,
        };

        return (primary, secondary) is
            (SpectralClass.M, SpectralClass.M) or
            (SpectralClass.G, SpectralClass.G) or
            (SpectralClass.O, SpectralClass.O) or
            (SpectralClass.M, SpectralClass.G) or
            (SpectralClass.M, SpectralClass.O) or
            (SpectralClass.G, SpectralClass.O);
    }

    private static IReadOnlyDictionary<string, BinaryStarDefinition> BuildIndex()
    {
        var index = new Dictionary<string, BinaryStarDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (BinaryStarDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор двойной звезды: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, BinaryStarDefinition>(index);
    }

    private static IReadOnlyDictionary<BinaryStarType, BinaryStarDefinition> BuildTypeIndex()
    {
        var index = new Dictionary<BinaryStarType, BinaryStarDefinition>();
        foreach (BinaryStarDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Type, definition))
            {
                throw new InvalidOperationException($"Дублирующийся тип двойной звезды: {definition.Type}.");
            }
        }

        return new ReadOnlyDictionary<BinaryStarType, BinaryStarDefinition>(index);
    }

    private static IReadOnlyList<BinaryStarDefinition> Build()
    {
        var m = new WonderColor(255, 138, 96);
        var g = new WonderColor(255, 232, 178);
        var o = new WonderColor(158, 186, 255);
        var list = new List<BinaryStarDefinition>
        {
            new(
                MmId,
                BinaryStarType.MM,
                SpectralClass.M,
                SpectralClass.M,
                4500,
                "Двойной красный карлик (MM)",
                "Тихая и долговечная пара: вспышки, тесные орбиты и приливы, способные сорвать колонизацию.",
                m,
                m),
            new(
                GgId,
                BinaryStarType.GG,
                SpectralClass.G,
                SpectralClass.G,
                2400,
                "Двойное солнце (GG)",
                "Два жёлтых карлика: устойчивые зоны обитаемости вокруг каждого компонента и сложный климат.",
                g,
                g),
            new(
                OoId,
                BinaryStarType.OO,
                SpectralClass.O,
                SpectralClass.O,
                100,
                "Двойной сверхгигант (OO)",
                "Редчайшая пара голубых сверхгигантов: жёсткая радиация, звёздные ветры и короткая жизнь.",
                o,
                o),
            new(
                MgId,
                BinaryStarType.MG,
                SpectralClass.M,
                SpectralClass.G,
                1500,
                "Красный и жёлтый карлик (MG)",
                "Контрастная пара: спокойное солнце и вспыльчивый сосед, делящие одну орбиту.",
                m,
                g),
            new(
                MoId,
                BinaryStarType.MO,
                SpectralClass.M,
                SpectralClass.O,
                800,
                "Красный карлик и сверхгигант (MO)",
                "Красный карлик выживает рядом с голубым сверхгигантом, пока тот не закончит свою короткую жизнь.",
                m,
                o),
            new(
                GoId,
                BinaryStarType.GO,
                SpectralClass.G,
                SpectralClass.O,
                700,
                "Жёлтый карлик и сверхгигант (GO)",
                "Редкая пара: стабильное солнце под светом агрессивного сверхгиганта, опасная для любых миров.",
                g,
                o),
        };
        return new ReadOnlyCollection<BinaryStarDefinition>(list);
    }
}

/// <summary>Детерминированный генератор двойных звёзд и их орбит.</summary>
public static class BinaryStarGenerator
{
    private const double MinEccentricity = 0.0;
    private const double MaxEccentricity = 0.85;

    /// <summary>Генерирует случайный тип пары по весам каталога и строит модель орбиты.</summary>
    /// <param name="seed">Детерминированный сид.</param>
    public static BinaryStarOrbit Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        BinaryStarType type = PickType(random);
        return Generate(type, seed);
    }

    /// <summary>Строит модель орбиты для заданного типа пары и сида.</summary>
    /// <param name="type">Тип пары.</param>
    /// <param name="seed">Детерминированный сид.</param>
    /// <exception cref="KeyNotFoundException">Если тип отсутствует в каталоге.</exception>
    public static BinaryStarOrbit Generate(BinaryStarType type, ulong seed)
    {
        BinaryStarDefinition definition = BinaryStarCatalog.GetByType(type);
        var random = new DeterministicRandom(GalacticWonderSeeds.For(
            seed,
            GalacticWonderDomain.BinaryStar,
            (ulong)type,
            GalacticWonderSeeds.PurposeBinaryOrbit,
            0));

        (double primaryMass, double primaryRadius) = ScaleModelV2.Star(definition.Primary);
        (double secondaryMass, double secondaryRadius) = ScaleModelV2.Star(definition.Secondary);

        (double minSeparation, double maxSeparation) = SeparationRange(type);
        double minimumSafe = 2.2 * (primaryRadius + secondaryRadius);
        double separation = random.NextDouble(Math.Max(minSeparation, minimumSafe), Math.Max(maxSeparation, minimumSafe * 1.01));
        double eccentricity = random.NextDouble(MinEccentricity, EccentricityLimit(type));
        double inclination = random.NextDouble(0.0, Math.PI);
        double node = random.NextDouble(0.0, Math.Tau);
        double periapsis = random.NextDouble(0.0, Math.Tau);
        double anomaly = random.NextDouble(0.0, Math.Tau);

        double combinedMass = primaryMass + secondaryMass;
        double combinedMu = ScaleModelV2.MuSun * combinedMass;
        double period = Math.Tau * Math.Sqrt(Math.Pow(separation, 3.0) / combinedMu);

        double primaryBarycenter = separation * (secondaryMass / combinedMass);
        double secondaryBarycenter = separation * (primaryMass / combinedMass);

        double projectedMinimum = separation * (1.0 - eccentricity) * Math.Abs(Math.Cos(inclination));
        double sumRadius = primaryRadius + secondaryRadius;
        bool eclipsing = projectedMinimum < sumRadius;
        double eclipseDepth = eclipsing
            ? Math.Clamp(Math.Pow(Math.Min(primaryRadius, secondaryRadius) / Math.Max(primaryRadius, secondaryRadius), 2.0), 0.02, 0.98)
            : 0.0;
        double eclipseFraction = eclipsing
            ? Math.Clamp(sumRadius / (Math.PI * separation * (1.0 - eccentricity)), 0.0, 0.5)
            : 0.0;
        double eclipseDuration = period * eclipseFraction;

        double tidalPrimary = TidalAccelerationG(secondaryMass, primaryRadius, separation);
        double tidalSecondary = TidalAccelerationG(primaryMass, secondaryRadius, separation);
        double roche = primaryRadius * Math.Cbrt(2.0 * primaryMass / secondaryMass);

        WonderColor primaryColor = definition.PrimaryColor;
        WonderColor secondaryColor = definition.SecondaryColor;
        int contrast = (int)Math.Round(
            primaryColor.DistanceTo(secondaryColor) / 441.6729559300637 * 100.0,
            MidpointRounding.AwayFromZero);

        return new BinaryStarOrbit
        {
            Seed = seed,
            Type = type,
            Primary = definition.Primary,
            Secondary = definition.Secondary,
            PrimaryMassSolar = primaryMass,
            SecondaryMassSolar = secondaryMass,
            PrimaryRadiusAu = primaryRadius,
            SecondaryRadiusAu = secondaryRadius,
            SeparationAu = separation,
            Eccentricity = eccentricity,
            InclinationRadians = inclination,
            LongitudeOfAscendingNodeRadians = node,
            ArgumentOfPeriapsisRadians = periapsis,
            MeanAnomalyAtEpochRadians = anomaly,
            PeriodSeconds = period,
            PrimaryBarycenterRadiusAu = primaryBarycenter,
            SecondaryBarycenterRadiusAu = secondaryBarycenter,
            EclipseDepth = eclipseDepth,
            EclipseDurationSeconds = eclipseDuration,
            EclipseFraction = eclipseFraction,
            TidalAccelerationPrimaryG = tidalPrimary,
            TidalAccelerationSecondaryG = tidalSecondary,
            RocheLimitAu = roche,
            PrimaryColor = primaryColor,
            SecondaryColor = secondaryColor,
            VisualContrast = contrast,
        };
    }

    /// <summary>
    /// Подбирает двойную пару для уже существующего спектрального класса (данные, без изменения модели мира).
    /// </summary>
    /// <param name="primary">Класс основной звезды (для <see cref="SpectralClass.Binary"/> — взвешенный выбор).</param>
    /// <param name="seed">Детерминированный сид.</param>
    public static BinaryStarOrbit ForSpectralClass(SpectralClass primary, ulong seed)
    {
        if (primary == SpectralClass.Binary)
        {
            return Generate(seed);
        }

        var random = new DeterministicRandom(GalacticWonderSeeds.For(
            seed,
            GalacticWonderDomain.BinaryStar,
            (ulong)primary,
            GalacticWonderSeeds.PurposeBinaryType,
            0));

        BinaryStarType type = primary switch
        {
            SpectralClass.M => PickWeighted(random, (BinaryStarType.MM, 7000), (BinaryStarType.MG, 2200), (BinaryStarType.MO, 800)),
            SpectralClass.G => PickWeighted(random, (BinaryStarType.GG, 7000), (BinaryStarType.GO, 3000)),
            SpectralClass.O => BinaryStarType.OO,
            SpectralClass.A or SpectralClass.B => BinaryStarType.OO,
            SpectralClass.F or SpectralClass.K => PickWeighted(random, (BinaryStarType.GG, 6500), (BinaryStarType.GO, 3500)),
            _ => PickType(random),
        };

        return Generate(type, seed);
    }

    private static BinaryStarType PickType(DeterministicRandom random)
    {
        int roll = random.NextInt(BinaryStarCatalog.TotalWeight);
        int cumulative = 0;
        foreach (BinaryStarDefinition definition in BinaryStarCatalog.All)
        {
            cumulative += definition.Weight;
            if (roll < cumulative)
            {
                return definition.Type;
            }
        }

        return BinaryStarCatalog.All[BinaryStarCatalog.Count - 1].Type;
    }

    private static BinaryStarType PickWeighted(DeterministicRandom random, params (BinaryStarType Type, int Weight)[] options)
    {
        int total = 0;
        foreach ((BinaryStarType _, int weight) in options)
        {
            total += weight;
        }

        int roll = random.NextInt(total);
        int cumulative = 0;
        foreach ((BinaryStarType type, int weight) in options)
        {
            cumulative += weight;
            if (roll < cumulative)
            {
                return type;
            }
        }

        return options[0].Type;
    }

    private static (double Min, double Max) SeparationRange(BinaryStarType type) => type switch
    {
        BinaryStarType.MM => (0.03, 0.35),
        BinaryStarType.GG => (0.60, 4.00),
        BinaryStarType.OO => (8.00, 40.00),
        BinaryStarType.MG => (0.10, 1.20),
        BinaryStarType.MO => (0.50, 6.00),
        BinaryStarType.GO => (1.50, 15.00),
        _ => (0.10, 5.00),
    };

    private static double EccentricityLimit(BinaryStarType type) => type switch
    {
        BinaryStarType.OO => 0.55,
        BinaryStarType.GO => 0.70,
        _ => MaxEccentricity,
    };

    private static double TidalAccelerationG(double companionMassSolar, double radiusAu, double separationAu)
    {
        double tidal = 2.0 * ScaleModelV2.MuSun * companionMassSolar * radiusAu
            / (separationAu * separationAu * separationAu);
        return tidal / ScaleModelV2.StandardGravity;
    }
}