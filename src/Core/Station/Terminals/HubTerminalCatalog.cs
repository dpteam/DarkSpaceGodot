using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Terminals;

/// <summary>
/// Каталог терминалов и ПК хаба станции: единый источник id, подсказок, расположения и доступности.
/// </summary>
/// <remarks>
/// <para>
/// Каталог намеренно engine-free: он не знает о Godot, сценах и вводе. 3D-слой
/// (<c>StationHubView.Terminals.cs</c>) строит корпуса по координатам, а UI-контроллер открывает
/// панель по <see cref="HubTerminalDefinition.Action"/>. Один и тот же каталог используют тесты,
/// поэтому уникальность id и маппинг действий проверяются без запуска движка.
/// </para>
/// <para>
/// Никаких <c>System.Random</c>/<c>DateTime</c>: порядок, id и координаты фиксированы, поэтому
/// golden-снимок симуляции и существующие интерактивы хаба не меняются.
/// </para>
/// </remarks>
public static class HubTerminalCatalog
{
    private static readonly HubTerminalDefinition[] Definitions =
    {
        new(
            "info_kiosk",
            HubTerminalAction.Info,
            "СПРАВОЧНЫЙ КИОСК",
            "открыть справочный киоск",
            "СПРАВКА",
            HubTerminalZone.Concourse,
            -5.80f,
            -5.85f,
            90.0f,
            -5.10f,
            -5.85f,
            HubTerminalRequirement.None,
            0),
        new(
            "bank_atm",
            HubTerminalAction.Bank,
            "БАНК · ATM",
            "открыть банк и обмен валют",
            "БАНК · ATM",
            HubTerminalZone.Concourse,
            -5.80f,
            -4.35f,
            90.0f,
            -5.10f,
            -4.35f,
            HubTerminalRequirement.Banking,
            1),
        new(
            "nav_map",
            HubTerminalAction.NavigationMap,
            "НАВИГАЦИЯ · КАРТА СТАНЦИИ",
            "открыть карту станции",
            "КАРТА",
            HubTerminalZone.Concourse,
            5.80f,
            -5.85f,
            -90.0f,
            5.10f,
            -5.85f,
            HubTerminalRequirement.None,
            2),
        new(
            "station_diag",
            HubTerminalAction.Diagnostics,
            "ДИАГНОСТИКА СТАНЦИИ",
            "запустить диагностику станции",
            "ДИАГНОСТИКА",
            HubTerminalZone.Concourse,
            5.80f,
            -4.40f,
            -90.0f,
            5.10f,
            -4.40f,
            HubTerminalRequirement.None,
            3),
        new(
            "ship_registry",
            HubTerminalAction.ShipRegistry,
            "РЕЕСТР КОРАБЛЕЙ",
            "открыть реестр кораблей",
            "РЕЕСТР СУДОВ",
            HubTerminalZone.Concourse,
            5.80f,
            -2.95f,
            -90.0f,
            5.10f,
            -2.95f,
            HubTerminalRequirement.ShipRegistry,
            4),
        new(
            "vending",
            HubTerminalAction.Vending,
            "ВЕНДИНГ · СНЕК-БЛОК",
            "купить снек или напиток",
            "ВЕНДИНГ",
            HubTerminalZone.Concourse,
            5.80f,
            0.85f,
            -90.0f,
            5.10f,
            0.85f,
            HubTerminalRequirement.Vending,
            5),
        new(
            "profile_terminal",
            HubTerminalAction.Profile,
            "ПРОФИЛЬ ПИЛОТА",
            "настроить профиль и коды",
            "ПРОФИЛЬ",
            HubTerminalZone.Concourse,
            -2.50f,
            4.80f,
            180.0f,
            -2.50f,
            4.10f,
            HubTerminalRequirement.None,
            6),
        new(
            "media_terminal",
            HubTerminalAction.Media,
            "ГАЛНЕТ · НОВОСТИ",
            "открыть новости Галнета",
            "ГАЛНЕТ",
            HubTerminalZone.Concourse,
            4.55f,
            -6.94f,
            0.0f,
            4.55f,
            -6.20f,
            HubTerminalRequirement.Galnet,
            7)
        {
            // Корпус и интерактив Галнета уже построены в StationHubView.World.cs.
            Prebuilt = true,
            AlreadyRegistered = true,
        },
        new(
            "flight_schedule",
            HubTerminalAction.FlightSchedule,
            "РАСПИСАНИЕ РЕЙСОВ",
            "посмотреть расписание рейсов",
            "РЕЙСЫ",
            HubTerminalZone.GateHall,
            9.85f,
            -2.55f,
            35.0f,
            9.45f,
            -1.95f,
            HubTerminalRequirement.None,
            8)
        {
            // Табло у окна уже стоит в зале шлюза; добавляем только интерактив.
            Prebuilt = true,
        },
        new(
            "pet_terminal",
            HubTerminalAction.Pets,
            "ТЕРМИНАЛ ПИТОМЦЕВ",
            "открыть терминал питомцев",
            "ПИТОМЦЫ",
            HubTerminalZone.GateHall,
            9.85f,
            2.44f,
            180.0f,
            9.85f,
            1.75f,
            HubTerminalRequirement.Pets,
            9),
        new(
            "job_board",
            HubTerminalAction.MissionBoard,
            "ДОСКА ВАКАНСИЙ",
            "открыть доску вакансий и контрактов",
            "ВАКАНСИИ",
            HubTerminalZone.GateHall,
            11.30f,
            2.44f,
            180.0f,
            11.30f,
            1.75f,
            HubTerminalRequirement.None,
            10),
    };

    private static readonly Dictionary<string, HubTerminalDefinition> ById = BuildIndex();

    /// <summary>Все терминалы каталога в стабильном порядке.</summary>
    public static IReadOnlyList<HubTerminalDefinition> All => Definitions;

    /// <summary>Количество терминалов в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Находит терминал по стабильному id.</summary>
    /// <param name="id">Идентификатор интерактива.</param>
    /// <returns>Определение или <see langword="null"/>.</returns>
    public static HubTerminalDefinition? Get(string? id)
        => id is not null && ById.TryGetValue(id, out HubTerminalDefinition? definition) ? definition : null;

    /// <summary>Проверяет наличие терминала с id.</summary>
    /// <param name="id">Идентификатор интерактива.</param>
    public static bool Contains(string? id) => id is not null && ById.ContainsKey(id);

    /// <summary>Возвращает доступные терминалы для набора служб станции.</summary>
    /// <param name="availability">Службы станции.</param>
    /// <returns>Список в порядке каталога (новый массив, можно безопасно перечислять).</returns>
    public static IReadOnlyList<HubTerminalDefinition> Resolve(in HubTerminalAvailability availability)
    {
        var result = new List<HubTerminalDefinition>(Definitions.Length);
        for (int i = 0; i < Definitions.Length; i++)
        {
            HubTerminalDefinition definition = Definitions[i];
            if (definition.IsAvailable(availability))
            {
                result.Add(definition);
            }
        }

        return result;
    }

    /// <summary>Возвращает терминалы указанной зоны (например, для построения корпусов).</summary>
    /// <param name="zone">Зона хаба.</param>
    public static IReadOnlyList<HubTerminalDefinition> ForZone(HubTerminalZone zone)
    {
        var result = new List<HubTerminalDefinition>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Zone == zone)
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    private static Dictionary<string, HubTerminalDefinition> BuildIndex()
    {
        var index = new Dictionary<string, HubTerminalDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            HubTerminalDefinition definition = Definitions[i];
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся id терминала хаба: {definition.Id}");
            }
        }

        return index;
    }
}