using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Ответный дар от поселения или племени: ожерелье, амулет, фрукты, травы, поделка, тотем,
/// рецепт, карта, слух, чертёж, технология или товары.
/// </summary>
/// <remarks>
/// <para>
/// Запись неизменяемая. Для коллекционных ожерелий и амулетов заполняются <see cref="Story"/>
/// и <see cref="PropertyText"/>; для рецептов, карт, слухов, чертежей и технологий —
/// <see cref="Payload"/>. Все тексты — данные для будущего UI/коллекции/обмена.
/// </para>
/// </remarks>
public sealed record ReciprocalGift
{
    /// <summary>Максимальное количество единиц в ответном даре.</summary>
    public const int MaxQuantity = 99;

    /// <summary>Стабильный детерминированный идентификатор дара.</summary>
    public ulong Id { get; init; }

    /// <summary>Идентификатор получателя, который сделал дар.</summary>
    public ulong RecipientId { get; init; }

    /// <summary>Вид ответного дара.</summary>
    public ReciprocalGiftKind Kind { get; init; }

    /// <summary>Редкость.</summary>
    public ItemRarity Rarity { get; init; }

    /// <summary>Название дара.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Описание дара.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>История коллекционного дара (пусто для обычных).</summary>
    public string Story { get; init; } = string.Empty;

    /// <summary>Свойство/поверье коллекционного дара как данные (пусто для обычных).</summary>
    public string PropertyText { get; init; } = string.Empty;

    /// <summary>Полезная нагрузка: id рецепта, текст карты/слуха, название схемы (может быть пустой).</summary>
    public string Payload { get; init; } = string.Empty;

    /// <summary>Связанный предмет инвентаря (<see cref="DarkSpace.Core.Inventory.ItemDefs"/>); 0 — процедурный предмет.</summary>
    public int ItemId { get; init; }

    /// <summary>Количество единиц, 1…<see cref="MaxQuantity"/>.</summary>
    public int Quantity { get; init; } = 1;

    /// <summary>Качество 0…1000 промилле.</summary>
    public int QualityPermille { get; init; } = 500;

    /// <summary>Ценность, кредиты.</summary>
    public int ValueCredits { get; init; } = 1;

    /// <summary>Бонус к репутации при получении дара, промилле (−1000…+1000).</summary>
    public int ReputationBonus { get; init; }

    /// <summary>Является ли дар редким коллекционным предметом.</summary>
    public bool IsCollectible { get; init; }

    /// <summary>Редкий ли дар (Rare и выше).</summary>
    public bool IsRare => Rarity >= ItemRarity.Rare;

    /// <summary>Способ вручения по умолчанию.</summary>
    public ReciprocalGiftDelivery Delivery { get; init; }

    /// <summary>Игровая секунда создания дара.</summary>
    public long CreatedAtSecond { get; init; }

    /// <summary>Игровая секунда, с которой дар можно забрать (следующий визит/возвращение).</summary>
    public long ReadyAtSecond { get; init; }

    /// <summary>Возвращает копию с прижатыми к допустимым пределам полями.</summary>
    public ReciprocalGift Clamped()
    {
        return this with
        {
            Name = GiftItem.NormalizeText(Name, 120),
            Description = GiftItem.NormalizeText(Description, 400),
            Story = GiftItem.NormalizeText(Story, 500),
            PropertyText = GiftItem.NormalizeText(PropertyText, 300),
            Payload = GiftItem.NormalizeText(Payload, 400),
            Kind = Enum.IsDefined(Kind) ? Kind : ReciprocalGiftKind.Craft,
            Rarity = Enum.IsDefined(Rarity) ? Rarity : ItemRarity.Common,
            Delivery = Enum.IsDefined(Delivery) ? Delivery : ReciprocalGiftDelivery.InHands,
            ItemId = GiftItem.NormalizeItemId(ItemId),
            Quantity = Math.Clamp(Quantity, 1, MaxQuantity),
            QualityPermille = Math.Clamp(QualityPermille, 0, 1000),
            ValueCredits = Math.Clamp(ValueCredits, 0, GiftItem.MaxBaseValueCredits),
            ReputationBonus = Math.Clamp(ReputationBonus, -1000, 1000),
            CreatedAtSecond = Math.Max(0L, CreatedAtSecond),
            ReadyAtSecond = Math.Max(0L, ReadyAtSecond),
        };
    }
}
