using DarkSpace.Core.Quests;

namespace DarkSpace.Gameplay;

public static partial class GameContext
{
    /// <summary>
    /// Банк наград заданий: интенты, применённые ядром (<see cref="QuestRuntime"/>), но ещё не
    /// разнесённые по живым системам инвентаря/репутации. Кредиты банка добавляются к стартовому
    /// балансу следующего рейса в <see cref="PeekHubStateForFlight"/> и <see cref="ConsumeHubStateForFlight"/>.
    /// </summary>
    public static QuestRewardBank QuestRewards { get; private set; } = new();

    /// <summary>Применяет данные награды задания в банк (интенты мира).</summary>
    /// <param name="reward">Данные награды/последствий из <see cref="QuestResult.Reward"/>.</param>
    public static void ApplyQuestReward(QuestRewardApplication reward)
    {
        if (reward is null || reward.IsEmpty)
        {
            return;
        }

        QuestRewards.Apply(reward);
    }

    /// <summary>Сбрасывает банк наград заданий (новая игра/выход в меню).</summary>
    public static void ResetQuestRewards() => QuestRewards = new QuestRewardBank();
}