using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Статическая схема отсеков корабля для распространения бедствий.
/// </summary>
/// <remarks>
/// Линейная схема: мостик — кубрик — шлюз — трюм — реактор — двигатель.
/// Соседство используется для распространения пожара, утечки давления и тепла.
/// </remarks>
public static class ShipLayout
{
    private static readonly ShipCompartmentKind[] AllKindArray =
    {
        ShipCompartmentKind.Bridge,
        ShipCompartmentKind.Reactor,
        ShipCompartmentKind.Engine,
        ShipCompartmentKind.Airlock,
        ShipCompartmentKind.Quarters,
        ShipCompartmentKind.Hold,
    };

    private static readonly ShipCompartmentKind[] Empty = Array.Empty<ShipCompartmentKind>();

    private static readonly ShipCompartmentKind[] BridgeNeighbors = { ShipCompartmentKind.Quarters };
    private static readonly ShipCompartmentKind[] ReactorNeighbors = { ShipCompartmentKind.Hold, ShipCompartmentKind.Engine };
    private static readonly ShipCompartmentKind[] EngineNeighbors = { ShipCompartmentKind.Reactor };
    private static readonly ShipCompartmentKind[] AirlockNeighbors = { ShipCompartmentKind.Quarters, ShipCompartmentKind.Hold };
    private static readonly ShipCompartmentKind[] QuartersNeighbors = { ShipCompartmentKind.Bridge, ShipCompartmentKind.Airlock };
    private static readonly ShipCompartmentKind[] HoldNeighbors = { ShipCompartmentKind.Airlock, ShipCompartmentKind.Reactor };

    /// <summary>Все отсеки в стабильном порядке (порядок совпадает с <see cref="ShipCompartmentKind"/>).</summary>
    public static IReadOnlyList<ShipCompartmentKind> AllKinds { get; } = Array.AsReadOnly(AllKindArray);

    /// <summary>Количество отсеков в схеме корабля.</summary>
    public const int CompartmentCount = 6;

    /// <summary>Проверяет, что значение является допустимым отсеком.</summary>
    /// <param name="kind">Проверяемое значение.</param>
    public static bool IsValid(ShipCompartmentKind kind)
        => (int)kind >= 0 && (int)kind < CompartmentCount;

    /// <summary>Возвращает соседние отсеки в стабильном порядке; для неизвестного отсека — пустой список.</summary>
    /// <param name="kind">Отсек.</param>
    public static IReadOnlyList<ShipCompartmentKind> GetAdjacent(ShipCompartmentKind kind) => kind switch
    {
        ShipCompartmentKind.Bridge => BridgeNeighbors,
        ShipCompartmentKind.Reactor => ReactorNeighbors,
        ShipCompartmentKind.Engine => EngineNeighbors,
        ShipCompartmentKind.Airlock => AirlockNeighbors,
        ShipCompartmentKind.Quarters => QuartersNeighbors,
        ShipCompartmentKind.Hold => HoldNeighbors,
        _ => Empty,
    };

    /// <summary>Проверяет, являются ли два отсека соседними.</summary>
    /// <param name="a">Первый отсек.</param>
    /// <param name="b">Второй отсек.</param>
    public static bool AreAdjacent(ShipCompartmentKind a, ShipCompartmentKind b)
    {
        IReadOnlyList<ShipCompartmentKind> neighbors = GetAdjacent(a);
        for (int i = 0; i < neighbors.Count; i++)
        {
            if (neighbors[i] == b)
            {
                return true;
            }
        }

        return false;
    }
}
