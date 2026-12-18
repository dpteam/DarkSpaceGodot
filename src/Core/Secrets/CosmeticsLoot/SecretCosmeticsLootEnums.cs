namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>
/// Тип места в мире, где лежит фрагмент секретной находки: руины, затонувший корабль, пиратский
/// тайник, планета-сирота или аномалия, секрет поселения.
/// </summary>
public enum SecretCosmeticsLootSiteKind
{
    /// <summary>Руины на поверхности или в поясе обломков.</summary>
    Ruins = 0,

    /// <summary>Затонувший или дрейфующий без экипажа корабль.</summary>
    DerelictShip = 1,

    /// <summary>Пиратский тайник в системе или на теле.</summary>
    PirateCache = 2,

    /// <summary>Планета-сирота (планемо) или аномалия в космосе/на поверхности.</summary>
    PlanemoAnomaly = 3,

    /// <summary>Секрет поселения: тайник под станцией, шахтой или жилым блоком.</summary>
    SettlementSecret = 4,
}

/// <summary>
/// Исход попытки забрать фрагмент или находку из места мира.
/// </summary>
public enum SecretCosmeticsLootDiscoveryKind
{
    /// <summary>В месте пусто: фрагментов и находок нет.</summary>
    Nothing = 0,

    /// <summary>Найден очередной фрагмент; предмет ещё не собран.</summary>
    Fragment = 1,

    /// <summary>Собран последний фрагмент: предмет впервые добавлен в коллекцию.</summary>
    Acquired = 2,

    /// <summary>Предмет уже был в коллекции: начислены осколки (дубликат).</summary>
    Duplicate = 3,

    /// <summary>Место уже обыскано: повторно ничего не выдаётся.</summary>
    AlreadyLooted = 4,

    /// <summary>Журнал находок привязан к другому мировому сиду.</summary>
    WrongWorld = 5,

    /// <summary>Индекс системы, тела или места вне допустимых границ.</summary>
    OutOfBounds = 6,
}
