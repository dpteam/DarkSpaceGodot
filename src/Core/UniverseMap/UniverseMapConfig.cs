using DarkSpace.Core.Generation;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Настройки и константы многоуровневой карты мироздания Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// Все размеры заданы в световых годах (св. лет) и представляют игровую компрессию масштабов:
/// галактика содержит 40–400 систем в радиусе до 40 галактических юнитов
/// (<see cref="GalacticUnitLy"/> = 5 св. лет), поэтому диаметр галактики ≈ 400 св. лет,
/// местная группа — ≤ 24 тыс. св. лет, скопление — ≤ 360 тыс. св. лет, вселенная — ≤ 5 млн св. лет.
/// </para>
/// <para>
/// Числа подобраны так, чтобы обычный прыжок покрывал окрестности одной звезды, «частичный обман
/// скорости света» — всю галактику, а «взлом физики» — межгалактические расстояния. Значения —
/// единая точка тюнинга для будущих фаз (UI/карта/прыжки).
/// </para>
/// </remarks>
public static class UniverseMapConfig
{
    /// <summary>Количество галактик (совпадает с <see cref="GalaxyGenerator.MaxGalaxyCount"/>).</summary>
    public const int GalaxyCount = GalaxyGenerator.MaxGalaxyCount;

    /// <summary>Количество скоплений галактик на карте.</summary>
    public const int ClusterCount = 6;

    /// <summary>Количество местных групп в одном скоплении.</summary>
    public const int GroupsPerCluster = 2;

    /// <summary>Общее количество местных групп (<see cref="ClusterCount"/> × <see cref="GroupsPerCluster"/>).</summary>
    public const int GroupCount = ClusterCount * GroupsPerCluster;

    /// <summary>Сколько световых лет в одном галактическом юните координат <c>StarSystemData</c>.</summary>
    public const double GalacticUnitLy = 5.0;

    /// <summary>
    /// Радиус галактики на карте, св. лет: максимальный радиус системы 40 юнитов с запасом
    /// на джиттер позиции (до 56 юнитов).
    /// </summary>
    public const double GalaxyRadiusLy = 60.0 * GalacticUnitLy;

    /// <summary>Радиус звезды/системы как узла карты, св. лет.</summary>
    public const double SystemRadiusLy = 0.8;

    /// <summary>Радиус окрестностей звезды (LocalStars), св. лет.</summary>
    public const double LocalStarsRadiusLy = 22.0;

    /// <summary>Количество сгенерированных соседних звёзд в окрестностях одной звезды.</summary>
    public const int LocalStarCount = 12;

    /// <summary>Минимальное расстояние до сгенерированной соседней звезды, св. лет.</summary>
    public const double LocalStarMinDistanceLy = 2.5;

    /// <summary>Максимальная глубина вложенности сгенерированных окрестностей.</summary>
    public const int MaxNeighborhoodDepth = 2;

    /// <summary>Радиус местной группы галактик на карте, св. лет.</summary>
    public const double GroupRadiusLy = 12_000.0;

    /// <summary>Радиус скопления галактик на карте, св. лет.</summary>
    public const double ClusterRadiusLy = 180_000.0;

    /// <summary>Максимальное удаление центра скопления от центра вселенной, св. лет.</summary>
    public const double ClusterSpreadLy = 2_500_000.0;

    /// <summary>Радиус карты вселенной, св. лет.</summary>
    public const double UniverseRadiusLy = 5_000_000.0;

    /// <summary>Размер ячейки сектора для кластеризации звёзд галактики на карте, св. лет.</summary>
    public const double SectorSizeLy = 40.0;

    /// <summary>Радиус поиска каталожных соседей звезды (для запроса <c>GetNeighbors</c>), св. лет.</summary>
    public const double NeighborQueryRadiusLy = 30.0;

    /// <summary>
    /// Игровых секунд на один световой год пути при скорости ровно <c>c</c>.
    /// </summary>
    /// <remarks>
    /// Межзвёздная компрессия времени: 1 св. год при <c>c</c> = 10 игровых секунд. Это отдельная
    /// константа от системной κ (<c>ScaleModelV2.SecondsPerGameSecond</c>), потому что межзвёздный
    /// перелёт — абстракция карты, а не физика орбит внутри системы.
    /// </remarks>
    public const double GameSecondsPerLightYearAtC = 10.0;

    /// <summary>Порог LOD «система»: видимый радиус не больше, св. лет.</summary>
    public const double SystemZoomLy = 1.0;

    /// <summary>Порог LOD «окрестности звезды»: видимый радиус не больше, св. лет.</summary>
    public const double LocalStarsZoomLy = 80.0;

    /// <summary>Порог LOD «галактика»: видимый радиус не больше, св. лет.</summary>
    public const double GalaxyZoomLy = 1_500.0;

    /// <summary>Порог LOD «местная группа»: видимый радиус не больше, св. лет.</summary>
    public const double GroupZoomLy = 60_000.0;

    /// <summary>Порог LOD «скопления»: видимый радиус не больше, св. лет.</summary>
    public const double ClusterZoomLy = 600_000.0;

    /// <summary>Бюджет узлов по умолчанию для выборки видимых узлов карты.</summary>
    public const int MaxVisibleNodes = 512;
}
