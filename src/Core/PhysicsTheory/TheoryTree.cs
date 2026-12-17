using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>
/// Детерминированное древо исследований «Струнная физика» Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// Ветки: <c>Strings → Superstrings → M-Theory / Holography / QuantumGravity</c>. Узлы ссылаются
/// на теории кодекса, пререквизиты и стоимость; проверка и разблокировка не используют
/// случайность, время процесса или культуру.
/// </para>
/// <para>
/// Авария исследования определяется детерминированным хешем от идентификатора узла и номера
/// попытки: один и тот же узел при одной и той же попытке всегда даёт один и тот же результат.
/// </para>
/// </remarks>
public static partial class TheoryTree
{
    /// <summary>Узел «Основы струнной теории».</summary>
    public const string StringsBasicsNodeId = "node-strings-basics";

    /// <summary>Узел «Натяжение и спектр».</summary>
    public const string StringsTensionNodeId = "node-strings-tension";

    /// <summary>Узел «Моды колебаний».</summary>
    public const string StringsModesNodeId = "node-strings-modes";

    /// <summary>Узел «Бозонный спектр».</summary>
    public const string BosonicSpectrumNodeId = "node-bosonic-spectrum";

    /// <summary>Узел «Суперструны».</summary>
    public const string SuperStringsNodeId = "node-super-strings";

    /// <summary>Узел «Суперсимметричные пары».</summary>
    public const string SuperPairsNodeId = "node-super-pairs";

    /// <summary>Узел «Супергравитация».</summary>
    public const string SuperGravityNodeId = "node-super-gravity";

    /// <summary>Узел «М-теория».</summary>
    public const string MTheoryNodeId = "node-m-theory";

    /// <summary>Узел «Браны».</summary>
    public const string BranesNodeId = "node-branes";

    /// <summary>Узел «D-браны».</summary>
    public const string DBranesNodeId = "node-d-branes";

    /// <summary>Узел «Пространство Калаби—Яу».</summary>
    public const string CalabiYauNodeId = "node-calabi-yau";

    /// <summary>Узел «Алгебра Каца—Муди».</summary>
    public const string KacMoodyNodeId = "node-kac-moody";

    /// <summary>Узел «Калибровка E₈».</summary>
    public const string E8CalibrationNodeId = "node-e8-calibration";

    /// <summary>Узел «Квантовая гравитация».</summary>
    public const string QuantumGravityNodeId = "node-quantum-gravity";

    /// <summary>Узел «Голографический принцип».</summary>
    public const string HolographyNodeId = "node-holography";

    /// <summary>Узел «Голографическая проекция».</summary>
    public const string HolographicProjectionNodeId = "node-holographic-projection";

    /// <summary>Узел «Гравитационный щит».</summary>
    public const string GravityShieldNodeId = "node-gravity-shield";

    /// <summary>Узел «Приливный щит».</summary>
    public const string TidalShieldNodeId = "node-tidal-shield";

    /// <summary>Узел «Стабилизация червоточин».</summary>
    public const string WormholeStabilizationNodeId = "node-wormhole-stabilization";

    /// <summary>Узел «Частичный обман скорости света».</summary>
    public const string PartialLightNodeId = "node-partial-light";

    /// <summary>Узел «Струнные двигатели».</summary>
    public const string NewEnginesNodeId = "node-new-engines";

    /// <summary>Узел «Брановые сканеры».</summary>
    public const string BraneScannerNodeId = "node-brane-scanner";

    /// <summary>Узел «Мегаструктуры».</summary>
    public const string MegastructuresNodeId = "node-megastructures";

    /// <summary>Узел «Взлом физики».</summary>
    public const string PhysicsHackNodeId = "node-physics-hack";

    /// <summary>Узел «Теория всего».</summary>
    public const string TheoryOfEverythingNodeId = "node-theory-of-everything";

    private static readonly TheoryTechNode[] Entries = BuildAll();
    private static readonly ReadOnlyDictionary<string, TheoryTechNode> Index = BuildIndex();
    private static readonly TheoryTechNode[] RootsValue = BuildRoots();

    /// <summary>Все узлы древа в стабильном порядке.</summary>
    public static IReadOnlyList<TheoryTechNode> All => Entries;

    /// <summary>Индекс узлов по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, TheoryTechNode> ById => Index;

    /// <summary>Число узлов древа.</summary>
    public static int Count => Entries.Length;

    /// <summary>Корневые узлы без пререквизитов.</summary>
    public static IReadOnlyList<TheoryTechNode> Roots => RootsValue;

