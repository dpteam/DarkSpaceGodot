using System;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Контекст, в котором игрок вводит секретный код: одиночная ли игра, разрешены ли коды,
/// не заблокирован ли ввод, какой мир и актор.
/// </summary>
/// <remarks>
/// Секретные коды разрешены только в одиночной игре (<see cref="IsSinglePlayer"/> = <see langword="true"/>).
/// Хост/игрок в мультиплеере получает отказ <see cref="SecretCodeDenialReason.MultiplayerNotAllowed"/>:
/// коды не должны влиять на общий мир и чужие достижения.
/// </remarks>
public sealed record SecretCodeContext
{
    /// <summary>Идёт одиночная игра (не сеть/кооп/мультиплеер).</summary>
    public bool IsSinglePlayer { get; init; } = true;

    /// <summary>Секретные коды разрешены настройками/политикой.</summary>
    public bool SecretCodesEnabled { get; init; } = true;

    /// <summary>Ввод сейчас заблокирован (открыт чат, диалог, загрузка и т.п.).</summary>
    public bool InputBlocked { get; init; }

    /// <summary>Активна ли песочница (информационный флаг для контрактов эффектов).</summary>
    public bool SandboxActive { get; init; }

    /// <summary>Мировой сид текущего мира.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Идентификатор игрока/актора для аудита.</summary>
    public string ActorId { get; init; } = string.Empty;

    /// <summary>Создаёт контекст одиночной игры с разрешёнными кодами и открытым вводом.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="actorId">Идентификатор актора.</param>
    /// <param name="sandboxActive">Активна ли песочница.</param>
    /// <returns>Контекст одиночной игры.</returns>
    public static SecretCodeContext SinglePlayer(ulong worldSeed = 0UL, string actorId = "", bool sandboxActive = false)
        => new()
        {
            IsSinglePlayer = true,
            SecretCodesEnabled = true,
            InputBlocked = false,
            SandboxActive = sandboxActive,
            WorldSeed = worldSeed,
            ActorId = actorId,
        };

    /// <summary>Создаёт контекст мультиплеера (коды запрещены).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="actorId">Идентификатор актора.</param>
    /// <returns>Контекст сетевой игры.</returns>
    public static SecretCodeContext Multiplayer(ulong worldSeed = 0UL, string actorId = "")
        => SinglePlayer(worldSeed, actorId) with { IsSinglePlayer = false };
}

/// <summary>Правила допуска ввода секретных кодов (одиночная игра и разрешения).</summary>
public static class SecretCodeEligibility
{
    /// <summary>Проверяет, можно ли принимать секретные коды в данном контексте.</summary>
    /// <param name="context">Контекст ввода (может быть <see langword="null"/>).</param>
    /// <returns><see cref="SecretCodeDenialReason.None"/> при допуске, иначе причину отказа.</returns>
    public static SecretCodeDenialReason Evaluate(SecretCodeContext? context)
    {
        if (context is null || !context.IsSinglePlayer)
        {
            return SecretCodeDenialReason.MultiplayerNotAllowed;
        }

        if (!context.SecretCodesEnabled)
        {
            return SecretCodeDenialReason.DisabledBySettings;
        }

        if (context.InputBlocked)
        {
            return SecretCodeDenialReason.InputBlocked;
        }

        return SecretCodeDenialReason.None;
    }

    /// <summary>Проверяет, разрешён ли ввод кодов в контексте.</summary>
    /// <param name="context">Контекст ввода (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если код можно принять.</returns>
    public static bool IsEligible(SecretCodeContext? context) => Evaluate(context) == SecretCodeDenialReason.None;

    /// <summary>Человекочитаемая причина отказа для интерфейса и тостов.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <returns>Текст на русском языке.</returns>
    public static string DenialTitle(SecretCodeDenialReason reason) => reason switch
    {
        SecretCodeDenialReason.None => string.Empty,
        SecretCodeDenialReason.MultiplayerNotAllowed => "Только одиночная игра",
        SecretCodeDenialReason.DisabledBySettings => "Секретные коды отключены в настройках",
        SecretCodeDenialReason.InputBlocked => "Ввод сейчас заблокирован",
        SecretCodeDenialReason.OnCooldown => "Код ещё перезаряжается",
        SecretCodeDenialReason.InvalidInput => "Некорректный ввод",
        SecretCodeDenialReason.UnknownCode => "Неизвестный код",
        _ => "Ввод отклонён",
    };
}

/// <summary>
/// Намерение применить эффект секретного кода. Это чистый контракт для внешнего слоя
/// (мира, песочницы, UI): контроллер не мутирует мир и не применяет эффект сам.
/// </summary>
/// <param name="Kind">Тип эффекта.</param>
/// <param name="Key">Стабильный ключ-контракт эффекта.</param>
/// <param name="Summary">Человекочитаемое описание эффекта.</param>
/// <param name="IsToggle">Переключаемый ли эффект.</param>
/// <param name="ToggleEnabled">Новое состояние переключателя (true для непереключаемых эффектов).</param>
/// <param name="DisablesAchievements">Помечает ли эффект прогресс/достижения как затронутые.</param>
/// <param name="CodeId">Идентификатор кода, породившего намерение.</param>
/// <param name="FirstUnlock">Код найден впервые.</param>
public sealed record SecretEffectIntent(
    SecretEffectKind Kind,
    string Key,
    string Summary,
    bool IsToggle,
    bool ToggleEnabled,
    bool DisablesAchievements,
    string CodeId,
    bool FirstUnlock);

/// <summary>Результат обработки одной попытки ввода секретного кода.</summary>
/// <param name="CodeId">Идентификатор кода.</param>
/// <param name="Kind">Тип ввода кода.</param>
/// <param name="GameSeconds">Игровое время попытки, с.</param>
/// <param name="Accepted">Код принят и применён к состоянию.</param>
/// <param name="Reason">Причина отказа (<see cref="SecretCodeDenialReason.None"/> при успехе).</param>
/// <param name="FirstDiscovery">Код найден впервые (для принятых).</param>
/// <param name="Effect">Намерение эффекта (для принятых), иначе <see langword="null"/>.</param>
public sealed record SecretCodeRedemption(
    string CodeId,
    SecretCodeKind Kind,
    double GameSeconds,
    bool Accepted,
    SecretCodeDenialReason Reason,
    bool FirstDiscovery,
    SecretEffectIntent? Effect);
