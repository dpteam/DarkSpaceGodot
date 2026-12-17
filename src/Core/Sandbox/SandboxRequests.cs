using System;
using System.Globalization;

namespace DarkSpace.Core.Sandbox;

/// <summary>Результат проверки декларативного отладочного запроса.</summary>
/// <param name="Accepted">Запрос принят.</param>
/// <param name="Reason">Причина отказа (<see cref="SandboxDenialReason.None"/> при успехе).</param>
/// <param name="Message">Фраза для UI/лога.</param>
/// <param name="EffectiveAmount">Итоговая сумма после клампа (0, если не применимо).</param>
/// <param name="EffectiveCount">Итоговое количество после клампа (0, если не применимо).</param>
/// <param name="Clamped">Значение было уменьшено до лимита.</param>
public readonly record struct SandboxRequestResult(
    bool Accepted,
    SandboxDenialReason Reason,
    string Message,
    double EffectiveAmount = 0.0,
    int EffectiveCount = 0,
    bool Clamped = false)
{
    /// <summary>Запрос принят с сообщением.</summary>
    /// <param name="message">Сообщение для UI/лога.</param>
    /// <param name="amount">Итоговая сумма.</param>
    /// <param name="count">Итоговое количество.</param>
    /// <param name="clamped">Значение уменьшено до лимита.</param>
    public static SandboxRequestResult Allow(
        string message,
        double amount = 0.0,
        int count = 0,
        bool clamped = false)
        => new(true, SandboxDenialReason.None, message, amount, count, clamped);

    /// <summary>Запрос отклонён с причиной и фразой.</summary>
    /// <param name="reason">Причина.</param>
    /// <param name="message">Фраза для игрока.</param>
    public static SandboxRequestResult Deny(SandboxDenialReason reason, string message)
        => new(false, reason, message);
}

/// <summary>
/// Декларативный отладочный запрос песочницы. Запрос ничего не меняет в мире: он описывает
/// намерение, а вызывающий слой (UI/консоль/команда) решает, как его применить.
/// </summary>
public interface ISandboxRequest
{
    /// <summary>Операция для журнала аудита.</summary>
    SandboxOperationKind Operation { get; }

    /// <summary>Причина запроса (обязательна для журнала).</summary>
    string Reason { get; }

    /// <summary>Какое право нужно для выполнения запроса.</summary>
    SandboxPermission RequiredPermission { get; }

    /// <summary>Какая функция песочницы должна быть включена (или <see cref="SandboxFeature.None"/>).</summary>
    SandboxFeature RequiredFeature { get; }

    /// <summary>Проверяет структурную корректность и лимиты без проверки прав.</summary>
    /// <param name="rules">Правила песочницы.</param>
    SandboxRequestResult Validate(SandboxRules rules);
}

