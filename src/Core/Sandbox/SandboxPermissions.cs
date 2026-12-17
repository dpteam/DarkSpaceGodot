using System;

namespace DarkSpace.Core.Sandbox;

/// <summary>Права на админские/читерские функции песочницы.</summary>
[Flags]
public enum SandboxPermission
{
    /// <summary>Прав нет.</summary>
    None = 0,

    /// <summary>Включение песочницы.</summary>
    EnableSandbox = 1 << 0,

    /// <summary>Выключение песочницы.</summary>
    DisableSandbox = 1 << 1,

    /// <summary>Использование включённых функций песочницы.</summary>
    UseFeatures = 1 << 2,

    /// <summary>Спавн предметов, кораблей и NPC.</summary>
    Spawn = 1 << 3,

    /// <summary>Телепорт и смена системы.</summary>
    Teleport = 1 << 4,

    /// <summary>Выдача кредитов и Архикоина.</summary>
    GrantResources = 1 << 5,

    /// <summary>Открытие рецептов, чертежей и контента.</summary>
    UnlockContent = 1 << 6,

    /// <summary>Выбор любой сюжетной миссии/контракта.</summary>
    SelectMission = 1 << 7,

    /// <summary>Настройка серверной политики песочницы.</summary>
    ConfigureServer = 1 << 8,

    /// <summary>Просмотр и выгрузка журнала аудита.</summary>
    ViewAudit = 1 << 9,

    /// <summary>Все права.</summary>
    All = EnableSandbox
        | DisableSandbox
        | UseFeatures
        | Spawn
        | Teleport
        | GrantResources
        | UnlockContent
        | SelectMission
        | ConfigureServer
        | ViewAudit,
}

/// <summary>Решение проверки прав: разрешено или отказ с причиной и готовой фразой.</summary>
/// <param name="Allowed">Операция разрешена.</param>
/// <param name="Required">Какое право проверялось.</param>
/// <param name="Reason">Причина отказа (<see cref="SandboxDenialReason.None"/> при разрешении).</param>
/// <param name="Message">Фраза для UI/лога (при разрешении может содержать предупреждение).</param>
public readonly record struct SandboxDecision(
    bool Allowed,
    SandboxPermission Required,
    SandboxDenialReason Reason,
    string Message)
{
    /// <summary>Разрешение без предупреждения.</summary>
    /// <param name="required">Проверенное право.</param>
    public static SandboxDecision Allow(SandboxPermission required)
        => new(true, required, SandboxDenialReason.None, string.Empty);

    /// <summary>Разрешение с предупреждением для игрока.</summary>
    /// <param name="required">Проверенное право.</param>
    /// <param name="message">Текст предупреждения.</param>
    public static SandboxDecision AllowWithWarning(SandboxPermission required, string message)
        => new(true, required, SandboxDenialReason.None, message);

    /// <summary>Отказ с причиной и фразой.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <param name="required">Проверенное право.</param>
    /// <param name="message">Фраза для игрока.</param>
    public static SandboxDecision Deny(
        SandboxDenialReason reason,
        SandboxPermission required,
        string message)
        => new(false, required, reason, message);

    /// <summary>Короткая причина для строки статуса (пустая при разрешении).</summary>
    public string ShortReason => Reason switch
    {
        SandboxDenialReason.None => string.Empty,
        SandboxDenialReason.SandboxDisabled => "песочница выключена",
        SandboxDenialReason.SandboxAlreadyActive => "песочница уже включена",
        SandboxDenialReason.SandboxNotActive => "песочница не включена",
        SandboxDenialReason.RoleNotAllowed => "нет прав роли",
        SandboxDenialReason.ServerPolicyDisabled => "политика сервера запрещает",
        SandboxDenialReason.ServerPolicyNoSandboxRooms => "песочные комнаты запрещены",
        SandboxDenialReason.ClientSelfEnableForbidden => "клиент не включает песочницу сам",
        SandboxDenialReason.TokenRequired => "нужен токен администратора",
        SandboxDenialReason.TokenInvalid => "неверный токен",
        SandboxDenialReason.NotAllowlisted => "нет в белом списке",
        SandboxDenialReason.ReasonRequired => "нужна причина",
        SandboxDenialReason.FeatureNotAllowed => "функция не разрешена",
        SandboxDenialReason.LimitExceeded => "превышен лимит",
        SandboxDenialReason.InvalidRequest => "некорректный запрос",
        SandboxDenialReason.InvalidTarget => "неверная цель",
        SandboxDenialReason.InvalidAmount => "неверная сумма",
        SandboxDenialReason.InvalidCount => "неверное количество",
        SandboxDenialReason.InvalidIndex => "индекс вне диапазона",
        SandboxDenialReason.ProgressIsolationViolation => "прогресс изолирован",
        SandboxDenialReason.SaveSpaceMismatch => "другое пространство сейвов",
        SandboxDenialReason.SaveFlagMissing => "у сейва нет метки песочницы",
        SandboxDenialReason.WorldSeedMismatch => "другой мировой сид",
        SandboxDenialReason.SessionMismatch => "другая песочная сессия",
        SandboxDenialReason.NormalSaveInSandbox => "обычный сейв нельзя открыть в песочнице",
        SandboxDenialReason.SandboxSaveInNormal => "песочный сейв нельзя открыть в обычной игре",
        SandboxDenialReason.ServerLimitReached => "лимит сервера",
        SandboxDenialReason.UnknownOperation => "неизвестная операция",
        _ => "неизвестная причина",
    };
}

