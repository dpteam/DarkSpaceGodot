using System;

namespace DarkSpace.Core.Rewards.Platform;

/// <summary>
/// Мост между существующей системой достижений и платформенной очередью.
/// </summary>
/// <remarks>
/// Источник истины остаётся в <see cref="AchievementService"/>: мост только читает
/// <see cref="AchievementService.IsUnlocked"/> и ставит соответствующие достижения в
/// <see cref="AchievementSubmissionQueue"/>. Повторный вызов безопасен — уже отправленные
/// и полученные достижения отсекаются очередью.
/// </remarks>
public static class AchievementPlatformBridge
{
    /// <summary>
    /// Ставит в очередь все разблокированные достижения платформенного каталога.
    /// </summary>
    /// <param name="queue">Очередь отправки.</param>
    /// <param name="service">Сервис достижений — источник истины.</param>
    /// <param name="gameSecond">Игровая секунда разблокировки для новых заявок.</param>
    /// <returns>Сколько новых заявок принято в очередь.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="queue"/> или <paramref name="service"/> равны <see langword="null"/>.</exception>
    public static int PushUnlocked(
        AchievementSubmissionQueue queue,
        AchievementService service,
        long gameSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(service);

        int accepted = 0;
        foreach (string id in queue.Catalog.Ids)
        {
            if (!service.IsUnlocked(id))
            {
                continue;
            }

            AchievementSubmitResult result = queue.BeginAward(id, gameSecond);
            if (result == AchievementSubmitResult.Accepted)
            {
                accepted++;
            }
            else if (result == AchievementSubmitResult.QueueFull)
            {
                // Дальше все попытки упрутся в тот же лимит; досылаем после Update.
                break;
            }
        }

        return accepted;
    }
}