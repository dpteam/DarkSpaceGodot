namespace DarkSpace.Core.Commands;

/// <summary>Категория читерской/отладочной команды.</summary>
public enum CommandCategory
{
    /// <summary>Спавн предметов, груза, животных и растений.</summary>
    Spawn = 0,

    /// <summary>Перелёт, телепорт и смена системы.</summary>
    Travel = 1,

    /// <summary>Отладочные запросы и оверлеи.</summary>
    Debug = 2,

    /// <summary>Изменение мира: отношения, события, планеты, империи.</summary>
    World = 3,

    /// <summary>Экономика: кредиты, торговля, редкие товары.</summary>
    Economy = 4,

    /// <summary>Служебные команды: помощь, катсцены, сохранение, демо.</summary>
    Meta = 5,
}

/// <summary>Тип аргумента команды.</summary>
public enum CommandArgumentKind
{
    /// <summary>Свободный текст, может содержать пробелы в кавычках.</summary>
    Text = 0,

    /// <summary>Короткий идентификатор без пробелов.</summary>
    Identifier = 1,

    /// <summary>Значение из списка допустимых вариантов.</summary>
    Choice = 2,

    /// <summary>Целое число.</summary>
    Integer = 3,

    /// <summary>Вещественное число.</summary>
    Decimal = 4,

    /// <summary>Логическое значение on/off.</summary>
    Boolean = 5,
}

/// <summary>Флаги безопасности команды для сейвов, прогресса и отладки.</summary>
[Flags]
public enum CommandSafety
{
    /// <summary>Ограничений нет: команда только читает данные.</summary>
    None = 0,

    /// <summary>Команда допустима только при включённой песочнице.</summary>
    SandboxOnly = 1 << 0,

    /// <summary>Результат команды не должен учитываться в достижениях и рейтингах.</summary>
    NoAchievements = 1 << 1,

    /// <summary>Отладочная команда или отладочный оверлей.</summary>
    Debug = 1 << 2,

    /// <summary>Команда меняет состояние мира.</summary>
    ChangesWorld = 1 << 3,

    /// <summary>Команда меняет сейв или запускает сохранение.</summary>
    ChangesSave = 1 << 4,

    /// <summary>Команду должен подтверждать хост или администратор.</summary>
    HostAuthoritative = 1 << 5,
}

/// <summary>Опасность команды: подсказка для UI и подтверждений.</summary>
public enum CommandDanger
{
    /// <summary>Безопасно: только чтение.</summary>
    None = 0,

    /// <summary>Низкий риск: отладочный вывод или обратимый переключатель.</summary>
    Low = 1,

    /// <summary>Средний риск: меняет мир, но обратимо.</summary>
    Medium = 2,

    /// <summary>Высокий риск: деньги, телепорт, отношения, события.</summary>
    High = 3,

    /// <summary>Критический риск: скрипты планет и массовая очистка.</summary>
    Critical = 4,
}

/// <summary>Итог проверки команды. Выполнение в Phase 0 не производится.</summary>
public enum CommandDecisionStatus
{
    /// <summary>Команда разрешена.</summary>
    Allow = 0,

    /// <summary>Команда отклонена с причиной.</summary>
    Deny = 1,

    /// <summary>Команда разрешена только после подтверждения.</summary>
    NeedsConfirm = 2,
}

/// <summary>Причина отказа или требования подтверждения.</summary>
public enum CommandDenialReason
{
    /// <summary>Отказа нет.</summary>
    None = 0,

    /// <summary>Строка не является командой.</summary>
    NotACommand = 1,

    /// <summary>Команда неизвестна каталогу.</summary>
    UnknownCommand = 2,

    /// <summary>Не хватает обязательного аргумента.</summary>
    MissingArgument = 3,

    /// <summary>Передано лишнее значение.</summary>
    UnexpectedArgument = 4,

    /// <summary>Аргумент имеет неверный формат.</summary>
    InvalidArgument = 5,

    /// <summary>Число или длительность вне допустимого диапазона.</summary>
    ArgumentOutOfRange = 6,

    /// <summary>Песочница выключена.</summary>
    SandboxDisabled = 7,

    /// <summary>Роль не имеет нужного уровня доступа.</summary>
    RoleNotAllowed = 8,

    /// <summary>Функция не включена в правилах песочницы.</summary>
    FeatureNotAllowed = 9,

    /// <summary>Нужно подтверждение операции.</summary>
    ConfirmationRequired = 10,

    /// <summary>Команда отключена в состоянии каталога.</summary>
    CommandDisabled = 11,

    /// <summary>Целевой объект не указан или неверен.</summary>
    InvalidTarget = 12,

    /// <summary>Серверная политика запрещает операцию.</summary>
    ServerPolicyDenied = 13,

    /// <summary>Нужен токен администратора или белый список.</summary>
    TokenRequired = 14,
}

/// <summary>Метка аудита: что именно делает команда.</summary>
public enum CommandAuditKind
{
    /// <summary>Неизвестная или повреждённая операция.</summary>
    Unknown = 0,

    /// <summary>Чтение каталога, списков и отладочных сведений.</summary>
    Query = 1,

    /// <summary>Спавн предметов, груза и существ.</summary>
    Spawn = 2,

    /// <summary>Перелёт, телепорт и смена системы.</summary>
    Travel = 3,

    /// <summary>Изменение мира: отношения, события, планеты.</summary>
    WorldMutation = 4,

    /// <summary>Экономика: кредиты и торговля.</summary>
    Economy = 5,

    /// <summary>Отладочные переключатели и оверлеи.</summary>
    Debug = 6,

    /// <summary>Катсцены и демонстрационные сценарии.</summary>
    Cinematic = 7,

    /// <summary>Сохранение и автосохранение.</summary>
    Save = 8,

    /// <summary>Служебные мета-команды.</summary>
    Meta = 9,
}