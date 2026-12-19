using System;

namespace DarkSpace.Core.Station.Terminals;

/// <summary>
/// Описание интерактивного терминала/ПК в хабе: стабильный id, действие, подписи и место в геометрии.
/// </summary>
/// <remarks>
/// <para>
/// Координаты заданы в мировых метрах той же 3D-сцены хаба (без новых сцен и загрузок):
/// <see cref="MountX"/>/<see cref="MountZ"/> — центр корпуса у стены, <see cref="YawDegrees"/> —
/// поворот лицевой стороны (локальная +Z) в зал, <see cref="StandX"/>/<see cref="StandZ"/> — точка,
/// откуда игрок нажимает <c>E</c>. Это engine-free данные: Godot-слой только строит меши и
/// регистрирует <c>HubInteractable</c>.
/// </para>
/// <para>
/// <see cref="Requirement"/> позволяет гасить терминал на станциях без нужной службы. Проверка
/// детерминированная (<see cref="HubTerminalAvailability.Allows"/>) и не зависит от времени/ОС.
/// </para>
/// </remarks>
/// <param name="Id">Стабильный идентификатор интерактива (латиница, нижний регистр).</param>
/// <param name="Action">Действие панели/терминала.</param>
/// <param name="Title">Заголовок панели 640×480.</param>
/// <param name="PromptLabel">Подпись подсказки без префикса; HUD добавляет <c>[E]</c>.</param>
/// <param name="Sign">Короткая надпись на корпусе терминала (3D-табличка).</param>
/// <param name="Zone">Зона хаба, где стоит корпус.</param>
/// <param name="MountX">Мировая X центра корпуса.</param>
/// <param name="MountZ">Мировая Z центра корпуса.</param>
/// <param name="YawDegrees">Поворот корпуса вокруг Y: лицевая сторона (+Z) смотрит в зал.</param>
/// <param name="StandX">Мировая X точки взаимодействия.</param>
/// <param name="StandZ">Мировая Z точки взаимодействия.</param>
/// <param name="Requirement">Службы станции, необходимые для показа терминала.</param>
/// <param name="Order">Порядок в каталоге (стабилен для тестов и сортировки подсказок).</param>
public sealed record HubTerminalDefinition(
    string Id,
    HubTerminalAction Action,
    string Title,
    string PromptLabel,
    string Sign,
    HubTerminalZone Zone,
    float MountX,
    float MountZ,
    float YawDegrees,
    float StandX,
    float StandZ,
    HubTerminalRequirement Requirement,
    int Order)
{
    /// <summary>
    /// Корпус уже есть в сцене хаба (например, табло рейсов у шлюза): Godot-слой не строит
    /// второй меш, а только добавляет интерактив.
    /// </summary>
    public bool Prebuilt { get; init; }

    /// <summary>
    /// Интерактив с этим id уже зарегистрирован старым кодом хаба (Галнет): повторно не добавляем.
    /// </summary>
    public bool AlreadyRegistered { get; init; }

    /// <summary>Готовая подсказка HUD: <c>[E] Открыть …</c>.</summary>
    public string Prompt => "[E] " + PromptLabel;

    /// <summary>Проверяет, что терминал доступен на станции с заданным набором служб.</summary>
    /// <param name="availability">Доступные службы станции.</param>
    /// <returns><see langword="true"/>, если все требования выполнены.</returns>
    public bool IsAvailable(in HubTerminalAvailability availability) => availability.Allows(Requirement);

    /// <summary>Проверяет, что координаты и подписи заполнены корректно (для тестов и валидатора).</summary>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если определение валидно.</returns>
    public bool IsValid(out string? error)
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            error = "id пуст";
            return false;
        }

        if (Id != Id.Trim().ToLowerInvariant())
        {
            error = "id должен быть в нижнем регистре без пробелов";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(PromptLabel) || string.IsNullOrWhiteSpace(Sign))
        {
            error = "подписи не заполнены";
            return false;
        }

        if (!float.IsFinite(MountX) || !float.IsFinite(MountZ) || !float.IsFinite(StandX) || !float.IsFinite(StandZ))
        {
            error = "координаты не конечны";
            return false;
        }

        if (MathF.Abs(StandX - MountX) < 0.05f && MathF.Abs(StandZ - MountZ) < 0.05f)
        {
            error = "точка взаимодействия совпадает с корпусом";
            return false;
        }

        error = null;
        return true;
    }
}

