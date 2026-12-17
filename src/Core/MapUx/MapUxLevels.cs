using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>Ступень лестницы масштабов карты с горячей клавишей прямого перехода.</summary>
/// <param name="Level">Уровень LOD.</param>
/// <param name="Hotkey">Цифровая клавиша 1–6 (1 — вселенная, 6 — системы).</param>
/// <param name="Title">Русское название уровня.</param>
/// <param name="RadiusLy">Типовой видимый радиус, св. лет.</param>
public readonly record struct MapUxLevelInfo(UniverseMapLevel Level, int Hotkey, string Title, double RadiusLy);

/// <summary>Лестница уровней карты: горячие клавиши 1–6, соседние уровни и подпись прогресса.</summary>
public static class MapUxLevels
{
    private static readonly MapUxLevelInfo[] Entries =
    {
        new(UniverseMapLevel.Universe, 1, UniverseMapText.Level(UniverseMapLevel.Universe), UniverseMapLod.RadiusForLevel(UniverseMapLevel.Universe)),
        new(UniverseMapLevel.Clusters, 2, UniverseMapText.Level(UniverseMapLevel.Clusters), UniverseMapLod.RadiusForLevel(UniverseMapLevel.Clusters)),
        new(UniverseMapLevel.LocalGroup, 3, UniverseMapText.Level(UniverseMapLevel.LocalGroup), UniverseMapLod.RadiusForLevel(UniverseMapLevel.LocalGroup)),
        new(UniverseMapLevel.Galaxy, 4, UniverseMapText.Level(UniverseMapLevel.Galaxy), UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy)),
        new(UniverseMapLevel.LocalStars, 5, UniverseMapText.Level(UniverseMapLevel.LocalStars), UniverseMapLod.RadiusForLevel(UniverseMapLevel.LocalStars)),
        new(UniverseMapLevel.System, 6, UniverseMapText.Level(UniverseMapLevel.System), UniverseMapLod.RadiusForLevel(UniverseMapLevel.System)),
    };

    /// <summary>Лестница уровней от вселенной к системам (фиксированный порядок).</summary>
    public static IReadOnlyList<MapUxLevelInfo> Ladder { get; } = Array.AsReadOnly(Entries);

    /// <summary>Находит уровень по цифровой горячей клавише.</summary>
    /// <param name="hotkey">Клавиша 1–6.</param>
    /// <param name="info">Найденная ступень.</param>
    /// <returns><see langword="true"/>, если клавиша соответствует уровню.</returns>
    public static bool TryGetByHotkey(int hotkey, out MapUxLevelInfo info)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Hotkey == hotkey)
            {
                info = Entries[i];
                return true;
            }
        }

        info = default;
        return false;
    }

    /// <summary>Горячая клавиша для уровня.</summary>
    /// <param name="level">Уровень LOD.</param>
    /// <returns>Цифра 1–6.</returns>
    public static int HotkeyFor(UniverseMapLevel level)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Level == level)
            {
                return Entries[i].Hotkey;
            }
        }

        return 1;
    }

    /// <summary>Подпись прогресса шкалы масштаба: «4/6 · галактики».</summary>
    /// <param name="level">Уровень LOD.</param>
    /// <returns>Строка для шапки карты.</returns>
    public static string ProgressLabel(UniverseMapLevel level)
        => HotkeyFor(level).ToString(CultureInfo.InvariantCulture) + "/"
           + Entries.Length.ToString(CultureInfo.InvariantCulture) + " · " + UniverseMapText.Level(level);

    /// <summary>Соседний уровень лестницы.</summary>
    /// <param name="current">Текущий уровень.</param>
    /// <param name="direction">+1 — ближе (к системам), −1 — дальше (ко вселенной).</param>
    /// <returns>Соседний уровень или <see langword="null"/> на краю лестницы.</returns>
    public static UniverseMapLevel? Adjacent(UniverseMapLevel current, int direction)
    {
        if (direction == 0)
        {
            return null;
        }

        int index = IndexOf(current);
        int next = index + Math.Sign(direction);
        return next < 0 || next >= Entries.Length ? null : Entries[next].Level;
    }

    /// <summary>Строит строку хлебных крошек от корня вселенной до узла.</summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="node">Конечный узел.</param>
    /// <returns>Крошки в порядке от корня к узлу.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/> или <paramref name="node"/> равны <see langword="null"/>.</exception>
    public static IReadOnlyList<MapUxBreadcrumb> Breadcrumbs(UniverseMapModel map, UniverseNode node)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(node);
        IReadOnlyList<UniverseNode> ancestors = map.GetAncestors(node);
        var result = new List<MapUxBreadcrumb>(ancestors.Count + 1);
        for (int i = ancestors.Count - 1; i >= 0; i--)
        {
            UniverseNode ancestor = ancestors[i];
            result.Add(new MapUxBreadcrumb(ancestor.Id, ancestor.Name, ancestor.Level, ancestor.Kind, false));
        }

        result.Add(new MapUxBreadcrumb(node.Id, node.Name, node.Level, node.Kind, true));
        return result;
    }

    /// <summary>Компактная строка хлебных крошек через разделитель « / ».</summary>
    /// <param name="crumbs">Крошки от корня к узлу.</param>
    /// <returns>Текст для карточки и шапки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="crumbs"/> равен <see langword="null"/>.</exception>
    public static string FormatBreadcrumbs(IReadOnlyList<MapUxBreadcrumb> crumbs)
    {
        ArgumentNullException.ThrowIfNull(crumbs);
        if (crumbs.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (int i = 0; i < crumbs.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" / ");
            }

            builder.Append(crumbs[i].Name);
        }

        return builder.ToString();
    }

    private static int IndexOf(UniverseMapLevel level)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Level == level)
            {
                return i;
            }
        }

        return 0;
    }
}

/// <summary>Одна хлебная крошка пути по иерархии карты.</summary>
/// <param name="Id">Идентификатор узла.</param>
/// <param name="Name">Имя узла.</param>
/// <param name="Level">Уровень LOD.</param>
/// <param name="Kind">Тип узла.</param>
/// <param name="IsCurrent">Является ли крошка конечным (текущим) узлом.</param>
public readonly record struct MapUxBreadcrumb(string Id, string Name, UniverseMapLevel Level, UniverseNodeKind Kind, bool IsCurrent);
