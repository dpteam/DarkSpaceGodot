using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Числовая константа теории (только данные, без вычислений).</summary>
/// <param name="Symbol">Символ или короткое обозначение.</param>
/// <param name="Value">Значение в единицах <paramref name="Unit"/>.</param>
/// <param name="Unit">Единица измерения или слово «безразмерная».</param>
/// <param name="Note">Пояснение, откуда константа и как она упрощена.</param>
public sealed record TheoryConstant(string Symbol, double Value, string Unit, string Note);

/// <summary>Упрощённая формула теории для кодекса и путеводителя.</summary>
/// <param name="Name">Название формулы.</param>
/// <param name="Expression">Строковое выражение; не исполняется и не парсится.</param>
/// <param name="Note">Что формула описывает и где упрощена.</param>
/// <param name="Constants">Константы формулы; может быть пустым.</param>
public sealed record TheoryFormula(
    string Name,
    string Expression,
    string Note,
    IReadOnlyList<TheoryConstant> Constants)
{
    /// <summary>Пустой список констант для формул без чисел.</summary>
    public static IReadOnlyList<TheoryConstant> NoConstants { get; } = Array.Empty<TheoryConstant>();
}

/// <summary>Один уровень понимания теории: от 0 (не знаком) до максимума.</summary>
/// <param name="Level">Номер уровня, начиная с 0 без пропусков.</param>
/// <param name="Title">Короткое название уровня.</param>
/// <param name="Description">Что персонаж умеет на этом уровне.</param>
public sealed record TheoryUnderstandingLevel(int Level, string Title, string Description);

/// <summary>Статья кодекса/путеводителя по теории.</summary>
/// <param name="Id">Стабильный идентификатор статьи.</param>
/// <param name="Title">Заголовок статьи.</param>
/// <param name="Paragraphs">Абзацы статьи в порядке чтения.</param>
public sealed record TheoryArticle(string Id, string Title, IReadOnlyList<string> Paragraphs);

/// <summary>Определение теории струн/квантовой гравитации из кодекса.</summary>
/// <remarks>
/// <para>
/// Определение — неизменяемые данные: никакие поля не зависят от времени, культуры
/// или состояния мира. Уровни понимания идут подряд от 0 до
/// <see cref="MaxUnderstandingLevel"/>, пререквизиты ссылаются на другие теории каталога.
/// </para>
/// <para>
/// Формулы хранятся строками и константами: модуль ничего не вычисляет по ним и не
/// подставляет их в физику мира. Это сознательное упрощение Phase 0.
/// </para>
/// </remarks>
/// <param name="Id">Стабильный строковый идентификатор.</param>
/// <param name="Name">Русское название теории.</param>
/// <param name="Summary">Краткое описание для списка кодекса.</param>
/// <param name="PlainExplanation">Объяснение «по-простому» без формул.</param>
/// <param name="Branch">Ветка древа исследований.</param>
/// <param name="Depth">Глубина теории (1 — базовая, 5 — предельная).</param>
/// <param name="Complexity">Сложность изучения (1..5).</param>
/// <param name="Links">Связанные игровые объекты и системы.</param>
/// <param name="IsFoundational">Базовая теория, доступная без пререквизитов.</param>
/// <param name="Prerequisites">Идентификаторы теорий-пререквизитов.</param>
/// <param name="UnderstandingLevels">Уровни понимания 0..N.</param>
/// <param name="Observations">Наблюдения и эксперименты, поддерживающие теорию.</param>
/// <param name="Formulas">Упрощённые формулы и константы.</param>
/// <param name="LoreNotes">Лорные заметки Dark Space.</param>
/// <param name="Risks">Риски, ошибки и ограничения теории.</param>
/// <param name="Articles">Статьи для кодекса/путеводителя.</param>
public sealed record TheoryDefinition(
    string Id,
    string Name,
    string Summary,
    string PlainExplanation,
    TheoryBranch Branch,
    int Depth,
    int Complexity,
    TheoryLinkTarget Links,
    bool IsFoundational,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyList<TheoryUnderstandingLevel> UnderstandingLevels,
    IReadOnlyList<string> Observations,
    IReadOnlyList<TheoryFormula> Formulas,
    IReadOnlyList<string> LoreNotes,
    IReadOnlyList<string> Risks,
    IReadOnlyList<TheoryArticle> Articles)
{
    /// <summary>Максимальный уровень понимания теории.</summary>
    public int MaxUnderstandingLevel => Math.Max(0, UnderstandingLevels.Count - 1);

    /// <summary>Есть ли у теории пререквизиты.</summary>
    public bool HasPrerequisites => Prerequisites.Count > 0;

    /// <summary>Проверяет, связана ли теория с указанным объектом или системой.</summary>
    /// <param name="target">Проверяемая связь.</param>
    /// <returns><see langword="true"/>, если связь объявлена.</returns>
    public bool HasLink(TheoryLinkTarget target)
        => target != TheoryLinkTarget.None && (Links & target) == target;

    /// <summary>Ищет статью кодекса по идентификатору.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    /// <returns>Статья или <see langword="null"/>.</returns>
    public TheoryArticle? FindArticle(string articleId)
    {
        ArgumentNullException.ThrowIfNull(articleId);
        foreach (TheoryArticle article in Articles)
        {
            if (string.Equals(article.Id, articleId, StringComparison.Ordinal))
            {
                return article;
            }
        }

        return null;
    }
}