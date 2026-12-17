using System;
using System.Collections.Generic;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Commands;

/// <summary>
/// Каталог читов и отладочных команд Dark Space, адаптированный под наши системы и лор.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — только данные. Команды не выполняются: они описывают намерение, права,
/// подтверждение, опасность и метку аудита для будущих слоёв UI/чата/песочницы.
/// </para>
/// <para>
/// Имена и алиасы уникальны без учёта регистра. Русские алиасы нужны для локализации
/// подсказок, английские — для привычного ввода.
/// </para>
/// </remarks>
public static class CommandCatalog
{
    private const CommandSafety WorldChange = CommandSafety.SandboxOnly
        | CommandSafety.NoAchievements
        | CommandSafety.ChangesWorld;

    private const CommandSafety DebugChange = CommandSafety.SandboxOnly
        | CommandSafety.NoAchievements
        | CommandSafety.Debug;

    private const CommandSafety SaveChange = CommandSafety.SandboxOnly
        | CommandSafety.NoAchievements
        | CommandSafety.ChangesSave
        | CommandSafety.Debug;

    /// <summary>Все команды каталога в порядке объявления.</summary>
    public static IReadOnlyList<CommandDefinition> All => CommandRegistry.Default.All;

    /// <summary>Находит команду по ключу или алиасу без учёта регистра.</summary>
    /// <param name="name">Имя без слэша.</param>
    public static CommandDefinition? Find(string? name) => CommandRegistry.Default.Find(name);

    /// <summary>Проверяет, известна ли команда каталогу.</summary>
    /// <param name="name">Имя без слэша.</param>
    public static bool Contains(string? name) => Find(name) is not null;

    /// <summary>Возвращает подсказки автодополнения по префиксу.</summary>
    /// <param name="prefix">Префикс имени (может начинаться со слэша).</param>
    /// <param name="max">Максимум подсказок.</param>
    public static IReadOnlyList<CommandSuggestion> Complete(string? prefix, int max = CommandLimits.MaxSuggestions)
        => CommandRegistry.Default.Complete(prefix, max);

    /// <summary>Возвращает подсказки для значения аргумента.</summary>
    /// <param name="definition">Команда.</param>
    /// <param name="argumentIndex">Индекс аргумента.</param>
    /// <param name="prefix">Префикс значения.</param>
    /// <param name="max">Максимум подсказок.</param>
    public static IReadOnlyList<string> CompleteArguments(
        CommandDefinition definition,
        int argumentIndex,
        string? prefix,
        int max = CommandLimits.MaxSuggestions)
        => CommandRegistry.Default.CompleteArguments(definition, argumentIndex, prefix, max);

    /// <summary>Форматирует справку по каталогу, при необходимости — по одной категории.</summary>
    /// <param name="category">Категория или <see langword="null"/> для всех.</param>
    public static string FormatHelp(CommandCategory? category = null) => CommandRegistry.Default.FormatHelp(category);

