using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Состояние валютного модуля мира: каталог, кошельки, история курсов, торговые связи
/// и реестр Архикоина.
/// </summary>
/// <remarks>
/// Контейнер — чистые данные без привязки к симуляции, UI и сети. Полностью
/// восстанавливается из <see cref="CurrencySaveState"/> (JSON, схема 1) и создаётся
/// детерминированно по мировому сиду через <see cref="Create"/>.
/// </remarks>
public sealed class CurrencyWorldState
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Версия контента валютного каталога.</summary>
    public int ContentVersion { get; set; } = CurrencySeeds.ContentVersion;

    /// <summary>Абсолютный день мира.</summary>
    public long EpochDay { get; set; }

    /// <summary>Флаги песочницы мира (ненулевые — песочное состояние).</summary>
    public CurrencySandboxFlags SandboxFlags { get; set; }

    /// <summary>Каталог валют мира.</summary>
    public CurrencyCatalog Catalog { get; set; } = CurrencyCatalog.CreateBase();

    /// <summary>Кошельки мира.</summary>
    public List<CurrencyWallet> Wallets { get; } = new();

    /// <summary>История курсов мира.</summary>
    public RateHistory RateHistory { get; set; } = new();

    /// <summary>Реестр Архикоина мира.</summary>
    public ArchicoinLedger Archicoin { get; set; } = ArchicoinLedger.CreateGenesis(0);

    /// <summary>Сеть торговых связей мира.</summary>
    public TradeNetwork TradeLinks { get; set; } = new();

    /// <summary>Правила обмена мира.</summary>
    public CurrencyRules Rules { get; set; } = new();

    /// <summary>
    /// Создаёт детерминированное состояние мира по сиду: каталог с локальными валютами,
    /// кольцевую сеть торговых связей, генезис Архикоина и пустой список кошельков.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="sandboxFlags">Флаги песочницы (по умолчанию обычный режим).</param>
    /// <param name="archicoinRules">Правила Архикоина (<see langword="null"/> — по умолчанию).</param>
    public static CurrencyWorldState Create(
        ulong worldSeed,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None,
        ArchicoinRules? archicoinRules = null)
    {
        CurrencySandboxFlags normalizedFlags = CurrencySandboxPolicy.Normalize(sandboxFlags);
        return new CurrencyWorldState
        {
            WorldSeed = worldSeed,
            ContentVersion = CurrencySeeds.ContentVersion,
            SandboxFlags = normalizedFlags,
            Catalog = CurrencyCatalog.CreateForWorld(worldSeed),
            RateHistory = new RateHistory(),
            Archicoin = ArchicoinLedger.CreateGenesis(worldSeed, archicoinRules),
            TradeLinks = TradeNetwork.CreateForWorld(worldSeed),
            Rules = new CurrencyRules(),
        };
    }

    /// <summary>Добавляет кошелёк, отклоняя дубликат идентификатора и несовпадение режима песочницы.</summary>
    /// <param name="wallet">Кошелёк.</param>
    /// <returns>Результат со значением или отказ.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="wallet"/> равен <see langword="null"/>.</exception>
    public CurrencyResult<CurrencyWallet> AddWallet(CurrencyWallet wallet)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        if (FindWallet(wallet.Id) is not null)
        {
            return CurrencyMessages.Fail<CurrencyWallet>(
                CurrencyErrorCode.DuplicateWallet, "Кошелёк с таким идентификатором уже добавлен.");
        }

        bool sandboxState = CurrencySandboxPolicy.IsSandbox(SandboxFlags);
        if (wallet.IsSandbox != sandboxState)
        {
            return CurrencyMessages.Fail<CurrencyWallet>(
                CurrencyErrorCode.SandboxRestricted,
                "Режим кошелька не совпадает с режимом состояния мира (обычный или песочный).");
        }

        if (Wallets.Count >= CurrencyLimits.MaxWallets)
        {
            return CurrencyMessages.Fail<CurrencyWallet>(
                CurrencyErrorCode.InvalidState, "Список кошельков мира переполнен.");
        }

        Wallets.Add(wallet);
        return CurrencyResult<CurrencyWallet>.Ok(wallet);
    }

    /// <summary>Находит кошелёк по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор кошелька.</param>
    public CurrencyWallet? FindWallet(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        for (int i = 0; i < Wallets.Count; i++)
        {
            if (string.Equals(Wallets[i].Id, trimmed, StringComparison.Ordinal))
            {
                return Wallets[i];
            }
        }

        return null;
    }

    /// <summary>Создаёт сервис обмена, использующий историю курсов этого мира.</summary>
    /// <param name="rules">Правила обмена (<see langword="null"/> — правила мира).</param>
    public CurrencyExchangeService CreateExchangeService(CurrencyRules? rules = null)
        => new(
            Catalog,
            WorldSeed,
            rules ?? Rules,
            TradeLinks,
            SandboxFlags,
            RateHistory);

    /// <summary>Создаёт контекст рынка для системы/экономики/фракции этого мира.</summary>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="economy">Тип экономики.</param>
    /// <param name="faction">Доминирующая фракция.</param>
    /// <param name="stationId">Идентификатор станции (0 — без привязки).</param>
    public CurrencyMarketContext CreateContext(
        int systemIndex,
        EconomyType economy,
        FactionType faction,
        ulong stationId = 0)
        => new()
        {
            WorldSeed = WorldSeed,
            SystemIndex = systemIndex,
            StationId = stationId,
            Economy = economy,
            Faction = faction,
            EpochDay = EpochDay,
        };
}
