using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Сгенерированная соседняя звезда в окрестностях выбранной системы.</summary>
/// <param name="Index">Индекс внутри окрестностей (0 … <see cref="UniverseMapConfig.LocalStarCount"/>−1).</param>
/// <param name="Name">Процедурное имя звезды/системы.</param>
/// <param name="Star">Спектральный класс.</param>
/// <param name="PositionLy">Абсолютные координаты, св. лет.</param>
/// <param name="DistanceLy">Расстояние от звезды-хозяина, св. лет.</param>
/// <param name="Seed">Сид звезды.</param>
public sealed record LocalStar(
    int Index,
    string Name,
    SpectralClass Star,
    Vector3D PositionLy,
    double DistanceLy,
    ulong Seed);

/// <summary>
/// Детерминированный генератор соседних звёзд (уровень LocalStars).
/// </summary>
/// <remarks>
/// <para>
/// Соседние звёзды — производные данные карты: они не входят в <c>GalaxyData</c> и не меняют
/// существующие генераторы. Каждая звезда выводится из сида окрестностей и своего индекса
/// отдельным <see cref="DeterministicRandom"/>, поэтому результат не зависит от количества
/// запрошенных соседей и порядка обращения к ним.
/// </para>
/// <para>
/// Сид окрестностей звезды-хозяина: <see cref="BubbleSeed"/> от сида хоста. Позиции звёзд
/// распределены равномерно по объёму шара радиуса <see cref="UniverseMapConfig.LocalStarsRadiusLy"/>
/// на расстоянии не ближе <see cref="UniverseMapConfig.LocalStarMinDistanceLy"/> от хоста.
/// Все публичные методы детерминированы и культура-инвариантны; исключений, кроме
/// <see cref="ArgumentOutOfRangeException"/> на отрицательном индексе, не бросают.
/// </para>
/// </remarks>
public static class LocalStarGenerator
{
    private const string BubbleTag = "universe-local-stars";
    private const string StarTag = "local-star";
    private const double MinVerticalFraction = -1.0;
    private const int DistanceRoundingDigits = 4;

    /// <summary>Выводит сид окрестностей из сида звезды-хозяина.</summary>
    /// <param name="hostSeed">Сид звезды-хозяина (каталожной или сгенерированной).</param>
    /// <returns>Детерминированный сид узла LocalStars.</returns>
    public static ulong BubbleSeed(ulong hostSeed) => SeedHelper.Combine(hostSeed, BubbleTag);

    /// <summary>Выводит сид соседней звезды из сида окрестностей и её индекса.</summary>
    /// <param name="bubbleSeed">Сид окрестностей.</param>
    /// <param name="index">Индекс соседней звезды.</param>
    /// <returns>Детерминированный сид звезды.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static ulong StarSeed(ulong bubbleSeed, int index)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс соседней звезды не может быть отрицательным.");
        }

        return SeedHelper.Combine(bubbleSeed, StarTag, (ulong)(uint)index);
    }

    /// <summary>Генерирует одну соседнюю звезду.</summary>
    /// <param name="bubbleSeed">Сид окрестностей (<see cref="BubbleSeed"/>).</param>
    /// <param name="index">Индекс звезды в окрестностях.</param>
    /// <param name="hostPositionLy">Абсолютные координаты звезды-хозяина, св. лет.</param>
    /// <returns>Детерминированное описание соседней звезды.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static LocalStar Generate(ulong bubbleSeed, int index, Vector3D hostPositionLy)
    {
        ulong seed = StarSeed(bubbleSeed, index);
        var random = new DeterministicRandom(seed);
        string name = NameGenerator.StarSystemName(random);
        SpectralClass star = PickSpectralClass(random);

        double volumeFraction = random.NextDouble();
        double distance = UniverseMapConfig.LocalStarMinDistanceLy
            + ((UniverseMapConfig.LocalStarsRadiusLy - UniverseMapConfig.LocalStarMinDistanceLy) * Math.Cbrt(volumeFraction));
        double cosTheta = random.NextDouble(MinVerticalFraction, 1.0);
        double theta = Math.Acos(cosTheta);
        double phi = random.NextDouble(0.0, Math.Tau);
        double sinTheta = Math.Sin(theta);
        var offset = new Vector3D(
            sinTheta * Math.Cos(phi) * distance,
            cosTheta * distance,
            sinTheta * Math.Sin(phi) * distance);

        var position = new Vector3D(
            Math.Round(hostPositionLy.X + offset.X, DistanceRoundingDigits),
            Math.Round(hostPositionLy.Y + offset.Y, DistanceRoundingDigits),
            Math.Round(hostPositionLy.Z + offset.Z, DistanceRoundingDigits));

        return new LocalStar(index, name, star, position, Math.Round(distance, DistanceRoundingDigits), seed);
    }

    /// <summary>Генерирует все соседние звёзды окрестностей по порядку индексов.</summary>
    /// <param name="bubbleSeed">Сид окрестностей.</param>
    /// <param name="hostPositionLy">Абсолютные координаты звезды-хозяина, св. лет.</param>
    /// <param name="count">Количество звёзд; по умолчанию <see cref="UniverseMapConfig.LocalStarCount"/>.</param>
    /// <returns>Список звёзд в порядке возрастания индекса.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если количество отрицательно.</exception>
    public static IReadOnlyList<LocalStar> GenerateAll(
        ulong bubbleSeed,
        Vector3D hostPositionLy,
        int count = UniverseMapConfig.LocalStarCount)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Количество соседних звёзд не может быть отрицательным.");
        }

        var result = new List<LocalStar>(count);
        for (int i = 0; i < count; i++)
        {
            result.Add(Generate(bubbleSeed, i, hostPositionLy));
        }

        return result;
    }

    private static SpectralClass PickSpectralClass(DeterministicRandom random)
    {
        // Упрощённое распределение для окрестных звёзд: больше всего красных карликов,
        // компактные объекты и кратные звёзды — редкость.
        int roll = random.NextInt(1000);
        return roll switch
        {
            < 550 => SpectralClass.M,
            < 700 => SpectralClass.K,
            < 800 => SpectralClass.G,
            < 870 => SpectralClass.F,
            < 920 => SpectralClass.A,
            < 950 => SpectralClass.B,
            < 960 => SpectralClass.O,
            < 980 => SpectralClass.NeutronStar,
            < 990 => SpectralClass.BlackHole,
            _ => SpectralClass.Binary,
        };
    }
}
