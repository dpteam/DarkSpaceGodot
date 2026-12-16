using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Pets;

/// <summary>Запрос на детерминированное получение питомца.</summary>
/// <param name="WorldSeed">Мировой сид вселенной.</param>
/// <param name="Source">Источник получения (яйцо, находка, покупка, награда, спасение).</param>
/// <param name="LocationKey">Ключ места (планета/станция); пустой приводится к <c>unknown</c>, длинный обрезается до 64 символов.</param>
/// <param name="Seed">Локальный сид события/слота (например, номер находки или ячейки).</param>
public sealed record PetAcquisitionRequest(
    ulong WorldSeed,
    PetSourceKind Source,
    string? LocationKey,
    ulong Seed);

/// <summary>Детерминированное предложение питомца, полученное из запроса.</summary>
/// <param name="WorldSeed">Мировой сид вселенной.</param>
/// <param name="Source">Источник получения.</param>
/// <param name="LocationKey">Нормализованный ключ места.</param>
/// <param name="Seed">Локальный сид запроса.</param>
/// <param name="InstanceSeed">Уникальный ненулевой сид экземпляра питомца.</param>
/// <param name="DefinitionKey">Ключ вида в <see cref="PetCatalog"/> (только базовый вид).</param>
/// <param name="PetName">Детерминированное имя питомца.</param>
/// <param name="Rarity">Редкость вида.</param>
/// <param name="PriceCredits">Цена в кредитах (0, если источник бесплатный).</param>
/// <param name="FlavorText">Короткое описание находки/покупки для журнала.</param>
public sealed record PetAcquisitionOffer(
    ulong WorldSeed,
    PetSourceKind Source,
    string LocationKey,
    ulong Seed,
    ulong InstanceSeed,
    string DefinitionKey,
    string PetName,
    PetRarity Rarity,
    int PriceCredits,
    string FlavorText)
{
    /// <summary>Создаёт простое предложение вручную (для тестов/наград/консоли).</summary>
    /// <param name="definitionKey">Ключ вида.</param>
    /// <param name="petName">Имя питомца.</param>
    /// <param name="instanceSeed">Сид экземпляра (должен быть ненулевым).</param>
    public PetAcquisitionOffer(string definitionKey, string petName, ulong instanceSeed)
        : this(
            0UL,
            PetSourceKind.Egg,
            "manual",
            instanceSeed,
            instanceSeed,
            definitionKey,
            petName,
            PetCatalog.Find(definitionKey)?.Rarity ?? PetRarity.Common,
            0,
            $"Питомец «{petName}» ждёт в руках.")
    {
    }
}

/// <summary>
/// Детерминированный генератор получения питомцев по <c>(worldSeed, источник, место, seed)</c>.
/// </summary>
/// <remarks>
/// <para>
/// Генератор stateless: сначала выбирается редкость по весам источника из <see cref="PetCatalog"/>, затем
/// вид из базовых видов этой редкости, затем имя, сид экземпляра, цена (для покупки) и описание.
/// Все решения — производные хеши <see cref="PetSeeds"/>; генератор не бросает исключений на
/// пустых ключах места и неизвестных значениях перечисления (они нормализуются).
/// </para>
/// <para>
/// Эволюционные формы в выдачу не попадают: их получают только через
/// <see cref="PetCollectionState.TryEvolve"/>.
/// </para>
/// </remarks>
public static class PetAcquisitionGenerator
{
    private const int MaxLocationKeyLength = 64;
    private const int MinPricePermille = 850;
    private const int PricePermilleSpan = 301;

    /// <summary>Базовая цена покупки вида указанной редкости, кредиты.</summary>
    /// <param name="rarity">Редкость.</param>
    public static int BasePriceCredits(PetRarity rarity) => rarity switch
    {
        PetRarity.Common => 120,
        PetRarity.Uncommon => 260,
        PetRarity.Rare => 520,
        PetRarity.Legendary => 1100,
        _ => 120,
    };

    /// <summary>Нормализует ключ места: обрезка, пустое → <c>unknown</c>, максимум 64 символа.</summary>
    /// <param name="locationKey">Исходный ключ (может быть <see langword="null"/>).</param>
    public static string NormalizeLocation(string? locationKey)
    {
        if (string.IsNullOrWhiteSpace(locationKey))
        {
            return "unknown";
        }

        string trimmed = locationKey.Trim();
        return trimmed.Length > MaxLocationKeyLength ? trimmed[..MaxLocationKeyLength] : trimmed;
    }

