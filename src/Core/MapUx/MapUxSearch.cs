using System;
using System.Collections.Generic;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>Параметры поиска по карте мироздания.</summary>
/// <param name="MaxResults">Максимум результатов (1…32).</param>
/// <param name="Kind">Ограничение по типу узла или <see langword="null"/>.</param>
public sealed record MapUxSearchOptions(int MaxResults = 10, UniverseNodeKind? Kind = null);

/// <summary>Результат поиска с рангом совпадения.</summary>
/// <param name="Node">Найденный узел.</param>
/// <param name="Rank">Ранг: 0 — точное имя/id или выборка по типу, 1 — префикс имени, 2 — начало слова/id, 3 — вхождение.</param>
/// <param name="Reason">Короткая причина совпадения для интерфейса.</param>
public readonly record struct MapUxSearchResult(UniverseNode Node, int Rank, string Reason);

/// <summary>
/// Детерминированный поиск по имени, идентификатору и типу узла карты, а также сбор
/// кандидатов вокруг фокуса (видимые узлы, иерархия и соседи) с бюджетом.
/// </summary>
public static class MapUxSearch
{
    /// <summary>Максимальное число кандидатов по умолчанию.</summary>
    public const int DefaultCandidateLimit = 512;

    /// <summary>Глубина обхода детей от фокуса при сборе кандидатов.</summary>
    public const int CandidateDepth = 2;

    private static readonly string[] KindStar = { "звезда", "звезды", "звёзды", "звезд", "звёзд", "star", "stars", "система", "системы", "system", "systems" };
    private static readonly string[] KindGalaxy = { "галактика", "галактики", "galaxy", "galaxies" };
    private static readonly string[] KindCluster = { "скопление", "скопления", "cluster", "clusters" };
    private static readonly string[] KindGroup = { "группа", "группы", "group", "groups" };
    private static readonly string[] KindUniverse = { "вселенная", "universe" };
    private static readonly string[] KindLocalStars = { "окрестности", "localstars" };

    /// <summary>
    /// Разбирает префикс типа в запросе: «звезда:вега», «галактика », «cluster:m31».
    /// </summary>
    /// <param name="query">Строка поиска.</param>
    /// <param name="kind">Найденный тип узла или <see langword="null"/>.</param>
    /// <param name="remaining">Остаток строки после префикса (может быть пустым).</param>
    /// <returns><see langword="true"/>, если префикс типа распознан.</returns>
    public static bool TryParseKindToken(string? query, out UniverseNodeKind? kind, out string remaining)
    {
        kind = null;
        remaining = query?.Trim() ?? string.Empty;
        if (remaining.Length == 0)
        {
            return false;
        }

        int split = 0;
        while (split < remaining.Length && !char.IsWhiteSpace(remaining[split]) && remaining[split] != ':')
        {
            split++;
        }

        string token = remaining[..split];
        UniverseNodeKind? parsed = KindFromToken(token);
        if (parsed is null)
        {
            return false;
        }

        kind = parsed;
        remaining = split < remaining.Length ? remaining[(split + 1)..].Trim() : string.Empty;
        return true;
    }

    /// <summary>
    /// Собирает детерминированный список кандидатов для поиска: узел по точному id из запроса,
    /// фокус, видимые узлы, потомков фокуса до <see cref="CandidateDepth"/> уровней, соседей
    /// и системы текущей галактики (если фокус — звезда).
    /// </summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="focus">Фокусный узел или <see langword="null"/> (корень).</param>
    /// <param name="visible">Видимые узлы текущего масштаба.</param>
    /// <param name="query">Текущий запрос (для прямого перехода по id).</param>
    /// <param name="maxCandidates">Бюджет кандидатов (1…2048).</param>
    /// <returns>Кандидаты без дубликатов в детерминированном порядке.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/> или <paramref name="visible"/> равны <see langword="null"/>.</exception>
    public static IReadOnlyList<UniverseNode> CollectCandidates(
        UniverseMapModel map,
        UniverseNode? focus,
        IReadOnlyList<UniverseNode> visible,
        string? query = null,
        int maxCandidates = DefaultCandidateLimit)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(visible);
        int limit = Math.Clamp(maxCandidates, 1, 2048);
        var result = new List<UniverseNode>(Math.Min(limit, 256));
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(UniverseNode? node)
        {
            if (node is not null && result.Count < limit && seen.Add(node.Id))
            {
                result.Add(node);
            }
        }

        string trimmed = query?.Trim() ?? string.Empty;
        if (trimmed.Length > 0 && UniverseNodeId.TryParse(trimmed, out _))
        {
            Add(map.GetNode(trimmed));
        }

        UniverseNode root = focus ?? map.Root;
        Add(root);
        if (root.ParentId is not null)
        {
            Add(map.GetNode(root.ParentId));
        }

        for (int i = 0; i < visible.Count; i++)
        {
            Add(visible[i]);
        }

        // Дети фокуса на 2 уровня вниз (с бюджетом).
        var frontier = new List<UniverseNode> { root };
        var expanded = new HashSet<string>(StringComparer.Ordinal) { root.Id };
        for (int depth = 0; depth < CandidateDepth && frontier.Count > 0 && result.Count < limit; depth++)
        {
            var next = new List<UniverseNode>();
            for (int i = 0; i < frontier.Count && result.Count < limit; i++)
            {
                IReadOnlyList<UniverseNode> children = map.GetChildren(frontier[i]);
                for (int j = 0; j < children.Count && result.Count < limit; j++)
                {
                    UniverseNode child = children[j];
                    Add(child);
                    if (expanded.Add(child.Id))
                    {
                        next.Add(child);
                    }
                }
            }

            frontier = next;
        }

