using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>Тип ячейки эхо-карты подземного слоя.</summary>
public enum EchoTile : byte
{
    /// <summary>Плотная порода.</summary>
    Rock = 0,

    /// <summary>Полость/пещера — цель эхо-зонда.</summary>
    Cavity = 1,

    /// <summary>Металл/руда — полезная находка.</summary>
    Metal = 2,

    /// <summary>Пустота/неустойчивый свод — источник лишнего шума.</summary>
    Void = 3,
}

/// <summary>
/// Детерминированная карта подземного слоя для эхо-локации: только сид и минимальное число полостей.
/// Генерация не использует ГПСЧ с состоянием, поэтому карта восстанавливается на любом хосте.
/// </summary>
public sealed class EchoLocationMap
{
    /// <summary>Ширина сетки в клетках.</summary>
    public const int Width = 16;

    /// <summary>Высота сетки в клетках.</summary>
    public const int Height = 12;

    /// <summary>Вероятностный порог полости.</summary>
    public const double CavityChance = 0.07;

    /// <summary>Вероятностный порог металла (после полости).</summary>
    public const double MetalChance = 0.14;

    /// <summary>Вероятностный порог пустоты (после металла).</summary>
    public const double VoidChance = 0.22;

    private const string NoiseTag = "unique-echo-tile";

    private readonly EchoTile[] _cells;

    private EchoLocationMap(ulong seed, EchoTile[] cells)
    {
        Seed = seed;
        _cells = cells;
        var cavities = new List<int>();
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == EchoTile.Cavity)
            {
                cavities.Add(i);
            }
        }

        CavityIndices = cavities.AsReadOnly();
    }

    /// <summary>Сид, из которого построена карта.</summary>
    public ulong Seed { get; }

    /// <summary>Индексы всех полостей (y·Width + x) в стабильном порядке.</summary>
    public IReadOnlyList<int> CavityIndices { get; }

    /// <summary>Число полостей на карте.</summary>
    public int CavityCount => CavityIndices.Count;

    /// <summary>Возвращает тип ячейки; координаты зажимаются в границы сетки.</summary>
    /// <param name="x">Столбец.</param>
    /// <param name="y">Строка.</param>
    public EchoTile TileAt(int x, int y) => _cells[Index(x, y)];

    /// <summary>Возвращает стабильный индекс ячейки для координат (с клампом).</summary>
    /// <param name="x">Столбец.</param>
    /// <param name="y">Строка.</param>
    public static int Index(int x, int y)
    {
        int cx = Math.Clamp(x, 0, Width - 1);
        int cy = Math.Clamp(y, 0, Height - 1);
        return (cy * Width) + cx;
    }

    /// <summary>Строит карту из сида и гарантирует минимум полостей (детерминированно).</summary>
    /// <param name="seed">Сид среза.</param>
    /// <param name="minCavities">Минимальное число полостей (зажимается в [0; Width·Height]).</param>
    public static EchoLocationMap Generate(ulong seed, int minCavities)
    {
        var cells = new EchoTile[Width * Height];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int index = (y * Width) + x;
                double unit = UniqueNoise.Unit(seed, NoiseTag, index);
                if (unit < CavityChance)
                {
                    cells[index] = EchoTile.Cavity;
                }
                else if (unit < MetalChance)
                {
                    cells[index] = EchoTile.Metal;
                }
                else if (unit < VoidChance)
                {
                    cells[index] = EchoTile.Void;
                }
                else
                {
                    cells[index] = EchoTile.Rock;
                }
            }
        }

        int required = Math.Clamp(minCavities, 0, cells.Length);
        int cavities = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == EchoTile.Cavity)
            {
                cavities++;
            }
        }

        while (cavities < required)
        {
            int bestIndex = -1;
            double bestUnit = -1.0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == EchoTile.Cavity)
                {
                    continue;
                }

                double unit = UniqueNoise.Unit(seed, NoiseTag, i);
                if (unit > bestUnit)
                {
                    bestUnit = unit;
                    bestIndex = i;
                }
            }

            if (bestIndex < 0)
            {
                break;
            }

            cells[bestIndex] = EchoTile.Cavity;
            cavities++;
        }

        return new EchoLocationMap(seed, cells);
    }
}
