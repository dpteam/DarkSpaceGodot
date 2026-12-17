using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Commands;

/// <summary>Контекст проверки команды: кто, где, когда и с какими правилами песочницы.</summary>
public sealed class CommandContext
{
    /// <summary>Права актора в терминах песочницы.</summary>
    public SandboxAuthority Authority { get; init; } = SandboxAuthority.SinglePlayer();

    /// <summary>Правила песочницы: флаги и лимиты.</summary>
    public SandboxRules Rules { get; init; } = SandboxRules.None;

    /// <summary>Серверная политика песочницы.</summary>
    public SandboxServerPolicy Policy { get; init; } = SandboxServerPolicy.CreateDefault();

    /// <summary>Песочница включена в текущей сессии.</summary>
    public bool SandboxEnabled { get; init; }

    /// <summary>Игрок подтвердил операцию.</summary>
    public bool Confirmed { get; init; }

    /// <summary>Игровое время, с.</summary>
    public long GameSecond { get; init; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Идентификатор песочной сессии для аудита.</summary>
    public string SandboxSessionId { get; init; } = string.Empty;

    /// <summary>Код песочной комнаты для аудита.</summary>
    public string RoomCode { get; init; } = string.Empty;

    /// <summary>Создаёт контекст одиночной игры.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="second">Игровое время, с.</param>
    /// <param name="sandbox">Песочница включена.</param>
    /// <param name="confirmed">Операция подтверждена.</param>
    /// <param name="rules">Правила песочницы; <see langword="null"/> — пресет по умолчанию.</param>
    /// <param name="actorId">Идентификатор игрока.</param>
    /// <param name="actorName">Имя игрока.</param>
    public static CommandContext SinglePlayer(
        ulong worldSeed = 0UL,
        long second = 0L,
        bool sandbox = true,
        bool confirmed = false,
        SandboxRules? rules = null,
        string actorId = "local",
        string actorName = "Пилот")
        => new()
        {
            Authority = SandboxAuthority.SinglePlayer(actorId, actorName),
            Rules = (rules ?? SandboxRules.CreateDefault()).Sanitized(),
            Policy = SandboxServerPolicy.CreateDefault(),
            SandboxEnabled = sandbox,
            Confirmed = confirmed,
            GameSecond = second,
            WorldSeed = worldSeed,
        };

    /// <summary>Создаёт контекст сетевой сессии или удалённого клиента.</summary>
    /// <param name="authority">Права актора.</param>
    /// <param name="policy">Серверная политика.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="second">Игровое время, с.</param>
    /// <param name="sandbox">Песочница включена.</param>
    /// <param name="confirmed">Операция подтверждена.</param>
    /// <param name="rules">Правила песочницы; <see langword="null"/> — пресет по умолчанию.</param>
    /// <param name="sessionId">Идентификатор песочной сессии.</param>
    /// <param name="roomCode">Код комнаты.</param>
    public static CommandContext Server(
        SandboxAuthority authority,
        SandboxServerPolicy policy,
        ulong worldSeed = 0UL,
        long second = 0L,
        bool sandbox = true,
        bool confirmed = false,
        SandboxRules? rules = null,
        string sessionId = "",
        string roomCode = "")
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(policy);
        return new()
        {
            Authority = authority,
            Policy = policy,
            Rules = (rules ?? policy.DefaultRules).Sanitized(),
            SandboxEnabled = sandbox,
            Confirmed = confirmed,
            GameSecond = second,
            WorldSeed = worldSeed,
            SandboxSessionId = sessionId,
            RoomCode = roomCode,
        };
    }
}

