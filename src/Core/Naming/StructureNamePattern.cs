namespace DarkSpace.Core.Naming;

/// <summary>
/// Шаблон сочетания слов, по которому собрано название постройки.
/// </summary>
public enum StructureNamePattern
{
    /// <summary>Согласованное прилагательное + головное существительное: «Ржавая Станция».</summary>
    AdjectiveKind = 0,

    /// <summary>Головное существительное + родительный падеж: «Купол Забвения».</summary>
    KindOfGenitive = 1,

    /// <summary>Головное существительное + прозвище в кавычках: «Завод «Почти»».</summary>
    KindQuotedAlias = 2,

    /// <summary>Головное существительное + номер: «Станция №17».</summary>
    KindNumber = 3,

    /// <summary>Головное существительное + «имени …»: «Храм имени Уборщика».</summary>
    KindDedication = 4,

    /// <summary>Прилагательное + существительное + прозвище: «Ржавый Док «Почти»».</summary>
    AdjectiveKindQuotedAlias = 5,
}
