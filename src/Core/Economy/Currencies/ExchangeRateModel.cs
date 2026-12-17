using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Контекст рынка для расчёта курса: мир, система, станция, экономика, фракция и день.</summary>
public sealed class CurrencyMarketContext
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс звёздной системы (0..4095).</summary>
    public int SystemIndex { get; set; }

    /// <summary>Идентификатор станции (0 — без привязки).</summary>
    public ulong StationId { get; set; }

    /// <summary>Тип экономики системы.</summary>
    public EconomyType Economy { get; set; }

    /// <summary>Доминирующая фракция системы.</summary>
    public FactionType Faction { get; set; }

    /// <summary>Абсолютный день мира (влияет на инфляцию и волатильность).</summary>
    public long EpochDay { get; set; }

    /// <summary>Создаёт глубокую копию контекста.</summary>
    public CurrencyMarketContext Clone() => new()
    {
        WorldSeed = WorldSeed,
        SystemIndex = SystemIndex,
        StationId = StationId,
        Economy = Economy,
        Faction = Faction,
        EpochDay = EpochDay,
    };
}

/// <summary>Торговая связь между двумя системами: объём, пошлина и признак контрабандного маршрута.</summary>
public sealed class TradeLink
{
    /// <summary>Система-источник связи.</summary>
    public int FromSystem { get; set; }

    /// <summary>Система-назначение связи.</summary>
    public int ToSystem { get; set; }

    /// <summary>Объём торговли в базисных пунктах (0..10000).</summary>
    public int VolumeBps { get; set; } = 1000;

    /// <summary>Пошлина/тариф маршрута в базисных пунктах (0..2500).</summary>
    public int TariffBps { get; set; }

    /// <summary>Контрабандный маршрут (наценка уже учтена в пошлине).</summary>
    public bool ContrabandRoute { get; set; }

    /// <summary>Нормализует числовые поля связи.</summary>
    /// <returns><see langword="true"/>, если что-то было изменено.</returns>
    public bool Normalize()
    {
        bool changed = false;
        int volume = Math.Clamp(VolumeBps, 0, 10000);
        if (volume != VolumeBps)
        {
            VolumeBps = volume;
            changed = true;
        }

        int tariff = Math.Clamp(TariffBps, 0, 2500);
        if (tariff != TariffBps)
        {
            TariffBps = tariff;
            changed = true;
        }

        if (FromSystem < 0)
        {
            FromSystem = 0;
            changed = true;
        }

        if (ToSystem < 0)
        {
            ToSystem = 0;
            changed = true;
        }

        return changed;
    }

    /// <summary>Создаёт копию связи.</summary>
    public TradeLink Clone() => new()
    {
        FromSystem = FromSystem,
        ToSystem = ToSystem,
        VolumeBps = VolumeBps,
        TariffBps = TariffBps,
        ContrabandRoute = ContrabandRoute,
    };
}

/// <summary>Детерминированная сеть торговых связей мира.</summary>
public sealed class TradeNetwork
{
    /// <summary>Максимальное число связей в сети.</summary>
    public const int MaxLinks = 256;

    private readonly List<TradeLink> _links = new();

    /// <summary>Все связи сети в порядке добавления.</summary>
    public IReadOnlyList<TradeLink> Links => _links;

    /// <summary>Добавляет торговую связь, нормализуя её поля.</summary>
    /// <param name="link">Торговая связь.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="link"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если связь соединяет систему саму с собой или сеть переполнена.</exception>
    public void Add(TradeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        TradeLink copy = link.Clone();
        copy.Normalize();
        if (copy.FromSystem == copy.ToSystem)
        {
            throw new ArgumentException("Торговая связь не может соединять систему саму с собой.", nameof(link));
        }

        if (_links.Count >= MaxLinks)
        {
            throw new ArgumentException("Сеть торговых связей переполнена.", nameof(link));
        }

        _links.Add(copy);
    }

    /// <summary>Добавляет связь по параметрам.</summary>
    /// <param name="fromSystem">Система-источник.</param>
    /// <param name="toSystem">Система-назначение.</param>
    /// <param name="volumeBps">Объём торговли в базисных пунктах.</param>
    /// <param name="tariffBps">Пошлина маршрута в базисных пунктах.</param>
    /// <param name="contrabandRoute">Контрабандный маршрут.</param>
    public void Add(int fromSystem, int toSystem, int volumeBps = 1000, int tariffBps = 0, bool contrabandRoute = false)
        => Add(new TradeLink
        {
            FromSystem = fromSystem,
            ToSystem = toSystem,
            VolumeBps = volumeBps,
            TariffBps = tariffBps,
            ContrabandRoute = contrabandRoute,
        });

    /// <summary>Возвращает связи, подключённые к указанной системе (в порядке добавления).</summary>
    /// <param name="systemIndex">Индекс системы.</param>
    public List<TradeLink> LinksFor(int systemIndex)
    {
        var result = new List<TradeLink>();
        for (int i = 0; i < _links.Count; i++)
        {
            TradeLink link = _links[i];
            if (link.FromSystem == systemIndex || link.ToSystem == systemIndex)
            {
                result.Add(link);
            }
        }

        return result;
    }

