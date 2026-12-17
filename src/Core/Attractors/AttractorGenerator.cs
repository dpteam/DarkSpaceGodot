using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Attractors;

/// <summary>
/// Инвертированная галактика — узел слоя «Аттракторы» (гиперскопление гравитационных аномалий).
/// Не отображается как обычная галактика и не входит в <c>UniverseMap</c>/<c>GalaxyData</c>.
/// </summary>
/// <param name="Index">Знаковый индекс −1…−256.</param>
/// <param name="Name">Процедурное имя.</param>
/// <param name="Lore">Короткий лор.</param>
/// <param name="Kind">Тип гиперскопления.</param>
/// <param name="DangerLevel">Уровень опасности 1…10.</param>
/// <param name="DangerBand">Полоса опасности.</param>
/// <param name="Anomalies">Типы аномалий внутри.</param>
/// <param name="X">Координата X, св. лет.</param>
/// <param name="Y">Координата Y, св. лет.</param>
/// <param name="Z">Координата Z, св. лет.</param>
/// <param name="Sector">Сектор (например, «A-01»).</param>
/// <param name="ColorHex">Основной цвет палитры (#RRGGBB).</param>
/// <param name="AccentHex">Акцентный цвет палитры (#RRGGBB).</param>
/// <param name="ArmCount">Число вывернутых рукавов.</param>
/// <param name="VortexStrength">Сила воронки 0…1.</param>
/// <param name="RiftSeverity">Тяжесть разлома 0…1.</param>
/// <param name="Seed">Детерминированный сид узла.</param>
/// <param name="MinArchitectLevel">Минимальный уровень Архитектора для входа.</param>
public sealed record AttractorNode(
    AttractorIndex Index,
    string Name,
    string Lore,
    AttractorHyperclusterKind Kind,
    int DangerLevel,
    AttractorDangerBand DangerBand,
    IReadOnlyList<AttractorAnomalyKind> Anomalies,
    double X,
    double Y,
    double Z,
    string Sector,
    string ColorHex,
    string AccentHex,
    int ArmCount,
    double VortexStrength,
    double RiftSeverity,
    ulong Seed,
    int MinArchitectLevel)
{
    /// <summary>Знаковый индекс −1…−256.</summary>
    public int SignedIndex => Index.Signed;

    /// <summary>Канонический id вида <c>attractor:-37</c>.</summary>
    public string Id => Index.Id;

    /// <summary>Является ли объект обычной галактикой (всегда <see langword="false"/>).</summary>
    public bool AppearsAsNormalGalaxy => false;

    /// <summary>Русское название типа гиперскопления.</summary>
    public string KindTitle => AttractorGenerator.KindTitle(Kind);

    /// <summary>Оценка риска узла 0…1 (растёт с глубиной и опасностью).</summary>
    public double RiskEstimate => Math.Clamp((DangerLevel * 0.07) + (Index.Ordinal / 256.0 * 0.25), 0.0, 0.99);

    /// <summary>Строка вывернутых признаков для UI/карточки.</summary>
    public string InvertedTraits
        => "анти-спираль · рукавов " + ArmCount.ToString(CultureInfo.InvariantCulture)
            + " · воронка " + ((int)Math.Round(VortexStrength * 100)).ToString(CultureInfo.InvariantCulture) + "%"
            + " · разлом " + ((int)Math.Round(RiftSeverity * 100)).ToString(CultureInfo.InvariantCulture) + "%";
}

/// <summary>Результат поиска по слою Аттракторов.</summary>
/// <param name="Node">Найденный узел.</param>
/// <param name="Rank">Ранг совпадения (0 — точный индекс/id/имя, 1 — префикс имени, 2 — начало слова, 3 — вхождение).</param>
/// <param name="Reason">Причина совпадения.</param>
public readonly record struct AttractorSearchResult(AttractorNode Node, int Rank, string Reason);

