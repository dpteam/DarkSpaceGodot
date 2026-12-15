using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Интеграционный контроллер свободного 3D-хаба станции: связывает события мира E1
/// (<see cref="StationHubView"/>) с панелями диалога, доски контрактов и информационной плашкой,
/// а также с ядром через колбэки хоста (выбор контракта, заправка).
/// </summary>
/// <remarks>
/// <para>
/// Используется в двух сценариях: до старта полёта (главное меню, «Новая игра») и как оверлей
/// на пристыкованной станции поверх <c>SystemFlightView</c> (клавиша <c>E</c>). В первом случае
/// принятый контракт сохраняется в <see cref="DarkSpace.Gameplay.GameContext.PendingMissionOfferIndex"/>
/// и передаётся в <c>GameServer</c> при старте полёта; во втором — <c>AcceptMissionCommand</c>
/// отправляется в ядро сразу. Визуальные узлы панелей живут на собственном <see cref="CanvasLayer"/>
/// (слой 20: выше HUD мира E1 и полётного HUD, ниже <c>WarpOverlay</c> 90 и <c>Ps1Overlay</c> 100).
/// </para>
/// <para>
/// Пока открыт диалог или доска, контроллер вызывает <see cref="StationHubView.SetInputBlocked"/>(true)
/// и скрывает информационную плашку; после закрытия возвращает управление игроку. Повторный вызов
/// <see cref="Dispose"/> безопасен.
/// </para>
/// </remarks>
public sealed class StationHubController
{
    /// <summary>Слой CanvasLayer для панелей UI хаба (выше HUD хаба E1 = 10).</summary>
    public const int UiCanvasLayer = 20;

    private static readonly double FuelBarCapacity = ShipPhysicsProfile.Default.FuelMass;

    private readonly StationHubView _hub;
    private readonly ulong _worldSeed;
    private readonly string _stationName;
    private readonly PlanetType _planetType;
    private readonly int _systemIndex;
    private readonly int _runIndex;
    private readonly StarSystemModel? _model;
    private readonly bool _dockedMode;
    private readonly Func<SimulationSnapshot?>? _dockedSnapshot;
    private readonly Action<MissionOffer>? _acceptOffer;
    private readonly Action? _requestRefuel;
    private readonly Action? _abandonMission;
    private readonly CanvasLayer _uiLayer;
    private readonly StationHubInfoOverlay _info;
    private readonly StationDialoguePanel _dialogue;
    private readonly StationMissionBoardPanel _board;
    private readonly StationNpcCatalog _catalog;

    private MissionOffer? _pendingOffer;
    private bool _monkBlessed;
    private bool _switchingToBoard;
    private bool _disposed;
    private long _lastRefreshTick = long.MinValue;
    private string _statusLine = string.Empty;
    private string _objective = string.Empty;

