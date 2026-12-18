using System.Collections.Generic;

namespace DarkSpace.Core.Rewards.Platform;

/// <summary>
/// Статус одной заявки на достижение во внешней платформе (Xbox/Steam-подобной).
/// </summary>
public enum AchievementAwardStatus
{
    /// <summary>Платформа ещё обрабатывает заявку; слот очереди занят.</summary>
    Pending = 0,

    /// <summary>Платформа подтвердила достижение; слот освобождается.</summary>
    Completed = 1,

    /// <summary>Платформа отклонила или не смогла обработать заявку; слот освобождается.</summary>
    Failed = 2,
}

/// <summary>
/// Результат попытки поставить достижение в очередь отправки.
/// </summary>
public enum AchievementSubmitResult
{
    /// <summary>Заявка принята и занимает слот очереди.</summary>
    Accepted = 0,

    /// <summary>Достижение уже отмечено как полученное локально.</summary>
    AlreadyEarned = 1,

    /// <summary>Такое достижение уже ждёт ответа платформы.</summary>
    Duplicate = 2,

    /// <summary>Все слоты одновременных заявок заняты.</summary>
    QueueFull = 3,

    /// <summary>Идентификатор неизвестен каталогу платформенного моста.</summary>
    UnknownAchievement = 4,

    /// <summary>Провайдер вернул <see langword="false"/> из <c>BeginAward</c>.</summary>
    ProviderRejected = 5,

    /// <summary>Провайдер бросил исключение; очередь продолжает работать.</summary>
    ProviderError = 6,
}

/// <summary>
/// Одна заявка на достижение, передаваемая провайдеру платформы.
/// </summary>
/// <param name="Index">Индекс в стабильной платформенной маске.</param>
/// <param name="Id">Стабильный идентификатор достижения Dark Space.</param>
/// <param name="GameSecond">Игровая секунда разблокировки (не системное время).</param>
/// <param name="Sequence">Порядковый номер заявки в очереди (для детерминированной сортировки).</param>
public readonly record struct AchievementAward(
    int Index,
    string Id,
    long GameSecond,
    int Sequence);

/// <summary>
/// Подтверждённое платформой достижение для колбэка и UI.
/// </summary>
/// <param name="Index">Индекс в стабильной платформенной маске.</param>
/// <param name="Id">Стабильный идентификатор достижения Dark Space.</param>
/// <param name="GameSecond">Игровая секунда разблокировки.</param>
/// <param name="Sequence">Порядковый номер заявки в очереди.</param>
public sealed record EarnedAchievement(int Index, string Id, long GameSecond, int Sequence);

/// <summary>
/// Колбэк завершённых платформенных достижений за один <c>Update</c>.
/// </summary>
/// <param name="earned">Подтверждённые достижения в порядке постановки в очередь; список не пустой.</param>
public delegate void EarnedAchievementsCallback(IReadOnlyList<EarnedAchievement> earned);