/// <summary>Фильтр слоя Аттракторов.</summary>
/// <param name="MinDanger">Минимальный уровень опасности 1…10 (0 — без ограничения).</param>
/// <param name="MaxDanger">Максимальный уровень опасности 1…10 (0 — без ограничения).</param>
/// <param name="Kind">Тип гиперскопления или <see langword="null"/>.</param>
/// <param name="Anomaly">Требуемый тип аномалии или <see langword="null"/>.</param>
/// <param name="MinOrdinal">Минимальный порядковый номер 1…256.</param>
/// <param name="MaxOrdinal">Максимальный порядковый номер 1…256.</param>
/// <param name="Query">Строковый запрос (индекс/имя/тип) или пустая строка.</param>
public readonly record struct AttractorLayerFilter(
    int MinDanger = 0,
    int MaxDanger = 0,
    AttractorHyperclusterKind? Kind = null,
    AttractorAnomalyKind? Anomaly = null,
    int MinOrdinal = 1,
    int MaxOrdinal = AttractorIndex.Count,
    string? Query = null);

/// <summary>
/// Детерминированный генератор 256 инвертированных галактик (Аттракторов) от
/// <c>(worldSeed, отрицательный индекс)</c>. Не использует системные API и не меняет
/// легаси-генераторы галактик.
/// </summary>
public static class AttractorGenerator
{
    private static readonly string[] NameA =
    {
        "Ворн", "Тхаэль", "Мор", "Ксил", "Анти", "Умбра", "Нем", "Зар", "Гель", "Орр", "Вейл", "Сарк",
        "Тенеб", "Люм", "Крип", "Астер", "Нокс", "Реф", "Эхо", "Морн", "Тир", "Валь", "Сум", "Йор",
    };

    private static readonly string[] NameB =
    {
        "таэль", "нор", "варис", "тис", "морн", "эль", "ракс", "ум", "вейн", "тор", "лис", "шад",
        "крон", "мир", "фис", "нуар", "зис", "хар", "лот", "вен", "дра", "ксис", "рэй", "нис",
    };

    private static readonly string[] NameSuffix = { "", "", "", "-Инв", "-Минус", "-Глубина", "-Излом" };

    private static readonly string[] LoreTemplates =
    {
        "Зеркало галактики {0}: свет здесь приходит изнутри, а тьма — снаружи.",
        "Гиперскопление аномалий {0}: карты показывают пустоту, датчики — зубы.",
        "Инвертированный мир {0}: чем глубже индекс, тем громче гравитация.",
        "Воронка {0} вывернута наизнанку и медленно перебирает звёзды.",
        "Аттрактор {0}: место, куда не летят по своей воле дважды.",
        "Тень {0} отражает обычную галактику, но ничего не обещает в ответ.",
    };

    /// <summary>Русское название типа гиперскопления.</summary>
    /// <param name="kind">Тип.</param>
    public static string KindTitle(AttractorHyperclusterKind kind) => kind switch
    {
        AttractorHyperclusterKind.Funnel => "воронка",
        AttractorHyperclusterKind.MirrorSpiral => "зеркальная спираль",
        AttractorHyperclusterKind.ShatteredRift => "разлом",
        AttractorHyperclusterKind.CollapsedCore => "коллапс ядра",
        AttractorHyperclusterKind.EchoLattice => "эхо-решётка",
        AttractorHyperclusterKind.TideTrench => "приливный жёлоб",
        AttractorHyperclusterKind.DarkCurrent => "тёмное течение",
        AttractorHyperclusterKind.WeepingVoid => "плачущая пустота",
        _ => "аномалия",
    };

