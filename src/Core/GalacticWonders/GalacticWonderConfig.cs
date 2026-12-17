using System;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Настройки генерации редких галактических объектов и категорий планет.</summary>
public sealed record GalacticWonderConfig
{
    /// <summary>Шанс появления двойной звезды у системы, базисные пункты.</summary>
    public int BinaryStarChanceBasisPoints { get; init; } = 3500;

    /// <summary>Шанс появления редкого объекта в слоте системы, базисные пункты.</summary>
    public int SystemWonderChanceBasisPoints { get; init; } = 3200;

    /// <summary>Максимальное число редких объектов в системе.</summary>
    public int MaxWondersPerSystem { get; init; } = 4;

    /// <summary>Максимальное число комет в системе.</summary>
    public int MaxCometsPerSystem { get; init; } = 3;

    /// <summary>Максимальное число астероидных поясов в системе.</summary>
    public int MaxBeltsPerSystem { get; init; } = 1;

    /// <summary>Конфигурация по умолчанию.</summary>
    public static GalacticWonderConfig Default { get; } = new();

    /// <summary>Проверяет диапазоны; при ошибке бросает исключение.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если значение вне допустимого диапазона.</exception>
    public GalacticWonderConfig Validate()
    {
        if (BinaryStarChanceBasisPoints is < 0 or > 10_000)
        {
            throw new ArgumentOutOfRangeException(nameof(BinaryStarChanceBasisPoints), BinaryStarChanceBasisPoints, "Шанс должен быть в диапазоне 0..10000.");
        }

        if (SystemWonderChanceBasisPoints is < 0 or > 10_000)
        {
            throw new ArgumentOutOfRangeException(nameof(SystemWonderChanceBasisPoints), SystemWonderChanceBasisPoints, "Шанс должен быть в диапазоне 0..10000.");
        }

        if (MaxWondersPerSystem is < 0 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxWondersPerSystem), MaxWondersPerSystem, "Лимит должен быть в диапазоне 0..32.");
        }

        if (MaxCometsPerSystem is < 0 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxCometsPerSystem), MaxCometsPerSystem, "Лимит должен быть в диапазоне 0..32.");
        }

        if (MaxBeltsPerSystem is < 0 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxBeltsPerSystem), MaxBeltsPerSystem, "Лимит должен быть в диапазоне 0..32.");
        }

        return this;
    }

    /// <summary>Возвращает конфигурацию с прижатыми к диапазонам значениями.</summary>
    public GalacticWonderConfig Clamped()
        => this with
        {
            BinaryStarChanceBasisPoints = Math.Clamp(BinaryStarChanceBasisPoints, 0, 10_000),
            SystemWonderChanceBasisPoints = Math.Clamp(SystemWonderChanceBasisPoints, 0, 10_000),
            MaxWondersPerSystem = Math.Clamp(MaxWondersPerSystem, 0, 32),
            MaxCometsPerSystem = Math.Clamp(MaxCometsPerSystem, 0, 32),
            MaxBeltsPerSystem = Math.Clamp(MaxBeltsPerSystem, 0, 32),
        };
}