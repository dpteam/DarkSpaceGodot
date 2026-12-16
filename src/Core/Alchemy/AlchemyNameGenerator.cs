using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Генератор русских имён процедурных ресурсов из двух стихий и агрегатного состояния.
/// </summary>
/// <remarks>
/// <para>
/// Имя строится по одному из трёх шаблонов: прилагательное + существительное
/// («Пламенный кристалл»), слитное сложение («Пламекристалл») или существительное + родительный
/// падеж второй стихии («Кристалл Пустоты»). Склонение задано таблицами, поэтому результат
/// не зависит от культуры, падежных движков и системного ГПСЧ.
/// </para>
/// <para>
/// Длина имени ограничена <see cref="AlchemyLimits.MaxNameLength"/>. Одинаковый сид и одинаковые
/// аргументы дают одинаковое имя; разные сиды в пределах пары/формы дают разные варианты.
/// </para>
/// </remarks>
public static class AlchemyNameGenerator
{
    private sealed record ElementNaming(
        string[] Masculine,
        string[] Feminine,
        string[] Neuter,
        string CompoundPrefix,
        string Genitive);

    private readonly record struct NounForm(string Noun, char Gender);

    private static readonly ElementNaming[] ElementNames =
    [
        new(["Ветряной", "Небесный"], ["Ветряная", "Небесная"], ["Ветряное", "Небесное"], "Ветро", "Воздуха"),
        new(["Земляной", "Каменный"], ["Земляная", "Каменная"], ["Земляное", "Каменное"], "Земле", "Земли"),
        new(["Пламенный", "Огненный"], ["Пламенная", "Огненная"], ["Пламенное", "Огненное"], "Пламе", "Огня"),
        new(["Водный", "Речной"], ["Водная", "Речная"], ["Водное", "Речное"], "Водо", "Воды"),
        new(["Эфирный", "Звёздный"], ["Эфирная", "Звёздная"], ["Эфирное", "Звёздное"], "Эфиро", "Эфира"),
        new(["Металлический", "Железный"], ["Металлическая", "Железная"], ["Металлическое", "Железное"], "Железо", "Металла"),
        new(["Древесный", "Лесной"], ["Древесная", "Лесная"], ["Древесное", "Лесное"], "Древо", "Дерева"),
        new(["Ледяной", "Морозный"], ["Ледяная", "Морозная"], ["Ледяное", "Морозное"], "Крио", "Льда"),
        new(["Солнечный", "Светлый"], ["Солнечная", "Светлая"], ["Солнечное", "Светлое"], "Свето", "Света"),
        new(["Пустотный", "Тёмный"], ["Пустотная", "Тёмная"], ["Пустотное", "Тёмное"], "Пустото", "Пустоты"),
        new(["Временной", "Древний"], ["Временная", "Древняя"], ["Временное", "Древнее"], "Хроно", "Времени"),
        new(["Грозовой", "Штормовой"], ["Грозовая", "Штормовая"], ["Грозовое", "Штормовое"], "Громо", "Молнии"),
    ];

    private static readonly NounForm[][] NounsByForm =
    [
        [new NounForm("пыль", 'f'), new NounForm("порошок", 'm'), new NounForm("пепел", 'm')],
        [new NounForm("кристалл", 'm'), new NounForm("самоцвет", 'm'), new NounForm("друза", 'f')],
        [new NounForm("тинктура", 'f'), new NounForm("влага", 'f'), new NounForm("раствор", 'm')],
        [new NounForm("газ", 'm'), new NounForm("дым", 'm'), new NounForm("испарение", 'n')],
        [new NounForm("смола", 'f'), new NounForm("бальзам", 'm'), new NounForm("камедь", 'f')],
        [new NounForm("слиток", 'm'), new NounForm("сплав", 'm'), new NounForm("болванка", 'f')],
        [new NounForm("эссенция", 'f'), new NounForm("сущность", 'f'), new NounForm("сердце", 'n')],
        [new NounForm("плазма", 'f'), new NounForm("вихрь", 'm'), new NounForm("разряд", 'm')],
    ];

    /// <summary>Количество шаблонов имени (для тестов и UI-подсказок).</summary>
    public const int PatternCount = 3;

    /// <summary>
    /// Генерирует имя ресурса детерминированно от сида имени.
    /// </summary>
    /// <param name="nameSeed">Сид имени (обычно производный от сида ресурса).</param>
    /// <param name="primary">Основная стихия: даёт прилагательное и слитную основу.</param>
    /// <param name="secondary">Вторая стихия: даёт родительный падеж.</param>
    /// <param name="form">Агрегатное состояние: задаёт существительное и род.</param>
    /// <exception cref="AlchemyException">Стихия или форма отсутствуют в каталоге.</exception>
    public static string Generate(
        ulong nameSeed,
        AlchemyElement primary,
        AlchemyElement secondary,
        AlchemyForm form)
    {
        int primaryIndex = (int)primary;
        int secondaryIndex = (int)secondary;
        int formIndex = (int)form;
        if (primaryIndex < 0 || primaryIndex >= ElementNames.Length)
        {
            throw new AlchemyException(
                AlchemyErrorCode.UnknownElement,
                $"Первоэлемент {primaryIndex} отсутствует в таблице имён.");
        }

        if (secondaryIndex < 0 || secondaryIndex >= ElementNames.Length)
        {
            throw new AlchemyException(
                AlchemyErrorCode.UnknownElement,
                $"Первоэлемент {secondaryIndex} отсутствует в таблице имён.");
        }

        if (formIndex < 0 || formIndex >= NounsByForm.Length)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                $"Агрегатное состояние {formIndex} отсутствует в таблице имён.");
        }

        ElementNaming primaryNaming = ElementNames[primaryIndex];
        ElementNaming secondaryNaming = ElementNames[secondaryIndex];
        NounForm noun = NounsByForm[formIndex][0];
        var random = new DeterministicRandom(nameSeed);
        int adjectiveVariant = random.NextInt(primaryNaming.Masculine.Length);
        int nounVariant = random.NextInt(NounsByForm[formIndex].Length);
        int pattern = random.NextInt(PatternCount);
        noun = NounsByForm[formIndex][nounVariant];

        string name = pattern switch
        {
            0 => string.Concat(Adjective(primaryNaming, noun.Gender, adjectiveVariant), " ", noun.Noun),
            1 => string.Concat(primaryNaming.CompoundPrefix, noun.Noun),
            _ => string.Concat(Capitalize(noun.Noun), " ", secondaryNaming.Genitive),
        };

        name = Capitalize(name);
        if (name.Length > AlchemyLimits.MaxNameLength)
        {
            name = name[..AlchemyLimits.MaxNameLength].TrimEnd();
        }

        return name;
    }

    private static string Adjective(ElementNaming naming, char gender, int variant)
        => gender switch
        {
            'f' => naming.Feminine[variant],
            'n' => naming.Neuter[variant],
            _ => naming.Masculine[variant],
        };

    private static string Capitalize(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}