using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Контекст игрока для проверки обнаружения и открытия тайн станции.</summary>
public sealed class SecretDetectionContext
{
    /// <summary>Навык восприятия/внимательности 0..10.</summary>
    public int PerceptionSkill { get; init; }

    /// <summary>Идентификатор профессии (например, <c>engineer</c>) или <see langword="null"/>.</summary>
    public string? ProfessionId { get; init; }

    /// <summary>Предметы в инвентаре (ASCII id).</summary>
    public IReadOnlyCollection<string>? Items { get; init; }

    /// <summary>Идентификаторы услышанных слухов (равны <see cref="StationSecret.Id"/>).</summary>
    public IReadOnlyCollection<int>? KnownRumors { get; init; }

    /// <summary>Детерминированный бросок удачи 0..9999 (меньше — удачливее); по умолчанию 9999 (не повезло).</summary>
    public int LuckBasisPoints { get; init; } = 9999;

    /// <summary>Навык взлома/работы с терминалами 0..10.</summary>
    public int LockpickSkill { get; init; }

    /// <summary>Игрок целенаправленно ищет скрытые проходы (осматривает стены, сканирует).</summary>
    public bool SearchingHiddenPassages { get; init; }

    /// <summary>Проверяет наличие предмета в контексте.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public bool HasItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || Items is null)
        {
            return false;
        }

        foreach (string item in Items)
        {
            if (string.Equals(item, itemId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, известен ли слух с указанным идентификатором тайны.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    public bool KnowsRumor(int secretId)
    {
        if (KnownRumors is null)
        {
            return false;
        }

        foreach (int known in KnownRumors)
        {
            if (known == secretId)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Результат проверки обнаружения тайны.</summary>
/// <param name="CanDiscover">Может ли контекст обнаружить тайну.</param>
/// <param name="Method">Сработавший способ или <see cref="StationSecretDetection.None"/>.</param>
/// <param name="Reason">Короткое пояснение для UI/дневника.</param>
public readonly record struct SecretDiscoveryResult(
    bool CanDiscover,
    StationSecretDetection Method,
    string Reason);

/// <summary>
/// Детерминированные правила обнаружения и открытия тайн мега-станции.
/// </summary>
/// <remarks>
/// Проверка чистая и не зависит от времени/случайности: способы перебираются в фиксированном порядке
/// <see cref="StationSecretDetection"/> (Perception → Profession → Item → Rumor → RandomFind →
/// HiddenPassage → Puzzle). Первый сработавший способ определяет метод обнаружения.
/// </remarks>
public static class MegaStationSecrets
{
    /// <summary>Минимальный шанс случайной находки (5 %).</summary>
    public const int RandomFindMinBasisPoints = 500;

    /// <summary>Максимальный шанс случайной находки (20 %).</summary>
    public const int RandomFindMaxBasisPoints = 2000;

    /// <summary>Порядок проверки флагов обнаружения.</summary>
    private static readonly StationSecretDetection[] DetectionOrder =
    {
        StationSecretDetection.Perception,
        StationSecretDetection.Profession,
        StationSecretDetection.Item,
        StationSecretDetection.Rumor,
        StationSecretDetection.RandomFind,
        StationSecretDetection.HiddenPassage,
        StationSecretDetection.Puzzle,
    };

    /// <summary>Проверяет, может ли игрок обнаружить тайну.</summary>
    /// <param name="secret">Тайна станции.</param>
    /// <param name="context">Контекст игрока; <see langword="null"/> трактуется как пустой.</param>
    /// <returns>Результат с методом обнаружения и пояснением.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="secret"/> равен <see langword="null"/>.</exception>
    public static SecretDiscoveryResult EvaluateDetection(StationSecret secret, SecretDetectionContext? context)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (context is null || secret.Detection == StationSecretDetection.None)
        {
            return new SecretDiscoveryResult(false, StationSecretDetection.None, "Нет подходящего способа обнаружения.");
        }

        for (int i = 0; i < DetectionOrder.Length; i++)
        {
            StationSecretDetection method = DetectionOrder[i];
            if ((secret.Detection & method) == 0)
            {
                continue;
            }

            if (IsDetectedBy(secret, context, method))
            {
                return new SecretDiscoveryResult(true, method, ReasonFor(method));
            }
        }

        return new SecretDiscoveryResult(false, StationSecretDetection.None, "Подсказок и навыков недостаточно.");
    }

    /// <summary>Проверяет, может ли игрок открыть/извлечь награду тайны.</summary>
    /// <param name="secret">Тайна станции.</param>
    /// <param name="context">Контекст игрока; <see langword="null"/> трактуется как пустой.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="secret"/> равен <see langword="null"/>.</exception>
    public static bool CanOpen(StationSecret secret, SecretDetectionContext? context)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.LockDifficulty <= 0 && string.IsNullOrEmpty(secret.KeyId))
        {
            return true;
        }

        if (context is null)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(secret.KeyId) && context.HasItem(secret.KeyId))
        {
            return true;
        }

        if (secret.LockDifficulty <= 0)
        {
            return true;
        }

        if (context.LockpickSkill >= secret.LockDifficulty)
        {
            return true;
        }

        if (!string.IsNullOrEmpty(secret.RequiredProfessionId)
            && string.Equals(context.ProfessionId, secret.RequiredProfessionId, StringComparison.Ordinal))
        {
            return true;
        }

        return !string.IsNullOrEmpty(secret.RequiredItemId) && context.HasItem(secret.RequiredItemId);
    }

    private static bool IsDetectedBy(StationSecret secret, SecretDetectionContext context, StationSecretDetection method)
    {
        int requiredSkill = Math.Max(1, secret.RequiredSkill);
        switch (method)
        {
            case StationSecretDetection.Perception:
                return context.PerceptionSkill >= requiredSkill;
            case StationSecretDetection.Profession:
                return !string.IsNullOrEmpty(secret.RequiredProfessionId)
                    && string.Equals(context.ProfessionId, secret.RequiredProfessionId, StringComparison.Ordinal);
            case StationSecretDetection.Item:
                return !string.IsNullOrEmpty(secret.RequiredItemId) && context.HasItem(secret.RequiredItemId);
            case StationSecretDetection.Rumor:
                return context.KnowsRumor(secret.Id);
            case StationSecretDetection.RandomFind:
                return secret.RandomFindChanceBasisPoints > 0
                    && context.LuckBasisPoints >= 0
                    && context.LuckBasisPoints < secret.RandomFindChanceBasisPoints;
            case StationSecretDetection.HiddenPassage:
                return context.SearchingHiddenPassages && context.PerceptionSkill >= requiredSkill;
            case StationSecretDetection.Puzzle:
                return context.LockpickSkill >= Math.Max(1, secret.LockDifficulty);
            default:
                return false;
        }
    }

    private static string ReasonFor(StationSecretDetection method) => method switch
    {
        StationSecretDetection.Perception => "Внимательность заметила неладное.",
        StationSecretDetection.Profession => "Профессиональный взгляд раскрыл секрет.",
        StationSecretDetection.Item => "Нужный предмет пригодился.",
        StationSecretDetection.Rumor => "Слух оказался правдой.",
        StationSecretDetection.RandomFind => "Случайная находка.",
        StationSecretDetection.HiddenPassage => "Скрытый проход найден.",
        StationSecretDetection.Puzzle => "Головоломка решена.",
        _ => string.Empty,
    };
}
