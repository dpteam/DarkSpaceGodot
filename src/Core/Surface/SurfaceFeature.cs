using System.Collections.Generic;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Surface;

/// <summary>Крупный объект на посадочном участке: руина или поселение.</summary>
public enum SurfaceFeatureKind
{
    /// <summary>Руина, шахта, кратер, обломки, маяк, храм, лаборатория, аванпост или хранилище.</summary>
    Ruin = 0,

    /// <summary>Поселение местных: племя, город, купол, мегаполис или руины поселения.</summary>
    Settlement = 1,
}

/// <summary>Локальный статус осмотра крупного объекта (не пишется в снимок мира).</summary>
public enum SurfaceFeatureStatus
{
    /// <summary>Объект ещё не осматривали.</summary>
    Unexplored = 0,

    /// <summary>Объект осмотрен; у руин это значит, что лут ещё может остаться.</summary>
    Inspected = 1,

    /// <summary>Лут руины изъят.</summary>
    Looted = 2,

    /// <summary>С поселением установлен первый контакт.</summary>
    Contacted = 3,
}

/// <summary>
/// Детерминированный крупный объект в локальных метрах посадочного участка: руина или поселение.
/// </summary>
/// <remarks>
/// <para>
/// Создаётся <see cref="SurfaceSettlementPlanner"/> из каталогов <see cref="StructureCatalog"/> и
/// <see cref="SettlementCatalog"/> и хранится в <see cref="SurfaceLayout.Features"/>. Координаты
/// локальные: площадка и корабль в начале координат, X — вправо, Z — назад. Высота рельефа
/// фиксируется в <see cref="GroundHeightMeters"/> и не меняет существующие шесть точек участка.
/// </para>
/// <para>
/// Запись неизменяемая: состояние осмотра и репутация живут в <see cref="SurfaceFeatureSession"/>,
/// поэтому снимок мира, digest и golden не затрагиваются.
/// </para>
/// </remarks>
public sealed record SurfaceFeature
{
    /// <summary>Стабильный идентификатор на участке (например, <c>ruin-0</c>).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Вид объекта: руина или поселение.</summary>
    public SurfaceFeatureKind Kind { get; init; }

    /// <summary>Идентификатор типа из каталога (<c>frozen_ruin</c>, <c>tribal_camp</c> и т.п.).</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Отображаемое название типа («Заледеневшая руина», «Племя»).</summary>
    public string TypeTitle { get; init; } = string.Empty;

    /// <summary>Локальная координата X, метры.</summary>
    public double X { get; init; }

    /// <summary>Локальная координата Z, метры.</summary>
    public double Z { get; init; }

    /// <summary>Высота рельефа в точке объекта, метры от уровня площадки.</summary>
    public double GroundHeightMeters { get; init; }

    /// <summary>Радиус взаимодействия вокруг объекта, метры.</summary>
    public double InteractRadius { get; init; } = 4.0;

    /// <summary>Радиус коллизии в плане, метры (0 — без коллизии).</summary>
    public double CollisionRadius { get; init; } = 2.4;

    /// <summary>Радиус низкополигональной застройки на сцене, метры.</summary>
    public double FootprintMeters { get; init; } = 5.0;

    /// <summary>Высота постройки для подписи и маркера, метры.</summary>
    public double HeightMeters { get; init; } = 4.0;

    /// <summary>Высота маркера над землёй, метры.</summary>
    public double MarkerHeightMeters { get; init; } = 5.0;

    /// <summary>Детерминированный номер варианта компоновки (0–6).</summary>
    public int VisualVariant { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Данные руины/структуры из каталога; <see langword="null"/> для поселения.</summary>
    public StructureInstance? Structure { get; init; }

    /// <summary>Данные поселения из каталога; <see langword="null"/> для руины.</summary>
    public SettlementInstance? Settlement { get; init; }

    /// <summary>Это поселение, а не руина.</summary>
    public bool IsSettlement => Kind == SurfaceFeatureKind.Settlement;

    /// <summary>Это руина/структура, а не поселение.</summary>
    public bool IsRuin => Kind == SurfaceFeatureKind.Ruin;

    /// <summary>Имя объекта из каталога.</summary>
    public string Title => Structure?.Name ?? Settlement?.Name ?? "Объект";

    /// <summary>Короткое описание внешнего вида.</summary>
    public string Description => Structure?.Description ?? Settlement?.Description ?? string.Empty;

    /// <summary>Локальная история места (для руин) или пустая строка.</summary>
    public string Story => Structure?.Story ?? string.Empty;

    /// <summary>Текст лута/предупреждения из каталога.</summary>
    public string LootText => Structure?.LootText ?? string.Empty;

    /// <summary>У руины есть не изъятый лут.</summary>
    public bool HasLoot => Structure is { HasLoot: true };

    /// <summary>Идентификатор предмета лута (<c>ItemDefs</c>); 0 — предмета нет.</summary>
    public int LootItemId => Structure?.LootItemId ?? 0;

    /// <summary>Количество единиц лута.</summary>
    public int LootQuantity => Structure?.LootQuantity ?? 0;

    /// <summary>Исследовательская ценность руины 0..100.</summary>
    public int ResearchValue => Structure?.ResearchValue ?? 0;

    /// <summary>Заготовленные реплики местных; для руин пустой список.</summary>
    public IReadOnlyList<SettlementReactionLine> ReactionLines => Settlement?.ReactionLines ?? [];

    /// <summary>Тип реакции местных; для руин <see langword="null"/>.</summary>
    public SettlementReactionKind? ReactionKind => Settlement?.ReactionKind;

    /// <summary>Отношение местных к игроку; для руин <see langword="null"/>.</summary>
    public SettlementDisposition? Disposition => Settlement?.Disposition;

    /// <summary>Подсказка изменения репутации при первом контакте (−1000…+1000).</summary>
    public int ReputationDeltaHint => Settlement?.ReputationDeltaHint ?? 0;

    /// <summary>Короткая подсказка действия без клавиши.</summary>
    public string Prompt => IsSettlement
        ? "выйти на контакт"
        : HasLoot
            ? "осмотреть и обыскать руины"
            : "осмотреть руины";

    /// <summary>Подпись маркера: тип и имя объекта.</summary>
    public string MarkerLabel => TypeTitle + " · " + Title;
}