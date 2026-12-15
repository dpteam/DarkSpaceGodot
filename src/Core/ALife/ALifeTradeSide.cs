namespace DarkSpace.Core.ALife;

/// <summary>Сторона сделки игрока со станцией.</summary>
public enum ALifeTradeSide
{
    /// <summary>Игрок покупает у станции: запас уменьшается, давление цены растёт.</summary>
    Buy = 0,

    /// <summary>Игрок продаёт станции: запас увеличивается (до StockCap), давление цены падает.</summary>
    Sell = 1,
}