/// <summary>Запрос на выдачу предмета, корабля, модуля, улучшения, кредитов или Архикоина.</summary>
/// <param name="Kind">Что выдаём.</param>
/// <param name="TargetId">Идентификатор цели (для валюты может быть пустым).</param>
/// <param name="Amount">Сумма или количество.</param>
/// <param name="Reason">Причина выдачи.</param>
public sealed record SandboxGrant(
    SandboxGrantKind Kind,
    string TargetId,
    double Amount,
    string Reason) : ISandboxRequest
{
    /// <inheritdoc />
    public SandboxOperationKind Operation => Kind switch
    {
        SandboxGrantKind.Item => SandboxOperationKind.GrantItem,
        SandboxGrantKind.Ship => SandboxOperationKind.GrantShip,
        SandboxGrantKind.Module => SandboxOperationKind.GrantModule,
        SandboxGrantKind.Upgrade => SandboxOperationKind.GrantUpgrade,
        SandboxGrantKind.Credits => SandboxOperationKind.GrantCredits,
        SandboxGrantKind.ArchiCoin => SandboxOperationKind.GrantArchiCoin,
        _ => SandboxOperationKind.UnknownOperation,
    };

    /// <inheritdoc />
    public SandboxPermission RequiredPermission => Kind is SandboxGrantKind.Credits or SandboxGrantKind.ArchiCoin
        ? SandboxPermission.GrantResources
        : SandboxPermission.Spawn;

    /// <inheritdoc />
    public SandboxFeature RequiredFeature => Kind switch
    {
        SandboxGrantKind.Item => SandboxFeature.SpawnItems,
        SandboxGrantKind.Ship
            or SandboxGrantKind.Module
            or SandboxGrantKind.Upgrade => SandboxFeature.AllShipsAndModules,
        SandboxGrantKind.Credits => SandboxFeature.FreeCredits,
        SandboxGrantKind.ArchiCoin => SandboxFeature.FreeArchiCoin,
        _ => SandboxFeature.None,
    };

    /// <inheritdoc />
    public SandboxRequestResult Validate(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (!Enum.IsDefined(typeof(SandboxGrantKind), Kind))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidRequest,
                "Неизвестный вид выдачи песочницы.");
        }

        if (!SandboxJson.HasReason(Reason))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.ReasonRequired,
                "Для выдачи нужна причина длиной не менее трёх символов.");
        }

        if (!rules.Allows(RequiredFeature))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                "Эта выдача не включена в правилах песочницы.");
        }

        if (Kind is SandboxGrantKind.Credits or SandboxGrantKind.ArchiCoin)
        {
            if (!double.IsFinite(Amount) || Amount <= 0.0)
            {
                return SandboxRequestResult.Deny(
                    SandboxDenialReason.InvalidAmount,
                    "Сумма выдачи должна быть положительной и конечной.");
            }

            double limit = Kind == SandboxGrantKind.Credits ? rules.MaxCreditsPerGrant : rules.MaxGrantQuantity;
            double effective = Math.Min(Amount, limit);
            return SandboxRequestResult.Allow(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Выдано {effective:0.###} ({Kind})."),
                amount: effective,
                clamped: Amount > limit);
        }

        if (string.IsNullOrWhiteSpace(TargetId))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidTarget,
                "Не указан идентификатор выдаваемого объекта.");
        }

        if (!double.IsFinite(Amount) || Amount < 1.0)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidAmount,
                "Количество должно быть не меньше единицы.");
        }

        double quantity = Math.Min(Amount, rules.MaxGrantQuantity);
        return SandboxRequestResult.Allow(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Выдано «{TargetId}» x{quantity:0.###}."),
            amount: quantity,
            clamped: Amount > rules.MaxGrantQuantity);
    }
}

/// <summary>Запрос на спавн предмета, корабля или NPC в мире.</summary>
/// <param name="Kind">Что спавним.</param>
/// <param name="TargetId">Идентификатор объекта.</param>
/// <param name="Count">Количество.</param>
/// <param name="Reason">Причина спавна.</param>
public sealed record SandboxSpawn(
    SandboxSpawnKind Kind,
    string TargetId,
    int Count,
    string Reason) : ISandboxRequest
{
    /// <inheritdoc />
    public SandboxOperationKind Operation => Kind switch
    {
        SandboxSpawnKind.Item => SandboxOperationKind.SpawnItem,
        SandboxSpawnKind.Ship => SandboxOperationKind.SpawnShip,
        SandboxSpawnKind.Npc => SandboxOperationKind.SpawnNpc,
        _ => SandboxOperationKind.UnknownOperation,
    };

    /// <inheritdoc />
    public SandboxPermission RequiredPermission => SandboxPermission.Spawn;

    /// <inheritdoc />
    public SandboxFeature RequiredFeature => Kind switch
    {
        SandboxSpawnKind.Item => SandboxFeature.SpawnItems,
        SandboxSpawnKind.Ship => SandboxFeature.SpawnShips,
        SandboxSpawnKind.Npc => SandboxFeature.SpawnNpc,
        _ => SandboxFeature.None,
    };

    /// <inheritdoc />
    public SandboxRequestResult Validate(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (!Enum.IsDefined(typeof(SandboxSpawnKind), Kind))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidRequest,
                "Неизвестный вид спавна песочницы.");
        }

        if (!SandboxJson.HasReason(Reason))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.ReasonRequired,
                "Для спавна нужна причина длиной не менее трёх символов.");
        }

        if (string.IsNullOrWhiteSpace(TargetId))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidTarget,
                "Не указан идентификатор спавнимого объекта.");
        }

        if (!rules.Allows(RequiredFeature))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                "Этот вид спавна не включён в правилах песочницы.");
        }

        if (Count < 1)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidCount,
                "Количество спавна должно быть не меньше единицы.");
        }

        int effective = Math.Min(Count, rules.MaxSpawnCount);
        return SandboxRequestResult.Allow(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Спавн «{TargetId}» x{effective} ({Kind})."),
            count: effective,
            clamped: Count > rules.MaxSpawnCount);
    }
}

