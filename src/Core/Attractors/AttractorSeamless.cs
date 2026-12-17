using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;

namespace DarkSpace.Core.Attractors;

/// <summary>
/// Числовые бюджеты стриминга Аттракторов (LowSpec/качество) на базе
/// <see cref="SeamlessStreamingBudget"/>. Слой не создаёт сцен и загрузочных экранов:
/// узлы — это якоря бесшовного мира, которые стримятся по LOD и бюджету кадра.
/// </summary>
public static class AttractorSeamlessBudget
{
    /// <summary>Бюджет по умолчанию: не более 4 объектов Аттракторов за кадр.</summary>
    public static SeamlessStreamingBudget Default { get; } = new SeamlessStreamingBudget
    {
        MaxObjectsPerFrame = 4,
        MaxChunksPerFrame = 4,
        MaxTrianglesPerFrame = 4_000,
        MaxMemoryBytesPerFrame = 2L * 1024L * 1024L,
        MaxCachedObjects = 48,
        MaxCachedChunks = 48,
        MaxCachedTriangles = 24_000,
        MaxCachedMemoryBytes = 16L * 1024L * 1024L,
        GenerationSpeedMultiplier = 1.0,
        LodDetailScale = 1.0,
    };

    /// <summary>Бюджет LowSpec: меньше объектов/кеша и раньше упрощённый LOD.</summary>
    public static SeamlessStreamingBudget LowSpec { get; } = new SeamlessStreamingBudget
    {
        MaxObjectsPerFrame = 2,
        MaxChunksPerFrame = 2,
        MaxTrianglesPerFrame = 1_200,
        MaxMemoryBytesPerFrame = 512L * 1024L,
        MaxCachedObjects = 16,
        MaxCachedChunks = 16,
        MaxCachedTriangles = 6_000,
        MaxCachedMemoryBytes = 4L * 1024L * 1024L,
        GenerationSpeedMultiplier = 1.0,
        LodDetailScale = 0.5,
    };

    /// <summary>Ограничивает произвольный бюджет безопасными пределами Аттракторов.</summary>
    /// <param name="source">Исходный бюджет или <see langword="null"/>.</param>
    /// <param name="lowSpec">Включён ли LowSpec-профиль.</param>
    /// <returns>Нормализованный бюджет.</returns>
    public static SeamlessStreamingBudget Clamp(SeamlessStreamingBudget? source, bool lowSpec = false)
    {
        SeamlessStreamingBudget normalized = (source ?? (lowSpec ? LowSpec : Default)).Clamped();
        SeamlessStreamingBudget caps = lowSpec ? LowSpec : Default;
        return new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = Math.Min(normalized.MaxObjectsPerFrame, caps.MaxObjectsPerFrame),
            MaxChunksPerFrame = Math.Min(normalized.MaxChunksPerFrame, caps.MaxChunksPerFrame),
            MaxTrianglesPerFrame = Math.Min(normalized.MaxTrianglesPerFrame, caps.MaxTrianglesPerFrame),
            MaxMemoryBytesPerFrame = Math.Min(normalized.MaxMemoryBytesPerFrame, caps.MaxMemoryBytesPerFrame),
            MaxCachedObjects = Math.Min(normalized.MaxCachedObjects, caps.MaxCachedObjects),
            MaxCachedChunks = Math.Min(normalized.MaxCachedChunks, caps.MaxCachedChunks),
            MaxCachedTriangles = Math.Min(normalized.MaxCachedTriangles, caps.MaxCachedTriangles),
            MaxCachedMemoryBytes = Math.Min(normalized.MaxCachedMemoryBytes, caps.MaxCachedMemoryBytes),
            GenerationSpeedMultiplier = normalized.GenerationSpeedMultiplier,
            LodDetailScale = Math.Min(normalized.LodDetailScale, caps.LodDetailScale),
        };
    }
}

/// <summary>
/// Мост Аттракторов в бесшовный мир (<c>src/Core/Seamless/**</c>): стабильные якоря
/// <see cref="WorldAnchorId"/>, трансформы в а.е., цель стриминга <see cref="SeamlessStreamTarget"/>
/// (класс LOD <see cref="SeamlessLodClass.Exotic"/>), LOD-политика для межзвёздных расстояний и
/// регистрация 256 инвертированных галактик в <see cref="WorldAnchorGraph"/> без новых сцен,
/// загрузочных экранов и телепортов.
/// </summary>
public static class AttractorSeamless
{
    /// <summary>Астрономических единиц в одном световом годе (IAU).</summary>
    public const double AuPerLightYear = 63241.077;