/// <summary>
/// Контекст проверки прав: кто просит операцию и в каком окружении (сингл/хост/клиент)
/// с какими подтверждениями (токен, белый список).
/// </summary>
/// <param name="Role">Роль игрока.</param>
/// <param name="IsSinglePlayer">Локальная одиночная игра.</param>
/// <param name="IsHost">Локальный хост сетевой комнаты.</param>
/// <param name="IsRemoteClient">Удалённый клиент (не хост).</param>
/// <param name="HasValidToken">Предъявлен верный токен администратора.</param>
/// <param name="IsAllowlisted">Игрок находится в белом списке администраторов.</param>
/// <param name="ActorId">Идентификатор игрока для журнала аудита.</param>
/// <param name="ActorName">Имя игрока для журнала аудита.</param>
public sealed record SandboxAuthority(
    PlayerRole Role,
    bool IsSinglePlayer,
    bool IsHost,
    bool IsRemoteClient,
    bool HasValidToken,
    bool IsAllowlisted,
    string ActorId,
    string ActorName)
{
    /// <summary>Создаёт контекст одиночной игры: игрок сам включает песочницу с предупреждением.</summary>
    /// <param name="actorId">Идентификатор игрока.</param>
    /// <param name="actorName">Имя игрока.</param>
    public static SandboxAuthority SinglePlayer(string actorId = "local", string actorName = "Пилот")
        => new(PlayerRole.Player, true, false, false, false, false, actorId, actorName);

    /// <summary>Создаёт контекст локального хоста сетевой комнаты.</summary>
    /// <param name="actorId">Идентификатор хоста.</param>
    /// <param name="actorName">Имя хоста.</param>
    /// <param name="hasValidToken">Предъявлен ли верный токен (если политика его требует).</param>
    /// <param name="isAllowlisted">Хост в белом списке администраторов.</param>
    public static SandboxAuthority ServerHost(
        string actorId = "host",
        string actorName = "Хост",
        bool hasValidToken = false,
        bool isAllowlisted = false)
        => new(PlayerRole.Host, false, true, false, hasValidToken, isAllowlisted, actorId, actorName);

    /// <summary>Создаёт контекст удалённого клиента.</summary>
    /// <param name="role">Роль клиента, назначенная хостом.</param>
    /// <param name="hasValidToken">Предъявлен ли верный админский токен.</param>
    /// <param name="isAllowlisted">Клиент в белом списке администраторов.</param>
    /// <param name="actorId">Идентификатор игрока.</param>
    /// <param name="actorName">Имя игрока.</param>
    public static SandboxAuthority RemoteClient(
        PlayerRole role,
        bool hasValidToken = false,
        bool isAllowlisted = false,
        string actorId = "client",
        string actorName = "Клиент")
        => new(role, false, false, true, hasValidToken, isAllowlisted, actorId, actorName);

    /// <summary>Проверяет, можно ли включить песочницу в данном окружении.</summary>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="policy"/> равен <see langword="null"/>.</exception>
    public SandboxDecision CanEnable(SandboxServerPolicy policy) => CheckEnable(policy);

    /// <summary>Проверяет право на операцию (короткий алиас для UI/команд).</summary>
    /// <param name="permission">Право.</param>
    /// <param name="policy">Политика сервера/приложения.</param>
    public SandboxDecision CanUse(SandboxPermission permission, SandboxServerPolicy policy)
        => CheckPermission(permission, policy);

    /// <summary>Проверяет доступ к функции песочницы (короткий алиас для UI/команд).</summary>
    /// <param name="feature">Функция.</param>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="policy">Политика сервера/приложения.</param>
    public SandboxDecision CanUse(
        SandboxFeature feature,
        SandboxRules rules,
        SandboxServerPolicy policy)
        => CheckFeature(feature, rules, policy);

    /// <summary>Проверяет право на спавн (короткий алиас для UI/команд).</summary>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <param name="rules">Правила песочницы.</param>
    public SandboxDecision CanSpawn(SandboxServerPolicy policy, SandboxRules rules)
        => CheckSpawn(policy, rules);

    /// <summary>Проверяет право на телепорт (короткий алиас для UI/команд).</summary>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <param name="rules">Правила песочницы.</param>
    public SandboxDecision CanTeleport(SandboxServerPolicy policy, SandboxRules rules)
        => CheckTeleport(policy, rules);

    /// <summary>Проверяет, можно ли включить песочницу в данном окружении.</summary>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="policy"/> равен <see langword="null"/>.</exception>
    public SandboxDecision CheckEnable(SandboxServerPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (!SandboxPermissions.IsValidRole(Role))
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.RoleNotAllowed,
                SandboxPermission.EnableSandbox,
                "Неизвестная роль: песочница недоступна.");
        }

        if (IsSinglePlayer)
        {
            if (!policy.AllowSinglePlayer)
            {
                return SandboxDecision.Deny(
                    SandboxDenialReason.ServerPolicyDisabled,
                    SandboxPermission.EnableSandbox,
                    "Песочница запрещена настройками приложения.");
            }

            return SandboxDecision.AllowWithWarning(
                SandboxPermission.EnableSandbox,
                "Песочница: прогресс, достижения и рейтинги этого сейва не учитываются.");
        }

        if (!policy.Enabled)
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.ServerPolicyDisabled,
                SandboxPermission.EnableSandbox,
                "Политика сервера выключает песочницу.");
        }

        if (!policy.AllowSandboxRooms)
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.ServerPolicyNoSandboxRooms,
                SandboxPermission.EnableSandbox,
                "Сервер не разрешает отдельные песочные комнаты.");
        }

        if (IsHost)
        {
            if (policy.RequireTokenForHost && !HasValidToken)
            {
                return SandboxDecision.Deny(
                    SandboxDenialReason.TokenRequired,
                    SandboxPermission.EnableSandbox,
                    "Для включения песочницы хосту нужен токен администратора.");
            }

            return SandboxDecision.Allow(SandboxPermission.EnableSandbox);
        }

        if (Role < policy.MinimumServerRole && !policy.AllowClientSelfEnable)
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.RoleNotAllowed,
                SandboxPermission.EnableSandbox,
                "Роль ниже минимальной роли сервера для песочницы.");
        }

        if (Role >= PlayerRole.Host)
        {
            if (policy.RequireAdminToken && !HasValidToken && !IsAllowlisted)
            {
                return SandboxDecision.Deny(
                    SandboxDenialReason.TokenRequired,
                    SandboxPermission.EnableSandbox,
                    "Удалённому администратору нужен токен или место в белом списке.");
            }

            return SandboxDecision.Allow(SandboxPermission.EnableSandbox);
        }

        if (policy.AllowClientSelfEnable)
        {
            return SandboxDecision.AllowWithWarning(
                SandboxPermission.EnableSandbox,
                "Сервер явно разрешил клиентам включать песочницу в этой комнате.");
        }

        return SandboxDecision.Deny(
            SandboxDenialReason.ClientSelfEnableForbidden,
            SandboxPermission.EnableSandbox,
            "Клиент не может включить песочницу самовольно: это делает хост или администратор.");
    }

    /// <summary>Проверяет конкретное право с учётом роли, окружения и политики сервера.</summary>
    /// <param name="permission">Проверяемое право.</param>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="policy"/> равен <see langword="null"/>.</exception>
    public SandboxDecision CheckPermission(SandboxPermission permission, SandboxServerPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (!SandboxPermissions.IsValidRole(Role))
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.RoleNotAllowed,
                permission,
                "Неизвестная роль: право недоступно.");
        }

        if (IsSinglePlayer)
        {
            return SandboxDecision.Allow(permission);
        }

        if (!policy.Enabled)
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.ServerPolicyDisabled,
                permission,
                "Политика сервера выключает песочницу.");
        }

        if (permission == SandboxPermission.None)
        {
            return SandboxDecision.Allow(permission);
        }

        if (!SandboxPermissions.Has(Role, permission))
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.RoleNotAllowed,
                permission,
                "У роли нет этого права песочницы.");
        }

        if (IsHost)
        {
            if (policy.RequireTokenForHost && !HasValidToken)
            {
                return SandboxDecision.Deny(
                    SandboxDenialReason.TokenRequired,
                    permission,
                    "Хосту нужен токен администратора для этой операции.");
            }

            return SandboxDecision.Allow(permission);
        }

        if (IsRemoteClient && policy.RequireAdminToken && !HasValidToken && !IsAllowlisted)
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.TokenRequired,
                permission,
                "Удалённой операции нужен токен администратора или белый список.");
        }

        return SandboxDecision.Allow(permission);
    }

    /// <summary>Проверяет доступ к функции песочницы: сначала флаг правил, затем право использования.</summary>
    /// <param name="feature">Функция (одна или маска).</param>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="policy">Политика сервера/приложения.</param>
    public SandboxDecision CheckFeature(
        SandboxFeature feature,
        SandboxRules rules,
        SandboxServerPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(policy);

        if (feature != SandboxFeature.None && !rules.Allows(feature))
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                SandboxPermission.UseFeatures,
                "Эта функция не включена в правилах песочницы.");
        }

        return CheckPermission(SandboxPermission.UseFeatures, policy);
    }

    /// <summary>Проверяет право на спавн и наличие хотя бы одной спавн-функции.</summary>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <param name="rules">Правила песочницы.</param>
    public SandboxDecision CheckSpawn(SandboxServerPolicy policy, SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (!rules.AllowsAny(
                SandboxFeature.SpawnItems | SandboxFeature.SpawnShips | SandboxFeature.SpawnNpc))
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                SandboxPermission.Spawn,
                "Спавн не включён в правилах песочницы.");
        }

        return CheckPermission(SandboxPermission.Spawn, policy);
    }

    /// <summary>Проверяет право на телепорт и флаг <see cref="SandboxFeature.Teleport"/>.</summary>
    /// <param name="policy">Политика сервера/приложения.</param>
    /// <param name="rules">Правила песочницы.</param>
    public SandboxDecision CheckTeleport(SandboxServerPolicy policy, SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (!rules.Allows(SandboxFeature.Teleport))
        {
            return SandboxDecision.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                SandboxPermission.Teleport,
                "Телепорт не включён в правилах песочницы.");
        }

        return CheckPermission(SandboxPermission.Teleport, policy);
    }
}

