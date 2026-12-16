using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Разобранный канонический идентификатор узла карты мироздания.
/// </summary>
/// <remarks>
/// Адрес хранит только индексы и путь вложенных окрестностей; диапазоны индексов
/// проверяет <see cref="UniverseMap"/> при материализации узла.
/// </remarks>
public sealed class UniverseNodeAddress
{
    private static readonly int[] EmptyNeighbors = Array.Empty<int>();

    /// <summary>Адрес корневого узла (вселенная).</summary>
    public static UniverseNodeAddress Root { get; } = new(true, -1, -1, -1, -1, EmptyNeighbors, false);

    private UniverseNodeAddress(
        bool isRoot,
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int systemIndex,
        int[] neighborPath,
        bool endsWithLocalStars)
    {
        IsRoot = isRoot;
        ClusterIndex = clusterIndex;
        GroupIndex = groupIndex;
        GalaxyIndex = galaxyIndex;
        SystemIndex = systemIndex;
        NeighborPath = neighborPath;
        EndsWithLocalStars = endsWithLocalStars;
    }

    /// <summary>Является ли адрес корнем (вселенной).</summary>
    public bool IsRoot { get; }

    /// <summary>Индекс скопления или −1.</summary>
    public int ClusterIndex { get; }

    /// <summary>Индекс местной группы или −1.</summary>
    public int GroupIndex { get; }

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; }

    /// <summary>Индекс системы внутри галактики или −1.</summary>
    public int SystemIndex { get; }

    /// <summary>Путь сгенерированных соседних звёзд от каталожной системы (индексы 0…N−1).</summary>
    public IReadOnlyList<int> NeighborPath { get; }

    /// <summary>Заканчивается ли путь узлом окрестностей (<c>ls</c>), а не звездой.</summary>
    public bool EndsWithLocalStars { get; }

    /// <summary>Глубина вложенности окрестностей (число соседних звёзд в пути).</summary>
    public int NeighborDepth => NeighborPath.Count;

    /// <summary>Индекс последней соседней звезды или −1.</summary>
    public int LastNeighborIndex => NeighborPath.Count == 0 ? -1 : NeighborPath[NeighborPath.Count - 1];

    internal static UniverseNodeAddress Create(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int systemIndex,
        int[] neighborPath,
        bool endsWithLocalStars)
        => new(false, clusterIndex, groupIndex, galaxyIndex, systemIndex, neighborPath, endsWithLocalStars);
}

/// <summary>
/// Канонические идентификаторы и разбор адресов узлов карты мироздания.
/// </summary>
/// <remarks>
/// <para>Грамматика идентификатора (ASCII, без пробелов):</para>
/// <list type="bullet">
/// <item><description><c>u</c> — вселенная;</description></item>
/// <item><description><c>u/c{cluster}</c> — скопление;</description></item>
/// <item><description><c>u/c{cluster}/g{group}</c> — местная группа;</description></item>
/// <item><description><c>u/c{cluster}/g{group}/x{galaxy}</c> — галактика;</description></item>
/// <item><description><c>…/s{system}</c> — звёздная система;</description></item>
/// <item><description><c>…/ls</c> — окрестности звезды (LocalStars);</description></item>
/// <item><description><c>…/ls/n{neighbor}</c> — сгенерированная соседняя звезда (можно вкладывать до
/// <see cref="UniverseMapConfig.MaxNeighborhoodDepth"/> уровней).</description></item>
/// </list>
/// <para>Все методы детерминированы, не зависят от культуры и не используют хеш-коды строк.</para>
/// </remarks>
public static class UniverseNodeId
{
    /// <summary>Идентификатор корневого узла (вселенная).</summary>
    public const string RootId = "u";

    private const int MaxTokenCount = 16;
    private const int MaxIndexDigits = 6;

    /// <summary>Идентификатор скопления.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static string Cluster(int clusterIndex)
    {
        RequireNonNegative(clusterIndex, nameof(clusterIndex));
        return RootId + "/c" + Index(clusterIndex);
    }

    /// <summary>Идентификатор местной группы.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static string Group(int clusterIndex, int groupIndex)
    {
        RequireNonNegative(clusterIndex, nameof(clusterIndex));
        RequireNonNegative(groupIndex, nameof(groupIndex));
        return Cluster(clusterIndex) + "/g" + Index(groupIndex);
    }

    /// <summary>Идентификатор галактики.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static string Galaxy(int clusterIndex, int groupIndex, int galaxyIndex)
    {
        RequireNonNegative(galaxyIndex, nameof(galaxyIndex));
        return Group(clusterIndex, groupIndex) + "/x" + Index(galaxyIndex);
    }

    /// <summary>Идентификатор звёздной системы внутри галактики.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static string System(int clusterIndex, int groupIndex, int galaxyIndex, int systemIndex)
    {
        RequireNonNegative(systemIndex, nameof(systemIndex));
        return Galaxy(clusterIndex, groupIndex, galaxyIndex) + "/s" + Index(systemIndex);
    }

