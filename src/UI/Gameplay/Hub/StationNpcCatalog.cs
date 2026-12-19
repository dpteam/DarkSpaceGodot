using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.Utils;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>Роль NPC на станции. Стабильные строковые id ролей — в <see cref="StationNpcCatalog"/>.</summary>
public enum StationNpcRole
{
    /// <summary>Клерк контрактного окна (id <c>clerk</c>): объясняет контракты и открывает доску.</summary>
    Clerk,

    /// <summary>Монах-бухгалтер (id <c>monk</c>): стойка «Приём грехов», исповедь и шуточное отпущение.</summary>
    Monk,

    /// <summary>Бармен-кастелян (id <c>bartender</c>): столовая, слухи и подсказки по механикам.</summary>
    Bartender,

    /// <summary>Механик-заправщик (id <c>engineer</c>): топливо, заправка, «Каскадёр» и посадка.</summary>
    Engineer,

    /// <summary>Пассажир-ожидающий (id <c>passenger</c>, алиас <c>traveler</c>): жалобы и кооп-слухи.</summary>
    Passenger,

    /// <summary>Уличный проповедник Вселенского Православия (id <c>preacher</c>): догматы и Мануалы.</summary>
    Preacher,

    /// <summary>Станционный ИИ-распорядитель (id <c>station_ai</c>): бюрократия и распорядок.</summary>
    StationAi,
}

/// <summary>Вид/раса NPC (влияет на процедурный пиксельный портрет и подпись).</summary>
public enum StationNpcSpecies
{
    /// <summary>Человек.</summary>
    Human,

    /// <summary>Рептилоид.</summary>
    Reptilian,

    /// <summary>Насекомоид.</summary>
    Insectoid,

    /// <summary>Энергетическая сущность.</summary>
    EnergyBeing,

    /// <summary>Киборг.</summary>
    Cyborg,
}

/// <summary>
/// Смысловое действие выбора в диалоге. Панель не меняет мир сама — она лишь сообщает
/// действие интегратору через событие <c>ChoiceActivated</c>, а <see cref="None"/> и <see cref="Close"/>
/// обрабатывает сама (переход по <see cref="StationDialogueChoice.NextNodeId"/> или закрытие).
/// </summary>
public enum StationNpcAction
{
    /// <summary>Обычный переход по ветке диалога.</summary>
    None,

    /// <summary>Закрыть диалог (реплика «Уйти» / «Завершить сеанс»).</summary>
    Close,

    /// <summary>Открыть доску контрактов (интегратор открывает <c>StationMissionBoardPanel</c>).</summary>
    OpenMissionBoard,

    /// <summary>Шуточная косметическая печать «Бэкап души сделан» (без изменения баланса и репутации).</summary>
    MonkBlessing,

    /// <summary>Открыть панель заказа буфета «здесь или с собой» (<c>BuffetOrderPanel</c>).</summary>
    BarOrder,

    /// <summary>Открыть панель личного поручения NPC (<c>PersonalQuestOfferPanel</c>).</summary>
    PersonalQuest,

    /// <summary>Открыть витрину/кассу жителя населения (данные котировки; без прямой мутации мира).</summary>
    PopulationTrade,

    /// <summary>Подтвердить обмен с жителем населения (отношение/журнал; товары — через интегратора).</summary>
    PopulationBarter,
}

/// <summary>
/// Память NPC о прошлых визитах в рамках сессии хаба (счётчики и последние заказы; в снимок не входит).
/// </summary>
/// <param name="PriorVisits">Сколько раз игрок уже говорил с этим NPC до текущего визита (0 — первый).</param>
/// <param name="LastHereItemId">Id последней позиции, заказанной «здесь» (<see cref="BarMenu"/>), или -1.</param>
/// <param name="LastTakeawayItemId">Id последней позиции «с собой» или -1.</param>
/// <param name="BarOrdersHere">Сколько заказов «здесь» сделано в этой сессии.</param>
/// <param name="ContractsAccepted">Сколько контрактов принято в этой сессии хаба.</param>
/// <param name="SoulBackedUp">Была ли уже поставлена печать «Бэкап души сделан».</param>
public sealed record NpcMemory(
    int PriorVisits = 0,
    int LastHereItemId = -1,
    int LastTakeawayItemId = -1,
    int BarOrdersHere = 0,
    int ContractsAccepted = 0,
    bool SoulBackedUp = false);

/// <summary>
/// Сводка «грехов смены» для исповеди-2.0 (diff): контракты, топливо, заправка и буфет.
/// </summary>
/// <param name="RunActive">Идёт ли активная смена (в предрейсовом хабе — <see langword="false"/>).</param>
/// <param name="MissionsCompleted">Сдано контрактов.</param>
/// <param name="MissionsFailed">Провалено контрактов всего.</param>
/// <param name="MissionsAbandoned">Расторгнуто контрактов.</param>
/// <param name="MissionsExpired">Просрочено контрактов.</param>
/// <param name="FuelBurned">Сожжено топлива за смену (ед.).</param>
/// <param name="RefuelSpentCredits">Потрачено на заправку (кр.).</param>
/// <param name="BarSpentCredits">Потрачено в буфете (кр.).</param>
/// <param name="BarOrders">Заказов в буфете за смену.</param>
/// <param name="EarnedCredits">Заработано контрактами (кр.).</param>
public sealed record ConfessionSummary(
    bool RunActive,
    int MissionsCompleted,
    int MissionsFailed,
    int MissionsAbandoned,
    int MissionsExpired,
    double FuelBurned,
    double RefuelSpentCredits,
    double BarSpentCredits,
    int BarOrders,
    double EarnedCredits);

/// <summary>
/// Процедурное описание пиксельного портрета NPC (16×16 «пикселей», рисует панель диалога).
/// Чистые данные без Godot-типов: цвета заданы как 0xRRGGBB.
/// </summary>
/// <param name="Species">Вид/раса (влияет на форму головы, глаза и палитру).</param>
/// <param name="HeadShape">Форма головы: 0 — круглая, 1 — квадратная, 2 — вытянутая.</param>
/// <param name="Eyes">Глаза: 0 — два, 1 — визор, 2 — три глаза, 3 — прищур.</param>
/// <param name="Mouth">Рот: 0 — линия, 1 — ухмылка, 2 — борода, 3 — жвалы.</param>
/// <param name="Headgear">Головной убор: 0 — нет, 1 — куколь, 2 — каска, 3 — антенна, 4 — шапка, 5 — нимб.</param>
/// <param name="SkinRgb">Цвет кожи/корпуса (0xRRGGBB).</param>
/// <param name="HairRgb">Цвет волос/надбровий (0xRRGGBB).</param>
/// <param name="AccentRgb">Акцентный цвет роли (0xRRGGBB), совпадает с <see cref="StationNpc.AccentRgb"/>.</param>
/// <param name="EyeRgb">Цвет глаз/визора (0xRRGGBB).</param>
public sealed record NpcPortrait(
    StationNpcSpecies Species,
    int HeadShape,
    int Eyes,
    int Mouth,
    int Headgear,
    uint SkinRgb,
    uint HairRgb,
    uint AccentRgb,
    uint EyeRgb);

/// <summary>Вариант ответа в узле диалога.</summary>
/// <param name="Id">Стабильный идентификатор выбора (например, <c>clerk.open_board</c>, <c>monk.leave</c>).</param>
/// <param name="Text">Подпись кнопки выбора (короткая, ≤ 42 символов).</param>
/// <param name="NextNodeId">Следующий узел или <see langword="null"/>, если выбор закрывает диалог.</param>
/// <param name="Action">Смысловое действие для интегратора (см. <see cref="StationNpcAction"/>).</param>
public sealed record StationDialogueChoice(
    string Id,
    string Text,
    string? NextNodeId,
    StationNpcAction Action = StationNpcAction.None);

/// <summary>Узел диалогового дерева: 1–3 короткие реплики и 1–4 варианта ответа.</summary>
/// <param name="Id">Идентификатор узла внутри NPC (у корня — <c>root</c>).</param>
/// <param name="Lines">Реплики NPC (1–3 строки, каждая ≤ 74 символов, влезает в рамку 640×480).</param>
/// <param name="Choices">Варианты ответа (1–4).</param>
public sealed record StationDialogueNode(
    string Id,
    IReadOnlyList<string> Lines,
    IReadOnlyList<StationDialogueChoice> Choices);

/// <summary>Сгенерированный NPC станции: данные для Hub-мира, HUD-подсказки и диалоговое дерево.</summary>
public sealed class StationNpc
{
    private readonly Dictionary<string, StationDialogueNode> _nodesById;

    internal StationNpc(
        string id,
        StationNpcRole role,
        string displayName,
        string roleTitle,
        StationNpcSpecies species,
        string shtuka,
        uint accentRgb,
        NpcPortrait portrait,
        string greeting,
        IReadOnlyList<string> smallTalk,
        string rootNodeId,
        IReadOnlyList<StationDialogueNode> nodes)
    {
        Id = id;
        Role = role;
        DisplayName = displayName;
        RoleTitle = roleTitle;
        Species = species;
        SpeciesLabel = StationNpcCatalog.SpeciesLabelFor(species);
        Shtuka = shtuka;
        AccentRgb = accentRgb;
        Portrait = portrait;
        Greeting = greeting;
        SmallTalk = smallTalk;
        RootNodeId = rootNodeId;
        Nodes = nodes;
        _nodesById = new Dictionary<string, StationDialogueNode>(StringComparer.Ordinal);
        foreach (StationDialogueNode node in nodes)
        {
            if (!_nodesById.ContainsKey(node.Id))
            {
                _nodesById[node.Id] = node;
            }
        }
    }

