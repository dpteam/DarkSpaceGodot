using System;

namespace DarkSpace.Core.Sectants;

/// <summary>Результат сделки или добычи пряности.</summary>
public readonly struct SpiceTradeResult
{
    /// <summary>Создаёт результат операции с пряностью.</summary>
    public SpiceTradeResult(
        bool success,
        string spiceId,
        int units,
        int unitPrice,
        long totalCredits,
        int stock,
        bool isContraband,
        string message)
    {
        Success = success;
        SpiceId = spiceId ?? string.Empty;
        Units = units;
        UnitPrice = unitPrice;
        TotalCredits = totalCredits;
        Stock = stock;
        IsContraband = isContraband;
        Message = message ?? string.Empty;
    }

    /// <summary>Операция удалась.</summary>
    public bool Success { get; }

    /// <summary>Идентификатор пряности.</summary>
    public string SpiceId { get; }

    /// <summary>Количество единиц.</summary>
    public int Units { get; }

    /// <summary>Локальная цена за единицу.</summary>
    public int UnitPrice { get; }

    /// <summary>Сумма сделки в кредитах (0 при добыче/краже).</summary>
    public long TotalCredits { get; }

    /// <summary>Запас после операции.</summary>
    public int Stock { get; }

    /// <summary>Пряность контрабандная.</summary>
    public bool IsContraband { get; }

    /// <summary>Лорное сообщение.</summary>
    public string Message { get; }
}

/// <summary>
/// Детерминированная система пряности (редкого ресурса-валюты) с локальными названиями и ценами.
/// </summary>
/// <remarks>
/// Пряность живёт отдельно от 17 базовых товаров и не меняет их каталог. Цены и названия зависят
/// только от мирового сида, идентификатора сорта и номера региона.
/// </remarks>
public sealed class SpiceSystem
{
    private const int MinDemandPermille = 100;
    private const int MaxDemandPermille = 3000;
    private const int MaxTradeUnits = 100_000;

    private readonly ulong _root;
    private readonly SpiceState _state;

    private SpiceSystem(ulong root, SpiceState state)
    {
        _root = root;
        _state = state;
        _state.Normalize();
    }

    /// <summary>Создаёт систему с пустым состоянием.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки версий или <see langword="null"/>.</param>
    public static SpiceSystem Create(ulong worldSeed, SectantConfig? config = null)
    {
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        ulong root = SectantSeeds.Root(worldSeed, safe.ContentVersion, safe.RulesetVersion);
        return new SpiceSystem(root, new SpiceState());
    }

