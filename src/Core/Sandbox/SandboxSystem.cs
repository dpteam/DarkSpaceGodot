using System;

namespace DarkSpace.Core.Sandbox;

/// <summary>
/// Автономный координатор песочницы: проверка прав, включение/выключение сессии,
/// декларативные отладочные запросы и журнал аудита.
/// </summary>
/// <remarks>
/// <para>
/// Класс не меняет <c>WorldSimulation</c>, <c>SimulationSnapshot</c>, сеть или UI. Он хранит
/// состояние песочницы и возвращает решения, которые будущие фазы применят к миру командами
/// и панелями. Все операции детерминированы: игровое время передаётся явно.
/// </para>
/// <para>
/// Даже отклонённые операции попадают в журнал аудита (кто/когда/что/почему), чтобы разбор
/// инцидентов и QA не зависели от клиентских логов.
/// </para>
/// </remarks>
public sealed class SandboxSystem
{
    /// <summary>Создаёт координатор песочницы.</summary>
    /// <param name="worldSeed">Мировой сид сессии.</param>
    /// <param name="authority">Контекст прав игрока.</param>
    /// <param name="policy">Серверная политика; <see langword="null"/> — безопасная по умолчанию.</param>
    /// <param name="initial">Начальное состояние сессии; <see langword="null"/> — выключенная песочница.</param>
    /// <param name="audit">Начальный журнал аудита; <see langword="null"/> — пустой.</param>
    /// <param name="roomCode">Код песочной комнаты (пусто в одиночной игре).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="authority"/> равен <see langword="null"/>.</exception>
    public SandboxSystem(
        ulong worldSeed,
        SandboxAuthority authority,
        SandboxServerPolicy? policy = null,
        SandboxSessionState? initial = null,
        SandboxAuditLog? audit = null,
        string roomCode = "")
    {
        ArgumentNullException.ThrowIfNull(authority);

        WorldSeed = worldSeed;
        Authority = authority;
        Policy = (policy ?? SandboxServerPolicy.CreateDefault()).Clone();
        RoomCode = SandboxJson.NormalizeText(roomCode, 16);
        Session = initial?.Clone() ?? SandboxSessionState.CreateDisabled(worldSeed);
        if (Session.WorldSeed != worldSeed)
        {
            Session.WorldSeed = worldSeed;
            Session.Normalize();
        }

        Audit = audit?.Clone() ?? new SandboxAuditLog();
    }

    /// <summary>Мировой сид сессии.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Контекст прав текущего игрока.</summary>
    public SandboxAuthority Authority { get; }

    /// <summary>Действующая серверная политика (копия).</summary>
    public SandboxServerPolicy Policy { get; }

    /// <summary>Текущее состояние песочной сессии.</summary>
    public SandboxSessionState Session { get; private set; }

    /// <summary>Журнал аудита операций.</summary>
    public SandboxAuditLog Audit { get; }

    /// <summary>Код песочной комнаты (пусто в одиночной игре).</summary>
    public string RoomCode { get; }

    /// <summary>Включена ли песочница сейчас.</summary>
    public bool IsActive => Session.Active;

    /// <summary>Действующие правила песочницы.</summary>
    public SandboxRules Rules => Session.Rules;

