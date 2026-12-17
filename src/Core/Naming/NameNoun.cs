namespace DarkSpace.Core.Naming;

/// <summary>
/// Головное существительное названия с грамматическим родом.
/// </summary>
/// <param name="Nominative">Форма именительного падежа (используется в начале названия).</param>
/// <param name="Gender">Род для согласования прилагательных.</param>
public readonly record struct NameNoun(string Nominative, GrammaticalGender Gender);
