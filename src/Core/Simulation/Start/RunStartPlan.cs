using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Simulation.Start;

/// <summary>
/// Фаза бесшовного старта смены: станция → посадка на корабль → полёт, всё в одной сцене.
/// </summary>
/// <remarks>
/// Фазы не создают новых сцен, загрузочных экранов и кат-сцен: 3D-хаб станции — оверлей поверх
/// пристыкованного полёта (<c>StationHubView</c> в доке), кабина — тот же полёт с
/// <see cref="SimulationSnapshot.DockedStation"/> = <see langword="true"/>, полёт — после отхода
/// от станции тягой. См. AGENT.md §3.2.
/// </remarks>
public enum RunStartPhase
{
    /// <summary>Игрок в 3D-хабе станции; корабль в доке, симуляция уже тикает.</summary>
    StationHub,

    /// <summary>Игрок сел в корабль: вид из кабины, корабль ещё стоит в доке.</summary>
    Cockpit,

    /// <summary>Корабль отошёл от станции — обычный полёт в той же сцене.</summary>
    Flight,
}

/// <summary>
/// План старта смены: где игрок начинает и нужны ли отдельный хаб/карточка/шторка.
/// </summary>
/// <remarks>
/// <para>
/// Бесшовный старт (по умолчанию для «Новой игры» и одиночного «Продолжить»): сессия стартует
/// в доке станции (<see cref="StartDocked"/>), поверх полёта той же сцены открывается 3D-хаб
/// (<see cref="OpenStationHub"/>), а посадка на корабль сразу возвращает в кабину —
/// без карточки «СМЕНА НАЧАЛАСЬ», без подсказки «пропустить» и без смены сцены.
/// </para>
/// <para>
/// План — чистые данные: он детерминирован от мирового сида и не зависит от Godot. Станция,
/// планета и система берутся тем же путём, что и старт полёта
/// (<see cref="StartingSystemSelector"/> + <see cref="StarSystemModel"/>).
/// </para>
/// </remarks>
/// <param name="SystemIndex">Индекс стартовой системы в галактике 0.</param>
/// <param name="StationName">Название станции старта (пустая строка — в системе нет станции).</param>
/// <param name="PlanetType">Тип планеты-хозяина станции (палитра неба/планеты в хабе).</param>
/// <param name="StartDocked">Корабль стартует в доке станции, а не в открытом космосе у станции.</param>
/// <param name="OpenStationHub">Открыть 3D-хаб станции оверлеем в той же сцене (без смены сцены).</param>
public readonly record struct RunStartPlan(
    int SystemIndex,
    string StationName,
    PlanetType PlanetType,
    bool StartDocked,
    bool OpenStationHub)
{
    /// <summary>
    /// Смена начинается бесшовно: док + 3D-хаб в одной сцене, без отдельного интро-экрана,
    /// карточки рейса и шторки перехода станция → космос.
    /// </summary>
    public bool IsSeamless => StartDocked && OpenStationHub;

    /// <summary>
    /// План стандартного старта: корабль в открытом космосе у станции, хаб открывается
    /// игроком по <c>E</c> (сетевые сессии, прямой запуск сцены полёта).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">
    /// Уже известный индекс стартовой системы (например, из кэша профиля старта);
    /// <see langword="null"/> — определить детерминированно по сиду.
    /// </param>
    /// <returns>План старта без дока и без автоматического хаба.</returns>
    public static RunStartPlan Standard(ulong worldSeed, int? systemIndex = null)
    {
        StationStartPlace place = ResolveStationPlace(worldSeed, systemIndex);
        return new RunStartPlan(place.SystemIndex, place.StationName, place.PlanetType, StartDocked: false, OpenStationHub: false);
    }

    /// <summary>
    /// План бесшовного старта смены: док станции + 3D-хаб поверх полёта в той же сцене.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">
    /// Уже известный индекс стартовой системы (например, из кэша профиля старта);
    /// <see langword="null"/> — определить детерминированно по сиду.
    /// </param>
    /// <returns>План старта в доке с открытым хабом станции.</returns>
    public static RunStartPlan Seamless(ulong worldSeed, int? systemIndex = null)
    {
        StationStartPlace place = ResolveStationPlace(worldSeed, systemIndex);
        return new RunStartPlan(place.SystemIndex, place.StationName, place.PlanetType, StartDocked: true, OpenStationHub: true);
    }

    /// <summary>
    /// Определяет фазу старта по состоянию мира и представления.
    /// </summary>
    /// <param name="stationHubOpen">Открыт ли 3D-хаб станции оверлеем поверх полёта.</param>
    /// <param name="dockedAtStation">Стоит ли корабль в доке (<see cref="SimulationSnapshot.DockedStation"/>).</param>
    /// <returns>Текущая фаза бесшовного старта.</returns>
    public static RunStartPhase ResolvePhase(bool stationHubOpen, bool dockedAtStation)
    {
        if (stationHubOpen)
        {
            return RunStartPhase.StationHub;
        }

        return dockedAtStation ? RunStartPhase.Cockpit : RunStartPhase.Flight;
    }

    /// <summary>
    /// Детерминированно находит станцию старта (система, имя, планета-хозяин) из мирового сида.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">
    /// Уже известный индекс стартовой системы; <see langword="null"/> — выбрать по сиду
    /// (<see cref="StartingSystemSelector"/>).
    /// </param>
    /// <returns>Место старта; при ошибке генерации — пустое имя и <see cref="PlanetType.Desert"/>.</returns>
    public static StationStartPlace ResolveStationPlace(ulong worldSeed, int? systemIndex = null)
    {
        try
        {
            int resolvedIndex = systemIndex ?? StartingSystemSelector.Select(worldSeed).SystemIndex;
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            if (galaxy.StarCount <= 0)
            {
                return new StationStartPlace(resolvedIndex, string.Empty, PlanetType.Desert);
            }

            resolvedIndex = Math.Clamp(resolvedIndex, 0, galaxy.StarCount - 1);
            StarSystemModel model = StarSystemModel.Create(galaxy, resolvedIndex);
            if (model.Station is { } station && model.BodyCount > 0)
            {
                int host = Math.Clamp(station.HostBodyIndex, 0, model.BodyCount - 1);
                return new StationStartPlace(resolvedIndex, station.Name, model.Body(host).Planet.Type);
            }

            return new StationStartPlace(resolvedIndex, string.Empty, PlanetType.Desert);
        }
        catch (Exception)
        {
            // План старта не должен ронять загрузку мира: при сбое генерации полёт стартует
            // с обычной системой 0 без дока, а причина попадёт в лог вызывающей стороны.
            return new StationStartPlace(0, string.Empty, PlanetType.Desert);
        }
    }
}

/// <summary>Место старта смены: система, станция и планета-хозяин.</summary>
/// <param name="SystemIndex">Индекс стартовой системы в галактике 0.</param>
/// <param name="StationName">Название станции старта (пустая строка — станции нет).</param>
/// <param name="PlanetType">Тип планеты-хозяина станции.</param>
public readonly record struct StationStartPlace(int SystemIndex, string StationName, PlanetType PlanetType)
{
    /// <summary>В системе старта есть станция (можно начинать смену в доке).</summary>
    public bool HasStation => !string.IsNullOrWhiteSpace(StationName);
}
