using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Interaction;

/// <summary>Актор, запрашивающий команду.</summary>
public sealed class InteractionActor
{
    /// <summary>Идентификатор актора.</summary>
    public string ActorId { get; init; } = "local";

    /// <summary>Имя актора для журнала.</summary>
    public string ActorName { get; init; } = "Пилот";

    /// <summary>Роль в терминах песочницы.</summary>
    public PlayerRole Role { get; init; } = PlayerRole.Player;

    /// <summary>Локальная одиночная игра.</summary>
    public bool IsSinglePlayer { get; init; }

    /// <summary>Удалённый клиент.</summary>
    public bool IsRemoteClient { get; init; }

    /// <summary>Предъявлен верный токен администратора.</summary>
    public bool HasValidToken { get; init; }

    /// <summary>Актор в белом списке администраторов.</summary>
    public bool IsAllowlisted { get; init; }

    /// <summary>Создаёт актора одиночной игры.</summary>
    /// <param name="actorId">Идентификатор.</param>
    /// <param name="actorName">Имя.</param>
    public static InteractionActor SinglePlayer(string actorId = "local", string actorName = "Пилот")
        => new()
        {
            ActorId = actorId,
            ActorName = actorName,
            Role = PlayerRole.Player,
            IsSinglePlayer = true,
        };

    /// <summary>Создаёт актора-хоста.</summary>
    /// <param name="actorId">Идентификатор.</param>
    /// <param name="actorName">Имя.</param>
    /// <param name="hasValidToken">Есть ли токен.</param>
    public static InteractionActor Host(string actorId = "host", string actorName = "Хост", bool hasValidToken = false)
        => new()
        {
            ActorId = actorId,
            ActorName = actorName,
            Role = PlayerRole.Host,
            HasValidToken = hasValidToken,
        };

    /// <summary>Создаёт актора-администратора.</summary>
    /// <param name="actorId">Идентификатор.</param>
    /// <param name="actorName">Имя.</param>
    /// <param name="hasValidToken">Есть ли токен.</param>
    public static InteractionActor Admin(string actorId = "admin", string actorName = "Админ", bool hasValidToken = true)
        => new()
        {
            ActorId = actorId,
            ActorName = actorName,
            Role = PlayerRole.Admin,
            HasValidToken = hasValidToken,
        };

    /// <summary>Создаёт актора-разработчика.</summary>
    /// <param name="actorId">Идентификатор.</param>
    /// <param name="actorName">Имя.</param>
    public static InteractionActor Developer(string actorId = "dev", string actorName = "Разработчик")
        => new()
        {
            ActorId = actorId,
            ActorName = actorName,
            Role = PlayerRole.Developer,
            HasValidToken = true,
        };

    /// <summary>Создаёт удалённого клиента.</summary>
    /// <param name="role">Роль, назначенная хостом.</param>
    /// <param name="actorId">Идентификатор.</param>
    /// <param name="actorName">Имя.</param>
    public static InteractionActor Remote(PlayerRole role, string actorId = "client", string actorName = "Клиент")
        => new()
        {
            ActorId = actorId,
            ActorName = actorName,
            Role = role,
            IsRemoteClient = true,
        };
}

/// <summary>Преобразование ролей песочницы в флаги и уровни доступа.</summary>
public static class InteractionRoles
{
    /// <summary>Возвращает роль в виде флагов (старшие роли включают младшие).</summary>
    /// <param name="role">Роль песочницы.</param>
    public static InteractionActorFlag FromPlayerRole(PlayerRole role) => role switch
    {
        PlayerRole.Developer => InteractionActorFlag.Developer
            | InteractionActorFlag.Admin
            | InteractionActorFlag.Host
            | InteractionActorFlag.Player,
        PlayerRole.Admin => InteractionActorFlag.Admin
            | InteractionActorFlag.Host
            | InteractionActorFlag.Player,
        PlayerRole.Host => InteractionActorFlag.Host | InteractionActorFlag.Player,
        _ => InteractionActorFlag.Player,
    };

