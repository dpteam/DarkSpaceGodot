using System.Globalization;

namespace DarkSpace.Core.Factions;

/// <summary>
/// Временный политический эффект-данные (забастовка, блокада, пошлина, схизма, лихорадка и т.п.).
/// </summary>
/// <remarks>
/// Эффект активен на полуинтервале <c>[CreatedSecond; ExpiresSecond)</c>. Он не меняет реальные
/// цены ядра или golden, а лишь складывается в <see cref="FactionTradeModifiers"/>.
/// </remarks>
public sealed class FactionPolicyEffect
{
    /// <summary>Детерминированный идентификатор эффекта.</summary>
    public ulong EffectId { get; }

    /// <summary>Идентификатор события-источника.</summary>
    public ulong SourceEventId { get; }

    /// <summary>Тип события-источника.</summary>
    public FactionEventType EventType { get; }

    /// <summary>Фракция, к которой относится эффект.</summary>
    public FactionId Faction { get; }

    /// <summary>Система действия эффекта.</summary>
    public FactionSystemKey System { get; }

    /// <summary>Товар эффекта (−1 — все товары).</summary>
    public int CommodityId { get; }

    /// <summary>Игровая секунда начала действия.</summary>
    public long CreatedSecond { get; }

    /// <summary>Игровая секунда окончания действия (не включительно).</summary>
    public long ExpiresSecond { get; }

    /// <summary>Надбавка к ценам, permille.</summary>
    public int PriceBiasPermille { get; }

    /// <summary>Надбавка к пошлине, permille.</summary>
    public int TariffPermille { get; }

    /// <summary>Надбавка к награде за миссии, permille.</summary>
    public int MissionRewardBiasPermille { get; }

    /// <summary>Блокирует ли эффект открытую торговлю в системе.</summary>
    public bool BlocksTrade { get; }

    /// <summary>Открывает ли эффект запретные товары.</summary>
    public bool UnlocksForbidden { get; }

    /// <summary>Короткая подпись эффекта для UI/журнала.</summary>
    public string Label { get; }

    internal FactionPolicyEffect(
        ulong effectId,
        ulong sourceEventId,
        FactionEventType eventType,
        FactionId faction,
        FactionSystemKey system,
        int commodityId,
        long createdSecond,
        long expiresSecond,
        int priceBiasPermille,
        int tariffPermille,
        int missionRewardBiasPermille,
        bool blocksTrade,
        bool unlocksForbidden,
        string label)
    {
        EffectId = effectId;
        SourceEventId = sourceEventId;
        EventType = eventType;
        Faction = faction;
        System = system;
        CommodityId = commodityId;
        CreatedSecond = createdSecond;
        ExpiresSecond = expiresSecond;
        PriceBiasPermille = priceBiasPermille;
        TariffPermille = tariffPermille;
        MissionRewardBiasPermille = missionRewardBiasPermille;
        BlocksTrade = blocksTrade;
        UnlocksForbidden = unlocksForbidden;
        Label = label;
    }

    /// <summary>Проверяет, активен ли эффект на указанной секунде.</summary>
    /// <param name="second">Игровая секунда.</param>
    public bool IsActiveAt(long second) => second >= CreatedSecond && second < ExpiresSecond;

    /// <summary>Возвращает компактное инвариантное представление для журналов и тестов.</summary>
    public string ToInvariantString()
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{EffectId}|{SourceEventId}|{EventType}|{Faction}|{System.GalaxyIndex}:{System.SystemIndex}|{CommodityId}|{CreatedSecond}|{ExpiresSecond}|{PriceBiasPermille}|{TariffPermille}|{MissionRewardBiasPermille}|{BlocksTrade}|{UnlocksForbidden}|{Label}");
}
