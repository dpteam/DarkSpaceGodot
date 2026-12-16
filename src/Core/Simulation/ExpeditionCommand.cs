namespace DarkSpace.Core.Simulation;

/// <summary>Действие участника вылазки с кораблём, точкой добычи или снаряжением.</summary>
public enum ExpeditionAction
{
    /// <summary>Выйти из корабля после посадки.</summary>
    ExitShip,

    /// <summary>Вернуться в корабль у входа.</summary>
    BoardShip,

    /// <summary>Добыть ресурс в указанной точке участка.</summary>
    Collect,

    /// <summary>Использовать предмет из личного слота.</summary>
    Use,

    /// <summary>Активировать быстрый слот.</summary>
    QuickUse,

    /// <summary>Назначить предмет в быстрый слот.</summary>
    BindQuick,

    /// <summary>Перенести предметы из рюкзака в трюм.</summary>
    Stow,

    /// <summary>Перенести предметы из трюма в рюкзак.</summary>
    Retrieve,

    /// <summary>Продать добычу на станции.</summary>
    Sell,

    /// <summary>Изготовить предмет по рецепту.</summary>
    Craft,
}

/// <summary>Запрос на действие в вылазке. Доступность и результат определяет симуляция.</summary>
/// <param name="PlayerId">Идентификатор отправителя.</param>
/// <param name="Sequence">Порядковый номер команды отправителя.</param>
/// <param name="Action">Действие со снаряжением или на поверхности.</param>
/// <param name="Index">Индекс слота, точки добычи или рецепта в зависимости от действия.</param>
/// <param name="Amount">Количество предметов или номер быстрого слота для назначения.</param>
public sealed record ExpeditionCommand(
    int PlayerId,
    long Sequence,
    ExpeditionAction Action,
    int Index = 0,
    int Amount = 0) : IGameCommand
{
    /// <summary>Дискриминатор команды для сетевого протокола.</summary>
    public CommandType Type => CommandType.Expedition;
}
