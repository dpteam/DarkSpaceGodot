using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Информация о ранге отличия.</summary>
public readonly struct BadgeRankInfo
{
    /// <summary>Создаёт описание ранга.</summary>
    /// <param name="rank">Номер ранга от 1 до 10.</param>
    /// <param name="name">Название ранга.</param>
    /// <param name="minPoints">Минимальные баллы отличия включительно.</param>
    /// <param name="maxPoints">Максимальные баллы отличия включительно.</param>
    public BadgeRankInfo(int rank, string name, int minPoints, int maxPoints)
    {
        Rank = rank;
        Name = name;
        MinPoints = minPoints;
        MaxPoints = maxPoints;
    }

    /// <summary>Номер ранга (1…10).</summary>
    public int Rank { get; }

    /// <summary>Название ранга.</summary>
    public string Name { get; }

    /// <summary>Минимальные баллы включительно.</summary>
    public int MinPoints { get; }

    /// <summary>Максимальные баллы включительно.</summary>
    public int MaxPoints { get; }

    /// <summary>Проверяет, попадают ли баллы в ранг.</summary>
    /// <param name="points">Баллы отличия.</param>
    public bool Contains(int points) => points >= MinPoints && points <= MaxPoints;
}

/// <summary>Таблица рангов отличия 1…10; десятый ранг — «Высшее существо».</summary>
public static class BadgeRanks
{
    /// <summary>Минимальный ранг.</summary>
    public const int MinRank = 1;

    /// <summary>Максимальный ранг.</summary>
    public const int MaxRank = 10;

    /// <summary>Название высшего ранга.</summary>
    public const string HighestRankName = "Высшее существо";

    private static readonly BadgeRankInfo[] RankTable =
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
    public static IReadOnlyList<BadgeRankInfo> All { get; } = Array.AsReadOnly(RankTable);

    /// <summary>Возвращает ранг для указанного числа баллов (с клампом).</summary>
    /// <param name="points">Баллы отличия; отрицательные считаются нулём.</param>
    public static BadgeRankInfo ForPoints(int points)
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
    public static BadgeRankInfo ByRank(int rank)
    {
        int index = Math.Clamp(rank, MinRank, MaxRank) - 1;
        return RankTable[index];
    }
}