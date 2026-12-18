using System;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Валютная биржа хаба станции: обменный терминал в зале, панель
/// <see cref="CurrencyExchangePanel"/> и мост «панель → ядро → кошелёк игры».
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкое представление: она поднимает <see cref="CurrencyExchangePanel.ExchangeRequested"/>
/// и <see cref="CurrencyExchangePanel.ArchicoinMineRequested"/>, а операцию выполняет эта интеграция
/// через <see cref="DarkSpace.Gameplay.GameContext.Currency"/>. Перед открытием кредиты игры
/// (предрейсовый кошелёк или кредиты смены в доке) сверяются с журналом кошелька, после успешного
/// обмена — возвращаются в игру и файл кошелька, поэтому панель и полёт видят один баланс.
/// </para>
/// <para>
/// Курсы читаются «на месте»: контекст рынка строится по системе, экономике и фракции станции
/// (<see cref="HubCurrencySession.CreateStationContext"/>), а не по глобальным константам, поэтому
/// на разных станциях биржа показывает разные котировки одной и той же пары.
/// </para>
/// <para>
/// Бесшовный мир: терминал — обычная интерактивная точка той же сцены станции (без загрузок и
/// подмены сцен), панель живёт на общем слое модалок хаба; в доке она открывается поверх полёта и
/// не останавливает симуляцию сама — кредиты смены берутся из привязанного кошелька верфи.
/// </para>
/// </remarks>
public sealed partial class StationHubController
{
    /// <summary>Стабильный идентификатор обменного терминала хаба.</summary>
    public const string CurrencyTerminalId = "currency_terminal";

    private const string CurrencyLogCategory = "HubCurrency";

    private CurrencyExchangePanel? _currencyPanel;

    /// <summary>
    /// Создаёт панель биржи на слое модалок хаба и подписывается на её события.
    /// Вызывается из конструктора контроллера.
    /// </summary>
    private void SetupCurrencyExchange()
    {
        _currencyPanel = new CurrencyExchangePanel { Name = "HubCurrencyExchange" };
        _uiLayer.AddChild(_currencyPanel);
        _currencyPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _currencyPanel.Closed += OnCurrencyClosed;
        _currencyPanel.ExchangeRequested += OnCurrencyExchangeRequested;
        _currencyPanel.ArchicoinMineRequested += OnArchicoinMineRequested;
    }

    /// <summary>Отписывается от событий панели биржи перед освобождением слоя UI.</summary>
    private void TearDownCurrencyExchange()
    {
        if (_currencyPanel is null)
        {
            return;
        }

        _currencyPanel.Closed -= OnCurrencyClosed;
        _currencyPanel.ExchangeRequested -= OnCurrencyExchangeRequested;
        _currencyPanel.ArchicoinMineRequested -= OnArchicoinMineRequested;
        _currencyPanel = null;
    }

