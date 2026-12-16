namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Описание первоэлемента: идентификатор, имя, свойства и характеристики.
/// </summary>
/// <remarks>
/// Каталог неизменяем и одинаков для клиента и сервера. Плотность и температура — справочные
/// ориентиры «характерного» состояния стихии, а не физические константы вещества: настоящая
/// химия живёт в <c>DarkSpace.Core.Chemistry</c> и не смешивается с алхимией.
/// </remarks>
public sealed record ElementDef
{
    /// <summary>Идентификатор стихии.</summary>
    public AlchemyElement Element { get; init; }

    /// <summary>Стабильный строковый идентификатор (латиница, нижний регистр).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Русское отображаемое имя.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Короткий символ-руна для UI и JSON.</summary>
    public string Symbol { get; init; } = string.Empty;

    /// <summary>Характерная температура стихии, К.</summary>
    public double TemperatureK { get; init; }

    /// <summary>Характерная плотность стихии, кг/м³.</summary>
    public double DensityKgPerM3 { get; init; }

    /// <summary>Энергетическая насыщенность 0..1.</summary>
    public double Energy01 { get; init; }

    /// <summary>Чистота стихии 0..1.</summary>
    public double Purity01 { get; init; }

    /// <summary>Теги свойств стихии.</summary>
    public ElementTag Tags { get; init; }

    /// <summary>Цвет стихии в формате <c>#RRGGBB</c>.</summary>
    public string HexColor { get; init; } = "#FFFFFF";

    /// <summary>Лорное описание стихии.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>
/// Результат сочетания двух первоэлементов в таблице сродства.
/// </summary>
/// <param name="First">Первый элемент (меньший по значению перечисления).</param>
/// <param name="Second">Второй элемент (больший или равный).</param>
/// <param name="Result">Стихия-результат сочетания.</param>
/// <param name="Affinity01">Сила сродства 0..1: влияет на потенцию и ценность ресурса.</param>
/// <param name="IsExothermic">Сочетание выделяет тепло или свет.</param>
/// <param name="Note">Короткая заметка для документации и UI.</param>
public sealed record ElementCombination(
    AlchemyElement First,
    AlchemyElement Second,
    AlchemyElement Result,
    double Affinity01,
    bool IsExothermic,
    string Note);