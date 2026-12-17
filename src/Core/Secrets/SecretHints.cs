using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Слухи, направление и дистанция до секретной системы — то, из чего игрок собирает маршрут.
/// </summary>
/// <remarks>
/// <para>
/// Подсказки детерминированы: текст выбирается по сиду <c>(worldSeed, id секрета, номер слуха)</c>,
/// а расстояние округляется до полосы и слегка размывается. Точный адрес в
/// <see cref="CosmicEventAddress.FormatFull"/> выдаётся только после того, как игрок получил
/// координаты; слухи его не раскрывают.
/// </para>
/// <para>
/// Направление считается грубо, по доминирующей оси в координатах уровней: этого достаточно для
/// лора, подсказок и карты, пока модуль не читает реальные позиции <c>UniverseMap</c>.
/// </para>
/// </remarks>
public static class SecretHints
{
    /// <summary>Максимальное число слухов, которое можно сгенерировать разом.</summary>
    public const int MaxRumors = SecretAccessState.MaxRumors;

    /// <summary>Возвращает дистанцию от наблюдателя до секретной системы в световых годах.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="observer">Адрес наблюдателя.</param>
    public static double DistanceLy(SecretSystemDefinition definition, ulong worldSeed, CosmicEventAddress observer)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Location(worldSeed).DistanceLyTo(observer);
    }

    /// <summary>Возвращает грубое направление к системе словами.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="observer">Адрес наблюдателя.</param>
    public static string DirectionLabel(
        SecretSystemDefinition definition,
        ulong worldSeed,
        CosmicEventAddress observer)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(observer);
        Vector3D delta = definition.Location(worldSeed).DirectionFrom(observer);
        return DirectionLabel(delta);
    }

    /// <summary>Возвращает грубое направление по вектору.</summary>
    /// <param name="delta">Вектор от наблюдателя к системе.</param>
    public static string DirectionLabel(Vector3D delta)
    {
        double ax = Math.Abs(delta.X);
        double ay = Math.Abs(delta.Y);
        double az = Math.Abs(delta.Z);
        if (ax >= ay && ax >= az)
        {
            return delta.X >= 0.0 ? "к внешнему краю" : "к ядру галактики";
        }

        if (ay >= az)
        {
            return delta.Y >= 0.0 ? "вдоль рукава на север" : "вдоль рукава на юг";
        }

        return delta.Z >= 0.0 ? "над плоскостью диска" : "под плоскостью диска";
    }

    /// <summary>Возвращает полосу дистанции словами.</summary>
    /// <param name="distanceLy">Дистанция в световых годах.</param>
    public static string DistanceBand(double distanceLy)
    {
        double value = double.IsFinite(distanceLy) ? Math.Max(0.0, distanceLy) : 0.0;
        if (value < 12.0)
        {
            return "совсем рядом";
        }

        if (value < 120.0)
        {
            return "в дне пути";
        }

        if (value < 1_200.0)
        {
            return "в нескольких прыжках";
        }

        if (value < 12_000.0)
        {
            return "далеко";
        }

        return "на другом краю";
    }

    /// <summary>Собирает один слух о системе.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="observer">Адрес наблюдателя.</param>
    /// <param name="index">Номер слуха 0..8.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если номер слуха вне диапазона.</exception>
    public static string Rumor(
        SecretSystemDefinition definition,
        ulong worldSeed,
        CosmicEventAddress observer,
        int index)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(observer);
        if (index is < 0 or >= MaxRumors)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Номер слуха должен быть 0..{MaxRumors - 1}.");
        }

        ulong hash = SecretSystemSeeds.For(
            SecretSystemSeeds.Root(worldSeed),
            SecretSystemSeeds.PackText(definition.Id),
            SecretSystemSeeds.PurposeHintFuzz,
            index);

        string direction = DirectionLabel(definition, worldSeed, observer);
        string band = DistanceBand(FuzzedDistance(DistanceLy(definition, worldSeed, observer), hash));
        string kind = SecretSystemText.KindLabel(definition.Kind);
        string hint = definition.ApproachHint;

        return (int)(hash % 5UL) switch
        {
            0 => "В доке шепчут: " + direction + ", " + band + ", прячется " + kind.ToLowerInvariant()
                + ". " + hint,
            1 => "Переводчик сбивается и повторяет: " + direction + ", " + band + ". " + hint,
            2 => "В журнале торговца вырвана страница, но осталось: " + band + ", " + direction + ". "
                + hint,
            3 => "Пьяный навигатор бьёт по карте: " + direction + "! " + band + "! " + hint,
            _ => "Старая запись: «" + kind.ToLowerInvariant() + "» — " + direction + ", " + band + ". " + hint,
        };
    }

    /// <summary>Собирает несколько слухов подряд в стабильном порядке.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="observer">Адрес наблюдателя.</param>
    /// <param name="count">Сколько слухов нужно, 0..9.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если количество вне диапазона.</exception>
    public static IReadOnlyList<string> Rumors(
        SecretSystemDefinition definition,
        ulong worldSeed,
        CosmicEventAddress observer,
        int count)
    {
        if (count is < 0 or > MaxRumors)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, $"Слухов должно быть 0..{MaxRumors}.");
        }

        var result = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            result.Add(Rumor(definition, worldSeed, observer, i));
        }

        return result;
    }

    /// <summary>Точный адрес системы выдаётся только при известных координатах.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="coordinatesKnown">Известны ли координаты игроку.</param>
    public static string? RevealedAddress(
        SecretSystemDefinition definition,
        ulong worldSeed,
        bool coordinatesKnown)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return coordinatesKnown ? definition.Location(worldSeed).ToAddress(definition.Title).FormatFull() : null;
    }

    /// <summary>Строка «адрес в иерархии» для журнала и тестов.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    public static string HierarchyLine(SecretSystemDefinition definition, ulong worldSeed)
    {
        ArgumentNullException.ThrowIfNull(definition);
        SecretSystemLocation location = definition.Location(worldSeed);
        return location.CanonicalId + " · " + location.SystemNodeId + " · "
            + location.SecretSlot.ToString(CultureInfo.InvariantCulture);
    }

    private static double FuzzedDistance(double distanceLy, ulong hash)
    {
        // Размытие ±8 %: слух не должен выдавать точную дистанцию до последнего светового года.
        int permille = (int)(hash % 160UL);
        double factor = 0.92 + (permille / 1000.0);
        return double.IsFinite(distanceLy) ? Math.Max(0.0, distanceLy) * factor : 0.0;
    }
}