    /// <summary>
    /// Генерирует узел Аттрактора. Результат детерминирован от <paramref name="worldSeed"/> и
    /// <paramref name="signedIndex"/>; зависит только от них.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Описание инвертированной галактики.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона −1…−256.</exception>
    public static AttractorNode Generate(ulong worldSeed, int signedIndex)
    {
        AttractorIndex index = AttractorIndex.FromSigned(signedIndex);
        ulong seed = AttractorSeeds.Node(worldSeed, signedIndex);
        var random = new DeterministicRandom(seed);

        string name = BuildName(worldSeed, signedIndex);
        AttractorHyperclusterKind kind = (AttractorHyperclusterKind)random.NextInt(0, 8);
        int danger = 1 + (((index.Ordinal - 1) * 9) / (AttractorIndex.Count - 1)) + random.NextInt(0, 3);
        danger = Math.Clamp(danger, 1, 10);
        AttractorDangerBand band = danger <= 2
            ? AttractorDangerBand.Unstable
            : danger <= 4
                ? AttractorDangerBand.Perilous
                : danger <= 6
                    ? AttractorDangerBand.Lethal
                    : danger <= 8 ? AttractorDangerBand.Abyssal : AttractorDangerBand.Singular;

        int anomalyCount = Math.Clamp(2 + (index.Ordinal / 64) + random.NextInt(0, 2), 2, 5);
        AttractorAnomalyKind[] anomalies = PickAnomalies(seed ^ 0x9E3779B97F4A7C15UL, anomalyCount);

        int ring = (index.Ordinal - 1) / 16;
        int slot = (index.Ordinal - 1) % 16;
        string sector = ((char)('A' + ring)).ToString() + "-" + (slot + 1).ToString("00", CultureInfo.InvariantCulture);
        double radius = 18000.0 + (ring * 7400.0) + random.NextDouble(-1400.0, 1400.0);
        double angle = ((slot / 16.0) * Math.Tau) + ((ring % 2 == 0 ? 1.0 : -1.0) * 0.11) + random.NextDouble(-0.05, 0.05);
        double x = Math.Round(Math.Cos(angle) * radius, 3);
        double z = Math.Round(Math.Sin(angle) * radius, 3);
        double y = Math.Round(random.NextDouble(-2200.0, 2200.0) - (ring * 140.0), 3);

        byte r = (byte)random.NextInt(40, 190);
        byte g = (byte)random.NextInt(10, 110);
        byte b = (byte)random.NextInt(70, 230);
        string colorHex = ToHex(r, g, b);
        string accentHex = ToHex((byte)Math.Min(255, r + 70), (byte)Math.Min(255, g + 100), (byte)Math.Min(255, b + 30));

        int arms = 2 + random.NextInt(0, 5);
        double vortex = Math.Round(Math.Clamp(0.25 + (danger * 0.07) + random.NextDouble(-0.12, 0.12), 0.05, 0.99), 3);
        double rift = Math.Round(Math.Clamp((kind == AttractorHyperclusterKind.ShatteredRift ? 0.55 : 0.15)
            + (danger * 0.05) + random.NextDouble(-0.08, 0.1), 0.02, 0.99), 3);
        int minLevel = ArchitectGate.RequiredLevel(index.Signed);
        string lore = string.Format(
            CultureInfo.InvariantCulture,
            LoreTemplates[random.NextInt(0, LoreTemplates.Length)],
            name);

        return new AttractorNode(
            index,
            name,
            lore,
            kind,
            danger,
            band,
            Array.AsReadOnly(anomalies),
            x,
            y,
            z,
            sector,
            colorHex,
            accentHex,
            arms,
            vortex,
            rift,
            seed,
            minLevel);
    }

