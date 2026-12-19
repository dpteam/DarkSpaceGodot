namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Корневой объект сохранения игры.
/// </summary>
/// <remarks>
/// Поле <see cref="Version"/> обязательно и используется для миграции старых сохранений.
/// При изменении схемы увеличивайте <see cref="CurrentVersion"/> и добавляйте миграцию в
/// <see cref="SaveMigrations"/>.
/// </remarks>
public sealed class SaveGame
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentVersion = 2;

    /// <summary>Версия схемы сохранения. Обязательное поле.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Метаданные сохранения.</summary>
    public SaveMetadata Metadata { get; set; } = new();

    /// <summary>Состояние игрока.</summary>
    public PlayerState Player { get; set; } = new();

    /// <summary>Состояние корабля.</summary>
    public ShipState Ship { get; set; } = new();

    /// <summary>Состояние мира.</summary>
    public WorldState World { get; set; } = new();

    /// <summary>Последняя вылазка. Пока её нет, симуляция выдаёт стартовый набор.</summary>
    public ExpeditionSaveState? Expedition { get; set; }

    /// <summary>
    /// Локальное состояние розыска (JSON <c>WantedSystem.ToJson</c>) — аддитивный блок Phase 1.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Поле необязательное: старые сохранения его не содержат (<c>null</c>) и читаются как «розыска нет».
    /// Схема <c>SaveGame</c> при этом не меняется (тот же <see cref="CurrentVersion"/>), потому что блок
    /// появился как nullable-свойство с игнорированием <c>null</c> в сериализаторе.
    /// </para>
    /// <para>
    /// Хранится именно строка JSON модуля права, чтобы при загрузке пройти проверку версий и
    /// нормализацию <c>WantedSystem.TryReadJson</c>, а не собирать DTO сырым десериализатором.
    /// </para>
    /// </remarks>
    public string? Wanted { get; set; }

    /// <summary>
    /// Гараж верфи и активный корабль — аддитивный блок Phase 2.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Поле необязательное: старые сохранения его не содержат (<c>null</c>), тогда гараж
    /// восстанавливается из legacy-файла или остаётся пустым. Схема <c>SaveGame</c> не меняется
    /// (тот же <see cref="CurrentVersion"/>): блок пишется как nullable-свойство, а
    /// сериализатор опускает <c>null</c>.
    /// </para>
    /// <para>
    /// Кредиты внутри блока — снимок кошелька на момент сохранения; при загрузке источником
    /// истины остаётся <see cref="PlayerState.Credits"/> (общий кошелёк игры).
    /// </para>
    /// </remarks>
    public ShipMarket.ShipMarketSaveState? Shipyard { get; set; }

    /// <summary>
    /// Настройки старта новой игры (режим креатив/дефолт, профессия, ник) — аддитивный блок.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Хранится JSON <see cref="DarkSpace.Core.CharacterCreation.CharacterCreationJson"/> (schema 1),
    /// чтобы при загрузке пройти проверку версий и нормализацию настроек, а не собирать DTO сырым
    /// десериализатором. По этому блоку <c>GameContext.ContinueOffline</c> восстанавливает
    /// <c>NewGameStartPlan</c>: режим, права песочницы и её изоляцию.
    /// </para>
    /// <para>
    /// Поле необязательное: старые сохранения его не содержат (<see langword="null"/>) и читаются
    /// как обычная игра без песочницы. Схема <c>SaveGame</c> при этом не меняется (тот же
    /// <see cref="CurrentVersion"/>), потому что блок появился как nullable-свойство с
    /// игнорированием <c>null</c> в сериализаторе.
    /// </para>
    /// </remarks>
    public string? StartSetup { get; set; }

    /// <summary>
    /// Прогресс путешествий (JSON <c>DarkSpace.Core.Travel.TravelProgress</c>) — аддитивный блок.
    /// </summary>
    /// <remarks>
    /// Поле необязательное: старые сохранения его не содержат (<see langword="null"/>), и игра
    /// начинает с обычного прыжка. Схема <c>SaveGame</c> не меняется (тот же
    /// <see cref="CurrentVersion"/>): блок пишется как nullable-свойство, а сериализатор опускает
    /// <c>null</c>. Хранится строка JSON модуля путешествий, чтобы при загрузке пройти проверку
    /// версии и нормализацию, а не собирать DTO сырым десериализатором.
    /// </remarks>
    public string? Travel { get; set; }

    /// <summary>Создаёт новое сохранение с настройками по умолчанию.</summary>
    public static SaveGame CreateNew(string playerName, ulong worldSeed) => new()
    {
        Version = CurrentVersion,
        Metadata = new SaveMetadata { PlayerName = playerName },
        World = new WorldState { WorldSeed = worldSeed },
    };
}
