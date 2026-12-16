namespace DarkSpace.Core.Rewards;

/// <summary>
/// Косметическая награда достижения: титул, рамка или памятная запись.
/// </summary>
/// <remarks>
/// Награды не дают кредитов, предметов, урона, скорости или иных игровых преимуществ
/// и не имеют срока действия.
/// </remarks>
/// <param name="Kind">Вид награды.</param>
/// <param name="Id">Стабильный идентификатор награды (уникален в каталоге).</param>
/// <param name="Title">Короткое название для UI.</param>
/// <param name="Description">Описание награды в лоре Dark Space.</param>
public sealed record AchievementReward(
    RewardKind Kind,
    string Id,
    string Title,
    string Description);
