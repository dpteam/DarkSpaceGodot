using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Каталожное описание категории подарка.</summary>
public sealed class RomanceGiftDefinition
{
    /// <summary>Категория.</summary>
    public RomanceGiftKind Kind { get; init; }

    /// <summary>Название для UI/дневника.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Базовая цена в кредитах.</summary>
    public int BaseValue { get; init; }

    /// <summary>Романтическая ценность 0…100.</summary>
    public int RomanticValue { get; init; }

    /// <summary>Сделано вручную.</summary>
    public bool IsHandmade { get; init; }

    /// <summary>Портится со временем.</summary>
    public bool IsPerishable { get; init; }

    /// <summary>Уместно в религиозном контексте.</summary>
    public bool IsReligious { get; init; }

    /// <summary>Редкий/экзотический подарок.</summary>
    public bool IsExotic { get; init; }
}

/// <summary>Каталог категорий подарков.</summary>
public static class RomanceGiftCatalog
{
    private static readonly RomanceGiftDefinition[] Definitions =
    {
        new() { Kind = RomanceGiftKind.Flowers, Title = "букет цветов", BaseValue = 20, RomanticValue = 60, IsPerishable = true },
        new() { Kind = RomanceGiftKind.Sweets, Title = "сладости", BaseValue = 25, RomanticValue = 45, IsPerishable = true },
        new() { Kind = RomanceGiftKind.Jewelry, Title = "украшение", BaseValue = 350, RomanticValue = 70, IsExotic = false },
        new() { Kind = RomanceGiftKind.Artifact, Title = "артефакт", BaseValue = 900, RomanticValue = 55, IsExotic = true },
        new() { Kind = RomanceGiftKind.Book, Title = "книга или мануал", BaseValue = 120, RomanticValue = 50, IsReligious = true },
        new() { Kind = RomanceGiftKind.Drink, Title = "редкий напиток", BaseValue = 60, RomanticValue = 40, IsPerishable = true },
        new() { Kind = RomanceGiftKind.Music, Title = "музыкальная запись", BaseValue = 80, RomanticValue = 55 },
        new() { Kind = RomanceGiftKind.Craft, Title = "вещь ручной работы", BaseValue = 90, RomanticValue = 65, IsHandmade = true },
        new() { Kind = RomanceGiftKind.Souvenir, Title = "сувенир с дальней планеты", BaseValue = 45, RomanticValue = 35, IsExotic = true },
        new() { Kind = RomanceGiftKind.Provision, Title = "деликатес или паёк", BaseValue = 30, RomanticValue = 30, IsPerishable = true },
    };

    /// <summary>Все определения в порядке перечисления.</summary>
    public static IReadOnlyList<RomanceGiftDefinition> All => Definitions;

    /// <summary>Возвращает определение категории.</summary>
    /// <param name="kind">Категория.</param>
    public static RomanceGiftDefinition Get(RomanceGiftKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < Definitions.Length ? Definitions[index] : Definitions[0];
    }

    /// <summary>Возвращает название категории.</summary>
    /// <param name="kind">Категория.</param>
    public static string Title(RomanceGiftKind kind) => Get(kind).Title;
}

/// <summary>Предмет инвентаря, который можно подарить.</summary>
public sealed class RomanceInventoryItem
{
    /// <summary>Идентификатор предмета.</summary>
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Категория подарка.</summary>
    public RomanceGiftKind Kind { get; set; }

    /// <summary>Ценность в кредитах.</summary>
    public int Value { get; set; }

    /// <summary>Качество 0…100.</summary>
    public int Quality { get; set; }

    /// <summary>Редкий артефакт.</summary>
    public bool IsArtifact { get; set; }

    /// <summary>Еда или напиток.</summary>
    public bool IsFood { get; set; }

    /// <summary>Цветы.</summary>
    public bool IsFlower { get; set; }

    /// <summary>Происхождение (планета/культура).</summary>
    public string OriginTag { get; set; } = string.Empty;

    /// <summary>Создаёт предмет с минимальными полями.</summary>
    /// <param name="itemId">Идентификатор.</param>
    /// <param name="kind">Категория.</param>
    /// <param name="value">Ценность.</param>
    /// <param name="quality">Качество.</param>
    public RomanceInventoryItem(string itemId, RomanceGiftKind kind, int value, int quality)
    {
        ItemId = itemId;
        Kind = kind;
        Value = value;
        Quality = quality;
    }

