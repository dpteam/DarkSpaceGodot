using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Population;

/// <summary>Позиция процедурной витрины жителя: название, цены покупки/скупки и запас.</summary>
public sealed class PopulationTradeItem
{
    internal PopulationTradeItem(int index, string name, int buyPrice, int sellPrice, int stock)
    {
        Index = index;
        Name = name;
        BuyPrice = buyPrice;
        SellPrice = sellPrice;
        Stock = stock;
    }

    /// <summary>Индекс позиции в витрине (совпадает с порядком <see cref="PopulationTradeQuote.Items"/>).</summary>
    public int Index { get; }

    /// <summary>Название товара/услуги.</summary>
    public string Name { get; }

    /// <summary>Цена покупки у жителя, кредиты (≥ 1).</summary>
    public int BuyPrice { get; }

    /// <summary>Цена скупки жителем, кредиты (≥ 1).</summary>
    public int SellPrice { get; }

    /// <summary>Условный запас (1…6).</summary>
    public int Stock { get; }
}

/// <summary>Детерминированное предложение обмена «товар на товар» без денег.</summary>
public sealed class PopulationBarterOffer
{
    internal PopulationBarterOffer(string giveItem, int giveQuantity, string getItem, int getQuantity, string note)
    {
        GiveItem = giveItem;
        GiveQuantity = giveQuantity;
        GetItem = getItem;
        GetQuantity = getQuantity;
        Note = note;
    }

    /// <summary>Что житель отдаёт игроку.</summary>
    public string GiveItem { get; }

    /// <summary>Сколько единиц житель отдаёт (1…3).</summary>
    public int GiveQuantity { get; }

    /// <summary>Что житель просит взамен.</summary>
    public string GetItem { get; }

    /// <summary>Сколько единиц просит житель (1…3).</summary>
    public int GetQuantity { get; }

    /// <summary>Безопасная заметка об условиях обмена.</summary>
    public string Note { get; }
}

/// <summary>Котировка жителя: витрина, курс обмена, множитель цен и отказ от торговли.</summary>
public sealed class PopulationTradeQuote
{
    internal PopulationTradeQuote(
        IReadOnlyList<PopulationTradeItem> items,
        PopulationBarterOffer? barter,
        int priceMultiplierPermille,
        bool refusesTrade,
        string note)
    {
        Items = items;
        Barter = barter;
        PriceMultiplierPermille = priceMultiplierPermille;
        RefusesTrade = refusesTrade;
        Note = note;
    }

    /// <summary>Витрина (может быть пустой у неторговых ролей).</summary>
    public IReadOnlyList<PopulationTradeItem> Items { get; }

    /// <summary>Предложение обмена или <see langword="null"/>, если обмен недоступен.</summary>
    public PopulationBarterOffer? Barter { get; }

    /// <summary>Множитель цен в промилле (1000 — нейтрально).</summary>
    public int PriceMultiplierPermille { get; }

    /// <summary>Отказывает ли житель в торговле (розыск/оружие/язык).</summary>
    public bool RefusesTrade { get; }

    /// <summary>Короткая заметка об условиях (для диалога/UI).</summary>
    public string Note { get; }

    /// <summary>Есть ли что показывать в витрине.</summary>
    public bool HasItems => Items.Count > 0;
}

/// <summary>
/// Детерминированные цены и обмен жителя населения по его роли, месту и реакции на игрока.
/// </summary>
/// <remarks>
/// <para>
/// Цены не трогают рынок ядра и не являются экономикой: это витрина жителя для диалога
/// (данные для интегратора). Базовая цена выводится из
/// <see cref="PopulationSeeds.For"/> по слоту и названию товара; множитель берётся из
/// <see cref="PopulationReaction.PriceMultiplierPermille"/> (репутация, розыск, оружие, язык).
/// </para>
/// <para>
/// При розыске 3+ или оружии в руках законопослушный житель честно отказывает в торговле
/// (<see cref="PopulationReaction.RefusesService"/>). Обмен остаётся доступен только как
/// информационный («слух за слух») и не списывает кредиты/товары — перенос в реальный
/// трюм/кошелёк выполняет интегратор экономики, UI не мутирует мир напрямую.
/// </para>
/// </remarks>
public static class PopulationTradeRules
{
    /// <summary>Минимальная цена позиции, кредиты.</summary>
    public const int MinPrice = 1;