    internal static CommandDefinition[] CreateDefinitions()
    {
        var result = new List<CommandDefinition>
        {
            Def("cheatHelp", "commands,cheats,команды,читы",
                CommandCategory.Meta,
                "Справка по читам и отладочным командам.",
                "/cheatHelp flyto",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.None, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Text("command", false, "Команда для подробной справки.")),

            Def("addCargo", "addcargo,добавитьгруз,груз",
                CommandCategory.Spawn,
                "Добавить в трюм животных, растения, редкий товар или заполнить слот.",
                "/addCargo rare 10",
                PlayerRole.Host, true, SandboxFeature.SpawnItems, SandboxPermission.Spawn, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.Spawn,
                SandboxOperationKind.GrantItem,
                CommandArgumentDefinition.Choice(
                    "kind", true, "Что добавить в трюм.",
                    CommandChoice.Of("animal", "животное", "животные"),
                    CommandChoice.Of("plant", "растение", "растения"),
                    CommandChoice.Of("rare", "редкость", "редкий"),
                    CommandChoice.Of("slot", "слот")),
                CommandArgumentDefinition.Integer(
                    "count", false, "Количество единиц груза.", 1, CommandLimits.MaxCargoCount, 1)),

            Def("listSpecies", "listspecies,species,виды,списоквидов",
                CommandCategory.Debug,
                "Показать известные виды животных и растений.",
                "/listSpecies",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.Debug, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation),

            Def("listEmpires", "listempires,empires,империи,списокимперий",
                CommandCategory.Debug,
                "Показать известные империи и их отношение к игроку.",
                "/listEmpires",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.Debug, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation),

            Def("solarRollover", "solarrollover,солнечныйпереворот,солнцеворот",
                CommandCategory.World,
                "Пересчитать солнечные сутки и сдвинуть освещение системы.",
                "/solarRollover",
                PlayerRole.Host, true, SandboxFeature.TimeAcceleration, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation),

            Def("picking", "picking,выбор,пикинг",
                CommandCategory.Debug,
                "Включить или выключить отладочный выбор объектов.",
                "/picking on",
                PlayerRole.Developer, true, SandboxFeature.DebugOverlays, SandboxPermission.UseFeatures, false,
                CommandDanger.Low, DebugChange, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Boolean("state", false, "Состояние выбора.", true)),

            Def("debugUI", "debugui,дебагуи",
                CommandCategory.Debug,
                "Показать или скрыть отладочный оверлей интерфейса.",
                "/debugUI on",
                PlayerRole.Developer, true, SandboxFeature.DebugOverlays, SandboxPermission.UseFeatures, false,
                CommandDanger.Low, DebugChange, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Boolean("state", false, "Состояние оверлея.", true)),

            Def("debug", "debug,дебаг",
                CommandCategory.Debug,
                "Вывести отладочные счётчики, отношения или сведения о планете.",
                "/debug counts",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Choice(
                    "mode", true, "Что показать.",
                    CommandChoice.Of("counts", "счетчики", "счётчики"),
                    CommandChoice.Of("relationship", "отношения"),
                    CommandChoice.Of("planet", "планета"))),

            Def("trade", "trade,торговля,торг",
                CommandCategory.Economy,
                "Открыть торговый экран или запросить торговые сведения.",
                "/trade",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.None, CommandAuditKind.Economy,
                SandboxOperationKind.UnknownOperation),

            Def("rares", "rares,редкости,редкие",
                CommandCategory.Economy,
                "Показать редкие товары и особые ресурсы поблизости.",
                "/rares",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.None, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation),

            DefRule("flyto", "flyto,лететь,флайту",
                CommandCategory.Travel,
                "Перелететь к особому объекту: чёрной дыре, центру галактики, двойной звезде, империи, Архитектору, Солнцу или дому.",
                "/flyto sol",
                PlayerRole.Host, true, SandboxFeature.Teleport, SandboxPermission.Teleport, true,
                CommandDanger.High, WorldChange, CommandAuditKind.Travel,
                SandboxOperationKind.Teleport, CommandRule.FlyToStarName,
                CommandArgumentDefinition.Choice(
                    "target", true, "Куда лететь.",
                    CommandChoice.Of("bh", "blackhole", "чд", "чернаядыра", "чёрнаядыра"),
                    CommandChoice.Of("pp", "protostar", "протозвезда"),
                    CommandChoice.Of("gc", "galacticcore", "центргалактики"),
                    CommandChoice.Of("oo", "oo-star", "звезда-oo"),
                    CommandChoice.Of("og", "og-star", "звезда-og"),
                    CommandChoice.Of("om", "om-star", "звезда-om"),
                    CommandChoice.Of("gg", "gg-star", "звезда-gg"),
                    CommandChoice.Of("gm", "gm-star", "звезда-gm"),
                    CommandChoice.Of("mm", "mm-star", "звезда-mm"),
                    CommandChoice.Of("civ", "civilization", "цивилизация"),
                    CommandChoice.Of("tribe", "племя"),
                    CommandChoice.Of("empire", "империя"),
                    CommandChoice.Of("archi", "architect", "архитектор", "рай"),
                    CommandChoice.Of("sol", "sol", "солнце", "солнечнаясистема"),
                    CommandChoice.Of("star", "звезда"),
                    CommandChoice.Of("home", "дом", "домой", "родная")),
                CommandArgumentDefinition.Text("name", false, "Имя звезды для цели star.")),

            Def("ourSystem", "oursystem,нашасистема,домой",
                CommandCategory.Travel,
                "Перелететь в домашнюю систему игрока.",
                "/ourSystem",
                PlayerRole.Host, true, SandboxFeature.Teleport, SandboxPermission.Teleport, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.Travel,
                SandboxOperationKind.Teleport),

            Def("money", "money,деньги,кредиты",
                CommandCategory.Economy,
                "Установить баланс кредитов игрока.",
                "/money 50000",
                PlayerRole.Host, true, SandboxFeature.FreeCredits, SandboxPermission.GrantResources, true,
                CommandDanger.High, WorldChange, CommandAuditKind.Economy,
                SandboxOperationKind.GrantCredits,
                CommandArgumentDefinition.Decimal(
                    "value", true, "Новый баланс кредитов.", 0.0, CommandLimits.MaxMoney)),

            Def("day", "day,день,сутки",
                CommandCategory.World,
                "Задать длительность суток в секундах.",
                "/day 86400",
                PlayerRole.Host, true, SandboxFeature.TimeAcceleration, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer(
                    "seconds", true, "Длительность суток, с.", 1, CommandLimits.MaxDaySeconds)),

            Def("siderealDay", "siderealday,sidereal,звёздныесутки,сидерическийдень",
                CommandCategory.World,
                "Задать длительность звёздных суток в секундах.",
                "/siderealDay 86164",
                PlayerRole.Host, true, SandboxFeature.TimeAcceleration, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer(
                    "seconds", true, "Длительность звёздных суток, с.", 1, CommandLimits.MaxDaySeconds)),

            Def("year", "year,год,лет",
                CommandCategory.World,
                "Задать длительность года в секундах.",
                "/year 31557600",
                PlayerRole.Host, true, SandboxFeature.TimeAcceleration, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer(
                    "seconds", true, "Длительность года, с.", 1, CommandLimits.MaxYearSeconds)),

            Def("zones", "zones,зоны,зона",
                CommandCategory.Debug,
                "Показать зоны и границы текущей системы.",
                "/zones",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.Debug, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation),

            Def("setRelationship", "setrelationship,отношение,установитьотношение",
                CommandCategory.World,
                "Установить отношение империи или фракции к игроку.",
                "/setRelationship 500",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer(
                    "value", true, "Новое отношение.", -CommandLimits.MaxRelationship, CommandLimits.MaxRelationship)),

            Def("setArchetype", "setarchetype,архетип",
                CommandCategory.World,
                "Задать архетип личности NPC или империи.",
                "/setArchetype trader",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Choice(
                    "personality", true, "Архетип.",
                    CommandChoice.Of("warrior", "воин"),
                    CommandChoice.Of("trader", "торговец"),
                    CommandChoice.Of("scientist", "ученый", "учёный"),
                    CommandChoice.Of("shaman", "шаман"),
                    CommandChoice.Of("zealot", "фанатик"),
                    CommandChoice.Of("diplomat", "дипломат"),
                    CommandChoice.Of("explorer", "исследователь"),
                    CommandChoice.Of("artist", "художник"))),

            Def("setEmpireTrait", "setempiretrait,чертаимперии,трейтимперии",
                CommandCategory.World,
                "Задать черту империи или фракции.",
                "/setEmpireTrait mercantile",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Choice(
                    "trait", true, "Черта империи.",
                    CommandChoice.Of("aggressive", "агрессивный"),
                    CommandChoice.Of("peaceful", "мирный"),
                    CommandChoice.Of("scientific", "научный"),
                    CommandChoice.Of("mercantile", "торговый"),
                    CommandChoice.Of("spiritual", "духовный"),
                    CommandChoice.Of("expansionist", "экспансионистский"),
                    CommandChoice.Of("isolationist", "изоляционистский"))),

            Def("startEvent", "startevent,событие,запуститьсобытие",
                CommandCategory.World,
                "Запустить событие мира по имени.",
                "/startEvent pirate_raid",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Text("name", true, "Имя события.")),

            Def("rename", "rename,переименовать",
                CommandCategory.World,
                "Переименовать звезду или планету.",
                "/rename star \"Солнце-2\"",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Choice(
                    "target", true, "Что переименовать.",
                    CommandChoice.Of("star", "звезда"),
                    CommandChoice.Of("planet", "планета")),
                CommandArgumentDefinition.Text("name", true, "Новое имя.")),

            Def("planet", "planet,планета,скриптпланеты",
                CommandCategory.World,
                "Применить отладочный скрипт к текущей планете.",
                "/planet test_biome",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.Critical, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Text("script", true, "Имя скрипта.")),

            Def("addAllies", "addallies,союзники,добавитьсоюзников",
                CommandCategory.World,
                "Добавить союзников игроку или фракции.",
                "/addAllies 3",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.Medium, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer("count", true, "Число союзников.", 1, CommandLimits.MaxAllies)),

            Def("clearPlanet", "clearplanet,очиститьпланету",
                CommandCategory.World,
                "Очистить планету от построек, поселений и жизни.",
                "/clearPlanet",
                PlayerRole.Admin, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.Critical, WorldChange | CommandSafety.HostAuthoritative,
                CommandAuditKind.WorldMutation, SandboxOperationKind.UnknownOperation),

            Def("runCinematic", "runcinematic,катсцена,синематик",
                CommandCategory.Meta,
                "Запустить катсцену по имени.",
                "/runCinematic arrival",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, false,
                CommandDanger.Medium, CommandSafety.Debug | CommandSafety.SandboxOnly | CommandSafety.NoAchievements,
                CommandAuditKind.Cinematic, SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Text("name", true, "Имя катсцены.")),

            Def("forceAdventure", "forceadventure,приключение",
                CommandCategory.World,
                "Включить или выключить принудительный режим приключения.",
                "/forceAdventure on",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Boolean("state", true, "Состояние режима.")),

            Def("dump", "dump,дамп",
                CommandCategory.Debug,
                "Выгрузить отладочные сведения о планетах или отношениях.",
                "/dump planets",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Choice(
                    "target", true, "Что выгрузить.",
                    CommandChoice.Of("planets", "планеты"),
                    CommandChoice.Of("rel", "отношения"))),

            Def("wildlife", "wildlife,живность,дичь",
                CommandCategory.Debug,
                "Показать сведения о живности в радиусе.",
                "/wildlife 1000",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer("radius", true, "Радиус, м.", 0, CommandLimits.MaxRadius)),

            Def("reach", "reach,достижимость",
                CommandCategory.Debug,
                "Проверить достижимость объектов в радиусе с заданным размером прыжка.",
                "/reach 5000 10",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer("radius", true, "Радиус, м.", 0, CommandLimits.MaxRadius),
                CommandArgumentDefinition.Integer("jumpsize", true, "Размер прыжка.", 1, CommandLimits.MaxJumpSize)),

            Def("initStarRecords", "initstarrecords,инициализациязвезд",
                CommandCategory.World,
                "Инициализировать записи звёзд в радиусе.",
                "/initStarRecords 1000",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer("radius", true, "Радиус, м.", 0, CommandLimits.MaxRadius)),

            Def("initPlanetRecords", "initplanetrecords,инициализацияпланет",
                CommandCategory.World,
                "Инициализировать записи планет в радиусе.",
                "/initPlanetRecords 1000",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Integer("radius", true, "Радиус, м.", 0, CommandLimits.MaxRadius)),

            Def("allEmpires", "allempires,всеимперии",
                CommandCategory.Debug,
                "Показать все империи галактики.",
                "/allEmpires",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.Debug, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation),

            Def("speedUI", "speedui,скоростьui",
                CommandCategory.Debug,
                "Переключить ускоренный режим интерфейса для QA.",
                "/speedUI",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation),

            Def("vtune", "vtune,втюн",
                CommandCategory.Debug,
                "Включить отладочные метки профилирования.",
                "/vtune",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation),

            Def("dumpEventTimes", "dumpeventtimes,временассобытий",
                CommandCategory.Debug,
                "Выгрузить расписание событий мира.",
                "/dumpEventTimes",
                PlayerRole.Developer, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.Low, CommandSafety.Debug, CommandAuditKind.Debug,
                SandboxOperationKind.UnknownOperation),

            Def("listComm", "listcomm,связь,списоксвязи",
                CommandCategory.Debug,
                "Показать доступные каналы связи и контакты.",
                "/listComm",
                PlayerRole.Player, false, SandboxFeature.None, SandboxPermission.None, false,
                CommandDanger.None, CommandSafety.Debug, CommandAuditKind.Query,
                SandboxOperationKind.UnknownOperation),

            Def("forceAutoSave", "forceautosave,автосейв,принудительноесохранение",
                CommandCategory.Meta,
                "Принудительно запустить автосохранение.",
                "/forceAutoSave",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, SaveChange, CommandAuditKind.Save,
                SandboxOperationKind.UnknownOperation),

            Def("enableGetOut", "enablegetout,выйтиизкорабля",
                CommandCategory.Meta,
                "Разрешить выйти из корабля в текущей ситуации для QA.",
                "/enableGetOut",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, false,
                CommandDanger.Low, DebugChange, CommandAuditKind.Meta,
                SandboxOperationKind.UnknownOperation),

            Def("lateGame", "lategame,поздняяигра",
                CommandCategory.World,
                "Включить или выключить состояние поздней игры.",
                "/lateGame on",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, true,
                CommandDanger.High, WorldChange, CommandAuditKind.WorldMutation,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Boolean("state", true, "Состояние поздней игры.")),

            Def("testTravel", "testtravel,тестпутешествие",
                CommandCategory.Travel,
                "Проверить расчёт перелёта до текущей точки или до ядра.",
                "/testTravel distance here",
                PlayerRole.Developer, true, SandboxFeature.Teleport, SandboxPermission.Teleport, true,
                CommandDanger.Medium, WorldChange, CommandAuditKind.Travel,
                SandboxOperationKind.Teleport,
                CommandArgumentDefinition.Choice(
                    "mode", true, "Режим проверки.",
                    CommandChoice.Of("distance", "дистанция")),
                CommandArgumentDefinition.Choice(
                    "destination", true, "Точка назначения.",
                    CommandChoice.Of("here", "здесь"),
                    CommandChoice.Of("core", "ядро", "центр"))),

            Def("alex", "alex,алекс",
                CommandCategory.Meta,
                "Служебный QA-переключатель демонстрационного профиля.",
                "/alex on",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, false,
                CommandDanger.Low, DebugChange, CommandAuditKind.Meta,
                SandboxOperationKind.UnknownOperation,
                CommandArgumentDefinition.Boolean("state", false, "Состояние профиля.", true)),

            Def("demo", "demo,демо",
                CommandCategory.Meta,
                "Запустить демонстрационный сценарий для показа.",
                "/demo",
                PlayerRole.Developer, true, SandboxFeature.None, SandboxPermission.UseFeatures, false,
                CommandDanger.Low, DebugChange, CommandAuditKind.Meta,
                SandboxOperationKind.UnknownOperation),
        };

        return result.ToArray();
    }