    /// <summary>Базовый визуальный радиус Аттрактора для LOD, св. лет.</summary>
    public const double VisualRadiusLy = 1800.0;

    /// <summary>Прибавка визуального радиуса за единицу опасности, св. лет.</summary>
    public const double VisualRadiusLyPerDanger = 350.0;

    /// <summary>Порог LOD для экзотических объектов Аттракторов, а.е.</summary>
    public static IReadOnlyList<double> LodThresholdsAu { get; } = Array.AsReadOnly(new[]
    {
        1.0e9, 2.5e9, 5.0e9, 9.0e9, 1.6e10,
    });

    /// <summary>Максимальная дистанция видимости/стриминга Аттрактора, а.е.</summary>
    public const double MaxLodDistanceAu = 3.0e10;

    /// <summary>Переводит световые годы в астрономические единицы.</summary>
    /// <param name="lightYears">Расстояние в св. годах.</param>
    public static double LyToAu(double lightYears) => lightYears * AuPerLightYear;

    /// <summary>Переводит астрономические единицы в световые годы.</summary>
    /// <param name="au">Расстояние в а.е.</param>
    public static double AuToLy(double au) => au / AuPerLightYear;

    /// <summary>Стабильный строковый ключ якоря Аттрактора.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Ключ вида <c>attractor:-37</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public static string AnchorStableKey(int signedIndex)
        => "attractor:" + AttractorIndex.FromSigned(signedIndex).Signed.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Детерминированный якорь Аттрактора в бесшовном мире.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Якорь <see cref="WorldAnchorId"/> (не <see cref="WorldAnchorId.None"/>).</returns>
    public static WorldAnchorId AnchorId(int signedIndex)
        => WorldAnchorId.FromStableKey(AnchorStableKey(signedIndex));

    /// <summary>Детерминированный якорь Аттрактора по индексу.</summary>
    /// <param name="index">Индекс.</param>
    public static WorldAnchorId AnchorId(AttractorIndex index) => AnchorId(index.Signed);

    /// <summary>Системный трансформ Аттрактора в а.е. (без телепортов и смены сцен).</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <returns>Трансформ с позицией в а.е.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static WorldTransform Transform(AttractorNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var position = new Vector3D(LyToAu(node.X), LyToAu(node.Y), LyToAu(node.Z));
        return WorldTransform.FromPosition(position, SeamlessDistanceUnit.AstronomicalUnit);
    }

    /// <summary>Создаёт цель стриминга для узла Аттрактора (класс LOD Exotic).</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="visible">Видим ли объект в кадре (влияет на приоритет).</param>
    /// <returns>Цель стриминга с детерминированными бюджетными оценками.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static SeamlessStreamTarget StreamTarget(AttractorNode node, bool visible = true)
    {
        ArgumentNullException.ThrowIfNull(node);
        double radiusLy = VisualRadiusLy + (node.DangerLevel * VisualRadiusLyPerDanger);
        double importance = Math.Clamp(0.3 + (node.DangerLevel * 0.06), 0.0, 1.0);
        int triangles = 400 + (node.DangerLevel * 120);
        long memory = 32_768L + (node.DangerLevel * 4_096L);
        return new SeamlessStreamTarget(
            AnchorId(node.SignedIndex),
            SeamlessLodClass.Exotic,
            LyToAu(radiusLy),
            importance,
            visible,
            1,
            triangles,
            memory);
    }

    /// <summary>Создаёт LOD-политику для экзотических объектов на межзвёздных дистанциях (а.е.).</summary>
    /// <returns>Политика LOD с профилем <see cref="SeamlessLodClass.Exotic"/>.</returns>
    public static SeamlessLodPolicy CreateLodPolicy()
    {
        var exotic = new SeamlessLodProfile(
            SeamlessLodClass.Exotic,
            LodThresholdsAu,
            MaxLodDistanceAu,
            1.0e-9,
            0.001,
            0.6,
            0.4);
        return new SeamlessLodPolicy(new[] { exotic });
    }

    /// <summary>Оценивает LOD Аттрактора от расстояния в световых годах и масштаба качества.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="distanceLy">Расстояние до камеры, св. лет.</param>
    /// <param name="lodDetailScale">Масштаб дистанций LOD (LowSpec меньше 1).</param>
    /// <returns>Решение LOD.</returns>
    public static SeamlessLodDecision EvaluateLod(AttractorNode node, double distanceLy, double lodDetailScale = 1.0)
    {
        ArgumentNullException.ThrowIfNull(node);
        double distanceAu = LyToAu(Math.Max(0.0, distanceLy));
        double radiusAu = LyToAu(VisualRadiusLy + (node.DangerLevel * VisualRadiusLyPerDanger));
        return CreateLodPolicy().Evaluate(SeamlessLodClass.Exotic, distanceAu, radiusAu, lodDetailScale);
    }

    /// <summary>
    /// Строит граф якорей с 256 Аттракорами (по одному якорю <see cref="AnchorKind.Exotic"/>
    /// на инвертированную галактику) и регистрирует их цели стриминга.
    /// </summary>
    /// <param name="layer">Слой Аттракторов.</param>
    /// <returns>Готовая связка графа, планировщика и карты якорей.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="layer"/> равен <see langword="null"/>.</exception>
    public static AttractorStreamingSetup CreateStreamingSetup(AttractorLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return new AttractorStreamingSetup(layer);
    }
}

