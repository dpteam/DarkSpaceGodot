using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Получатель подарка: поселение, племя, колония или NPC с уровнем развития, культурой,
/// религией, биомом, атмосферой, настроением, репутацией и щедростью.
/// </summary>
/// <remarks>
/// Запись неизменяемая и не зависит от <see cref="SettlementInstance"/> после создания: поля можно
/// взять из поселения через <see cref="FromSettlement"/> или задать напрямую (например, для NPC).
/// Все числовые поля клампятся в <see cref="Clamped"/>.
/// </remarks>
public sealed record GiftRecipient
{
    /// <summary>Стабильный идентификатор получателя (для поселения — <see cref="SettlementInstance.Id"/>).</summary>
    public ulong RecipientId { get; init; }

    /// <summary>Отображаемое имя получателя.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Тип поселения.</summary>
    public SettlementKind Kind { get; init; }

    /// <summary>Технологический уровень.</summary>
    public SettlementTechLevel TechLevel { get; init; }

    /// <summary>Культурный уклад.</summary>
    public SettlementCulture Culture { get; init; }

    /// <summary>Тип экономики.</summary>
    public EconomyType Economy { get; init; }

    /// <summary>Биом планеты.</summary>
    public PlanetType Biome { get; init; }

    /// <summary>Тип атмосферы (по умолчанию выводится из биома).</summary>
    public GiftAtmosphere Atmosphere { get; init; }

    /// <summary>Религия или культ.</summary>
    public GiftReligion Religion { get; init; }

    /// <summary>Базовое отношение местных.</summary>
    public SettlementDisposition Disposition { get; init; }

    /// <summary>Тип реакции местных.</summary>
    public SettlementReactionKind ReactionKind { get; init; }

    /// <summary>Руины или покинутое поселение (дары некому принимать).</summary>
    public bool IsRuin { get; init; }

    /// <summary>Орбитальная или астероидная колония.</summary>
    public bool IsOrbital { get; init; }

    /// <summary>Название локальной соцсети (для СМИ-данных; может быть пустым).</summary>
    public string SocialNetworkName { get; init; } = string.Empty;

    /// <summary>Текущая репутация у получателя, промилле (−1000…+1000).</summary>
    public int ReputationPermille { get; init; }

    /// <summary>Текущее настроение получателя, промилле (−1000…+1000).</summary>
    public int MoodPermille { get; init; }

    /// <summary>Щедрость получателя, промилле (0…1000).</summary>
    public int GenerosityPermille { get; init; } = 500;

    /// <summary>Технологическая полоса получателя.</summary>
    public GiftTechBand TechBand => GiftCatalog.TechBandFor(TechLevel);

    /// <summary>Речевой стиль получателя для шаблонов реакций.</summary>
    public GiftReactionStyle ReactionStyle => GiftCatalog.ReactionStyleFor(this);

    /// <summary>Воинственный ли уклад (касты, военная экономика, боевая тревога).</summary>
    public bool IsWarlike
        => Economy == EconomyType.Military
        || Culture == SettlementCulture.Caste
        || ReactionKind == SettlementReactionKind.MilitaryAlarm;

    /// <summary>Возвращает копию с прижатыми к допустимым пределам полями.</summary>
    public GiftRecipient Clamped()
    {
        return this with
        {
            Name = GiftItem.NormalizeText(Name, 120),
            SocialNetworkName = GiftItem.NormalizeText(SocialNetworkName, 120),
            Kind = Enum.IsDefined(Kind) ? Kind : SettlementKind.Tribal,
            TechLevel = Enum.IsDefined(TechLevel) ? TechLevel : SettlementTechLevel.Stone,
            Culture = Enum.IsDefined(Culture) ? Culture : SettlementCulture.Clan,
            Economy = Enum.IsDefined(Economy) ? Economy : EconomyType.Agricultural,
            Biome = Enum.IsDefined(Biome) ? Biome : PlanetType.Rocky,
            Atmosphere = Enum.IsDefined(Atmosphere) ? Atmosphere : GiftAtmosphere.Thin,
            Religion = Enum.IsDefined(Religion) ? Religion : GiftReligion.None,
            Disposition = Enum.IsDefined(Disposition) ? Disposition : SettlementDisposition.Wary,
            ReactionKind = Enum.IsDefined(ReactionKind) ? ReactionKind : SettlementReactionKind.Primitives,
            ReputationPermille = Math.Clamp(ReputationPermille, -1000, 1000),
            MoodPermille = Math.Clamp(MoodPermille, -1000, 1000),
            GenerosityPermille = Math.Clamp(GenerosityPermille, 0, 1000),
        };
    }

    /// <summary>
    /// Создаёт получателя из экземпляра поселения (только чтение его полей) с необязательными
    /// переопределениями религии, атмосферы, настроения, щедрости и репутации.
    /// </summary>
    /// <param name="settlement">Экземпляр поселения из <c>PlanetsExtra</c>.</param>
    /// <param name="religion">Религия; <see langword="null"/> — выводится из культуры, экономики и типа.</param>
    /// <param name="atmosphere">Атмосфера; <see langword="null"/> — выводится из биома.</param>
    /// <param name="moodPermille">Настроение; <see langword="null"/> — выводится из отношения местных.</param>
    /// <param name="generosityPermille">Щедрость; <see langword="null"/> — выводится из культуры и типа.</param>
    /// <param name="reputationPermille">Репутация; <see langword="null"/> — берётся из поселения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="settlement"/> равен <see langword="null"/>.</exception>
    public static GiftRecipient FromSettlement(
        SettlementInstance settlement,
        GiftReligion? religion = null,
        GiftAtmosphere? atmosphere = null,
        int? moodPermille = null,
        int? generosityPermille = null,
        int? reputationPermille = null)
    {
        ArgumentNullException.ThrowIfNull(settlement);
        GiftReligion resolvedReligion = religion
            ?? GiftCatalog.DefaultReligionFor(settlement.Culture, settlement.Economy, settlement.Kind, settlement.TechLevel);
        GiftAtmosphere resolvedAtmosphere = atmosphere ?? GiftCatalog.AtmosphereFor(settlement.Biome);
        int resolvedMood = moodPermille ?? GiftCatalog.MoodFor(settlement.Disposition);
        int resolvedGenerosity = generosityPermille
            ?? GiftCatalog.GenerosityFor(settlement.Culture, settlement.Kind, settlement.Economy);
        int resolvedReputation = reputationPermille ?? settlement.ReputationPermille;

        return new GiftRecipient
        {
            RecipientId = settlement.Id,
            Name = settlement.Name,
            Kind = settlement.Kind,
            TechLevel = settlement.TechLevel,
            Culture = settlement.Culture,
            Economy = settlement.Economy,
            Biome = settlement.Biome,
            Atmosphere = resolvedAtmosphere,
            Religion = resolvedReligion,
            Disposition = settlement.Disposition,
            ReactionKind = settlement.ReactionKind,
            IsRuin = settlement.IsRuin || settlement.Kind == SettlementKind.RuinedSettlement,
            IsOrbital = settlement.IsOrbital,
            SocialNetworkName = settlement.SocialNetworkName,
            ReputationPermille = Math.Clamp(resolvedReputation, -1000, 1000),
            MoodPermille = Math.Clamp(resolvedMood, -1000, 1000),
            GenerosityPermille = Math.Clamp(resolvedGenerosity, 0, 1000),
        }.Clamped();
    }
}
