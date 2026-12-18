using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Pets;

/// <summary>Итог попытки купить питомца в станционном питомнике.</summary>
public enum PetShopPurchaseOutcome
{
    /// <summary>Питомец куплен и добавлен в коллекцию.</summary>
    Purchased = 0,

    /// <summary>Такого предложения нет (индекс вне витрины).</summary>
    UnknownOffer = 1,

    /// <summary>Питомец этого вида уже есть в коллекции.</summary>
    AlreadyOwned = 2,

    /// <summary>Коллекция заполнена (1 активный + 8 в питомнике).</summary>
    RosterFull = 3,

    /// <summary>Не хватает кредитов.</summary>
    InsufficientCredits = 4,

    /// <summary>Некорректная цена предложения (≤ 0).</summary>
    InvalidPrice = 5,
}

/// <summary>Предложение станционного питомника: вид, имя, редкость и цена в кредитах.</summary>
/// <param name="Index">Индекс в витрине (0…2).</param>
/// <param name="DefinitionKey">Ключ вида в <see cref="PetCatalog"/> (только базовый вид).</param>
/// <param name="Title">Русское название вида.</param>
/// <param name="PetName">Детерминированное имя будущего питомца.</param>
/// <param name="Rarity">Редкость вида.</param>
/// <param name="Archetype">Боевая роль вида.</param>
/// <param name="PriceCredits">Цена в кредитах (детерминирована видом и редкостью).</param>
/// <param name="InstanceSeed">Уникальный ненулевой сид экземпляра, который выдаётся при покупке.</param>
/// <param name="FlavorText">Короткое описание прилавка для журнала/панели.</param>
public sealed record PetShopOffer(
    int Index,
    string DefinitionKey,
    string Title,
    string PetName,
    PetRarity Rarity,
    PetArchetype Archetype,
    int PriceCredits,
    ulong InstanceSeed,
    string FlavorText)
{
    /// <summary>Создаёт заявку на получение питомца из этого предложения.</summary>
    public PetAcquisitionOffer ToAcquisitionOffer()
        => new(
            0UL,
            PetSourceKind.StationPurchase,
            "station-pet-shop",
            InstanceSeed,
            InstanceSeed,
            DefinitionKey,
            PetName,
            Rarity,
            PriceCredits,
            FlavorText);
}

/// <summary>Результат покупки питомца: итог, предложение, цена и остаток на счету.</summary>
/// <param name="Outcome">Итог покупки.</param>
/// <param name="Offer">Предложение, к которому относилась попытка (может быть <see langword="null"/>).</param>
/// <param name="PriceCredits">Списанная цена (0 при отказе).</param>
/// <param name="CreditsAfter">Баланс кошелька после попытки.</param>
/// <param name="Message">Готовая русская реплика для HUD/панели.</param>
public sealed record PetShopPurchaseResult(
    PetShopPurchaseOutcome Outcome,
    PetShopOffer? Offer,
    int PriceCredits,
    double CreditsAfter,
    string Message)
{
    /// <summary>Покупка выполнена.</summary>
    public bool Succeeded => Outcome == PetShopPurchaseOutcome.Purchased;
}

/// <summary>
/// Детерминированный станционный питомник: витрина из 2–3 питомцев на станцию и покупка за кредиты.
/// </summary>
/// <remarks>
/// <para>
/// Витрина — чистая функция <c>(worldSeed, stationKey, refreshSeed)</c>: без системных часов,
/// глобального ГПСЧ и порядка вызовов. Смена станции или сида обновления даёт другую витрину
/// (так питомник «обновляется по станции/сиду»), повторный запрос — ту же самую.
/// </para>
/// <para>
/// Цены детерминированы видом и редкостью (<see cref="PriceFor"/>): один и тот же вид стоит
/// одинаково на всех станциях, редкие виды дороже обычных. Первое предложение всегда обычной
/// редкости — стартовому игроку всегда есть кого купить за стартовые кредиты.
/// </para>
/// <para>
/// Покупка меняет только коллекцию и кошелёк; витрина не мутирует. Питомцы не выдаются
/// «с рождения»: до покупки коллекция пуста, поэтому питомец недоступен и не призывается.
/// </para>
/// </remarks>
public static class PetShop
{
    /// <summary>Минимальное число предложений на станции (2).</summary>
    public const int MinOffers = 2;

