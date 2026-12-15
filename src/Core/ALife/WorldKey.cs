using System;
using System.Globalization;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Ключ звёздной системы — единица владения A-Life («клетка»).
/// </summary>
/// <param name="GalaxyIndex">Индекс галактики (0..255).</param>
/// <param name="SystemIndex">Индекс системы внутри галактики.</param>
public readonly record struct SystemKey(int GalaxyIndex, int SystemIndex) : IComparable<SystemKey>
{
    /// <summary>Упаковывает ключ в 64-битное значение: старшие 32 бита — галактика, младшие — система.</summary>
    public ulong Pack() => ((ulong)(uint)GalaxyIndex << 32) | (uint)SystemIndex;

    /// <summary>Распаковывает ключ, полученный из <see cref="Pack"/>.</summary>
    /// <param name="packed">Упакованное значение.</param>
    public static SystemKey Unpack(ulong packed)
        => new((int)(uint)(packed >> 32), (int)(uint)(packed & 0xFFFF_FFFFUL));

    /// <summary>Лексикографическое сравнение по галактике, затем по системе.</summary>
    public int CompareTo(SystemKey other)
    {
        int galaxy = GalaxyIndex.CompareTo(other.GalaxyIndex);
        return galaxy != 0 ? galaxy : SystemIndex.CompareTo(other.SystemIndex);
    }

    /// <summary>Строковое представление вида <c>galaxy:system</c> (инвариантная культура).</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{GalaxyIndex}:{SystemIndex}");
}

/// <summary>
/// Ключ станции внутри системы (задел на несколько станций, в Phase 0 индекс всегда 0).
/// </summary>
/// <param name="System">Система, в которой находится станция.</param>
/// <param name="StationIndex">Индекс станции внутри системы.</param>
public readonly record struct StationKey(SystemKey System, int StationIndex = 0) : IComparable<StationKey>
{
    /// <summary>Сравнивает станции по системе, затем по индексу станции.</summary>
    public int CompareTo(StationKey other)
    {
        int system = System.CompareTo(other.System);
        return system != 0 ? system : StationIndex.CompareTo(other.StationIndex);
    }

    /// <summary>Строковое представление вида <c>galaxy:system:station</c> (инвариантная культура).</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{System.GalaxyIndex}:{System.SystemIndex}:{StationIndex}");
}