    /// <summary>Находит узел по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    public static TheoryTechNode? Find(string nodeId)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        return Index.TryGetValue(nodeId, out TheoryTechNode? node) ? node : null;
    }

    /// <summary>Пытается найти узел по идентификатору.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="node">Найденный узел или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string nodeId, out TheoryTechNode? node)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        return Index.TryGetValue(nodeId, out node);
    }

    /// <summary>Возвращает узел по идентификатору или бросает исключение.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если узел отсутствует в древе.</exception>
    public static TheoryTechNode Get(string nodeId)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        if (!Index.TryGetValue(nodeId, out TheoryTechNode? node) || node is null)
        {
            throw new KeyNotFoundException($"Узел '{nodeId}' отсутствует в древе исследований.");
        }

        return node;
    }

    /// <summary>Возвращает узлы указанной ветки в порядке каталога.</summary>
    /// <param name="branch">Ветка древа.</param>
    /// <returns>Неизменяемый список узлов ветки.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если ветка не определена.</exception>
    public static IReadOnlyList<TheoryTechNode> InBranch(TheoryBranch branch)
    {
        if (!Enum.IsDefined(typeof(TheoryBranch), branch))
        {
            throw new ArgumentOutOfRangeException(nameof(branch), branch, "Неизвестная ветка древа.");
        }

        var result = new List<TheoryTechNode>();
        foreach (TheoryTechNode node in Entries)
        {
            if (node.Branch == branch)
            {
                result.Add(node);
            }
        }

        return result;
    }

    /// <summary>Проверяет возможность разблокировки узла без изменения прогресса.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="progress">Текущий прогресс.</param>
    /// <param name="budget">Доступный бюджет.</param>
    /// <returns>Результат проверки; при успехе содержит остаток бюджета и будущие эффекты.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> или <paramref name="progress"/> равны <see langword="null"/>.</exception>
    public static TheoryUnlockResult Evaluate(string nodeId, TheoryProgress progress, TheoryBudget budget)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        ArgumentNullException.ThrowIfNull(progress);

        TheoryTechNode? node = Find(nodeId);
        if (node is null)
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.UnknownNode, nodeId, budget);
        }

        if (progress.IsUnlocked(node.Id))
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.AlreadyUnlocked, node.Id, budget, node.Risk);
        }

        foreach (string prerequisite in node.Prerequisites)
        {
            if (!progress.IsUnlocked(prerequisite))
            {
                return TheoryUnlockResult.Denied(TheoryUnlockFailure.PrerequisiteMissing, node.Id, budget, node.Risk);
            }
        }

        if (progress.UnderstandingOf(node.TheoryId) < node.RequiredUnderstanding)
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.UnderstandingTooLow, node.Id, budget, node.Risk);
        }

        if (budget.Credits < node.Cost.Credits)
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.InsufficientCredits, node.Id, budget, node.Risk);
        }

        if (budget.DataPoints < node.Cost.DataPoints)
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.InsufficientData, node.Id, budget, node.Risk);
        }

        if (budget.Artifacts < node.Cost.Artifacts)
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.InsufficientArtifacts, node.Id, budget, node.Risk);
        }

        if (budget.GameSeconds < node.Cost.GameSeconds)
        {
            return TheoryUnlockResult.Denied(TheoryUnlockFailure.InsufficientTime, node.Id, budget, node.Risk);
        }

        return TheoryUnlockResult.Unlocked(
            node.Id,
            progress.Effects | node.Effects,
            budget.Spend(node.Cost),
            accidentTriggered: false,
            node.Risk);
    }

    /// <summary>Пытается разблокировать узел и при успехе меняет прогресс.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="progress">Прогресс, который будет изменён при успехе.</param>
    /// <param name="budget">Доступный бюджет.</param>
    /// <param name="attemptIndex">Номер попытки для детерминированной аварии.</param>
    /// <returns>Результат разблокировки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> или <paramref name="progress"/> равны <see langword="null"/>.</exception>
    public static TheoryUnlockResult TryUnlock(
        string nodeId,
        TheoryProgress progress,
        TheoryBudget budget,
        int attemptIndex = 0)
    {
        TheoryUnlockResult check = Evaluate(nodeId, progress, budget);
        if (!check.Success)
        {
            return check;
        }

        TheoryTechNode node = Get(nodeId);
        bool accident = TheoryHash.Roll(node.Id + ":accident", attemptIndex, node.AccidentChance);
        progress.ApplyUnlock(node);
        return TheoryUnlockResult.Unlocked(
            node.Id,
            progress.Effects,
            check.RemainingBudget,
            accident,
            node.Risk);
    }

    /// <summary>Собирает эффекты набора узлов, игнорируя неизвестные идентификаторы.</summary>
    /// <param name="nodeIds">Идентификаторы узлов.</param>
    /// <returns>Объединение эффектов известных узлов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeIds"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если коллекция содержит <see langword="null"/>.</exception>
    public static TheoryEffectFlags EffectsOf(IEnumerable<string> nodeIds)
    {
        ArgumentNullException.ThrowIfNull(nodeIds);
        TheoryEffectFlags effects = TheoryEffectFlags.None;
        foreach (string nodeId in nodeIds)
        {
            if (nodeId is null)
            {
                throw new ArgumentException("Коллекция узлов содержит null.", nameof(nodeIds));
            }

            if (Index.TryGetValue(nodeId, out TheoryTechNode? node))
            {
                effects |= node.Effects;
            }
        }

        return effects;
    }

    private static ReadOnlyDictionary<string, TheoryTechNode> BuildIndex()
    {
        var map = new Dictionary<string, TheoryTechNode>(StringComparer.Ordinal);
        foreach (TheoryTechNode node in Entries)
        {
            if (!map.TryAdd(node.Id, node))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор узла: {node.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, TheoryTechNode>(map);
    }

    private static TheoryTechNode[] BuildRoots()
    {
        var roots = new List<TheoryTechNode>();
        foreach (TheoryTechNode node in Entries)
        {
            if (!node.HasPrerequisites)
            {
                roots.Add(node);
            }
        }

        return roots.ToArray();
    }

    private static partial TheoryTechNode[] BuildAll();
}