/// <summary>Решение по команде: разрешено, запрещено или требует подтверждения.</summary>
/// <param name="Status">Статус решения.</param>
/// <param name="Reason">Причина отказа или подтверждения.</param>
/// <param name="SandboxReason">Причина песочницы, если отказ пришёл из её проверок.</param>
/// <param name="Message">Готовая фраза для игрока.</param>
/// <param name="RequiresConfirmation">Для выполнения нужно подтверждение.</param>
/// <param name="EffectiveRole">Роль, с которой проверялась команда.</param>
/// <param name="Danger">Опасность команды.</param>
/// <param name="Safety">Флаги безопасности команды.</param>
/// <param name="AuditKind">Метка аудита.</param>
/// <param name="CommandKey">Ключ команды.</param>
public readonly record struct CommandDecision(
    CommandDecisionStatus Status,
    CommandDenialReason Reason,
    SandboxDenialReason SandboxReason,
    string Message,
    bool RequiresConfirmation,
    PlayerRole EffectiveRole,
    CommandDanger Danger,
    CommandSafety Safety,
    CommandAuditKind AuditKind,
    string CommandKey)
{
    /// <summary>Команда разрешена.</summary>
    public bool Allowed => Status == CommandDecisionStatus.Allow;

    /// <summary>Команда запрещена.</summary>
    public bool Denied => Status == CommandDecisionStatus.Deny;

    /// <summary>Нужно подтверждение.</summary>
    public bool NeedsConfirmation => Status == CommandDecisionStatus.NeedsConfirm;

    /// <summary>Разрешение без подтверждения.</summary>
    /// <param name="definition">Определение команды.</param>
    /// <param name="effectiveRole">Роль проверки.</param>
    public static CommandDecision Allow(CommandDefinition definition, PlayerRole effectiveRole)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new CommandDecision(
            CommandDecisionStatus.Allow,
            CommandDenialReason.None,
            SandboxDenialReason.None,
            string.Empty,
            false,
            effectiveRole,
            definition.Danger,
            definition.Safety,
            definition.AuditKind,
            definition.Key);
    }

    /// <summary>Требуется подтверждение.</summary>
    /// <param name="definition">Определение команды.</param>
    /// <param name="effectiveRole">Роль проверки.</param>
    public static CommandDecision NeedsConfirm(CommandDefinition definition, PlayerRole effectiveRole)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new CommandDecision(
            CommandDecisionStatus.NeedsConfirm,
            CommandDenialReason.ConfirmationRequired,
            SandboxDenialReason.None,
            "Требуется подтверждение: повторите команду с подтверждением.",
            true,
            effectiveRole,
            definition.Danger,
            definition.Safety,
            definition.AuditKind,
            definition.Key);
    }

    /// <summary>Отказ с причиной.</summary>
    /// <param name="definition">Определение команды или <see langword="null"/> для неизвестной команды.</param>
    /// <param name="reason">Причина.</param>
    /// <param name="message">Фраза для игрока.</param>
    /// <param name="effectiveRole">Роль проверки.</param>
    /// <param name="sandboxReason">Причина песочницы.</param>
    public static CommandDecision Deny(
        CommandDefinition? definition,
        CommandDenialReason reason,
        string message,
        PlayerRole effectiveRole,
        SandboxDenialReason sandboxReason = SandboxDenialReason.None)
        => new(
            CommandDecisionStatus.Deny,
            reason,
            sandboxReason,
            CommandJson.NormalizeText(message, CommandJson.MaxMessageLength),
            false,
            effectiveRole,
            definition?.Danger ?? CommandDanger.None,
            definition?.Safety ?? CommandSafety.None,
            definition?.AuditKind ?? CommandAuditKind.Unknown,
            definition?.Key ?? string.Empty);
}

/// <summary>Проверенная команда: сырой ввод, разбор, контекст и решение.</summary>
public sealed class CommandInvocation
{
    /// <summary>Исходная строка.</summary>
    public string Raw { get; }

    /// <summary>Результат разбора.</summary>
    public CommandParseResult Parse { get; }

    /// <summary>Определение команды или <see langword="null"/>.</summary>
    public CommandDefinition? Definition => Parse.Definition;

    /// <summary>Контекст проверки.</summary>
    public CommandContext Context { get; }

    /// <summary>Роль, с которой проверялась команда.</summary>
    public PlayerRole EffectiveRole { get; }

    /// <summary>Решение по команде.</summary>
    public CommandDecision Decision { get; }

    /// <summary>Команда разрешена.</summary>
    public bool Allowed => Decision.Allowed;

    /// <summary>Нужно подтверждение.</summary>
    public bool NeedsConfirmation => Decision.NeedsConfirmation;

    /// <summary>Переданные аргументы одной строкой.</summary>
    public string ArgumentsText => Parse.ArgumentsText();

    internal CommandInvocation(
        string raw,
        CommandParseResult parse,
        CommandContext context,
        PlayerRole effectiveRole,
        CommandDecision decision)
    {
        Raw = raw;
        Parse = parse;
        Context = context;
        EffectiveRole = effectiveRole;
        Decision = decision;
    }