    /// <summary>
    /// Детерминированно определяет предложение питомца для запроса.
    /// </summary>
    /// <param name="request">Параметры запроса.</param>
    /// <returns>Новое предложение питомца; одинаковый запрос всегда даёт одинаковый результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static PetAcquisitionOffer Roll(PetAcquisitionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        PetSourceKind sourceKind = Enum.IsDefined(request.Source) && PetCatalog.FindSource(request.Source) is not null
            ? request.Source
            : PetSourceKind.Egg;
        PetSourceDefinition source = PetCatalog.GetSource(sourceKind);
        string location = NormalizeLocation(request.LocationKey);
        ulong root = PetSeeds.Root(request.WorldSeed);
        ulong key = SeedHelper.Combine(request.Seed, SeedHelper.FromString(location));
        long sourceEpoch = (long)(int)sourceKind;

        PetRarity rarity = PickRarity(source, root, key, sourceEpoch);
        IReadOnlyList<PetDefinition> pool = PetCatalog.DefinitionsOfRarity(rarity, baseOnly: true);
        while (pool.Count == 0 && rarity > PetRarity.Common)
        {
            rarity--;
            pool = PetCatalog.DefinitionsOfRarity(rarity, baseOnly: true);
        }

        if (pool.Count == 0)
        {
            pool = PetCatalog.BaseDefinitions;
        }

        int definitionIndex = PetSeeds.Range(
            PetSeeds.For(root, PetSeedPurpose.DefinitionPick, key, sourceEpoch, (int)rarity),
            0,
            pool.Count);
        PetDefinition definition = pool[definitionIndex];

        ulong rawInstanceSeed = PetSeeds.For(root, PetSeedPurpose.InstanceSeed, key, sourceEpoch, definitionIndex);
        ulong instanceSeed = rawInstanceSeed == 0UL ? 1UL : rawInstanceSeed;

        int nameIndex = PetSeeds.Range(
            PetSeeds.For(root, PetSeedPurpose.NamePick, instanceSeed, 0L, 0),
            0,
            PetCatalog.PetNames.Count);
        string petName = PetCatalog.PetNames[nameIndex];

        int price = 0;
        if (source.CanBuy)
        {
            int basePrice = BasePriceCredits(rarity);
            int priceRoll = PetSeeds.Range(
                PetSeeds.For(root, PetSeedPurpose.PriceRoll, instanceSeed, 0L, 0),
                0,
                PricePermilleSpan);
            int permille = MinPricePermille + priceRoll;
            price = ((basePrice * permille) + 500) / 1000;
        }

        string flavor = BuildFlavor(sourceKind, location, petName, definition);
        return new PetAcquisitionOffer(
            request.WorldSeed,
            sourceKind,
            location,
            request.Seed,
            instanceSeed,
            definition.Key,
            petName,
            definition.Rarity,
            price,
            flavor);
    }

    private static PetRarity PickRarity(PetSourceDefinition source, ulong root, ulong key, long sourceEpoch)
    {
        int total = 0;
        foreach (int weight in source.RarityWeights)
        {
            total += weight;
        }

        if (total <= 0)
        {
            return PetRarity.Common;
        }

        ulong hash = PetSeeds.For(root, PetSeedPurpose.RarityPick, key, sourceEpoch, 0);
        int roll = (int)(hash % (ulong)total);
        foreach (PetRarity rarity in Enum.GetValues<PetRarity>())
        {
            int weight = source.WeightOf(rarity);
            if (roll < weight)
            {
                return rarity;
            }

            roll -= weight;
        }

        return PetRarity.Common;
    }

    private static string BuildFlavor(PetSourceKind source, string location, string petName, PetDefinition definition)
    {
        string title = definition.Title.ToLowerInvariant();
        return source switch
        {
            PetSourceKind.Egg => string.Create(
                CultureInfo.InvariantCulture,
                $"В кладке на «{location}» что-то шевелится: {petName}, {title}."),
            PetSourceKind.StrayFind => string.Create(
                CultureInfo.InvariantCulture,
                $"На «{location}» нашёлся потеряшка: {petName}, {title}."),
            PetSourceKind.StationPurchase => string.Create(
                CultureInfo.InvariantCulture,
                $"Питомник станции «{location}» продаёт {petName} ({title})."),
            PetSourceKind.MissionReward => string.Create(
                CultureInfo.InvariantCulture,
                $"Награда за контракт: {petName}, {title}."),
            _ => string.Create(
                CultureInfo.InvariantCulture,
                $"Спасённый на «{location}»: {petName}, {title}."),
        };
    }
}
