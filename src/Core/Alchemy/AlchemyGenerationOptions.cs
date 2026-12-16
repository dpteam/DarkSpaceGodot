using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Параметры генерации процедурного ресурса.
/// </summary>
/// <remarks>
/// По умолчанию (<see cref="Default"/>) происхождение — планета, число стихий выбирается
/// детерминированно (2 или 3), редкость и школа выводятся из профиля происхождения.
/// Явные <see cref="ForcedRarity"/> и <see cref="ForcedSchool"/> нужны для тестов, отладки
/// и будущих квестовых наград; они не меняют формулу, только фиксируют выбор.
/// </remarks>
public sealed record AlchemyGenerationOptions
{
    /// <summary>Параметры по умолчанию.</summary>
    public static AlchemyGenerationOptions Default { get; } = new();

    /// <summary>Происхождение ресурса.</summary>
    public AlchemyOrigin Origin { get; init; } = AlchemyOrigin.Planet;

    /// <summary>Биом планеты (обязателен для происхождений «планета» и «биом»).</summary>
    public PlanetType? Biome { get; init; }

    /// <summary>Число стихий: 0 — автоматически, иначе 2 или 3.</summary>
    public int ElementCount { get; init; }

    /// <summary>Принудительная редкость (для тестов и квестов).</summary>
    public AlchemyRarity? ForcedRarity { get; init; }

    /// <summary>Принудительная школа (для тестов и квестов).</summary>
    public AlchemySchool? ForcedSchool { get; init; }

    /// <summary>
    /// Проверяет корректность параметров.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Параметр вне допустимого диапазона.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(Origin))
        {
            throw new ArgumentOutOfRangeException(nameof(Origin), Origin, "Неизвестное происхождение ресурса.");
        }

        if (ElementCount is not 0 and not 2 and not 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ElementCount),
                ElementCount,
                "Число стихий должно быть 0 (авто), 2 или 3.");
        }

        if (Biome is { } biome && !Enum.IsDefined(biome))
        {
            throw new ArgumentOutOfRangeException(nameof(Biome), biome, "Неизвестный тип планеты.");
        }

        if (ForcedRarity is { } rarity && !Enum.IsDefined(rarity))
        {
            throw new ArgumentOutOfRangeException(nameof(ForcedRarity), rarity, "Неизвестная редкость.");
        }

        if (ForcedSchool is { } school && !Enum.IsDefined(school))
        {
            throw new ArgumentOutOfRangeException(nameof(ForcedSchool), school, "Неизвестная школа.");
        }
    }
}