    /// <summary>Максимальное число предложений на станции (3).</summary>
    public const int MaxOffers = 3;

    /// <summary>Нижняя граница видового множителя цены, промилле (0.90 базовой цены редкости).</summary>
    public const int MinSpeciesPermille = 900;

    /// <summary>Ширина видового множителя цены, промилле (900…1149).</summary>
    public const int SpeciesPermilleSpan = 250;

    /// <summary>Соль видового множителя цены (ASCII «PRICE»), чтобы цена не совпадала с другими хешами.</summary>
    private const ulong PriceSalt = 0x5052494345UL;

    private const string OfferLocationKey = "station-pet-shop";

    /// <summary>Максимальная глубина линии эволюции при проверке «вид уже есть».</summary>
    private const int MaxEvolutionChain = 8;

    /// <summary>
    /// Детерминированно строит витрину станционного питомника.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationKey">Ключ станции (имя/идентификатор); пустой приводится к <c>unknown</c>.</param>
    /// <param name="refreshSeed">Сид обновления витрины (0 — базовый ассортимент станции).</param>
    /// <returns>2–3 предложения с уникальными видами, в стабильном порядке.</returns>
    public static IReadOnlyList<PetShopOffer> BuildOffers(
        ulong worldSeed,
        string? stationKey,
        ulong refreshSeed = 0UL)
    {
        string station = PetAcquisitionGenerator.NormalizeLocation(stationKey);
        ulong root = PetSeeds.Root(worldSeed);
        ulong key = SeedHelper.Combine(SeedHelper.FromString(station), refreshSeed);
        int count = PetSeeds.Range(
            PetSeeds.For(root, PetSeedPurpose.ShopOfferCount, key, 0L, 0),
            MinOffers,
            MaxOffers + 1);
        PetSourceDefinition source = PetCatalog.GetSource(PetSourceKind.StationPurchase);
        var usedKeys = new List<string>(count);
        var offers = new List<PetShopOffer>(count);
        for (int slot = 0; slot < count; slot++)
        {
            // Первый слот — всегда обычный вид: игрок гарантированно может купить первого питомца.
            PetRarity rarity = slot == 0 ? PetRarity.Common : PickRarity(source, root, key, slot);
            PetDefinition definition = PickDefinition(rarity, root, key, slot, usedKeys);
            usedKeys.Add(definition.Key);
            ulong instanceSeed = PetSeeds.For(root, PetSeedPurpose.ShopInstanceSeed, key, slot, 0);
            if (instanceSeed == 0UL)
            {
                instanceSeed = 1UL;
            }

            int nameIndex = PetSeeds.Range(
                PetSeeds.For(root, PetSeedPurpose.ShopName, key, slot, 0),
                0,
                PetCatalog.PetNames.Count);
            string petName = PetCatalog.PetNames[nameIndex];
            int price = PriceFor(definition);
            offers.Add(new PetShopOffer(
                slot,
                definition.Key,
                definition.Title,
                petName,
                definition.Rarity,
                definition.Archetype,
                price,
                instanceSeed,
                BuildFlavor(station, petName, definition, price)));
        }

        return offers.AsReadOnly();
    }

