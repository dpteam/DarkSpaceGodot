using DarkSpace.Core.Data;

namespace DarkSpace.Core.Simulation.Missions;

/// <summary>
/// Детерминированное предложение контракта на доске станции (data-only запись снимка).
/// </summary>
/// <param name="OfferIndex">Абсолютный индекс предложения (курсор доски + слот); передаётся в <c>AcceptMissionCommand</c>.</param>
/// <param name="Type">Тип контракта.</param>
/// <param name="Title">Короткий заголовок контракта для UI.</param>
/// <param name="Summary">Брифинг с описанием планеты, товара и чёрным юмором.</param>
/// <param name="TargetBodyIndex">Индекс планеты-цели в текущей системе.</param>
/// <param name="TargetPlanetName">Имя планеты-цели.</param>
/// <param name="CommodityId">Идентификатор товара для доставки/снабжения; -1 для разведки.</param>
/// <param name="Quantity">Количество товара; 0 для разведки.</param>
/// <param name="RewardCredits">Награда в кредитах при сдаче контракта на станции.</param>
/// <param name="RewardReputation">Прибавка репутации у фракции заказчика.</param>
/// <param name="DeadlineSeconds">Срок выполнения с момента принятия, игровые секунды (см. <see cref="MissionGenerator.DeadlineFor"/>).</param>
/// <param name="HoldSeconds">Время удержания в зоне сканирования для разведки; 0 для остальных типов.</param>
/// <param name="Faction">Фракция-заказчик (репутация меняется у неё).</param>
public sealed record MissionOffer(
    int OfferIndex,
    MissionType Type,
    string Title,
    string Summary,
    int TargetBodyIndex,
    string TargetPlanetName,
    int CommodityId,
    int Quantity,
    int RewardCredits,
    int RewardReputation,
    double DeadlineSeconds,
    double HoldSeconds,
    FactionType Faction);