    /// <summary>Восстанавливает систему из состояния.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="state">Состояние пряности.</param>
    /// <param name="config">Настройки версий или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static SpiceSystem FromState(ulong worldSeed, SpiceState state, SectantConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        ulong root = SectantSeeds.Root(worldSeed, safe.ContentVersion, safe.RulesetVersion);
        return new SpiceSystem(root, state.Clone());
    }

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public SpiceState CaptureState() => _state.Clone();

    /// <summary>Кредитов получено продажей пряности всего.</summary>
    public long CreditsEarned => _state.CreditsEarned;

    /// <summary>Изъято контрабандной пряности всего.</summary>
    public int SeizedUnits => _state.SeizedUnits;

    /// <summary>Всего актов добычи.</summary>
    public int Harvests => _state.Harvests;

    /// <summary>Возвращает локальное название сорта в регионе.</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    /// <param name="regionIndex">Индекс региона/мира.</param>
    public string GetLocalName(string spiceId, int regionIndex)
    {
        SpiceDefinition def = SpiceCatalog.Get(spiceId);
        ulong hash = SectantSeeds.For(
            _root,
            SectantSeedPurpose.SpiceName,
            SectantSeeds.PackText(def.Id),
            regionIndex,
            0);
        int index = SectantSeeds.Range(hash, 0, def.LocalNames.Length);
        return def.LocalNames[index];
    }

    /// <summary>Возвращает локальную цену за единицу с учётом спроса.</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    /// <param name="regionIndex">Индекс региона/мира.</param>
    /// <param name="demandPermille">Спрос в permille (100…3000, по умолчанию 1000).</param>
    public int GetLocalPrice(string spiceId, int regionIndex, int demandPermille = 1000)
    {
        SpiceDefinition def = SpiceCatalog.Get(spiceId);
        int demand = Math.Clamp(demandPermille, MinDemandPermille, MaxDemandPermille);
        ulong hash = SectantSeeds.For(
            _root,
            SectantSeedPurpose.SpicePrice,
            SectantSeeds.PackText(def.Id),
            regionIndex,
            0);
        int factor = SectantSeeds.Range(hash, 900, 1101);
        long price = (long)def.BasePrice * factor / 1000L * demand / 1000L;
        return (int)Math.Clamp(price, 1L, 1_000_000L);
    }

    /// <summary>Добывает пряность в запас.</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    /// <param name="units">Количество единиц (1…100000).</param>
    public SpiceTradeResult Harvest(string spiceId, int units)
    {
        SpiceDefinition? def = SpiceCatalog.Find(spiceId);
        if (def is null || units <= 0 || units > MaxTradeUnits)
        {
            return Fail(spiceId, units, "Неверный сорт или количество пряности.");
        }

        SpiceStockEntry entry = GetOrAdd(def.Id);
        entry.Stock = Math.Min(SpiceState.MaxStockPerSpice, entry.Stock + units);
        _state.Harvests = Math.Min(int.MaxValue, _state.Harvests + 1);
        return new SpiceTradeResult(
            true,
            def.Id,
            units,
            GetLocalPrice(def.Id, 0),
            0,
            entry.Stock,
            def.IsContraband,
            $"Добыто: {def.Name} × {units}.");
    }

    /// <summary>Покупает или продаёт пряность по локальной цене.</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    /// <param name="units">Количество единиц.</param>
    /// <param name="sell"><see langword="true"/> — продажа, иначе покупка.</param>
    /// <param name="regionIndex">Индекс региона/мира.</param>
    public SpiceTradeResult TryTrade(string spiceId, int units, bool sell, int regionIndex = 0)
    {
        SpiceDefinition? def = SpiceCatalog.Find(spiceId);
        if (def is null || units <= 0 || units > MaxTradeUnits)
        {
            return Fail(spiceId, units, "Неверный сорт или количество пряности.");
        }

        SpiceStockEntry entry = GetOrAdd(def.Id);
        if (sell && entry.Stock < units)
        {
            return new SpiceTradeResult(
                false,
                def.Id,
                units,
                GetLocalPrice(def.Id, regionIndex),
                0,
                entry.Stock,
                def.IsContraband,
                "Недостаточно пряности на борту.");
        }

        int unitPrice = GetLocalPrice(def.Id, regionIndex);
        long total = (long)unitPrice * units;
        if (sell)
        {
            entry.Stock -= units;
            _state.CreditsEarned = Math.Min(1_000_000_000_000L, _state.CreditsEarned + total);
        }
        else
        {
            entry.Stock = Math.Min(SpiceState.MaxStockPerSpice, entry.Stock + units);
        }

        entry.Traded = Math.Min(int.MaxValue, entry.Traded + units);
        string action = sell ? "продано" : "куплено";
        return new SpiceTradeResult(
            true,
            def.Id,
            units,
            unitPrice,
            total,
            entry.Stock,
            def.IsContraband,
            $"{def.Name} {action}: {units} × {unitPrice} кр.");
    }

    /// <summary>Крадёт пряность (например, у пиратов или Сектантов).</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    /// <param name="units">Количество единиц.</param>
    public SpiceTradeResult Steal(string spiceId, int units)
    {
        SpiceDefinition? def = SpiceCatalog.Find(spiceId);
        if (def is null || units <= 0 || units > MaxTradeUnits)
        {
            return Fail(spiceId, units, "Неверный сорт или количество пряности.");
        }

        SpiceStockEntry entry = GetOrAdd(def.Id);
        entry.Stock = Math.Min(SpiceState.MaxStockPerSpice, entry.Stock + units);
        entry.Stolen = Math.Min(int.MaxValue, entry.Stolen + units);
        return new SpiceTradeResult(
            true,
            def.Id,
            units,
            GetLocalPrice(def.Id, 0),
            0,
            entry.Stock,
            def.IsContraband,
            $"Украдено: {def.Name} × {units}.");
    }

    /// <summary>Изымает всю контрабандную пряность из запаса.</summary>
    public int SeizeContraband()
    {
        int seized = 0;
        for (int i = 0; i < _state.Stock.Count; i++)
        {
            SpiceStockEntry entry = _state.Stock[i];
            SpiceDefinition? def = SpiceCatalog.Find(entry.SpiceId);
            if (def is null || !def.IsContraband || entry.Stock <= 0)
            {
                continue;
            }

            seized += entry.Stock;
            entry.Stock = 0;
        }

        _state.SeizedUnits = Math.Min(int.MaxValue, _state.SeizedUnits + seized);
        return seized;
    }

    /// <summary>Возвращает текущий запас сорта.</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    public int GetStock(string spiceId)
        => SpiceCatalog.Find(spiceId) is null ? 0 : _state.Find(spiceId)?.Stock ?? 0;

    /// <summary>Возвращает прибавку к двигателям от сорта в permille.</summary>
    public static int GetEngineBoostPermille(string spiceId) => SpiceCatalog.Get(spiceId).EngineBoostPermille;

    /// <summary>Возвращает прибавку к росту колонии от сорта в permille.</summary>
    public static int GetColonyBonusPermille(string spiceId) => SpiceCatalog.Get(spiceId).ColonyBonusPermille;

    /// <summary>Возвращает прибавку к награде за миссии от сорта в permille.</summary>
    public static int GetMissionRewardPermille(string spiceId) => SpiceCatalog.Get(spiceId).MissionRewardPermille;

    /// <summary>Проверяет, является ли сорт контрабандой.</summary>
    public static bool IsContraband(string spiceId) => SpiceCatalog.Get(spiceId).IsContraband;

    /// <summary>Переводит единицы пряности в кредиты по локальной цене (альтернатива валюте).</summary>
    /// <param name="spiceId">Идентификатор пряности.</param>
    /// <param name="units">Количество единиц.</param>
    /// <param name="regionIndex">Индекс региона/мира.</param>
    public int SpiceToCredits(string spiceId, int units, int regionIndex = 0)
    {
        if (units <= 0)
        {
            return 0;
        }

        int price = GetLocalPrice(spiceId, regionIndex);
        long total = (long)price * units;
        return (int)Math.Clamp(total, 0L, 1_000_000_000L);
    }

    private SpiceStockEntry GetOrAdd(string spiceId)
    {
        SpiceStockEntry? existing = _state.Find(spiceId);
        if (existing is not null)
        {
            return existing;
        }

        var entry = new SpiceStockEntry { SpiceId = spiceId };
        _state.Stock.Add(entry);
        return entry;
    }

    private static SpiceTradeResult Fail(string spiceId, int units, string message)
        => new(false, spiceId, units, 0, 0, 0, false, message);
}