    /// <summary>Создаёт черновик записи аудита песочницы.</summary>
    public SandboxAuditDraft ToSandboxAuditDraft() => CommandSandboxBridge.CreateAuditDraft(this);
}

/// <summary>Мост между каталогом команд и журналом аудита песочницы.</summary>
public static class CommandSandboxBridge
{
    /// <summary>Создаёт черновик записи аудита песочницы по проверенной команде.</summary>
    /// <param name="invocation">Проверенная команда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="invocation"/> равен <see langword="null"/>.</exception>
    public static SandboxAuditDraft CreateAuditDraft(CommandInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandDefinition? definition = invocation.Definition;
        string detail = ($"/{definition?.Key ?? invocation.Parse.Key} {invocation.ArgumentsText}").Trim();
        return new SandboxAuditDraft(
            GameSecond: invocation.Context.GameSecond,
            Role: invocation.EffectiveRole,
            Operation: definition?.SandboxOperation ?? SandboxOperationKind.UnknownOperation,
            ActorId: invocation.Context.Authority.ActorId,
            ActorName: invocation.Context.Authority.ActorName,
            Allowed: invocation.Decision.Allowed,
            Reason: invocation.Decision.SandboxReason,
            ReasonText: invocation.Decision.Message,
            Detail: detail,
            WorldSeed: invocation.Context.WorldSeed,
            SessionId: invocation.Context.SandboxSessionId,
            Feature: definition?.RequiredFeature ?? SandboxFeature.None,
            RoomCode: invocation.Context.RoomCode);
    }
}

/// <summary>Запись журнала аудита команд.</summary>
public sealed class CommandAuditEntry
{
    /// <summary>Порядковый номер с 1.</summary>
    public long Sequence { get; set; }

    /// <summary>Игровое время, с.</summary>
    public long GameSecond { get; set; }

    /// <summary>Идентификатор актора.</summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>Имя актора.</summary>
    public string ActorName { get; set; } = string.Empty;

    /// <summary>Роль актора.</summary>
    public PlayerRole Role { get; set; }

    /// <summary>Ключ команды или пустая строка для неизвестной команды.</summary>
    public string CommandKey { get; set; } = string.Empty;

    /// <summary>Категория команды.</summary>
    public CommandCategory Category { get; set; }

    /// <summary>Метка аудита.</summary>
    public CommandAuditKind AuditKind { get; set; }

    /// <summary>Флаги безопасности команды.</summary>
    public CommandSafety Safety { get; set; }

    /// <summary>Опасность команды.</summary>
    public CommandDanger Danger { get; set; }

    /// <summary>Команда разрешена.</summary>
    public bool Allowed { get; set; }

    /// <summary>Статус решения.</summary>
    public CommandDecisionStatus Status { get; set; }

    /// <summary>Причина отказа.</summary>
    public CommandDenialReason Reason { get; set; }

    /// <summary>Причина песочницы.</summary>
    public SandboxDenialReason SandboxReason { get; set; }

    /// <summary>Текст причины или предупреждения.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Аргументы одной строкой.</summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Копия записи.</summary>
    public CommandAuditEntry Clone() => new()
    {
        Sequence = Sequence,
        GameSecond = GameSecond,
        ActorId = ActorId,
        ActorName = ActorName,
        Role = Role,
        CommandKey = CommandKey,
        Category = Category,
        AuditKind = AuditKind,
        Safety = Safety,
        Danger = Danger,
        Allowed = Allowed,
        Status = Status,
        Reason = Reason,
        SandboxReason = SandboxReason,
        Message = Message,
        Arguments = Arguments,
        WorldSeed = WorldSeed,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        GameSecond = Math.Max(0L, GameSecond);
        ActorId = CommandJson.NormalizeText(ActorId, CommandJson.MaxKeyLength);
        ActorName = CommandJson.NormalizeText(ActorName, CommandJson.MaxKeyLength);
        CommandKey = CommandJson.NormalizeText(CommandKey, CommandJson.MaxKeyLength);
        Message = CommandJson.NormalizeText(Message, CommandJson.MaxMessageLength);
        Arguments = CommandJson.NormalizeText(Arguments, CommandJson.MaxArgumentsLength);
        if (!CommandJson.IsValidRole(Role))
        {
            Role = PlayerRole.Player;
        }

        if (!Enum.IsDefined(typeof(CommandCategory), Category))
        {
            Category = CommandCategory.Meta;
        }

        if (!Enum.IsDefined(typeof(CommandAuditKind), AuditKind))
        {
            AuditKind = CommandAuditKind.Unknown;
        }

        if (!Enum.IsDefined(typeof(CommandDenialReason), Reason))
        {
            Reason = CommandDenialReason.None;
        }

        if (!Enum.IsDefined(typeof(SandboxDenialReason), SandboxReason))
        {
            SandboxReason = SandboxDenialReason.None;
        }

        if (!Enum.IsDefined(typeof(CommandDecisionStatus), Status))
        {
            Status = Allowed ? CommandDecisionStatus.Allow : CommandDecisionStatus.Deny;
        }

        Safety &= CommandSafety.SandboxOnly
            | CommandSafety.NoAchievements
            | CommandSafety.Debug
            | CommandSafety.ChangesWorld
            | CommandSafety.ChangesSave
            | CommandSafety.HostAuthoritative;
        if (!Enum.IsDefined(typeof(CommandDanger), Danger))
        {
            Danger = CommandDanger.None;
        }
    }
}

