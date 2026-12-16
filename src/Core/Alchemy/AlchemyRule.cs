using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Правило сочетания двух первоэлементов: <c>A + B → C</c> с условиями, риском и побочными эффектами.
/// </summary>
/// <remarks>
/// Правило — чистые данные. Оно не выполняется само по себе: движок <see cref="AlchemyEngine"/>
/// проверяет условия окружения и делает детерминированный бросок. Пара <see cref="First"/> и
/// <see cref="Second"/> неупорядочена: <see cref="MatchesPair"/> принимает любой порядок аргументов.
/// </remarks>
public sealed record AlchemyRule
{
    /// <summary>Стабильный строковый идентификатор правила.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Русское название правила.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Первая стихия-реагент.</summary>
    public AlchemyElement First { get; init; }

    /// <summary>Вторая стихия-реагент.</summary>
    public AlchemyElement Second { get; init; }

    /// <summary>Стихия-результат.</summary>
    public AlchemyElement Output { get; init; }

    /// <summary>Алхимическая школа правила.</summary>
    public AlchemySchool School { get; init; }

    /// <summary>Минимальная температура, К.</summary>
    public double MinTemperatureK { get; init; }

    /// <summary>Максимальная температура, К; <see cref="double.PositiveInfinity"/> — без верхней границы.</summary>
    public double MaxTemperatureK { get; init; } = double.PositiveInfinity;

    /// <summary>Минимальное давление, кПа.</summary>
    public double MinPressureKPa { get; init; }

    /// <summary>Обязательный катализатор; <see langword="null"/> — катализатор не требуется.</summary>
    public string? CatalystId { get; init; }

    /// <summary>Минимальная энергия опыта 0..1.</summary>
    public double MinEnergy01 { get; init; }

    /// <summary>Минимальная чистота реагентов 0..1.</summary>
    public double MinPurity01 { get; init; }

    /// <summary>Базовый шанс успеха 0..1.</summary>
    public double BaseSuccessChance01 { get; init; }

    /// <summary>Базовый риск побочного эффекта 0..1.</summary>
    public double Risk01 { get; init; }

    /// <summary>Базовый риск взрыва 0..1.</summary>
    public double ExplosionRisk01 { get; init; }

    /// <summary>Поправка к качеству результата.</summary>
    public double QualityBonus { get; init; }

    /// <summary>Сдвиг редкости результата (от −1 до +2).</summary>
    public int RarityShift { get; init; }

    /// <summary>Идентификаторы побочных эффектов, которые могут сработать.</summary>
    public IReadOnlyList<string> SideEffectIds { get; init; } = Array.Empty<string>();

    /// <summary>Есть ли конечная верхняя граница температуры.</summary>
    public bool HasFiniteTemperatureRange => double.IsFinite(MaxTemperatureK);

    /// <summary>Проверяет, что правило описывает именно эту пару стихий (порядок не важен).</summary>
    /// <param name="first">Первая стихия.</param>
    /// <param name="second">Вторая стихия.</param>
    public bool MatchesPair(AlchemyElement first, AlchemyElement second)
        => (First == first && Second == second) || (First == second && Second == first);

    /// <summary>Возвращает копию правила с заменёнными входными стихиями.</summary>
    /// <param name="first">Первая стихия.</param>
    /// <param name="second">Вторая стихия.</param>
    public AlchemyRule WithPair(AlchemyElement first, AlchemyElement second)
        => this with { First = first, Second = second };
}