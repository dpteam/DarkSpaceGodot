namespace DarkSpace.Core.Curiosities;

/// <summary>Результат сканирования диковинки и записи в журнал открытий.</summary>
/// <param name="CuriosityId">Идентификатор экземпляра.</param>
/// <param name="IsNewDiscovery">Истина, если диковинка найдена впервые.</param>
/// <param name="ScanCount">Общее число сканирований после этого вызова.</param>
/// <param name="RewardKind">Тип награды/эффекта.</param>
/// <param name="RewardText">Текст награды/эффекта.</param>
public sealed record CuriosityScanResult(
    ulong CuriosityId,
    bool IsNewDiscovery,
    int ScanCount,
    CuriosityRewardKind RewardKind,
    string RewardText);
