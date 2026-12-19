using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Pets;
using DarkSpace.Core.UI;
using DarkSpace.Gameplay.Landing;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Gameplay.Landing;
using DarkSpace.UI.Gameplay.Pets;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Pets;

/// <summary>
/// Хост компаньона в бесшовном мире: привязывается к игроку хаба станции, докового хаба
/// поверх полёта или пешей прогулки по поверхности, ведёт детерминированный <see cref="PetRuntime"/>,
/// ставит 3D-модель рядом с игроком, показывает HUD-карточку и открывает питомник.
/// </summary>
/// <remarks>
/// <para>
/// Весь игровой вывод (позиция, режим, кулдауны, потребности) принадлежит ядру
/// <see cref="PetRuntime"/> / <see cref="PetAiModel"/>; хост только накапливает фиксированный шаг,
/// передаёт окружение и применяет возвращённые данные (эффекты/события). Никакой случайности,
/// системных часов или скрытых телепортов: питомец живёт в тех же координатах, что и игрок.
/// </para>
/// <para>
/// Интеграция без переписывания сцен: <c>StationHubView</c> добавляет хост одной строкой, а хост
/// сам находит игрока (<c>Player</c>/<c>Kolobok</c>) и остаётся в его системе координат. Смена
/// якоря поверхности (перестройка участка) пересоздаёт модель, сохраняя runtime-состояние.
/// </para>
/// <para>
/// Управление: <c>F10</c> — цикл «следовать/ждать/защищать/вернуться», <c>Shift+F10</c> — атака
/// ближайшей цели, <c>F11</c> (<c>RB</c> на геймпаде) — питомник и магазин, <c>F8</c> — вызвать/убрать
/// питомца. Питомцев не выдают «с рождения»: коллекция пуста, пока игрок не купит питомца в
/// станционном питомнике (вкладка «МАГАЗИН» панели), поэтому до покупки призывать некого.
/// </para>
/// </remarks>
public partial class PetCompanionHost : Node
{
    /// <summary>
    /// Слой CanvasLayer карточки: выше фонового HUD мира, но ниже онбординга и любых модалок
    /// (аркада, диалог, рынок, карта, пауза, настройки, путеводитель, фото, инвентарь).
    /// </summary>
    public const int CardLayer = HudLayerOrder.WorldHudCard;

    /// <summary>Слой CanvasLayer панели питомника (вложенная модалка поверх панелей хаба).</summary>
    public const int PanelLayer = HudLayerOrder.StationModalPanel;

    /// <summary>Путь сохранения коллекции питомцев в <c>user://</c>.</summary>
    public const string CollectionPath = "user://combat_pets.json";

    /// <summary>Путь сохранения runtime активного питомца в <c>user://</c>.</summary>
    public const string RuntimePath = "user://combat_pets_runtime.json";

    /// <summary>Стартовый запас еды.</summary>
    public const int DefaultFoodStock = 5;

    /// <summary>Максимальный запас еды.</summary>
    public const int MaxFoodStock = 9;

    private const double BindPollSeconds = 0.5;
    private const double MessageSeconds = 5.0;
    private const double SavePollSeconds = 5.0;
    private const double PanelRefreshSeconds = 0.5;
    private const double RestockSeconds = 120.0;
    private const double MaxFrameStep = 0.25;
    private static readonly Vector3 DummyHome = new(2.2f, 0.86f, -4.6f);
    private static readonly PetCommand[] QuickCycle =
    {
        PetCommand.Follow,
        PetCommand.Stay,
        PetCommand.Defend,
        PetCommand.Return,
    };

    /// <summary>Модальные контексты ввода (снимок один раз: список не меняется в рантайме).</summary>
    private static readonly InputContext[] ModalContexts = BuildModalContexts();

    private PetCollectionState _collection = new();
    private PetShopModel? _shop;
    private StationHubView? _hub;
    private SurfaceWorldView? _surface;
    private SurfaceHudOverlay? _surfaceHud;
    private Node3D? _player;
    private PetCompanion? _companion;
    private PetTrainingDummy? _dummy;
    private CanvasLayer? _cardLayer;
    private CanvasLayer? _panelLayer;
    private PetCompanionCard? _card;
    private PetNurseryPanel? _panel;
    private PetRuntime? _runtime;
    private ulong _worldSeed;
    private string _stationName = "station";
    private bool _bound;
    private bool _rosterLoaded;
    private bool _runtimeLoadedFromDisk;
    private bool _summoned;
    private bool _dummyEnabled;
    private bool _contextPushed;
    private bool _saveDirty;
    private double _bindPoll;
    private double _savePoll;
    private double _panelRefresh;
    private double _messageTimer;
    private double _restockTimer;
    private double _accumulator;
    private double _time;
    private int _commandCycle;
    private int _foodStock = DefaultFoodStock;
    private string _message = string.Empty;