    private static CommandDefinition Def(
        string key,
        string aliases,
        CommandCategory category,
        string description,
        string example,
        PlayerRole role,
        bool sandbox,
        SandboxFeature feature,
        SandboxPermission permission,
        bool confirm,
        CommandDanger danger,
        CommandSafety safety,
        CommandAuditKind audit,
        SandboxOperationKind operation,
        params CommandArgumentDefinition[] arguments)
        => DefRule(
            key, aliases, category, description, example, role, sandbox, feature, permission, confirm,
            danger, safety, audit, operation, CommandRule.None, arguments);

    private static CommandDefinition DefRule(
        string key,
        string aliases,
        CommandCategory category,
        string description,
        string example,
        PlayerRole role,
        bool sandbox,
        SandboxFeature feature,
        SandboxPermission permission,
        bool confirm,
        CommandDanger danger,
        CommandSafety safety,
        CommandAuditKind audit,
        SandboxOperationKind operation,
        CommandRule rule,
        params CommandArgumentDefinition[] arguments)
        => new(
            key,
            SplitAliases(aliases),
            category,
            description,
            example,
            role,
            sandbox,
            feature,
            permission,
            confirm,
            danger,
            safety,
            audit,
            operation,
            rule,
            arguments);

    private static IReadOnlyList<string> SplitAliases(string aliases)
    {
        if (string.IsNullOrWhiteSpace(aliases))
        {
            return Array.Empty<string>();
        }

        string[] parts = aliases.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
            {
                result.Add(parts[i]);
            }
        }

        return result;
    }
}