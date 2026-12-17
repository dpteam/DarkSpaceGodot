namespace DarkSpace.Core.Localization;

/// <summary>
/// Категории множественного числа CLDR, используемые правилами RU / EN / LT / PL.
/// </summary>
public enum PluralCategory
{
    /// <summary>Форма для одного предмета (1, 21, 31 в RU/LT; 1 в PL/EN).</summary>
    One = 0,

    /// <summary>Форма для нескольких предметов (2–4, 22–24 в RU; 2–4 в PL; 2–9, 22–29 в LT).</summary>
    Few = 1,

    /// <summary>Форма для множества (0, 5–20 в RU/PL; дробные в LT).</summary>
    Many = 2,

    /// <summary>Универсальная/остаточная форма; в EN единственная форма множественного числа.</summary>
    Other = 3,
}