    /// <summary>Активный runtime питомца (или <see langword="null"/>, если активный не выбран).</summary>
    public PetRuntime? Runtime => _runtime;

    /// <summary>Коллекция питомцев (1 активный + 8 в питомнике).</summary>
    public PetCollectionState Collection => _collection;

    /// <summary>Витрина станционного питомника (строится при открытии панели; <see langword="null"/> вне станции).</summary>
    public PetShopModel? Shop => _shop;

    /// <summary>Активный питомец призван и находится рядом с игроком.</summary>
    public bool IsSummoned => _summoned && _runtime is not null;

    /// <summary>Запас еды для команды «кормить».</summary>
    public int FoodStock => _foodStock;

    /// <summary>Хост привязан к игроку и симулирует питомца.</summary>
    public bool IsBound => _bound;

    /// <summary>Открыта ли панель питомника.</summary>
    public bool IsPanelOpen => _panel?.IsOpen == true;

    /// <summary>Текущее сообщение HUD (результат команды/события).</summary>
    public string Message => _message;

    /// <summary>Игрок подтвердил/выполнил команду (данные для журнала/достижений/сети).</summary>
    public event Action<PetCommandResult>? CommandResolved;

    /// <summary>Событие шага питомца (данные для HUD/звука/сети).</summary>
    public event Action<PetEvent>? PetEventRaised;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        CreateUi();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        double dt = Math.Clamp(double.IsFinite(delta) ? delta : 0.0, 0.0, MaxFrameStep);
        _time += dt;
        _messageTimer = Math.Max(0.0, _messageTimer - dt);
        _restockTimer += dt;
        if (_restockTimer >= RestockSeconds)
        {
            _restockTimer = 0.0;
            if (_foodStock < MaxFoodStock)
            {
                _foodStock++;
                _saveDirty = true;
            }
        }

        if (!_bound)
        {
            _bindPoll -= dt;
            if (_bindPoll <= 0.0)
            {
                _bindPoll = BindPollSeconds;
                TryBind();
            }

            UpdateUi(false);
            return;
        }

        if (!IsPlayerValid())
        {
            UnbindPlayer();
            return;
        }

        if (!SimulationActive())
        {
            if (_bound)
            {
                SuspendBinding();
            }

            UpdateUi(false);
            return;
        }

        if (!_summoned || _runtime is null || _companion is null)
        {
            _companion?.SetPetVisible(false);
            UpdateUi(CanShowCard());
            RefreshPanelIfOpen(dt);
            FlushSave(dt);
            return;
        }

