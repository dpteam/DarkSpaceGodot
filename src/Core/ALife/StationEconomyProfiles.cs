using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Производственно-потребительские профили станций по типу экономики (Phase 0).
/// </summary>
/// <remarks>
/// <para>
/// Профиль задаёт небольшое смещение равновесного спроса <see cref="GetDemandBiasPermille"/>
/// относительно нейтральных 1000 permille для каждого из 17 базовых товаров QQ23:
/// произведённые товары имеют спрос ниже равновесия (−80), потребляемые — выше (+80).
/// Это создаёт медленное «дыхание» цены вокруг базовой формулы QQ23 в пределах
/// <see cref="ALifeConfig.MinPriceModifierPermille"/>…<see cref="ALifeConfig.MaxPriceModifierPermille"/>.
/// </para>
/// <para>
/// В момент материализации клетки спрос равен 1000, запас равен базовому запасу QQ23, поэтому
/// стартовая цена покупки совпадает с legacy <see cref="StationMarket"/>; профиль начинает
/// влиять только на последующих шагах.
/// </para>
/// </remarks>
public static class StationEconomyProfiles
{
    /// <summary>Нейтральное смещение спроса, permille.</summary>
    public const int NeutralDemandBiasPermille = 0;

    /// <summary>Смещение равновесного спроса для произведённого станцией товара, permille.</summary>
    public const int ProducedDemandBiasPermille = -80;

    /// <summary>Смещение равновесного спроса для потребляемого станцией товара, permille.</summary>
    public const int ConsumedDemandBiasPermille = 80;

    private const int EconomyTypeCount = 6;
    private const int FestivalFoodBias = 300;
    private const int FestivalDrinksBias = 400;
    private const int FestivalLuxuriesBias = 350;
    private const int FestivalRareBias = 250;
    private const int FestivalXenoBias = 150;

    private static readonly int[][] DemandBiasTable = BuildTable();

    /// <summary>Возвращает смещение равновесного спроса для товара на станции данного типа экономики.</summary>
    /// <param name="economy">Тип экономики.</param>
    /// <param name="commodityId">Идентификатор товара (0..<see cref="CommodityCatalog.Count"/>-1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип экономики или товар вне диапазона.</exception>
    public static int GetDemandBiasPermille(EconomyType economy, int commodityId)
    {
        ValidateCommodity(commodityId);
        int economyIndex = (int)economy;
        if (economyIndex < 0 || economyIndex >= EconomyTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(economy), economy, "Неизвестный тип экономики.");
        }

        return DemandBiasTable[economyIndex][commodityId];
    }

    /// <summary>Равновесный спрос (1000 + смещение профиля), permille.</summary>
    public static int GetEquilibriumDemandPermille(EconomyType economy, int commodityId)
        => 1000 + GetDemandBiasPermille(economy, commodityId);

    /// <summary>Является ли товар произведённым для данного типа экономики (смещение отрицательное).</summary>
    public static bool IsProduced(EconomyType economy, int commodityId)
        => GetDemandBiasPermille(economy, commodityId) < NeutralDemandBiasPermille;

    /// <summary>Является ли товар потребляемым для данного типа экономики (смещение положительное).</summary>
    public static bool IsConsumed(EconomyType economy, int commodityId)
        => GetDemandBiasPermille(economy, commodityId) > NeutralDemandBiasPermille;

    /// <summary>Добавка к равновесному спросу от флагов станции (stub: фестиваль).</summary>
    /// <param name="flags">Флаги станции.</param>
    /// <param name="commodityId">Идентификатор товара.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если товар вне диапазона.</exception>
    public static int GetFlagDemandBiasPermille(StationFlags flags, int commodityId)
    {
        ValidateCommodity(commodityId);
        if ((flags & StationFlags.Festival) == 0)
        {
            return 0;
        }

        return commodityId switch
        {
            0 => FestivalFoodBias,
            4 => FestivalDrinksBias,
            5 => FestivalLuxuriesBias,
            6 => FestivalRareBias,
            16 => FestivalXenoBias,
            _ => 0,
        };
    }

    private static int[][] BuildTable()
    {
        int count = CommodityCatalog.Count;
        var table = new int[EconomyTypeCount][];
        for (int i = 0; i < EconomyTypeCount; i++)
        {
            table[i] = new int[count];
        }

        // EconomyType: Agricultural=0, Industrial=1, Technocratic=2, Religious=3, Military=4, Pirate=5.
        Apply(table, EconomyType.Agricultural,
            produced: new[] { 0, 1, 4, 11 },
            consumed: new[] { 5, 7, 8, 10 });
        Apply(table, EconomyType.Industrial,
            produced: new[] { 3, 7, 8, 9 },
            consumed: new[] { 0, 2, 4, 12 });
        Apply(table, EconomyType.Technocratic,
            produced: new[] { 2, 3, 7, 15 },
            consumed: new[] { 0, 1, 4, 5 });
        Apply(table, EconomyType.Religious,
            produced: new[] { 4, 11, 15, 16 },
            consumed: new[] { 5, 7, 10, 14 });
        Apply(table, EconomyType.Military,
            produced: new[] { 8, 9, 10, 13 },
            consumed: new[] { 0, 1, 2, 4 });
        Apply(table, EconomyType.Pirate,
            produced: new[] { 2, 6, 10, 14 },
            consumed: new[] { 0, 4, 7, 8 });
        return table;
    }

    private static void Apply(int[][] table, EconomyType economy, int[] produced, int[] consumed)
    {
        int[] row = table[(int)economy];
        foreach (int id in produced)
        {
            row[id] = ProducedDemandBiasPermille;
        }

        foreach (int id in consumed)
        {
            row[id] = ConsumedDemandBiasPermille;
        }
    }

    private static void ValidateCommodity(int commodityId)
    {
        if (commodityId < 0 || commodityId >= CommodityCatalog.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(commodityId), commodityId, "Нет товара с таким id.");
        }
    }
}