/// <summary>Статические правила ролей и прав песочницы.</summary>
public static class SandboxPermissions
{
    /// <summary>Права роли. <see cref="PlayerRole.Player"/> в сети не имеет прав песочницы.</summary>
    /// <param name="role">Роль.</param>
    public static SandboxPermission ForRole(PlayerRole role) => role switch
    {
        PlayerRole.Developer => SandboxPermission.All,
        PlayerRole.Admin => SandboxPermission.All,
        PlayerRole.Host => SandboxPermission.EnableSandbox
            | SandboxPermission.DisableSandbox
            | SandboxPermission.UseFeatures
            | SandboxPermission.Spawn
            | SandboxPermission.Teleport
            | SandboxPermission.GrantResources
            | SandboxPermission.UnlockContent
            | SandboxPermission.SelectMission
            | SandboxPermission.ViewAudit,
        _ => SandboxPermission.None,
    };

    /// <summary>Проверяет, что роль определена.</summary>
    /// <param name="role">Роль.</param>
    public static bool IsValidRole(PlayerRole role) => SandboxJson.IsValidRole(role);

    /// <summary>Проверяет наличие права у роли (без учёта окружения).</summary>
    /// <param name="role">Роль.</param>
    /// <param name="permission">Право или маска прав.</param>
    public static bool Has(PlayerRole role, SandboxPermission permission)
        => permission != SandboxPermission.None && (ForRole(role) & permission) == permission;