/// <summary>
/// Набор служб станции, влияющий на доступность терминалов.
/// </summary>
/// <param name="Banking">Есть банковский узел/ATM.</param>
/// <param name="Vending">Есть вендинговый автомат.</param>
/// <param name="Pets">Есть питомник/передержка.</param>
/// <param name="ShipRegistry">Есть корабельный реестр.</param>
/// <param name="Galnet">Есть доступ к Галнету.</param>
public readonly record struct HubTerminalAvailability(
    bool Banking,
    bool Vending,
    bool Pets,
    bool ShipRegistry,
    bool Galnet)
{
    /// <summary>Стандартный хаб: доступны все службы.</summary>
    public static HubTerminalAvailability All => new(true, true, true, true, true);

    /// <summary>Минимальный набор: только справочный киоск и расписание рейсов.</summary>
    public static HubTerminalAvailability Minimal => new(false, false, false, false, false);

    /// <summary>Проверяет выполнение требования.</summary>
    /// <param name="requirement">Требуемые службы (можно комбинировать флагами).</param>
    /// <returns><see langword="true"/>, если все нужные службы доступны.</returns>
    public bool Allows(HubTerminalRequirement requirement)
    {
        if (requirement.HasFlag(HubTerminalRequirement.Banking) && !Banking)
        {
            return false;
        }

        if (requirement.HasFlag(HubTerminalRequirement.Vending) && !Vending)
        {
            return false;
        }

        if (requirement.HasFlag(HubTerminalRequirement.Pets) && !Pets)
        {
            return false;
        }

        if (requirement.HasFlag(HubTerminalRequirement.ShipRegistry) && !ShipRegistry)
        {
            return false;
        }

        if (requirement.HasFlag(HubTerminalRequirement.Galnet) && !Galnet)
        {
            return false;
        }

        return true;
    }
}

/// <summary>
/// Смысловая группа терминала: какие из них открывают уже существующие модалки хаба,
/// а какие используют общую панель 640×480.
/// </summary>
public enum HubTerminalPresentation
{
    /// <summary>Общая панель терминала (справка, рейсы, диагностика, вендинг, реестр, профиль, питомцы).</summary>
    SharedPanel,

    /// <summary>Существующая панель обмена валют (банк/ATM).</summary>
    CurrencyExchange,

    /// <summary>Существующая доска контрактов.</summary>
    MissionBoardPanel,

    /// <summary>Существующая читалка инопланетных СМИ.</summary>
    MediaReader,

    /// <summary>Существующая карта мега-хаба.</summary>
    StationMap,
}

/// <summary>
/// Стабильное сопоставление действия терминала и слоя представления.
/// </summary>
public static class HubTerminalActions
{
    /// <summary>Возвращает представление для действия (существующая модалка или общая панель).</summary>
    /// <param name="action">Действие терминала.</param>
    public static HubTerminalPresentation PresentationOf(HubTerminalAction action) => action switch
    {
        HubTerminalAction.Bank => HubTerminalPresentation.CurrencyExchange,
        HubTerminalAction.MissionBoard => HubTerminalPresentation.MissionBoardPanel,
        HubTerminalAction.Media => HubTerminalPresentation.MediaReader,
        HubTerminalAction.NavigationMap => HubTerminalPresentation.StationMap,
        _ => HubTerminalPresentation.SharedPanel,
    };

    /// <summary>
    /// <see langword="true"/>, если действие сразу открывает одну из существующих модалок
    /// (общая панель при этом не создаётся).
    /// </summary>
    public static bool OpensExistingPanel(HubTerminalAction action)
        => PresentationOf(action) != HubTerminalPresentation.SharedPanel;
}