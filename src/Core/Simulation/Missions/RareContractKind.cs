namespace DarkSpace.Core.Simulation.Missions;

/// <summary>
/// Редкая контракт-обёртка поверх базового типа контракта «Смена».
/// </summary>
/// <remarks>
/// Обёртка не меняет схему <see cref="MissionOffer"/> и <see cref="SimulationSnapshot"/>:
/// она распознаётся по особому заголовку предложения и даёт детерминированные тексты,
/// уведомления и модификатор выплаты при сдаче.
/// </remarks>
public enum RareContractKind
{
    /// <summary>Обычный контракт без редкой обёртки.</summary>
    None = 0,

    /// <summary>«Проклятый тостер»: доставка с проклятым прибором на борту.</summary>
    CursedToaster = 1,

    /// <summary>«Торт особой важности»: срочная и хрупкая доставка с бонусом за скорость.</summary>
    SpecialCake = 2,

    /// <summary>«Товарищ по грузу»: говорящий сопровождающий груз с репликами и чаевыми/вычетом.</summary>
    CargoCompanion = 3,
}