    /// <summary>Максимальная цена позиции, кредиты.</summary>
    public const int MaxPrice = 999;

    /// <summary>Доля цены скупки от цены покупки (в промилле).</summary>
    public const int SellPermille = 550;

    /// <summary>Максимум позиций в витрине.</summary>
    public const int MaxItems = 3;

    private const int PriceSalt = 40;
    private const int BarterSalt = 60;

    private static readonly string[] FallbackGoods =
    {
        "Мелкая деталь",
        "Пакет чая",
        "Ремонтный набор",
    };

    /// <summary>Строит котировку жителя по плану, участнику и готовой реакции.</summary>
    /// <param name="plan">План населённого места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="reaction">Реакция на контекст игрока.</param>
    /// <returns>Детерминированная котировка (витрина + обмен + множитель цен).</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static PopulationTradeQuote Quote(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationReaction reaction)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(reaction);

        bool sells = IsTrader(member);
        if (!sells)
        {
            return new PopulationTradeQuote(
                Array.Empty<PopulationTradeItem>(),
                null,
                1000,
                false,
                "Не торгует: у роли другая работа. Обмен слухами доступен у любого жителя.");
        }

        if (reaction.RefusesService)
        {
            return new PopulationTradeQuote(
                Array.Empty<PopulationTradeItem>(),
                null,
                Math.Clamp(reaction.PriceMultiplierPermille, 800, 1250),
                true,
                "Торговля закрыта: сначала уберите оружие/разберитесь с розыском.");
        }

        var items = new List<PopulationTradeItem>(MaxItems);
        int count = Math.Min(MaxItems, member.TradeGoods.Count);
        for (int i = 0; i < count; i++)
        {
            string name = NormalizeName(member.TradeGoods[i], i);
            int basePrice = BasePrice(plan, member, name, i);
            int buy = ApplyMultiplier(basePrice, reaction.PriceMultiplierPermille);
            int sell = Math.Max(MinPrice, (buy * SellPermille) / 1000);
            int stock = 1 + (int)(PopulationSeeds.For(
                plan.RootSeed,
                PopulationSeedPurpose.MemberDialogue,
                member.Seed,
                member.Slot,
                PriceSalt + 20 + i) % 6UL);
            items.Add(new PopulationTradeItem(i, name, buy, sell, stock));
        }