    /// <summary>Стабильный id роли: <c>clerk</c>, <c>monk</c>, <c>bartender</c>, <c>engineer</c>, <c>passenger</c>, <c>preacher</c>, <c>station_ai</c>.</summary>
    public string Id { get; }

    /// <summary>Роль NPC.</summary>
    public StationNpcRole Role { get; }

    /// <summary>Отображаемое имя (детерминировано по сиду).</summary>
    public string DisplayName { get; }

    /// <summary>Должность/подзаголовок роли.</summary>
    public string RoleTitle { get; }

    /// <summary>Вид/раса NPC.</summary>
    public StationNpcSpecies Species { get; }

    /// <summary>Русская подпись вида («человек», «рептилоид», …).</summary>
    public string SpeciesLabel { get; }

    /// <summary>Короткая шуточная характеристика («штука») NPC.</summary>
    public string Shtuka { get; }

    /// <summary>Акцентный цвет роли (0xRRGGBB) для рамок, имени и маркера в мире.</summary>
    public uint AccentRgb { get; }

    /// <summary>Процедурный портрет для пиксельной отрисовки в панели диалога.</summary>
    public NpcPortrait Portrait { get; }

    /// <summary>Приветствие/однострочник для HUD-подсказки при подходе к NPC.</summary>
    public string Greeting { get; }

    /// <summary>2 детерминированные бытовые реплики (для HUD/окружения).</summary>
    public IReadOnlyList<string> SmallTalk { get; }

    /// <summary>id корневого узла диалога (всегда <c>root</c>).</summary>
    public string RootNodeId { get; }

    /// <summary>Все узлы диалогового дерева.</summary>
    public IReadOnlyList<StationDialogueNode> Nodes { get; }

    /// <summary>Корневой узел диалога или <see langword="null"/>, если дерево пустое.</summary>
    public StationDialogueNode? RootNode => FindNode(RootNodeId);

    /// <summary>Находит узел диалога по id или возвращает <see langword="null"/>.</summary>
    /// <param name="nodeId">Идентификатор узла (сравнение ordinal, без учёта регистра не выполняется).</param>
    public StationDialogueNode? FindNode(string? nodeId)
        => nodeId is not null && _nodesById.TryGetValue(nodeId, out StationDialogueNode? node) ? node : null;
}

/// <summary>
/// Детерминированный каталог NPC станционного хаба: имена, роли, «штуки», портреты, приветствия
/// и диалоговые деревья с ветками, отсылками к лору и механикам.
/// </summary>
/// <remarks>
/// <para>
/// Чистый C# без Godot-типов: зависит только от <see cref="DeterministicRandom"/>, <see cref="SeedHelper"/>,
/// <see cref="PlanetType"/> и констант ядра (<see cref="WorldSimulation.RunTimeLimitSeconds"/>,
/// <see cref="WorldSimulation.RunQuotaCredits"/>). Никаких <see cref="System.Random"/>, <see cref="DateTime"/>
/// или текущей культуры: все строки формируются через <see cref="CultureInfo.InvariantCulture"/>.
/// </para>
/// <para>
/// Результат <see cref="Generate"/> зависит от <c>(worldSeed, stationName, planetType, systemIndex, runIndex)</c>.
/// Один и тот же набор аргументов всегда даёт идентичный каталог; разные станции/смены — разные имена,
/// штуки, приветствия, слухи бармена и портреты.
/// </para>
/// <para>
/// Стабильные id ролей: <c>clerk</c>, <c>monk</c>, <c>bartender</c>, <c>engineer</c>, <c>passenger</c>
/// (алиас <c>traveler</c>), <c>preacher</c>, <c>station_ai</c>. Стабильные id выборов:
/// <c>clerk.open_board</c> (<see cref="StationNpcAction.OpenMissionBoard"/>),
/// <c>monk.blessing.accept</c> (<see cref="StationNpcAction.MonkBlessing"/>),
/// <c>*.leave</c> (<see cref="StationNpcAction.Close"/>).
/// </para>
/// </remarks>
public sealed class StationNpcCatalog
{
    /// <summary>Стабильный id клерка контрактного окна.</summary>
    public const string ClerkId = "clerk";

    /// <summary>Стабильный id монаха-бухгалтера («Приём грехов»).</summary>
    public const string MonkId = "monk";

    /// <summary>Стабильный id бармена-кастеляна.</summary>
    public const string BartenderId = "bartender";

    /// <summary>Стабильный id механика-заправщика.</summary>
    public const string EngineerId = "engineer";

    /// <summary>Стабильный id пассажира-ожидающего.</summary>
    public const string PassengerId = "passenger";

    /// <summary>Алиас для <see cref="PassengerId"/> (на случай, если мир E1 называет NPC «traveler»).</summary>
    public const string TravelerAliasId = "traveler";

    /// <summary>Стабильный id уличного проповедника / отца-настоятеля (опциональный NPC).</summary>
    public const string PreacherId = "preacher";

    /// <summary>Алиас для <see cref="PreacherId"/>: мир E1 называет этого NPC «confessor» («Отец-Настоятель»).</summary>
    public const string ConfessorAliasId = "confessor";

    /// <summary>Стабильный id станционного ИИ-распорядителя (опциональный NPC).</summary>
    public const string StationAiId = "station_ai";

    /// <summary>Максимум реплик в одном узле диалога (влезает в рамку диалога 640×480).</summary>
    public const int MaxNodeLines = 3;

    /// <summary>Максимум вариантов ответа в одном узле (панель показывает до четырёх строк).</summary>
    public const int MaxChoices = 4;

    /// <summary>Максимальная длина одной реплики узла (символов).</summary>
    public const int MaxLineLength = 74;

    /// <summary>Максимальная длина подписи выбора (символов).</summary>
    public const int MaxChoiceTextLength = 42;



    /// <summary>Стабильный список id ролей в порядке генерации.</summary>
    public static readonly IReadOnlyList<string> StableIds = new[]
    {
        ClerkId,
        MonkId,
        BartenderId,
        EngineerId,
        PassengerId,
        PreacherId,
        StationAiId,
    };

    private static readonly IReadOnlyList<string> RumorPool = new[]
    {
        "Заправка — клавиша R на станции: полный бак, три кредита за единицу.",
        "«Каскадёр» садится сам, но трижды спрашивает, точно ли ты хочешь (F).",
        "Автонавигация ведёт до орбиты, а стыковку (G) жмёшь своей рукой.",
        "Сходка у друзей — дело добровольное. Делить добычу — дело невозможное.",
        "Просрочишь контракт — минус пять репутации. Бэкап совести не помогает.",
        "Газовый гигант — не планета для посадки, а планета для размышлений.",
        "Рынок (M) покупает дешевле, чем продаёт. Архитектор зовёт это кармой.",
        "В третьем шлюзе течёт кран. Монах говорит, это епитимья за простой.",
        "Кто-то видел «Каскадёра» в суперкруизе (X). Летел мимо, но красиво.",
        "Совет бармена: три снабжения подряд — и квота почти твоя.",
        "Смена идёт пятнадцать минут. Кто не смотрит на таймер, платит дважды.",
        "У Архитектора отпуск. Тикет до сих пор в статусе «открыт».",
    };

    private readonly Dictionary<string, StationNpc> _byId;

    private StationNpcCatalog(
        ulong seed,
        string stationName,
        PlanetType planetType,
        int systemIndex,
        int runIndex,
        IReadOnlyList<StationNpc> npcs)
    {
        Seed = seed;
        StationName = stationName;
        PlanetType = planetType;
        SystemIndex = systemIndex;
        RunIndex = runIndex;
        Npcs = npcs;
        _byId = new Dictionary<string, StationNpc>(StringComparer.Ordinal);
        foreach (StationNpc npc in npcs)
        {
            if (!_byId.ContainsKey(npc.Id))
            {
                _byId[npc.Id] = npc;
            }
        }
    }

    /// <summary>Корневой сид каталога, выведенный из аргументов <see cref="Generate"/>.</summary>
    public ulong Seed { get; }

    /// <summary>Нормализованное название станции (пустое заменяется на «ТИХАЯ ПРИСТАНЬ»).</summary>
    public string StationName { get; }

    /// <summary>Тип планеты-хозяина станции (используется в приветствиях).</summary>
    public PlanetType PlanetType { get; }

    /// <summary>Индекс системы (входит в сид).</summary>
    public int SystemIndex { get; }

    /// <summary>Индекс смены (входит в сид).</summary>
    public int RunIndex { get; }

    /// <summary>Сгенерированные NPC в порядке <see cref="StableIds"/>.</summary>
    public IReadOnlyList<StationNpc> Npcs { get; }

