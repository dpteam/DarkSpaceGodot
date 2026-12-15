namespace DarkSpace.Core.Simulation;

/// <summary>Тип выбранной цели для автонавигации и «Каскадёра».</summary>
public enum NavigationTargetKind
{
    /// <summary>Цель не выбрана.</summary>
    None = 0,

    /// <summary>Цель — планета текущей системы (<see cref="NavigationTargetKind"/> хранит её индекс в снимке).</summary>
    Body = 1,

    /// <summary>Цель — космическая станция текущей системы.</summary>
    Station = 2,
}
