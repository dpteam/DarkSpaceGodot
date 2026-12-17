using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Справочник по видам построек: русские заголовки, стабильные ключи и полный список видов.
/// </summary>
/// <remarks>
/// Ключи используются в превью-идентификаторах и не зависят от культуры. Порядок
/// <see cref="All"/> фиксирован и совпадает с порядком объявления <see cref="StructureKind"/>.
/// </remarks>
public static class StructureKindInfo
{
    private static readonly StructureKind[] AllKinds =
    {
        StructureKind.Building,
        StructureKind.Megastructure,
        StructureKind.Farm,
        StructureKind.Mine,
        StructureKind.Habitat,
        StructureKind.Factory,
        StructureKind.Temple,
        StructureKind.Station,
        StructureKind.Bridge,
        StructureKind.Ruin,
        StructureKind.Tower,
        StructureKind.Ship,
        StructureKind.Landmark,
    };

    private static readonly string[] Titles =
    {
        "Здание",
        "Мегаструктура",
        "Ферма",
        "Шахта",
        "Жильё",
        "Завод",
        "Храм",
        "Станция",
        "Мост",
        "Руины",
        "Башня",
        "Корабль",
        "Ориентир",
    };

    private static readonly string[] Keys =
    {
        "building",
        "megastructure",
        "farm",
        "mine",
        "habitat",
        "factory",
        "temple",
        "station",
        "bridge",
        "ruin",
        "tower",
        "ship",
        "landmark",
    };

    /// <summary>Все поддерживаемые виды в фиксированном порядке.</summary>
    public static IReadOnlyList<StructureKind> All => AllKinds;

    /// <summary>Возвращает русский заголовок вида для интерфейса и подписей в мире.</summary>
    /// <param name="kind">Вид постройки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если значение вида неизвестно.</exception>
    public static string Title(StructureKind kind)
    {
        int index = IndexOf(kind);
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид постройки.");
        }

        return Titles[index];
    }

    /// <summary>Возвращает стабильный строчный ключ вида (для превью и отладочных идентификаторов).</summary>
    /// <param name="kind">Вид постройки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если значение вида неизвестно.</exception>
    public static string Key(StructureKind kind)
    {
        int index = IndexOf(kind);
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид постройки.");
        }

        return Keys[index];
    }

    /// <summary>Проверяет, что значение вида объявлено в <see cref="StructureKind"/>.</summary>
    /// <param name="kind">Проверяемое значение.</param>
    public static bool IsDefined(StructureKind kind) => IndexOf(kind) >= 0;

    private static int IndexOf(StructureKind kind)
    {
        int value = (int)kind;
        return value >= 0 && value < AllKinds.Length && AllKinds[value] == kind ? value : -1;
    }
}