    /// <summary>
    /// Создаёт контроллер и подписывается на события хаба; панели создаются сразу и скрыты до первого открытия.
    /// </summary>
    /// <param name="host">Узел-владелец (главное меню или сцена полёта), в дерево которого добавляется слой UI.</param>
    /// <param name="hub">Уже запущенный хаб (<c>Begin</c> должен быть вызван до создания контроллера).</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationName">Название станции (нормализованное хабом).</param>
    /// <param name="planetType">Тип планеты-хозяина станции.</param>
    /// <param name="systemIndex">Индекс системы станции (входит в сид каталога NPC и доску контрактов).</param>
    /// <param name="runIndex">Номер смены (0 до старта полёта; текущий индекс смены в доке).</param>
    /// <param name="model">Модель системы для карточек контрактов; может быть <see langword="null"/> (доска покажет «планета»).</param>
    /// <param name="dockedMode"><see langword="true"/> — оверлей на пристыкованной станции поверх полёта; <see langword="false"/> — старт новой игры.</param>
    /// <param name="dockedSnapshot">Поставщик актуального снимка полёта (только для <paramref name="dockedMode"/>).</param>
    /// <param name="acceptOffer">Колбэк принятия контракта с доски (при абсолютном <see cref="MissionOffer.OfferIndex"/>).</param>
    /// <param name="requestRefuel">Колбэк подтверждения заправки из диалога терминала (только в доке).</param>
    /// <param name="abandonMission">Колбэк расторжения активного контракта с доски (только в доке; удержание).</param>
    public StationHubController(
        Node host,
        StationHubView hub,
        ulong worldSeed,
        string stationName,
        PlanetType planetType,
        int systemIndex,
        int runIndex,
        StarSystemModel? model,
        bool dockedMode,
        Func<SimulationSnapshot?>? dockedSnapshot = null,
        Action<MissionOffer>? acceptOffer = null,
        Action? requestRefuel = null,
        Action? abandonMission = null)
    {
        _hub = hub;
        _worldSeed = worldSeed;
        _stationName = stationName;
        _planetType = planetType;
        _systemIndex = Math.Max(0, systemIndex);
        _runIndex = Math.Max(0, runIndex);
        _model = model;
        _dockedMode = dockedMode;
        _dockedSnapshot = dockedSnapshot;
        _acceptOffer = acceptOffer;
        _requestRefuel = requestRefuel;
        _abandonMission = abandonMission;

        _catalog = StationNpcCatalog.Generate(_worldSeed, _stationName, _planetType, _systemIndex, _runIndex);

        _uiLayer = new CanvasLayer { Name = "HubUiLayer", Layer = UiCanvasLayer };
        host.AddChild(_uiLayer);

        _info = new StationHubInfoOverlay { Name = "HubInfo" };
        _uiLayer.AddChild(_info);
        _info.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _dialogue = new StationDialoguePanel { Name = "HubDialogue" };
        _uiLayer.AddChild(_dialogue);
        _dialogue.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _board = new StationMissionBoardPanel { Name = "HubMissionBoard" };
        _uiLayer.AddChild(_board);
        _board.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _hub.NpcInteracted += OnNpcInteracted;
        _hub.MissionTerminalActivated += OnMissionTerminal;
        _hub.RefuelKioskActivated += OnRefuelKiosk;
        _hub.BoardingRequested += OnBoardingRequested;

        _dialogue.Closed += OnDialogueClosed;
        _dialogue.ChoiceSelected += OnDialogueChoiceSelected;
        _dialogue.ChoiceActivated += OnDialogueChoiceActivated;

        _board.Closed += OnBoardClosed;
        _board.OfferAccepted += OnOfferAccepted;
        _board.AbandonRequested += OnBoardAbandonRequested;

        Refresh(force: true);
        Log.Info(
            "StationHubUi",
            $"UI хаба подключён ({(dockedMode ? "док" : "старт")}): «{_stationName}», система {_systemIndex}, смена {_runIndex + 1}.");
    }

    /// <summary>
    /// Обновляет информационную плашку по текущему состоянию (в доке — из снимка полёта).
    /// Повторные вызовы в пределах одного тика ядра ничего не делают.
    /// </summary>
    public void Refresh() => Refresh(force: false);

    private void Refresh(bool force)
    {
        if (_disposed)
        {
            return;
        }

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        if (_dockedMode && snapshot is not null)
        {
            if (!force && snapshot.Tick == _lastRefreshTick)
            {
                return;
            }

            _lastRefreshTick = snapshot.Tick;
        }

        _statusLine = BuildStatusLine(snapshot);
        _objective = BuildObjective(snapshot);
        string contractText = string.Empty;
        Color contractColor = RunUiFormat.Green;

        if (snapshot?.Mission is { } active)
        {
            contractText = "АКТИВЕН: " + RunUiFormat.TypeTitle(active.Offer.Type) + " · " + StationHubUiTheme.OfferShortTitle(active.Offer);
            contractColor = RunUiFormat.Yellow;
        }
        else if (_pendingOffer is { } pending)
        {
            contractText = "ПРИНЯТО: " + RunUiFormat.TypeTitle(pending.Type) + " · " + StationHubUiTheme.OfferShortTitle(pending);
            contractColor = RunUiFormat.Green;
        }

        _info.SetStatus(_statusLine);
        _info.SetObjective(_objective);
        _info.SetContract(contractText, contractColor);
        if (_dialogue.IsOpen)
        {
            _dialogue.StatusLine = _statusLine;
        }
    }

    private string BuildStatusLine(SimulationSnapshot? snapshot)
    {
        double credits = snapshot?.Credits ?? WorldSimulation.StartingCredits;
        double fuel = snapshot?.Fuel ?? FuelBarCapacity;
        string text = "Кредиты: " + credits.ToString("0", CultureInfo.InvariantCulture)
            + " · Топливо " + fuel.ToString("0.0", CultureInfo.InvariantCulture)
            + " / " + FuelBarCapacity.ToString("0.0", CultureInfo.InvariantCulture);
        if (_monkBlessed)
        {
            text += " · Бэкап души сделан";
        }

        return text;
    }