    /// <summary>Идентификатор узла окрестностей звезды (LocalStars) как дочернего для данного узла.</summary>
    /// <param name="hostNodeId">Идентификатор звезды-хозяина (каталожной или сгенерированной).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hostNodeId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если идентификатор пуст.</exception>
    public static string LocalStars(string hostNodeId)
    {
        ArgumentNullException.ThrowIfNull(hostNodeId);
        if (hostNodeId.Length == 0)
        {
            throw new ArgumentException("Идентификатор узла не должен быть пустым.", nameof(hostNodeId));
        }

        return hostNodeId + "/ls";
    }

    /// <summary>Идентификатор сгенерированной соседней звезды внутри узла окрестностей.</summary>
    /// <param name="localStarsId">Идентификатор узла окрестностей.</param>
    /// <param name="neighborIndex">Индекс соседней звезды (0 … <see cref="UniverseMapConfig.LocalStarCount"/>−1).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="localStarsId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если идентификатор пуст.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен.</exception>
    public static string Neighbor(string localStarsId, int neighborIndex)
    {
        ArgumentNullException.ThrowIfNull(localStarsId);
        if (localStarsId.Length == 0)
        {
            throw new ArgumentException("Идентификатор узла не должен быть пустым.", nameof(localStarsId));
        }

        RequireNonNegative(neighborIndex, nameof(neighborIndex));
        return localStarsId + "/n" + Index(neighborIndex);
    }

    /// <summary>
    /// Разбирает канонический идентификатор узла в адрес.
    /// </summary>
    /// <param name="id">Идентификатор узла.</param>
    /// <param name="address">Разобранный адрес или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если идентификатор синтаксически корректен.</returns>
    /// <remarks>Метод проверяет только синтаксис и глубину; диапазоны индексов проверяет карта.</remarks>
    public static bool TryParse(string id, out UniverseNodeAddress? address)
    {
        address = null;
        if (string.IsNullOrEmpty(id) || id.Length > 128)
        {
            return false;
        }

        string[] tokens = id.Split('/');
        if (tokens.Length == 0 || tokens.Length > MaxTokenCount || !string.Equals(tokens[0], RootId, StringComparison.Ordinal))
        {
            return false;
        }

        if (tokens.Length == 1)
        {
            address = UniverseNodeAddress.Root;
            return true;
        }

        int position = 1;
        int cluster = -1;
        int group = -1;
        int galaxy = -1;
        int system = -1;

        if (position < tokens.Length && TryParseIndexedToken(tokens[position], 'c', out int c))
        {
            cluster = c;
            position++;
        }

        if (position < tokens.Length && TryParseIndexedToken(tokens[position], 'g', out int g))
        {
            if (cluster < 0)
            {
                return false;
            }

            group = g;
            position++;
        }

        if (position < tokens.Length && TryParseIndexedToken(tokens[position], 'x', out int x))
        {
            if (group < 0)
            {
                return false;
            }

            galaxy = x;
            position++;
        }

        if (position < tokens.Length && TryParseIndexedToken(tokens[position], 's', out int s))
        {
            if (galaxy < 0)
            {
                return false;
            }

            system = s;
            position++;
        }

        var neighbors = new List<int>();
        bool expectBubble = true;
        bool endsWithLocalStars = false;
        while (position < tokens.Length)
        {
            string token = tokens[position];
            if (string.Equals(token, "ls", StringComparison.Ordinal))
            {
                if (!expectBubble || system < 0)
                {
                    return false;
                }

                expectBubble = false;
                endsWithLocalStars = true;
                position++;
                continue;
            }

            if (token.Length > 1 && token[0] == 'n' && TryParseIndex(token.Substring(1), out int neighbor))
            {
                if (expectBubble || system < 0)
                {
                    return false;
                }

                if (neighbors.Count >= UniverseMapConfig.MaxNeighborhoodDepth)
                {
                    return false;
                }

                neighbors.Add(neighbor);
                expectBubble = true;
                endsWithLocalStars = false;
                position++;
                continue;
            }

            return false;
        }

        address = UniverseNodeAddress.Create(cluster, group, galaxy, system, neighbors.ToArray(), endsWithLocalStars);
        return true;
    }

    private static bool TryParseIndexedToken(string token, char prefix, out int value)
    {
        value = -1;
        if (token.Length < 2 || token[0] != prefix)
        {
            return false;
        }

        return TryParseIndex(token.Substring(1), out value);
    }

    private static bool TryParseIndex(string digits, out int value)
    {
        value = -1;
        if (digits.Length == 0 || digits.Length > MaxIndexDigits)
        {
            return false;
        }

        if (digits.Length > 1 && digits[0] == '0')
        {
            return false;
        }

        for (int i = 0; i < digits.Length; i++)
        {
            char ch = digits[i];
            if (ch < '0' || ch > '9')
            {
                return false;
            }
        }

        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) || parsed < 0)
        {
            return false;
        }

        value = parsed;
        return true;
    }

    private static string Index(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void RequireNonNegative(int value, string parameterName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Индекс не может быть отрицательным.");
        }
    }
}