    /// <summary>Возвращает уровень доступа роли.</summary>
    /// <param name="role">Роль песочницы.</param>
    public static InteractionAccessLevel ToAccessLevel(PlayerRole role) => role switch
    {
        PlayerRole.Developer => InteractionAccessLevel.Developer,
        PlayerRole.Admin => InteractionAccessLevel.Admin,
        PlayerRole.Host => InteractionAccessLevel.Host,
        _ => InteractionAccessLevel.Player,
    };

    /// <summary>Проверяет, что роль не ниже требуемого уровня.</summary>
    /// <param name="role">Роль.</param>
    /// <param name="required">Требуемый уровень.</param>
    public static bool HasAtLeast(PlayerRole role, InteractionAccessLevel required)
        => ToAccessLevel(role) >= required;

    /// <summary>Русское название роли для журнала.</summary>
    /// <param name="role">Роль.</param>
    public static string Title(PlayerRole role) => SandboxPermissions.Title(role);
}

/// <summary>Определение команды одиночного чата.</summary>
public sealed class InteractionCommandDefinition
{
    /// <summary>Вид команды.</summary>
    public InteractionCommandKind Kind { get; }

    /// <summary>Основное имя без слэша.</summary>
    public string Name { get; }

    /// <summary>Алиасы (русские и английские).</summary>
    public IReadOnlyList<string> Aliases { get; }

    /// <summary>Подсказка по аргументам.</summary>
    public string Usage { get; }

    /// <summary>Описание для справки.</summary>
    public string Description { get; }

    /// <summary>Минимальный уровень доступа.</summary>
    public InteractionAccessLevel RequiredAccess { get; }

    /// <summary>Нужна ли включённая песочница.</summary>
    public bool RequiresSandbox { get; }

    /// <summary>Нужна ли конкретная функция песочницы (может быть маской).</summary>
    public SandboxFeature RequiredFeature { get; }

    /// <summary>Нужно ли подтверждение.</summary>
    public bool RequiresConfirmation { get; }

    /// <summary>Минимум аргументов.</summary>
    public int MinArguments { get; }

    /// <summary>Максимум аргументов.</summary>
    public int MaxArguments { get; }

    internal InteractionCommandDefinition(
        InteractionCommandKind kind,
        string name,
        string[] aliases,
        string usage,
        string description,
        InteractionAccessLevel requiredAccess,
        bool requiresSandbox,
        SandboxFeature requiredFeature,
        bool requiresConfirmation,
        int minArguments,
        int maxArguments)
    {
        Kind = kind;
        Name = name;
        Aliases = new ReadOnlyCollection<string>(aliases);
        Usage = usage;
        Description = description;
        RequiredAccess = requiredAccess;
        RequiresSandbox = requiresSandbox;
        RequiredFeature = requiredFeature;
        RequiresConfirmation = requiresConfirmation;
        MinArguments = minArguments;
        MaxArguments = maxArguments;
    }