    /// <summary>Суммарный объём торговли системы в базисных пунктах (0..20000).</summary>
    /// <param name="systemIndex">Индекс системы.</param>
    public int TotalVolumeBps(int systemIndex)
    {
        long total = 0;
        for (int i = 0; i < _links.Count; i++)
        {
            TradeLink link = _links[i];
            if (link.FromSystem == systemIndex || link.ToSystem == systemIndex)
            {
                total += link.VolumeBps;
            }
        }

        return (int)Math.Clamp(total, 0L, 20000L);
    }

    /// <summary>Средневзвешенная пошлина связей системы в базисных пунктах (0..2500).</summary>
    /// <param name="systemIndex">Индекс системы.</param>
    public int WeightedTariffBps(int systemIndex)
    {
        long numerator = 0;
        long denominator = 0;
        for (int i = 0; i < _links.Count; i++)
        {
            TradeLink link = _links[i];
            if (link.FromSystem != systemIndex && link.ToSystem != systemIndex)
            {
                continue;
            }

            long weight = Math.Max(1, link.VolumeBps);
            numerator += weight * link.TariffBps;
            denominator += weight;
        }

        return denominator <= 0 ? 0 : (int)Math.Clamp(numerator / denominator, 0L, 2500L);
    }

    /// <summary>Нормализует все связи сети.</summary>
    public void Normalize()
    {
        for (int i = 0; i < _links.Count; i++)
        {
            _links[i].Normalize();
        }
    }

    /// <summary>Создаёт глубокую копию сети.</summary>
    public TradeNetwork Clone()
    {
        var copy = new TradeNetwork();
        for (int i = 0; i < _links.Count; i++)
        {
            copy._links.Add(_links[i].Clone());
        }

        return copy;
    }

    /// <summary>
    /// Создаёт детерминированную кольцевую сеть из 8 систем по мировому сиду.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static TradeNetwork CreateForWorld(ulong worldSeed)
    {
        var network = new TradeNetwork();
        ulong root = CurrencySeeds.Root(worldSeed);
        const int Systems = 8;
        for (int i = 0; i < Systems; i++)
        {
            int next = (i + 1) % Systems;
            ulong key = (ulong)i;
            int volume = CurrencySeeds.Range(
                CurrencySeeds.For(root, CurrencySeedPurpose.TradeNetwork, key, 0, 0), 300, 9001);
            int tariff = CurrencySeeds.Range(
                CurrencySeeds.For(root, CurrencySeedPurpose.TradeNetwork, key, 0, 1), 0, 301);
            bool contraband = CurrencySeeds.Permille(
                CurrencySeeds.For(root, CurrencySeedPurpose.TradeNetwork, key, 0, 2)) < 150;
            network.Add(i, next, volume, tariff, contraband);
        }

        return network;
    }
}

/// <summary>Правила обмена: границы спреда, комиссий, курса и инфляции.</summary>
public sealed class CurrencyRules
{
    /// <summary>Минимальный спред обычного обмена (защита от арбитража), б.п.</summary>
    public int MinSpreadBps { get; set; } = 25;

    /// <summary>Максимальный спред, б.п.</summary>
    public int MaxSpreadBps { get; set; } = 2000;

    /// <summary>Базовая комиссия обмена, б.п.</summary>
    public int BaseExchangeFeeBps { get; set; } = 40;

    /// <summary>Максимальная комиссия обмена, б.п.</summary>
    public int MaxExchangeFeeBps { get; set; } = 2500;

    /// <summary>Максимальная сумма одной операции в минорных единицах.</summary>
    public long MaxExchangeMinor { get; set; } = CurrencyLimits.MaxAmountMinor;

    /// <summary>Минимальный допустимый курс.</summary>
    public decimal MinRate { get; set; } = 0.00000001m;

    /// <summary>Максимальный допустимый курс.</summary>
    public decimal MaxRate { get; set; } = 100_000_000m;

    /// <summary>Длина инфляционного периода в днях.</summary>
    public int InflationPeriodDays { get; set; } = 30;

    /// <summary>Максимальное снижение стоимости валюты из-за инфляции, б.п.</summary>
    public int MaxInflationShiftBps { get; set; } = 5000;

    /// <summary>Нормализует правила в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MinSpreadBps = Math.Clamp(MinSpreadBps, 0, 5000);
        MaxSpreadBps = Math.Clamp(MaxSpreadBps, MinSpreadBps, 10000);
        BaseExchangeFeeBps = Math.Clamp(BaseExchangeFeeBps, 0, 5000);
        MaxExchangeFeeBps = Math.Clamp(MaxExchangeFeeBps, BaseExchangeFeeBps, 10000);
        MaxExchangeMinor = Math.Clamp(MaxExchangeMinor, 1L, CurrencyLimits.MaxAmountMinor);
        if (MinRate < 0.0000000001m)
        {
            MinRate = 0.0000000001m;
        }

        if (MaxRate < MinRate)
        {
            MaxRate = MinRate;
        }

        if (MaxRate > 1_000_000_000m)
        {
            MaxRate = 1_000_000_000m;
        }

        InflationPeriodDays = Math.Clamp(InflationPeriodDays, 1, 3650);
        MaxInflationShiftBps = Math.Clamp(MaxInflationShiftBps, 0, 9999);
    }

    /// <summary>Создаёт копию правил.</summary>
    public CurrencyRules Clone() => new()
    {
        MinSpreadBps = MinSpreadBps,
        MaxSpreadBps = MaxSpreadBps,
        BaseExchangeFeeBps = BaseExchangeFeeBps,
        MaxExchangeFeeBps = MaxExchangeFeeBps,
        MaxExchangeMinor = MaxExchangeMinor,
        MinRate = MinRate,
        MaxRate = MaxRate,
        InflationPeriodDays = InflationPeriodDays,
        MaxInflationShiftBps = MaxInflationShiftBps,
    };
}

