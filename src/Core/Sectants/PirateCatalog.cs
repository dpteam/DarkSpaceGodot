using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Описание пиратской активности.</summary>
public sealed class PirateActivityDefinition
{
    /// <summary>Создаёт описание активности.</summary>
    public PirateActivityDefinition(
        PirateActivityKind kind,
        string name,
        int relationDelta,
        int minCredits,
        int maxCredits,
        int minSpice,
        int maxSpice,
        int artifactChancePermille,
        int minSettlementDamage,
        int maxSettlementDamage,
        int tradeImpactPermille,
        int wantedRiskDelta)
    {
        Kind = kind;
        Name = name ?? string.Empty;
        RelationDelta = relationDelta;
        MinCredits = minCredits;
        MaxCredits = maxCredits;
        MinSpice = minSpice;
        MaxSpice = maxSpice;
        ArtifactChancePermille = artifactChancePermille;
        MinSettlementDamage = minSettlementDamage;
        MaxSettlementDamage = maxSettlementDamage;
        TradeImpactPermille = tradeImpactPermille;
        WantedRiskDelta = wantedRiskDelta;
    }

    /// <summary>Тип активности.</summary>
    public PirateActivityKind Kind { get; }

    /// <summary>Название для журнала.</summary>
    public string Name { get; }

    /// <summary>Изменение отношений с фракциями.</summary>
    public int RelationDelta { get; }

    /// <summary>Минимум украденных кредитов.</summary>
    public int MinCredits { get; }

    /// <summary>Максимум украденных кредитов.</summary>
    public int MaxCredits { get; }

    /// <summary>Минимум украденной пряности.</summary>
    public int MinSpice { get; }

    /// <summary>Максимум украденной пряности.</summary>
    public int MaxSpice { get; }

    /// <summary>Шанс украсть артефакт в permille.</summary>
    public int ArtifactChancePermille { get; }

    /// <summary>Минимальный урон поселению.</summary>
    public int MinSettlementDamage { get; }

    /// <summary>Максимальный урон поселению.</summary>
    public int MaxSettlementDamage { get; }

    /// <summary>Влияние на торговлю в permille.</summary>
    public int TradeImpactPermille { get; }

    /// <summary>Прибавка к риску розыска.</summary>
    public int WantedRiskDelta { get; }
}

/// <summary>
/// Каталог пиратских остатков: правила «нельзя уничтожить/заключить союз», активности,
/// чёрные рынки и миграция.
/// </summary>
public static class PirateCatalog
{
    /// <summary>Пиратов нельзя полностью уничтожить.</summary>
    public const bool CanBeDestroyed = false;

    /// <summary>С пиратами нельзя заключить союз.</summary>
    public const bool CanAlly = false;

    /// <summary>Базовое отношение пиратов ко всем.</summary>
    public const int HostilityBaseline = -300;

    /// <summary>Подпись чёрного рынка.</summary>
    public const string BlackMarketLabel = "Чёрный рынок";

    private static readonly PirateActivityDefinition[] Definitions =
    {
        new(PirateActivityKind.RaidSettlement, "Мародёрство поселения", -15, 200, 800, 0, 0, 0, 10, 40, -80, 1),
        new(PirateActivityKind.RaidResources, "Грабёж ресурсов", -10, 100, 500, 0, 0, 0, 0, 0, -40, 0),
        new(PirateActivityKind.RaidSpice, "Грабёж пряности", -12, 0, 0, 5, 20, 0, 0, 0, -30, 0),
        new(PirateActivityKind.RaidArtifact, "Грабёж артефактов", -18, 0, 0, 0, 0, 600, 0, 0, -20, 1),
        new(PirateActivityKind.BlackMarketTrade, "Сделка на чёрном рынке", 0, 0, 0, 0, 0, 0, 0, 0, 30, 1),
        new(PirateActivityKind.Migration, "Миграция базы", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        new(PirateActivityKind.Respawn, "Респавн флота", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
    };

    private static readonly Dictionary<PirateActivityKind, PirateActivityDefinition> ByKind = BuildIndex();

    /// <summary>Все активности каталога в порядке enum.</summary>
    public static IReadOnlyList<PirateActivityDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Возвращает описание активности или <see langword="null"/>.</summary>
    public static PirateActivityDefinition? Find(PirateActivityKind kind)
        => ByKind.TryGetValue(kind, out PirateActivityDefinition? def) ? def : null;

    /// <summary>Возвращает описание активности или бросает исключение.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если активность неизвестна.</exception>
    public static PirateActivityDefinition Get(PirateActivityKind kind)
        => Find(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестная активность.");

    /// <summary>Проверяет каталог на полноту и корректные диапазоны.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var kinds = new HashSet<PirateActivityKind>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            PirateActivityDefinition def = Definitions[i];
            if (!kinds.Add(def.Kind))
            {
                error = $"Дубликат пиратской активности: {def.Kind}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Name))
            {
                error = $"Пустое название пиратской активности: {def.Kind}.";
                return false;
            }

            if (def.MinCredits < 0 || def.MaxCredits < def.MinCredits
                || def.MinSpice < 0 || def.MaxSpice < def.MinSpice
                || def.MinSettlementDamage < 0 || def.MaxSettlementDamage < def.MinSettlementDamage)
            {
                error = $"Неверные диапазоны пиратской активности: {def.Kind}.";
                return false;
            }

            if (def.ArtifactChancePermille < 0 || def.ArtifactChancePermille > 1000)
            {
                error = $"Неверный шанс артефакта: {def.Kind}.";
                return false;
            }
        }

        for (int i = 0; i <= (int)PirateActivityKind.Respawn; i++)
        {
            if (!kinds.Contains((PirateActivityKind)i))
            {
                error = $"В каталоге нет пиратской активности: {(PirateActivityKind)i}.";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static Dictionary<PirateActivityKind, PirateActivityDefinition> BuildIndex()
    {
        var index = new Dictionary<PirateActivityKind, PirateActivityDefinition>(Definitions.Length);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Kind] = Definitions[i];
        }

        return index;
    }
}