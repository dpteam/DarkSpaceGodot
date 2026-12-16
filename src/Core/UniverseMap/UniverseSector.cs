using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Ячейка пространственной сетки для кластеризации узлов карты.</summary>
/// <param name="X">Индекс ячейки по X.</param>
/// <param name="Y">Индекс ячейки по Y.</param>
/// <param name="Z">Индекс ячейки по Z.</param>
public readonly record struct UniverseSector(int X, int Y, int Z)
{
    /// <summary>Стабильный ASCII-идентификатор сектора (пригоден для JSON и сетевых сообщений).</summary>
    public string Id => "sec"
        + X.ToString(CultureInfo.InvariantCulture) + "_"
        + Y.ToString(CultureInfo.InvariantCulture) + "_"
        + Z.ToString(CultureInfo.InvariantCulture);

    /// <summary>Вычисляет сектор точки при заданном размере ячейки.</summary>
    /// <param name="positionLy">Точка в абсолютных координатах карты, св. лет.</param>
    /// <param name="cellSizeLy">Размер ячейки, св. лет (должен быть положительным).</param>
    /// <returns>Сектор, содержащий точку.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если размер ячейки не положителен или не конечен.</exception>
    public static UniverseSector FromPosition(Vector3D positionLy, double cellSizeLy)
    {
        if (!(cellSizeLy > 0.0) || double.IsInfinity(cellSizeLy))
        {
            throw new ArgumentOutOfRangeException(nameof(cellSizeLy), cellSizeLy, "Размер ячейки должен быть положительным.");
        }

        return new UniverseSector(
            (int)Math.Floor(positionLy.X / cellSizeLy),
            (int)Math.Floor(positionLy.Y / cellSizeLy),
            (int)Math.Floor(positionLy.Z / cellSizeLy));
    }
}

/// <summary>
/// Кластер узлов карты в одной ячейке сетки: используется будущей картой для LOD/стриминга.
/// </summary>
/// <param name="Sector">Ячейка сетки.</param>
/// <param name="Count">Количество узлов в ячейке.</param>
/// <param name="CenterLy">Центр масс узлов ячейки, св. лет.</param>
/// <param name="RadiusLy">Радиус кластера (максимальное расстояние от центра), св. лет.</param>
/// <param name="NodeIds">Идентификаторы узлов в порядке возрастания (ordinal).</param>
public sealed record UniverseSectorCluster(
    UniverseSector Sector,
    int Count,
    Vector3D CenterLy,
    double RadiusLy,
    IReadOnlyList<string> NodeIds);