    /// <summary>Включает песочницу, если роль/политика/причина это разрешают.</summary>
    /// <param name="rules">Правила сессии; <see langword="null"/> — правила политики по умолчанию.</param>
    /// <param name="reason">Причина включения (обязательна на сервере).</param>
    /// <param name="gameSecond">Игровое время операции, с.</param>
    public SandboxDecision TryEnable(SandboxRules? rules, string reason, long gameSecond)
    {
        if (Session.Active)
        {
            SandboxDecision already = SandboxDecision.Deny(
                SandboxDenialReason.SandboxAlreadyActive,
                SandboxPermission.EnableSandbox,
                "Песочница уже включена.");
            RecordAudit(
                SandboxOperationKind.Enable,
                SandboxFeature.None,
                allowed: false,
                already.Reason,
                already.Message,
                reason,
                gameSecond);
            return already;
        }

        SandboxDecision decision = Authority.CheckEnable(Policy);
        if (!decision.Allowed)
        {
            RecordAudit(
                SandboxOperationKind.Enable,
                SandboxFeature.None,
                allowed: false,
                decision.Reason,
                decision.Message,
                reason,
                gameSecond);
            return decision;
        }

        bool remoteFlow = !Authority.IsSinglePlayer;
        string normalizedReason = SandboxJson.NormalizeText(reason, SandboxJson.MaxReasonLength);
        if (remoteFlow && Policy.RequireReason && !SandboxJson.HasReason(normalizedReason))
        {
            SandboxDecision missingReason = SandboxDecision.Deny(
                SandboxDenialReason.ReasonRequired,
                SandboxPermission.EnableSandbox,
                "Для включения песочницы на сервере нужна причина.");
            RecordAudit(
                SandboxOperationKind.Enable,
                SandboxFeature.None,
                allowed: false,
                missingReason.Reason,
                missingReason.Message,
                reason,
                gameSecond);
            return missingReason;
        }

        if (!SandboxJson.HasReason(normalizedReason))
        {
            normalizedReason = remoteFlow ? "песочница без причины" : "локальная песочница";
        }

        SandboxRules effectiveRules = (rules ?? Policy.DefaultRules).Sanitized();
        Session = SandboxSessionState.CreateActivated(
            WorldSeed,
            Authority,
            effectiveRules,
            gameSecond,
            normalizedReason,
            serverAuthorized: remoteFlow,
            roomCode: RoomCode);
        RecordAudit(
            SandboxOperationKind.Enable,
            Session.Rules.Features,
            allowed: true,
            SandboxDenialReason.None,
            normalizedReason,
            $"server={Session.ServerAuthorized};room={RoomCode};rules={(int)Session.Rules.Features}",
            gameSecond);

        return SandboxDecision.AllowWithWarning(
            SandboxPermission.EnableSandbox,
            decision.Message);
    }

    /// <summary>Выключает песочницу, если у роли есть право выключения.</summary>
    /// <param name="reason">Причина выключения.</param>
    /// <param name="gameSecond">Игровое время операции, с.</param>
    public SandboxDecision TryDisable(string reason, long gameSecond)
    {
        if (!Session.Active)
        {
            SandboxDecision inactive = SandboxDecision.Deny(
                SandboxDenialReason.SandboxNotActive,
                SandboxPermission.DisableSandbox,
                "Песочница не включена.");
            RecordAudit(
                SandboxOperationKind.Disable,
                SandboxFeature.None,
                allowed: false,
                inactive.Reason,
                inactive.Message,
                reason,
                gameSecond);
            return inactive;
        }

        SandboxDecision decision = Authority.CheckPermission(SandboxPermission.DisableSandbox, Policy);
        if (!decision.Allowed)
        {
            RecordAudit(
                SandboxOperationKind.Disable,
                SandboxFeature.None,
                allowed: false,
                decision.Reason,
                decision.Message,
                reason,
                gameSecond);
            return decision;
        }

        SandboxSessionState next = Session.Clone();
        next.Mode = SandboxMode.Off;
        next.Active = false;
        next.Reason = SandboxJson.NormalizeText(
            string.IsNullOrWhiteSpace(reason) ? "песочница выключена" : reason,
            SandboxJson.MaxReasonLength);
        next.DeactivatedAtSecond = Math.Max(0L, gameSecond);
        next.Normalize();
        Session = next;

        RecordAudit(
            SandboxOperationKind.Disable,
            SandboxFeature.None,
            allowed: true,
            SandboxDenialReason.None,
            Session.Reason,
            "sandbox disabled",
            gameSecond);

        return SandboxDecision.Allow(SandboxPermission.DisableSandbox);
    }

