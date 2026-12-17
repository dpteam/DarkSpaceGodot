using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Ranks;

/// <summary>Описание ранга отличия (1…10), его порога баллов и косметической награды.</summary>
public sealed class RankTierInfo
{
    /// <summary>Создаёт описание ранга.</summary>
    /// <param name="rank">Номер ранга 1…10.</param>
    /// <param name="name">Название ранга.</param>
    /// <param name="minPoints">Минимальные баллы отличия включительно.</param>
    /// <param name="maxPoints">Максимальные баллы отличия включительно.</param>
    public RankTierInfo(int rank, string name, int minPoints, int maxPoints)
    {
        Rank = rank;
        Name = name;
        MinPoints = minPoints;
        MaxPoints = maxPoints;
    }

    /// <summary>Номер ранга (1…10).</summary>
    public int Rank { get; }

    /// <summary>Название ранга для профиля, паузы и доски почёта.</summary>
    public string Name { get; }

    /// <summary>Косметический титул ранга (совпадает с названием).</summary>
    public string Title => Name;

    /// <summary>Стабильный идентификатор косметической награды ранга.</summary>
    public string RewardId => string.Create(CultureInfo.InvariantCulture, $"rank_tier_{Rank}_title");

    /// <summary>Минимальные баллы включительно.</summary>
    public int MinPoints { get; }

    /// <summary>Максимальные баллы включительно.</summary>
    public int MaxPoints { get; }

    /// <summary>Текст косметической награды для UI.</summary>
    public string RewardText
        => string.Create(CultureInfo.InvariantCulture, $"Косметический титул «{Name}» в профиле и на доске почёта.");

    /// <summary>Проверяет, попадают ли баллы в этот ранг.</summary>
    /// <param name="points">Баллы отличия.</param>
    public bool Contains(int points) => points >= MinPoints && points <= MaxPoints;
}

/// <summary>Таблица рангов отличия 1…10; десятый ранг — «Высшее существо».</summary>
/// <remarks>
/// Пороги совпадают с базовой системой знаков, чтобы оба модуля рангов давали одинаковые
/// названия и границы. Все награды рангов только косметические (титулы), без игровой силы,
/// платных валют и механик упущенной выгоды.
/// </remarks>
public static class RankTiers
{
    /// <summary>Минимальный ранг.</summary>
    public const int MinRank = RankLimits.MinRank;

    /// <summary>Максимальный ранг.</summary>
    public const int MaxRank = RankLimits.MaxRank;

    /// <summary>Название высшего (десятого) ранга.</summary>
    public const string HighestRankName = "Высшее существо";

    private static readonly RankTierInfo[] RankTable =
    {
        new(1, "Новичок", 0, 59),
        new(2, "Искатель", 60, 159),
        new(3, "Ветеран", 160, 299),
        new(4, "Офицер", 300, 479),
        new(5, "Командор", 480, 699),
        new(6, "Адмирал", 700, 979),
        new(7, "Легенда флота", 980, 1319),
        new(8, "Хранитель сектора", 1320, 1719),
        new(9, "Просветлённый", 1720, 2199),
        new(10, HighestRankName, 2200, int.MaxValue),
    };

    /// <summary>Все ранги в порядке возрастания.</summary>
    public static IReadOnlyList<RankTierInfo> All { get; } = Array.AsReadOnly(RankTable);

    /// <summary>Число рангов (всегда 10).</summary>
    public static int Count => RankTable.Length;

    /// <summary>Возвращает ранг для указанного числа баллов (с клампом к 1…10).</summary>
    /// <param name="points">Баллы отличия; отрицательные считаются нулём.</param>
    public static RankTierInfo ForPoints(int points)
    {
        int safe = points < 0 ? 0 : points;
        for (int i = RankTable.Length - 1; i >= 0; i--)
        {
            if (safe >= RankTable[i].MinPoints)
            {
                return RankTable[i];
            }
        }

        return RankTable[0];
    }

    /// <summary>Возвращает ранг по номеру 1…10 (с клампом).</summary>
    /// <param name="rank">Номер ранга.</param>
    public static RankTierInfo ByRank(int rank)
    {
        int index = Math.Clamp(rank, MinRank, MaxRank) - 1;
        return RankTable[index];
    }

    /// <summary>Проверяет таблицу рангов на монотонность порогов, имена и границы.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        if (RankTable.Length != MaxRank)
        {
            error = "Число рангов должно быть равно 10.";
            return false;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < RankTable.Length; i++)
        {
            RankTierInfo tier = RankTable[i];
            if (tier.Rank != i + 1)
            {
                error = "Нарушена нумерация рангов.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(tier.Name) || !names.Add(tier.Name))
            {
                error = "Пустое или повторное название ранга: " + tier.Rank.ToString(CultureInfo.InvariantCulture) + ".";
                return false;
            }

            if (i == 0 && tier.MinPoints != 0)
            {
                error = "Первый ранг должен начинаться с нуля баллов.";
                return false;
            }

            if (i > 0)
            {
                RankTierInfo previous = RankTable[i - 1];
                if (tier.MinPoints <= previous.MinPoints || tier.MinPoints != previous.MaxPoints + 1)
                {
                    error = "Пороги рангов должны идти подряд и строго возрастать.";
                    return false;
                }
            }

            if (tier.MaxPoints < tier.MinPoints)
            {
                error = "Максимум ранга меньше минимума.";
                return false;
            }
        }

        if (!string.Equals(RankTable[^1].Name, HighestRankName, StringComparison.Ordinal))
        {
            error = "Десятый ранг должен называться «Высшее существо».";
            return false;
        }

        error = null;
        return true;
    }
}