        PopulationBarterOffer? barter = BuildBarter(plan, member);
        string note = BuildNote(plan, reaction);
        return new PopulationTradeQuote(
            items.AsReadOnly(),
            barter,
            Math.Clamp(reaction.PriceMultiplierPermille, 800, 1250),
            false,
            note);
    }

    /// <summary>Проверяет, торгует ли участник по роли или услугам.</summary>
    /// <param name="member">Участник населения.</param>
    public static bool IsTrader(NpcPopulationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (member.TradeGoods.Count == 0)
        {
            return false;
        }

        if (member.Archetype is NpcArchetype.Trader or NpcArchetype.Smuggler
            or NpcArchetype.Barkeep or NpcArchetype.Pirate)
        {
            return true;
        }

        for (int i = 0; i < member.Services.Count; i++)
        {
            if (member.Services[i] is PopulationServiceKind.Trade or PopulationServiceKind.Board)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает базовую цену до множителя реакции (детерминированно).</summary>
    /// <param name="plan">План места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="name">Название товара.</param>
    /// <param name="index">Индекс позиции.</param>
    public static int BasePrice(PopulationPlan plan, NpcPopulationMember member, string name, int index)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(name);
        ulong hash = PopulationSeeds.For(
            plan.RootSeed,
            PopulationSeedPurpose.MemberDialogue,
            member.Seed,
            member.Slot,
            PriceSalt + index);
        int jitter = 4 + (int)(hash % 45UL);
        int tech = Math.Clamp(plan.TechLevel, 0, 10) * 2;
        int wealth = Math.Clamp(plan.Wealth, 0, 100) / 10;
        int trade = Math.Clamp(plan.Trade, 0, 100) / 20;
        int price = jitter + tech + wealth - trade;
        return Math.Clamp(price, MinPrice, MaxPrice);
    }

    /// <summary>Применяет множитель цен в промилле и клампит результат.</summary>
    /// <param name="basePrice">Базовая цена.</param>
    /// <param name="multiplierPermille">Множитель (1000 — без изменений).</param>
    public static int ApplyMultiplier(int basePrice, int multiplierPermille)
    {
        int safeBase = Math.Clamp(basePrice, MinPrice, MaxPrice);
        int safeMultiplier = Math.Clamp(multiplierPermille, 800, 1250);
        int price = (int)(((long)safeBase * safeMultiplier + 500L) / 1000L);
        return Math.Clamp(price, MinPrice, MaxPrice);
    }

    /// <summary>Строит детерминированное предложение обмена для участника.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="member">Участник населения.</param>
    public static PopulationBarterOffer BuildBarter(PopulationPlan plan, NpcPopulationMember member)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        string give = member.TradeGoods.Count > 0
            ? NormalizeName(member.TradeGoods[0], 0)
            : FallbackGoods[(int)(PopulationSeeds.For(
                plan.RootSeed,
                PopulationSeedPurpose.MemberDialogue,
                member.Seed,
                member.Slot,
                BarterSalt) % (ulong)FallbackGoods.Length)];
        string get = member.TradeGoods.Count > 1
            ? NormalizeName(member.TradeGoods[member.TradeGoods.Count - 1], member.TradeGoods.Count - 1)
            : FallbackGoods[(int)(PopulationSeeds.For(
                plan.RootSeed,
                PopulationSeedPurpose.MemberDialogue,
                member.Seed,
                member.Slot,
                BarterSalt + 1) % (ulong)FallbackGoods.Length)];
        if (string.Equals(give, get, StringComparison.Ordinal))
        {
            get = FallbackGoods[0];
        }

        int giveQuantity = 1 + (int)(PopulationSeeds.For(
            plan.RootSeed,
            PopulationSeedPurpose.MemberDialogue,
            member.Seed,
            member.Slot,
            BarterSalt + 2) % 3UL);
        int getQuantity = 1 + (int)(PopulationSeeds.For(
            plan.RootSeed,
            PopulationSeedPurpose.MemberDialogue,
            member.Seed,
            member.Slot,
            BarterSalt + 3) % 3UL);
        return new PopulationBarterOffer(
            give,
            giveQuantity,
            get,
            getQuantity,
            "Обмен без кредитов: «товар на товар», остаток — по совести.");
    }

    /// <summary>Строит короткую заметку об условиях торговли для диалога.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="reaction">Реакция на игрока.</param>
    public static string BuildNote(PopulationPlan plan, PopulationReaction reaction)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(reaction);
        int percent = (int)MathF.Round(reaction.PriceMultiplierPermille / 10f, MidpointRounding.AwayFromZero);
        string mood = reaction.PriceMultiplierPermille < 1000
            ? "скидка"
            : reaction.PriceMultiplierPermille > 1000
                ? "наценка"
                : "честный курс";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{mood}: {percent}% от базовой цены. Место: {plan.SiteName}.");
    }

    private static string NormalizeName(string? value, int index)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            text = FallbackGoods[index % FallbackGoods.Length];
        }

        return text.Length <= 32 ? text : text[..32];
    }
}