    /// <summary>Проверяет и регистрирует декларативный отладочный запрос.</summary>
    /// <param name="request">Запрос.</param>
    /// <param name="gameSecond">Игровое время операции, с.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public SandboxRequestResult TryApply(ISandboxRequest request, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!Session.Active)
        {
            SandboxRequestResult inactive = SandboxRequestResult.Deny(
                SandboxDenialReason.SandboxNotActive,
                "Песочница не включена: отладочная операция недоступна.");
            RecordAudit(
                request.Operation,
                request.RequiredFeature,
                allowed: false,
                inactive.Reason,
                inactive.Message,
                request.Reason,
                gameSecond);
            return inactive;
        }

        SandboxRequestResult result = SandboxRequestValidator.Validate(
            request,
            Session.Rules,
            Authority,
            Policy);
        RecordAudit(
            request.Operation,
            request.RequiredFeature,
            result.Accepted,
            result.Reason,
            result.Accepted ? request.Reason : result.Message,
            result.Accepted ? result.Message : request.Reason,
            gameSecond);
        return result;
    }

    /// <summary>Включает/выключает подфлаг песочницы в текущей сессии.</summary>
    /// <param name="feature">Один флаг или маска флагов.</param>
    /// <param name="enabled">Включить или выключить.</param>
    /// <param name="reason">Причина изменения.</param>
    /// <param name="gameSecond">Игровое время операции, с.</param>
    public SandboxDecision TrySetFeature(
        SandboxFeature feature,
        bool enabled,
        string reason,
        long gameSecond)
    {
        if (feature == SandboxFeature.None || (feature & ~SandboxFeature.All) != SandboxFeature.None)
        {
            SandboxDecision invalid = SandboxDecision.Deny(
                SandboxDenialReason.InvalidRequest,
                SandboxPermission.EnableSandbox,
                "Неизвестный набор подфлагов песочницы.");
            RecordAudit(
                SandboxOperationKind.SetFeature,
                feature,
                allowed: false,
                invalid.Reason,
                invalid.Message,
                reason,
                gameSecond);
            return invalid;
        }

        if (!Session.Active)
        {
            SandboxDecision inactive = SandboxDecision.Deny(
                SandboxDenialReason.SandboxNotActive,
                SandboxPermission.EnableSandbox,
                "Песочница не включена.");
            RecordAudit(
                SandboxOperationKind.SetFeature,
                feature,
                allowed: false,
                inactive.Reason,
                inactive.Message,
                reason,
                gameSecond);
            return inactive;
        }

        SandboxDecision decision = Authority.CheckPermission(SandboxPermission.EnableSandbox, Policy);
        if (!decision.Allowed)
        {
            RecordAudit(
                SandboxOperationKind.SetFeature,
                feature,
                allowed: false,
                decision.Reason,
                decision.Message,
                reason,
                gameSecond);
            return decision;
        }

        SandboxSessionState next = Session.Clone();
        next.Rules.Features = enabled
            ? next.Rules.Features | feature
            : next.Rules.Features & ~feature;
        next.Rules.Normalize();
        Session = next;

        RecordAudit(
            SandboxOperationKind.SetFeature,
            feature,
            allowed: true,
            SandboxDenialReason.None,
            SandboxJson.NormalizeText(reason, SandboxJson.MaxReasonLength),
            $"enabled={enabled};rules={(int)Session.Rules.Features}",
            gameSecond);

        return SandboxDecision.Allow(SandboxPermission.EnableSandbox);
    }

    /// <summary>Сериализует состояние песочной сессии в JSON.</summary>
    public string ExportSessionJson() => SandboxSessionState.ToJson(Session);

    /// <summary>Сериализует журнал аудита в JSON.</summary>
    public string ExportAuditJson() => SandboxAuditLog.ToJson(Audit);

    private void RecordAudit(
        SandboxOperationKind operation,
        SandboxFeature feature,
        bool allowed,
        SandboxDenialReason reason,
        string reasonText,
        string detail,
        long gameSecond)
    {
        Audit.Record(new SandboxAuditDraft(
            gameSecond,
            Authority.Role,
            operation,
            Authority.ActorId,
            Authority.ActorName,
            allowed,
            reason,
            reasonText,
            detail,
            WorldSeed,
            Session.SessionId,
            feature,
            RoomCode));
    }
}