/// <summary>Запрос на телепорт в систему, на станцию или на планету.</summary>
/// <param name="Kind">Куда телепортируем.</param>
/// <param name="GalaxyIndex">Индекс галактики (0–255).</param>
/// <param name="SystemIndex">Индекс системы (0–255).</param>
/// <param name="PlanetIndex">Индекс планеты (0–11) или −1.</param>
/// <param name="Reason">Причина телепорта.</param>
public sealed record SandboxTeleport(
    SandboxTeleportKind Kind,
    int GalaxyIndex,
    int SystemIndex,
    int PlanetIndex,
    string Reason) : ISandboxRequest
{
    /// <inheritdoc />
    public SandboxOperationKind Operation => SandboxOperationKind.Teleport;

    /// <inheritdoc />
    public SandboxPermission RequiredPermission => SandboxPermission.Teleport;

    /// <inheritdoc />
    public SandboxFeature RequiredFeature => SandboxFeature.Teleport;

    /// <inheritdoc />
    public SandboxRequestResult Validate(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (!Enum.IsDefined(typeof(SandboxTeleportKind), Kind))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidRequest,
                "Неизвестный вид телепорта песочницы.");
        }

        if (!SandboxJson.HasReason(Reason))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.ReasonRequired,
                "Для телепорта нужна причина длиной не менее трёх символов.");
        }

        if (!rules.Allows(SandboxFeature.Teleport))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                "Телепорт не включён в правилах песочницы.");
        }

        if (GalaxyIndex < 0 || GalaxyIndex > SandboxLimits.MaxGalaxyIndex)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidIndex,
                "Индекс галактики вне диапазона 0–255.");
        }

        if (SystemIndex < 0 || SystemIndex > SandboxLimits.MaxSystemIndex)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidIndex,
                "Индекс системы вне диапазона 0–255.");
        }

        if (Kind == SandboxTeleportKind.Planet
            && (PlanetIndex < 0 || PlanetIndex > SandboxLimits.MaxPlanetIndex))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidIndex,
                "Индекс планеты вне диапазона 0–11.");
        }

        string suffix = Kind == SandboxTeleportKind.Planet
            ? string.Create(CultureInfo.InvariantCulture, $", планета {PlanetIndex}.")
            : ".";
        return SandboxRequestResult.Allow(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Телепорт: галактика {GalaxyIndex}, система {SystemIndex}{suffix}"));
    }
}

/// <summary>Запрос на смену звёздной системы.</summary>
/// <param name="GalaxyIndex">Индекс галактики (0–255).</param>
/// <param name="SystemIndex">Индекс системы (0–255).</param>
/// <param name="Reason">Причина смены системы.</param>
public sealed record SandboxChangeSystem(
    int GalaxyIndex,
    int SystemIndex,
    string Reason) : ISandboxRequest
{
    /// <inheritdoc />
    public SandboxOperationKind Operation => SandboxOperationKind.ChangeSystem;

    /// <inheritdoc />
    public SandboxPermission RequiredPermission => SandboxPermission.Teleport;

    /// <inheritdoc />
    public SandboxFeature RequiredFeature => SandboxFeature.Teleport;

    /// <inheritdoc />
    public SandboxRequestResult Validate(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (!SandboxJson.HasReason(Reason))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.ReasonRequired,
                "Для смены системы нужна причина длиной не менее трёх символов.");
        }

        if (!rules.Allows(SandboxFeature.Teleport))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                "Смена системы не включена в правилах песочницы.");
        }

        if (GalaxyIndex < 0 || GalaxyIndex > SandboxLimits.MaxGalaxyIndex)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidIndex,
                "Индекс галактики вне диапазона 0–255.");
        }

        if (SystemIndex < 0 || SystemIndex > SandboxLimits.MaxSystemIndex)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidIndex,
                "Индекс системы вне диапазона 0–255.");
        }

        return SandboxRequestResult.Allow(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Смена системы: галактика {GalaxyIndex}, система {SystemIndex}."));
    }
}

