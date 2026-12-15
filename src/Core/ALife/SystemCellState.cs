using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>Флаги состояния станции (stub Phase 0: фестиваль, забастовка, дефицит).</summary>
[Flags]
public enum StationFlags
{
    /// <summary>Обычное состояние.</summary>
    None = 0,

    /// <summary>Фестиваль: повышенный спрос на еду/напитки/роскошь.</summary>
    Festival = 1,

    /// <summary>Забастовка: пополнение запасов станции заморожено.</summary>
    Strike = 2,

    /// <summary>Дефицит: хотя бы один товар ниже порога цели.</summary>
    Shortage = 4,
}

/// <summary>
/// Экономическое состояние станции клетки (базовые 17 товаров QQ23).
/// </summary>
/// <remarks>
/// Массивы имеют длину <see cref="CommodityCount"/>; все значения целочисленные.
/// <see cref="BaseTarget"/> и <see cref="BaseFluctuation"/> — статические величины из сида системы,
/// <see cref="Stock"/>, <see cref="DemandPermille"/>, <see cref="TradeBiasPermille"/> и
/// <see cref="EventBiasPermille"/> — изменяемое состояние.
/// </remarks>
public sealed class StationState
{
    /// <summary>Число товаров в каталоге QQ23.</summary>
    public static int CommodityCount => CommodityCatalog.Count;

    /// <summary>Уровень экономики 0..7 (как в <see cref="StationMarket.EconomyLevel"/>).</summary>
    public int EconomyLevel { get; set; }

    /// <summary>Базовый целевой запас из QQ23 (без спроса/событий), единицы товара.</summary>
    public int[] BaseTarget { get; set; } = Array.Empty<int>();

    /// <summary>Базовая флуктуация цены QQ23 (−2..+2), кредиты.</summary>
    public int[] BaseFluctuation { get; set; } = Array.Empty<int>();

    /// <summary>Текущий запас, единицы товара (0..StockCap).</summary>
    public int[] Stock { get; set; } = Array.Empty<int>();

    /// <summary>Давление/множитель спроса, permille (1000 = нейтрально).</summary>
    public int[] DemandPermille { get; set; } = Array.Empty<int>();

    /// <summary>Давление сделок игрока на цену, permille (затухает со временем).</summary>
    public int[] TradeBiasPermille { get; set; } = Array.Empty<int>();

    /// <summary>Прямой событийный модификатор цены, permille (резерв Phase 2; в Phase 0 = 0).</summary>
    public int[] EventBiasPermille { get; set; } = Array.Empty<int>();

    /// <summary>Создаёт пустые массивы длины каталога (для последующего заполнения из сида).</summary>
    public static StationState CreateEmpty()
    {
        int count = CommodityCount;
        return new StationState
        {
            BaseTarget = new int[count],
            BaseFluctuation = new int[count],
            Stock = new int[count],
            DemandPermille = new int[count],
            TradeBiasPermille = new int[count],
            EventBiasPermille = new int[count],
        };
    }
}

/// <summary>
/// Состояние клетки звёздной системы (LOD-единица владения A-Life).
/// </summary>
/// <remarks>
/// Клетка независима от других клеток: её шаги зависят только от собственного состояния,
/// статических данных системы и stateless-хешей от корневого сида и ключа.
/// </remarks>
public sealed class SystemCellState
{
    /// <summary>Ключ системы.</summary>
    public SystemKey Key { get; init; }

    /// <summary>Процедурное имя системы (из генератора).</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Есть ли в системе станция.</summary>
    public bool HasStation { get; set; }

    /// <summary>Тип экономики системы.</summary>
    public EconomyType Economy { get; set; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType ControllingFaction { get; set; }

    /// <summary>Экономическое состояние станции или <see langword="null"/>, если станции нет.</summary>
    public StationState? Station { get; set; }

    /// <summary>Безопасность 0..1000 permille.</summary>
    public int SecurityPermille { get; set; }

    /// <summary>Пиратская активность 0..1000 permille.</summary>
    public int PirateHeatPermille { get; set; }

    /// <summary>Настроение/счастье населения 0..1000 permille.</summary>
    public int HappinessPermille { get; set; }

    /// <summary>Процветание 0..1000 permille.</summary>
    public int ProsperityPermille { get; set; }

    /// <summary>Население, условные единицы.</summary>
    public int Population { get; set; }

    /// <summary>Флаги станции (stub событий Phase 0).</summary>
    public StationFlags Flags { get; set; }

    /// <summary>Базовая безопасность из сида (цель медленного возврата), permille.</summary>
    public int BaseSecurityPermille { get; set; }

    /// <summary>Базовое настроение из сида, permille.</summary>
    public int BaseHappinessPermille { get; set; }

    /// <summary>Базовое процветание из сида, permille.</summary>
    public int BaseProsperityPermille { get; set; }

    /// <summary>Игровая секунда, до которой клетка уже просчитана.</summary>
    public long LastEvaluatedSecond { get; set; }

    /// <summary>Игровая секунда последнего визита/пробуждения.</summary>
    public long LastVisitedSecond { get; set; }

    /// <summary>Якорная ли клетка (сохраняется и помнится миром).</summary>
    public bool Anchored { get; set; }

    /// <summary>Бодрствует ли клетка (обновляется в Advance).</summary>
    public bool Active { get; set; }

    /// <summary>Счётчик шагов экономики с последнего социального обновления.</summary>
    public int SocialStepCounter { get; set; }

    /// <summary>Номер локальных экономических суток (эпоха бросков колоды событий).</summary>
    public int LocalDay { get; set; }

    /// <summary>Счётчик созданных клеткой новостей (входит в детерминированный NewsId).</summary>
    public int NewsCount { get; set; }
}