    /// <summary>Создаёт пустой предмет (для десериализации).</summary>
    public RomanceInventoryItem()
    {
    }

    /// <summary>Копия предмета.</summary>
    public RomanceInventoryItem Clone() => new()
    {
        ItemId = ItemId,
        Kind = Kind,
        Value = Value,
        Quality = Quality,
        IsArtifact = IsArtifact,
        IsFood = IsFood,
        IsFlower = IsFlower,
        OriginTag = OriginTag,
    };

    /// <summary>Нормализует предмет.</summary>
    public void Normalize()
    {
        ItemId = RomanceJson.NormalizeText(ItemId, RomanceJson.MaxNameLength);
        if (ItemId.Length == 0)
        {
            ItemId = "подарок";
        }

        if (!RomanceJson.IsDefined(Kind))
        {
            Kind = RomanceGiftKind.Souvenir;
        }

        Value = RomanceJson.Clamp(Value, 0, 1000000);
        Quality = RomanceJson.Clamp(Quality, 0, 100);
        OriginTag = RomanceJson.NormalizeText(OriginTag, 32);
    }
}

/// <summary>Запрос на дарение предмета.</summary>
public sealed class RomanceGiftRequest
{
    /// <summary>Отношения.</summary>
    public RomanceRelationship Relationship { get; init; } = new();

    /// <summary>Профиль получателя.</summary>
    public RomanceProfile Target { get; init; } = new();

    /// <summary>Предмет.</summary>
    public RomanceInventoryItem Item { get; init; } = new();

    /// <summary>Игровая секунда.</summary>
    public long Second { get; init; }

    /// <summary>Число свидетелей.</summary>
    public int Witnesses { get; init; }

    /// <summary>Подарок сделан публично.</summary>
    public bool IsPublic { get; init; }
}

/// <summary>Результат дарения.</summary>
public sealed class RomanceGiftResult
{
    /// <summary>Подарок принят.</summary>
    public bool Accepted { get; set; }

    /// <summary>Вкус получателя.</summary>
    public RomanceGiftTaste Taste { get; set; }

    /// <summary>Применённые дельты.</summary>
    public RomanceStatDelta Deltas { get; set; } = new();

    /// <summary>Текст реакции.</summary>
    public string Reaction { get; set; } = string.Empty;

    /// <summary>Идентификатор предмета.</summary>
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Ценность предмета.</summary>
    public int Value { get; set; }

    /// <summary>Эффект ослаблен повтором.</summary>
    public bool Diminished { get; set; }

    /// <summary>Есть риск сплетен.</summary>
    public bool ScandalRisk { get; set; }

    /// <summary>Есть риск ревности.</summary>
    public bool JealousyRisk { get; set; }

    /// <summary>Копия результата.</summary>
    public RomanceGiftResult Clone() => new()
    {
        Accepted = Accepted,
        Taste = Taste,
        Deltas = Deltas.Clone(),
        Reaction = Reaction,
        ItemId = ItemId,
        Value = Value,
        Diminished = Diminished,
        ScandalRisk = ScandalRisk,
        JealousyRisk = JealousyRisk,
    };
}

/// <summary>Оценка подарков по вкусу, цене, качеству и вере.</summary>
/// <remarks>
/// Оценка детерминирована: сид нужен только для текста реакции, все числа —
/// арифметика над профилем и предметом.
/// </remarks>
public static class RomanceGifts
{
    /// <summary>Оценивает подарок и применяет эффект к отношениям.</summary>
    /// <param name="request">Запрос.</param>
    /// <returns>Результат дарения.</returns>
    /// <exception cref="ArgumentNullException">Если запрос или его части равны <see langword="null"/>.</exception>
    public static RomanceGiftResult Evaluate(RomanceGiftRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Relationship);
        ArgumentNullException.ThrowIfNull(request.Target);
        ArgumentNullException.ThrowIfNull(request.Item);
        RomanceProfile target = request.Target;
        RomanceInventoryItem item = request.Item;
        target.Normalize();
        item.Normalize();