    private string BuildObjective(SimulationSnapshot? snapshot)
    {
        if (snapshot is not null)
        {
            if (snapshot.Mission is { } mission)
            {
                return "Контракт активен: " + RunUiFormat.TypeTitle(mission.Offer.Type)
                    + Controls.Format(". Закройте доску ({back}) и летите к цели");
            }

            if (_pendingOffer is not null)
            {
                return Controls.Format("Контракт выбран — закройте доску ({back}) и займите штурвал");
            }

            return "Терминал контрактов или NPC · шлюз «ШЛЮЗ 3» — вернуться на корабль";
        }

        if (_pendingOffer is not null)
        {
            return "Контракт выбран — идите в шлюз «ШЛЮЗ 3» и садитесь на корабль";
        }

        return "Терминал контрактов или NPC: клерк, монах, инженер…";
    }

    /// <summary>
    /// Отписывается от событий хаба и удаляет слой с панелями (сам узел хаба освобождает владелец).
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _hub.NpcInteracted -= OnNpcInteracted;
        _hub.MissionTerminalActivated -= OnMissionTerminal;
        _hub.RefuelKioskActivated -= OnRefuelKiosk;
        _hub.BoardingRequested -= OnBoardingRequested;
        _dialogue.Closed -= OnDialogueClosed;
        _dialogue.ChoiceSelected -= OnDialogueChoiceSelected;
        _dialogue.ChoiceActivated -= OnDialogueChoiceActivated;
        _board.Closed -= OnBoardClosed;
        _board.OfferAccepted -= OnOfferAccepted;
        _board.AbandonRequested -= OnBoardAbandonRequested;
        if (GodotObject.IsInstanceValid(_uiLayer))
        {
            _uiLayer.QueueFree();
        }
    }

    // ------------------------------------------------------------------ События хаба E1

    private void OnNpcInteracted(string npcId, string displayName)
    {
        if (_disposed || _dialogue.IsOpen || _board.IsOpen)
        {
            return;
        }

        string normalized = NormalizeNpcId(npcId);
        StationNpc? npc = _catalog.Find(normalized);
        if (npc is null)
        {
            Log.Warning("StationHubUi", $"NPC «{npcId}» ({displayName}) не найден в каталоге станции.");
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _info.Visible = false;
        _dialogue.StatusLine = _statusLine;
        _dialogue.Open(npc);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        AudioDirector.PlayUi(UiCue.Click, -3f);
    }

    private static string NormalizeNpcId(string? npcId)
    {
        string id = (npcId ?? string.Empty).Trim();
        if (id.StartsWith("npc:", StringComparison.OrdinalIgnoreCase))
        {
            id = id[4..];
        }
        else if (id.StartsWith("npc_", StringComparison.OrdinalIgnoreCase))
        {
            id = id[4..];
        }

        return id;
    }

    private void OnBoardingRequested()
    {
        // Во время сцены старта корабля информационная плашка хаба не нужна (E1 показывает карточку рейса).
        _info.Visible = false;
    }

    private void OnMissionTerminal()
    {
        if (_disposed || _dialogue.IsOpen || _board.IsOpen)
        {
            return;
        }

        OpenMissionBoard();
    }

    private void OnRefuelKiosk()
    {
        if (_disposed || _dialogue.IsOpen || _board.IsOpen)
        {
            return;
        }

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        StationNpc npc = BuildRefuelTerminal(snapshot);
        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _info.Visible = false;
        _dialogue.StatusLine = _statusLine;
        _dialogue.Open(npc);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        if (snapshot is not null
            && snapshot.Fuel < FuelBarCapacity - 1e-9
            && snapshot.Credits + 1e-9 < Math.Ceiling((FuelBarCapacity - snapshot.Fuel) * WorldSimulation.RefuelPricePerUnit - 1e-9))
        {
            AudioDirector.PlayUi(UiCue.Denied, -2f);
        }
    }

    private StationNpc BuildRefuelTerminal(SimulationSnapshot? snapshot)
    {
        string price = WorldSimulation.RefuelPricePerUnit.ToString("0.#", CultureInfo.InvariantCulture);
        string capacity = FuelBarCapacity.ToString("0.0", CultureInfo.InvariantCulture);
        var okChoice = new StationDialogueChoice("refuel.ok", "Понятно", null, StationNpcAction.Close);
        var cancelChoice = new StationDialogueChoice("refuel.cancel", "Не сейчас", null, StationNpcAction.Close);

        if (snapshot is null)
        {
            // До старта полёта бак полон и заправка не нужна: показываем памятку о R на станции.
            return BuildRefuelNpc(
                new[]
                {
                    $"Корабль заправлен под завязку: бак {capacity} / {capacity}.",
                    $"В полёте на станции жми R: {price} кр./ед., цена ceil((50 − остаток) × {price}).",
                    "Топливо тратят суперкруиз (X), «Каскадёр» (J), посадка (F) и взлёт (F).",
                },
                okChoice);
        }

        double missing = Math.Max(0.0, FuelBarCapacity - snapshot.Fuel);
        double credits = snapshot.Credits;
        int cost = Math.Max(0, (int)Math.Ceiling((missing * WorldSimulation.RefuelPricePerUnit) - 1e-9));
        string fuelText = snapshot.Fuel.ToString("0.0", CultureInfo.InvariantCulture);
        if (missing <= 1e-9)
        {
            return BuildRefuelNpc(
                new[]
                {
                    $"Бак полон: {capacity} / {capacity}. Заправка не нужна.",
                    $"Цена топлива — {price} кр./ед. (ceil((50 − остаток) × {price})).",
                    "В полёте на станции всегда доступна клавиша R.",
                },
                okChoice);
        }

        if (credits + 1e-9 < cost)
        {
            return BuildRefuelNpc(
                new[]
                {
                    $"Топливо: {fuelText} / {capacity}. До полного бака — {cost} кр. ({price} кр./ед.).",
                    $"Кредитов не хватает: есть {credits.ToString("0", CultureInfo.InvariantCulture)} кр. В долг Архитектор не даёт.",
                    "Нажмите R в полёте на станции — ядро сообщит точную причину отказа.",
                },
                okChoice);
        }

        var confirmChoice = new StationDialogueChoice(
            "refuel.confirm",
            $"Заправиться — {cost} кр.",
            null,
            StationNpcAction.None);
        return BuildRefuelNpc(
            new[]
            {
                $"Топливо: {fuelText} / {capacity}. Полный бак: +{missing.ToString("0.0", CultureInfo.InvariantCulture)} ед. за {cost} кр.",
                $"Тариф — {price} кр./ед.: ceil((50 − остаток) × {price}). Округление вверх.",
                "Заправка спишет кредиты и зальёт бак до 50.0. Или нажмите R в полёте.",
            },
            confirmChoice,
            cancelChoice);
    }

    private static StationNpc BuildRefuelNpc(string[] lines, params StationDialogueChoice[] choices)
    {
        var root = new StationDialogueNode("root", lines, choices);
        var portrait = new NpcPortrait(
            StationNpcSpecies.Cyborg,
            1,
            1,
            0,
            2,
            0x8FA6B8u,
            0x2A3540u,
            0x7DFF5Au,
            0x7DFF5Au);
        return new StationNpc(
            "refuel_kiosk",
            StationNpcRole.StationAi,
            "Терминал заправки",
            "Кубрик экипажа · топливо",
            StationNpcSpecies.Cyborg,
            "считает топливо и не спорит",
            0x7DFF5Au,
            portrait,
            lines.Length > 0 ? lines[0] : "Терминал заправки.",
            new[] { "Бак — 50 единиц, тариф — 3 кр./ед." },
            "root",
            new[] { root });
    }

    // ------------------------------------------------------------------ Диалог

    private void OnDialogueChoiceSelected(string choiceId)
    {
        if (_disposed)
        {
            return;
        }

        if (string.Equals(choiceId, "refuel.confirm", StringComparison.Ordinal))
        {
            _requestRefuel?.Invoke();
            AudioDirector.PlayUi(UiCue.Confirm);
            return;
        }

        AudioDirector.PlayUi(UiCue.Click, -4f);
    }

    private void OnDialogueChoiceActivated(string choiceId, StationNpcAction action)
    {
        if (_disposed)
        {
            return;
        }

        switch (action)
        {
            case StationNpcAction.OpenMissionBoard:
                _switchingToBoard = true;
                _dialogue.Close();
                _switchingToBoard = false;
                OpenMissionBoard();
                break;

            case StationNpcAction.MonkBlessing:
                _monkBlessed = true;
                Refresh(force: true);
                _dialogue.StatusLine = _statusLine;
                AudioDirector.PlayUi(UiCue.Confirm);
                break;

            case StationNpcAction.Close:
                AudioDirector.PlayUi(UiCue.Back, -3f);
                break;

            default:
                // Действия с Action == None (например, refuel.confirm) обрабатываются в OnDialogueChoiceSelected.
                break;
        }
    }

    private void OnDialogueClosed()
    {
        if (_disposed || _switchingToBoard)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    // ------------------------------------------------------------------ Доска контрактов

    private void OpenMissionBoard()
    {
        if (_disposed)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _info.Visible = false;

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        IReadOnlyList<MissionOffer> offers;
        MissionState? activeMission;
        double credits;
        double fuel;
        string runInfo;
        string stationName;
        double simTime;
        IReadOnlyDictionary<int, int>? tradeCargo;

        if (snapshot is not null)
        {
            offers = snapshot.MissionOffers;
            activeMission = snapshot.Mission;
            credits = snapshot.Credits;
            fuel = snapshot.Fuel;
            runInfo = BuildRunInfo(snapshot.Run);
            stationName = string.IsNullOrWhiteSpace(snapshot.StationName) ? _stationName : snapshot.StationName;
            simTime = snapshot.SimTime;
            tradeCargo = snapshot.TradeCargo;
        }
        else
        {
            offers = GeneratePreRunOffers();
            activeMission = _pendingOffer is { } pending
                ? new MissionState(pending, MissionStatus.Accepted, 0.0, pending.DeadlineSeconds, 0.0)
                : null;
            credits = WorldSimulation.StartingCredits;
            fuel = FuelBarCapacity;
            runInfo = "СМЕНА " + (_runIndex + 1).ToString(CultureInfo.InvariantCulture)
                + " · КВОТА 0 / " + RunUiFormat.Integer(WorldSimulation.RunQuotaCredits) + " кр"
                + " · ДО КОНЦА СМЕНЫ " + RunUiFormat.Time(WorldSimulation.RunTimeLimitSeconds);
            stationName = _stationName;
            simTime = 0.0;
            tradeCargo = null;
        }

        _board.AbandonEnabled = _dockedMode && activeMission is not null && _abandonMission is not null;
        _board.Open(
            offers,
            activeMission: activeMission,
            credits: credits,
            fuel: fuel,
            runInfo: runInfo,
            stationName: stationName,
            model: _model,
            simTime: simTime,
            maxFuel: FuelBarCapacity,
            tradeCargo: tradeCargo);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private IReadOnlyList<MissionOffer> GeneratePreRunOffers()
    {
        if (_model is null)
        {
            return Array.Empty<MissionOffer>();
        }

        try
        {
            return MissionGenerator.GenerateOffers(_worldSeed, 0, _systemIndex, _runIndex, 0, _model);
        }
        catch (Exception ex)
        {
            Log.Warning("StationHubUi", $"Не удалось сгенерировать доску контрактов: {ex.Message}");
            return Array.Empty<MissionOffer>();
        }
    }

    private static string BuildRunInfo(RunSnapshot run)
    {
        string remaining = RunUiFormat.Time(Math.Max(0.0, run.TimeRemainingSeconds));
        return "СМЕНА " + (run.RunIndex + 1).ToString(CultureInfo.InvariantCulture)
            + " · КВОТА " + RunUiFormat.Integer(run.EarnedCredits) + " / " + RunUiFormat.Integer(run.QuotaCredits) + " кр"
            + " · ДО КОНЦА СМЕНЫ " + remaining;
    }

    private void OnBoardClosed()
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
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnBoardAbandonRequested()
    {
        if (_disposed)
        {
            return;
        }

        _abandonMission?.Invoke();
        AudioDirector.PlayUi(UiCue.Denied, -3f);
        Refresh(force: true);
    }

    private void OnOfferAccepted(MissionOffer offer)
    {
        if (_disposed)
        {
            return;
        }

        _pendingOffer = offer;
        _acceptOffer?.Invoke(offer);
        Refresh(force: true);
        _board.SetNotice(Controls.Format("Контракт выбран. Закройте доску ({back}) и следуйте к кораблю."), false);
        AudioDirector.PlayUi(UiCue.Confirm);
    }
}
