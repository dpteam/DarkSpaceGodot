namespace DarkSpace.Core.ShipMarket;

/// <summary>Состояние корпуса выставленного на продажу корабля.</summary>
public enum ShipOfferCondition
{
    /// <summary>Хлам: держится на честном слове и изоленте.</summary>
    Wreck,

    /// <summary>Уставший: летает, но требует внимания.</summary>
    Worn,

    /// <summary>Рабочий: обычный износ смен.</summary>
    Used,

    /// <summary>Восстановленный: прошёл ремонт в доке.</summary>
    Rebuilt,

    /// <summary>С иглы: почти новый корпус без износа.</summary>
    Pristine,
}

/// <summary>Редкость предложения на верфи (влияет на состояние и цену).</summary>
public enum ShipOfferRarity
{
    /// <summary>Обычное предложение.</summary>
    Common,

    /// <summary>Нечастое предложение.</summary>
    Uncommon,

    /// <summary>Редкое предложение.</summary>
    Rare,

    /// <summary>Экзотическое предложение.</summary>
    Exotic,
}

/// <summary>Код отказа операции верфи/гаража.</summary>
public enum ShipMarketIssueCode
{
    /// <summary>Операция успешна.</summary>
    None,

    /// <summary>Предложение с таким индексом отсутствует в витрине.</summary>
    UnknownOffer,

    /// <summary>Недостаточно кредитов на счёте верфи.</summary>
    InsufficientCredits,

    /// <summary>Гараж заполнен, новый корабль не помещается.</summary>
    GarageFull,

    /// <summary>Корабль с таким идентификатором не найден в гараже.</summary>
    UnknownShip,

    /// <summary>Это предложение уже куплено и находится в гараже.</summary>
    AlreadyOwned,

    /// <summary>Корабль уже выбран как активный.</summary>
    AlreadySelected,

    /// <summary>Корабль не требует ремонта (корпус целый).</summary>
    AlreadyPristine,

    /// <summary>Некорректный аргумент операции.</summary>
    InvalidArgument,

    /// <summary>Сборка не прошла валидацию редактора кораблей.</summary>
    InvalidBuild,

    /// <summary>Данные витрины или сохранения повреждены.</summary>
    InvalidData,
}