        int score = TasteScore(target, item);
        RomanceGiftTaste taste = score >= 5 ? RomanceGiftTaste.Loves
            : score >= 2 ? RomanceGiftTaste.Likes
            : score >= 0 ? RomanceGiftTaste.Neutral
            : score >= -2 ? RomanceGiftTaste.Dislikes
            : RomanceGiftTaste.Hates;

        int repeatKind = 0;
        int repeatItem = 0;
        for (int i = 0; i < request.Relationship.Gifts.Count; i++)
        {
            RomanceGiftRecord record = request.Relationship.Gifts[i];
            if (record.Kind == item.Kind)
            {
                repeatKind++;
            }

            if (string.Equals(record.ItemId, item.ItemId, StringComparison.Ordinal))
            {
                repeatItem++;
            }
        }

        int multiplier = Math.Max(400, 1000 - (repeatKind * 150));
        multiplier = Math.Max(250, multiplier - (repeatItem * 300));

        var result = new RomanceGiftResult
        {
            ItemId = item.ItemId,
            Value = item.Value,
            Taste = taste,
            Accepted = taste != RomanceGiftTaste.Hates,
            Diminished = multiplier < 1000,
        };

        var delta = new RomanceStatDelta();
        switch (taste)
        {
            case RomanceGiftTaste.Loves:
                delta.Affection = 70;
                delta.Attraction = 35;
                delta.Trust = 20;
                delta.Attachment = 20;
                delta.Passion = 10;
                break;
            case RomanceGiftTaste.Likes:
                delta.Affection = 45;
                delta.Attraction = 20;
                delta.Trust = 12;
                delta.Attachment = 10;
                break;
            case RomanceGiftTaste.Neutral:
                delta.Affection = 20;
                delta.Trust = 5;
                break;
            case RomanceGiftTaste.Dislikes:
                delta.Affection = -10;
                delta.Trust = -20;
                delta.Grievance = 25;
                delta.Respect = -10;
                break;
            default:
                delta.Affection = -40;
                delta.Trust = -60;
                delta.Grievance = 90;
                delta.Respect = -30;
                delta.Jealousy = 20;
                break;
        }

        int valueBonus = Math.Min(60, item.Value / 20);
        int qualityBonus = item.Quality / 10;
        if (taste is RomanceGiftTaste.Loves or RomanceGiftTaste.Likes)
        {
            delta.Affection += valueBonus + qualityBonus;
            delta.Attachment += qualityBonus / 2;
        }

        if (item.Value >= 1000)
        {
            delta.Jealousy += 25;
            result.ScandalRisk = request.IsPublic || request.Witnesses > 0;
        }

        if (request.Witnesses > 0 && request.Relationship.IsExclusive)
        {
            result.JealousyRisk = true;
        }