    /// <summary>Проверяет, совпадает ли имя или алиас с командой.</summary>
    /// <param name="verb">Имя без слэша.</param>
    public bool Matches(string? verb)
    {
        if (string.IsNullOrWhiteSpace(verb))
        {
            return false;
        }

        string value = verb.Trim();
        if (string.Equals(Name, value, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        for (int i = 0; i < Aliases.Count; i++)
        {
            if (string.Equals(Aliases[i], value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Каталог команд одиночного чата Phase 0.</summary>
public static class InteractionCommandCatalog
{
    private static readonly InteractionCommandDefinition[] Definitions =
    {
        new(InteractionCommandKind.Help, "help", new[] { "помощь", "?", "h", "help?" },
            "/help [команда]", "Справка по командам и разговору с NPC.",
            InteractionAccessLevel.Player, false, SandboxFeature.None, false, 0, 1),
        new(InteractionCommandKind.Give, "give", new[] { "дать", "выдать" },
            "/give <предмет> [количество]", "Выдать предмет или кредиты (контракт для песочницы).",
            InteractionAccessLevel.Host, true, SandboxFeature.SpawnItems, true, 1, 2),
        new(InteractionCommandKind.Spawn, "spawn", new[] { "спавн", "заспавнить" },
            "/spawn <объект>", "Заспавнить предмет, корабль или NPC.",
            InteractionAccessLevel.Admin, true,
            SandboxFeature.SpawnItems | SandboxFeature.SpawnShips | SandboxFeature.SpawnNpc,
            true, 1, 1),
        new(InteractionCommandKind.Sandbox, "sandbox", new[] { "песочница", "сэндбокс" },
            "/sandbox [on|off]", "Включить или выключить песочницу.",
            InteractionAccessLevel.Host, false, SandboxFeature.None, true, 0, 1),
        new(InteractionCommandKind.Mission, "mission", new[] { "миссия", "контракт" },
            "/mission <id>", "Выбрать сюжетную миссию или контракт.",
            InteractionAccessLevel.Host, true, SandboxFeature.AnyMission, true, 1, 1),
        new(InteractionCommandKind.Teleport, "tp", new[] { "телепорт", "тп" },
            "/tp <цель>", "Телепорт на станцию, планету или в систему.",
            InteractionAccessLevel.Admin, true, SandboxFeature.Teleport, true, 1, 1),
        new(InteractionCommandKind.Weather, "weather", new[] { "погода" },
            "/weather <тип>", "Сменить погоду на текущей планете.",
            InteractionAccessLevel.Admin, false, SandboxFeature.None, false, 1, 1),
        new(InteractionCommandKind.Time, "time", new[] { "время" },
            "/time <час>", "Изменить игровое время.",
            InteractionAccessLevel.Host, true, SandboxFeature.TimeAcceleration, false, 1, 1),
        new(InteractionCommandKind.Seed, "seed", new[] { "сид" },
            "/seed", "Показать мировой сид.",
            InteractionAccessLevel.Player, false, SandboxFeature.None, false, 0, 0),
        new(InteractionCommandKind.Achievement, "achievement", new[] { "достижение", "ачивка" },
            "/achievement <id>", "Выдать достижение (только с правами).",
            InteractionAccessLevel.Admin, false, SandboxFeature.None, true, 1, 1),
        new(InteractionCommandKind.Clear, "clear", new[] { "очистить", "cls" },
            "/clear", "Очистить окно чата.",
            InteractionAccessLevel.Player, false, SandboxFeature.None, false, 0, 0),
    };

    /// <summary>Все команды каталога.</summary>
    public static IReadOnlyList<InteractionCommandDefinition> All { get; } =
        new ReadOnlyCollection<InteractionCommandDefinition>(Definitions);

    /// <summary>Находит команду по имени или алиасу.</summary>
    /// <param name="verb">Имя без слэша.</param>
    public static InteractionCommandDefinition? Find(string? verb)
    {
        if (string.IsNullOrWhiteSpace(verb))
        {
            return null;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Matches(verb))
            {
                return Definitions[i];
            }
        }

        return null;
    }
}

/// <summary>Результат разбора строки команды.</summary>
public sealed class InteractionCommandParseResult
{
    /// <summary>Исходная строка.</summary>
    public string Raw { get; }

    /// <summary>Начинается ли строка со слэша.</summary>
    public bool IsCommand { get; }

    /// <summary>Распознанная команда.</summary>
    public InteractionCommandKind Kind { get; }

    /// <summary>Определение команды (если найдена).</summary>
    public InteractionCommandDefinition? Definition { get; }

    /// <summary>Аргументы после команды.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Корректны ли аргументы.</summary>
    public bool IsValid { get; }

    /// <summary>Причина ошибки разбора.</summary>
    public string Error { get; }

    internal InteractionCommandParseResult(
        string raw,
        bool isCommand,
        InteractionCommandKind kind,
        InteractionCommandDefinition? definition,
        IReadOnlyList<string> arguments,
        bool isValid,
        string error)
    {
        Raw = raw;
        IsCommand = isCommand;
        Kind = kind;
        Definition = definition;
        Arguments = arguments;
        IsValid = isValid;
        Error = error;
    }
}

/// <summary>Детерминированный разбор команд одиночного чата.</summary>
public static class InteractionCommandParser
{
    /// <summary>Разбирает строку команды; обычный текст возвращает <see cref="InteractionCommandKind.Unknown"/>.</summary>
    /// <param name="raw">Введённая строка.</param>
    public static InteractionCommandParseResult Parse(string? raw)
    {
        string text = (raw ?? string.Empty).Trim();
        if (text.Length == 0 || text[0] != '/')
        {
            return new InteractionCommandParseResult(
                text,
                false,
                InteractionCommandKind.Unknown,
                null,
                Array.Empty<string>(),
                false,
                "не команда");
        }

        int space = text.IndexOf(' ');
        string verb = (space < 0 ? text[1..] : text[1..space]).Trim().ToLowerInvariant();
        string rest = space < 0 ? string.Empty : text[(space + 1)..].Trim();
        var arguments = Tokenize(rest);
        InteractionCommandDefinition? definition = InteractionCommandCatalog.Find(verb);
        if (definition is null)
        {
            return new InteractionCommandParseResult(
                text,
                true,
                InteractionCommandKind.Unknown,
                null,
                arguments,
                false,
                "неизвестная команда");
        }

        bool valid = arguments.Count >= definition.MinArguments && arguments.Count <= definition.MaxArguments;
        string error = valid ? string.Empty : "неверное число аргументов";
        if (valid && !ValidateArguments(definition.Kind, arguments))
        {
            valid = false;
            error = "неверный аргумент";
        }

        return new InteractionCommandParseResult(
            text,
            true,
            definition.Kind,
            definition,
            arguments,
            valid,
            error);
    }

    /// <summary>Разбивает строку на аргументы с поддержкой кавычек.</summary>
    /// <param name="text">Строка аргументов.</param>
    public static IReadOnlyList<string> Tokenize(string? text)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return result.AsReadOnly();
        }

        var current = new System.Text.StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                quoted = !quoted;
                continue;
            }

            if (char.IsWhiteSpace(c) && !quoted)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }

        return result.AsReadOnly();
    }

    private static bool ValidateArguments(InteractionCommandKind kind, IReadOnlyList<string> arguments)
    {
        switch (kind)
        {
            case InteractionCommandKind.Give when arguments.Count >= 2:
                return int.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                    && count > 0;
            case InteractionCommandKind.Time when arguments.Count >= 1:
                return int.TryParse(arguments[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hour)
                    && hour is >= 0 and <= 23;
            case InteractionCommandKind.Sandbox when arguments.Count == 1:
                string value = arguments[0].Trim().ToLowerInvariant();
                return value is "on" or "off" or "1" or "0" or "вкл" or "выкл";
            default:
                return true;
        }
    }
}

/// <summary>Контекст выполнения команды.</summary>
public sealed class InteractionCommandContext
{
    /// <summary>Игровое время, с.</summary>
    public long GameSecond { get; init; }

    /// <summary>Включена ли песочница.</summary>
    public bool SandboxEnabled { get; init; }

    /// <summary>Включённые функции песочницы (по умолчанию все).</summary>
    public SandboxFeature EnabledFeatures { get; init; } = SandboxFeature.All;

    /// <summary>Игрок подтвердил операцию.</summary>
    public bool Confirmed { get; init; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }
}

/// <summary>Запись аудита команды.</summary>
public sealed class InteractionAuditEntry
{
    /// <summary>Порядковый номер (с 1).</summary>
    public long Sequence { get; set; }

    /// <summary>Игровое время, с.</summary>
    public long GameSecond { get; set; }

    /// <summary>Идентификатор актора.</summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>Имя актора.</summary>
    public string ActorName { get; set; } = string.Empty;

    /// <summary>Роль актора.</summary>
    public PlayerRole Role { get; set; }

    /// <summary>Команда.</summary>
    public InteractionCommandKind Command { get; set; }

    /// <summary>Аргументы одной строкой.</summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>Разрешена ли команда.</summary>
    public bool Allowed { get; set; }

    /// <summary>Причина отказа.</summary>
    public InteractionDenialReason Reason { get; set; }

    /// <summary>Текст причины/предупреждения.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Копия записи.</summary>
    public InteractionAuditEntry Clone() => new()
    {
        Sequence = Sequence,
        GameSecond = GameSecond,
        ActorId = ActorId,
        ActorName = ActorName,
        Role = Role,
        Command = Command,
        Arguments = Arguments,
        Allowed = Allowed,
        Reason = Reason,
        Message = Message,
        WorldSeed = WorldSeed,
    };
}

/// <summary>Журнал аудита команд с ограничением размера.</summary>
public sealed class InteractionAuditLog
{
    /// <summary>Максимум записей в журнале.</summary>
    public const int MaxEntries = 1024;

    /// <summary>Записи журнала по порядку.</summary>
    public List<InteractionAuditEntry> Entries { get; set; } = new();

    /// <summary>Следующий порядковый номер.</summary>
    public long NextSequence { get; set; } = 1;

    /// <summary>Последняя запись или <see langword="null"/>.</summary>
    public InteractionAuditEntry? Last => Entries.Count == 0 ? null : Entries[^1];

    /// <summary>Добавляет запись и нормализует журнал.</summary>
    /// <param name="result">Результат проверки команды.</param>
    /// <param name="actor">Актор.</param>
    /// <param name="context">Контекст.</param>
    public InteractionAuditEntry Record(
        InteractionCommandResult result,
        InteractionActor actor,
        InteractionCommandContext context)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(context);
        Entries ??= new List<InteractionAuditEntry>();
        if (Entries.Count >= MaxEntries)
        {
            Entries.RemoveAt(0);
        }

        long sequence = NextSequence <= 0 ? 1 : NextSequence;
        var entry = new InteractionAuditEntry
        {
            Sequence = sequence,
            GameSecond = Math.Max(0L, context.GameSecond),
            ActorId = InteractionJson.NormalizeText(actor.ActorId, InteractionJson.MaxActorLength),
            ActorName = InteractionJson.NormalizeText(actor.ActorName, InteractionJson.MaxActorLength),
            Role = Enum.IsDefined(actor.Role) ? actor.Role : PlayerRole.Player,
            Command = result.Parse.Kind,
            Arguments = string.Join(' ', result.Parse.Arguments),
            Allowed = result.Allowed,
            Reason = result.DenialReason,
            Message = InteractionJson.NormalizeText(result.Message, InteractionJson.MaxTextLength),
            WorldSeed = context.WorldSeed,
        };
        Entries.Add(entry);
        NextSequence = sequence >= long.MaxValue ? long.MaxValue : sequence + 1;
        return entry;
    }

    /// <summary>Очищает журнал.</summary>
    public void Clear()
    {
        Entries = new List<InteractionAuditEntry>();
        NextSequence = 1;
    }
}

/// <summary>Результат проверки команды.</summary>
public sealed class InteractionCommandResult
{
    /// <summary>Разбор команды.</summary>
    public InteractionCommandParseResult Parse { get; }

    /// <summary>Разрешена ли команда.</summary>
    public bool Allowed { get; }

    /// <summary>Статус.</summary>
    public InteractionCommandStatus Status { get; }

    /// <summary>Причина отказа.</summary>
    public InteractionDenialReason DenialReason { get; }

    /// <summary>Текст для игрока.</summary>
    public string Message { get; }

    /// <summary>Требуется ли подтверждение.</summary>
    public bool RequiresConfirmation { get; }

    /// <summary>Запись аудита, созданная сервисом.</summary>
    public InteractionAuditEntry? Audit { get; internal set; }

    internal InteractionCommandResult(
        InteractionCommandParseResult parse,
        bool allowed,
        InteractionCommandStatus status,
        InteractionDenialReason denialReason,
        string message,
        bool requiresConfirmation)
    {
        Parse = parse;
        Allowed = allowed;
        Status = status;
        DenialReason = denialReason;
        Message = message;
        RequiresConfirmation = requiresConfirmation;
    }
}

/// <summary>
/// Сервис проверки команд: разбор, права, подтверждение, аудит. Команды не выполняются.
/// </summary>
/// <remarks>
/// Контракты Phase 0: результат говорит, можно ли выполнять операцию, но мир не меняется.
/// В одиночной игре обычный игрок получает уровень хоста (как в песочнице), однако
/// команды вроде <c>/achievement</c> всё равно требуют администратора.
/// </remarks>
public sealed class InteractionCommandService
{
    /// <summary>Журнал аудита сервиса.</summary>
    public InteractionAuditLog Audit { get; } = new();

    /// <summary>Проверяет команду и пишет запись аудита.</summary>
    /// <param name="raw">Строка команды.</param>
    /// <param name="actor">Актор.</param>
    /// <param name="context">Контекст.</param>
    /// <returns>Результат проверки без выполнения.</returns>
    /// <exception cref="ArgumentNullException">Если актор или контекст равны <see langword="null"/>.</exception>
    public InteractionCommandResult Evaluate(
        string? raw,
        InteractionActor actor,
        InteractionCommandContext context)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(context);
        InteractionCommandParseResult parse = InteractionCommandParser.Parse(raw);
        InteractionCommandResult result = Check(parse, actor, context);
        result.Audit = Audit.Record(result, actor, context);
        return result;
    }

    private static InteractionCommandResult Check(
        InteractionCommandParseResult parse,
        InteractionActor actor,
        InteractionCommandContext context)
    {
        if (!parse.IsCommand)
        {
            return Deny(parse, InteractionDenialReason.NotACommand, "Это обычный текст, а не команда.");
        }

        InteractionCommandDefinition? definition = parse.Definition;
        if (definition is null)
        {
            return Deny(parse, InteractionDenialReason.UnknownCommand, "Неизвестная команда. Наберите /help.");
        }

        if (!parse.IsValid)
        {
            return Deny(
                parse,
                InteractionDenialReason.InvalidArguments,
                string.Create(CultureInfo.InvariantCulture, $"Неверные аргументы. Использование: {definition.Usage}"));
        }

        InteractionAccessLevel roleLevel = InteractionRoles.ToAccessLevel(actor.Role);
        if (actor.IsSinglePlayer && roleLevel < InteractionAccessLevel.Host)
        {
            roleLevel = InteractionAccessLevel.Host;
        }

        if (roleLevel < definition.RequiredAccess)
        {
            return Deny(
                parse,
                InteractionDenialReason.NotEnoughRights,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Недостаточно прав: нужен уровень {definition.RequiredAccess}."));
        }

        if (definition.RequiresSandbox && !context.SandboxEnabled)
        {
            return Deny(
                parse,
                InteractionDenialReason.SandboxDisabled,
                "Песочница выключена: сначала включите её командой /sandbox on.");
        }

        if (definition.RequiredFeature != SandboxFeature.None
            && (context.EnabledFeatures & definition.RequiredFeature) == 0)
        {
            return Deny(
                parse,
                InteractionDenialReason.FeatureNotAllowed,
                "Эта функция не включена в правилах песочницы.");
        }

        if (definition.RequiresConfirmation && !context.Confirmed)
        {
            return new InteractionCommandResult(
                parse,
                false,
                InteractionCommandStatus.ConfirmationRequired,
                InteractionDenialReason.ConfirmationRequired,
                "Требуется подтверждение: повторите команду с подтверждением.",
                true);
        }

        return new InteractionCommandResult(
            parse,
            true,
            InteractionCommandStatus.Allowed,
            InteractionDenialReason.None,
            string.Empty,
            false);
    }

    private static InteractionCommandResult Deny(
        InteractionCommandParseResult parse,
        InteractionDenialReason reason,
        string message)
        => new(parse, false, InteractionCommandStatus.Denied, reason, message, false);
}