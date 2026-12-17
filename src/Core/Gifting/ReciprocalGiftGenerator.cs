using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Детерминированный генератор ответных даров: вид, редкость, имя, описание, история,
/// свойства, полезная нагрузка, ценность, количество и способ вручения.
/// </summary>
/// <remarks>
/// <para>
/// Результат зависит только от <c>(worldSeed, recipient, generosityPermille, giftValueCredits,
/// rollIndex, gameSecond, triggerCategory)</c> и каталога <see cref="GiftCatalog"/>. Внутри нет
/// системного ГПСЧ, часов, строковых хешей .NET и культуры: каждое решение использует отдельный
/// производный поток <see cref="DeterministicRandom"/> от <see cref="GiftingSeeds"/>.
/// </para>
/// <para>
/// Племена и примитивные поселения чаще дарят фрукты, травы, поделки, тотемы и ожерелья;
/// развитые — рецепты, карты, слухи, чертежи, технологии и товары. Коллекционные ожерелья и
/// амулеты (редкость Rare и выше) получают историю и свойство.
/// </para>
/// </remarks>
public static class ReciprocalGiftGenerator
{
    private static readonly int[] GoodsItemIds =
    [
        ItemDefs.CopperId,
        ItemDefs.QuartzId,
        ItemDefs.FiberId,
        ItemDefs.SaltId,
        ItemDefs.NickelId,
        ItemDefs.StoneId,
    ];

    /// <summary>
    /// Генерирует ответный дар без привязки к категории подарка-повода.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="recipient">Получатель (поселение/племя).</param>
    /// <param name="generosityPermille">Щедрость получателя 0…1000.</param>
    /// <param name="giftValueCredits">Ценность подарка-повода, кредиты.</param>
    /// <param name="rollIndex">Номер броска/записи в очереди получателя.</param>
    /// <param name="gameSecond">Игровая секунда создания дара.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="recipient"/> равен <see langword="null"/>.</exception>
    public static ReciprocalGift Roll(
        ulong worldSeed,
        GiftRecipient recipient,
        int generosityPermille,
        int giftValueCredits,
        int rollIndex,
        long gameSecond)
        => Roll(worldSeed, recipient, generosityPermille, giftValueCredits, rollIndex, gameSecond, triggerCategory: null);

    /// <summary>
    /// Генерирует ответный дар с учётом категории подарка-повода.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="recipient">Получатель (поселение/племя).</param>
    /// <param name="generosityPermille">Щедрость получателя 0…1000.</param>
    /// <param name="giftValueCredits">Ценность подарка-повода, кредиты.</param>
    /// <param name="rollIndex">Номер броска/записи в очереди получателя.</param>
    /// <param name="gameSecond">Игровая секунда создания дара.</param>
    /// <param name="triggerCategory">Категория подарка-повода или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="recipient"/> равен <see langword="null"/>.</exception>
    public static ReciprocalGift Roll(
        ulong worldSeed,
        GiftRecipient recipient,
        int generosityPermille,
        int giftValueCredits,
        int rollIndex,
        long gameSecond,
        GiftCategory? triggerCategory)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        GiftRecipient effective = recipient.Clamped();
        int generosity = Math.Clamp(generosityPermille, 0, 1000);
        int value = Math.Max(0, Math.Min(giftValueCredits, GiftItem.MaxBaseValueCredits));
        int index = Math.Max(0, rollIndex);
        int slot = index & 0xFF;
        long second = Math.Max(0L, gameSecond);
        GiftTechBand band = effective.TechBand;

        ulong root = GiftingSeeds.Root(worldSeed);
        ulong key = GiftingSeeds.PackRecipient(effective.RecipientId, slot);

        ReciprocalGiftKind kind = PickKind(root, key, index, effective, band, generosity, triggerCategory);
        ReciprocalGiftDefinition definition = GiftCatalog.GetReciprocalDefinition(kind);

