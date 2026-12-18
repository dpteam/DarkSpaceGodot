using DarkSpace.Core.Quests;
using DarkSpace.Core.Sandbox;
using DarkSpace.Gameplay;

namespace DarkSpace.UI.Gameplay.Quests;

/// <summary>
/// Godot-граница проводки заданий: один <see cref="QuestRuntime"/> на текущую вселенную,
/// привязанный к <see cref="GameContext"/> (мировой сид, песочница, банк наград).
/// </summary>
/// <remarks>
/// <para>
/// Хаб станции и полёт берут один и тот же рантайм, поэтому журнал, принятые задания и
/// накопленные награды переживают переход «станция → рейс → док». Смена мирового сида
/// создаёт новый рантайм (новая игра не наследует журнал прошлой).
/// </para>
/// <para>
/// Класс не создаёт узлов и не читает ввод: только хранит адаптер и подключает приёмник наград
/// (<see cref="GameContext.ApplyQuestReward"/>), который копит кредиты/предметы/репутацию до
/// применения живыми системами.
/// </para>
/// </remarks>
public static class QuestRuntimeHost
{
    private static QuestRuntime? _runtime;
    private static ulong _worldSeed;

    /// <summary>Текущий рантайм заданий или <see langword="null"/>, если ещё не создан.</summary>
    public static QuestRuntime? Current => _runtime;

    /// <summary>
    /// Возвращает рантайм для мира, создавая его при первом обращении или смене сида.
    /// </summary>
    /// <param name="worldSeed">Мировой сид текущей сессии.</param>
    public static QuestRuntime Ensure(ulong worldSeed)
    {
        if (_runtime is not null && _worldSeed == worldSeed)
        {
            return _runtime;
        }

        _worldSeed = worldSeed;
        SandboxConfig? sandbox = GameContext.CurrentStartPlan is { IsSandbox: true } plan
            ? SandboxConfig.CreateEnabled(worldSeed, plan.Sandbox.Rules, "креатив-сессия игрока")
            : null;
        _runtime = new QuestRuntime(worldSeed, sandbox, new GameContextQuestRewardSink());
        return _runtime;
    }

    /// <summary>Сбрасывает рантайм (выход в меню/новая игра).</summary>
    public static void Reset() => _runtime = null;

    private sealed class GameContextQuestRewardSink : IQuestRewardSink
    {
        public void Apply(QuestRewardApplication reward) => GameContext.ApplyQuestReward(reward);
    }
}