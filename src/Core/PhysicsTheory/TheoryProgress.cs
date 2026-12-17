using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Запись уровня понимания теории для сохранения и отображения.</summary>
/// <param name="TheoryId">Идентификатор теории.</param>
/// <param name="Level">Текущий уровень понимания.</param>
public sealed record TheoryUnderstandingEntry(string TheoryId, int Level);

/// <summary>Прогресс изучения теорий и разблокировки узлов древа.</summary>
/// <remarks>
/// <para>
/// Прогресс хранит только понимание теорий и идентификаторы разблокированных узлов. Эффекты
/// не сохраняются отдельно: они пересчитываются из узлов, поэтому подделанный JSON не может
/// выдать «Взлом физики» без разблокированного узла.
/// </para>
/// <para>
/// Все операции детерминированы и не используют случайность, время или культуру.
/// </para>
/// </remarks>
public sealed class TheoryProgress
{
    private readonly Dictionary<string, int> _understanding = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _unlockedNodes = new(StringComparer.Ordinal);
    private TheoryEffectFlags _effects;

    /// <summary>Создаёт пустой прогресс: все теории на уровне 0, узлы закрыты.</summary>
    public TheoryProgress()
    {
    }

    /// <summary>Уровни понимания теорий, отсортированные по идентификатору.</summary>
    public IReadOnlyList<TheoryUnderstandingEntry> Understanding
    {
        get
        {
            var result = new List<TheoryUnderstandingEntry>(_understanding.Count);
            foreach (KeyValuePair<string, int> pair in _understanding)
            {
                result.Add(new TheoryUnderstandingEntry(pair.Key, pair.Value));
            }

            result.Sort(static (left, right) => string.CompareOrdinal(left.TheoryId, right.TheoryId));
            return result;
        }
    }

    /// <summary>Разблокированные узлы в стабильном порядке (ordinal).</summary>
    public IReadOnlyList<string> UnlockedNodes => _unlockedNodes.Count == 0
        ? Array.Empty<string>()
        : new List<string>(_unlockedNodes).ToArray();

    /// <summary>Суммарные эффекты разблокированных узлов.</summary>
    public TheoryEffectFlags Effects => _effects;

    /// <summary>Число разблокированных узлов.</summary>
    public int UnlockedCount => _unlockedNodes.Count;

    /// <summary>Возвращает уровень понимания теории; неизвестная теория — 0.</summary>
    /// <param name="theoryId">Идентификатор теории.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="theoryId"/> равен <see langword="null"/>.</exception>
    public int UnderstandingOf(string theoryId)
    {
        ArgumentNullException.ThrowIfNull(theoryId);
        return _understanding.TryGetValue(theoryId, out int level) ? level : 0;
    }

    /// <summary>Повышает понимание теории с клампом на максимум каталога.</summary>
    /// <param name="theoryId">Идентификатор теории.</param>
    /// <param name="levels">Сколько уровней добавить; неположительное значение ничего не меняет.</param>
    /// <returns>Новый уровень понимания.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="theoryId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если теория отсутствует в каталоге.</exception>
    public int Study(string theoryId, int levels = 1)
    {
        ArgumentNullException.ThrowIfNull(theoryId);
        TheoryDefinition definition = TheoryCatalog.Get(theoryId);
        int current = UnderstandingOf(theoryId);
        if (levels <= 0)
        {
            return current;
        }

        int next = Math.Min(definition.MaxUnderstandingLevel, current + levels);
        if (next > 0)
        {
            _understanding[theoryId] = next;
        }

        return next;
    }

    /// <summary>Разблокирован ли узел древа.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    public bool IsUnlocked(string nodeId)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        return _unlockedNodes.Contains(nodeId);
    }

    /// <summary>Открыт ли указанный эффект хотя бы одним узлом.</summary>
    /// <param name="flag">Проверяемый флаг.</param>
    /// <returns><see langword="true"/>, если эффект доступен.</returns>
    public bool HasEffect(TheoryEffectFlags flag)
        => flag != TheoryEffectFlags.None && (_effects & flag) == flag;

    /// <summary>Восстанавливает уровень понимания из сохранения с клампом.</summary>
    /// <param name="theoryId">Идентификатор теории.</param>
    /// <param name="level">Сохранённый уровень.</param>
    /// <exception cref="KeyNotFoundException">Если теория отсутствует в каталоге.</exception>
    internal void RestoreUnderstanding(string theoryId, int level)
    {
        TheoryDefinition definition = TheoryCatalog.Get(theoryId);
        int clamped = Math.Clamp(level, 0, definition.MaxUnderstandingLevel);
        if (clamped > 0)
        {
            _understanding[theoryId] = clamped;
        }
    }

    /// <summary>Восстанавливает разблокированный узел из сохранения.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <exception cref="KeyNotFoundException">Если узел отсутствует в древе.</exception>
    internal void RestoreNode(string nodeId)
    {
        TheoryTechNode node = TheoryTree.Get(nodeId);
        if (_unlockedNodes.Add(node.Id))
        {
            _effects |= node.Effects;
        }
    }

    /// <summary>Применяет разблокировку узла после успешной проверки древа.</summary>
    /// <param name="node">Узел древа.</param>
    internal void ApplyUnlock(TheoryTechNode node)
    {
        if (_unlockedNodes.Add(node.Id))
        {
            _effects |= node.Effects;
        }
    }
}