/// <summary>Котировка обмена одной валюты на другую в конкретном рынке.</summary>
/// <param name="From">Код исходной валюты.</param>
/// <param name="To">Код целевой валюты.</param>
/// <param name="MidRate">Средний курс: сколько единиц <paramref name="To"/> за 1 единицу <paramref name="From"/>.</param>
/// <param name="EffectiveRate">Курс продажи с учётом спреда (без комиссии).</param>
/// <param name="SpreadBps">Спред, базисные пункты.</param>
/// <param name="FeeBps">Комиссия обмена, базисные пункты.</param>
/// <param name="ValueFromBps">Сводный множитель стоимости исходной валюты (10000 = база).</param>
/// <param name="ValueToBps">Сводный множитель стоимости целевой валюты (10000 = база).</param>
/// <param name="InflationFromBps">Инфляционный множитель исходной валюты (10000 = без инфляции).</param>
/// <param name="InflationToBps">Инфляционный множитель целевой валюты (10000 = без инфляции).</param>
/// <param name="SystemIndex">Индекс системы расчёта.</param>
/// <param name="EpochDay">День мира расчёта.</param>
/// <param name="Economy">Тип экономики.</param>
/// <param name="TradeVolumeBps">Суммарный объём торговых связей системы (0..20000).</param>
/// <param name="TariffBps">Пошлина маршрутов системы (0..2500).</param>
/// <param name="SandboxFlags">Флаги песочницы, применённые к котировке.</param>
public sealed record ExchangeQuote(
    string From,
    string To,
    decimal MidRate,
    decimal EffectiveRate,
    int SpreadBps,
    int FeeBps,
    int ValueFromBps,
    int ValueToBps,
    int InflationFromBps,
    int InflationToBps,
    int SystemIndex,
    long EpochDay,
    EconomyType Economy,
    int TradeVolumeBps,
    int TariffBps,
    CurrencySandboxFlags SandboxFlags);

/// <summary>Снимок курса для истории котировок.</summary>
/// <param name="Sequence">Порядковый номер снимка (с 1).</param>
/// <param name="EpochDay">День мира.</param>
/// <param name="From">Код исходной валюты.</param>
/// <param name="To">Код целевой валюты.</param>
/// <param name="MidRate">Средний курс.</param>
/// <param name="EffectiveRate">Эффективный курс с учётом спреда.</param>
/// <param name="SpreadBps">Спред, б.п.</param>
/// <param name="FeeBps">Комиссия, б.п.</param>
/// <param name="SystemIndex">Индекс системы.</param>
/// <param name="Economy">Тип экономики.</param>
public sealed record RateSnapshot(
    long Sequence,
    long EpochDay,
    string From,
    string To,
    decimal MidRate,
    decimal EffectiveRate,
    int SpreadBps,
    int FeeBps,
    int SystemIndex,
    EconomyType Economy);

/// <summary>Ограниченная история снимков курсов с детерминированной нумерацией.</summary>
public sealed class RateHistory
{
    private readonly List<RateSnapshot> _snapshots = new();

    /// <summary>Текущие снимки в порядке добавления (старые обрезаются до лимита).</summary>
    public IReadOnlyList<RateSnapshot> Snapshots => _snapshots;

    /// <summary>Число снимков.</summary>
    public int Count => _snapshots.Count;

    /// <summary>Добавляет снимок из котировки, присваивая следующий номер и подрезая историю.</summary>
    /// <param name="quote">Котировка обмена.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="quote"/> равен <see langword="null"/>.</exception>
    public RateSnapshot Add(ExchangeQuote quote)
    {
        ArgumentNullException.ThrowIfNull(quote);
        long next = _snapshots.Count == 0 ? 1L : _snapshots[^1].Sequence + 1L;
        var snapshot = new RateSnapshot(
            next,
            quote.EpochDay,
            quote.From,
            quote.To,
            quote.MidRate,
            quote.EffectiveRate,
            quote.SpreadBps,
            quote.FeeBps,
            quote.SystemIndex,
            quote.Economy);
        _snapshots.Add(snapshot);
        while (_snapshots.Count > CurrencyLimits.MaxHistorySnapshots)
        {
            _snapshots.RemoveAt(0);
        }

        return snapshot;
    }

