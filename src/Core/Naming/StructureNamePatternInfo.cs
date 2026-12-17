using System;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Описание шаблона названия: строковый каркас, короткое русское имя и правило согласования.
/// </summary>
public sealed class StructureNamePatternInfo
{
    /// <summary>Создаёт описание шаблона.</summary>
    /// <param name="pattern">Идентификатор шаблона.</param>
    /// <param name="template">Каркас с слотами в фигурных скобках.</param>
    /// <param name="title">Короткое русское название шаблона для UI.</param>
    /// <param name="grammar">Краткое пояснение согласования слов.</param>
    /// <exception cref="ArgumentException">Если обязательная строка пуста.</exception>
    public StructureNamePatternInfo(StructureNamePattern pattern, string template, string title, string grammar)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            throw new ArgumentException("Каркас шаблона не должен быть пустым.", nameof(template));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название шаблона не должно быть пустым.", nameof(title));
        }

        if (string.IsNullOrWhiteSpace(grammar))
        {
            throw new ArgumentException("Правило согласования не должно быть пустым.", nameof(grammar));
        }

        Pattern = pattern;
        Template = template;
        Title = title;
        Grammar = grammar;
    }

    /// <summary>Идентификатор шаблона.</summary>
    public StructureNamePattern Pattern { get; }

    /// <summary>Каркас с слотами <c>{adj}</c>, <c>{noun}</c>, <c>{genitive}</c>, <c>{alias}</c>, <c>{number}</c>, <c>{dedication}</c>.</summary>
    public string Template { get; }

    /// <summary>Короткое русское название шаблона для панели и подсказок.</summary>
    public string Title { get; }

    /// <summary>Пояснение, как согласуются слова в шаблоне.</summary>
    public string Grammar { get; }
}
