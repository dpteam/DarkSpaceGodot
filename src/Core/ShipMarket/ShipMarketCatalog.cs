using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Shipyard;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Предложение верфи: готовая сборка корабля с состоянием, редкостью и ценой.
/// </summary>
/// <remarks>
/// Оффер — чистое значение: строится детерминированно из <see cref="ShipMarketKey"/> и индекса
/// позиции (<see cref="ShipMarketGenerator"/>), не хранит ссылок на изменяемые сборки. Для редактора
/// используйте <see cref="ToBuild"/> — он возвращает независимую копию сборки.
/// </remarks>
public sealed record ShipOffer
{
    /// <summary>Индекс предложения в витрине (0..<see cref="ShipMarketGenerator.MaxOfferCount"/>−1).</summary>
    public required int OfferIndex { get; init; }

    /// <summary>Стабильный идентификатор предложения (используется как id купленного корабля).</summary>
    public required string ShipId { get; init; }

    /// <summary>Название корабля от генератора.</summary>
    public required string Name { get; init; }

    /// <summary>Бортовой номер вида «ДС-4712».</summary>
    public required string RegistryCode { get; init; }

    /// <summary>Класс корабля (из корпуса).</summary>
    public required ShipType ShipClass { get; init; }

    /// <summary>Идентификатор корпуса.</summary>
    public required string HullId { get; init; }

    /// <summary>Идентификатор кабины.</summary>
    public required string CabinId { get; init; }

    /// <summary>Идентификатор двигателя.</summary>
    public required string EngineId { get; init; }

    /// <summary>Идентификатор крыльев.</summary>
    public required string WingsId { get; init; }

    /// <summary>Идентификаторы навесных модулей в порядке слотов.</summary>
    public required IReadOnlyList<string> UtilityIds { get; init; }

    /// <summary>Схема окраски: палитра, три индекса цветов и эмблема-глиф.</summary>
    public required PaintScheme Paint { get; init; }

    /// <summary>Прочность корпуса предложения 0..100.</summary>
    public required double ConditionPercent { get; init; }

    /// <summary>Редкость предложения.</summary>
    public required ShipOfferRarity Rarity { get; init; }

    /// <summary>Цена предложения, кредиты (уже с учётом состояния, редкости и рынка станции).</summary>
    public required double PriceCredits { get; init; }

    /// <summary>Производные ТТХ предложения (тот же расчёт, что в редакторе кораблей).</summary>
    public required ShipDerivedStats Stats { get; init; }

    /// <summary>Короткая строка-зазывалка витрины.</summary>
    public string Pitch { get; init; } = string.Empty;

    /// <summary>Категория состояния корпуса по проценту прочности.</summary>
    public ShipOfferCondition Condition => ShipMarketNames.ConditionFor(ConditionPercent);

    /// <summary>Русское название класса корабля.</summary>
    public string ClassName => ShipMarketNames.ClassName(ShipClass);

    /// <summary>Цена ремонта корпуса до 100 % при текущем состоянии.</summary>
    public double RepairPriceCredits => ShipMarketPricing.ComputeRepairPrice(Stats, ConditionPercent);

    /// <summary>
    /// Возвращает независимую сборку корабля для редактора/гаража.
    /// </summary>
    /// <param name="name">Новое название сборки; <see langword="null"/> — название предложения.</param>
    public ShipBuild ToBuild(string? name = null)
    {
        var build = new ShipBuild
        {
            Name = string.IsNullOrWhiteSpace(name) ? Name : name!.Trim(),
            HullId = HullId,
            CabinId = CabinId,
            EngineId = EngineId,
            WingsId = WingsId,
            Paint = Paint,
            HullConditionPercent = ConditionPercent,
        };
        for (int i = 0; i < UtilityIds.Count; i++)
        {
            build.UtilsMutable.Add(UtilityIds[i]);
        }

        return build;
    }
}

/// <summary>Детерминированная витрина верфи: ключ и упорядоченный список предложений.</summary>
/// <param name="Key">Ключ витрины (сид мира, система, станция, номер обновления).</param>
/// <param name="Offers">Предложения в порядке отображения.</param>
public sealed record ShipMarketCatalog(ShipMarketKey Key, IReadOnlyList<ShipOffer> Offers)
{
    /// <summary>Пустая витрина для указанного ключа.</summary>
    /// <param name="key">Ключ витрины.</param>
    public static ShipMarketCatalog Empty(ShipMarketKey key) => new(key, Array.Empty<ShipOffer>());

    /// <summary>Число предложений в витрине.</summary>
    public int Count => Offers.Count;

    /// <summary>Находит предложение по индексу позиции (не по порядковому месту в списке).</summary>
    /// <param name="offerIndex">Индекс предложения.</param>
    public ShipOffer? Find(int offerIndex)
    {
        for (int i = 0; i < Offers.Count; i++)
        {
            if (Offers[i].OfferIndex == offerIndex)
            {
                return Offers[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает предложение по порядковому месту в списке или <see langword="null"/>.</summary>
    /// <param name="position">Позиция в списке (0..<see cref="Count"/>−1).</param>
    public ShipOffer? At(int position)
        => position >= 0 && position < Offers.Count ? Offers[position] : null;
}