    /// <summary>
    /// Детерминированная цена вида в кредитах: база по редкости × видовой множитель 0.90…1.15.
    /// </summary>
    /// <param name="definition">Описание вида.</param>
    /// <returns>Цена в кредитах (всегда ≥ 1).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static int PriceFor(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int basePrice = PetAcquisitionGenerator.BasePriceCredits(definition.Rarity);
        ulong hash = PetSeeds.Mix(SeedHelper.FromString(definition.Key) ^ PriceSalt);
        int permille = MinSpeciesPermille + PetSeeds.Range(hash, 0, SpeciesPermilleSpan);
        return Math.Max(1, ((basePrice * permille) + 500) / 1000);
    }

    /// <summary>
    /// Пытается купить предложение витрины: проверяет вид/лимит/кредиты, добавляет питомца
    /// в коллекцию и списывает кредиты.
    /// </summary>
    /// <param name="offers">Витрина (результат <see cref="BuildOffers"/>).</param>
    /// <param name="offerIndex">Индекс предложения.</param>
    /// <param name="collection">Коллекция игрока (изменяется только при успехе).</param>
    /// <param name="wallet">Кошелёк кредитов (источник истины по балансу).</param>
    /// <returns>Итог покупки с готовым сообщением; при отказе коллекция и кошелёк не меняются.</returns>
    /// <exception cref="ArgumentNullException">Любой из аргументов равен <see langword="null"/>.</exception>
    public static PetShopPurchaseResult TryPurchase(
        IReadOnlyList<PetShopOffer> offers,
        int offerIndex,
        PetCollectionState collection,
        IPetCreditsWallet wallet)
    {
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(wallet);

        PetShopOffer? offer = offerIndex >= 0 && offerIndex < offers.Count ? offers[offerIndex] : null;
        if (offer is null)
        {
            return Reject(PetShopPurchaseOutcome.UnknownOffer, null, wallet, "Такого питомца на прилавке нет.");
        }

        if (offer.PriceCredits <= 0)
        {
            return Reject(PetShopPurchaseOutcome.InvalidPrice, offer, wallet, "У предложения нет корректной цены.");
        }

        if (OwnsSpecies(collection, offer.DefinitionKey))
        {
            return Reject(PetShopPurchaseOutcome.AlreadyOwned, offer, wallet, "Этот вид уже есть в вашей коллекции.");
        }

        if (collection.IsFull)
        {
            return Reject(
                PetShopPurchaseOutcome.RosterFull,
                offer,
                wallet,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Питомник полон: {collection.Count}/{PetCollectionState.MaxRosterCount}."));
        }

        if (wallet.BalanceCredits + IPetCreditsWallet.Epsilon < offer.PriceCredits)
        {
            return Reject(
                PetShopPurchaseOutcome.InsufficientCredits,
                offer,
                wallet,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Не хватает {Math.Ceiling(offer.PriceCredits - wallet.BalanceCredits)} кр."));
        }

        PetAcquireOutcome acquired = collection.Acquire(offer.ToAcquisitionOffer());
        if (acquired != PetAcquireOutcome.Acquired)
        {
            return Reject(MapAcquireOutcome(acquired), offer, wallet, AcquireMessage(acquired));
        }

        if (!wallet.TrySpend(offer.PriceCredits))
        {
            // Возврат добавленного питомца: покупка не должна оставлять бесплатного питомца.
            collection.TryRelease(offer.InstanceSeed);
            return Reject(
                PetShopPurchaseOutcome.InsufficientCredits,
                offer,
                wallet,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Не хватает {offer.PriceCredits} кр."));
        }

        return new PetShopPurchaseResult(
            PetShopPurchaseOutcome.Purchased,
            offer,
            offer.PriceCredits,
            wallet.BalanceCredits,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Куплено: {offer.PetName} ({offer.Title}) за {offer.PriceCredits} кр."));
    }

    /// <summary>
    /// Проверяет, есть ли в коллекции питомец этого вида (в любой форме: базовой или
    /// эволюционной). После эволюции вид нельзя купить повторно — линия эволюции считается одной.
    /// </summary>
    /// <param name="collection">Коллекция питомцев.</param>
    /// <param name="definitionKey">Ключ вида.</param>
    /// <returns><see langword="true"/>, если вид (или его форма) уже в коллекции.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="collection"/> равен <see langword="null"/>.</exception>
    public static bool OwnsSpecies(PetCollectionState collection, string? definitionKey)
    {
        ArgumentNullException.ThrowIfNull(collection);
        string normalized = PetCatalog.NormalizeKey(definitionKey);
        if (normalized.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < collection.Pets.Count; i++)
        {
            if (IsSameSpeciesLine(collection.Pets[i].DefinitionKey, normalized))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Относятся ли два ключа к одной линии эволюции (сам вид, его предок или потомок).
    /// </summary>
    /// <param name="leftKey">Первый ключ вида.</param>
    /// <param name="rightKey">Второй ключ вида.</param>
    /// <returns><see langword="true"/>, если ключи описывают одну линию эволюции.</returns>
    public static bool IsSameSpeciesLine(string? leftKey, string? rightKey)
    {
        string left = PetCatalog.NormalizeKey(leftKey);
        string right = PetCatalog.NormalizeKey(rightKey);
        if (left.Length == 0 || right.Length == 0)
        {
            return false;
        }

        if (string.Equals(left, right, StringComparison.Ordinal))
        {
            return true;
        }

        return IsEvolutionAncestor(right, left) || IsEvolutionAncestor(left, right);
    }

    /// <summary>
    /// Добавляет в множество ключей все формы линии эволюции вида (сам вид и его предков),
    /// чтобы панель витрины отмечала «уже есть» для эволюционировавших питомцев.
    /// </summary>
    /// <param name="target">Множество ключей (изменяется).</param>
    /// <param name="definitionKey">Ключ вида из коллекции.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static void AddSpeciesLineKeys(HashSet<string> target, string? definitionKey)
    {
        ArgumentNullException.ThrowIfNull(target);
        string current = PetCatalog.NormalizeKey(definitionKey);
        for (int guard = 0; guard < MaxEvolutionChain && current.Length > 0; guard++)
        {
            if (!target.Add(current))
            {
                return;
            }

            current = PetCatalog.Find(current)?.EvolvesFrom ?? string.Empty;
        }
    }

    private static bool IsEvolutionAncestor(string descendantKey, string ancestorKey)
    {
        string? current = PetCatalog.Find(descendantKey)?.EvolvesFrom;
        for (int guard = 0; guard < MaxEvolutionChain && !string.IsNullOrEmpty(current); guard++)
        {
            if (string.Equals(current, ancestorKey, StringComparison.Ordinal))
            {
                return true;
            }

            current = PetCatalog.Find(current)?.EvolvesFrom;
        }

        return false;
    }

    private static PetShopPurchaseResult Reject(
        PetShopPurchaseOutcome outcome,
        PetShopOffer? offer,
        IPetCreditsWallet wallet,
        string message)
        => new(outcome, offer, 0, wallet.BalanceCredits, message);

    private static PetShopPurchaseOutcome MapAcquireOutcome(PetAcquireOutcome outcome) => outcome switch
    {
        PetAcquireOutcome.AlreadyOwned => PetShopPurchaseOutcome.AlreadyOwned,
        PetAcquireOutcome.RosterFull => PetShopPurchaseOutcome.RosterFull,
        PetAcquireOutcome.Invalid => PetShopPurchaseOutcome.UnknownOffer,
        _ => PetShopPurchaseOutcome.UnknownOffer,
    };

    private static string AcquireMessage(PetAcquireOutcome outcome) => outcome switch
    {
        PetAcquireOutcome.AlreadyOwned => "Этот питомец уже есть в коллекции.",
        PetAcquireOutcome.RosterFull => "Питомник полон.",
        _ => "Питомник не смог принять этого питомца.",
    };

    private static PetRarity PickRarity(PetSourceDefinition source, ulong root, ulong key, int slot)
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

        ulong hash = PetSeeds.For(root, PetSeedPurpose.ShopRarity, key, slot, 0);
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

    private static PetDefinition PickDefinition(
        PetRarity rarity,
        ulong root,
        ulong key,
        int slot,
        List<string> usedKeys)
    {
        IReadOnlyList<PetDefinition> pool = PetCatalog.DefinitionsOfRarity(rarity, baseOnly: true);
        if (pool.Count > 0)
        {
            int start = PetSeeds.Range(
                PetSeeds.For(root, PetSeedPurpose.ShopDefinition, key, slot, (int)rarity),
                0,
                pool.Count);
            for (int step = 0; step < pool.Count; step++)
            {
                PetDefinition candidate = pool[(start + step) % pool.Count];
                if (!usedKeys.Contains(candidate.Key))
                {
                    return candidate;
                }
            }
        }

        // Пул редкости исчерпан (все виды уже на прилавке): добираем ближайшим свободным видом.
        foreach (PetDefinition candidate in PetCatalog.BaseDefinitions)
        {
            if (!usedKeys.Contains(candidate.Key))
            {
                return candidate;
            }
        }

        // Все 13 базовых видов уже заняты: витрина урезана до 3 слотов, поэтому сюда не попадаем.
        return PetCatalog.BaseDefinitions[0];
    }

    private static string BuildFlavor(string station, string petName, PetDefinition definition, int price)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"Питомник станции «{station}» продаёт {petName} ({definition.Title.ToLowerInvariant()}) за {price} кр.");
}

/// <summary>
/// Чистая модель витрины питомника для панели: предложения, баланс, выбор и причины отказа.
/// </summary>
/// <remarks>
/// Модель — снимок: она не мутирует коллекцию и кошелёк, а только отображает витрину и
/// подсказывает, почему покупка невозможна (нет кредитов, лимит питомника, вид уже есть).
/// Покупку применяет <c>PetCompanionHost</c> через <see cref="PetShop.TryPurchase"/>.
/// </remarks>
public sealed class PetShopModel
{
    private readonly IReadOnlyList<PetShopOffer> _offers;
    private readonly HashSet<string> _ownedKeys;
    private readonly int _rosterCount;
    private int _selectedIndex;

    private PetShopModel(
        ulong worldSeed,
        string stationKey,
        ulong refreshSeed,
        IReadOnlyList<PetShopOffer> offers,
        double credits,
        HashSet<string> ownedKeys,
        int rosterCount,
        bool rosterFull,
        int selectedIndex)
    {
        WorldSeed = worldSeed;
        StationKey = stationKey;
        RefreshSeed = refreshSeed;
        _offers = offers;
        Credits = credits;
        _ownedKeys = ownedKeys;
        _rosterCount = rosterCount;
        IsRosterFull = rosterFull;
        _selectedIndex = selectedIndex >= 0 && selectedIndex < offers.Count ? selectedIndex : 0;
    }

    /// <summary>Мировой сид, по которому построена витрина.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Нормализованный ключ станции.</summary>
    public string StationKey { get; }

    /// <summary>Сид обновления витрины.</summary>
    public ulong RefreshSeed { get; }

    /// <summary>Предложения витрины (2–3).</summary>
    public IReadOnlyList<PetShopOffer> Offers => _offers;

    /// <summary>Баланс кредитов на момент снимка.</summary>
    public double Credits { get; }

    /// <summary>Питомцев в коллекции на момент снимка.</summary>
    public int RosterCount => _rosterCount;

    /// <summary>Коллекция заполнена до предела.</summary>
    public bool IsRosterFull { get; }

    /// <summary>Индекс выбранного предложения (всегда в диапазоне витрины).</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>Выбранное предложение или <see langword="null"/> при пустой витрине.</summary>
    public PetShopOffer? Selected => _selectedIndex >= 0 && _selectedIndex < _offers.Count
        ? _offers[_selectedIndex]
        : null;

    /// <summary>
    /// Строит модель витрины по мировому сиду и станции.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationKey">Ключ станции.</param>
    /// <param name="credits">Текущий баланс кредитов для подсказок о нехватке.</param>
    /// <param name="collection">Коллекция (для отметок «уже есть» и лимита); может быть <see langword="null"/>.</param>
    /// <param name="refreshSeed">Сид обновления витрины.</param>
    /// <returns>Снимок витрины и выбора.</returns>
    public static PetShopModel For(
        ulong worldSeed,
        string? stationKey,
        double credits,
        PetCollectionState? collection = null,
        ulong refreshSeed = 0UL)
    {
        string station = PetAcquisitionGenerator.NormalizeLocation(stationKey);
        IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(worldSeed, station, refreshSeed);
        var owned = new HashSet<string>(StringComparer.Ordinal);
        int rosterCount = 0;
        bool full = false;
        if (collection is not null)
        {
            rosterCount = collection.Count;
            full = collection.IsFull;
            foreach (OwnedPet pet in collection.Pets)
            {
                // Отмечаем всю линию эволюции: после эволюции базовый вид тоже «уже есть».
                PetShop.AddSpeciesLineKeys(owned, pet.DefinitionKey);
            }
        }

        return new PetShopModel(
            worldSeed,
            station,
            refreshSeed,
            offers,
            double.IsFinite(credits) && credits > 0.0 ? credits : 0.0,
            owned,
            rosterCount,
            full,
            selectedIndex: 0);
    }

    /// <summary>Выбирает предложение по индексу; некорректный индекс игнорируется.</summary>
    /// <param name="index">Индекс предложения.</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool Select(int index)
    {
        if (index < 0 || index >= _offers.Count || index == _selectedIndex)
        {
            return false;
        }

        _selectedIndex = index;
        return true;
    }

    /// <summary>Переводит выбор на следующее предложение по кругу.</summary>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectNext() => _offers.Count == 0 ? false : Select((_selectedIndex + 1) % _offers.Count);

    /// <summary>Переводит выбор на предыдущее предложение по кругу.</summary>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectPrevious()
        => _offers.Count == 0 ? false : Select((_selectedIndex - 1 + _offers.Count) % _offers.Count);

    /// <summary>Возвращает копию модели с обновлённым балансом (витрина и выбор сохраняются).</summary>
    /// <param name="credits">Новый баланс кредитов.</param>
    public PetShopModel WithCredits(double credits)
        => new(
            WorldSeed,
            StationKey,
            RefreshSeed,
            _offers,
            double.IsFinite(credits) && credits > 0.0 ? credits : 0.0,
            _ownedKeys,
            _rosterCount,
            IsRosterFull,
            _selectedIndex);

    /// <summary>
    /// Причина, по которой предложение нельзя купить сейчас, или <see langword="null"/>, если можно.
    /// </summary>
    /// <param name="offer">Предложение витрины (может быть <see langword="null"/>).</param>
    public string? DenialReason(PetShopOffer? offer)
    {
        if (offer is null)
        {
            return "На прилавке нет питомцев.";
        }

        if (_ownedKeys.Contains(offer.DefinitionKey))
        {
            return "Этот вид уже есть в коллекции.";
        }

        if (IsRosterFull)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Питомник полон: {_rosterCount}/{PetCollectionState.MaxRosterCount}.");
        }

        if (Credits + IPetCreditsWallet.Epsilon < offer.PriceCredits)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Не хватает {Math.Ceiling(offer.PriceCredits - Credits)} кр.");
        }

        return null;
    }

    /// <summary>Причина отказа для выбранного предложения или <see langword="null"/>.</summary>
    public string? SelectedDenialReason() => DenialReason(Selected);

    /// <summary>
    /// Покупает выбранное (или указанное) предложение через <see cref="PetShop.TryPurchase"/>.
    /// </summary>
    /// <param name="collection">Коллекция игрока.</param>
    /// <param name="wallet">Кошелёк кредитов.</param>
    /// <param name="index">Индекс предложения; <see langword="null"/> — выбранное.</param>
    /// <returns>Итог покупки.</returns>
    /// <exception cref="ArgumentNullException">Коллекция или кошелёк равны <see langword="null"/>.</exception>
    public PetShopPurchaseResult Purchase(
        PetCollectionState collection,
        IPetCreditsWallet wallet,
        int? index = null)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(wallet);
        return PetShop.TryPurchase(_offers, index ?? _selectedIndex, collection, wallet);
    }

    /// <summary>Склонение цены для подписи: «128 кр.».</summary>
    /// <param name="offer">Предложение витрины.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/> равен <see langword="null"/>.</exception>
    public static string PriceLabel(PetShopOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return string.Create(CultureInfo.InvariantCulture, $"{offer.PriceCredits} кр.");
    }

    /// <summary>Подпись баланса для панели: «счёт 872 кр.».</summary>
    /// <param name="credits">Баланс кредитов.</param>
    public static string CreditsLabel(double credits)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"счёт {(double.IsFinite(credits) && credits > 0.0 ? Math.Floor(credits) : 0.0):0} кр.");
}