        _companion.SetPetVisible(true);
        _companion.GroundY = _player!.Position.Y;
        _dummy?.Tick(dt);
        StepRuntime(dt);
        _companion.Sync(dt, _time, MoodColor(_runtime.MoodFraction));
        UpdateUi(CanShowCard());
        RefreshPanelIfOpen(dt);
        FlushSave(dt);
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_bound || !InputAllowed())
        {
            return;
        }

        bool handled;
        if (@event is InputEventJoypadButton { Pressed: true } pad)
        {
            // Геймпад: RB открывает/закрывает питомник (в остальных зонах хаба RB свободен).
            if ((JoyButton)pad.ButtonIndex != JoyButton.RightShoulder)
            {
                return;
            }

            if (IsPanelOpen)
            {
                ClosePanel();
            }
            else
            {
                OpenPanel();
            }

            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        handled = true;
        if (IsPanelOpen)
        {
            if (code == Key.F11)
            {
                ClosePanel();
            }
            else
            {
                handled = false;
            }
        }
        else
        {
            switch (code)
            {
                case Key.F11:
                    OpenPanel();
                    break;
                case Key.F8:
                    ToggleSummon();
                    break;
                case Key.F10 when key.ShiftPressed:
                    ExecuteCommand(PetCommand.Attack);
                    break;
                case Key.F10:
                    CycleQuickCommand();
                    break;
                default:
                    handled = false;
                    break;
            }
        }

        if (handled)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        _panel?.Close();
        PopContext();
        if (_bound)
        {
            SaveAll();
        }

        if (_companion is not null && IsInstanceValid(_companion))
        {
            _companion.QueueFree();
        }

        if (_dummy is not null && IsInstanceValid(_dummy))
        {
            _dummy.QueueFree();
        }

        _companion = null;
        _dummy = null;
    }

    /// <summary>
    /// Выполняет команду активного питомца и возвращает результат (для интеграторов/тестов UI).
    /// </summary>
    /// <param name="command">Команда питомцу.</param>
    /// <returns>Результат команды; при отсутствии активного питомца — отказ.</returns>
    public PetCommandResult ExecuteCommand(PetCommand command)
    {
        if (_runtime is null)
        {
            PetCommandResult missing = PetCommandResult.Rejected(PetRejectReason.NoTarget, "Нет активного питомца.");
            ShowMessage(missing.Message);
            return missing;
        }

        if (!_summoned)
        {
            PetCommandResult away = PetCommandResult.Rejected(PetRejectReason.NoTarget, "Питомец не призван — F8.");
            ShowMessage(away.Message);
            return away;
        }

        int targetId = command == PetCommand.Attack && _dummy is { IsAlive: true }
            ? PetTrainingDummy.ThreatId
            : 0;
        PetCommandResult result = _runtime.Command(command, BuildContext(), targetId);
        if (result.Accepted)
        {
            if (command == PetCommand.Feed && _foodStock > 0)
            {
                _foodStock--;
            }

            if (command == PetCommand.Special)
            {
                _companion?.PulseSpecial();
            }

            if (command is PetCommand.Feed or PetCommand.Play)
            {
                _runtime.SyncTo(_collection);
                DarkSpace.UI.Gameplay.Achievements.Apply(
                    svc => svc.RecordPetPetted(1, DarkSpace.UI.Gameplay.Achievements.LastGameSecond));
            }

            _saveDirty = true;
        }

        ShowMessage(result.Message);
        if (_panel?.IsOpen == true)
        {
            _panel.SetStatus(result.Message);
        }

        CommandResolved?.Invoke(result);
        return result;
    }

    private void TryBind()
    {
        StationHubView? hub = FindAncestor<StationHubView>();
        if (hub is not null)
        {
            BindHub(hub);
            return;
        }

        SurfaceWorldView? surface = FindAncestor<SurfaceWorldView>() ?? FindDescendant<SurfaceWorldView>(GetParent());
        if (surface is not null)
        {
            BindSurface(surface);
        }
    }

    private void BindHub(StationHubView hub)
    {
        Node3D? player = hub.FindChild("Player", recursive: true, owned: false) as Node3D;
        if (player is null)
        {
            return;
        }

        _hub = hub;
        _surface = null;
        _worldSeed = hub.WorldSeed != 0UL ? hub.WorldSeed : SessionSeed();
        _stationName = string.IsNullOrWhiteSpace(hub.StationName) ? "station" : hub.StationName;
        _dummyEnabled = true;
        if (_card is not null)
        {
            _card.Placement = PetHudPlacement.Station;
        }

        BindPlayer(player);
    }

    private void BindSurface(SurfaceWorldView surface)
    {
        Node3D? player = surface.FindChild("Kolobok", recursive: true, owned: false) as Node3D;
        if (player is null || !player.IsInsideTree())
        {
            return;
        }

        _surfaceHud ??= FindDescendant<SurfaceHudOverlay>(surface.GetParent());
        if (!SurfaceWalkActive(surface))
        {
            return;
        }

        _surface = surface;
        _hub = null;
        _worldSeed = SessionSeed();
        _dummyEnabled = false;
        if (_card is not null)
        {
            _card.Placement = PetHudPlacement.Surface;
        }

        BindPlayer(player);
    }

    private void BindPlayer(Node3D player)
    {
        if (player.GetParent() is not Node3D parent)
        {
            return;
        }

        _player = player;
        EnsureCompanion(parent);
        EnsureDummy(parent);
        EnsureRoster();
        EnsureRuntime();
        _bound = true;
        _bindPoll = BindPollSeconds;
        if (_collection.Count == 0)
        {
            ShowMessage("Питомца нет: F11 → «МАГАЗИН» — купить в станционном питомнике.");
        }
    }

    private void EnsureCompanion(Node3D parent)
    {
        if (_companion is not null && IsInstanceValid(_companion))
        {
            if (_companion.GetParent() != parent)
            {
                _companion.GetParent()?.RemoveChild(_companion);
                parent.AddChild(_companion);
            }

            return;
        }

        _companion = new PetCompanion { Name = "PetCompanion" };
        parent.AddChild(_companion);
    }

    private void EnsureDummy(Node3D parent)
    {
        if (!_dummyEnabled)
        {
            if (_dummy is not null && IsInstanceValid(_dummy))
            {
                _dummy.QueueFree();
            }

            _dummy = null;
            return;
        }

        if (_dummy is not null && IsInstanceValid(_dummy))
        {
            return;
        }

        _dummy = new PetTrainingDummy { Name = "PetTrainingDummy" };
        parent.AddChild(_dummy);
        _dummy.Configure(DummyHome);
    }

    private void EnsureRoster()
    {
        if (_rosterLoaded)
        {
            return;
        }

        _rosterLoaded = true;

        // Питомцев не выдают «с рождения»: без сохранённой коллекции игра начинается без питомца,
        // а первого покупают в станционном питомнике за кредиты.
        _collection = new PetCollectionState();
        if (Godot.FileAccess.FileExists(CollectionPath))
        {
            string text = Godot.FileAccess.GetFileAsString(CollectionPath);
            if (!string.IsNullOrWhiteSpace(text) && PetCollectionState.TryFromJson(text, out PetCollectionState saved))
            {
                _collection = saved;
            }
        }

        _collection.Normalize();
        _summoned = _collection.IsSummoned && _collection.ActivePet is not null;
        _runtimeLoadedFromDisk = true;
    }

    private void EnsureRuntime()
    {
        _collection.Normalize();
        OwnedPet? active = _collection.ActivePet;
        if (active is null)
        {
            _runtime = null;
            _companion?.SetPetVisible(false);
            return;
        }

        // Активный питомец не менялся (например, куплен второй в питомник): сохраняем текущий
        // runtime с позицией и потребностями, чтобы покупка не сбрасывала питомца на спавн.
        if (!_runtimeLoadedFromDisk
            && _runtime is not null
            && _runtime.InstanceSeed == active.InstanceSeed
            && string.Equals(_runtime.DefinitionKey, active.DefinitionKey, StringComparison.Ordinal))
        {
            _companion?.Bind(_runtime);
            _companion?.SetPetVisible(_summoned);
            return;
        }

        PetRuntime? restored = null;
        if (_runtimeLoadedFromDisk && Godot.FileAccess.FileExists(RuntimePath))
        {
            string text = Godot.FileAccess.GetFileAsString(RuntimePath);
            if (!string.IsNullOrWhiteSpace(text) && PetRuntime.TryFromJson(text, out PetRuntime? saved))
            {
                restored = saved;
            }
        }

        _runtimeLoadedFromDisk = false;
        if (restored is null
            || restored.InstanceSeed != active.InstanceSeed
            || !string.Equals(restored.DefinitionKey, active.DefinitionKey, StringComparison.Ordinal))
        {
            restored = PetRuntime.CreateFor(active);
            if (restored is not null)
            {
                Vector3 spawn = SpawnPoint();
                restored.State.Position = new Vector3D(spawn.X, 0.0, spawn.Z);
            }
        }

        _runtime = restored;
        if (_runtime is not null)
        {
            _companion?.Bind(_runtime);
            _companion?.SnapToRuntime();
            _companion?.SetPetVisible(_summoned);
        }
    }

    private void StepRuntime(double dt)
    {
        if (_runtime is null)
        {
            return;
        }

        _accumulator += dt;
        int steps = 0;
        while (_accumulator >= PetRuntime.FixedStepSeconds && steps < PetRuntime.MaxCatchUpSteps)
        {
            PetContext context = BuildContext();
            PetStepResult step = _runtime.Step(context, PetRuntime.FixedStepSeconds);
            ApplyStepResult(step);
            _accumulator -= PetRuntime.FixedStepSeconds;
            steps++;
            _saveDirty = true;
        }

        if (steps >= PetRuntime.MaxCatchUpSteps)
        {
            _accumulator = 0.0;
        }
    }

    private void ApplyStepResult(PetStepResult step)
    {
        foreach (PetEvent stepEvent in step.Events)
        {
            if (stepEvent.Type == PetEventType.SpecialUsed)
            {
                _companion?.PulseSpecial();
            }

            if (stepEvent.Type is PetEventType.Fed or PetEventType.Played or PetEventType.SpecialUsed)
            {
                _message = stepEvent.Message;
                _messageTimer = MessageSeconds;
            }

            PetEventRaised?.Invoke(stepEvent);
        }

        foreach (PetEffect effect in step.Effects)
        {
            if (effect.Kind == PetEffectKind.Damage
                && effect.Target == PetEffectTarget.Hostile
                && effect.TargetId == PetTrainingDummy.ThreatId
                && _dummy is not null
                && _dummy.IsAlive)
            {
                if (_dummy.TakeDamage(effect.Amount))
                {
                    _message = "Тренажёрный дрон разбит. Перезарядка...";
                    _messageTimer = MessageSeconds;
                    if (_foodStock < MaxFoodStock)
                    {
                        _foodStock++;
                    }

                    _saveDirty = true;
                }
            }
            else if (effect.Kind == PetEffectKind.Heal
                && effect.Target == PetEffectTarget.Self
                && _runtime is not null)
            {
                PetAiModel.Heal(_runtime.State, effect.Amount);
            }
        }
    }

    private PetContext BuildContext()
    {
        Vector3 player = _player?.Position ?? Vector3.Zero;
        var hostiles = new List<PetThreat>(1);
        if (_dummy is not null && _dummy.ToThreat() is { } threat)
        {
            hostiles.Add(threat);
        }

        return new PetContext
        {
            OwnerId = 1,
            OwnerPosition = new Vector3D(player.X, 0.0, player.Z),
            OwnerHealthFraction = 1.0,
            FoodAvailable = _foodStock > 0,
            OtherPetsNearOwner = false,
            Hostiles = hostiles,
            Obstacles = Array.Empty<PetObstacle>(),
        };
    }

    private void CycleQuickCommand()
    {
        _commandCycle = (_commandCycle + 1) % QuickCycle.Length;
        ExecuteCommand(QuickCycle[_commandCycle]);
    }

    private void OpenPanel()
    {
        if (_panel is null || _panel.IsOpen)
        {
            return;
        }

        RebuildShop();
        _panel.Open(PetNurseryModel.For(_collection, _runtime?.State), OnPanelClosedByUi);
        if (HubUsable)
        {
            _hub!.SetInputBlocked(true);
        }

        if (!_contextPushed && Controls.Instance is not null)
        {
            Controls.Push(InputContext.StationModal);
            _contextPushed = true;
        }

        _card?.HideCard();
    }

    private void ClosePanel()
    {
        _panel?.Close();
    }

    private void OnPanelClosedByUi()
    {
        PopContext();
        if (HubUsable)
        {
            _hub!.SetInputBlocked(false);
        }

        if (_companion is not null && IsPlayerValid())
        {
            _companion.SetPetVisible(_summoned && _runtime is not null);
        }

        _saveDirty = true;
    }

    private void PopContext()
    {
        if (!_contextPushed)
        {
            return;
        }

        _contextPushed = false;
        if (Controls.Instance is not null)
        {
            Controls.Pop(InputContext.StationModal);
        }
    }

    private void OnActivateRequested(ulong seed)
    {
        if (_collection.Find(seed) is null)
        {
            _panel?.SetStatus("Питомец не найден в коллекции.");
            return;
        }

        if (_collection.ActiveInstanceSeed == seed)
        {
            _panel?.SetStatus("Этот питомец уже активен.");
            return;
        }

        if (!_collection.TrySetActive(seed))
        {
            _panel?.SetStatus("Не удалось выбрать активного питомца.");
            return;
        }

        _runtimeLoadedFromDisk = false;
        EnsureRuntime();
        _saveDirty = true;
        RefreshPanel();
        _panel?.SetStatus("Активный питомец: " + (_runtime?.Name ?? "—"));
        ShowMessage("Активный питомец: " + (_runtime?.Name ?? "—"));
    }

    /// <summary>
    /// Призывает или убирает активного питомца (клавиша <c>F8</c> и кнопка панели).
    /// </summary>
    /// <returns><see langword="true"/>, если состояние призыва изменилось.</returns>
    public bool ToggleSummon()
    {
        if (_collection.ActivePet is null)
        {
            ShowMessage("Питомца нет: купите его в станционном питомнике (F11 → «МАГАЗИН»).");
            _panel?.SetStatus(_message);
            RefreshPanel();
            return false;
        }

        bool next = !_summoned;
        if (!_collection.TrySetSummoned(next))
        {
            _summoned = _collection.IsSummoned;
        }
        else
        {
            _summoned = next;
        }

        _saveDirty = true;
        if (_runtime is null)
        {
            EnsureRuntime();
        }

        if (_companion is not null && IsInstanceValid(_companion) && _runtime is not null)
        {
            if (_summoned)
            {
                _companion.Bind(_runtime);
                _companion.SnapToRuntime();
            }

            _companion.SetPetVisible(_summoned);
        }

        string name = _runtime?.Name ?? "Питомец";
        ShowMessage(_summoned ? name + " рядом." : name + " убран.");
        _panel?.SetStatus(_message);
        RefreshPanel();
        return true;
    }

    /// <summary>
    /// Перестраивает витрину питомника под текущую станцию и кредиты (вне станции — <see langword="null"/>).
    /// </summary>
    public void RebuildShop()
    {
        _shop = HubUsable
            ? PetShopModel.For(_worldSeed, _stationName, GameContext.PetShopCredits, _collection)
            : null;
        _panel?.SetShop(_shop);
    }

    private void SyncShopCredits()
    {
        if (_shop is null)
        {
            return;
        }

        _shop = _shop.WithCredits(GameContext.PetShopCredits);
        _panel?.SetShop(_shop);
    }

    private void OnPurchaseRequested(int offerIndex)
    {
        if (_shop is null)
        {
            _panel?.SetStatus("Питомник есть только на станции.");
            return;
        }

        PetShopPurchaseResult result = _shop.Purchase(_collection, GameContext.PetShopWallet, offerIndex);
        string message = result.Succeeded
            ? result.Message + (PromptFormatter.IsGamepad(Controls.HintDevice) ? " X — вызвать." : " F8 — вызвать.")
            : result.Message;
        _panel?.SetStatus(message);
        ShowMessage(message);
        if (!result.Succeeded)
        {
            SyncShopCredits();
            RefreshPanel();
            return;
        }

        // Купленный питомец лежит в коллекции, но не призван сам по себе: призыв решает игрок.
        // Сбрасывать флаг нельзя — покупка второго питомца в питомник не должна убирать
        // уже призванного активного питомца с экрана.
        _summoned = _collection.IsSummoned && _collection.ActivePet is not null;
        _runtimeLoadedFromDisk = false;
        EnsureRuntime();
        _saveDirty = true;
        RebuildShop();
        RefreshPanel();
    }

    private void OnPanelCommandRequested(ulong seed, PetCommand command)
    {
        if (_runtime is not null && _runtime.InstanceSeed == seed)
        {
            ExecuteCommand(command);
            RefreshPanel();
            return;
        }

        OwnedPet? pet = _collection.Find(seed);
        if (pet is null)
        {
            _panel?.SetStatus("Питомец не найден.");
            return;
        }

        if (command is PetCommand.Attack or PetCommand.Special)
        {
            _panel?.SetStatus("Атака и особая доступны только активному питомцу.");
            return;
        }

        PetRuntime? temporary = PetRuntime.CreateFor(pet);
        if (temporary is null)
        {
            _panel?.SetStatus("Вид питомца неизвестен каталогу.");
            return;
        }

        PetCommandResult result = temporary.Command(command, BuildContext());
        if (result.Accepted)
        {
            if (command == PetCommand.Feed && _foodStock > 0)
            {
                _foodStock--;
            }

            temporary.SyncTo(_collection);
            _saveDirty = true;
        }

        _panel?.SetStatus(result.Message + " (питомник)");
        ShowMessage(result.Message);
        RefreshPanel();
    }

    private void RefreshPanel()
    {
        if (_panel?.IsOpen != true)
        {
            return;
        }

        _panel.Refresh(PetNurseryModel.For(_collection, _runtime?.State));
        _panelRefresh = PanelRefreshSeconds;
    }

    private void RefreshPanelIfOpen(double dt)
    {
        if (_panel?.IsOpen != true)
        {
            return;
        }

        _panelRefresh -= dt;
        if (_panelRefresh <= 0.0)
        {
            _panelRefresh = PanelRefreshSeconds;
            SyncShopCredits();
            _panel.Refresh(PetNurseryModel.For(_collection, _runtime?.State));
        }
    }

    private void CreateUi()
    {
        // Карточка и панель живут на разных слоях: панель — модалка поверх панелей хаба,
        // карточка — фон, который любая модалка обязана перекрывать (регресс «пет поверх аркады»).
        _cardLayer = new CanvasLayer { Name = "PetCardLayer", Layer = CardLayer };
        AddChild(_cardLayer);
        _card = new PetCompanionCard { Name = "PetCompanionCard" };
        _cardLayer.AddChild(_card);
        _card.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panelLayer = new CanvasLayer { Name = "PetPanelLayer", Layer = PanelLayer };
        AddChild(_panelLayer);
        _panel = new PetNurseryPanel { Name = "PetNurseryPanel" };
        _panelLayer.AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.ActivateRequested += OnActivateRequested;
        _panel.CommandRequested += OnPanelCommandRequested;
        _panel.PurchaseRequested += OnPurchaseRequested;
        _panel.SummonRequested += OnSummonRequested;
    }

    private void OnSummonRequested()
    {
        ToggleSummon();
        RefreshPanel();
    }

    private void UpdateUi(bool visible)
    {
        if (_card is null)
        {
            return;
        }

        if (!visible)
        {
            _card.HideCard();
            return;
        }

        bool pad = PromptFormatter.IsGamepad(Controls.HintDevice);
        if (_runtime is null)
        {
            // Краткая подсказка новичку без питомца: где купить (исчезает вместе с сообщением).
            if (_messageTimer > 0.0 && !string.IsNullOrWhiteSpace(_message))
            {
                _card.Present(
                    visible: true,
                    name: "Питомца нет",
                    summoned: false,
                    moodLabel: string.Empty,
                    modeLabel: "Питомник станции",
                    health01: 0.0,
                    mood01: 0.0,
                    special01: 0.0,
                    specialReady: false,
                    food: _foodStock,
                    hotkeys: PetCompanionHudText.NoPetHotkeys(pad),
                    hints: string.Empty,
                    message: _message);
            }
            else
            {
                _card.HideCard();
            }

            return;
        }

        _card.Present(
            visible: true,
            name: _runtime.Name,
            summoned: _summoned,
            moodLabel: _runtime.MoodLabel,
            modeLabel: _runtime.ModeLabel,
            health01: _runtime.HealthFraction,
            mood01: _runtime.MoodFraction,
            special01: _runtime.SpecialCooldownFraction,
            specialReady: _runtime.SpecialReady,
            food: _foodStock,
            hotkeys: PetCompanionHudText.Hotkeys(pad),
            hints: PetCompanionHudText.SummonHint(pad, _summoned),
            message: _messageTimer > 0.0 ? _message : string.Empty);
    }

    private void ShowMessage(string message)
    {
        _message = message ?? string.Empty;
        _messageTimer = string.IsNullOrWhiteSpace(_message) ? 0.0 : MessageSeconds;
    }

    private bool HubUsable => _hub is not null && IsInstanceValid(_hub);

    private bool SimulationActive()
    {
        if (HubUsable)
        {
            return _hub!.IsPlaying && !_hub.IsLaunching;
        }

        return _surface is not null && SurfaceWalkActive(_surface);
    }

    private bool SurfaceWalkActive(SurfaceWorldView surface)
    {
        if (!IsInstanceValid(surface) || !surface.Visible)
        {
            return false;
        }

        if (IsInstanceValid(_surfaceHud))
        {
            return _surfaceHud.Active;
        }

        return _player is { Visible: true };
    }

    private bool InputAllowed()
    {
        if (!Controls.AppFocused)
        {
            return false;
        }

        if (IsPanelOpen)
        {
            return true;
        }

        if (HubUsable)
        {
            return _hub!.IsPlaying
                && !_hub.IsInputBlocked
                && !_hub.IsLaunching
                && Controls.In(InputContext.StationRoam);
        }

        return _surface is not null
            && SurfaceWalkActive(_surface)
            && (Controls.In(InputContext.Flight) || Controls.In(InputContext.FlightLanding));
    }

    private bool IsPlayerValid()
        => _player is not null && IsInstanceValid(_player) && _player.IsInsideTree();

    /// <summary>
    /// Можно ли рисовать HUD-карточку в этом кадре: она уступает любой модалке и панели,
    /// а после их закрытия возвращается (см. <see cref="PetCompanionHudPolicy"/>).
    /// </summary>
    /// <returns><see langword="true"/>, если карточка не перекрывает панели.</returns>
    private bool CanShowCard()
        => PetCompanionHudPolicy.ShouldShowCard(
            hasData: true,
            simulating: true,
            modalOpen: AnyModalOpen(),
            panelOpen: IsPanelOpen,
            appFocused: Controls.AppFocused);

    /// <summary>
    /// Открыта ли любая модалка бесшовного мира: панели хаба и аркада (слой 20), диалог,
    /// рынок, карта, путеводитель, пауза, настройки, фоторежим, инвентарь, меню.
    /// </summary>
    /// <remarks>
    /// Источник истины — стек контекстов <see cref="Controls"/> (каждая модалка кладёт свой
    /// контекст ввода) плюс флаги хаба: часть панелей блокирует ввод, но не контекст.
    /// </remarks>
    /// <returns><see langword="true"/>, если карточку нужно скрыть.</returns>
    private bool AnyModalOpen()
    {
        if (HubUsable
            && (_hub!.IsInputBlocked || _hub.IsDialogueOpen || _hub.IsGuideOpen || _hub.EmoteWheelOpen || _hub.IsLaunching))
        {
            return true;
        }

        if (Controls.Instance is null)
        {
            return false;
        }

        foreach (InputContext context in ModalContexts)
        {
            if (Controls.Contains(context))
            {
                return true;
            }
        }

        return false;
    }

    private static InputContext[] BuildModalContexts()
    {
        var modal = new List<InputContext>(8);
        foreach (InputContext context in Enum.GetValues<InputContext>())
        {
            if (context.IsModal())
            {
                modal.Add(context);
            }
        }

        return modal.ToArray();
    }

    private void SuspendBinding()
    {
        SaveAll();
        if (_panel?.IsOpen == true)
        {
            ClosePanel();
        }

        if (_companion is not null && IsInstanceValid(_companion))
        {
            _companion.QueueFree();
        }

        if (_dummy is not null && IsInstanceValid(_dummy))
        {
            _dummy.QueueFree();
        }

        _bound = false;
        _player = null;
        _companion = null;
        _dummy = null;
        _rosterLoaded = false;
        _runtimeLoadedFromDisk = true;
        _accumulator = 0.0;
        _summoned = false;
        _shop = null;
        _panel?.SetShop(null);
        _card?.HideCard();
    }

    private void UnbindPlayer()
    {
        if (_bound)
        {
            SaveAll();
        }

        if (_panel?.IsOpen == true)
        {
            ClosePanel();
        }

        if (_companion is not null && IsInstanceValid(_companion))
        {
            _companion.QueueFree();
        }

        if (_dummy is not null && IsInstanceValid(_dummy))
        {
            _dummy.QueueFree();
        }

        _bound = false;
        _player = null;
        _companion = null;
        _dummy = null;
        _card?.HideCard();
        _accumulator = 0.0;
        _summoned = false;
        _shop = null;
        _panel?.SetShop(null);
    }

    private Vector3 SpawnPoint()
    {
        Vector3 player = _player?.Position ?? Vector3.Zero;
        return player + new Vector3(1.0f, 0.0f, 0.9f);
    }

    private void FlushSave(double dt)
    {
        if (!_saveDirty)
        {
            return;
        }

        _savePoll -= dt;
        if (_savePoll > 0.0)
        {
            return;
        }

        _savePoll = SavePollSeconds;
        SaveAll();
    }

    private void SaveAll()
    {
        if (_runtime is not null)
        {
            _runtime.SyncTo(_collection);
        }

        _collection.TrySetSummoned(_summoned && _collection.ActivePet is not null);
        _collection.Normalize();
        WriteText(CollectionPath, _collection.ToJson());
        if (_runtime is not null)
        {
            WriteText(RuntimePath, _runtime.ToJson());
        }

        _saveDirty = false;
        _savePoll = SavePollSeconds;
    }

    private static void WriteText(string path, string text)
    {
        using Godot.FileAccess? file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
        file?.StoreString(text);
    }

    private static ulong SessionSeed()
    {
        ulong seed = GameContext.Session?.WorldSeed ?? 0UL;
        return seed != 0UL ? seed : GameContext.DefaultWorldSeed;
    }

    private static Color MoodColor(double mood01) => mood01 switch
    {
        >= 0.8 => StationHubUiTheme.Green,
        >= 0.6 => StationHubUiTheme.Cyan,
        >= 0.4 => StationHubUiTheme.TextMain,
        >= 0.2 => StationHubUiTheme.Orange,
        _ => StationHubUiTheme.Red,
    };

    private T? FindAncestor<T>()
        where T : Node
    {
        for (Node? node = GetParent(); node is not null; node = node.GetParent())
        {
            if (node is T match)
            {
                return match;
            }
        }

        return null;
    }

    private static T? FindDescendant<T>(Node? root)
        where T : Node
    {
        if (root is null)
        {
            return null;
        }

        foreach (Node child in root.GetChildren())
        {
            if (child is T match)
            {
                return match;
            }

            T? nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }
}