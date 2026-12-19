using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Station.Terminals;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

// Дополнительные терминалы/ПК хаба: общая панель 640×480 для справки, рейсов, диагностики,
// вендинга, реестра, профиля и питомцев. Банк/контракты/Галнет/карта переиспользуют уже
// существующие модалки — новых сцен и загрузок нет.
public sealed partial class StationHubController
{
    private HubTerminalPanel _terminalPanel = null!;
    private HubTerminalDefinition? _terminalDefinition;
    private int _terminalVariant;
    private string _terminalNotice = string.Empty;

    /// <summary>Открыта ли общая панель терминала (для HUD/тестов).</summary>
    public bool IsTerminalPanelOpen => _terminalPanel is not null && _terminalPanel.IsOpen;

    /// <summary>Создаёт общую панель терминалов и подписывается на её события.</summary>
    private void SetupHubTerminals()
    {
        _terminalPanel = new HubTerminalPanel { Name = "HubTerminal" };
        _uiLayer.AddChild(_terminalPanel);
        _terminalPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _terminalPanel.Closed += OnTerminalPanelClosed;
        _terminalPanel.PurchaseRequested += OnTerminalPurchase;
        _terminalPanel.VariantRequested += OnTerminalVariant;
    }

    /// <summary>Закрывает и отписывает панель терминалов (безопасно при отсутствии панели).</summary>
    private void DisposeHubTerminals()
    {
        if (_terminalPanel is null)
        {
            return;
        }

        // Закрываем до отписки: обработчик вернёт StationModal и ввод хаба.
        if (_terminalPanel.IsOpen)
        {
            _terminalPanel.Close();
        }

        _terminalPanel.Closed -= OnTerminalPanelClosed;
        _terminalPanel.PurchaseRequested -= OnTerminalPurchase;
        _terminalPanel.VariantRequested -= OnTerminalVariant;
    }

    /// <summary>
    /// Обрабатывает интерактив терминала: банк/контракты/Галнет/карта открывают существующие
    /// панели, остальные действия — общую панель 640×480. Возвращает <see langword="true"/>,
    /// если интерактив был терминалом каталога.
    /// </summary>
    /// <param name="item">Активированный интерактив.</param>
    private bool TryOpenHubTerminal(HubInteractable item)
    {
        if (item.Kind != HubInteractableKind.HubTerminal || item.TerminalAction is null)
        {
            return false;
        }

        HubTerminalDefinition? definition = HubTerminalCatalog.Get(item.Id) ?? FindTerminalDefinition(item.TerminalAction.Value);
        if (definition is null)
        {
            return false;
        }

        switch (HubTerminalActions.PresentationOf(definition.Action))
        {
            case HubTerminalPresentation.CurrencyExchange:
                OpenCurrencyExchange();
                return true;
            case HubTerminalPresentation.MissionBoardPanel:
                OpenMissionBoard();
                return true;
            case HubTerminalPresentation.MediaReader:
                OpenMediaTerminal();
                return true;
            case HubTerminalPresentation.StationMap:
                OpenMegaMap();
                return true;
            default:
                OpenSharedTerminal(definition);
                return true;
        }
    }

    private static HubTerminalDefinition? FindTerminalDefinition(HubTerminalAction action)
    {
        System.Collections.Generic.IReadOnlyList<HubTerminalDefinition> all = HubTerminalCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Action == action)
            {
                return all[i];
            }
        }

        return null;
    }

    /// <summary>Открывает общую панель терминала и забирает ввод хаба.</summary>
    /// <param name="definition">Определение терминала.</param>
    private void OpenSharedTerminal(HubTerminalDefinition definition)
    {
        if (_disposed || IsAnyHubModalOpen() || _terminalPanel.IsOpen)
        {
            return;
        }

        _terminalDefinition = definition;
        _terminalVariant = 0;
        _terminalNotice = string.Empty;
        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _terminalPanel.Open(definition, BuildTerminalView(definition, _terminalVariant));
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private HubTerminalView BuildTerminalView(HubTerminalDefinition definition, int variant)
    {
        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        var context = new HubTerminalContext(
            _stationName,
            _model?.System.Name ?? string.Empty,
            _worldSeed,
            snapshot?.SimTime ?? Math.Max(0.0, _livingStation.TimeSeconds),
            DisplayCredits(snapshot),
            snapshot?.Fuel ?? FuelBarCapacity,
            FuelBarCapacity,
            StationHubView.ShipName,
            GameContext.Session?.Setup?.Nickname ?? "Пилот",
            _runIndex,
            "3",
            variant);
        HubTerminalView view = HubTerminalContent.Build(definition.Action, context);
        return _terminalNotice.Length > 0
            ? view with { Status = _terminalNotice + " · " + view.Status }
            : view;
    }

    private void OnTerminalPurchase(int price)
    {
        if (_disposed || _terminalDefinition is null)
        {
            return;
        }

        bool paid = GameContext.PetShopWallet.TrySpend(price);
        _terminalNotice = paid
            ? "Списано " + price.ToString(System.Globalization.CultureInfo.InvariantCulture) + " кр"
            : "Недостаточно кредитов";
        AudioDirector.PlayUi(paid ? UiCue.Confirm : UiCue.Click, paid ? 0f : -3f);
        _terminalPanel.SetView(BuildTerminalView(_terminalDefinition, _terminalVariant));
    }

    private void OnTerminalVariant(int delta)
    {
        if (_disposed || _terminalDefinition is null)
        {
            return;
        }

        _terminalVariant = Math.Abs(_terminalVariant + delta) % 12;
        _terminalNotice = _terminalDefinition.Action switch
        {
            HubTerminalAction.Profile => "Позывной обновлён",
            HubTerminalAction.Diagnostics => "Проверка выполнена",
            _ => string.Empty,
        };
        AudioDirector.PlayUi(UiCue.Confirm, -2f);
        _terminalPanel.SetView(BuildTerminalView(_terminalDefinition, _terminalVariant));
    }

    private void OnTerminalPanelClosed()
    {
        if (_disposed)
        {
            return;
        }

        _terminalDefinition = null;
        _terminalNotice = string.Empty;
        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying && !_hub.IsLaunching)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }
}