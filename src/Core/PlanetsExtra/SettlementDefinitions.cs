using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Описание типа поселения из каталога.</summary>
public sealed record SettlementKindDefinition
{
    /// <summary>Стабильный идентификатор (латиница, snake_case).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое имя типа.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Тип поселения.</summary>
    public SettlementKind Kind { get; init; }

    /// <summary>Совместимые биомы; пустой список — любой подходящий по флагам.</summary>
    public IReadOnlyList<PlanetType> CompatibleBiomes { get; init; } = [];

    /// <summary>Нужна ли на планете жизнь (для примитивных и современных городов).</summary>
    public bool RequiresLife { get; init; }

    /// <summary>Только для газового гиганта (летающие города).</summary>
    public bool RequiresGasGiant { get; init; }

    /// <summary>Только при наличии пояса астероидов в системе.</summary>
    public bool RequiresAsteroidBelt { get; init; }

    /// <summary>Поселение не на поверхности (орбитальная/астероидная колония).</summary>
    public bool IsOrbital { get; init; }

    /// <summary>Руины покинутого поселения (население 0).</summary>
    public bool IsRuin { get; init; }

    /// <summary>Минимальный технологический уровень.</summary>
    public SettlementTechLevel MinTechLevel { get; init; }

    /// <summary>Максимальный технологический уровень.</summary>
    public SettlementTechLevel MaxTechLevel { get; init; }

    /// <summary>Минимальное население по типу.</summary>
    public long MinPopulation { get; init; }

    /// <summary>Максимальное население по типу.</summary>
    public long MaxPopulation { get; init; }

    /// <summary>Допустимые культуры.</summary>
    public IReadOnlyList<SettlementCulture> Cultures { get; init; } = [];

    /// <summary>Относительный вес при выборе типа.</summary>
    public int Weight { get; init; } = 1;

    /// <summary>Шаблоны имени; <c>{0}</c> заменяется процедурным обозначением.</summary>
    public IReadOnlyList<string> NamePatterns { get; init; } = [];

    /// <summary>Описания поселения.</summary>
    public IReadOnlyList<string> Descriptions { get; init; } = [];
}

/// <summary>Реплика местного жителя (данные диалога).</summary>
public sealed record SettlementReactionLine
{
    /// <summary>Роль говорящего (например, «вождь», «патрульный»).</summary>
    public string SpeakerRole { get; init; } = string.Empty;

    /// <summary>Тон реплики.</summary>
    public DialogueTone Tone { get; init; }

    /// <summary>
    /// Текст реплики; <c>{0}</c> заменяется названием локальной соцсети, <c>{1}</c> — именем поселения.
    /// </summary>
    public string Text { get; init; } = string.Empty;
}

/// <summary>Описание реакции местных (тип, отношение, реплики).</summary>
public sealed record SettlementReactionDefinition
{
    /// <summary>Тип реакции.</summary>
    public SettlementReactionKind Kind { get; init; }

    /// <summary>Базовое отношение к игроку.</summary>
    public SettlementDisposition Disposition { get; init; }

    /// <summary>Подсказка изменения репутации при первом контакте (−1000…+1000).</summary>
    public int ReputationDeltaHint { get; init; }

    /// <summary>Варианты реплик (2–4 на тип).</summary>
    public IReadOnlyList<SettlementReactionLine> Lines { get; init; } = [];
}