/// <summary>
/// Связка бесшовного стриминга для слоя Аттракторов: граф якорей, планировщик
/// <see cref="SeamlessStreamingPlanner"/> и детерминированное соответствие индексов якорям.
/// </summary>
public sealed class AttractorStreamingSetup
{
    private readonly Dictionary<int, WorldAnchorId> _anchors = new();
    private readonly Dictionary<WorldAnchorId, AttractorNode> _nodes = new();

    /// <summary>Создаёт связку для слоя Аттракторов.</summary>
    /// <param name="layer">Слой Аттракторов.</param>
    public AttractorStreamingSetup(AttractorLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        Layer = layer;
        Graph = new WorldAnchorGraph();
        foreach (AttractorNode node in layer.Nodes)
        {
            WorldAnchorId anchor = AttractorSeamless.AnchorId(node.SignedIndex);
            _anchors[node.SignedIndex] = anchor;
            _nodes[anchor] = node;
            Graph.AddAnchor(anchor, AnchorKind.Exotic, null, AttractorSeamless.Transform(node));
        }

        Planner = new SeamlessStreamingPlanner(Graph, AttractorSeamless.CreateLodPolicy());
        foreach (AttractorNode node in layer.Nodes)
        {
            Planner.RegisterTarget(AttractorSeamless.StreamTarget(node));
        }
    }

    /// <summary>Слой Аттракторов, для которого построена связка.</summary>
    public AttractorLayer Layer { get; }

    /// <summary>Граф якорей бесшовного мира (256 Exotic-якорей под системным корнем).</summary>
    public WorldAnchorGraph Graph { get; }

    /// <summary>Планировщик стриминга/LOD с зарегистрированными 256 целями.</summary>
    public SeamlessStreamingPlanner Planner { get; }

    /// <summary>Число зарегистрированных якорей Аттракторов (256).</summary>
    public int AnchorCount => _anchors.Count;

    /// <summary>Возвращает якорь по знаковому индексу.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <param name="anchorId">Найденный якорь.</param>
    /// <returns><see langword="true"/>, если индекс корректен.</returns>
    public bool TryGetAnchor(int signedIndex, out WorldAnchorId anchorId)
        => _anchors.TryGetValue(signedIndex, out anchorId);

    /// <summary>Возвращает узел Аттрактора по якорю или <see langword="null"/>.</summary>
    /// <param name="anchorId">Якорь.</param>
    public AttractorNode? FindNode(WorldAnchorId anchorId)
        => _nodes.TryGetValue(anchorId, out AttractorNode? node) ? node : null;

    /// <summary>Планирует кадр стриминга Аттракторов от якоря-камеры.</summary>
    /// <param name="cameraAnchor">Якорь камеры (может быть любым якорем графа).</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="budget">Бюджет кадра или <see langword="null"/> (по умолчанию).</param>
    /// <param name="lowSpec">Применить LowSpec-ограничения Аттракторов.</param>
    /// <returns>Детерминированный план кадра.</returns>
    public SeamlessFramePlan PlanFrame(
        WorldAnchorId cameraAnchor,
        double timeSeconds,
        SeamlessStreamingBudget? budget = null,
        bool lowSpec = false)
        => Planner.PlanFrame(cameraAnchor, timeSeconds, AttractorSeamlessBudget.Clamp(budget, lowSpec));
}