/// <summary>Запрос на открытие рецепта, чертежа или всего контента.</summary>
/// <param name="Kind">Что открываем.</param>
/// <param name="TargetId">Идентификатор рецепта/чертежа (для «всего» может быть пустым).</param>
/// <param name="Reason">Причина открытия.</param>
public sealed record SandboxUnlock(
    SandboxUnlockKind Kind,
    string TargetId,
    string Reason) : ISandboxRequest
{
    /// <inheritdoc />
    public SandboxOperationKind Operation => Kind switch
    {
        SandboxUnlockKind.Recipe => SandboxOperationKind.UnlockRecipe,
        SandboxUnlockKind.Blueprint => SandboxOperationKind.UnlockBlueprint,
        _ => SandboxOperationKind.UnlockRecipe,
    };

    /// <inheritdoc />
    public SandboxPermission RequiredPermission => SandboxPermission.UnlockContent;

    /// <inheritdoc />
    public SandboxFeature RequiredFeature => Kind switch
    {
        SandboxUnlockKind.Recipe or SandboxUnlockKind.AllRecipes => SandboxFeature.AllRecipes,
        SandboxUnlockKind.Blueprint or SandboxUnlockKind.AllBlueprints => SandboxFeature.AllBlueprints,
        SandboxUnlockKind.AllContent => SandboxFeature.AllRecipes
            | SandboxFeature.AllBlueprints
            | SandboxFeature.AllShipsAndModules,
        _ => SandboxFeature.None,
    };

    /// <inheritdoc />
    public SandboxRequestResult Validate(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (!Enum.IsDefined(typeof(SandboxUnlockKind), Kind))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidRequest,
                "Неизвестный вид открытия контента.");
        }

        if (!SandboxJson.HasReason(Reason))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.ReasonRequired,
                "Для открытия контента нужна причина длиной не менее трёх символов.");
        }

        if (!rules.Allows(RequiredFeature))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                "Открытие этого контента не включено в правилах песочницы.");
        }

        if (Kind is SandboxUnlockKind.Recipe or SandboxUnlockKind.Blueprint
            && string.IsNullOrWhiteSpace(TargetId))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidTarget,
                "Не указан идентификатор рецепта или чертежа.");
        }

        return SandboxRequestResult.Allow(
            Kind == SandboxUnlockKind.AllContent
                ? "Открыт весь контент песочницы."
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"Открыто: {Kind} «{TargetId}»."));
    }
}

/// <summary>Запрос на выбор любой сюжетной миссии или контракта.</summary>
/// <param name="MissionId">Идентификатор миссии/контракта (может быть пустым при выборе по индексу).</param>
/// <param name="OfferIndex">Индекс предложения (0–255) или −1.</param>
/// <param name="Reason">Причина выбора.</param>
public sealed record SandboxMissionSelection(
    string MissionId,
    int OfferIndex,
    string Reason) : ISandboxRequest
{
    /// <inheritdoc />
    public SandboxOperationKind Operation => SandboxOperationKind.SelectMission;

    /// <inheritdoc />
    public SandboxPermission RequiredPermission => SandboxPermission.SelectMission;

    /// <inheritdoc />
    public SandboxFeature RequiredFeature => SandboxFeature.AnyMission;

    /// <inheritdoc />
    public SandboxRequestResult Validate(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (!SandboxJson.HasReason(Reason))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.ReasonRequired,
                "Для выбора миссии нужна причина длиной не менее трёх символов.");
        }

        if (!rules.Allows(SandboxFeature.AnyMission))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.FeatureNotAllowed,
                "Выбор любой миссии не включён в правилах песочницы.");
        }

        bool hasId = !string.IsNullOrWhiteSpace(MissionId);
        if (!hasId && (OfferIndex < 0 || OfferIndex > SandboxLimits.MaxMissionOfferIndex))
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidTarget,
                "Укажите идентификатор миссии или индекс предложения 0–255.");
        }

        if (OfferIndex < -1 || OfferIndex > SandboxLimits.MaxMissionOfferIndex)
        {
            return SandboxRequestResult.Deny(
                SandboxDenialReason.InvalidIndex,
                "Индекс предложения вне диапазона 0–255.");
        }

        return SandboxRequestResult.Allow(
            hasId
                ? string.Create(CultureInfo.InvariantCulture, $"Выбрана миссия «{MissionId}».")
                : string.Create(CultureInfo.InvariantCulture, $"Выбрано предложение #{OfferIndex}."));
    }
}

/// <summary>Проверка запроса с учётом прав роли и серверной политики.</summary>
public static class SandboxRequestValidator
{
    /// <summary>Проверяет запрос: структура/лимиты, затем права и функция песочницы.</summary>
    /// <param name="request">Декларативный запрос.</param>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="authority">Контекст прав.</param>
    /// <param name="policy">Серверная политика.</param>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static SandboxRequestResult Validate(
        ISandboxRequest request,
        SandboxRules rules,
        SandboxAuthority authority,
        SandboxServerPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(policy);

        SandboxRequestResult structural = request.Validate(rules);
        if (!structural.Accepted)
        {
            return structural;
        }

        SandboxDecision permission = authority.CheckPermission(request.RequiredPermission, policy);
        if (!permission.Allowed)
        {
            return SandboxRequestResult.Deny(permission.Reason, permission.Message);
        }

        if (request.RequiredFeature != SandboxFeature.None)
        {
            SandboxDecision feature = authority.CheckFeature(request.RequiredFeature, rules, policy);
            if (!feature.Allowed)
            {
                return SandboxRequestResult.Deny(feature.Reason, feature.Message);
            }
        }

        return structural;
    }
}