    /// <summary>Русское название роли для UI и журнала.</summary>
    /// <param name="role">Роль.</param>
    public static string Title(PlayerRole role) => role switch
    {
        PlayerRole.Host => "Хост",
        PlayerRole.Admin => "Администратор",
        PlayerRole.Developer => "Разработчик",
        _ => "Игрок",
    };

    /// <summary>Какое право нужно для операции.</summary>
    /// <param name="operation">Операция песочницы.</param>
    public static SandboxPermission RequiredFor(SandboxOperationKind operation) => operation switch
    {
        SandboxOperationKind.Enable => SandboxPermission.EnableSandbox,
        SandboxOperationKind.Disable => SandboxPermission.DisableSandbox,
        SandboxOperationKind.SetFeature => SandboxPermission.EnableSandbox,
        SandboxOperationKind.GrantCredits or SandboxOperationKind.GrantArchiCoin => SandboxPermission.GrantResources,
        SandboxOperationKind.GrantItem
            or SandboxOperationKind.GrantShip
            or SandboxOperationKind.GrantModule
            or SandboxOperationKind.GrantUpgrade
            or SandboxOperationKind.SpawnItem
            or SandboxOperationKind.SpawnShip
            or SandboxOperationKind.SpawnNpc => SandboxPermission.Spawn,
        SandboxOperationKind.UnlockRecipe
            or SandboxOperationKind.UnlockBlueprint => SandboxPermission.UnlockContent,
        SandboxOperationKind.SelectMission => SandboxPermission.SelectMission,
        SandboxOperationKind.Teleport or SandboxOperationKind.ChangeSystem => SandboxPermission.Teleport,
        SandboxOperationKind.ConfigurePolicy => SandboxPermission.ConfigureServer,
        SandboxOperationKind.AuditWrite => SandboxPermission.ViewAudit,
        SandboxOperationKind.Reset => SandboxPermission.EnableSandbox,
        _ => SandboxPermission.None,
    };
}