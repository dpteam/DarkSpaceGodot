using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Ключ детерминированной витрины верфи: мировой сид, система, сид станции и номер обновления.
/// </summary>
/// <remarks>
/// <para>
/// Одинаковый ключ всегда даёт одинаковый каталог кораблей и одинаковые цены — на этом построены
/// сохранения и будущая сетевая синхронизация. Обновление витрины — это увеличение
/// <see cref="RefreshIndex"/>: новый номер даёт новый детерминированный набор предложений.
/// </para>
/// <para>Модуль не обращается к системным часам, случайности рантайма и слою движка.</para>
/// </remarks>
/// <param name="WorldSeed">Мировой сид вселенной.</param>
/// <param name="SystemIndex">Индекс звёздной системы станции.</param>
/// <param name="StationSeed">Сид станции (обычно производный от мирового сида и названия станции).</param>
/// <param name="RefreshIndex">Номер обновления витрины (0 — первичный ассортимент).</param>
public readonly record struct ShipMarketKey(
    ulong WorldSeed,
    int SystemIndex,
    ulong StationSeed,
    int RefreshIndex)
{
    /// <summary>Создаёт ключ витрины, нормализуя отрицательные индексы в ноль.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы станции.</param>
    /// <param name="stationSeed">Сид станции.</param>
    /// <param name="refreshIndex">Номер обновления витрины.</param>
    public static ShipMarketKey Create(ulong worldSeed, int systemIndex, ulong stationSeed, int refreshIndex)
        => new(worldSeed, Math.Max(0, systemIndex), stationSeed, Math.Max(0, refreshIndex));

    /// <summary>
    /// Создаёт ключ витрины для станции по её названию: сид станции выводится из мирового сида,
    /// названия и индекса системы, поэтому витрина совпадает у всех, кто пришёл на ту же станцию.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы станции.</param>
    /// <param name="stationName">Название станции (может быть пустым — тогда берётся только система).</param>
    /// <param name="refreshIndex">Номер обновления витрины.</param>
    public static ShipMarketKey ForStation(
        ulong worldSeed,
        int systemIndex,
        string? stationName,
        int refreshIndex)
    {
        int system = Math.Max(0, systemIndex);
        string name = string.IsNullOrWhiteSpace(stationName) ? "station" : stationName.Trim();
        ulong stationSeed = SeedHelper.Combine(worldSeed, name, unchecked((ulong)(uint)system));
        return Create(worldSeed, system, stationSeed, refreshIndex);
    }

    /// <summary>Корневой сид витрины (без номера предложения).</summary>
    public ulong RootSeed()
        => SeedHelper.Combine(WorldSeed, StationSeed, unchecked((ulong)(uint)SystemIndex), unchecked((ulong)(uint)RefreshIndex));

    /// <summary>Сид конкретного предложения: один и тот же для одной и той же позиции витрины.</summary>
    /// <param name="offerIndex">Индекс предложения в витрине.</param>
    public ulong OfferSeed(int offerIndex)
        => SeedHelper.Combine(
            RootSeed(),
            SeedHelper.FromString("ship-market-offer"),
            unchecked((ulong)(uint)Math.Max(0, offerIndex)));
}