    /// <summary>Добавляет готовый снимок (например, при загрузке сохранения), сохраняя его поля.</summary>
    /// <param name="snapshot">Снимок курса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    public void AddSnapshot(RateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshots.Add(snapshot);
        while (_snapshots.Count > CurrencyLimits.MaxHistorySnapshots)
        {
            _snapshots.RemoveAt(0);
        }
    }

    /// <summary>Возвращает последний снимок для пары валют или <see langword="null"/>.</summary>
    /// <param name="from">Код исходной валюты.</param>
    /// <param name="to">Код целевой валюты.</param>
    public RateSnapshot? Latest(string from, string to)
    {
        string normalizedFrom = CurrencyDefinition.NormalizeCode(from);
        string normalizedTo = CurrencyDefinition.NormalizeCode(to);
        for (int i = _snapshots.Count - 1; i >= 0; i--)
        {
            RateSnapshot snapshot = _snapshots[i];
            if (string.Equals(snapshot.From, normalizedFrom, StringComparison.Ordinal)
                && string.Equals(snapshot.To, normalizedTo, StringComparison.Ordinal))
            {
                return snapshot;
            }
        }

        return null;
    }

    /// <summary>Возвращает все снимки для пары валют в порядке добавления.</summary>
    /// <param name="from">Код исходной валюты.</param>
    /// <param name="to">Код целевой валюты.</param>
    public List<RateSnapshot> Series(string from, string to)
    {
        string normalizedFrom = CurrencyDefinition.NormalizeCode(from);
        string normalizedTo = CurrencyDefinition.NormalizeCode(to);
        var result = new List<RateSnapshot>();
        for (int i = 0; i < _snapshots.Count; i++)
        {
            RateSnapshot snapshot = _snapshots[i];
            if (string.Equals(snapshot.From, normalizedFrom, StringComparison.Ordinal)
                && string.Equals(snapshot.To, normalizedTo, StringComparison.Ordinal))
            {
                result.Add(snapshot);
            }
        }

        return result;
    }

    /// <summary>Очищает историю.</summary>
    public void Clear() => _snapshots.Clear();

    /// <summary>Создаёт глубокую копию истории.</summary>
    public RateHistory Clone()
    {
        var copy = new RateHistory();
        for (int i = 0; i < _snapshots.Count; i++)
        {
            copy._snapshots.Add(_snapshots[i]);
        }

        return copy;
    }
}

/// <summary>Результат проверки защиты от арбитража.</summary>
/// <param name="IsSafe">Безопасен ли маршрут (множитель не превышает 1 с допуском).</param>
/// <param name="Multiplier">Итоговый множитель кругового/треугольного маршрута после спреда и комиссий.</param>
/// <param name="Reason">Причина отказа (пустая, если безопасно).</param>
public sealed record ArbitrageCheck(bool IsSafe, decimal Multiplier, string Reason);

/// <summary>Детерминированная защита от арбитража: круговой обмен, треугольник и допуск.</summary>
public static class ArbitrageGuard
{
    /// <summary>Допуск сравнения множителя маршрута с единицей (погрешность округления курса).</summary>
    public const decimal Tolerance = 0.000001m;

    /// <summary>Множитель кругового обмена A→B→A по двум котировкам с учётом комиссий.</summary>
    /// <param name="forward">Котировка A→B.</param>
    /// <param name="reverse">Котировка B→A.</param>
    /// <exception cref="ArgumentNullException">Если котировка равна <see langword="null"/>.</exception>
    public static decimal NetRoundTripFactor(ExchangeQuote forward, ExchangeQuote reverse)
    {
        ArgumentNullException.ThrowIfNull(forward);
        ArgumentNullException.ThrowIfNull(reverse);
        decimal netForward = forward.EffectiveRate * (1m - (forward.FeeBps / 10000m));
        decimal netReverse = reverse.EffectiveRate * (1m - (reverse.FeeBps / 10000m));
        return Math.Round(netForward * netReverse, 12, MidpointRounding.AwayFromZero);
    }

    /// <summary>Проверяет пару котировок на отсутствие круговой арбитражной прибыли.</summary>
    /// <param name="forward">Котировка A→B.</param>
    /// <param name="reverse">Котировка B→A.</param>
    public static ArbitrageCheck CheckQuotes(ExchangeQuote forward, ExchangeQuote reverse)
    {
        decimal factor = NetRoundTripFactor(forward, reverse);
        bool safe = factor <= 1m + Tolerance;
        return new ArbitrageCheck(safe, factor, safe ? string.Empty : "Круговой обмен даёт прибыль без риска.");
    }

    /// <summary>Строит котировки A→B и B→A и проверяет круговой обмен.</summary>
    /// <param name="catalog">Каталог валют.</param>
    /// <param name="from">Код валюты A.</param>
    /// <param name="to">Код валюты B.</param>
    /// <param name="context">Контекст рынка.</param>
    /// <param name="tradeLinks">Торговые связи (необязательно).</param>
    /// <param name="rules">Правила обмена (необязательно).</param>
    /// <param name="sandboxFlags">Флаги песочницы.</param>
    /// <exception cref="ArgumentNullException">Если каталог или контекст равны <see langword="null"/>.</exception>
    public static ArbitrageCheck Check(
        CurrencyCatalog catalog,
        string from,
        string to,
        CurrencyMarketContext context,
        TradeNetwork? tradeLinks = null,
        CurrencyRules? rules = null,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(context);
        CurrencyResult<ExchangeQuote> forward = ExchangeRateEngine.Quote(
            catalog, from, to, context, tradeLinks, rules, sandboxFlags);
        if (!forward.Success || forward.Value is null)
        {
            return new ArbitrageCheck(false, 0m, forward.Message);
        }

        CurrencyResult<ExchangeQuote> reverse = ExchangeRateEngine.Quote(
            catalog, to, from, context, tradeLinks, rules, sandboxFlags);
        if (!reverse.Success || reverse.Value is null)
        {
            return new ArbitrageCheck(false, 0m, reverse.Message);
        }

        return CheckQuotes(forward.Value, reverse.Value);
    }

