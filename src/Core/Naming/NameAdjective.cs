using System;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Прилагательное с формами для всех родов и множественного числа.
/// </summary>
/// <remarks>
/// Генератор выбирает форму строго по роду головного существительного, поэтому согласование
/// не зависит от порядка слов и не требует внешних таблиц словоформ.
/// </remarks>
public readonly record struct NameAdjective
{
    /// <summary>Создаёт прилагательное с четырьмя формами.</summary>
    /// <param name="masculine">Форма мужского рода.</param>
    /// <param name="feminine">Форма женского рода.</param>
    /// <param name="neuter">Форма среднего рода.</param>
    /// <param name="plural">Форма множественного числа.</param>
    /// <exception cref="ArgumentException">Если хотя бы одна форма пуста.</exception>
    public NameAdjective(string masculine, string feminine, string neuter, string plural)
    {
        Require(masculine, nameof(masculine));
        Require(feminine, nameof(feminine));
        Require(neuter, nameof(neuter));
        Require(plural, nameof(plural));
        Masculine = masculine;
        Feminine = feminine;
        Neuter = neuter;
        Plural = plural;
    }

    /// <summary>Форма мужского рода.</summary>
    public string Masculine { get; }

    /// <summary>Форма женского рода.</summary>
    public string Feminine { get; }

    /// <summary>Форма среднего рода.</summary>
    public string Neuter { get; }

    /// <summary>Форма множественного числа.</summary>
    public string Plural { get; }

    /// <summary>Возвращает форму, согласованную с указанным родом.</summary>
    /// <param name="gender">Род головного существительного.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если род неизвестен.</exception>
    public string Form(GrammaticalGender gender) => gender switch
    {
        GrammaticalGender.Masculine => Masculine,
        GrammaticalGender.Feminine => Feminine,
        GrammaticalGender.Neuter => Neuter,
        GrammaticalGender.Plural => Plural,
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, "Неизвестный грамматический род."),
    };

    private static void Require(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Форма прилагательного не должна быть пустой.", parameterName);
        }
    }
}