        ItemRarity rarity = PickRarity(root, key, index, generosity, value, triggerCategory);
        bool collectible = definition.IsCollectibleCandidate && rarity >= ItemRarity.Rare;

        var qualityRandom = new DeterministicRandom(
            GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalQuality, index));
        int quality = 350 + (generosity / 4) + qualityRandom.NextInt(-100, 151) + ((int)rarity * 40);
        quality = Math.Clamp(quality, 100, 1000);
        if (collectible)
        {
            quality = Math.Max(quality, 600);
        }

        int quantity = PickQuantity(root, key, index, definition, generosity);
        var nameRandom = new DeterministicRandom(
            GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalName, index));

        string material = string.Empty;
        string epithet = string.Empty;
        string name;
        string payload = string.Empty;
        int itemId = 0;

        switch (kind)
        {
            case ReciprocalGiftKind.Necklace:
                material = GiftCatalog.PickNecklaceMaterial(nameRandom);
                epithet = GiftCatalog.PickNecklaceEpithet(nameRandom);
                if (collectible)
                {
                    name = rarity == ItemRarity.Legendary
                        ? string.Create(CultureInfo.InvariantCulture, $"Великое ожерелье «{epithet}»")
                        : string.Create(CultureInfo.InvariantCulture, $"Ожерелье «{epithet}» из {material}");
                }
                else
                {
                    name = rarity >= ItemRarity.Rare
                        ? string.Create(CultureInfo.InvariantCulture, $"Ожерелье «{epithet}»")
                        : string.Create(CultureInfo.InvariantCulture, $"Ожерелье из {material}");
                }

                break;

            case ReciprocalGiftKind.Amulet:
                material = GiftCatalog.PickNecklaceMaterial(nameRandom);
                epithet = GiftCatalog.PickNecklaceEpithet(nameRandom);
                name = collectible
                    ? string.Create(CultureInfo.InvariantCulture, $"Амулет «{epithet}»")
                    : string.Create(CultureInfo.InvariantCulture, $"Амулет из {material}");
                break;

            case ReciprocalGiftKind.Fruit:
                name = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Корзина {GiftCatalog.PickFruitName(nameRandom)}");
                itemId = ItemDefs.PlantFoodId;
                break;

            case ReciprocalGiftKind.Herbs:
                name = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Пучок {GiftCatalog.PickHerbName(nameRandom)}");
                itemId = ItemDefs.PlantsId;
                break;

            case ReciprocalGiftKind.Craft:
                name = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Поделка «{GiftCatalog.PickCraftName(nameRandom)}»");
                itemId = ItemDefs.WoodId;
                break;

            case ReciprocalGiftKind.Totem:
                name = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Тотем «{GiftCatalog.PickTotemName(nameRandom)}»");
                itemId = ItemDefs.WoodId;
                break;

            case ReciprocalGiftKind.Recipe:
                if (GiftCatalog.TryPickRecipe(nameRandom, out string recipeId, out string recipeDisplayName))
                {
                    payload = recipeId;
                    name = string.Create(CultureInfo.InvariantCulture, $"Рецепт «{recipeDisplayName}»");
                }
                else
                {
                    name = "Рецепт без названия";
                }

                break;

            case ReciprocalGiftKind.Map:
                string region = GiftCatalog.PickMapRegion(nameRandom);
                string landmark = GiftCatalog.PickMapLandmark(nameRandom);
                name = string.Create(CultureInfo.InvariantCulture, $"Карта окрестностей «{region}»");
                payload = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Карта окрестностей: {region}, ориентир — {landmark}.");
                break;

            case ReciprocalGiftKind.Rumor:
                string rumor = GiftCatalog.PickRumor(nameRandom);
                name = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Слух «{GiftCatalog.PickNecklaceEpithet(nameRandom)}»");
                payload = string.Create(CultureInfo.InvariantCulture, $"Слух: {rumor}.");
                break;

            case ReciprocalGiftKind.Blueprint:
                string blueprintTech = GiftCatalog.PickTechName(nameRandom);
                name = string.Create(CultureInfo.InvariantCulture, $"Чертёж «{blueprintTech}»");
                payload = string.Create(CultureInfo.InvariantCulture, $"Схема: {blueprintTech}.");
                break;

            case ReciprocalGiftKind.Technology:
                string tech = GiftCatalog.PickTechName(nameRandom);
                name = string.Create(CultureInfo.InvariantCulture, $"Устройство «{tech}»");
                payload = string.Create(CultureInfo.InvariantCulture, $"Технология: {tech}.");
                break;

            case ReciprocalGiftKind.Goods:
                var goodsRandom = new DeterministicRandom(
                    GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalGoodsPick, index));
                int goodsId = GoodsItemIds[goodsRandom.NextInt(GoodsItemIds.Length)];
                string goodsName = ItemDefs.TryGet(goodsId, out ItemDef? goodsDef) && goodsDef is not null
                    ? goodsDef.Name
                    : "припасы";
                name = string.Create(CultureInfo.InvariantCulture, $"Товарный тюк: {goodsName}");
                itemId = goodsId;
                break;

            default:
                name = "Местный дар";
                break;
        }

        string story = string.Empty;
        string propertyText = string.Empty;
        if (collectible)
        {
            var storyRandom = new DeterministicRandom(
                GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalStory, index));
            story = GiftCatalog.PickCollectibleStory(storyRandom, effective, material, epithet);
            var propertyRandom = new DeterministicRandom(
                GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalProperty, index));
            propertyText = GiftCatalog.PickCollectibleProperty(propertyRandom, effective.Name);
        }

        string description = BuildDescription(kind, collectible, effective, material, epithet);
        int valueCredits = ComputeValue(definition, rarity, quality, quantity, generosity, band);
        int reputationBonus = ComputeReputationBonus(rarity, collectible);
        ReciprocalGiftDelivery delivery = PickDelivery(root, key, index, effective, band, kind);
        ulong id = GiftingSeeds.For(root, GiftingDomain.Identity, key, GiftingSeeds.PurposeReciprocalIdentity, index);
        if (id == 0UL)
        {
            id = 1UL;
        }

        return new ReciprocalGift
        {
            Id = id,
            RecipientId = effective.RecipientId,
            Kind = kind,
            Rarity = rarity,
            Name = name,
            Description = description,
            Story = story,
            PropertyText = propertyText,
            Payload = payload,
            ItemId = itemId,
            Quantity = quantity,
            QualityPermille = quality,
            ValueCredits = valueCredits,
            ReputationBonus = reputationBonus,
            IsCollectible = collectible,
            Delivery = delivery,
            CreatedAtSecond = second,
            ReadyAtSecond = second,
        }.Clamped();
    }

    private static ReciprocalGiftKind PickKind(
        ulong root,
        ulong key,
        int index,
        GiftRecipient recipient,
        GiftTechBand band,
        int generosity,
        GiftCategory? triggerCategory)
    {
        IReadOnlyList<ReciprocalGiftDefinition> definitions = GiftCatalog.ReciprocalDefinitions;
        int totalWeight = 0;
        for (int i = 0; i < definitions.Count; i++)
        {
            totalWeight += WeightFor(definitions[i], recipient, band, generosity, triggerCategory);
        }

        if (totalWeight <= 0)
        {
            return ReciprocalGiftKind.Craft;
        }

        ulong hash = GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalKind, index);
        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < definitions.Count; i++)
        {
            int weight = WeightFor(definitions[i], recipient, band, generosity, triggerCategory);
            roll -= weight;
            if (roll < 0)
            {
                return definitions[i].Kind;
            }
        }

        return ReciprocalGiftKind.Craft;
    }

    private static int WeightFor(
        ReciprocalGiftDefinition definition,
        GiftRecipient recipient,
        GiftTechBand band,
        int generosity,
        GiftCategory? triggerCategory)
    {
        int baseWeight = definition.WeightFor(band);
        if (baseWeight <= 0)
        {
            return 0;
        }

        int weight = baseWeight + CultureAdjust(recipient.Culture, definition.Kind);
        weight += BiomeAdjust(recipient.Biome, recipient.IsOrbital, recipient.Atmosphere, definition.Kind);
        weight += GenerosityAdjust(generosity, definition.Kind);
        if (triggerCategory.HasValue)
        {
            weight += TriggerAdjust(triggerCategory.Value, definition.Kind);
        }

        return Math.Max(0, weight);
    }

    private static int CultureAdjust(SettlementCulture culture, ReciprocalGiftKind kind) => culture switch
    {
        SettlementCulture.Clan => kind switch
        {
            ReciprocalGiftKind.Necklace => 6,
            ReciprocalGiftKind.Fruit => 5,
            ReciprocalGiftKind.Craft => 4,
            ReciprocalGiftKind.Totem => 4,
            _ => 0,
        },
        SettlementCulture.Guild => kind switch
        {
            ReciprocalGiftKind.Craft => 4,
            ReciprocalGiftKind.Blueprint => 4,
            ReciprocalGiftKind.Recipe => 3,
            ReciprocalGiftKind.Technology => 3,
            ReciprocalGiftKind.Necklace => 2,
            _ => 0,
        },
        SettlementCulture.Theocracy => kind switch
        {
            ReciprocalGiftKind.Amulet => 6,
            ReciprocalGiftKind.Totem => 5,
            ReciprocalGiftKind.Recipe => 5,
            ReciprocalGiftKind.Rumor => 2,
            _ => 0,
        },
        SettlementCulture.Corporate => kind switch
        {
            ReciprocalGiftKind.Goods => 5,
            ReciprocalGiftKind.Blueprint => 5,
            ReciprocalGiftKind.Technology => 4,
            ReciprocalGiftKind.Recipe => -2,
            _ => 0,
        },
        SettlementCulture.Collective => kind switch
        {
            ReciprocalGiftKind.Recipe => 5,
            ReciprocalGiftKind.Herbs => 5,
            ReciprocalGiftKind.Fruit => 4,
            ReciprocalGiftKind.Goods => 3,
            _ => 0,
        },
        SettlementCulture.Caste => kind switch
        {
            ReciprocalGiftKind.Necklace => 5,
            ReciprocalGiftKind.Amulet => 4,
            ReciprocalGiftKind.Totem => 3,
            ReciprocalGiftKind.Goods => 2,
            _ => 0,
        },
        SettlementCulture.Nomadic => kind switch
        {
            ReciprocalGiftKind.Map => 5,
            ReciprocalGiftKind.Rumor => 5,
            ReciprocalGiftKind.Herbs => 4,
            ReciprocalGiftKind.Craft => 4,
            ReciprocalGiftKind.Fruit => 3,
            _ => 0,
        },
        _ => 0,
    };

    private static int BiomeAdjust(
        PlanetType biome,
        bool isOrbital,
        GiftAtmosphere atmosphere,
        ReciprocalGiftKind kind)
    {
        int adjust = biome switch
        {
            PlanetType.Oceanic or PlanetType.Jungle => kind switch
            {
                ReciprocalGiftKind.Fruit => 5,
                ReciprocalGiftKind.Herbs => 5,
                ReciprocalGiftKind.Craft => 2,
                _ => 0,
            },
            PlanetType.Desert or PlanetType.Rocky or PlanetType.Ice => kind switch
            {
                ReciprocalGiftKind.Craft => 3,
                ReciprocalGiftKind.Totem => 3,
                ReciprocalGiftKind.Herbs => 2,
                _ => 0,
            },
            PlanetType.Volcanic => kind switch
            {
                ReciprocalGiftKind.Craft => 4,
                ReciprocalGiftKind.Totem => 3,
                ReciprocalGiftKind.Herbs => 1,
                _ => 0,
            },
            PlanetType.Toxic => kind switch
            {
                ReciprocalGiftKind.Craft => 3,
                ReciprocalGiftKind.Herbs => 4,
                ReciprocalGiftKind.Totem => 2,
                _ => 0,
            },
            PlanetType.Radioactive => kind switch
            {
                ReciprocalGiftKind.Craft => 3,
                ReciprocalGiftKind.Herbs => 3,
                ReciprocalGiftKind.Totem => 2,
                _ => 0,
            },
            PlanetType.Exotic => kind switch
            {
                ReciprocalGiftKind.Amulet => 5,
                ReciprocalGiftKind.Necklace => 5,
                ReciprocalGiftKind.Rumor => 3,
                _ => 0,
            },
            PlanetType.GasGiant => kind switch
            {
                ReciprocalGiftKind.Technology => 6,
                ReciprocalGiftKind.Blueprint => 5,
                ReciprocalGiftKind.Goods => 3,
                _ => 0,
            },
            _ => 0,
        };
        if (isOrbital)
        {
            adjust += kind switch
            {
                ReciprocalGiftKind.Technology => 5,
                ReciprocalGiftKind.Blueprint => 4,
                ReciprocalGiftKind.Goods => 3,
                _ => 0,
            };
        }

        if (atmosphere == GiftAtmosphere.Breathable)
        {
            adjust += kind switch
            {
                ReciprocalGiftKind.Fruit => 2,
                ReciprocalGiftKind.Herbs => 2,
                _ => 0,
            };
        }

        return adjust;
    }

    private static int GenerosityAdjust(int generosity, ReciprocalGiftKind kind)
    {
        if (generosity >= 700)
        {
            return kind switch
            {
                ReciprocalGiftKind.Necklace => 3,
                ReciprocalGiftKind.Amulet => 3,
                ReciprocalGiftKind.Recipe => 2,
                ReciprocalGiftKind.Map => 2,
                _ => 0,
            };
        }

        if (generosity <= 250)
        {
            return kind switch
            {
                ReciprocalGiftKind.Fruit => 3,
                ReciprocalGiftKind.Herbs => 3,
                ReciprocalGiftKind.Goods => 3,
                _ => 0,
            };
        }

        return 0;
    }

    private static int TriggerAdjust(GiftCategory trigger, ReciprocalGiftKind kind)
    {
        return trigger switch
        {
            GiftCategory.Artifacts or GiftCategory.Jewelry => kind switch
            {
                ReciprocalGiftKind.Necklace => 4,
                ReciprocalGiftKind.Amulet => 4,
                ReciprocalGiftKind.Blueprint => 3,
                ReciprocalGiftKind.Technology => 3,
                _ => 0,
            },
            GiftCategory.Food or GiftCategory.Fruit or GiftCategory.Water => kind switch
            {
                ReciprocalGiftKind.Fruit => 4,
                ReciprocalGiftKind.Herbs => 4,
                ReciprocalGiftKind.Recipe => 3,
                _ => 0,
            },
            GiftCategory.Tools or GiftCategory.BooksKnowledge => kind switch
            {
                ReciprocalGiftKind.Blueprint => 4,
                ReciprocalGiftKind.Technology => 4,
                ReciprocalGiftKind.Recipe => 2,
                _ => 0,
            },
            GiftCategory.StrangeItems => kind switch
            {
                ReciprocalGiftKind.Amulet => 4,
                ReciprocalGiftKind.Rumor => 3,
                _ => 0,
            },
            _ => 0,
        };
    }

    private static ItemRarity PickRarity(
        ulong root,
        ulong key,
        int index,
        int generosity,
        int giftValueCredits,
        GiftCategory? triggerCategory)
    {
        ulong hash = GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalRarity, index);
        int roll = GiftingSeeds.BasisPoints(hash);
        int boost = (generosity / 5) + Math.Min(200, giftValueCredits / 30);
        if (triggerCategory is GiftCategory.Artifacts or GiftCategory.Jewelry)
        {
            boost += 80;
        }

        int effective = Math.Max(0, roll - Math.Min(450, boost));
        if (effective < 150)
        {
            return ItemRarity.Legendary;
        }

        if (effective < 650)
        {
            return ItemRarity.Epic;
        }

        if (effective < 1900)
        {
            return ItemRarity.Rare;
        }

        if (effective < 4500)
        {
            return ItemRarity.Uncommon;
        }

        return ItemRarity.Common;
    }

    private static int PickQuantity(
        ulong root,
        ulong key,
        int index,
        ReciprocalGiftDefinition definition,
        int generosity)
    {
        if (!definition.SupportsQuantity)
        {
            return 1;
        }

        var random = new DeterministicRandom(
            GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalQuantity, index));
        int quantity = 1;
        if (generosity >= 500)
        {
            quantity++;
        }

        if (random.NextInt(0, 100) < generosity / 4)
        {
            quantity++;
        }

        return Math.Clamp(quantity, 1, 3);
    }

    private static int ComputeValue(
        ReciprocalGiftDefinition definition,
        ItemRarity rarity,
        int quality,
        int quantity,
        int generosity,
        GiftTechBand band)
    {
        int rarityPct = rarity switch
        {
            ItemRarity.Common => 100,
            ItemRarity.Uncommon => 130,
            ItemRarity.Rare => 175,
            ItemRarity.Epic => 260,
            ItemRarity.Legendary => 400,
            _ => 100,
        };
        int bandPct = band switch
        {
            GiftTechBand.Primitive => 80,
            GiftTechBand.Developing => 100,
            GiftTechBand.Developed => 125,
            GiftTechBand.Transcendent => 160,
            _ => 100,
        };
        long value = (long)definition.BaseValueCredits * rarityPct / 100L;
        value = value * bandPct / 100L;
        value = value * (quality + 400) / 900L;
        value = value * (800 + (generosity / 2)) / 1000L;
        value *= Math.Clamp(quantity, 1, ReciprocalGift.MaxQuantity);
        if (value <= 0)
        {
            return 1;
        }

        if (value >= GiftItem.MaxBaseValueCredits)
        {
            return GiftItem.MaxBaseValueCredits;
        }

        return (int)value;
    }

    private static int ComputeReputationBonus(ItemRarity rarity, bool collectible)
    {
        int bonus = rarity switch
        {
            ItemRarity.Common => 2,
            ItemRarity.Uncommon => 4,
            ItemRarity.Rare => 8,
            ItemRarity.Epic => 14,
            ItemRarity.Legendary => 24,
            _ => 2,
        };
        return collectible ? bonus + 4 : bonus;
    }

    private static ReciprocalGiftDelivery PickDelivery(
        ulong root,
        ulong key,
        int index,
        GiftRecipient recipient,
        GiftTechBand band,
        ReciprocalGiftKind kind)
    {
        int toShip;
        int atEntrance;
        int inHands;
        switch (band)
        {
            case GiftTechBand.Primitive:
                toShip = 45;
                atEntrance = 40;
                inHands = 15;
                break;
            case GiftTechBand.Developing:
                toShip = 15;
                atEntrance = 35;
                inHands = 50;
                break;
            case GiftTechBand.Developed:
                toShip = 10;
                atEntrance = 25;
                inHands = 65;
                break;
            default:
                toShip = 5;
                atEntrance = 20;
                inHands = 75;
                break;
        }

        if (recipient.Culture is SettlementCulture.Clan or SettlementCulture.Nomadic)
        {
            toShip += 15;
        }

        if (recipient.IsWarlike)
        {
            atEntrance += 15;
        }

        if (recipient.Culture == SettlementCulture.Theocracy)
        {
            atEntrance += 10;
        }

        if (recipient.IsOrbital)
        {
            atEntrance += 10;
        }

        switch (kind)
        {
            case ReciprocalGiftKind.Goods:
            case ReciprocalGiftKind.Fruit:
            case ReciprocalGiftKind.Herbs:
            case ReciprocalGiftKind.Craft:
            case ReciprocalGiftKind.Totem:
                toShip += 10;
                break;
            case ReciprocalGiftKind.Rumor:
            case ReciprocalGiftKind.Map:
            case ReciprocalGiftKind.Recipe:
            case ReciprocalGiftKind.Blueprint:
            case ReciprocalGiftKind.Technology:
                inHands += 10;
                break;
        }

        int total = toShip + atEntrance + inHands;
        ulong hash = GiftingSeeds.For(root, GiftingDomain.Reciprocity, key, GiftingSeeds.PurposeReciprocalDelivery, index);
        int roll = (int)(hash % (ulong)total);
        if (roll < toShip)
        {
            return ReciprocalGiftDelivery.ToShip;
        }

        if (roll < toShip + atEntrance)
        {
            return ReciprocalGiftDelivery.AtEntrance;
        }

        return ReciprocalGiftDelivery.InHands;
    }

    private static string BuildDescription(
        ReciprocalGiftKind kind,
        bool collectible,
        GiftRecipient recipient,
        string material,
        string epithet)
    {
        string recipientName = GiftCatalog.ResolveRecipientName(recipient.Name);
        string biome = GiftCatalog.BiomeDisplayName(recipient.Biome);
        return kind switch
        {
            ReciprocalGiftKind.Necklace => collectible
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"Коллекционное ожерелье из {material}, связанное с историей «{epithet}» и {recipientName}.")
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"Украшение ручной работы из {material}. Жители {recipientName} говорят, что оно приносит удачу."),
            ReciprocalGiftKind.Amulet => collectible
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"Коллекционный амулет «{epithet}» из {material}, хранимый в {recipientName}.")
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"Небольшой амулет из {material}, сделанный умельцами {recipientName}."),
            ReciprocalGiftKind.Fruit => string.Create(
                CultureInfo.InvariantCulture,
                $"Свежие плоды с {biome}: дар от жителей {recipientName}."),
            ReciprocalGiftKind.Herbs => string.Create(
                CultureInfo.InvariantCulture,
                $"Собранные вручную травы с {biome}; жители {recipientName} используют их для чая и настоев."),
            ReciprocalGiftKind.Craft => string.Create(
                CultureInfo.InvariantCulture,
                $"Местная поделка из {recipientName}: простая работа, в которую вложены время и гордость."),
            ReciprocalGiftKind.Totem => string.Create(
                CultureInfo.InvariantCulture,
                $"Тотем {recipientName}: хранитель очага и памяти о предках с {biome}."),
            ReciprocalGiftKind.Recipe => string.Create(
                CultureInfo.InvariantCulture,
                $"Местный рецепт из кухни {recipientName}; записан со слов жителей."),
            ReciprocalGiftKind.Map => string.Create(
                CultureInfo.InvariantCulture,
                $"Карта окрестностей {recipientName}, нанесённая по рассказам проводников."),
            ReciprocalGiftKind.Rumor => string.Create(
                CultureInfo.InvariantCulture,
                $"Слух, услышанный у костра {recipientName}; достоверность не гарантируется."),
            ReciprocalGiftKind.Blueprint => string.Create(
                CultureInfo.InvariantCulture,
                $"Технический чертёж {recipientName}; требует проверки перед применением."),
            ReciprocalGiftKind.Technology => string.Create(
                CultureInfo.InvariantCulture,
                $"Готовое устройство или технология {recipientName}; знак серьёзного расположения."),
            ReciprocalGiftKind.Goods => string.Create(
                CultureInfo.InvariantCulture,
                $"Партия местных товаров из {recipientName}, собранная для щедрого гостя."),
            _ => string.Create(CultureInfo.InvariantCulture, $"Ответный дар от {recipientName}."),
        };
    }
}