/// <summary>Журнал аудита команд с ограничением размера.</summary>
public sealed class CommandAuditLog
{
    /// <summary>Максимум записей в журнале.</summary>
    public const int MaxEntries = 1024;

    /// <summary>Записи журнала в порядке добавления.</summary>
    public List<CommandAuditEntry> Entries { get; set; } = new();

    /// <summary>Следующий порядковый номер.</summary>
    public long NextSequence { get; set; } = 1L;

    /// <summary>Последняя запись или <see langword="null"/>.</summary>
    public CommandAuditEntry? Last => Entries.Count == 0 ? null : Entries[^1];

    /// <summary>Добавляет запись по проверенной команде.</summary>
    /// <param name="invocation">Проверенная команда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="invocation"/> равен <see langword="null"/>.</exception>
    public CommandAuditEntry Record(CommandInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        Entries ??= new List<CommandAuditEntry>();
        if (Entries.Count >= MaxEntries)
        {
            Entries.RemoveAt(0);
        }

        long sequence = NextSequence <= 0 ? 1L : NextSequence;
        CommandDefinition? definition = invocation.Definition;
        var entry = new CommandAuditEntry
        {
            Sequence = sequence,
            GameSecond = Math.Max(0L, invocation.Context.GameSecond),
            ActorId = CommandJson.NormalizeText(invocation.Context.Authority.ActorId, CommandJson.MaxKeyLength),
            ActorName = CommandJson.NormalizeText(invocation.Context.Authority.ActorName, CommandJson.MaxKeyLength),
            Role = CommandJson.IsValidRole(invocation.EffectiveRole)
                ? invocation.EffectiveRole
                : PlayerRole.Player,
            CommandKey = definition?.Key ?? string.Empty,
            Category = definition?.Category ?? CommandCategory.Meta,
            AuditKind = invocation.Decision.AuditKind,
            Safety = invocation.Decision.Safety,
            Danger = invocation.Decision.Danger,
            Allowed = invocation.Decision.Allowed,
            Status = invocation.Decision.Status,
            Reason = invocation.Decision.Reason,
            SandboxReason = invocation.Decision.SandboxReason,
            Message = CommandJson.NormalizeText(invocation.Decision.Message, CommandJson.MaxMessageLength),
            Arguments = CommandJson.NormalizeText(invocation.ArgumentsText, CommandJson.MaxArgumentsLength),
            WorldSeed = invocation.Context.WorldSeed,
        };
        Entries.Add(entry);
        NextSequence = sequence >= long.MaxValue ? long.MaxValue : sequence + 1L;
        return entry;
    }

    /// <summary>Возвращает копию записей.</summary>
    public IReadOnlyList<CommandAuditEntry> Snapshot()
    {
        var copy = new List<CommandAuditEntry>(Entries.Count);
        for (int i = 0; i < Entries.Count; i++)
        {
            copy.Add(Entries[i].Clone());
        }

        return new ReadOnlyCollection<CommandAuditEntry>(copy);
    }

