using System.Collections.Generic;
using DarkSpace.Core.Professions;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>
/// Применённый к старту новой игры план: профессия, режим/песочница, ник и бонусы.
/// </summary>
/// <remarks>
/// Возвращается <see cref="CharacterCreationService.BuildStartPlan"/> и хранится в
/// <c>GameContext.StartPlan</c>. План детерминирован от настроек и мирового сида: одинаковый
/// ввод даёт одинаковый <see cref="SandboxSessionState.SessionId"/> и состояние профессии.
/// </remarks>
public sealed class NewGameStartPlan
{
    internal NewGameStartPlan(
        NewGameSetup setup,
        ProfessionState professionState,
        SandboxSessionState sandbox,
        ProfessionContext professionContext,
        IReadOnlyList<ProfessionItem> bonusEquipment)
    {
        Setup = setup;
        ProfessionState = professionState;
        Sandbox = sandbox;
        ProfessionContext = professionContext;
        BonusEquipment = bonusEquipment;
    }

    /// <summary>Нормализованные настройки, из которых построен план.</summary>
    public NewGameSetup Setup { get; }

    /// <summary>Стартовое состояние профессии (выбрана профессия, нулевой опыт).</summary>
    public ProfessionState ProfessionState { get; }

    /// <summary>Состояние песочницы: выключено для «Дефолта», активно для «Креатива».</summary>
    public SandboxSessionState Sandbox { get; }

    /// <summary>
    /// Контекст профессии для старта. Сложность всегда эталонная (<see cref="GameDifficulty.Normal"/>),
    /// потому что выбор сложности — только заготовка; режим — Story или Sandbox.
    /// </summary>
    public ProfessionContext ProfessionContext { get; }

    /// <summary>Бонусное оборудование за особый ник (пусто, если бонус не принят).</summary>
    public IReadOnlyList<ProfessionItem> BonusEquipment { get; }

    /// <summary>Применяются ли эффекты выбранной сложности (в Phase 1 всегда <see langword="false"/>).</summary>
    public bool DifficultyApplied => false;

    /// <summary>Запланированная сложность из настроек (на игру пока не влияет).</summary>
    public PlannedDifficulty PlannedDifficulty => Setup.Difficulty;

    /// <summary>Выбран креатив-песочница.</summary>
    public bool IsCreative => Setup.IsCreative;

    /// <summary>Активна ли песочница в этом плане.</summary>
    public bool IsSandbox => Sandbox.Mode == SandboxMode.On;

    /// <summary>Ник игрока для метаданных сохранения и логов.</summary>
    public string PlayerName => Setup.Nickname;

    /// <summary>Пространство имён сейвов: <c>sandbox</c> для креатива, пусто для обычной игры.</summary>
    public string SaveNamespace => IsSandbox ? Sandbox.SaveFlag.Space : string.Empty;

    /// <summary>Префикс файлов слотов: <c>savegame-sandbox-</c> для креатива, пусто для обычной игры.</summary>
    public string SaveSlotPrefix => IsSandbox ? SandboxSaveSpace.SlotPrefix : string.Empty;

    /// <summary>Учитываются ли достижения и обычный прогресс в этом плане.</summary>
    public bool AchievementsEnabled => Sandbox.Isolation.CountsAchievements;
}
