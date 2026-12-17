namespace DarkSpace.Core.Naming;

/// <summary>
/// Грамматический род головного существительного для согласования прилагательных.
/// </summary>
public enum GrammaticalGender
{
    /// <summary>Мужской род («ржавый купол»).</summary>
    Masculine = 0,

    /// <summary>Женский род («ржавая станция»).</summary>
    Feminine = 1,

    /// <summary>Средний род («ржавое кольцо»).</summary>
    Neuter = 2,

    /// <summary>Множественное число («древние руины»).</summary>
    Plural = 3,
}