    /// <summary>Проверяет треугольный маршрут A→B→C→A на отсутствие арбитражной прибыли.</summary>
    /// <param name="catalog">Каталог валют.</param>
    /// <param name="a">Код валюты A.</param>
    /// <param name="b">Код валюты B.</param>
    /// <param name="c">Код валюты C.</param>
    /// <param name="context">Контекст рынка.</param>
    /// <param name="tradeLinks">Торговые связи (необязательно).</param>
    /// <param name="rules">Правила обмена (необязательно).</param>
    /// <param name="sandboxFlags">Флаги песочницы.</param>
    /// <exception cref="ArgumentNullException">Если каталог или контекст равны <see langword="null"/>.</exception>
    public static ArbitrageCheck CheckTriangle(
        CurrencyCatalog catalog,
        string a,
        string b,
        string c,
        CurrencyMarketContext context,
        TradeNetwork? tradeLinks = null,
        CurrencyRules? rules = null,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(context);
        CurrencyResult<ExchangeQuote> ab = ExchangeRateEngine.Quote(
            catalog, a, b, context, tradeLinks, rules, sandboxFlags);
        CurrencyResult<ExchangeQuote> bc = ExchangeRateEngine.Quote(
            catalog, b, c, context, tradeLinks, rules, sandboxFlags);
        CurrencyResult<ExchangeQuote> ca = ExchangeRateEngine.Quote(
            catalog, c, a, context, tradeLinks, rules, sandboxFlags);
        if (!ab.Success || ab.Value is null || !bc.Success || bc.Value is null || !ca.Success || ca.Value is null)
        {
            return new ArbitrageCheck(false, 0m, "Не удалось построить все плечи треугольного маршрута.");
        }

        decimal factor = Math.Round(
            NetLeg(ab.Value) * NetLeg(bc.Value) * NetLeg(ca.Value),
            12,
            MidpointRounding.AwayFromZero);
        bool safe = factor <= 1m + Tolerance;
        return new ArbitrageCheck(safe, factor, safe ? string.Empty : "Треугольный обмен даёт прибыль без риска.");
    }

    private static decimal NetLeg(ExchangeQuote quote)
        => quote.EffectiveRate * (1m - (quote.FeeBps / 10000m));
}

/// <summary>
/// Детерминированная модель курсов валют: базовая стоимость, фракция, экономика, система,
/// инфляция, волатильность и торговые связи превращаются в котировку со спредом и комиссией.
/// </summary>
/// <remarks>
/// <para>
/// Все множители считаются в целых базисных пунктах из <see cref="CurrencySeeds"/> с
/// SplitMix64-финализатором и FNV-1a-хешем тегов <see cref="DarkSpace.Core.Utils.SeedHelper"/>. Одинаковый мировой сид,
/// каталог, контекст рынка, сеть связей и правила всегда дают одну и ту же котировку.
/// </para>
/// <para>
/// Защита от арбитража встроена в обычные котировки: минимальный спред
/// (<see cref="CurrencyRules.MinSpreadBps"/>) и комиссия гарантируют, что круговой обмен
/// A→B→A и треугольный A→B→C→A теряют деньги; <see cref="ArbitrageGuard"/> проверяет это явно.
/// Песочные флаги <see cref="CurrencySandboxFlags.FixedRates"/>, <see cref="CurrencySandboxFlags.NoSpread"/>
/// и <see cref="CurrencySandboxFlags.NoFees"/> отключают шум, спред и комиссию соответственно.
/// </para>
/// </remarks>
public static class ExchangeRateEngine
{
    /// <summary>Число базисных пунктов в единице (10000 = 100%).</summary>
    public const int Bps = 10000;