    /// <summary>Генерирует все 256 Аттракторов в порядке индексов −1…−256.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <returns>Массив из 256 узлов.</returns>
    public static AttractorNode[] GenerateAll(ulong worldSeed)
    {
        var nodes = new AttractorNode[AttractorIndex.Count];
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i] = Generate(worldSeed, -(i + 1));
        }

        return nodes;
    }

    /// <summary>Соседи Аттрактора по слою (симметрично, детерминированно).</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Отсортированный список знаковых индексов соседей.</returns>
    public static IReadOnlyList<int> Neighbors(int signedIndex)
    {
        AttractorIndex index = AttractorIndex.FromSigned(signedIndex);
        int ordinal = index.Ordinal;
        var result = new SortedSet<int>();
        if (ordinal > 1)
        {
            result.Add(-(ordinal - 1));
        }

        if (ordinal < AttractorIndex.Count)
        {
            result.Add(-(ordinal + 1));
        }

        int blockStart = ((ordinal - 1) / 16) * 16;
        int slot = (ordinal - 1) % 16;
        int peerSlot = (slot + 8) % 16;
        result.Add(-(blockStart + peerSlot + 1));
        result.Add(-(AttractorIndex.Count + 1 - ordinal));
        return Array.AsReadOnly(new List<int>(result).ToArray());
    }

    /// <summary>Проверяет, находится ли узел на глубине не меньше заданного знакового порога.</summary>
    /// <param name="signedIndex">Знаковый индекс узла.</param>
    /// <param name="depthTarget">Целевая глубина (например, −100).</param>
    public static bool IsAtLeastAsDeep(int signedIndex, int depthTarget)
        => signedIndex <= depthTarget;

    private static string BuildName(ulong worldSeed, int signedIndex)
    {
        var random = new DeterministicRandom(AttractorSeeds.Name(worldSeed, signedIndex));
        string first = NameA[random.NextInt(0, NameA.Length)];
        string second = NameB[random.NextInt(0, NameB.Length)];
        string suffix = NameSuffix[random.NextInt(0, NameSuffix.Length)];
        return first + second + suffix;
    }

    private static AttractorAnomalyKind[] PickAnomalies(ulong seed, int count)
    {
        var random = new DeterministicRandom(seed);
        var pool = new List<AttractorAnomalyKind>((int)AttractorAnomalyKind.CompassHeresy + 1);
        for (int i = 0; i <= (int)AttractorAnomalyKind.CompassHeresy; i++)
        {
            pool.Add((AttractorAnomalyKind)i);
        }

        int take = Math.Clamp(count, 1, pool.Count);
        for (int i = 0; i < take; i++)
        {
            int j = random.NextInt(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        var result = new AttractorAnomalyKind[take];
        pool.CopyTo(0, result, 0, take);
        return result;
    }

    private static string ToHex(byte r, byte g, byte b)
        => "#" + r.ToString("X2", CultureInfo.InvariantCulture)
            + g.ToString("X2", CultureInfo.InvariantCulture)
            + b.ToString("X2", CultureInfo.InvariantCulture);
}

/// <summary>
/// Провайдер слоя карты «Аттракторы»: 256 инвертированных галактик с отрицательными id,
/// координатами, связями, секторами и поиском/фильтрацией. Не является частью
/// <c>UniverseMap</c> и не смешивается с обычными галактиками 1…256.
/// </summary>
public sealed class AttractorLayer
{
    private readonly AttractorNode[] _nodes;

    /// <summary>Мировой сид, для которого построен слой.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Количество узлов слоя (256).</summary>
    public int Count => _nodes.Length;

    /// <summary>Создаёт слой Аттракторов для мирового сида (детерминированно).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public AttractorLayer(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        _nodes = AttractorGenerator.GenerateAll(worldSeed);
    }

    /// <summary>Все 256 узлов в порядке индексов −1…−256.</summary>
    public IReadOnlyList<AttractorNode> Nodes => Array.AsReadOnly(_nodes);

    /// <summary>Возвращает узел по знаковому индексу −1…−256.</summary>
    /// <param name="signedIndex">Знаковый индекс.</param>
    /// <returns>Узел или <see langword="null"/>, если индекс вне диапазона.</returns>
    public AttractorNode? FindBySigned(int signedIndex)
    {
        if (!AttractorIndex.TryFromSigned(signedIndex, out AttractorIndex index))
        {
            return null;
        }

        return _nodes[index.Ordinal - 1];
    }

    /// <summary>Возвращает узел по положительному номеру 1…256.</summary>
    /// <param name="ordinal">Номер.</param>
    /// <returns>Узел или <see langword="null"/>.</returns>
    public AttractorNode? FindByOrdinal(int ordinal)
        => ordinal >= 1 && ordinal <= AttractorIndex.Count ? _nodes[ordinal - 1] : null;

    /// <summary>Соседи узла слоя.</summary>
    /// <param name="signedIndex">Знаковый индекс.</param>
    /// <returns>Список соседних знаковых индексов.</returns>
    public IReadOnlyList<int> Neighbors(int signedIndex) => AttractorGenerator.Neighbors(signedIndex);

    /// <summary>
    /// Поиск по слою: индекс («-37», «37», «attractor:-37»), имя, тип гиперскопления или
    /// название аномалии с префиксом «аттрактор:» / «attractor:».
    /// </summary>
    /// <param name="query">Строка запроса.</param>
    /// <param name="maxResults">Максимум результатов (1…64).</param>
    /// <returns>Отсортированный по рангу и индексу список.</returns>
    public IReadOnlyList<AttractorSearchResult> Search(string? query, int maxResults = 10)
    {
        int limit = Math.Clamp(maxResults, 1, 64);
        string trimmed = query?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Array.Empty<AttractorSearchResult>();
        }

        string body = trimmed;
        const string prefixRu = "аттрактор:";
        const string prefixEn = "attractor:";
        if (body.StartsWith(prefixRu, StringComparison.OrdinalIgnoreCase))
        {
            body = body[prefixRu.Length..].Trim();
        }
        else if (body.StartsWith(prefixEn, StringComparison.OrdinalIgnoreCase))
        {
            body = body[prefixEn.Length..].Trim();
        }

        if (AttractorIndex.TryParse(body, out AttractorIndex exact))
        {
            return new[] { new AttractorSearchResult(_nodes[exact.Ordinal - 1], 0, "индекс") };
        }

        var results = new List<AttractorSearchResult>();
        string lower = body.ToLowerInvariant();
        for (int i = 0; i < _nodes.Length; i++)
        {
            AttractorNode node = _nodes[i];
            string nameLower = node.Name.ToLowerInvariant();
            int rank = -1;
            string reason = string.Empty;
            if (string.Equals(nameLower, lower, StringComparison.Ordinal))
            {
                rank = 0;
                reason = "имя";
            }
            else if (nameLower.StartsWith(lower, StringComparison.Ordinal))
            {
                rank = 1;
                reason = "префикс имени";
            }
            else if (nameLower.Contains("-" + lower, StringComparison.Ordinal))
            {
                rank = 2;
                reason = "часть имени";
            }
            else if (nameLower.Contains(lower, StringComparison.Ordinal))
            {
                rank = 3;
                reason = "вхождение";
            }
            else if (node.KindTitle.ToLowerInvariant().Contains(lower, StringComparison.Ordinal))
            {
                rank = 3;
                reason = "тип";
            }
            else if (MatchesAnomaly(node, lower))
            {
                rank = 3;
                reason = "аномалия";
            }

            if (rank >= 0)
            {
                results.Add(new AttractorSearchResult(node, rank, reason));
            }
        }

        results.Sort((a, b) =>
        {
            int byRank = a.Rank.CompareTo(b.Rank);
            return byRank != 0 ? byRank : a.Node.Index.Ordinal.CompareTo(b.Node.Index.Ordinal);
        });
        if (results.Count > limit)
        {
            results.RemoveRange(limit, results.Count - limit);
        }

        return results;
    }

    /// <summary>Фильтрует слой по опасности, типу, аномалии, диапазону глубины и запросу.</summary>
    /// <param name="filter">Параметры фильтра.</param>
    /// <returns>Узлы в порядке индексов −1…−256.</returns>
    public IReadOnlyList<AttractorNode> Filter(AttractorLayerFilter filter)
    {
        int minOrdinal = Math.Clamp(filter.MinOrdinal, 1, AttractorIndex.Count);
        int maxOrdinal = Math.Clamp(filter.MaxOrdinal, 1, AttractorIndex.Count);
        if (maxOrdinal < minOrdinal)
        {
            (minOrdinal, maxOrdinal) = (maxOrdinal, minOrdinal);
        }

        var result = new List<AttractorNode>();
        HashSet<int>? querySet = null;
        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            IReadOnlyList<AttractorSearchResult> found = Search(filter.Query, 64);
            querySet = new HashSet<int>();
            for (int i = 0; i < found.Count; i++)
            {
                querySet.Add(found[i].Node.Index.Ordinal);
            }
        }

        for (int i = minOrdinal; i <= maxOrdinal; i++)
        {
            AttractorNode node = _nodes[i - 1];
            if (filter.MinDanger > 0 && node.DangerLevel < filter.MinDanger)
            {
                continue;
            }

            if (filter.MaxDanger > 0 && node.DangerLevel > filter.MaxDanger)
            {
                continue;
            }

            if (filter.Kind is { } kind && node.Kind != kind)
            {
                continue;
            }

            if (filter.Anomaly is { } anomaly && !ContainsAnomaly(node, anomaly))
            {
                continue;
            }

            if (querySet is not null && !querySet.Contains(node.Index.Ordinal))
            {
                continue;
            }

            result.Add(node);
        }

        return result;
    }

    private static bool ContainsAnomaly(AttractorNode node, AttractorAnomalyKind anomaly)
    {
        for (int i = 0; i < node.Anomalies.Count; i++)
        {
            if (node.Anomalies[i] == anomaly)
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesAnomaly(AttractorNode node, string lowerQuery)
    {
        for (int i = 0; i < node.Anomalies.Count; i++)
        {
            AttractorAnomalyDefinition definition = AttractorAnomalyCatalog.Get(node.Anomalies[i]);
            string title = definition.Title.ToLowerInvariant();
            string id = definition.Id.ToLowerInvariant();
            if (title.Contains(lowerQuery, StringComparison.Ordinal) || id.Contains(lowerQuery, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
