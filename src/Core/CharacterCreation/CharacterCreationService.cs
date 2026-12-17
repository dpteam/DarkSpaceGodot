using System;
using System.Collections.Generic;
using DarkSpace.Core.Professions;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>
/// Применение выбора экрана создания персонажа к старту новой игры.
/// </summary>
/// <remarks>
/// Сервис не зависит от движка и файловой системы: UI/геймплей передают настройки и мировой сид,
/// а получают готовый <see cref="NewGameStartPlan"/> с <see cref="ProfessionState"/> и
/// <see cref="SandboxSessionState"/> (права/изоляция сейвов/прогресса песочницы).
/// </remarks>
public static class CharacterCreationService
{
    /// <summary>Причина включения песочницы при старте креатива.</summary>
    public const string CreativeReason = "Новая игра: режим креатива (песочница)";

    /// <summary>Идентификатор локального актора по умолчанию.</summary>
    public const string DefaultActorId = "local-player";

    /// <summary>
    /// Строит детерминированный план старта из настроек и мирового сида.
    /// </summary>
    /// <param name="setup">Настройки создания персонажа (копируются и нормализуются).</param>
    /// <param name="worldSeed">Мировой сид новой сессии.</param>
    /// <param name="actorId">Идентификатор локального игрока для песочной сессии.</param>
    /// <returns>План старта с профессией, песочницей и контекстом прогрессии.</returns>
    /// <exception cref="ArgumentNullException">Настройки равны <see langword="null"/>.</exception>
    public static NewGameStartPlan BuildStartPlan(
        NewGameSetup setup,
        ulong worldSeed,
        string actorId = DefaultActorId)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var copy = setup.Clone();
        copy.Normalize();
        string safeActorId = string.IsNullOrWhiteSpace(actorId) ? DefaultActorId : actorId.Trim();

        SandboxSessionState sandbox = copy.IsCreative
            ? SandboxSessionState.CreateActivated(
                worldSeed,
                SandboxAuthority.SinglePlayer(safeActorId, copy.Nickname),
                SandboxRules.CreateDefault(),
                activatedAtSecond: 0,
                reason: CreativeReason,
                serverAuthorized: false)
            : SandboxSessionState.CreateDisabled(worldSeed);

        // Сложность — заготовка: эффекты не реализованы, поэтому контекст всегда Normal.
        ProfessionContext context = new(
            GameDifficulty.Normal,
            copy.IsCreative ? ProfessionGameMode.Sandbox : ProfessionGameMode.Story);
        ProfessionState profession = ProfessionState.Create(copy.Profession, gameSecond: 0);
        IReadOnlyList<ProfessionItem> bonus = copy.BonusEquipment;
        return new NewGameStartPlan(copy, profession, sandbox, context, bonus);
    }

    /// <summary>
    /// Проверяет согласованность плана старта: настройки, профессию, песочницу и бонус.
    /// Пустой список — план корректен.
    /// </summary>
    /// <param name="plan">План старта.</param>
    /// <exception cref="ArgumentNullException">План равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> ValidateStartPlan(NewGameStartPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var issues = new List<string>();
        issues.AddRange(plan.Setup.Validate());
        if (plan.ProfessionState.Profession != plan.Setup.Profession)
        {
            issues.Add("Профессия в плане не совпадает с выбранной профессией.");
        }

        if (plan.ProfessionState.Level != 1 || plan.ProfessionState.Experience != 0)
        {
            issues.Add("Стартовая профессия должна начинаться с уровня 1 и нулевого опыта.");
        }

        if (plan.IsCreative != (plan.Sandbox.Mode == SandboxMode.On))
        {
            issues.Add("Режим песочницы не совпадает с выбранным режимом игры.");
        }

        issues.AddRange(plan.Sandbox.Validate());
        if (plan.ProfessionContext.Difficulty != GameDifficulty.Normal)
        {
            issues.Add("Заготовка сложности не должна менять эталонную сложность профессии.");
        }

        ProfessionGameMode expectedMode = plan.IsCreative ? ProfessionGameMode.Sandbox : ProfessionGameMode.Story;
        if (plan.ProfessionContext.Mode != expectedMode)
        {
            issues.Add("Режим прогрессии профессии не совпадает с выбранным режимом игры.");
        }

        if (plan.DifficultyApplied)
        {
            issues.Add("Эффекты сложности в Phase 1 не должны применяться.");
        }

        if (plan.BonusEquipment.Count > 0 && !plan.Setup.AcceptNicknameBonus)
        {
            issues.Add("Бонусное оборудование выдано без явного согласия игрока.");
        }

        return issues;
    }
}
