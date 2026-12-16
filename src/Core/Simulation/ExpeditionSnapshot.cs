using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Simulation;

/// <summary>Снимок контейнера с сохранением индексов пустых слотов и массами в кг.</summary>
public sealed record ContainerSnapshot(IReadOnlyList<ItemStack?> Slots, double WeightKg, double MaxWeightKg)
{
    internal static ContainerSnapshot From(ItemContainer container) =>
        new(Array.AsReadOnly(container.CloneSlots()), container.WeightKg, container.MaxWeightKg);
}

/// <summary>Показания скафандра в конце тика. Кислород в секундах, температура в °C.</summary>
public sealed record SurvivalSnapshot(
    double Health, double OxygenSeconds, double MaxOxygenSeconds, double SuitEnergy, double MaxSuitEnergy,
    double RadiationDose, double BodyTemperatureC, bool AirConverterActive, bool SuitSealed,
    int EvacuationCount, SurvivalDeathCause LastDeathCause)
{
    internal static SurvivalSnapshot From(SurvivalState suit) => new(
        suit.Health, suit.OxygenSeconds, suit.MaxOxygenSeconds, suit.SuitEnergy, suit.MaxSuitEnergy,
        suit.RadiationDose, suit.BodyTemperatureC, suit.AirConverterActive, suit.SuitSealed,
        suit.EvacuationCount, suit.LastDeathCause);
}

/// <summary>Положение пилота на участке (м), движение (м/с) и курс модели (радианы).</summary>
public readonly record struct WalkerSnapshot(
    double X, double Y, double Z, double FacingYaw, double HorizontalSpeed, double VelocityY, bool Grounded);

/// <summary>Общее снаряжение экипажа и состояние активной вылазки.</summary>
/// <param name="Personal">Личные слоты пилота.</param>
/// <param name="ShipHold">Склад сырья корабля отдельно от торгового трюма.</param>
/// <param name="QuickSlots">Индексы слотов рюкзака для клавиш 1–4 или −1.</param>
/// <param name="ActiveToolSlot">Индекс мультитула в рюкзаке или −1.</param>
/// <param name="ActiveToolMode">Последний режим инструмента.</param>
/// <param name="Survival">Состояние скафандра.</param>
/// <param name="Outside">Идёт прогулка вне корабля.</param>
/// <param name="Walker">Поза пилота на поверхности, иначе нули.</param>
/// <param name="Environment">Среда во время прогулки.</param>
/// <param name="CollectedMask">Бит i соответствует добытой точке i текущей площадки.</param>
/// <param name="Revision">Монотонная версия снаряжения для контрольных точек.</param>
public sealed record ExpeditionSnapshot(
    ContainerSnapshot Personal,
    ContainerSnapshot ShipHold,
    IReadOnlyList<int> QuickSlots,
    int ActiveToolSlot,
    ToolMode ActiveToolMode,
    SurvivalSnapshot Survival,
    bool Outside,
    WalkerSnapshot Walker,
    EnvironmentProfile? Environment,
    ulong CollectedMask,
    long Revision)
{
    internal static ExpeditionSnapshot Starter { get; } = new Expedition(null).Capture();
}