        delta.Scale(multiplier);
        result.Deltas = request.Relationship.Stats.Apply(delta);
        request.Relationship.LastGiftSecond = Math.Max(0L, request.Second);
        request.Relationship.GiftCount = Math.Min(1000000, request.Relationship.GiftCount + 1);
        request.Relationship.AddGift(new RomanceGiftRecord
        {
            Second = request.Second,
            Kind = item.Kind,
            ItemId = item.ItemId,
            Taste = taste,
            Value = item.Value,
        });
        request.Relationship.MarkAction(RomanceActionKind.Gift, request.Second);
        request.Relationship.RefreshStage();
        request.Relationship.AddHistory(
            RomanceSource.Gift,
            RomanceActionKind.Gift,
            request.Second,
            $"{RomanceGiftCatalog.Title(item.Kind)} ({TasteName(taste)})");
        result.Reaction = ReactionText(taste, item, target);
        return result;
    }

    /// <summary>Вычисляет вкус подарка без применения эффекта.</summary>
    /// <param name="target">Профиль получателя.</param>
    /// <param name="item">Предмет.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static RomanceGiftTaste TasteOf(RomanceProfile target, RomanceInventoryItem item)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(item);
        int score = TasteScore(target, item);
        return score >= 5 ? RomanceGiftTaste.Loves
            : score >= 2 ? RomanceGiftTaste.Likes
            : score >= 0 ? RomanceGiftTaste.Neutral
            : score >= -2 ? RomanceGiftTaste.Dislikes
            : RomanceGiftTaste.Hates;
    }

    /// <summary>Возвращает русское название вкуса.</summary>
    /// <param name="taste">Вкус.</param>
    public static string TasteName(RomanceGiftTaste taste) => taste switch
    {
        RomanceGiftTaste.Loves => "обожает",
        RomanceGiftTaste.Likes => "нравится",
        RomanceGiftTaste.Neutral => "ровно",
        RomanceGiftTaste.Dislikes => "не по вкусу",
        RomanceGiftTaste.Hates => "раздражает",
        _ => "неизвестно",
    };

    private static int TasteScore(RomanceProfile target, RomanceInventoryItem item)
    {
        int score = 0;
        if (target.PreferredGift == item.Kind)
        {
            score += 4;
        }

        score += item.Kind switch
        {
            RomanceGiftKind.Flowers => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Humor) >= 60 ? 1 : 0,
            RomanceGiftKind.Sweets => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Humor) >= 55 ? 1 : 0,
            RomanceGiftKind.Jewelry => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Greed) >= 55 ? 2 : 0,
            RomanceGiftKind.Artifact => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Curiosity) >= 55
                ? 2
                : item.IsArtifact ? 1 : 0,
            RomanceGiftKind.Book => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Curiosity) >= 50
                || target.Faith is RomanceFaithKind.Keeper or RomanceFaithKind.ArchitectOrthodox
                    ? 2
                    : 0,
            RomanceGiftKind.Drink => target.Faith == RomanceFaithKind.Raider ? 2 : 0,
            RomanceGiftKind.Music => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Humor) >= 50 ? 2 : 0,
            RomanceGiftKind.Craft => target.Faith == RomanceFaithKind.Tribal || item.Quality >= 70 ? 2 : 0,
            RomanceGiftKind.Souvenir => target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Curiosity) >= 45 ? 1 : 0,
            RomanceGiftKind.Provision => target.Profession is RomanceProfessionKind.Cook or RomanceProfessionKind.Miner
                ? 2
                : target.Faith == RomanceFaithKind.Tribal ? 1 : 0,
            _ => 0,
        };

        if (item.IsFlower && target.PreferredGift == RomanceGiftKind.Flowers)
        {
            score += 1;
        }

        if (item.IsFood && target.Profession == RomanceProfessionKind.Cook)
        {
            score += 1;
        }

        if (target.Faith is RomanceFaithKind.ArchitectOrthodox or RomanceFaithKind.Keeper
            && item.Kind is RomanceGiftKind.Book or RomanceGiftKind.Artifact)
        {
            score += 1;
        }

        if (target.Faith == RomanceFaithKind.Sectant && item.Kind == RomanceGiftKind.Artifact)
        {
            score -= 2;
        }

        if (target.Faith == RomanceFaithKind.Raider && item.Kind is RomanceGiftKind.Book or RomanceGiftKind.Jewelry)
        {
            score -= 1;
        }

        if (target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Greed) >= 65 && item.Value < 30)
        {
            score -= 2;
        }

        if (target.Culture == RomanceCultureKind.Corporate && RomanceGiftCatalog.Get(item.Kind).IsHandmade)
        {
            score -= 1;
        }

        if (item.Quality >= 85)
        {
            score += 1;
        }

        return RomanceJson.Clamp(score, -10, 10);
    }

    private static string ReactionText(RomanceGiftTaste taste, RomanceInventoryItem item, RomanceProfile target)
    {
        string title = RomanceGiftCatalog.Title(item.Kind);
        string name = target.Name;
        return taste switch
        {
            RomanceGiftTaste.Loves => $"{name} бережно принимает {title} и улыбается: «Ты угадал».",
            RomanceGiftTaste.Likes => $"{name} благодарит за {title}: «Приятно, правда».",
            RomanceGiftTaste.Neutral => $"{name} кивает и убирает {title}: «Спасибо, пригодится».",
            RomanceGiftTaste.Dislikes => $"{name} вежливо отводит {title}: «Не совсем моё, но спасибо».",
            _ => $"{name} отказывается от подарка: «Это уже слишком. Не надо».",
        };
    }
}
