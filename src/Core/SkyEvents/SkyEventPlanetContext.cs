using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Контекст планеты и наблюдателя для планирования событий в небе: сиды, тип планеты, звезда,
/// сторона дня, наличие станции/пояса астероидов/жидкости и место наблюдения.
/// </summary>
/// <remarks>
/// <para>
/// Контекст — чистые данные без зависимостей от движка рендера. Он фиксируется на высадку (или на выход в орбиту рядом
/// с планетой) и не пересчитывается каждый кадр: иначе расписание неба «дрожало» бы вместе со
/// стороной дня. Смена суток/вращение планеты — Phase 1.
/// </para>
/// <para>
/// <see cref="Signature"/> — детерминированный ключ контекста: по нему представление понимает,
/// что площадка/планета/система сменились и расписание нужно пересобрать.
/// </para>
/// </remarks>
public sealed record SkyEventPlanetContext
{
    /// <summary>Порог «ночи» по высоте солнца: ниже — небо считается тёмным.</summary>
    public const double NightThreshold = 0.35;

    /// <summary>Мировой сид вселенной.</summary>
    public required ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики (0–255).</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс планеты в системе; −1 — планета неизвестна (орбита без привязки).</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Сид планеты из ядра.</summary>
    public required ulong PlanetSeed { get; init; }

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Спектральный класс звезды системы.</summary>
    public SpectralClass StarClass { get; init; } = SpectralClass.G;

    /// <summary>Где наблюдается небо: поверхность или орбита.</summary>
    public SkyEventSite Site { get; init; } = SkyEventSite.Ground;

    /// <summary>Доля дневного света 0..1 (0 — ночь, 1 — день), из визуального паспорта посадки.</summary>
    public double Daylight01 { get; init; } = 0.5;

    /// <summary>Есть ли в системе станция.</summary>
    public bool HasStation { get; init; }

    /// <summary>Есть ли в системе пояс астероидов.</summary>
    public bool HasAsteroidBelt { get; init; }

    /// <summary>Есть ли на площадке жидкость (вода/лава/кислота).</summary>
    public bool HasSurfaceLiquid { get; init; }

    /// <summary>Гравитация площадки в g (подсказка для представления).</summary>
    public double GravityG { get; init; } = 1.0;

    /// <summary>Тёмное ли небо (ночь).</summary>
    public bool IsNight => Daylight01 < NightThreshold;

    /// <summary>Маска типа планеты для сопоставления с каталогом.</summary>
    public SkyBiomeMask Biome => SkyEventCatalog.BiomeOf(PlanetType);

    /// <summary>Есть ли у планеты заметная атмосфера (каменистые миры — почти безвоздушные).</summary>
    public bool HasAtmosphere => SkyEventCatalog.HasAtmosphere(PlanetType);

    /// <summary>Наблюдает ли игрок с поверхности.</summary>
    public bool IsGround => (Site & SkyEventSite.Ground) != 0;

    /// <summary>Детерминированный ключ контекста (сиды + условия площадки).</summary>
    public ulong Signature
    {
        get
        {
            ulong daylight = (ulong)Math.Clamp((int)Math.Round(Daylight01 * 100.0), 0, 100);
            return SeedHelper.Combine(
                WorldSeed,
                SkyEventSeeds.PackSystem(GalaxyIndex, SystemIndex),
                PlanetSeed,
                (ulong)(uint)BodyIndex,
                (ulong)(uint)PlanetType,
                (ulong)(uint)StarClass,
                (ulong)(uint)Site,
                daylight,
                HasStation ? 1UL : 0UL,
                HasAsteroidBelt ? 1UL : 0UL,
                HasSurfaceLiquid ? 1UL : 0UL);
        }
    }

    /// <summary>Проверяет инварианты контекста.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы, доля дня или гравитация некорректны.</exception>
    /// <exception cref="ArgumentException">Если место наблюдения не задано.</exception>
    public void Validate()
    {
        if (GalaxyIndex is < 0 or > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(GalaxyIndex), GalaxyIndex, "Индекс галактики должен быть 0..255.");
        }

        if (SystemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SystemIndex), SystemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (BodyIndex < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(BodyIndex), BodyIndex, "Индекс планеты не может быть меньше −1.");
        }

        if (Site == SkyEventSite.None)
        {
            throw new ArgumentException("Место наблюдения должно быть задано (поверхность или орбита).", nameof(Site));
        }

        if (!double.IsFinite(Daylight01) || Daylight01 is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(Daylight01), Daylight01, "Доля дневного света должна быть 0..1.");
        }

        if (!double.IsFinite(GravityG) || GravityG <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(GravityG), GravityG, "Гравитация должна быть положительной и конечной.");
        }
    }

    /// <summary>Создаёт контекст поверхности по данным планеты и визуального паспорта посадки.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="planet">Данные планеты из ядра.</param>
    /// <param name="starClass">Спектральный класс звезды.</param>
    /// <param name="daylight01">Доля дневного света площадки 0..1.</param>
    /// <param name="hasStation">Есть ли станция в системе.</param>
    /// <param name="hasAsteroidBelt">Есть ли пояс астероидов.</param>
    /// <param name="hasSurfaceLiquid">Есть ли жидкость на площадке.</param>
    /// <param name="gravityG">Гравитация площадки в g.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static SkyEventPlanetContext Ground(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetData planet,
        SpectralClass starClass,
        double daylight01,
        bool hasStation,
        bool hasAsteroidBelt,
        bool hasSurfaceLiquid,
        double gravityG)
    {
        ArgumentNullException.ThrowIfNull(planet);
        var context = new SkyEventPlanetContext
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            PlanetSeed = planet.Seed,
            PlanetType = planet.Type,
            StarClass = starClass,
            Site = SkyEventSite.Ground,
            Daylight01 = daylight01,
            HasStation = hasStation,
            HasAsteroidBelt = hasAsteroidBelt,
            HasSurfaceLiquid = hasSurfaceLiquid,
            GravityG = gravityG,
        };
        context.Validate();
        return context;
    }

    /// <summary>Создаёт контекст орбитального наблюдения у планеты.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="planet">Данные планеты из ядра.</param>
    /// <param name="starClass">Спектральный класс звезды.</param>
    /// <param name="hasStation">Есть ли станция в системе.</param>
    /// <param name="hasAsteroidBelt">Есть ли пояс астероидов.</param>
    /// <param name="gravityG">Гравитация планеты в g.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static SkyEventPlanetContext Orbit(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetData planet,
        SpectralClass starClass,
        bool hasStation,
        bool hasAsteroidBelt,
        double gravityG)
    {
        ArgumentNullException.ThrowIfNull(planet);
        var context = new SkyEventPlanetContext
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            PlanetSeed = planet.Seed,
            PlanetType = planet.Type,
            StarClass = starClass,
            Site = SkyEventSite.Orbit,
            // В орбитальной полосе нет понятия «сторона дня площадки»: берём нейтральные сумерки,
            // чтобы ночные наземные явления (сияние) не появлялись в полёте.
            Daylight01 = 0.5,
            HasStation = hasStation,
            HasAsteroidBelt = hasAsteroidBelt,
            HasSurfaceLiquid = false,
            GravityG = gravityG,
        };
        context.Validate();
        return context;
    }
}