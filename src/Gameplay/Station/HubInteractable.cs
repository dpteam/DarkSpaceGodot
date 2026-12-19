using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Station.Terminals;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Тип интерактивного объекта на станции (стабильные категории для UI-интеграции).
/// </summary>
public enum HubInteractableKind
{
    /// <summary>Терминал контрактов в канцелярии (событие <c>MissionTerminalActivated</c>).</summary>
    MissionTerminal,

    /// <summary>Терминал заправки/снаряжения в кубрике (событие <c>RefuelKioskActivated</c>).</summary>
    RefuelKiosk,

    /// <summary>NPC, с которым можно побеседовать (событие <c>NpcInteracted</c>).</summary>
    Npc,

    /// <summary>Стойка шлюза «ШЛЮЗ 3»: посадка на корабль (событие <c>BoardingRequested</c>).</summary>
    BoardingGate,

    /// <summary>Аркадный автомат «Archi-16» в буфете (событие <c>InteractableActivated</c> с id <c>arcade_terminal</c>).</summary>
    ArcadeTerminal,

    /// <summary>Редкий компаньон «Фанат Архитектора» (динамическая точка <c>npc:fan</c>).</summary>
    FanCompanion,

    /// <summary>Музыкальный автомат «Хиты смены» в буфете (событие <c>JukeboxActivated</c>, id <c>jukebox</c>).</summary>
    Jukebox,

    /// <summary>Терминал верфи/гаража в кубрике (событие <c>ShipyardTerminalActivated</c>, id <c>shipyard_terminal</c>).</summary>
    ShipyardTerminal,

    /// <summary>
    /// Обменный терминал у стойки буфета (событие <c>InteractableActivated</c>, id <c>currency_terminal</c>):
    /// открывает валютную биржу хаба станции.
    /// </summary>
    CurrencyTerminal,

    /// <summary>
    /// Точка сохранения (событие <c>SavePointActivated</c>): «тихий угол» в храме
    /// (<c>save_altar</c>), терминал сохранения в зале (<c>save_terminal</c>) и койка в кубрике
    /// (<c>save_bunk</c>). Подпись зависит от крестика пилота (см. <c>SaveSitePolicy</c>).
    /// </summary>
    SavePoint,

    /// <summary>
    /// Стенная доска «Рисунки экипажа» в буфете (событие <c>DrawingBoardActivated</c>, id <c>drawing_board</c>).
    /// </summary>
    DrawingBoard,

    /// <summary>
    /// Процедурный терминал мега-плана: справочник отсеков в зале (<c>mega_directory</c>) и
    /// терминалы отсеков (<c>mega_room:&lt;code&gt;</c>). Событие <c>MegaTerminalActivated</c>,
    /// модальных панелей не открывает.
    /// </summary>
    MegaTerminal,

    /// <summary>
    /// Кнопка вызова лифта многоярусного хаба (<c>mega_lift:call:&lt;ярус&gt;</c>): кабина едет к
    /// площадке игрока. Событие <c>MegaLiftActivated</c>, модальных панелей не открывает.
    /// </summary>
    LiftCall,

    /// <summary>
    /// Научный пост в зале ожидания (id <c>science_terminal</c>): открывает панель научных
    /// лабораторий (событие <c>InteractableActivated</c>, затем модалка хаба).
    /// </summary>
    ScienceTerminal,

    /// <summary>
    /// Терминал инопланетных СМИ «Галнет» в зале ожидания (<c>media_terminal</c>): событие
    /// <c>MediaTerminalActivated</c>, UI открывает панель чтения СМИ и вызывает
    /// <c>StationHubView.SetInputBlocked</c>.
    /// </summary>
    MediaTerminal,

    /// <summary>
    /// Панель лифта внутри кабины (id <c>elevator_panel</c>): открывает список палуб мега-плана
    /// и запускает поездку без смены сцен.
    /// </summary>
    ElevatorPanel,

    /// <summary>
    /// Кнопка вызова лифта на площадке палубы (id <c>elevator_call:&lt;code&gt;</c>):
    /// вызывает кабину на эту палубу.
    /// </summary>
    ElevatorCall,

    /// <summary>
    /// Терминал/ПК хаба из <see cref="HubTerminalCatalog"/> (справка, банк, рейсы, диагностика,
    /// вендинг, реестр, профиль, питомцы, доска вакансий): действие лежит в
    /// <see cref="HubInteractable.TerminalAction"/>.
    /// </summary>
    HubTerminal,
}

/// <summary>
/// Описание интерактивной точки свободной локации станции (HUD-подсказка, радиус, идентификаторы).
/// </summary>
/// <remarks>
/// <para>Стабильные <see cref="Id"/>: <c>mission_terminal</c>, <c>refuel_kiosk</c>, <c>boarding_gate</c>,
/// <c>arcade_terminal</c>, <c>jukebox</c>, <c>drawing_board</c>, <c>shipyard_terminal</c>, <c>media_terminal</c>,
/// точки сохранения <c>save_altar</c>/<c>save_terminal</c>/<c>save_bunk</c>, а для NPC —
/// <c>npc:&lt;npcId&gt;</c> (например, <c>npc:monk</c>).</para>
/// <para>Каталог NPC (<see cref="NpcId"/> / <see cref="DisplayName"/>): <c>clerk</c> «Клерк контрактов»,
/// <c>monk</c> «Монах-бухгалтер», <c>confessor</c> «Отец-Настоятель», <c>bartender</c> «Бармен»,
/// <c>engineer</c> «Инженер-снабженец», <c>passenger</c> «Пассажир с чемоданом».</para>
/// </remarks>
public sealed class HubInteractable
{
    /// <summary>Стабильный строковый идентификатор интерактивной точки.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Категория интерактивной точки.</summary>
    public HubInteractableKind Kind { get; init; }

    /// <summary>Текст подсказки без клавиши, например «Терминал контрактов» или «Беседовать: монах-бухгалтер».</summary>
    /// <remarks>
    /// Подпись точки сохранения зависит от крестика пилота («Тихий груз» / «чёрный ящик»), поэтому
    /// она может обновляться на лету (<see cref="StationHubView"/> перечитывает её после смены профиля).
    /// </remarks>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Тип точки сохранения для <see cref="HubInteractableKind.SavePoint"/>
    /// (<see cref="SaveSiteKind.None"/> — обычный интерактив).
    /// </summary>
    public SaveSiteKind Site { get; init; }

    /// <summary>
    /// Действие терминала/ПК (только для <see cref="HubInteractableKind.HubTerminal"/>);
    /// <see langword="null"/> для остальных интерактивов.
    /// </summary>
    public HubTerminalAction? TerminalAction { get; init; }

    /// <summary>Идентификатор NPC из каталога (только для <see cref="HubInteractableKind.Npc"/>).</summary>
    public string NpcId { get; init; } = string.Empty;

    /// <summary>Отображаемое имя NPC (только для <see cref="HubInteractableKind.Npc"/>).</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Точка взаимодействия в локальных координатах станции (пол, метры).</summary>
    public Vector3 Position { get; init; }

    /// <summary>Максимальная дистанция взаимодействия от игрока до <see cref="Position"/>, метры.</summary>
    public float Radius { get; init; } = 2.2f;

    /// <summary>Готовая подсказка HUD с клавишей, например «[E] Терминал контрактов».</summary>
    public string Prompt => $"[E] {Label}";
}