    /// <summary>Возвращает записи указанной команды.</summary>
    /// <param name="commandKey">Ключ команды.</param>
    public IReadOnlyList<CommandAuditEntry> Find(string? commandKey)
    {
        var result = new List<CommandAuditEntry>();
        if (string.IsNullOrWhiteSpace(commandKey))
        {
            return result;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            if (string.Equals(Entries[i].CommandKey, commandKey.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                result.Add(Entries[i].Clone());
            }
        }

        return result;
    }

    /// <summary>Очищает журнал.</summary>
    public void Clear()
    {
        Entries = new List<CommandAuditEntry>();
        NextSequence = 1L;
    }

    /// <summary>Копия журнала.</summary>
    public CommandAuditLog Clone()
    {
        var copy = new CommandAuditLog { NextSequence = NextSequence };
        for (int i = 0; i < Entries.Count; i++)
        {
            copy.Entries.Add(Entries[i].Clone());
        }

        return copy;
    }

    /// <summary>Нормализует журнал: чинит null-коллекцию, отбрасывает мусор и перенумеровывает.</summary>
    public void Normalize()
    {
        Entries ??= new List<CommandAuditEntry>();
        var valid = new List<CommandAuditEntry>(Entries.Count);
        for (int i = 0; i < Entries.Count; i++)
        {
            CommandAuditEntry? entry = Entries[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            valid.Add(entry);
        }

        valid.Sort(static (left, right) =>
        {
            int bySequence = left.Sequence.CompareTo(right.Sequence);
            if (bySequence != 0)
            {
                return bySequence;
            }

            int bySecond = left.GameSecond.CompareTo(right.GameSecond);
            return bySecond != 0
                ? bySecond
                : string.Compare(left.ActorId, right.ActorId, StringComparison.Ordinal);
        });

        int start = valid.Count > MaxEntries ? valid.Count - MaxEntries : 0;
        var normalized = new List<CommandAuditEntry>(valid.Count - start);
        for (int i = start; i < valid.Count; i++)
        {
            CommandAuditEntry entry = valid[i];
            entry.Sequence = normalized.Count + 1L;
            normalized.Add(entry);
        }

        Entries = normalized;
        NextSequence = normalized.Count + 1L;
    }
}

/// <summary>
/// Сервис проверки команд: разбор, права, песочница, подтверждение и аудит.
/// </summary>
/// <remarks>
/// Phase 0 не выполняет команды и не меняет мир. Сервис возвращает решение, которое
/// будущие слои чата, консоли и UI смогут применить через песочницу и команды симуляции.
/// </remarks>
public sealed class CommandService
{
    /// <summary>Реестр команд.</summary>
    public CommandRegistry Registry { get; }

    /// <summary>Состояние каталога: отключённые команды и недавние вызовы.</summary>
    public CommandCatalogState Catalog { get; }

    /// <summary>Журнал аудита проверок.</summary>
    public CommandAuditLog Audit { get; } = new();

    /// <summary>Создаёт сервис проверки команд.</summary>
    /// <param name="registry">Реестр; <see langword="null"/> — каталог по умолчанию.</param>
    /// <param name="catalog">Состояние каталога; <see langword="null"/> — новое.</param>
    public CommandService(CommandRegistry? registry = null, CommandCatalogState? catalog = null)
    {
        Registry = registry ?? CommandRegistry.Default;
        Catalog = catalog ?? new CommandCatalogState();
    }

    /// <summary>Проверяет строку команды и пишет запись аудита.</summary>
    /// <param name="raw">Строка команды.</param>
    /// <param name="context">Контекст проверки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public CommandInvocation Evaluate(string? raw, CommandContext context)
        => Evaluate(CommandParser.Parse(raw, Registry), context);

    /// <summary>Проверяет готовый результат разбора и пишет запись аудита.</summary>
    /// <param name="parse">Результат разбора.</param>
    /// <param name="context">Контекст проверки.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public CommandInvocation Evaluate(CommandParseResult parse, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(parse);
        ArgumentNullException.ThrowIfNull(context);
        PlayerRole effectiveRole = ResolveEffectiveRole(context.Authority);
        CommandDecision decision = Check(parse, context, effectiveRole, Catalog);
        var invocation = new CommandInvocation(
            parse.Raw,
            parse,
            context,
            effectiveRole,
            decision);
        Audit.Record(invocation);
        Catalog.Record(invocation);
        return invocation;
    }

    /// <summary>Роль, с которой проверяется команда: в сингле игрок не ниже хоста.</summary>
    /// <param name="authority">Права актора.</param>
    public static PlayerRole ResolveEffectiveRole(SandboxAuthority authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
        PlayerRole role = authority.Role;
        if (!CommandJson.IsValidRole(role))
        {
            role = PlayerRole.Player;
        }

        if (authority.IsSinglePlayer && role < PlayerRole.Host)
        {
            role = PlayerRole.Host;
        }

        return role;
    }

    private static CommandDecision Check(
        CommandParseResult parse,
        CommandContext context,
        PlayerRole effectiveRole,
        CommandCatalogState catalog)
    {
        if (!parse.IsCommand)
        {
            return CommandDecision.Deny(
                null,
                CommandDenialReason.NotACommand,
                "Это обычный текст, а не команда.",
                effectiveRole);
        }

        CommandDefinition? definition = parse.Definition;
        if (definition is null)
        {
            return CommandDecision.Deny(
                null,
                CommandDenialReason.UnknownCommand,
                parse.Error,
                effectiveRole);
        }

        if (!parse.IsValid)
        {
            CommandParseError error = parse.Errors[0];
            string message = string.Create(
                CultureInfo.InvariantCulture,
                $"{error.Message} Использование: {definition.Usage}");
            return CommandDecision.Deny(definition, error.Reason, message, effectiveRole);
        }

        if (!catalog.IsEnabled(definition))
        {
            return CommandDecision.Deny(
                definition,
                CommandDenialReason.CommandDisabled,
                "Команда отключена в состоянии каталога.",
                effectiveRole);
        }

        if (effectiveRole < definition.MinimumRole)
        {
            return CommandDecision.Deny(
                definition,
                CommandDenialReason.RoleNotAllowed,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Недостаточно прав: нужна роль {definition.MinimumRole} или выше."),
                effectiveRole);
        }

        if (definition.RequiresSandbox && !context.SandboxEnabled)
        {
            return CommandDecision.Deny(
                definition,
                CommandDenialReason.SandboxDisabled,
                "Песочница выключена: сначала включите её.",
                effectiveRole);
        }

        if (definition.RequiredPermission != SandboxPermission.None)
        {
            SandboxDecision permission = context.Authority.CheckPermission(
                definition.RequiredPermission,
                context.Policy);
            if (!permission.Allowed)
            {
                return CommandDecision.Deny(
                    definition,
                    MapSandboxReason(permission.Reason),
                    permission.Message,
                    effectiveRole,
                    permission.Reason);
            }
        }

        if (definition.RequiresSandbox && definition.RequiredFeature != SandboxFeature.None)
        {
            SandboxDecision feature = context.Authority.CheckFeature(
                definition.RequiredFeature,
                context.Rules,
                context.Policy);
            if (!feature.Allowed)
            {
                return CommandDecision.Deny(
                    definition,
                    MapSandboxReason(feature.Reason),
                    feature.Message,
                    effectiveRole,
                    feature.Reason);
            }
        }

        if (definition.RequiresConfirmation && !context.Confirmed)
        {
            return CommandDecision.NeedsConfirm(definition, effectiveRole);
        }

        return CommandDecision.Allow(definition, effectiveRole);
    }

    private static CommandDenialReason MapSandboxReason(SandboxDenialReason reason) => reason switch
    {
        SandboxDenialReason.None => CommandDenialReason.None,
        SandboxDenialReason.SandboxDisabled => CommandDenialReason.SandboxDisabled,
        SandboxDenialReason.FeatureNotAllowed => CommandDenialReason.FeatureNotAllowed,
        SandboxDenialReason.RoleNotAllowed => CommandDenialReason.RoleNotAllowed,
        SandboxDenialReason.TokenRequired
            or SandboxDenialReason.TokenInvalid
            or SandboxDenialReason.NotAllowlisted => CommandDenialReason.TokenRequired,
        SandboxDenialReason.InvalidRequest
            or SandboxDenialReason.InvalidTarget
            or SandboxDenialReason.InvalidAmount
            or SandboxDenialReason.InvalidCount
            or SandboxDenialReason.InvalidIndex => CommandDenialReason.InvalidArgument,
        _ => CommandDenialReason.ServerPolicyDenied,
    };
}