    /// <summary>Рассчитывает детерминированную котировку обмена.</summary>
    /// <param name="catalog">Каталог валют.</param>
    /// <param name="fromCode">Код исходной валюты.</param>
    /// <param name="toCode">Код целевой валюты.</param>
    /// <param name="context">Контекст рынка (мир, система, станция, экономика, фракция, день).</param>
    /// <param name="tradeLinks">Торговые связи мира (необязательно).</param>
    /// <param name="rules">Правила обмена (необязательно, по умолчанию <see cref="CurrencyRules"/>).</param>
    /// <param name="sandboxFlags">Флаги песочницы (необязательно).</param>
    /// <returns>Котировка или отказ с кодом и русским текстом причины.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="catalog"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static CurrencyResult<ExchangeQuote> Quote(
        CurrencyCatalog catalog,
        string fromCode,
        string toCode,
        CurrencyMarketContext context,
        TradeNetwork? tradeLinks = null,
        CurrencyRules? rules = null,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(fromCode) || string.IsNullOrWhiteSpace(toCode))
        {
            return CurrencyMessages.Fail<ExchangeQuote>(CurrencyErrorCode.InvalidCode);
        }

        CurrencyDefinition? from = catalog.Find(fromCode);
        if (from is null)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(
                CurrencyErrorCode.UnknownCurrency,
                "Исходная валюта не найдена: " + fromCode.Trim() + ".");
        }

        CurrencyDefinition? to = catalog.Find(toCode);
        if (to is null)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(
                CurrencyErrorCode.UnknownCurrency,
                "Целевая валюта не найдена: " + toCode.Trim() + ".");
        }

        if (context.SystemIndex < 0 || context.SystemIndex > 4095
            || context.EpochDay < 0
            || !Enum.IsDefined(typeof(EconomyType), context.Economy)
            || !Enum.IsDefined(typeof(FactionType), context.Faction))
        {
            return CurrencyMessages.Fail<ExchangeQuote>(CurrencyErrorCode.InvalidContext);
        }

        CurrencyRules effectiveRules = rules is null ? new CurrencyRules() : rules.Clone();
        effectiveRules.Normalize();
        CurrencySandboxFlags sandbox = CurrencySandboxPolicy.Normalize(sandboxFlags);
        int tradeVolumeBps = tradeLinks is null ? 0 : tradeLinks.TotalVolumeBps(context.SystemIndex);
        int tariffBps = tradeLinks is null ? 0 : tradeLinks.WeightedTariffBps(context.SystemIndex);

        if (string.Equals(from.Code, to.Code, StringComparison.Ordinal))
        {
            return CurrencyResult<ExchangeQuote>.Ok(new ExchangeQuote(
                from.Code,
                to.Code,
                1m,
                1m,
                0,
                0,
                Bps,
                Bps,
                Bps,
                Bps,
                context.SystemIndex,
                context.EpochDay,
                context.Economy,
                tradeVolumeBps,
                tariffBps,
                sandbox));
        }

        if (!from.IsConvertibleToCredits || !to.IsConvertibleToCredits)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(CurrencyErrorCode.CurrencyNotConvertible);
        }

        ulong root = CurrencySeeds.Root(context.WorldSeed);
        decimal fromValue = UnitValueInCredits(
            root, from, context, tradeLinks, effectiveRules, sandbox, out int inflationFromBps);
        decimal toValue = UnitValueInCredits(
            root, to, context, tradeLinks, effectiveRules, sandbox, out int inflationToBps);
        if (toValue <= 0m || fromValue <= 0m)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(CurrencyErrorCode.InvalidQuote);
        }

        decimal mid = CurrencyMath.RoundRate(fromValue / toValue);
        if (mid < effectiveRules.MinRate)
        {
            mid = effectiveRules.MinRate;
        }
        else if (mid > effectiveRules.MaxRate)
        {
            mid = effectiveRules.MaxRate;
        }

        if (mid <= 0m)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(CurrencyErrorCode.InvalidQuote);
        }

        ulong fromKey = CurrencySeeds.HashCode(from.Code);
        ulong toKey = CurrencySeeds.HashCode(to.Code);
        ulong pairKey = CurrencySeeds.PackPair(fromKey, toKey);
        int spreadBps = ComputeSpreadBps(
            root, from, to, pairKey, context, tradeVolumeBps, effectiveRules, sandbox);
        int feeBps = ComputeFeeBps(
            root, from, to, pairKey, context, tariffBps, effectiveRules, sandbox);
        decimal effectiveRate = CurrencyMath.RoundRate(mid * (Bps - spreadBps) / Bps);
        if (effectiveRate <= 0m)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(CurrencyErrorCode.InvalidQuote);
        }

        int fromComposite = CompositeValueBps(root, from, context, tradeLinks, effectiveRules, sandbox);
        int toComposite = CompositeValueBps(root, to, context, tradeLinks, effectiveRules, sandbox);
        return CurrencyResult<ExchangeQuote>.Ok(new ExchangeQuote(
            from.Code,
            to.Code,
            mid,
            effectiveRate,
            spreadBps,
            feeBps,
            fromComposite,
            toComposite,
            inflationFromBps,
            inflationToBps,
            context.SystemIndex,
            context.EpochDay,
            context.Economy,
            tradeVolumeBps,
            tariffBps,
            sandbox));
    }

    private static decimal UnitValueInCredits(
        ulong root,
        CurrencyDefinition definition,
        CurrencyMarketContext context,
        TradeNetwork? links,
        CurrencyRules rules,
        CurrencySandboxFlags sandbox,
        out int inflationFactorBps)
    {
        inflationFactorBps = Bps;
        if (CurrencySandboxPolicy.HasFixedRates(sandbox))
        {
            return definition.BaseCredits;
        }

        int faction = FactionFactorBps(root, definition, context);
        int economy = EconomyFactorBps(root, definition, context);
        int system = SystemFactorBps(root, definition, context);
        int inflation = InflationFactorBps(root, definition, context, rules);
        int trade = TradeFactorBps(root, definition, context, links);
        int volatility = VolatilityFactorBps(root, definition, context);
        inflationFactorBps = inflation;

        decimal value = definition.BaseCredits;
        value *= faction / (decimal)Bps;
        value *= economy / (decimal)Bps;
        value *= system / (decimal)Bps;
        value *= inflation / (decimal)Bps;
        value *= trade / (decimal)Bps;
        value *= volatility / (decimal)Bps;
        if (value < 0.000001m)
        {
            value = 0.000001m;
        }
        else if (value > 1_000_000_000m)
        {
            value = 1_000_000_000m;
        }

        return value;
    }

    private static int FactionFactorBps(ulong root, CurrencyDefinition definition, CurrencyMarketContext context)
    {
        ulong codeKey = CurrencySeeds.HashCode(definition.Code);
        ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.MarketValue, codeKey, 0L, 1);
        if (definition.IssuerFaction is null)
        {
            return Bps + CurrencySeeds.Range(hash, -100, 151);
        }

        if (definition.IssuerFaction.Value == context.Faction)
        {
            return 10500 + CurrencySeeds.Range(hash, 0, 251);
        }

        return 8500 + CurrencySeeds.Range(hash, 0, 1201);
    }

    private static int EconomyFactorBps(ulong root, CurrencyDefinition definition, CurrencyMarketContext context)
    {
        int table = EconomyDemandBps(definition.Kind, context.Economy);
        ulong codeKey = CurrencySeeds.HashCode(definition.Code);
        ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.MarketValue, codeKey, 0L, 2);
        int jitter = CurrencySeeds.Range(hash, -150, 151);
        return Math.Clamp(table + jitter, 5000, 20000);
    }

    private static int EconomyDemandBps(CurrencyKind kind, EconomyType economy) => (kind, economy) switch
    {
        (CurrencyKind.Major, EconomyType.Technocratic) => 10200,
        (CurrencyKind.Major, EconomyType.Religious) => 9900,
        (CurrencyKind.Major, EconomyType.Military) => 10100,
        (CurrencyKind.Major, EconomyType.Pirate) => 9500,
        (CurrencyKind.Major, _) => 10000,

        (CurrencyKind.Relic, EconomyType.Religious) => 13000,
        (CurrencyKind.Relic, EconomyType.Military) => 8500,
        (CurrencyKind.Relic, EconomyType.Pirate) => 9000,
        (CurrencyKind.Relic, EconomyType.Technocratic) => 9800,
        (CurrencyKind.Relic, EconomyType.Industrial) => 9500,
        (CurrencyKind.Relic, _) => 10000,

        (CurrencyKind.Crystal, EconomyType.Pirate) => 13000,
        (CurrencyKind.Crystal, EconomyType.Technocratic) => 11500,
        (CurrencyKind.Crystal, EconomyType.Religious) => 8500,
        (CurrencyKind.Crystal, EconomyType.Military) => 10500,
        (CurrencyKind.Crystal, EconomyType.Agricultural) => 9700,
        (CurrencyKind.Crystal, _) => 10000,

        (CurrencyKind.Local, EconomyType.Agricultural) => 10500,
        (CurrencyKind.Local, EconomyType.Technocratic) => 9800,
        (CurrencyKind.Local, EconomyType.Military) => 10200,
        (CurrencyKind.Local, EconomyType.Pirate) => 10300,
        (CurrencyKind.Local, _) => 10000,

        (CurrencyKind.Faction, EconomyType.Military) => 10400,
        (CurrencyKind.Faction, EconomyType.Technocratic) => 10300,
        (CurrencyKind.Faction, EconomyType.Industrial) => 10100,
        (CurrencyKind.Faction, EconomyType.Pirate) => 9700,
        (CurrencyKind.Faction, _) => 10000,

        (CurrencyKind.Station, EconomyType.Technocratic) => 10400,
        (CurrencyKind.Station, EconomyType.Military) => 10300,
        (CurrencyKind.Station, EconomyType.Industrial) => 10200,
        (CurrencyKind.Station, EconomyType.Pirate) => 10100,
        (CurrencyKind.Station, EconomyType.Agricultural) => 9800,
        (CurrencyKind.Station, _) => 10000,

        (CurrencyKind.Crypto, EconomyType.Pirate) => 11500,
        (CurrencyKind.Crypto, EconomyType.Technocratic) => 10800,
        (CurrencyKind.Crypto, EconomyType.Industrial) => 10200,
        (CurrencyKind.Crypto, EconomyType.Military) => 10200,
        (CurrencyKind.Crypto, EconomyType.Agricultural) => 9500,
        (CurrencyKind.Crypto, EconomyType.Religious) => 9000,
        _ => 10000,
    };

    private static int SystemFactorBps(ulong root, CurrencyDefinition definition, CurrencyMarketContext context)
    {
        ulong codeKey = CurrencySeeds.HashCode(definition.Code);
        ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.MarketValue, codeKey, context.SystemIndex, 3);
        int factor = Bps + CurrencySeeds.Range(hash, -700, 701);
        if (definition.IssuerSystem == context.SystemIndex)
        {
            factor += 500;
        }

        if (definition.Kind == CurrencyKind.Station
            && definition.IssuerStation != 0
            && definition.IssuerStation == context.StationId)
        {
            factor += 700;
        }

        return Math.Clamp(factor, 5000, 20000);
    }

    private static int InflationFactorBps(
        ulong root,
        CurrencyDefinition definition,
        CurrencyMarketContext context,
        CurrencyRules rules)
    {
        int monthly = definition.AnnualInflationBps / 12;
        if (monthly <= 0 || context.EpochDay <= 0)
        {
            return Bps;
        }

        ulong codeKey = CurrencySeeds.HashCode(definition.Code);
        long period = context.EpochDay / rules.InflationPeriodDays;
        if (period <= 0)
        {
            return Bps;
        }

        ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.MarketInflation, codeKey, period, 0);
        int wave = CurrencySeeds.Range(hash, 0, Math.Max(1, (monthly / 2) + 1));
        int periodInflation = monthly + wave;
        long shift = period > 1000000L ? long.MaxValue : period * (long)periodInflation;
        int clampedShift = (int)Math.Min(rules.MaxInflationShiftBps, shift);
        return Math.Clamp(Bps - clampedShift, 1000, Bps);
    }

    private static int TradeFactorBps(
        ulong root,
        CurrencyDefinition definition,
        CurrencyMarketContext context,
        TradeNetwork? links)
    {
        if (links is null)
        {
            return Bps;
        }

        List<TradeLink> connected = links.LinksFor(context.SystemIndex);
        if (connected.Count == 0)
        {
            return Bps;
        }

        ulong codeKey = CurrencySeeds.HashCode(definition.Code);
        long weighted = 0;
        long totalVolume = 0;
        for (int i = 0; i < connected.Count; i++)
        {
            TradeLink link = connected[i];
            int neighbor = link.FromSystem == context.SystemIndex ? link.ToSystem : link.FromSystem;
            int weight = Math.Max(1, link.VolumeBps);
            ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.TradeLink, codeKey, neighbor, 4);
            int delta = CurrencySeeds.Range(hash, -300, 501);
            weighted += (long)delta * weight;
            totalVolume += weight;
        }

        if (totalVolume <= 0)
        {
            return Bps;
        }

        int average = (int)(weighted / totalVolume);
        return Math.Clamp(Bps + average, 8500, 11500);
    }

    private static int VolatilityFactorBps(ulong root, CurrencyDefinition definition, CurrencyMarketContext context)
    {
        ulong codeKey = CurrencySeeds.HashCode(definition.Code);
        if (definition.Kind == CurrencyKind.Crypto)
        {
            long week = context.EpochDay / 7;
            ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.CryptoVolatility, codeKey, week, 5);
            return Bps + CurrencySeeds.Range(hash, -900, 901);
        }

        if (definition.Kind is CurrencyKind.Local or CurrencyKind.Station)
        {
            long month = context.EpochDay / 30;
            ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.CryptoVolatility, codeKey, month, 6);
            return Bps + CurrencySeeds.Range(hash, -200, 201);
        }

        return Bps;
    }

    private static int CompositeValueBps(
        ulong root,
        CurrencyDefinition definition,
        CurrencyMarketContext context,
        TradeNetwork? links,
        CurrencyRules rules,
        CurrencySandboxFlags sandbox)
    {
        if (CurrencySandboxPolicy.HasFixedRates(sandbox))
        {
            return Bps;
        }

        int faction = FactionFactorBps(root, definition, context);
        int economy = EconomyFactorBps(root, definition, context);
        int system = SystemFactorBps(root, definition, context);
        int inflation = InflationFactorBps(root, definition, context, rules);
        int trade = TradeFactorBps(root, definition, context, links);
        int volatility = VolatilityFactorBps(root, definition, context);
        decimal product = (decimal)faction * economy / Bps;
        product = product * system / Bps;
        product = product * inflation / Bps;
        product = product * trade / Bps;
        product = product * volatility / Bps;
        return (int)Math.Clamp(Math.Round(product, 0, MidpointRounding.AwayFromZero), 1m, 1_000_000m);
    }

    private static int ComputeSpreadBps(
        ulong root,
        CurrencyDefinition from,
        CurrencyDefinition to,
        ulong pairKey,
        CurrencyMarketContext context,
        int tradeVolumeBps,
        CurrencyRules rules,
        CurrencySandboxFlags sandbox)
    {
        if (CurrencySandboxPolicy.HasNoSpread(sandbox))
        {
            return 0;
        }

        int baseSpread = KindSpreadBps(from.Kind) + KindSpreadBps(to.Kind);
        ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.MarketSpread, pairKey, context.SystemIndex, 0);
        int jitter = CurrencySeeds.Range(hash, -20, 51);
        int liquidityDiscount = Math.Min(60, tradeVolumeBps / 30);
        int spread = baseSpread + jitter - liquidityDiscount;
        return Math.Clamp(spread, rules.MinSpreadBps, rules.MaxSpreadBps);
    }

    private static int KindSpreadBps(CurrencyKind kind) => kind switch
    {
        CurrencyKind.Major => 30,
        CurrencyKind.Relic => 90,
        CurrencyKind.Crystal => 100,
        CurrencyKind.Local => 120,
        CurrencyKind.Faction => 80,
        CurrencyKind.Station => 140,
        CurrencyKind.Crypto => 220,
        _ => 100,
    };

    private static int ComputeFeeBps(
        ulong root,
        CurrencyDefinition from,
        CurrencyDefinition to,
        ulong pairKey,
        CurrencyMarketContext context,
        int tariffBps,
        CurrencyRules rules,
        CurrencySandboxFlags sandbox)
    {
        if (CurrencySandboxPolicy.HasNoFees(sandbox))
        {
            return 0;
        }

        ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.MarketFee, pairKey, context.SystemIndex, 0);
        int jitter = CurrencySeeds.Range(hash, 0, 11);
        int fee = rules.BaseExchangeFeeBps + KindFeeBps(from.Kind) + KindFeeBps(to.Kind) + tariffBps + jitter;
        return Math.Clamp(fee, 0, rules.MaxExchangeFeeBps);
    }

    private static int KindFeeBps(CurrencyKind kind) => kind switch
    {
        CurrencyKind.Major => 0,
        CurrencyKind.Relic => 20,
        CurrencyKind.Crystal => 25,
        CurrencyKind.Local => 35,
        CurrencyKind.Faction => 30,
        CurrencyKind.Station => 45,
        CurrencyKind.Crypto => 90,
        _ => 25,
    };
}