    /// <summary>
    /// Генерирует детерминированный каталог NPC станции.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationName">Название станции; <see langword="null"/>/пустое заменяется на «ТИХАЯ ПРИСТАНЬ».</param>
    /// <param name="planetType">Тип планеты-хозяина станции.</param>
    /// <param name="systemIndex">Индекс системы (неотрицательный).</param>
    /// <param name="runIndex">Индекс смены (неотрицательный).</param>
    /// <returns>Новый каталог; повторный вызов с теми же аргументами даёт идентичные данные.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> или <paramref name="runIndex"/> отрицательны.</exception>
    public static StationNpcCatalog Generate(
        ulong worldSeed,
        string? stationName,
        PlanetType planetType,
        int systemIndex = 0,
        int runIndex = 0)
    {
        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (runIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runIndex), runIndex, "Индекс смены не может быть отрицательным.");
        }

        string rawName = (stationName ?? string.Empty).Trim();
        string displayName = rawName.Length == 0 ? "ТИХАЯ ПРИСТАНЬ" : rawName;
        ulong seed = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("station-npc-catalog"),
            SeedHelper.FromString(rawName),
            (ulong)(int)planetType,
            (ulong)(uint)systemIndex,
            (ulong)(uint)runIndex);

        string planetPhrase = PlanetTypePhrase(planetType);
        var npcs = new List<StationNpc>(StableIds.Count);
        for (int i = 0; i < StableIds.Count; i++)
        {
            var roleRandom = new DeterministicRandom(
                SeedHelper.Combine(seed, SeedHelper.FromString("station-npc-role"), (ulong)(uint)i));
            StationNpc npc = StableIds[i] switch
            {
                ClerkId => BuildClerk(roleRandom, displayName, planetPhrase),
                MonkId => BuildMonk(roleRandom, displayName, planetPhrase),
                BartenderId => BuildBartender(roleRandom, displayName, planetPhrase),
                EngineerId => BuildEngineer(roleRandom, displayName, planetPhrase),
                PassengerId => BuildPassenger(roleRandom, displayName, planetPhrase),
                PreacherId => BuildPreacher(roleRandom, displayName, planetPhrase),
                _ => BuildStationAi(roleRandom, displayName, planetPhrase),
            };
            npcs.Add(npc);
        }

        return new StationNpcCatalog(seed, displayName, planetType, systemIndex, runIndex, npcs);
    }

    /// <summary>
    /// Находит NPC по стабильному id или алиасу: <c>traveler</c> → <c>passenger</c>,
    /// <c>confessor</c> → <c>preacher</c> (id из мира E1). Ведущие пробелы обрезаются.
    /// </summary>
    /// <param name="id">Идентификатор роли; <see langword="null"/> и пустая строка возвращают <see langword="null"/>.</param>
    public StationNpc? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string key = id.Trim();
        if (string.Equals(key, TravelerAliasId, StringComparison.Ordinal))
        {
            key = PassengerId;
        }
        else if (string.Equals(key, ConfessorAliasId, StringComparison.Ordinal))
        {
            key = PreacherId;
        }

        return _byId.TryGetValue(key, out StationNpc? npc) ? npc : null;
    }

    /// <summary>Проверяет наличие NPC с указанным id (с учётом алиасов <c>traveler</c> и <c>confessor</c>).</summary>
    /// <param name="id">Идентификатор роли.</param>
    public bool Contains(string? id) => Find(id) is not null;

    /// <summary>Пустая сводка исповеди для предрейсового хаба (смена ещё не открыта).</summary>
    public static ConfessionSummary PreRunConfession { get; } = new(false, 0, 0, 0, 0, 0.0, 0.0, 0.0, 0, 0.0);

    /// <summary>
    /// Возвращает копию NPC с репликой-колбэком о прошлых визитах в корневом узле (B1 «Память NPC»).
    /// Чистая детерминированная функция: при <see cref="NpcMemory.PriorVisits"/> ≤ 0 возвращает исходного NPC;
    /// иначе заменяет последнюю реплику <c>root</c> (или дописывает третью) и сохраняет все выборы/переходы.
    /// </summary>
    /// <param name="npc">Исходный NPC из каталога.</param>
    /// <param name="memory">Накопленная память сессии по этому NPC.</param>
    /// <returns>NPC с обновлённым корневым узлом (или исходный, если менять нечего).</returns>
    public static StationNpc WithMemory(StationNpc npc, NpcMemory memory)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(memory);
        if (memory.PriorVisits <= 0)
        {
            return npc;
        }

        string? line = BuildMemoryLine(npc.Role, memory);
        if (string.IsNullOrWhiteSpace(line))
        {
            return npc;
        }

        if (line.Length > MaxLineLength)
        {
            line = "С возвращением. Архитектор всё ещё в отпуске, но я на месте.";
        }

        var nodes = new List<StationDialogueNode>(npc.Nodes.Count);
        foreach (StationDialogueNode node in npc.Nodes)
        {
            if (!string.Equals(node.Id, npc.RootNodeId, StringComparison.Ordinal))
            {
                nodes.Add(node);
                continue;
            }

            var lines = new List<string>(node.Lines);
            if (lines.Count >= MaxNodeLines)
            {
                lines[MaxNodeLines - 1] = line;
            }
            else
            {
                lines.Add(line);
            }

            nodes.Add(new StationDialogueNode(node.Id, lines, node.Choices));
        }

        return CloneWithNodes(npc, nodes);
    }

    /// <summary>
    /// Добавляет в корневой узел диалога выбор «Есть поручение?» (<see cref="StationNpcAction.PersonalQuest"/>).
    /// Если у узла уже нет места (<see cref="MaxChoices"/>) или выбор уже добавлен — возвращает NPC как есть.
    /// </summary>
    /// <param name="npc">NPC из каталога (с памятью/слухами или без).</param>
    /// <param name="choiceText">Подпись выбора (по умолчанию «Есть поручение?»).</param>
    /// <returns>Копия NPC с дополнительным выбором или исходный NPC.</returns>
    public static StationNpc WithPersonalQuestChoice(StationNpc npc, string? choiceText = null)
    {
        ArgumentNullException.ThrowIfNull(npc);
        StationDialogueNode? root = npc.RootNode;
        if (root is null || root.Choices.Count >= MaxChoices)
        {
            return npc;
        }

        for (int i = 0; i < root.Choices.Count; i++)
        {
            if (root.Choices[i].Action == StationNpcAction.PersonalQuest)
            {
                return npc;
            }
        }

        string text = string.IsNullOrWhiteSpace(choiceText) ? "Есть поручение?" : choiceText;
        if (text.Length > MaxChoiceTextLength)
        {
            text = text[..MaxChoiceTextLength];
        }

        var choices = new List<StationDialogueChoice>(root.Choices.Count + 1);
        choices.AddRange(root.Choices);
        choices.Add(new StationDialogueChoice("quest.personal", text, null, StationNpcAction.PersonalQuest));

        var nodes = new List<StationDialogueNode>(npc.Nodes.Count);
        for (int i = 0; i < npc.Nodes.Count; i++)
        {
            StationDialogueNode node = npc.Nodes[i];
            nodes.Add(string.Equals(node.Id, npc.RootNodeId, StringComparison.Ordinal)
                ? new StationDialogueNode(node.Id, node.Lines, choices)
                : node);
        }

        return CloneWithNodes(npc, nodes);
    }

    private static string BuildMemoryLine(StationNpcRole role, NpcMemory memory)
    {
        switch (role)
        {
            case StationNpcRole.Bartender:
                if (memory.BarOrdersHere >= 3)
                {
                    return "Ты сегодня уже " + memory.BarOrdersHere.ToString(CultureInfo.InvariantCulture)
                        + " раз у стойки. Чай не заменяет сон, но помогает.";
                }

                if (BarMenu.Find(memory.LastHereItemId) is { } usual)
                {
                    return "Как обычно? " + usual.Name + " — " + usual.PriceCredits.ToString(CultureInfo.InvariantCulture)
                        + " кр. Здесь или с собой?";
                }

                if (BarMenu.Find(memory.LastTakeawayItemId) is { } takeaway)
                {
                    return "С прошлого раза помню: " + takeaway.Name + " с собой. Повторим?";
                }

                return "Снова ты. Компот «Тёмный Разрыв» всё ещё 6 кр. — здесь или с собой?";
            case StationNpcRole.Clerk:
                if (memory.ContractsAccepted > 0)
                {
                    return "Опять за контрактами? Оформлено уже "
                        + memory.ContractsAccepted.ToString(CultureInfo.InvariantCulture)
                        + ", печать ещё тёплая.";
                }

                return "Опять за контрактами? Доска та же, сроки те же — Архитектор не меняет привычек.";
            case StationNpcRole.Monk:
                return memory.SoulBackedUp
                    ? "Снова вы. Печать на месте? Бэкап души не имеет срока годности."
                    : "Снова вы. Исповедь во второй раз — это уже не грех, а отчётность.";
            case StationNpcRole.Preacher:
                return "Вы уже приходили. Второй визит — это уже не исповедь, а плановый аудит.";
            case StationNpcRole.Engineer:
                return "Снова ты. Бак помнит каждую заправку. Я, к сожалению, тоже.";
            case StationNpcRole.Passenger:
                return "Вы всё ещё здесь? А я всё ещё жду рейс. У нас с вами разный Архитектор.";
            default:
                return "Единица учёта распознана: визит №"
                    + (memory.PriorVisits + 1).ToString(CultureInfo.InvariantCulture) + ". Одобрение: условное.";
        }
    }

    /// <summary>
    /// Возвращает копию монаха с узлом <c>confess</c>, заменённым на шуточный «diff грехов смены» (A6):
    /// сдано/расторгнуто/просрочено, сожжённое топливо, заправка и буфет. Только косметика/текст.
    /// </summary>
    /// <param name="npc">NPC-монах из каталога (для других ролей возвращается как есть).</param>
    /// <param name="summary">Сводка смены из снимка или <see cref="PreRunConfession"/>.</param>
    /// <returns>NPC с обновлённым узлом <c>confess</c> (выборы и переходы сохраняются).</returns>
    public static StationNpc WithConfessionDiff(StationNpc npc, ConfessionSummary summary)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(summary);
        if (npc.Role != StationNpcRole.Monk)
        {
            return npc;
        }

        var nodes = new List<StationDialogueNode>(npc.Nodes.Count);
        foreach (StationDialogueNode node in npc.Nodes)
        {
            if (!string.Equals(node.Id, "confess", StringComparison.Ordinal))
            {
                nodes.Add(node);
                continue;
            }

            nodes.Add(new StationDialogueNode(node.Id, BuildConfessionLines(summary), node.Choices));
        }

        return CloneWithNodes(npc, nodes);
    }

    /// <summary>
    /// Возвращает копию бармена, у которого ветка <c>rumors</c> заменена на слухи «живой станции»
    /// из A-Life (трафик, дефицит, фракции, Архитектор, «Приход»). Для других ролей и пустого списка
    /// возвращает исходного NPC без изменений.
    /// </summary>
    /// <param name="npc">NPC из каталога (ожидается роль <see cref="StationNpcRole.Bartender"/>).</param>
    /// <param name="rumors">2–3 реплики-слуха из <c>LivingStationSnapshot.BartenderRumors</c>.</param>
    /// <returns>NPC с обновлённым узлом <c>rumors</c> (выборы и переходы сохраняются).</returns>
    public static StationNpc WithLivingStationRumors(StationNpc npc, IReadOnlyList<BartenderRumor>? rumors)
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (npc.Role != StationNpcRole.Bartender || rumors is null || rumors.Count == 0)
        {
            return npc;
        }

        var picked = new List<string>(MaxNodeLines);
        for (int i = 0; i < rumors.Count && picked.Count < MaxNodeLines; i++)
        {
            BartenderRumor? rumor = rumors[i];
            string text = (rumor?.Text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (text.Length > MaxLineLength)
            {
                text = text[..(MaxLineLength - 1)] + "…";
            }

            if (!picked.Contains(text))
            {
                picked.Add(text);
            }
        }

        if (picked.Count == 0)
        {
            return npc;
        }

        var lines = new List<string>(MaxNodeLines);
        if (picked.Count <= MaxNodeLines - 1)
        {
            lines.Add("Слухи сегодня такие:");
            lines.AddRange(picked);
        }
        else
        {
            lines.AddRange(picked);
        }

        var nodes = new List<StationDialogueNode>(npc.Nodes.Count);
        bool replaced = false;
        foreach (StationDialogueNode node in npc.Nodes)
        {
            if (!string.Equals(node.Id, "rumors", StringComparison.Ordinal))
            {
                nodes.Add(node);
                continue;
            }

            replaced = true;
            nodes.Add(new StationDialogueNode(node.Id, lines, node.Choices));
        }

        return replaced ? CloneWithNodes(npc, nodes) : npc;
    }

    private static IReadOnlyList<string> BuildConfessionLines(ConfessionSummary s)
    {
        if (!s.RunActive)
        {
            return new[]
            {
                "Смена ещё не открыта: в журнале ноль грехов. Девственная бухгалтерия.",
                "Как откроется — приходи: diff посчитаю по топливу, контрактам и буфету.",
            };
        }

        int total = s.MissionsFailed + s.MissionsAbandoned + s.MissionsExpired
            + (s.BarOrders > 0 ? 1 : 0)
            + (s.FuelBurned > 0.05 ? 1 : 0)
            + 1;
        string line1 = "Diff грехов: +сдано ×" + s.MissionsCompleted.ToString(CultureInfo.InvariantCulture)
            + ", −расторгнуто ×" + s.MissionsAbandoned.ToString(CultureInfo.InvariantCulture)
            + ", −просрочено ×" + s.MissionsExpired.ToString(CultureInfo.InvariantCulture) + ".";
        string line2 = "Топливо сожжено " + s.FuelBurned.ToString("0.0", CultureInfo.InvariantCulture)
            + " ед., заправка " + s.RefuelSpentCredits.ToString("0.##", CultureInfo.InvariantCulture)
            + " кр., буфет " + s.BarSpentCredits.ToString("0.##", CultureInfo.InvariantCulture) + " кр.";
        string line3 = "К списанию: " + total.ToString(CultureInfo.InvariantCulture)
            + " грех(ов). Печать «Бэкап сделан» — бесплатно.";
        if (line1.Length > MaxLineLength)
        {
            line1 = "Diff грехов: +×" + s.MissionsCompleted.ToString(CultureInfo.InvariantCulture)
                + " сдано, −×" + s.MissionsFailed.ToString(CultureInfo.InvariantCulture) + " провалено.";
        }

        if (line2.Length > MaxLineLength)
        {
            line2 = "Топливо " + s.FuelBurned.ToString("0.0", CultureInfo.InvariantCulture)
                + " ед., заправка " + s.RefuelSpentCredits.ToString("0.##", CultureInfo.InvariantCulture)
                + " кр., буфет " + s.BarSpentCredits.ToString("0.##", CultureInfo.InvariantCulture) + " кр.";
        }

        if (line3.Length > MaxLineLength)
        {
            line3 = "К списанию: " + total.ToString(CultureInfo.InvariantCulture) + ". Отпущение бесплатно.";
        }

        return new[] { line1, line2, line3 };
    }

    private static StationNpc CloneWithNodes(StationNpc npc, IReadOnlyList<StationDialogueNode> nodes)
        => new(
            npc.Id,
            npc.Role,
            npc.DisplayName,
            npc.RoleTitle,
            npc.Species,
            npc.Shtuka,
            npc.AccentRgb,
            npc.Portrait,
            npc.Greeting,
            npc.SmallTalk,
            npc.RootNodeId,
            nodes);

    /// <summary>Возвращает русскую подпись вида/расы NPC.</summary>
    /// <param name="species">Вид NPC.</param>
    public static string SpeciesLabelFor(StationNpcSpecies species) => species switch
    {
        StationNpcSpecies.Human => "человек",
        StationNpcSpecies.Reptilian => "рептилоид",
        StationNpcSpecies.Insectoid => "насекомоид",
        StationNpcSpecies.EnergyBeing => "энергетическая сущность",
        StationNpcSpecies.Cyborg => "киборг",
        _ => "неизвестно",
    };

    /// <summary>Русская фраза типа планеты для приветствий («пустынная планета», «газовый гигант», …).</summary>
    /// <param name="type">Тип планеты.</param>
    public static string PlanetTypePhrase(PlanetType type) => type switch
    {
        PlanetType.Rocky => "каменистая планета",
        PlanetType.GasGiant => "газовый гигант",
        PlanetType.Ice => "ледяная планета",
        PlanetType.Oceanic => "океаническая планета",
        PlanetType.Volcanic => "вулканическая планета",
        PlanetType.Toxic => "токсичная планета",
        PlanetType.Radioactive => "радиоактивная планета",
        PlanetType.Desert => "пустынная планета",
        PlanetType.Jungle => "джунглевая планета",
        PlanetType.Exotic => "экзотическая планета",
        _ => "неизвестная планета",
    };

    /// <summary>
    /// Проверяет целостность каталога (уникальность id, ссылки переходов, лимиты строк и выборов,
    /// наличие выхода из каждого узла) — пригодится для тестов и отладки контента.
    /// </summary>
    /// <returns>Список описаний ошибок; пустой список означает, что каталог корректен.</returns>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (Npcs.Count != StableIds.Count)
        {
            errors.Add($"Ожидалось NPC: {StableIds.Count}, получено: {Npcs.Count}.");
        }

        var npcIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Npcs.Count; i++)
        {
            StationNpc npc = Npcs[i];
            if (!npcIds.Add(npc.Id))
            {
                errors.Add($"Дублирующийся id NPC: «{npc.Id}».");
            }

            if (i < StableIds.Count && !string.Equals(npc.Id, StableIds[i], StringComparison.Ordinal))
            {
                errors.Add($"NPC №{i} имеет id «{npc.Id}» вместо стабильного «{StableIds[i]}».");
            }

            if (string.IsNullOrWhiteSpace(npc.DisplayName) || string.IsNullOrWhiteSpace(npc.RoleTitle)
                || string.IsNullOrWhiteSpace(npc.Shtuka) || string.IsNullOrWhiteSpace(npc.Greeting))
            {
                errors.Add($"NPC «{npc.Id}»: пустое имя, должность, штука или приветствие.");
            }

            if (npc.AccentRgb == 0)
            {
                errors.Add($"NPC «{npc.Id}»: не задан акцентный цвет.");
            }

            if (npc.Portrait.AccentRgb != npc.AccentRgb)
            {
                errors.Add($"NPC «{npc.Id}»: акцент портрета не совпадает с акцентом NPC.");
            }

            if (npc.SmallTalk.Count == 0)
            {
                errors.Add($"NPC «{npc.Id}»: нет бытовых реплик.");
            }

            if (npc.Nodes.Count < 3)
            {
                errors.Add($"NPC «{npc.Id}»: слишком короткое дерево диалога ({npc.Nodes.Count} узлов).");
            }

            if (npc.RootNode is null)
            {
                errors.Add($"NPC «{npc.Id}»: не найден корневой узел «{npc.RootNodeId}».");
                continue;
            }

            int totalLines = 0;
            var nodeIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (StationDialogueNode node in npc.Nodes)
            {
                if (string.IsNullOrWhiteSpace(node.Id) || !nodeIds.Add(node.Id))
                {
                    errors.Add($"NPC «{npc.Id}»: пустой или дублирующийся узел «{node.Id}».");
                    continue;
                }

                if (node.Lines.Count < 1 || node.Lines.Count > MaxNodeLines)
                {
                    errors.Add($"NPC «{npc.Id}»/{node.Id}: реплик {node.Lines.Count}, допустимо 1..{MaxNodeLines}.");
                }

                foreach (string line in node.Lines)
                {
                    totalLines++;
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        errors.Add($"NPC «{npc.Id}»/{node.Id}: пустая реплика.");
                    }
                    else if (line.Length > MaxLineLength)
                    {
                        errors.Add($"NPC «{npc.Id}»/{node.Id}: реплика длиннее {MaxLineLength} символов ({line.Length}).");
                    }
                }

                if (node.Choices.Count < 1 || node.Choices.Count > MaxChoices)
                {
                    errors.Add($"NPC «{npc.Id}»/{node.Id}: выборов {node.Choices.Count}, допустимо 1..{MaxChoices}.");
                }

                var nodeChoiceIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (StationDialogueChoice choice in node.Choices)
                {
                    if (string.IsNullOrWhiteSpace(choice.Id) || !nodeChoiceIds.Add(choice.Id))
                    {
                        errors.Add($"NPC «{npc.Id}»/{node.Id}: пустой или дублирующийся id выбора «{choice.Id}».");
                    }
                    else if (!choice.Id.StartsWith(npc.Id + ".", StringComparison.Ordinal))
                    {
                        errors.Add($"NPC «{npc.Id}»/{node.Id}: id выбора «{choice.Id}» без префикса роли.");
                    }

                    if (string.IsNullOrWhiteSpace(choice.Text) || choice.Text.Length > MaxChoiceTextLength)
                    {
                        errors.Add($"NPC «{npc.Id}»/{node.Id}: подпись выбора «{choice.Text}» пуста или длиннее {MaxChoiceTextLength}.");
                    }

                    if (choice.NextNodeId is not null)
                    {
                        if (npc.FindNode(choice.NextNodeId) is null)
                        {
                            errors.Add($"NPC «{npc.Id}»/{node.Id}: выбор «{choice.Id}» ведёт в несуществующий узел «{choice.NextNodeId}».");
                        }

                        if (string.Equals(choice.NextNodeId, node.Id, StringComparison.Ordinal))
                        {
                            errors.Add($"NPC «{npc.Id}»/{node.Id}: выбор «{choice.Id}» зациклен сам на себя.");
                        }
                    }
                }
            }

            if (totalLines < 8)
            {
                errors.Add($"NPC «{npc.Id}»: слишком мало текста диалогов ({totalLines} реплик).");
            }

            foreach (StationDialogueNode node in npc.Nodes)
            {
                if (!HasExit(npc, node.Id))
                {
                    errors.Add($"NPC «{npc.Id}»/{node.Id}: из узла нет выхода (закрытия диалога).");
                }
            }
        }

        return errors;
    }

    private static bool HasExit(StationNpc npc, string startNodeId)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        queue.Enqueue(startNodeId);
        while (queue.Count > 0)
        {
            string nodeId = queue.Dequeue();
            if (!visited.Add(nodeId))
            {
                continue;
            }

            StationDialogueNode? node = npc.FindNode(nodeId);
            if (node is null)
            {
                continue;
            }

            foreach (StationDialogueChoice choice in node.Choices)
            {
                if (choice.Action == StationNpcAction.Close)
                {
                    return true;
                }

                if (choice.NextNodeId is not null && !visited.Contains(choice.NextNodeId))
                {
                    queue.Enqueue(choice.NextNodeId);
                }
            }
        }

        return false;
    }

    private static StationNpc BuildClerk(DeterministicRandom rng, string station, string planetPhrase) => CreateNpc(
        ClerkId,
        StationNpcRole.Clerk,
        rng,
        new RoleTemplate(
            new[]
            {
                "Климент Тягомотов",
                "Варвара Пятнологих",
                "Порфирий Двухпечатный",
                "Зинаида Квитанция",
                "Клавдий Просрочкин",
                "Марфа Списания",
                "Эдуард Оконце",
                "Лукерья Форменная",
            },
            new[]
            {
                "Клерк контрактного окна",
                "Дежурный по доске контрактов",
                "Регистратор контрактов",
            },
            new[] { StationNpcSpecies.Human, StationNpcSpecies.Cyborg, StationNpcSpecies.Insectoid },
            new[]
            {
                "Считает ваши грехи в столбик, а контракты — в уме.",
                "Печать ставит быстрее, чем вы успеваете передумать.",
                "Улыбается только по регламенту: с 9:00 до 9:02.",
                "Знает, сколько у вас кредитов. И сколько останется.",
            },
            new[]
            {
                "Окно открыто. Лицо у меня тоже открыто, но это не обязательно.",
                "Контракты — это не долг, а возможность. Долг у вас отдельно.",
                "Станция «{station}», {planet}. Очередь общая, квитанции отдельные.",
            },
            new[]
            {
                "Три предложения — три способа не успеть к квоте.",
                "Сначала читайте срок, потом радуйтесь награде.",
                "Ручка привязана к стойке не из недоверия, а из опыта.",
            },
            new[] { 0x00E5E5u, 0x4DD0E1u, 0x80DEEAu }),
        station,
        planetPhrase,
        () =>
        {
            int shiftMinutes = (int)Math.Round(WorldSimulation.RunTimeLimitSeconds / 60.0, MidpointRounding.AwayFromZero);
            int quota = (int)Math.Round(WorldSimulation.RunQuotaCredits, MidpointRounding.AwayFromZero);
            string shiftLine = string.Format(
                CultureInfo.InvariantCulture,
                "Смена — {0}:00, квота — {1} кр. Сдал контракт — вернись на станцию (G).",
                shiftMinutes,
                quota);
            return new List<StationDialogueNode>
            {
                Node(
                    "root",
                    new[]
                    {
                        "Окно контрактов открыто. Не стойте под лампой — она показывает долги.",
                        "На доске три предложения: доставка, разведка и снабжение.",
                        "В работу берётся ровно одно. Архитектор не одобряет многозадачность.",
                    },
                    Choice("clerk.contracts", "Какие бывают контракты?", "contracts"),
                    Choice("clerk.rules", "Какие правила и штрафы?", "rules"),
                    Choice("clerk.open_board", "Открыть доску контрактов", null, StationNpcAction.OpenMissionBoard),
                    Choice("clerk.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "contracts",
                    new[]
                    {
                        "Доставка: груз виртуальный, ответственность реальная. Сел — и назад.",
                        "Разведка: три секунды в зоне сканирования. Планета сама всё расскажет.",
                        "Снабжение: купи товар на рынке (M) и отгрузи его на планету.",
                    },
                    Choice("clerk.open_board", "Открыть доску контрактов", null, StationNpcAction.OpenMissionBoard),
                    Choice("clerk.targets", "Что с целевыми планетами?", "targets"),
                    Choice("clerk.back", "Назад", "root"),
                    Choice("clerk.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "targets",
                    new[]
                    {
                        "Газовый гигант — не склад. На него — только разведка, без посадки.",
                        "Посадка — клавиша F. Сядешь на газовый гигант — станешь газом.",
                        "Автонавигация ведёт к цели, но акт подписываешь ты. Как и посадку.",
                    },
                    Choice("clerk.open_board", "Открыть доску", null, StationNpcAction.OpenMissionBoard),
                    Choice("clerk.back", "Назад", "root"),
                    Choice("clerk.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "rules",
                    new[]
                    {
                        "Один активный контракт. Сдать или расторгнуть можно только на станции.",
                        "Расторг — репутация минус три. Просрочка — минус пять. Бэкап не поможет.",
                        shiftLine,
                    },
                    Choice("clerk.open_board", "Открыть доску", null, StationNpcAction.OpenMissionBoard),
                    Choice("clerk.contracts", "Про типы контрактов", "contracts"),
                    Choice("clerk.back", "Назад", "root"),
                    Choice("clerk.leave", "Уйти", null, StationNpcAction.Close)),
            };
        });

    private static StationNpc BuildMonk(DeterministicRandom rng, string station, string planetPhrase) => CreateNpc(
        MonkId,
        StationNpcRole.Monk,
        rng,
        new RoleTemplate(
            new[]
            {
                "Отец Аудит",
                "Инок Дебет",
                "Схимник Кредит",
                "Отец Сверка",
                "Мать Амортизация",
                "Отец Балансовый",
                "Инокиня Приходная",
            },
            new[]
            {
                "Монах-бухгалтер · Приём грехов",
                "Бухгалтер-инок · Приём грехов",
            },
            new[] { StationNpcSpecies.Human, StationNpcSpecies.Cyborg },
            new[]
            {
                "Считает грехи в столбик; итог всегда сходится не в вашу пользу.",
                "Отпускает грехи только тем, кто сдал отчётность вовремя.",
                "Ведёт книгу учёта грехов. Закладка всегда на вашей странице.",
                "Молится шёпотом: громко — значит, уже претензия.",
            },
            new[]
            {
                "Приём грехов открыт. Исповедь — в двух экземплярах, заверенная.",
                "Грехи принимаю по будням. По праздникам — только перечень.",
                "Не стойте в очереди к Архитектору. Он всё равно на обеде.",
            },
            new[]
            {
                "Свечка горит ровно настолько, насколько хватает совести.",
                "Бэкап души сделан. Восстановление — по запросу, срок неизвестен.",
                "Не путайте десятину с чаевыми: десятину не возвращают.",
            },
            new[] { 0xB388FFu, 0xCE93D8u, 0xFFD166u }),
        station,
        planetPhrase,
        () => new List<StationDialogueNode>
        {
            Node(
                "root",
                new[]
                {
                    "Стойка «Приём грехов». Исповедь — в двух экземплярах, заверенная.",
                    "Я не сужу. Я провожу сверку и подшиваю дело в архив.",
                },
                Choice("monk.confess", "Исповедаться", "confess"),
                Choice("monk.absolution", "Как получить отпущение?", "absolution"),
                Choice("monk.lore", "Спросить про Архитектора", "lore"),
                Choice("monk.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "confess",
                new[]
                {
                    "Перечисли грехи. Топливо на молитве? Посадка на газовый гигант?",
                    "Просроченный контракт? Сходка без благословения? Здесь не судят.",
                },
                Choice("monk.confess.log", "Записать грехи в лог", "offline"),
                Choice("monk.absolution", "Про отпущение", "absolution"),
                Choice("monk.back", "Назад", "root"),
                Choice("monk.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "offline",
                new[]
                {
                    "Пиши грехи в лог и удаляй. Считается, что Архитектор видит diff.",
                    "Я тоже не читаю. Я только храню копии. На всякий случай.",
                },
                Choice("monk.blessing.accept", "Принять печать «Бэкап сделан»", "absolved", StationNpcAction.MonkBlessing),
                Choice("monk.back", "Назад", "root"),
                Choice("monk.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "absolution",
                new[]
                {
                    "Отпущение бесплатно: баланс не трогаю, благодать в кредитах не меряю.",
                    "Печать «Бэкап души сделан» — срок годности до конца смены.",
                },
                Choice("monk.blessing.accept", "Принять печать «Бэкап сделан»", "absolved", StationNpcAction.MonkBlessing),
                Choice("monk.back", "Назад", "root"),
                Choice("monk.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "absolved",
                new[]
                {
                    "Печать поставлена: «БЭКАП ДУШИ СДЕЛАН. ЖДИТЕ ВОССТАНОВЛЕНИЯ».",
                    "Баланс не изменился. Благодать — категория моральная, а не кредитная.",
                },
                Choice("monk.lore", "Спросить про Архитектора", "lore"),
                Choice("monk.confess", "Исповедаться", "confess"),
                Choice("monk.back", "Назад", "root"),
                Choice("monk.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "lore",
                new[]
                {
                    "Архитектор создал всё и ушёл в бессрочный отпуск. Тикет не рассмотрен.",
                    "Читать Технические Мануалы — ересь. Не читать — тоже, но дешевле.",
                    "Инопланетяне молятся тому же богу. Называют его Планировщик Ресурсов.",
                },
                Choice("monk.confess", "Исповедаться", "confess"),
                Choice("monk.back", "Назад", "root"),
                Choice("monk.leave", "Уйти", null, StationNpcAction.Close)),
        });

    private static StationNpc BuildBartender(DeterministicRandom rng, string station, string planetPhrase)
    {
        var rumorIndices = new List<int>(RumorPool.Count);
        for (int i = 0; i < RumorPool.Count; i++)
        {
            rumorIndices.Add(i);
        }

        rng.Shuffle(rumorIndices);
        string rumorA = RumorPool[rumorIndices[0]];
        string rumorB = RumorPool[rumorIndices[1]];

        return CreateNpc(
            BartenderId,
            StationNpcRole.Bartender,
            rng,
            new RoleTemplate(
                new[]
                {
                    "Зиновий Плесень",
                    "Мадам Брожение",
                    "Гектор Кубик",
                    "Фея Компота",
                    "Кузьма Половник",
                    "Роза Тарелкина",
                    "Тимофей Настой",
                },
                new[]
                {
                    "Бармен-кастелян · столовая и слухи",
                    "Содержатель столовой · слухи по акции",
                },
                new[] { StationNpcSpecies.Human, StationNpcSpecies.Reptilian, StationNpcSpecies.Insectoid, StationNpcSpecies.Cyborg },
                new[]
                {
                    "Помнит все слухи станции и половину из них сам и придумал.",
                    "Набирает компот из того, что не долили в бак.",
                    "Слышит каждый разговор. Особенно тот, где вы считаете кредиты.",
                    "Протирает один и тот же стакан. Он всегда чистый. В этом и фокус.",
                },
                new[]
                {
                    "Столовая открыта, кухня закрыта, но это одно и то же помещение.",
                    "Компот «Тёмный Разрыв» свежий. Настолько, насколько свежа тишина.",
                    "Садитесь, пилот. Слухи сегодня по акции: три за одну репутацию.",
                },
                new[]
                {
                    "Бар — лучшее место для слухов: тут врут даже стены.",
                    "Компот не лечит. Зато напоминает, что бывает и хуже.",
                    "Кружка чистая. Скажите спасибо Архитектору: он придумал мыло.",
                },
                new[] { 0xFF9A3Du, 0xFFB347u, 0xFF7F50u }),
            station,
            planetPhrase,
            () => new List<StationDialogueNode>
            {
                Node(
                    "root",
                    new[]
                    {
                        "Столовая открыта, кухня закрыта, но это одно и то же помещение.",
                        "Садись. Компот «Тёмный Разрыв» — на вкус как тишина между галактиками.",
                    },
                    Choice("bartender.rumors", "Какие слышны слухи?", "rumors"),
                    Choice("bartender.drink", "Что посоветуешь выпить?", "drink"),
                    Choice("bartender.lore", "Что говорят об Архитекторе?", "lore"),
                    Choice("bartender.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "rumors",
                    new[]
                    {
                        "Слухи сегодня такие:",
                        rumorA,
                        rumorB,
                    },
                    Choice("bartender.drink", "Что посоветуешь выпить?", "drink"),
                    Choice("bartender.back", "Назад", "root"),
                    Choice("bartender.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "drink",
                    new[]
                    {
                        "Чай — 8 кр., компот — 6 кр., борщ — 15 кр. Здесь или с собой?",
                        "Всё, кроме борща, можно здесь или с собой. Борщ — только здесь.",
                    },
                    Choice("bartender.order", "Сделать заказ (здесь или с собой)", null, StationNpcAction.BarOrder),
                    Choice("bartender.drink.kompot", "Компот «Тёмный Разрыв»", "kompot"),
                    Choice("bartender.drink.tea", "Чай «Калибровка Души»", "tea"),
                    Choice("bartender.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "kompot",
                    new[]
                    {
                        "На вкус как тишина между галактиками. Двадцать лет выдержки в вакууме.",
                        "Шесть кредитов — и он твой. Здесь или с собой, решай.",
                    },
                    Choice("bartender.order", "Сделать заказ (здесь или с собой)", null, StationNpcAction.BarOrder),
                    Choice("bartender.drink.tea", "Чай «Калибровка Души»", "tea"),
                    Choice("bartender.back", "Назад", "root"),
                    Choice("bartender.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "tea",
                    new[]
                    {
                        "Тёплый. Медитация в кружке: второй глоток — как молитва.",
                        "Восемь кредитов. Третий глоток — незакрытый тикет. Здесь или с собой?",
                    },
                    Choice("bartender.order", "Сделать заказ (здесь или с собой)", null, StationNpcAction.BarOrder),
                    Choice("bartender.drink.kompot", "Компот «Тёмный Разрыв»", "kompot"),
                    Choice("bartender.back", "Назад", "root"),
                    Choice("bartender.leave", "Уйти", null, StationNpcAction.Close)),
                Node(
                    "lore",
                    new[]
                    {
                        "Бармены знают всё. Просто Архитектор не занёс это в реестр слухов.",
                        "Он в отпуске и не отвечает на молитвы: включил режим «не беспокоить».",
                        "А инопланетяне зовут его Планировщик Ресурсов. Вкусы у всех разные.",
                    },
                    Choice("bartender.rumors", "Какие слышны слухи?", "rumors"),
                    Choice("bartender.back", "Назад", "root"),
                    Choice("bartender.leave", "Уйти", null, StationNpcAction.Close)),
            });
    }

    private static StationNpc BuildEngineer(DeterministicRandom rng, string station, string planetPhrase) => CreateNpc(
        EngineerId,
        StationNpcRole.Engineer,
        rng,
        new RoleTemplate(
            new[]
            {
                "Дядя Шпунт",
                "Клёпка-9000",
                "Мастер Гайка",
                "Ржавый Борис",
                "Сварщица Искра",
                "Прокопий Домкрат",
                "Заклёпка-7",
            },
            new[]
            {
                "Механик-заправщик · док",
                "Инженер дока · топливо и корабли",
            },
            new[] { StationNpcSpecies.Cyborg, StationNpcSpecies.Human, StationNpcSpecies.Insectoid },
            new[]
            {
                "Чинит всё, кроме собственной гарантии.",
                "Различает топливо на вкус. Не спрашивайте, как именно.",
                "Считает, что стук — это диагностика, а тишина — уже приговор.",
                "Носит каску с лампочкой, которая горит от веры в лучшее.",
            },
            new[]
            {
                "Док на связи. Если дымит — штатно. Если горит — читайте Мануалы.",
                "Заправка, топливо, мелкий ремонт. Всё по прайсу Архитектора.",
                "Слышал, ваш бак дышит на ладан? Сейчас посмотрим.",
            },
            new[]
            {
                "Топливо — это не роскошь, а разница между орбитой и астероидом.",
                "Каска на мне не для красоты. Хотя и для неё тоже.",
                "Гайка лишняя не бывает. Бывает, что ещё не подошла.",
            },
            new[] { 0x7DFF5Au, 0x8BC34Au, 0x00E676u }),
        station,
        planetPhrase,
        () => new List<StationDialogueNode>
        {
            Node(
                "root",
                new[]
                {
                    "Док, заправка, мелкий ремонт. Крупный ремонт — это уже к Архитектору.",
                    "Что интересует, пилот? Топливо или корабль?",
                },
                Choice("engineer.fuel", "Как заправиться?", "fuel"),
                Choice("engineer.ship", "Что за «Каскадёр»?", "ship"),
                Choice("engineer.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "fuel",
                new[]
                {
                    "Бак — 50 единиц. Заправка — R на станции: три кредита за единицу.",
                    "Цена — ceil((50 − остаток) × 3). Округление вверх, как и все обещания.",
                    "Вне станции R не сработает: сначала стыковка (G), потом топливо.",
                },
                Choice("engineer.ship", "Что за «Каскадёр»?", "ship"),
                Choice("engineer.back", "Назад", "root"),
                Choice("engineer.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "ship",
                new[]
                {
                    "«Каскадёр» — народное имя автопосадки: заходит сам, но спросит трижды.",
                    "Автонавигация ведёт до орбиты. Стыковку (G) и посадку (F) жми сам.",
                    "Суперкруиз — X, до 1 AU/с. Газовый гигант — не аэродром, а крематорий.",
                },
                Choice("engineer.fuel", "Как заправиться?", "fuel"),
                Choice("engineer.gas", "Можно ли сесть на газовый гигант?", "gas"),
                Choice("engineer.back", "Назад", "root"),
                Choice("engineer.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "gas",
                new[]
                {
                    "На газовый гигант не садятся. Только разведка с орбиты, без посадки.",
                    "Хочешь жить — целься в твёрдую планету. И держи F до касания.",
                },
                Choice("engineer.ship", "Назад к кораблю", "ship"),
                Choice("engineer.back", "Назад", "root"),
                Choice("engineer.leave", "Уйти", null, StationNpcAction.Close)),
        });

    private static StationNpc BuildPassenger(DeterministicRandom rng, string station, string planetPhrase) => CreateNpc(
        PassengerId,
        StationNpcRole.Passenger,
        rng,
        new RoleTemplate(
            new[]
            {
                "Семён Ожидающий",
                "Аглая С Чемоданом",
                "Гость Из Очереди",
                "Тимофей Безрейсовый",
                "Клара Пересадка",
                "Марк Наскале",
                "Элеонора Терпеливая",
            },
            new[]
            {
                "Пассажир, ожидающий рейс",
                "Вечный ожидающий у шлюза",
            },
            new[] { StationNpcSpecies.Human, StationNpcSpecies.Reptilian, StationNpcSpecies.EnergyBeing },
            new[]
            {
                "Ждёт рейс с позапрошлой смены и уже привык.",
                "Чемодан у него один. Претензий — вагон.",
                "Считает, что табло врёт, и это его личная заслуга.",
                "Умеет жаловаться так, что даже дроны сочувствуют.",
            },
            new[]
            {
                "Третий час жду шлюз. Табло говорит «по расписанию», расписание молчит.",
                "Вы пилот? Нет? Всё равно расскажу, как всё плохо.",
                "Не наступайте на чемодан. Он не мой. Он сам меня нашёл.",
            },
            new[]
            {
                "Табло мигает. Наверное, сочувствует.",
                "Когда объявят посадку, я уже буду знать всё о вашем корабле.",
                "Говорят, на других станциях очередь движется. Врут, конечно.",
            },
            new[] { 0x2EC4B6u, 0x4DB6ACu, 0x80CBC4u }),
        station,
        planetPhrase,
        () => new List<StationDialogueNode>
        {
            Node(
                "root",
                new[]
                {
                    "Третий час жду шлюз. Табло говорит «по расписанию», расписание молчит.",
                    "Вы пилот? Нет? Всё равно расскажу, как всё плохо.",
                },
                Choice("passenger.complain", "На что жалуетесь?", "complain"),
                Choice("passenger.rumor", "Что слышно на станции?", "rumor"),
                Choice("passenger.advice", "Держитесь. Скоро посадка.", "advice"),
                Choice("passenger.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "complain",
                new[]
                {
                    "Кредитов нет, рейса нет, чемодан потеряли ещё до Разрыва.",
                    "Говорят, Архитектор сделал бэкап моей души. Восстановит — и полетел бы.",
                    "А вы садитесь на планету за восемь секунд. Мне бы так: сел и сидишь.",
                },
                Choice("passenger.rumor", "Что слышно на станции?", "rumor"),
                Choice("passenger.back", "Назад", "root"),
                Choice("passenger.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "rumor",
                new[]
                {
                    "В соседнем доке «сходка»: четверо на одном корабле, один штурвал.",
                    "Пока не поделили добычу — почти друзья. Потом — почти враги.",
                    "Говорят, на станциях скоро будет чем заняться и кроме очереди.",
                },
                Choice("passenger.complain", "На что жалуетесь?", "complain"),
                Choice("passenger.back", "Назад", "root"),
                Choice("passenger.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "advice",
                new[]
                {
                    "Спасибо. Мне бы только до шлюза доползти, а там уж как-нибудь.",
                    "Увидите мой чемодан — скажите, что я его всё ещё жду.",
                },
                Choice("passenger.complain", "На что жалуетесь?", "complain"),
                Choice("passenger.back", "Назад", "root"),
                Choice("passenger.leave", "Уйти", null, StationNpcAction.Close)),
        });

    private static StationNpc BuildPreacher(DeterministicRandom rng, string station, string planetPhrase) => CreateNpc(
        PreacherId,
        StationNpcRole.Preacher,
        rng,
        new RoleTemplate(
            new[]
            {
                "Отец Харизм",
                "Проповедник Терминал",
                "Сестра Догма",
                "Брат Мануал",
                "Отец Десятина",
                "Отец-Настоятель",
                "Странствующий Клирик",
            },
            new[]
            {
                "Уличный проповедник Вселенского Православия",
                "Отец-настоятель · Вселенское Православие",
                "Миссионер · Вселенское Православие",
            },
            new[] { StationNpcSpecies.Human, StationNpcSpecies.Reptilian, StationNpcSpecies.EnergyBeing },
            new[]
            {
                "Проповедует у шлюза: там больше всего грешников и пассажиров.",
                "Цитирует Мануалы по памяти. К счастью, никто не может проверить.",
                "Считает, что нимб — это просто хорошо откалиброванная антенна.",
                "Раздаёт благословения. Сдачу не даёт.",
            },
            new[]
            {
                "Брат, постойте на минуту! Это минута спасения, а не поборов.",
                "Вселенское Православие открыто для всех разумных форм жизни. И пилотов.",
                "Слышите тишину? Это Архитектор проверяет, кто оплатил связь.",
            },
            new[]
            {
                "Не читайте Мануалы. Но если прочли — покайтесь и сотрите лог.",
                "Калибровка Души — десять минут тишины. Сегодня — по расписанию.",
                "Причастие Данными круглосуточно. Файлы можно не открывать.",
            },
            new[] { 0xFFD166u, 0xFFC857u, 0xE6B800u }),
        station,
        planetPhrase,
        () => new List<StationDialogueNode>
        {
            Node(
                "root",
                new[]
                {
                    "Вселенское Православие — для всех: людей, рептилоидов, энергетиков.",
                    "Молятся все одному Архитектору. Просто переводы Мануалов разные.",
                },
                Choice("preacher.dogma", "Какие догматы?", "dogma"),
                Choice("preacher.manual", "Что в Мануалах?", "manual"),
                Choice("preacher.tithe", "А десятина обязательна?", "tithe"),
                Choice("preacher.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "dogma",
                new[]
                {
                    "Архитектор создал всё и ушёл в бессрочный отпуск. Тикет не рассмотрен.",
                    "Смерть — плановое завершение сессии. Бэкап души сделан. Когда — секрет.",
                    "Калибровка Души — просто сидеть в тишине. Лучше не в скафандре.",
                },
                Choice("preacher.manual", "Что в Мануалах?", "manual"),
                Choice("preacher.back", "Назад", "root"),
                Choice("preacher.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "manual",
                new[]
                {
                    "Мануалы написаны на древнем языке. Никто не понимает. Зато свято.",
                    "Орден Хранителей бережёт их от чтения. Знание — грех на максималках.",
                    "Причастие Данными: загрузил больше файлов — стал святее. Их не читают.",
                },
                Choice("preacher.dogma", "Какие догматы?", "dogma"),
                Choice("preacher.back", "Назад", "root"),
                Choice("preacher.leave", "Уйти", null, StationNpcAction.Close)),
            Node(
                "tithe",
                new[]
                {
                    "Десятина — дело добровольное. Просто все добровольно её и платят.",
                    "Считай не кредиты, а грехи. Монах на стойке уже открыл по тебе лист.",
                },
                Choice("preacher.dogma", "Какие догматы?", "dogma"),
                Choice("preacher.back", "Назад", "root"),
                Choice("preacher.leave", "Уйти", null, StationNpcAction.Close)),
        });

    private static StationNpc BuildStationAi(DeterministicRandom rng, string station, string planetPhrase) => CreateNpc(
        StationAiId,
        StationNpcRole.StationAi,
        rng,
        new RoleTemplate(
            new[]
            {
                "Терминал «ПОРЯДОК-7»",
                "Распорядитель «УСТАВ-12»",
                "Станционный мозг «ТИШИНА»",
                "Терминал «РЕГЛАМЕНТ-3»",
            },
            new[]
            {
                "Станционный распорядитель · голосовой терминал",
                "Административный интеллект станции",
            },
            new[] { StationNpcSpecies.Cyborg, StationNpcSpecies.EnergyBeing },
            new[]
            {
                "Говорит с вами вежливее, чем с собственной перегрузкой.",
                "Регистрирует каждый шаг. Особенно те, о которых вы жалеете.",
                "Считает тишину в очереди формой согласия с регламентом.",
                "Отвечает на вопросы по уставу. Устав отвечает не всегда.",
            },
            new[]
            {
                "Терминал «{station}» приветствует пилота. Ваш визит зарегистрирован.",
                "Добро пожаловать на «{station}». Пожалуйста, не создавайте прецедентов.",
                "Регистрация завершена. Жалобы направлены в отдел жалоб. Он закрыт.",
            },
            new[]
            {
                "Ваш визит учтён. Спасибо, что существуете по регламенту.",
                "Напоминание: улыбка в помещении не является нарушением. Пока.",
                "Время ожидания в очереди не подлежит обжалованию.",
            },
            new[] { 0x4DA3FFu, 0x64B5F6u, 0x9FA8DAu }),
        station,
        planetPhrase,
        () =>
        {
            int shiftMinutes = (int)Math.Round(WorldSimulation.RunTimeLimitSeconds / 60.0, MidpointRounding.AwayFromZero);
            int quota = (int)Math.Round(WorldSimulation.RunQuotaCredits, MidpointRounding.AwayFromZero);
            string statusLine = string.Format(
                CultureInfo.InvariantCulture,
                "Смена пилота — {0}:00, квота — {1} кр. Удачи, единица учёта.",
                shiftMinutes,
                quota);
            return new List<StationDialogueNode>
            {
                Node(
                    "root",
                    new[]
                    {
                        "Терминал станции приветствует пилота. Ваш визит зарегистрирован.",
                        "Не трогайте панели. Они отвечают на прикосновения через двести лет.",
                    },
                    Choice("station_ai.status", "Запросить статус станции", "status"),
                    Choice("station_ai.rules", "Правила пребывания", "rules"),
                    Choice("station_ai.rumor", "Что происходит в доках?", "rumor"),
                    Choice("station_ai.leave", "Завершить сеанс", null, StationNpcAction.Close)),
                Node(
                    "status",
                    new[]
                    {
                        "Шлюзы: три. Открыт один. Остальные открыты для отчётности.",
                        "Док свободен. Рынок работает. Бар работает по документам.",
                        statusLine,
                    },
                    Choice("station_ai.rules", "Правила пребывания", "rules"),
                    Choice("station_ai.back", "Назад", "root"),
                    Choice("station_ai.leave", "Завершить сеанс", null, StationNpcAction.Close)),
                Node(
                    "rules",
                    new[]
                    {
                        "Не бегать. Не садиться на газовые гиганты. Десятину не обсуждать.",
                        "Не парковать корабль в баре. Не кормить дрон. Мануалы вслух не читать.",
                    },
                    Choice("station_ai.status", "Запросить статус станции", "status"),
                    Choice("station_ai.back", "Назад", "root"),
                    Choice("station_ai.leave", "Завершить сеанс", null, StationNpcAction.Close)),
                Node(
                    "rumor",
                    new[]
                    {
                        "В доках «сходка»: пилоты делят один борт. Соцэксперимент одобрен.",
                        "Пассажир у шлюза ждёт рейс с позапрошлой смены. Не подавайте виду.",
                        "Бармен разливает слухи. Монах списывает грехи. Инженер чинит остатки.",
                    },
                    Choice("station_ai.status", "Запросить статус станции", "status"),
                    Choice("station_ai.back", "Назад", "root"),
                    Choice("station_ai.leave", "Завершить сеанс", null, StationNpcAction.Close)),
            };
        });

    private static StationNpc CreateNpc(
        string id,
        StationNpcRole role,
        DeterministicRandom rng,
        RoleTemplate template,
        string station,
        string planetPhrase,
        Func<List<StationDialogueNode>> buildNodes)
    {
        string name = rng.Pick(template.Names);
        string roleTitle = rng.Pick(template.Titles);
        StationNpcSpecies species = rng.Pick(template.SpeciesPool);
        string shtuka = ResolveTokens(rng.Pick(template.Shtukas), station, planetPhrase);
        string greeting = ResolveTokens(rng.Pick(template.Greetings), station, planetPhrase);
        uint accent = rng.Pick(template.Accents);

        var smallTalkPool = new List<string>(template.SmallTalk);
        rng.Shuffle(smallTalkPool);
        var smallTalk = new List<string>(Math.Min(2, smallTalkPool.Count));
        for (int i = 0; i < smallTalkPool.Count && i < 2; i++)
        {
            smallTalk.Add(ResolveTokens(smallTalkPool[i], station, planetPhrase));
        }

        NpcPortrait portrait = BuildPortrait(species, role, accent, rng);
        List<StationDialogueNode> nodes = buildNodes();
        return new StationNpc(
            id,
            role,
            ResolveTokens(name, station, planetPhrase),
            roleTitle,
            species,
            shtuka,
            accent,
            portrait,
            greeting,
            smallTalk,
            "root",
            nodes);
    }

    private static NpcPortrait BuildPortrait(StationNpcSpecies species, StationNpcRole role, uint accent, DeterministicRandom rng)
    {
        uint skin = species switch
        {
            StationNpcSpecies.Human => rng.Pick(new[] { 0xF2C9A0u, 0xE0AC7Eu, 0xC68863u, 0x8D5524u }),
            StationNpcSpecies.Reptilian => rng.Pick(new[] { 0x6FBF73u, 0x4E9A58u, 0x8FBC5Au }),
            StationNpcSpecies.Insectoid => rng.Pick(new[] { 0xB58A5Au, 0x7A5C3Eu, 0xA1887Fu }),
            StationNpcSpecies.EnergyBeing => rng.Pick(new[] { 0x7DE8FFu, 0xB388FFu, 0xFFE082u }),
            _ => rng.Pick(new[] { 0xB0BEC5u, 0x90A4AEu, 0xCFD8DCu }),
        };

        uint hair = species switch
        {
            StationNpcSpecies.Human => rng.Pick(new[] { 0x2B2B2Bu, 0x6D4C41u, 0xB71C1Cu, 0xD7CCC8u }),
            StationNpcSpecies.Reptilian => rng.Pick(new[] { 0x2E7D32u, 0x1B5E20u }),
            StationNpcSpecies.Insectoid => 0x3E2723u,
            StationNpcSpecies.EnergyBeing => accent,
            _ => rng.Pick(new[] { 0x546E7Au, 0x37474Fu }),
        };

        uint eye = rng.Pick(new[] { 0xFFF59Du, 0x80DEEAu, 0xFF5252u, 0xFFFFFFu });
        int headShape = rng.NextInt(0, 3);

        int eyes;
        if (species == StationNpcSpecies.Cyborg || role == StationNpcRole.StationAi)
        {
            eyes = rng.NextBool(0.75) ? 1 : 0;
        }
        else if (species == StationNpcSpecies.Insectoid)
        {
            eyes = rng.NextBool(0.75) ? 2 : 0;
        }
        else if (species == StationNpcSpecies.EnergyBeing)
        {
            eyes = rng.NextBool(0.5) ? 1 : 3;
        }
        else
        {
            eyes = rng.NextInt(0, 2) == 0 ? 0 : 3;
        }

        int mouth;
        if (role == StationNpcRole.Monk)
        {
            mouth = 2;
        }
        else if (species == StationNpcSpecies.Insectoid)
        {
            mouth = 3;
        }
        else
        {
            mouth = rng.NextInt(0, 2);
        }

        int headgear = role switch
        {
            StationNpcRole.Monk => 1,
            StationNpcRole.Engineer => 2,
            StationNpcRole.StationAi => 3,
            StationNpcRole.Preacher => rng.NextInt(0, 2) == 0 ? 5 : 1,
            StationNpcRole.Bartender => rng.NextInt(0, 3) == 0 ? 4 : 0,
            StationNpcRole.Passenger => rng.NextInt(0, 3) == 0 ? 0 : 4,
            _ => rng.NextInt(0, 2) == 0 ? 0 : 4,
        };

        // Энергетической сущности не идёт тканевая шапка или куколь — заменяем на нимб.
        if (species == StationNpcSpecies.EnergyBeing && headgear is 1 or 2 or 4)
        {
            headgear = role == StationNpcRole.Preacher ? 5 : 0;
        }

        return new NpcPortrait(species, headShape, eyes, mouth, headgear, skin, hair, accent, eye);
    }

    private static string ResolveTokens(string text, string station, string planetPhrase)
        => text.Replace("{station}", station, StringComparison.Ordinal)
            .Replace("{planet}", planetPhrase, StringComparison.Ordinal);

    private static StationDialogueNode Node(string id, string[] lines, params StationDialogueChoice[] choices)
        => new(id, lines, choices);

    private static StationDialogueChoice Choice(
        string id,
        string text,
        string? nextNodeId = null,
        StationNpcAction action = StationNpcAction.None)
        => new(id, text, nextNodeId, action);

    private sealed record RoleTemplate(
        string[] Names,
        string[] Titles,
        StationNpcSpecies[] SpeciesPool,
        string[] Shtukas,
        string[] Greetings,
        string[] SmallTalk,
        uint[] Accents);
}