    /// <summary>
    /// Открывает обменный терминал: сверяет кошелёк с кредитами игры, привязывает рынок станции
    /// и блокирует ввод хаба до закрытия панели.
    /// </summary>
    public void OpenCurrencyExchange()
    {
        if (_disposed || _currencyPanel is null || _currencyPanel.IsOpen)
        {
            return;
        }

        if (_dialogue.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _saveSlots.IsOpen)
        {
            return;
        }

        if (_dockedMode && GameContext.DockedShipyardCredits is null)
        {
            // В доке без привязанного кошелька смены обмен списал бы не те деньги — честно отказываем.
            Log.Warning(CurrencyLogCategory, "Биржа недоступна: кошелёк смены не привязан к доку.");
            return;
        }

        HubCurrencySession session = GameContext.Currency;
        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        string walletError = string.Empty;
        session.TrySetCredits(GameContext.CurrencyCreditsMinor, CurrentCurrencyDay(snapshot), out walletError);

        _currencyPanel.Bind(
            session.Catalog,
            session.Wallet,
            session.Service,
            BuildCurrencyContext(session, snapshot),
            session.Archicoin);
        _currencyPanel.SetTab(CurrencyExchangePanel.WalletTab);
        if (walletError.Length > 0)
        {
            _currencyPanel.SetNotice(walletError, true);
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _currencyPanel.Open();
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnCurrencyClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        GameContext.SaveCurrencyWallet();
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnCurrencyExchangeRequested(string from, string to, long amountMinor)
    {
        if (_disposed || _currencyPanel is null || !_currencyPanel.IsOpen)
        {
            return;
        }

        HubCurrencySession session = GameContext.Currency;
        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        session.TrySetCredits(GameContext.CurrencyCreditsMinor, CurrentCurrencyDay(snapshot), out _);
        CurrencyResult<ExchangeReceipt> result = session.ExchangeCurrency(
            from,
            to,
            amountMinor,
            BuildCurrencyContext(session, snapshot));
        if (!result.Success || result.Value is null)
        {
            _currencyPanel.SetNotice(result.Message, true);
            AudioDirector.PlayUi(UiCue.Denied, -2f);
            _currencyPanel.Refresh();
            return;
        }

        ExchangeReceipt receipt = result.Value;
        GameContext.ApplyCurrencyCredits(session.CreditsMinor);
        GameContext.SaveCurrencyWallet();
        _currencyPanel.SetNotice(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Обмен: {FormatAmount(session, receipt.FromCurrency, receipt.FromAmountMinor)} → {FormatAmount(session, receipt.ToCurrency, receipt.NetToMinor)} (комиссия {FormatAmount(session, receipt.ToCurrency, receipt.FeeMinor)})."),
            false);
        _currencyPanel.Refresh();
        AudioDirector.PlayUi(UiCue.Confirm, -2f);
        Refresh(force: true);
    }

    private void OnArchicoinMineRequested(string address)
    {
        if (_disposed || _currencyPanel is null || !_currencyPanel.IsOpen)
        {
            return;
        }

        HubCurrencySession session = GameContext.Currency;
        CurrencyResult<ArchicoinBlock> mined = session.MineArchicoinBlock(session.EpochDay);
        if (!mined.Success || mined.Value is null)
        {
            _currencyPanel.SetNotice(mined.Message, true);
            AudioDirector.PlayUi(UiCue.Denied, -2f);
            _currencyPanel.Refresh();
            return;
        }

        GameContext.SaveCurrencyWallet();
        _currencyPanel.SetNotice(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Блок #{mined.Value.Index} добыт для {address}: награда {mined.Value.RewardMinor} AC."),
            false);
        _currencyPanel.Refresh();
        AudioDirector.PlayUi(UiCue.Confirm, -2f);
    }

    /// <summary>
    /// Контекст рынка текущей станции: система/экономика/фракция из снимка полёта или модели
    /// системы, стабильный id станции из сида и индекса системы — курсы «на месте», не глобальные.
    /// </summary>
    private CurrencyMarketContext BuildCurrencyContext(HubCurrencySession session, SimulationSnapshot? snapshot)
    {
        EconomyType economy = snapshot?.Economy
            ?? _model?.System.Economy
            ?? EconomyType.Agricultural;
        FactionType faction = snapshot?.Faction
            ?? _model?.System.ControllingFaction
            ?? FactionType.EmpireOfDawn;
        ulong stationId = SeedHelper.Combine(
            SeedHelper.Combine(_worldSeed, "station:currency", unchecked((ulong)(uint)_systemIndex)),
            SeedHelper.FromString(_stationName));
        return session.CreateStationContext(_systemIndex, economy, faction, stationId, CurrentCurrencyDay(snapshot));
    }

    private long CurrentCurrencyDay(SimulationSnapshot? snapshot)
    {
        if (snapshot is not null)
        {
            return ALifeClock.FromSimTime(snapshot.SimTime) / 86_400L;
        }

        return Math.Max(0, _runIndex);
    }

    private static string FormatAmount(HubCurrencySession session, string code, long amountMinor)
    {
        CurrencyDefinition? definition = session.Catalog.Find(code);
        return definition is null
            ? amountMinor.ToString(CultureInfo.InvariantCulture)
            : definition.Format(amountMinor);
    }
}