        IReadOnlyList<UniverseNode> neighbors = map.GetNeighbors(root);
        for (int i = 0; i < neighbors.Count && result.Count < limit; i++)
        {
            Add(neighbors[i]);
        }

        // Для звезды добавляем системы её галактики: поиск по имени должен находить дальние звёзды.
        if (root.Kind == UniverseNodeKind.Star && root.GalaxyIndex >= 0)
        {
            UniverseNode? galaxy = map.GetGalaxy(root.GalaxyIndex);
            if (galaxy is not null)
            {
                IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
                for (int i = 0; i < systems.Count && result.Count < limit; i++)
                {
                    Add(systems[i]);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Ищет узлы по имени, id и типу. Результат детерминирован: ранг, затем уровень
    /// (крупнее — раньше), затем ordinal-id.
    /// </summary>
    /// <param name="candidates">Кандидаты (см. <see cref="CollectCandidates"/>).</param>
    /// <param name="query">Строка поиска; пустая без фильтра типа даёт пустой результат.</param>
    /// <param name="options">Ограничения поиска или <see langword="null"/>.</param>
    /// <returns>Найденные узлы с рангом.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="candidates"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<MapUxSearchResult> Search(
        IEnumerable<UniverseNode> candidates,
        string? query,
        MapUxSearchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        MapUxSearchOptions settings = options ?? new MapUxSearchOptions();
        int limit = Math.Clamp(settings.MaxResults, 1, 32);

        string raw = query?.Trim() ?? string.Empty;
        bool hasKindToken = TryParseKindToken(raw, out UniverseNodeKind? parsedKind, out string remaining);
        UniverseNodeKind? kind = parsedKind ?? settings.Kind;
        string text = hasKindToken ? remaining : raw;

        if (text.Length == 0 && kind is null)
        {
            return Array.Empty<MapUxSearchResult>();
        }

        var matches = new List<MapUxSearchResult>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (UniverseNode node in candidates)
        {
            if (node is null || !seen.Add(node.Id))
            {
                continue;
            }

            if (kind is { } required && node.Kind != required)
            {
                continue;
            }

            if (text.Length == 0)
            {
                matches.Add(new MapUxSearchResult(node, 0, "тип"));
                continue;
            }

            int rank = RankNode(node, text);
            if (rank < 0)
            {
                continue;
            }

            string reason = rank switch
            {
                0 => "точное совпадение",
                1 => "имя с начала",
                2 => "слово/id",
                _ => "вхождение",
            };
            matches.Add(new MapUxSearchResult(node, rank, reason));
        }

        matches.Sort((a, b) =>
        {
            int byRank = a.Rank.CompareTo(b.Rank);
            if (byRank != 0)
            {
                return byRank;
            }

            int byLevel = a.Node.Level.CompareTo(b.Node.Level);
            return byLevel != 0 ? byLevel : string.CompareOrdinal(a.Node.Id, b.Node.Id);
        });

        if (matches.Count > limit)
        {
            matches.RemoveRange(limit, matches.Count - limit);
        }

        return matches;
    }

    /// <summary>
    /// Ранг совпадения узла со строкой (без префикса типа): 0 — точное имя/id,
    /// 1 — имя с начала, 2 — id с начала или начало слова, 3 — вхождение, −1 — нет совпадения.
    /// </summary>
    /// <param name="node">Проверяемый узел.</param>
    /// <param name="text">Непустая строка поиска.</param>
    /// <returns>Ранг или −1.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static int RankNode(UniverseNode node, string text)
    {
        ArgumentNullException.ThrowIfNull(node);
        string query = text.Trim();
        if (query.Length == 0)
        {
            return -1;
        }

        if (string.Equals(node.Name, query, StringComparison.OrdinalIgnoreCase)
            || string.Equals(node.Id, query, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (node.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (node.Id.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (ContainsWordStart(node.Name, query))
        {
            return 2;
        }

        if (node.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || node.Id.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        return -1;
    }

    /// <summary>Строит подсказку пустого результата поиска.</summary>
    /// <param name="query">Строка поиска.</param>
    /// <returns>Понятный текст для панели.</returns>
    public static string EmptyHint(string? query)
    {
        string text = query?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return "поиск: введите имя, id или тип (звезда:, галактика:)";
        }

        return "ничего не найдено: попробуйте «звезда:имя» или id узла";
    }

    private static bool ContainsWordStart(string name, string query)
    {
        int index = 0;
        while (index < name.Length)
        {
            index = name.IndexOf(query, index, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return false;
            }

            if (index == 0 || !char.IsLetterOrDigit(name[index - 1]))
            {
                return true;
            }

            index += query.Length;
        }

        return false;
    }

    private static UniverseNodeKind? KindFromToken(string token)
    {
        if (Matches(token, KindStar))
        {
            return UniverseNodeKind.Star;
        }

        if (Matches(token, KindGalaxy))
        {
            return UniverseNodeKind.Galaxy;
        }

        if (Matches(token, KindCluster))
        {
            return UniverseNodeKind.Cluster;
        }

        if (Matches(token, KindGroup))
        {
            return UniverseNodeKind.LocalGroup;
        }

        if (Matches(token, KindUniverse))
        {
            return UniverseNodeKind.Universe;
        }

        if (Matches(token, KindLocalStars))
        {
            return UniverseNodeKind.LocalStars;
        }

        return null;
    }

    private static bool Matches(string token, string[] options)
    {
        for (int i = 0; i < options.Length; i++)
        {
            if (string.Equals(token, options[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
