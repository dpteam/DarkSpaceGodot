namespace DarkSpace.Core.Encounters;

/// <summary>Тип встречи или сигнала бедствия в системе.</summary>
public enum EncounterKind
{
    /// <summary>Корабль-призрак «Утренняя Звезда».</summary>
    GhostShip = 0,

    /// <summary>SOS-сигнал с повреждённого корабля.</summary>
    DistressSignal = 1,

    /// <summary>Пропавший корабль или его обломки.</summary>
    MissingShip = 2,

    /// <summary>Миграция фауны: косяк космических существ.</summary>
    FaunaMigration = 3,

    /// <summary>Пилигримы «Прихода».</summary>
    Pilgrims = 4,

    /// <summary>Контрабандисты Синдиката Пустоты.</summary>
    Smugglers = 5,

    /// <summary>Патруль Ордена Хранителей и инспекция.</summary>
    Patrol = 6,

    /// <summary>Торговый караван с буксиром.</summary>
    Caravan = 7,

    /// <summary>Странный зонд неизвестного происхождения.</summary>
    StrangeProbe = 8,
}

/// <summary>Редкость типа встречи; влияет на вес при детерминированном выборе типа.</summary>
public enum EncounterRarity
{
    /// <summary>Частая встреча.</summary>
    Common = 0,

    /// <summary>Нечастая встреча.</summary>
    Uncommon = 1,

    /// <summary>Редкая встреча.</summary>
    Rare = 2,

    /// <summary>Легендарная встреча, которую пересказывают.</summary>
    Legendary = 3,
}

/// <summary>Фракция, с которой связана встреча или изменение репутации.</summary>
public enum EncounterFaction
{
    /// <summary>Фракция не указана.</summary>
    None = 0,

    /// <summary>Синдикат Пустоты.</summary>
    Syndicate = 1,

    /// <summary>Орден Хранителей.</summary>
    Order = 2,

    /// <summary>Пилигримы «Прихода».</summary>
    Pilgrims = 3,

    /// <summary>Империя Зари.</summary>
    Empire = 4,

    /// <summary>Свободные Кланы.</summary>
    FreeClans = 5,
}

/// <summary>Привязка встречи в координатах системы.</summary>
public enum EncounterAnchor
{
    /// <summary>Кеплерова орбита вокруг звезды системы.</summary>
    StarOrbit = 0,

    /// <summary>Статичная точка в системе (неподвижный маяк, рандеву, караван).</summary>
    FixedPoint = 1,

    /// <summary>Статичное смещение относительно планеты-хозяина.</summary>
    PlanetBody = 2,
}

/// <summary>Тип выбора игрока при сближении или сканировании встречи.</summary>
public enum EncounterChoiceKind
{
    /// <summary>Сканирование (доступно с радиуса сигнала).</summary>
    Scan = 0,

    /// <summary>Исследование/осмотр (требует сближения).</summary>
    Investigate = 1,

    /// <summary>Помощь (требует сближения).</summary>
    Help = 2,

    /// <summary>Отступить/пройти мимо (доступно с радиуса сигнала).</summary>
    Retreat = 3,

    /// <summary>Атака/давление (требует сближения).</summary>
    Attack = 4,

    /// <summary>Торговля/обмен (требует сближения).</summary>
    Trade = 5,
}

/// <summary>Вид безопасного последствия-данных встречи; мир напрямую не мутируется.</summary>
public enum EncounterEffectKind
{
    /// <summary>Изменение кредитов (отрицательное — расход, положительное — награда).</summary>
    CreditsDelta = 0,

    /// <summary>Изменение топлива (отрицательное — расход).</summary>
    FuelDelta = 1,

    /// <summary>Изменение груза в единицах (положительное — получено, отрицательное — потеряно).</summary>
    CargoDelta = 2,

    /// <summary>Изменение репутации фракции.</summary>
    ReputationDelta = 3,

    /// <summary>Урон корпусу (неотрицательный).</summary>
    HullDamage = 4,

    /// <summary>Открытие/запись в кодекс (текст — стабильный код открытия).</summary>
    Discovery = 5,

    /// <summary>Текст уведомления для ленты (числовое значение равно 0).</summary>
    Notice = 6,

    /// <summary>Текст шутки/курьёза для ленты или журнала (числовое значение равно 0).</summary>
    Joke = 7,
}

/// <summary>Уровень детализации встречи относительно позиции игрока (LOD).</summary>
public enum EncounterLod
{
    /// <summary>Вне радиуса сигнала: встреча не отображается как сигнал и недоступна для выбора.</summary>
    Dormant = 0,

    /// <summary>В радиусе сигнала: видны метка и сканирование/отступление, но не сближение.</summary>
    Signal = 1,

    /// <summary>В радиусе взаимодействия: доступны все варианты выбора.</summary>
    Detailed = 2,
}
