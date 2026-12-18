using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Input;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Diagnostics;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Display;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Guide;
using DarkSpace.UI.Input;
using DarkSpace.UI.Multiplayer;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Главное меню игры: живой «игровой» 3D-космос в фоне и PS1-виджеты поверх него.
/// </summary>
/// <remarks>
/// Фон — реальная 3D-сцена в <see cref="MenuCosmosView"/>: система и планета из
/// <c>StarSystemModel</c> (тот же процедурный мир, что и в полёте), шейдер планеты по её типу,
/// атмосферная оболочка, небо и свет звезды. Старый 2D-шейдер
/// <c>assets/shaders/planet_background.gdshader</c> сохранён как запасной вариант.
/// Никаких растровых ассетов не используется — всё считает GPU.
/// </remarks>
public partial class MainMenu : Control
{
    private const float SpinSpeed = 0.05f;
    private const string GameScene = "res://src/Gameplay/Ship/SystemFlightView.tscn";
    private const string HubScene = "res://src/Gameplay/Station/StationHubView.tscn";
    private const string SettingsPanelScene = "res://src/UI/Menus/SettingsPanel.tscn";
    private const string GuidePanelScene = "res://src/UI/Guide/GuidePanel.tscn";
    private const string WeeklyPanelScene = "res://src/UI/Menus/WeeklyGatheringPanel.tscn";
    private const string WhatsNewPanelScene = "res://src/UI/Menus/WhatsNewPanel.tscn";
    private const string PlayerEditorPanelScene = "res://src/UI/Menus/PlayerEditorPanel.tscn";
    private const string NewGameSetupPanelScene = "res://src/UI/Menus/NewGameSetupPanel.tscn";
    private const string VersionSettingName = "application/config/version";
    private const int WhatsNewPageScrollSteps = 8;

    /// <summary>Слой паузы хаба: выше HUD хаба (10) и UI-контроллера хаба (20), ниже WarpOverlay (90) и Ps1Overlay (100).</summary>
    private const int HubPauseLayerIndex = 30;
    private static readonly InputAction[] GuideNavigateActions =
    {
        InputAction.UiLeft, InputAction.UiRight, InputAction.UiPageUp, InputAction.UiPageDown,
        InputAction.UiTabPrev, InputAction.UiTabNext, InputAction.UiConfirm, InputAction.GuideBackToList,
    };

    private const float MenuAmbienceFadeInSeconds = 1.0f;
    private const float MenuAmbienceFadeOutSeconds = 0.4f;
    private const float QuitFadeSeconds = 0.15f;
    private const float QuitDelaySeconds = 0.16f;
    private const float AbortDeniedVolumeOffsetDb = -3f;

    /// <summary>Сколько систем максимум перебирает фон меню, обходя чёрные дыры (тёмный кадр).</summary>
    private const int MaxBackgroundSystems = 6;

    private ColorRect _background = null!;
    private ShaderMaterial _material = null!;
    private MenuCosmosView _cosmos = null!;
    private bool _cosmosActive;
    private MenuTitle _title = null!;
    private MenuStatusBar _statusBar = null!;
    private SettingsPanel _settingsPanel = null!;
    private GuidePanel _guidePanel = null!;

    // Путеводитель меню — модалка-переключатель с защитной паузой закрытия: H/F1 открывает и
    // закрывает, повторный тап в портальном переходе не воскрешает панель (см. ModalContextModel).
    private readonly ModalContextModel _guideModal = new();
    private WeeklyGatheringPanel _weeklyPanel = null!;
    private WhatsNewPanel _whatsNewPanel = null!;
    private PlayerEditorPanel _playerEditorPanel = null!;
    private NewGameSetupPanel _newGamePanel = null!;
    private bool _appearanceFromSetup;
    private AchievementPanel _achievementsPanel = null!;
    private AchievementToastOverlay _achievementToast = null!;
    private Button _achievementsButton = null!;
    private Control _menu = null!;
    private MainMenuLayoutResult _menuLayout = null!;
    private readonly Dictionary<MainMenuItemId, Button> _menuButtons = new();
    private readonly Dictionary<MainMenuSection, MenuSectionHeader> _sectionHeaders = new();
    private WarpOverlay _warp = null!;
    private Button _continueButton = null!;
    private Button _loadButton = null!;
    private SaveSlotsPanel _slotsPanel = null!;
    private Button _multiplayerButton = null!;
    private Button _weeklyButton = null!;
    private Button _playerEditorButton = null!;
    private Button _settingsButton = null!;
    private Button _whatsNewButton = null!;
    private Label _versionLabel = null!;
    private MultiplayerMenuPanel _multiplayerPanel = null!;
    private MultiplayerLobbyPanel _lobbyPanel = null!;
    private NetSession? _netSession;
    private bool _netGameTransition;
    private StationHubView? _hub;
    private StationHubController? _hubController;
    private CanvasLayer _hubPauseLayer = null!;
    private PauseMenuPanel _hubPauseMenu = null!;
    private bool _hubPauseOpen;
    private bool _hubFromContinue;
    private ulong _hubSeed;
    private bool _quitting;
    private string _lastHints = string.Empty;

    private float _aspect = 1.6f;

    /// <inheritdoc />
    public override void _Ready()
    {
        Log.AddSink(new GodotLogSink());

        // Диагностика доступна из любого экрана: журнал один на сессию, оверлей живёт в корне.
        DiagnosticsRuntime.Initialize();
        DiagnosticsOverlay.EnsureInstalled(this);
        DiagnosticsOverlay.PauseWorld = true;

        // Рандомизируем глобальный ГПСЧ, чтобы фон/«новая игра» отличались между запусками.
        GD.Randomize();

        GameContext.SaveDirectory = ProjectSettings.GlobalizePath("user://saves");

        Theme = PsxMenuTheme.Create();

        _background = GetNode<ColorRect>("Background");
        _material = (ShaderMaterial)_background.Material;

        // Живой 3D-космос: настоящая система/планета из ядра в SubViewport, поверх старого
        // 2D-шейдера (он остаётся запасным вариантом). Слой сразу над Background, под UI.
        _cosmos = new MenuCosmosView { Name = "MenuCosmos" };
        AddChild(_cosmos);
        MoveChild(_cosmos, 1);

        _title = GetNode<MenuTitle>("Layout/Title");
        _statusBar = GetNode<MenuStatusBar>("StatusBar");
        _menu = GetNode<Control>("Layout/Menu");
        _continueButton = GetNode<Button>("Layout/Menu/ContinueButton");
        _loadButton = GetNode<Button>("Layout/Menu/LoadButton");
        _loadButton.Text = MenuContinueLabel.LoadSlots;
        _loadButton.TooltipText = MenuContinueLabel.LoadSlotsTooltip;
        _multiplayerButton = GetNode<Button>("Layout/Menu/MultiplayerButton");
        _weeklyButton = GetNode<Button>("Layout/Menu/WeeklyButton");
        _playerEditorButton = GetNode<Button>("Layout/Menu/PlayerEditorButton");
        _achievementsButton = GetNode<Button>("Layout/Menu/AchievementsButton");
        _achievementsButton.TooltipText = "Открытые достижения, награды и прогресс пилота";
        _settingsButton = GetNode<Button>("Layout/Menu/SettingsButton");
        _whatsNewButton = GetNode<Button>("Layout/Menu/WhatsNewButton");
        _versionLabel = GetNode<Label>("VersionLabel");

        CreateMenuSectionHeaders();
        RegisterMenuButtons();
        ApplyMenuLayout();

        string gameVersion = ReadGameVersion();
        _versionLabel.Text = WhatsNewCatalog.VersionBadge(gameVersion);

        SettingsStore.EnsureLoaded();
        ApplyEarlySettings();

        _settingsPanel = GD.Load<PackedScene>(SettingsPanelScene).Instantiate<SettingsPanel>();
        AddChild(_settingsPanel);

        _guidePanel = GD.Load<PackedScene>(GuidePanelScene).Instantiate<GuidePanel>();
        _guidePanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_guidePanel);

        _weeklyPanel = GD.Load<PackedScene>(WeeklyPanelScene).Instantiate<WeeklyGatheringPanel>();
        _weeklyPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_weeklyPanel);
        _weeklyPanel.CloseRequested += OnWeeklyGatheringClosed;

        _whatsNewPanel = GD.Load<PackedScene>(WhatsNewPanelScene).Instantiate<WhatsNewPanel>();
        _whatsNewPanel.MouseFilter = MouseFilterEnum.Stop;
        _whatsNewPanel.Version = gameVersion;
        AddChild(_whatsNewPanel);
        _whatsNewPanel.CloseRequested += OnWhatsNewClosed;

        _playerEditorPanel = GD.Load<PackedScene>(PlayerEditorPanelScene).Instantiate<PlayerEditorPanel>();
        _playerEditorPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_playerEditorPanel);
        _playerEditorPanel.CloseRequested += OnPlayerEditorClosed;

        _newGamePanel = GD.Load<PackedScene>(NewGameSetupPanelScene).Instantiate<NewGameSetupPanel>();
        _newGamePanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_newGamePanel);
        _newGamePanel.CloseRequested += OnNewGameSetupClosed;
        _newGamePanel.StartRequested += OnNewGameSetupStartRequested;
        _newGamePanel.AppearanceRequested += OnNewGameSetupAppearanceRequested;

        Achievements.EnsureLoaded();
        _achievementsPanel = new AchievementPanel { Name = "AchievementsPanel" };
        _achievementsPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_achievementsPanel);
        _achievementsPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _achievementsPanel.CloseRequested += OnAchievementsClosed;

        _achievementToast = new AchievementToastOverlay { Name = "AchievementToast" };
        AddChild(_achievementToast);
        _achievementToast.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MoveChild(_achievementToast, _achievementsPanel.GetIndex());

        _multiplayerPanel = new MultiplayerMenuPanel { Name = "MultiplayerMenu" };
        AddChild(_multiplayerPanel);
        _multiplayerPanel.LobbyEntered += OnMultiplayerLobbyEntered;
        _multiplayerPanel.Closed += OnMultiplayerMenuClosed;

        _lobbyPanel = new MultiplayerLobbyPanel { Name = "MultiplayerLobby" };
        AddChild(_lobbyPanel);
        _lobbyPanel.Closed += OnMultiplayerLobbyClosed;

        // Список слотов «Загрузить»: та же панель, что в паузе полёта, но только в режиме чтения.
        _slotsPanel = new SaveSlotsPanel { Name = "SaveSlots", Visible = false };
        AddChild(_slotsPanel);
        _slotsPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _slotsPanel.CloseRequested += OnSlotsClosed;
        _slotsPanel.SlotActivated += OnSlotsSlotChosen;

        // Пауза 3D-хаба станции (New Game/Continue): отдельный CanvasLayer поверх HUD/панелей хаба.
        _hubPauseLayer = new CanvasLayer { Name = "HubPauseLayer", Layer = HubPauseLayerIndex };
        AddChild(_hubPauseLayer);
        _hubPauseMenu = new PauseMenuPanel { Name = "HubPauseMenu", Visible = false };
        _hubPauseLayer.AddChild(_hubPauseMenu);
        _hubPauseMenu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hubPauseMenu.ResumeRequested += OnHubPauseResumeRequested;
        _hubPauseMenu.LeaveRequested += OnHubPauseLeaveRequested;

        _netSession = NetSession.Instance;
        if (_netSession != null)
        {
            _netSession.GameStarted += OnNetGameStarted;
        }

        // Постоянный autoload-оверлей перехода (переживает смену сцены под непрозрачным порталом).
        _warp = GetNode<WarpOverlay>("/root/WarpOverlay");

        WireButtons();

        Controls.Reset(InputContext.Menu);
        _lastHints = Controls.MainMenuHint();
        _statusBar.SetHints(_lastHints);
        _statusBar.SetText(string.Empty, animate: false);
        UpdateContinueAvailability();

        _title.Title = "DARK SPACE";

        RefreshBackground();
        Log.Info("MainMenu", "Главное меню загружено.");

        FocusDefaultMenuButton();
        ResumePendingLoad();
    }

    /// <summary>
    /// Создаёт процедурные заголовки смысловых секций («ИГРА», «МИР И ТВОРЧЕСТВО», «СИСТЕМА»)
    /// и кладёт их в общий слой меню: позиции и размеры задаёт <see cref="MainMenuLayout"/>.
    /// </summary>
    private void CreateMenuSectionHeaders()
    {
        foreach (MainMenuSection section in Enum.GetValues<MainMenuSection>())
        {
            var header = new MenuSectionHeader
            {
                Name = $"Section{section}",
                Title = MainMenuLayout.SectionTitle(section),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _menu.AddChild(header);
            _sectionHeaders[section] = header;
        }
    }

    /// <summary>
    /// Связывает идентификаторы раскладки с реальными кнопками сцены, чтобы применить
    /// прямоугольники <see cref="MainMenuLayout"/> без поиска узлов по имени на каждый вызов.
    /// </summary>
    private void RegisterMenuButtons()
    {
        _menuButtons.Clear();
        _menuButtons[MainMenuItemId.Continue] = _continueButton;
        _menuButtons[MainMenuItemId.NewGame] = GetNode<Button>("Layout/Menu/NewGameButton");
        _menuButtons[MainMenuItemId.Load] = _loadButton;
        _menuButtons[MainMenuItemId.Multiplayer] = _multiplayerButton;
        _menuButtons[MainMenuItemId.PlayerEditor] = _playerEditorButton;
        _menuButtons[MainMenuItemId.Achievements] = _achievementsButton;
        _menuButtons[MainMenuItemId.WeeklyGathering] = _weeklyButton;
        _menuButtons[MainMenuItemId.WhatsNew] = _whatsNewButton;
        _menuButtons[MainMenuItemId.Settings] = _settingsButton;
        _menuButtons[MainMenuItemId.Guide] = GetNode<Button>("Layout/Menu/GuideButton");
        _menuButtons[MainMenuItemId.Quit] = GetNode<Button>("Layout/Menu/QuitButton");
    }

    /// <summary>
    /// Переносит чистую раскладку <see cref="MainMenuLayout"/> в узлы: заголовок, секции,
    /// прямоугольники и размеры шрифтов кнопок. При нехватке высоты модель уже уплотнила
    /// размеры, поэтому меню не заезжает на строку подсказок.
    /// </summary>
    private void ApplyMenuLayout()
    {
        _menuLayout = MainMenuLayout.Compute();

        MainMenuRect title = _menuLayout.TitleRect;
        _title.Position = new Vector2(title.X, title.Y);
        _title.Size = new Vector2(title.Width, title.Height);

        foreach (MainMenuSectionLayout section in _menuLayout.Sections)
        {
            if (!_sectionHeaders.TryGetValue(section.Section, out MenuSectionHeader? header))
            {
                continue;
            }

            header.Position = new Vector2(section.HeaderRect.X, section.HeaderRect.Y);
            header.Size = new Vector2(section.HeaderRect.Width, section.HeaderRect.Height);
            header.FontSize = _menuLayout.SectionFontSize;
        }

        foreach (MainMenuItemLayout item in _menuLayout.Items)
        {
            if (!_menuButtons.TryGetValue(item.Id, out Button? button))
            {
                continue;
            }

            button.Position = new Vector2(item.Rect.X, item.Rect.Y);
            button.Size = new Vector2(item.Rect.Width, item.Rect.Height);
            button.AddThemeFontSizeOverride("font_size", _menuLayout.ButtonFontSize);
        }

        if (!_menuLayout.Fits)
        {
            Log.Warning(
                "MainMenu",
                $"Список меню не помещается над подсказками: масштаб {_menuLayout.Scale:0.00}, " +
                $"низ {_menuLayout.MenuBounds.Bottom:0.#} px.");
        }
    }

    /// <summary>
    /// Ставит фокус на первый доступный пункт: «Продолжить», если сохранение есть,
    /// иначе «Новая игра». Подпись «Продолжить» при этом остаётся честной.
    /// </summary>
    private void FocusDefaultMenuButton()
    {
        Button target = _continueButton.Disabled
            ? GetNode<Button>("Layout/Menu/NewGameButton")
            : _continueButton;
        target.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>
    /// Обновляет доступность фокуса у кнопок, зависящих от сохранения: недоступный пункт
    /// не должен ловить фокус клавиатуры/геймпада при проходе по списку.
    /// </summary>
    private void RefreshMenuFocusModes()
    {
        _continueButton.FocusMode = _continueButton.Disabled
            ? Control.FocusModeEnum.None
            : Control.FocusModeEnum.All;
        _loadButton.FocusMode = _loadButton.Disabled
            ? Control.FocusModeEnum.None
            : Control.FocusModeEnum.All;
    }

    /// <summary>
    /// Задаёт явные соседи фокуса по геометрии раскладки: стрелки ходят по строкам и колонкам
    /// сверху вниз, а не «куда ближе» (иначе из левой колонки правая стрелка могла прыгнуть
    /// на широкую кнопку соседней строки). Недоступные пункты пропускаются; на краях списка
    /// фокус остаётся на месте.
    /// </summary>
    private void RefreshFocusNeighbors()
    {
        if (_menuLayout is null)
        {
            return;
        }

        var rows = new List<List<MainMenuItemLayout>>();
        foreach (MainMenuSectionLayout section in _menuLayout.Sections)
        {
            var byRow = new SortedDictionary<int, List<MainMenuItemLayout>>();
            foreach (MainMenuItemLayout item in section.Items)
            {
                if (!byRow.TryGetValue(item.Row, out List<MainMenuItemLayout>? row))
                {
                    row = new List<MainMenuItemLayout>(2);
                    byRow[item.Row] = row;
                }

                row.Add(item);
            }

            foreach (List<MainMenuItemLayout> row in byRow.Values)
            {
                row.Sort((left, right) => left.Column.CompareTo(right.Column));
                rows.Add(row);
            }
        }

        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            List<MainMenuItemLayout> row = rows[rowIndex];
            for (int columnIndex = 0; columnIndex < row.Count; columnIndex++)
            {
                MainMenuItemLayout item = row[columnIndex];
                if (!_menuButtons.TryGetValue(item.Id, out Button? button))
                {
                    continue;
                }

                Button top = ResolveFocusControl(
                    button,
                    FindVerticalNeighbor(rows, rowIndex, columnIndex, -1));
                Button bottom = ResolveFocusControl(
                    button,
                    FindVerticalNeighbor(rows, rowIndex, columnIndex, 1));
                Button left = ResolveFocusControl(
                    button,
                    FindHorizontalNeighbor(row, columnIndex, -1));
                Button right = ResolveFocusControl(
                    button,
                    FindHorizontalNeighbor(row, columnIndex, 1));

                button.FocusNeighborTop = top.GetPath();
                button.FocusNeighborBottom = bottom.GetPath();
                button.FocusNeighborLeft = left.GetPath();
                button.FocusNeighborRight = right.GetPath();
            }
        }
    }

    private MainMenuItemLayout? FindVerticalNeighbor(
        IReadOnlyList<List<MainMenuItemLayout>> rows,
        int rowIndex,
        int columnIndex,
        int direction)
    {
        MainMenuItemLayout current = rows[rowIndex][columnIndex];
        for (int next = rowIndex + direction; next >= 0 && next < rows.Count; next += direction)
        {
            List<MainMenuItemLayout> candidates = EnabledItems(rows[next]);
            if (candidates.Count == 0)
            {
                continue;
            }

            if (candidates.Count == 1)
            {
                return candidates[0];
            }

            float currentCenter = current.Rect.X + (current.Rect.Width * 0.5f);
            MainMenuItemLayout best = candidates[0];
            float bestDistance = float.PositiveInfinity;
            foreach (MainMenuItemLayout candidate in candidates)
            {
                float candidateCenter = candidate.Rect.X + (candidate.Rect.Width * 0.5f);
                float distance = MathF.Abs(candidateCenter - currentCenter);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        return null;
    }

    private MainMenuItemLayout? FindHorizontalNeighbor(
        IReadOnlyList<MainMenuItemLayout> row,
        int columnIndex,
        int direction)
    {
        for (int next = columnIndex + direction; next >= 0 && next < row.Count; next += direction)
        {
            MainMenuItemLayout candidate = row[next];
            if (IsMenuButtonEnabled(candidate.Id))
            {
                return candidate;
            }
        }

        return null;
    }

    private List<MainMenuItemLayout> EnabledItems(IReadOnlyList<MainMenuItemLayout> row)
    {
        var enabled = new List<MainMenuItemLayout>(row.Count);
        foreach (MainMenuItemLayout item in row)
        {
            if (IsMenuButtonEnabled(item.Id))
            {
                enabled.Add(item);
            }
        }

        return enabled;
    }

    private bool IsMenuButtonEnabled(MainMenuItemId id)
        => _menuButtons.TryGetValue(id, out Button? button)
            && !button.Disabled
            && button.FocusMode != Control.FocusModeEnum.None;

    private Button ResolveFocusControl(Button current, MainMenuItemLayout? target)
        => target is { } item && _menuButtons.TryGetValue(item.Id, out Button? button)
            ? button
            : current;

    /// <summary>
    /// Применяет сохранённые настройки, влияющие на запуск: PS1-эффект, экран (режим окна,
    /// разрешение, stretch), громкости/Mute (последние уже применены <c>AudioDirector</c>,
    /// повторный вызов безопасен). Экран берётся из <c>settings.json</c> без сброса на дефолты.
    /// </summary>
    private void ApplyEarlySettings()
    {
        GameSettings settings = SettingsStore.Current;
        Ps1Overlay? ps1 = GetNodeOrNull<Ps1Overlay>("/root/Ps1Overlay");
        if (ps1 != null)
        {
            ps1.EffectEnabled = settings.Ps1Enabled;
        }

        if (!string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            // Меню могло открыться после пересоздания UI: забираем живой размер окна и
            // применяем сохранённый режим (полный экран/размер) до первого кадра.
            DisplayManager.ApplyPersisted();
        }

        AudioDirector.RefreshFromSettings();
    }

    private void WireButtons()
    {
        GetNode<Button>("Layout/Menu/NewGameButton").Pressed += OnNewGame;
        _continueButton.Pressed += OnContinue;
        _loadButton.Pressed += OnLoadSlots;
        _multiplayerButton.Pressed += OnMultiplayer;
        _playerEditorButton.Pressed += OnPlayerEditor;
        _achievementsButton.Pressed += OnAchievements;
        _weeklyButton.Pressed += OnWeeklyGathering;
        GetNode<Button>("Layout/Menu/GuideButton").Pressed += OnGuide;
        _settingsButton.Pressed += OnSettings;
        _whatsNewButton.Pressed += OnWhatsNew;
        GetNode<Button>("Layout/Menu/QuitButton").Pressed += OnQuitPressed;

        foreach (Node child in _menu.GetChildren())
        {
            if (child is not PsxMenuButton button)
            {
                continue;
            }

            button.FocusEntered += () => AudioDirector.PlayUi(UiCue.Hover);
            button.MouseEntered += () => AudioDirector.PlayUi(UiCue.Hover);
            button.ButtonDown += () => AudioDirector.PlayUi(UiCue.Click);
        }

        _settingsPanel.SpinToggled += on =>
        {
            _material.SetShaderParameter("spin_speed", on ? SpinSpeed : 0.0f);
            _cosmos.SetSpinEnabled(on);
        };
        _settingsPanel.StarsToggled += on =>
        {
            _material.SetShaderParameter("star_amount", on ? 1.0f : 0.0f);
            _cosmos.SetStarsEnabled(on);
        };
        _settingsPanel.Closed += OnSettingsClosed;
    }

    private void OnSettings()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen
            || _newGamePanel.IsOpen || _achievementsPanel.IsOpen)
        {
            return;
        }

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
            PopMenuModal();
            AudioDirector.PlayUi(UiCue.PanelClose);
            _settingsButton.CallDeferred(Control.MethodName.GrabFocus);
        }
        else
        {
            // Путеводитель уступает настройкам — закрываем его вместе с контекстом.
            CloseMenuGuide();
            _settingsPanel.Open();
            Controls.Push(InputContext.MenuModal);
            AudioDirector.PlayUi(UiCue.PanelOpen);
        }
    }

    private void OnSettingsClosed()
    {
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        _settingsButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private static void PopMenuModal()
    {
        if (Controls.In(InputContext.MenuModal))
        {
            Controls.Pop(InputContext.MenuModal);
        }
    }

    private void CloseMenuGuide()
    {
        bool wasOpen = _guidePanel.IsOpen;
        _guidePanel.Close();
        // Контекст снимается только если он лежит в стеке — иначе он «застрял» бы поверх меню
        // и съедал Esc после серии открытий/закрытий путеводителя.
        if (_guideModal.Close(MenuToggleClock(), wasOpen) == ModalContextRequest.Pop)
        {
            PopMenuModal();
        }

        if (wasOpen)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }
    }

    private void OnGuide()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen
            || _newGamePanel.IsOpen || _achievementsPanel.IsOpen)
        {
            return;
        }

        if (_guidePanel.IsOpen)
        {
            CloseMenuGuide();
            return;
        }

        OpenMenuGuide();
    }

    /// <summary>Открывает путеводитель главного меню и поднимает его модальный контекст.</summary>
    private void OpenMenuGuide()
    {
        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
            PopMenuModal();
        }

        bool alreadyOpen = _guidePanel.IsOpen;
        _guidePanel.Open();
        if (_guideModal.Open(alreadyOpen) == ModalContextRequest.Push)
        {
            Controls.Push(InputContext.MenuModal);
        }

        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    /// <summary>
    /// Переключает путеводитель по H/F1: открывает закрытый, закрывает открытый и игнорирует
    /// нажатие внутри портального перехода закрытия (<see cref="ModalContextModel"/>).
    /// </summary>
    private void ToggleMenuGuide()
    {
        switch (_guideModal.Toggle(MenuToggleClock(), _guidePanel.IsOpen))
        {
            case ModalContextRequest.Push:
                OpenMenuGuide();
                break;

            case ModalContextRequest.Pop:
                CloseMenuGuide();
                break;
        }
    }

    /// <summary>
    /// Монотонное время UI в секундах для защитной паузы закрытия панелей. Это не игровая логика,
    /// поэтому часы Godot допустимы (симуляция и реплей сюда не обращаются).
    /// </summary>
    private static double MenuToggleClock() => Time.GetTicksMsec() / 1000.0;

    private void OnWeeklyGathering()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen
            || _achievementsPanel.IsOpen)
        {
            return;
        }

        if (_weeklyPanel.IsOpen)
        {
            CloseMenuWeekly();
            return;
        }

        // Путеводитель уступает следующему экрану — закрываем через снятие его контекста.
        CloseMenuGuide();

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
            PopMenuModal();
        }

        _weeklyPanel.Open();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnWeeklyGatheringClosed()
    {
        if (!_weeklyPanel.IsOpen)
        {
            return;
        }

        CloseMenuWeekly();
    }

    private void CloseMenuWeekly()
    {
        _weeklyPanel.Close();
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        _weeklyButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnWhatsNew()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen || _achievementsPanel.IsOpen)
        {
            return;
        }

        if (_whatsNewPanel.IsOpen)
        {
            CloseMenuWhatsNew();
            return;
        }

        // Путеводитель уступает следующему экрану — закрываем через снятие его контекста.
        CloseMenuGuide();

        if (_weeklyPanel.IsOpen)
        {
            _weeklyPanel.Close();
            PopMenuModal();
        }

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
            PopMenuModal();
        }

        _whatsNewPanel.Version = ReadGameVersion();
        _whatsNewPanel.Open();
        PopMenuModal();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnWhatsNewClosed()
    {
        if (!_whatsNewPanel.IsOpen)
        {
            return;
        }

        CloseMenuWhatsNew();
    }

    private void CloseMenuWhatsNew()
    {
        _whatsNewPanel.Close();
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        _whatsNewButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnPlayerEditor()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen || _newGamePanel.IsOpen
            || _achievementsPanel.IsOpen)
        {
            return;
        }

        if (_playerEditorPanel.IsOpen)
        {
            CloseMenuPlayerEditor();
            return;
        }

        // Путеводитель уступает следующему экрану — закрываем через снятие его контекста.
        CloseMenuGuide();

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
            PopMenuModal();
        }

        _playerEditorPanel.Open();
        PopMenuModal();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnPlayerEditorClosed()
    {
        if (!_playerEditorPanel.IsOpen)
        {
            return;
        }

        CloseMenuPlayerEditor();
    }

    private void CloseMenuPlayerEditor()
    {
        _playerEditorPanel.Close();
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        if (_appearanceFromSetup)
        {
            // Редактор открыт из экрана создания персонажа: возвращаемся туда, а не в меню.
            _appearanceFromSetup = false;
            if (_newGamePanel.IsOpen)
            {
                _newGamePanel.ResumeFromAppearance();
                Controls.Push(InputContext.MenuModal);
                AudioDirector.PlayUi(UiCue.PanelOpen);
            }

            return;
        }

        _playerEditorButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnAchievements()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen
            || _newGamePanel.IsOpen || _guidePanel.IsOpen || _settingsPanel.IsOpen || _slotsPanel.IsOpen)
        {
            return;
        }

        if (_achievementsPanel.IsOpen)
        {
            CloseMenuAchievements();
            return;
        }

        _achievementsPanel.Open();
        _achievementToast.Visible = false;
        Controls.Push(InputContext.MenuModal);
    }

    private void OnAchievementsClosed()
    {
        if (!_achievementsPanel.IsOpen)
        {
            return;
        }

        CloseMenuAchievements();
    }

    private void CloseMenuAchievements()
    {
        _achievementsPanel.Close();
        _achievementToast.Visible = true;
        PopMenuModal();
        _achievementsButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private static string ReadGameVersion()
    {
        try
        {
            Variant configured = ProjectSettings.GetSetting(VersionSettingName, WhatsNewCatalog.DefaultVersion);
            return WhatsNewCatalog.NormalizeVersion(configured.AsString());
        }
        catch (Exception)
        {
            return WhatsNewCatalog.DefaultVersion;
        }
    }

    private void OnQuitPressed()
    {
        if (_warp.IsTransitioning || _quitting || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen
            || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen || _achievementsPanel.IsOpen
            || _slotsPanel.IsOpen)
        {
            return;
        }

        _quitting = true;
        AudioDirector.PlayUi(UiCue.Back);
        AudioDirector.StopAll(QuitFadeSeconds);
        SettingsStore.SaveNowIfDirty();
        Achievements.SaveNowIfDirty();
        SceneTreeTimer timer = GetTree().CreateTimer(QuitDelaySeconds);
        timer.Timeout += () => GetTree().Quit();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        // Пока идёт 3D-хаб станции, весь ввод забирают StationHubView и панели хаба; меню не вмешивается.
        if (_hub != null || _warp.IsTransitioning
            || (!_guidePanel.IsOpen && !_weeklyPanel.IsOpen && !_whatsNewPanel.IsOpen
                && !_playerEditorPanel.IsOpen && !_newGamePanel.IsOpen && !_achievementsPanel.IsOpen
                && !_slotsPanel.IsOpen))
        {
            return;
        }

        // Пока открыт путеводитель, ввод принадлежит ему: гасим события до GUI,
        // чтобы Enter/Space/A не нажимали кнопки меню под панелью. У сходки недели
        // мышь должна доходить до её кнопки «ЗАКРЫТЬ», поэтому мышь не гасим.
        if (_guidePanel.IsOpen)
        {
            if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion or InputEventMouseButton)
            {
                GetViewport().SetInputAsHandled();
            }
        }
        else if ((_weeklyPanel.IsOpen || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen
            || _newGamePanel.IsOpen || _achievementsPanel.IsOpen || _slotsPanel.IsOpen)
            && (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        Vector2 size = GetViewportRect().Size;
        float aspect = size.Y > 0 ? size.X / size.Y : 1.6f;
        if (_background.Visible && Mathf.Abs(aspect - _aspect) > 0.001f)
        {
            _aspect = aspect;
            _material.SetShaderParameter("aspect", _aspect);
            _material.SetShaderParameter("planet_center", new Vector2(_aspect * 0.28f, 0.0f));
        }

        if (_achievementToast is not null)
        {
            // Тост достижения не должен висеть поверх путеводителя/настроек/слотов и 3D-хаба.
            _achievementToast.Suppressed = IsMenuModalOpen();
        }

        if (_hub == null && !_warp.IsTransitioning)
        {
            if (_playerEditorPanel.IsOpen)
            {
                HandleMenuPlayerEditorActions();
            }
            else if (_newGamePanel.IsOpen)
            {
                HandleMenuNewGameActions();
            }
            else if (_whatsNewPanel.IsOpen)
            {
                HandleMenuWhatsNewActions();
            }
            else if (_weeklyPanel.IsOpen)
            {
                HandleMenuWeeklyActions();
            }
            else if (_guidePanel.IsOpen)
            {
                HandleMenuGuideActions();
            }
            else if (!_settingsPanel.IsOpen && !_multiplayerPanel.IsOpen && !_lobbyPanel.Visible
                && !_achievementsPanel.IsOpen && !_slotsPanel.IsOpen && !_newGamePanel.IsOpen
                && Controls.PressedOnce(InputAction.GuideToggle))
            {
                // Клавиша путеводителя — переключатель с защитной паузой закрытия: пока идёт
                // портальный переход, ToggleMenuGuide вернёт None и панель не «воскреснет».
                ToggleMenuGuide();
            }
        }

        string hints = Controls.MainMenuHint();
        if (!string.Equals(hints, _lastHints, StringComparison.Ordinal))
        {
            _lastHints = hints;
            _statusBar.SetHints(_lastHints);
        }
    }

    /// <summary>Открыт ли в главном меню полноэкранный экран, поверх которого нельзя рисовать тосты.</summary>
    private bool IsMenuModalOpen()
        => _guidePanel.IsOpen || _settingsPanel.IsOpen || _weeklyPanel.IsOpen
            || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen
            || _achievementsPanel.IsOpen || _slotsPanel.IsOpen || _multiplayerPanel.IsOpen
            || _lobbyPanel.Visible || _hubPauseOpen || _hub is not null;

    private void HandleMenuWhatsNewActions()
    {
        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseMenuWhatsNew();
            return;
        }

        int step = 0;
        if (Controls.PressedOnce(InputAction.UiUp))
        {
            step = -1;
        }
        else if (Controls.PressedOnce(InputAction.UiDown))
        {
            step = 1;
        }
        else if (Controls.PressedOnce(InputAction.UiPageUp) || Controls.PressedOnce(InputAction.UiTabPrev))
        {
            step = -WhatsNewPageScrollSteps;
        }
        else if (Controls.PressedOnce(InputAction.UiPageDown) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            step = WhatsNewPageScrollSteps;
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            step = -1;
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            step = 1;
        }

        if (step != 0)
        {
            _whatsNewPanel.ScrollBy(step);
        }
    }

    private void HandleMenuNewGameActions()
    {
        if (_newGamePanel.IsEditingNickname)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseMenuNewGame();
            return;
        }

        int nav = 0;
        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            nav = -1;
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            nav = 1;
        }

        if (nav != 0)
        {
            _newGamePanel.MoveSelection(nav);
            return;
        }

        int adjust = 0;
        if (Controls.RepeatPressed(InputAction.UiLeft) || Controls.PressedOnce(InputAction.UiTabPrev))
        {
            adjust = -1;
        }
        else if (Controls.RepeatPressed(InputAction.UiRight) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            adjust = 1;
        }

        if (adjust != 0)
        {
            _newGamePanel.AdjustValue(adjust);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            _newGamePanel.ActivateSelected();
        }
    }

    private void OnNewGameSetupClosed()
    {
        if (!_newGamePanel.IsOpen)
        {
            return;
        }

        CloseMenuNewGame();
    }

    private void CloseMenuNewGame()
    {
        _newGamePanel.Close();
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        GetNode<Button>("Layout/Menu/NewGameButton").CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnNewGameSetupAppearanceRequested()
    {
        if (!_newGamePanel.IsOpen || _warp.IsTransitioning || _playerEditorPanel.IsOpen)
        {
            return;
        }

        _appearanceFromSetup = true;
        _newGamePanel.SuspendForAppearance();
        _playerEditorPanel.Open();
        PopMenuModal();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnNewGameSetupStartRequested(NewGameSetup setup)
    {
        if (!_newGamePanel.IsOpen || _warp.IsTransitioning || _hub != null)
        {
            return;
        }

        _newGamePanel.CloseImmediate();
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.Confirm);
        CharacterSetupStore.Replace(setup);
        CharacterSetupStore.SaveNowIfDirty();
        StartNewGameWithSetup(setup);
    }

    private void HandleMenuPlayerEditorActions()
    {
        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseMenuPlayerEditor();
            return;
        }

        int nav = 0;
        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            nav = -1;
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            nav = 1;
        }

        if (nav != 0)
        {
            _playerEditorPanel.MoveSelection(nav);
            AudioDirector.PlayUi(UiCue.Hover, -6f);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiPageUp))
        {
            _playerEditorPanel.ScrollBy(-5);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiPageDown))
        {
            _playerEditorPanel.ScrollBy(5);
            return;
        }

        int adjust = 0;
        if (Controls.RepeatPressed(InputAction.UiLeft) || Controls.PressedOnce(InputAction.UiTabPrev))
        {
            adjust = -1;
        }
        else if (Controls.RepeatPressed(InputAction.UiRight) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            adjust = 1;
        }

        if (adjust != 0)
        {
            bool changed = _playerEditorPanel.AdjustValue(adjust);
            AudioDirector.PlayUi(changed ? UiCue.Click : UiCue.Hover, -4f);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            bool changed = _playerEditorPanel.ActivateSelected();
            AudioDirector.PlayUi(changed ? UiCue.Confirm : UiCue.Click, -4f);
        }
    }

    private void HandleMenuWeeklyActions()
    {
        bool back = Controls.PressedOnce(InputAction.UiBack);
        bool pause = Controls.PressedOnce(InputAction.UiPause);
        if (back || pause)
        {
            CloseMenuWeekly();
        }
    }

    private void HandleMenuGuideActions()
    {
        bool keyboardBack = Controls.PressedOnce(InputAction.UiBack)
            && Controls.LastDevice == InputDeviceKind.KeyboardMouse;
        bool closeByKey = Controls.PressedOnce(InputAction.GuideToggle)
            || Controls.PressedOnce(InputAction.FlightGuide)
            || keyboardBack;
        if (closeByKey)
        {
            CloseMenuGuide();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            if (!_guidePanel.HandleAction(InputAction.UiBack))
            {
                CloseMenuGuide();
            }

            return;
        }

        if (Controls.PressedOnce(InputAction.UiPause))
        {
            CloseMenuGuide();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _guidePanel.HandleAction(InputAction.UiDown);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            _guidePanel.HandleAction(InputAction.UiUp);
            return;
        }

        foreach (InputAction action in GuideNavigateActions)
        {
            if (Controls.PressedOnce(action))
            {
                _guidePanel.HandleAction(action);
                return;
            }
        }
    }

    private void OnMultiplayer()
    {
        if (_warp.IsTransitioning || _hub != null || _lobbyPanel.Visible || _weeklyPanel.IsOpen
            || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen
            || _achievementsPanel.IsOpen)
        {
            return;
        }

        // Путеводитель уступает следующему экрану — закрываем через снятие его контекста.
        CloseMenuGuide();

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
            PopMenuModal();
        }

        if (_multiplayerPanel.IsOpen)
        {
            _multiplayerPanel.Close();
            return;
        }

        // Логотип/кнопки/статус уступают место сетевой панели на пике портала:
        // сквозь неё виден живой космос.
        UiPortalTransition.Run(this, () => SetMenuChromeVisible(false));
        _multiplayerPanel.Open();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnMultiplayerMenuClosed()
    {
        SetMenuChromeVisible(true);
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        _multiplayerButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnMultiplayerLobbyEntered()
    {
        // Панель сетевой игры и фон меняются под непрозрачным порталом, затем лобби раскрывается.
        UiPortalTransition.Run(this, () =>
        {
            _multiplayerPanel.HideForLobby();
            // В лобби показываем космос именно той комнаты: мир хоста для клиента,
            // мир комнаты для хоста — та же система и планета, что будут в полёте.
            ShowNetworkSessionBackground();
        });
        _lobbyPanel.Open();
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void OnMultiplayerLobbyClosed(string? error)
    {
        _lobbyPanel.Visible = false;
        Controls.Reset(InputContext.MenuModal);
        _multiplayerPanel.Open();
        RefreshBackground();
        if (!string.IsNullOrEmpty(error))
        {
            _multiplayerPanel.ShowError(error);
        }
    }

    private void OnNetGameStarted()
    {
        if (_netGameTransition || (_warp.IsTransitioning && !_warp.IsUiTransitioning)
            || _netSession is null || !_netSession.IsActive)
        {
            return;
        }

        _netGameTransition = true;
        // Лобби/панель всасываются в портал как есть; скрываем их на пике под непрозрачным
        // порталом вместе со сменой сцены (WarpOverlay переносит UI-пик на пик сцены).
        UiPortalTransition.Run(this, () =>
        {
            _lobbyPanel.HideForGameStart();
            _multiplayerPanel.HideForLobby();
        });
        AudioDirector.PlayUi(UiCue.Confirm);
        Log.Info("MainMenu", $"Старт сетевой игры: {MultiplayerText.ModeLabel(_netSession.Mode)}, сид 0x{_netSession.WorldSeed:X16}.");
        ChangeSceneWithWarp(GameScene);
    }

    private void OnNewGame()
    {
        if (_warp.IsTransitioning || _guidePanel.IsOpen || _settingsPanel.IsOpen || _hub != null
            || _multiplayerPanel.IsOpen || _lobbyPanel.Visible || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen
            || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen || _achievementsPanel.IsOpen
            || _slotsPanel.IsOpen)
        {
            return;
        }

        // «Новая игра» открывает экран создания персонажа: профессия, режим, ник и сложность-план.
        _newGamePanel.Open();
        PopMenuModal();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void StartNewGameWithSetup(NewGameSetup setup)
    {
        ulong seed = ((ulong)GD.Randi() << 32) ^ GD.Randi();
        (string stationName, PlanetType planetType, int systemIndex) = ResolveHubPlace(seed);
        // Кадр меню втягивается в портал, на пике под ним открывается станционное интро/хаб.
        UiPortalTransition.Run(this, () =>
        {
            if (_hub != null)
            {
                return;
            }

            GameSession session = GameContext.StartNewWithSetup(seed, setup);
            NewGameStartPlan? plan = GameContext.CurrentStartPlan ?? session.StartPlan;
            if (plan is not null)
            {
                Log.Info(
                    "MainMenu",
                    $"Новая игра: ник «{plan.PlayerName}», профессия {plan.Setup.ProfessionInfo.DisplayName}, режим {plan.Setup.ModeInfo.Title}, сложность {plan.Setup.DifficultyInfo.Title} (в планах), песочница: {(plan.IsSandbox ? "да" : "нет")}.");
            }

            StartHub(seed, stationName, planetType, systemIndex, fromContinue: false);
        });
    }

    /// <summary>
    /// Определяет станцию, планету и систему для 3D-хаба детерминированно из сида новой сессии:
    /// стартовая система из <see cref="GameContext.FindFirstStationSystemIndex"/> (та же, с которой
    /// стартует <c>SystemFlightView</c> и которую выбирает профиль старта).
    /// </summary>
    private static (string StationName, PlanetType PlanetType, int SystemIndex) ResolveHubPlace(ulong worldSeed)
    {
        try
        {
            int startIndex = GameContext.FindFirstStationSystemIndex(worldSeed);
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, startIndex);
            var model = new StarSystemModel(system);
            if (model.Station is { } station && model.BodyCount > 0)
            {
                int host = Math.Clamp(station.HostBodyIndex, 0, model.BodyCount - 1);
                return (station.Name, model.Body(host).Planet.Type, startIndex);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("MainMenu", $"Не удалось подобрать место для хаба станции: {ex.Message}");
        }

        return (StationHubView.FallbackStationName, PlanetType.Desert, 0);
    }

    private static StarSystemModel? TryCreateSystemModel(ulong worldSeed, int systemIndex)
    {
        try
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            if (systemIndex < 0 || systemIndex >= galaxy.StarCount)
            {
                return null;
            }

            return StarSystemModel.Create(galaxy, systemIndex);
        }
        catch (Exception ex)
        {
            Log.Warning("MainMenu", $"Не удалось построить модель системы {systemIndex}: {ex.Message}");
            return null;
        }
    }

    private void StartHub(ulong seed, string stationName, PlanetType planetType, int systemIndex, bool fromContinue)
    {
        CloseHubPause(playSound: false, animate: false);
        var scene = GD.Load<PackedScene>(HubScene);
        _hub = scene.Instantiate<StationHubView>();
        _hub.Name = "StationHub";
        _hub.AutoStartOnReady = false;
        _hub.PauseRequested += OnHubPauseRequested;
        _hub.RanksRequested += OnHubRanksRequested;
        AddChild(_hub);
        if (_achievementToast is not null)
        {
            MoveChild(_achievementToast, GetChildCount() - 1);
        }

        // 3D-хаб рисуется в корневом viewport под 2D-канвасом меню, поэтому прячем фон/меню/статус.
        SetMenuVisualsVisible(false);
        _hubSeed = seed;
        _hubFromContinue = fromContinue;
        _hub.Begin(
            worldSeed: seed,
            stationName: stationName,
            planetType: planetType,
            crewCount: 1,
            onBoardShip: OnHubBoardShip,
            onCancel: OnHubCancelled,
            systemIndex: systemIndex);

        StarSystemModel? model = TryCreateSystemModel(seed, systemIndex);
        _hubController = new StationHubController(
            this,
            _hub,
            seed,
            _hub.StationName,
            planetType,
            systemIndex,
            runIndex: 0,
            model: model,
            dockedMode: false,
            acceptOffer: offer => GameContext.SetPendingMissionOffer(offer.OfferIndex),
            diary: DiaryRuntime.Journal(seed));

        _hubPauseMenu.Diary = _hubController.Diary;

        if (_hubController is not null)
        {
            StationMegaSummary mega = _hubController.MegaSummary;
            Log.Info(
                "MainMenu",
                $"Мега-станция старта: «{mega.Name}» ({mega.TierTitle}), палуб {mega.DeckCount}, комнат {mega.RoomCount}, служб {mega.ServiceCount}, тайн {mega.SecretCount}, население {mega.Population}.");
        }

        AudioDirector.SetState(AudioState.Menu, seed, MenuAmbienceFadeOutSeconds);
        Log.Info(
            "MainMenu",
            $"Запуск 3D-хаба станции ({(fromContinue ? "Продолжить" : "Новая игра")}): «{_hub.StationName}», планета {planetType}, система {systemIndex}, сид 0x{seed:X16}.");
    }

    private void OnHubPauseRequested()
    {
        if (_hub is null || _hubPauseOpen || _warp.IsTransitioning || !_hub.IsPlaying || _hub.IsInputBlocked || _hub.IsLaunching)
        {
            return;
        }

        _hubPauseOpen = true;
        _hub.SetInputBlocked(true);
        _hubPauseMenu.WorldSeed = _hubSeed;
        _hubPauseMenu.OpenForStation(_hub.StationName, _hubFromContinue);
        Controls.Push(InputContext.Pause);
        Log.Info("MainMenu", "Пауза станции открыта.");
    }

    /// <summary>
    /// Быстрая клавиша <c>J</c> в 3D-хабе: пауза станции открывается сразу с экраном знаков и рангов.
    /// </summary>
    private void OnHubRanksRequested()
    {
        if (_hub is null || _hubPauseOpen || _warp.IsTransitioning || !_hub.IsPlaying || _hub.IsInputBlocked || _hub.IsLaunching)
        {
            return;
        }

        _hubPauseOpen = true;
        _hub.SetInputBlocked(true);
        _hubPauseMenu.WorldSeed = _hubSeed;
        _hubPauseMenu.OpenForStation(_hub.StationName, _hubFromContinue);
        Controls.Push(InputContext.Pause);
        _hubPauseMenu.OpenRanks();
        Log.Info("MainMenu", "Экран знаков и рангов открыт из хаба станции.");
    }

    private void OnHubPauseResumeRequested()
    {
        if (!_hubPauseOpen)
        {
            return;
        }

        CloseHubPause();
        Log.Info("MainMenu", "Пауза станции закрыта: возврат в хаб.");
    }

    private void OnHubPauseLeaveRequested(PauseLeaveKind kind)
    {
        if (kind == PauseLeaveKind.Quit)
        {
            OnHubPauseQuit();
            return;
        }

        if (!_hubPauseOpen)
        {
            return;
        }

        StationHubView? hub = _hub;
        CloseHubPause();
        if (hub != null && GodotObject.IsInstanceValid(hub) && hub.IsPlaying)
        {
            // Cancel синхронно поднимет onCancel -> OnHubCancelled (FreeHub + возврат меню).
            hub.Cancel();
        }
        else
        {
            OnHubCancelled();
        }
    }

    private void OnHubPauseQuit()
    {
        if (_quitting)
        {
            return;
        }

        _quitting = true;
        CloseHubPause(playSound: false, animate: false);
        FreeHub();
        Controls.Reset(InputContext.Menu);
        SetMenuVisualsVisible(true);
        AudioDirector.PlayUi(UiCue.Back);
        AudioDirector.StopAll(QuitFadeSeconds);
        SettingsStore.SaveNowIfDirty();
        Log.Info("MainMenu", "Выход из игры из паузы станции.");
        SceneTreeTimer timer = GetTree().CreateTimer(QuitDelaySeconds);
        timer.Timeout += () => GetTree().Quit();
    }

    private void CloseHubPause(bool playSound = true, bool animate = true)
    {
        if (!_hubPauseOpen)
        {
            return;
        }

        _hubPauseOpen = false;
        _hubPauseMenu.Close(playSound, animate);
        if (Controls.In(InputContext.Pause))
        {
            // Смена контекста взводит release-гейт: зажатый Esc не переоткроет паузу и не уйдёт в хаб.
            Controls.Pop(InputContext.Pause);
        }

        if (_hub != null && GodotObject.IsInstanceValid(_hub) && _hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }
    }

    private void OnHubBoardShip()
    {
        // Посадка завершена (сцена старта доиграла или Skip): кадр хаба остаётся тёмным,
        // портал втягивает его, под непрозрачным порталом открывается полёт.
        FreeHub();
        Controls.Reset(InputContext.Menu);
        if (_warp.IsTransitioning)
        {
            SetMenuVisualsVisible(true);
            return;
        }

        ChangeSceneWithWarp(GameScene);
    }

    private void OnHubCancelled()
    {
        // Подтверждённый выход из паузы (или отмена вне панели): возвращаем меню без смены сцены.
        // Возврат в меню происходит на пике портала: кадр хаба/паузы всасывается, меню раскрывается.
        bool fromContinue = _hubFromContinue;
        _hubFromContinue = false;
        UiPortalTransition.Run(this, () =>
        {
            CloseHubPause(playSound: false);
            FreeHub();
            GameContext.SetPendingMissionOffer(null);
            Controls.Reset(InputContext.Menu);
            SetMenuVisualsVisible(true);
            AudioDirector.SetState(AudioState.Menu, _hubSeed, MenuAmbienceFadeOutSeconds);
            Button focus = fromContinue && !_continueButton.Disabled
                ? _continueButton
                : GetNode<Button>("Layout/Menu/NewGameButton");
            focus.CallDeferred(Control.MethodName.GrabFocus);
            Log.Info("MainMenu", fromContinue ? "3D-хаб станции закрыт: возврат в главное меню." : "3D-хаб станции отменён игроком.");
        });
    }

    private void FreeHub()
    {
        CloseHubPause(playSound: false);
        if (_hub is null)
        {
            return;
        }

        _hub.PauseRequested -= OnHubPauseRequested;
        _hub.RanksRequested -= OnHubRanksRequested;
        // Пауза хаба держит ссылку на хост дневника: после Dispose контроллера она освобождена.
        _hubPauseMenu.Diary = null;
        _hubController?.Dispose();
        _hubController = null;
        _hub.QueueFree();
        _hub = null;
    }

    private void SetMenuVisualsVisible(bool visible)
    {
        _background.Visible = visible && !_cosmosActive;
        _cosmos.Visible = visible && _cosmosActive;
        _cosmos.SetPaused(!visible);
        SetMenuChromeVisible(visible);
    }

    /// <summary>Скрывает логотип, кнопки и статус-строку, не трогая фон (космос).</summary>
    private void SetMenuChromeVisible(bool visible)
    {
        GetNode<CanvasItem>("Layout").Visible = visible;
        GetNode<CanvasItem>("StatusBar").Visible = visible;
    }

    private void ChangeSceneWithWarp(string scenePath)
    {
        if (_warp.IsTransitioning && !_warp.IsUiTransitioning)
        {
            return;
        }

        // Кадр меню втягивается в портал, под непрозрачным порталом меняется сцена,
        // затем портал раскрывает уже игровой экран. Активный лёгкий UI-переход
        // поглощается сценным: его пик выполняется на пике смены сцены.
        _warp.ChangeSceneAbsorb(scenePath, WarpOverlay.DefaultAbsorb, WarpOverlay.DefaultHold, WarpOverlay.DefaultRelease);
    }

    private void OnContinue()
    {
        if (_warp.IsTransitioning || _guidePanel.IsOpen || _settingsPanel.IsOpen || _hub != null
            || _multiplayerPanel.IsOpen || _lobbyPanel.Visible || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen
            || _playerEditorPanel.IsOpen || _newGamePanel.IsOpen || _achievementsPanel.IsOpen
            || _slotsPanel.IsOpen)
        {
            return;
        }

        _ = ContinueAsync();
    }

    private async Task ContinueAsync(SaveSlotId? slot = null)
    {
        // Сразу втягиваем меню в портал: загрузка идёт, пока портал держится непрозрачным.
        bool networkSession = _netSession is { IsActive: true };
        _warp.BeginAbsorb(WarpOverlay.DefaultAbsorb);

        var session = GameContext.GetOrCreate();
        SaveLoadResult result;
        if (slot is { } chosen)
        {
            result = await session.LoadSlotAsync(chosen);
        }
        else
        {
            SaveSlotMetadata? newest = await session.Slots.FindNewestAsync();
            result = newest is null
                ? new SaveLoadResult(SaveLoadStatus.NotFound, null, null, null)
                : await session.LoadSlotAsync(newest.Slot);
        }

        if (result.Status is SaveLoadStatus.Loaded or SaveLoadStatus.Recovered && result.Save is { } save)
        {
            while (_warp.IsPlaying && !_warp.IsOpaque)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            Log.Info("MainMenu", $"Продолжение игры. Игрок «{save.Metadata.PlayerName}».");
            if (networkSession)
            {
                GameContext.StartNew(save.World.WorldSeed);
                // Сетевая сессия продолжает стартовать сразу в полёт (лобби/комната не меняются).
                if (!_warp.SwapSceneAndRelease(GameScene, WarpOverlay.DefaultRelease))
                {
                    _warp.Release(WarpOverlay.DefaultRelease);
                }
            }
            else
            {
                // Одиночное «Продолжить» идёт тем же путём, что «Новая игра»: сначала 3D-хаб станции.
                GameContext.ContinueOffline(save);
                ulong seed = save.World.WorldSeed;
                (string stationName, PlanetType planetType, int systemIndex) = ResolveHubPlace(seed);
                StartHub(seed, stationName, planetType, systemIndex, fromContinue: true);
                _warp.Release(WarpOverlay.DefaultRelease);
            }
        }
        else
        {
            Log.Warning("MainMenu", $"Не удалось продолжить игру: {result.Status} / {result.Error}");
            // Абортивный release: без бум-стема портала, меню остаётся на месте.
            _warp.Release(0.2f, aborted: true);
            AudioDirector.PlayUi(UiCue.Denied, AbortDeniedVolumeOffsetDb);
        }
    }

    private void UpdateContinueAvailability()
    {
        bool hasSave = SaveSlotCatalog.HasAnySave(GameContext.SaveDirectory);
        _continueButton.Disabled = !MenuContinueLabel.IsEnabled(hasSave);
        _continueButton.Text = MenuContinueLabel.ButtonText(hasSave);
        _continueButton.TooltipText = MenuContinueLabel.Tooltip(hasSave);
        _loadButton.Disabled = !hasSave;
        RefreshMenuFocusModes();
        RefreshFocusNeighbors();
    }

    /// <summary>Открывает список слотов для загрузки (кнопка «Загрузить»).</summary>
    private void OnLoadSlots()
    {
        if (_warp.IsTransitioning || _hub != null || _multiplayerPanel.IsOpen || _lobbyPanel.Visible
            || _weeklyPanel.IsOpen || _whatsNewPanel.IsOpen || _playerEditorPanel.IsOpen
            || _newGamePanel.IsOpen || _achievementsPanel.IsOpen || _slotsPanel.IsOpen)
        {
            return;
        }

        if (_netSession is { IsActive: true })
        {
            AudioDirector.PlayUi(UiCue.Denied, AbortDeniedVolumeOffsetDb);
            _statusBar.SetText("Загрузка локального мира недоступна в сетевой сессии.");
            return;
        }

        _ = OpenSlotsAsync();
    }

    private async Task OpenSlotsAsync()
    {
        GameSession session = GameContext.GetOrCreate();
        IReadOnlyList<SaveSlotMetadata> slots;
        try
        {
            slots = await session.Slots.ListAsync(includeLegacy: true);
        }
        catch (Exception ex)
        {
            Log.Warning("MainMenu", $"Не удалось перечислить слоты: {ex.Message}");
            AudioDirector.PlayUi(UiCue.Denied, AbortDeniedVolumeOffsetDb);
            _statusBar.SetText("Слоты недоступны: проверьте папку сохранений.");
            return;
        }

        SaveSlotMetadata? newest = null;
        foreach (SaveSlotMetadata meta in slots)
        {
            if (meta.CanLoad && (newest is null || meta.SavedAtUtc > newest.SavedAtUtc))
            {
                newest = meta;
            }
        }

        // Пока читали слоты, меню могло уйти в портал или в хаб — панель тогда не открываем.
        if (_warp.IsTransitioning || _hub != null || _slotsPanel.IsOpen)
        {
            return;
        }

        _slotsPanel.Open(SaveSlotsMode.Load, slots, SaveDecision.Allow, newest?.Slot);
        PopMenuModal();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnSlotsClosed()
    {
        if (!_slotsPanel.IsOpen)
        {
            return;
        }

        CloseMenuSlots();
    }

    private void CloseMenuSlots()
    {
        _slotsPanel.Close();
        PopMenuModal();
        AudioDirector.PlayUi(UiCue.PanelClose);
        _loadButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnSlotsSlotChosen(SaveSlotId slot)
    {
        if (!_slotsPanel.IsOpen || _warp.IsTransitioning)
        {
            return;
        }

        CloseMenuSlots();
        _ = ContinueAsync(slot);
    }

    /// <summary>
    /// Если игрок ушёл в меню с намерением загрузить слот (F9 или панель паузы), сразу
    /// продолжаем с него, не заставляя нажимать «Продолжить» ещё раз.
    /// </summary>
    private async void ResumePendingLoad()
    {
        GameSession session = GameContext.GetOrCreate();
        if (session.PendingLoadSlot is not { } slot)
        {
            return;
        }

        session.PendingLoadSlot = null;
        while (_warp.IsTransitioning)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Log.Info("MainMenu", $"Автозагрузка слота {slot} после выхода из полёта.");
        await ContinueAsync(slot);
    }

    /// <summary>
    /// Заново генерирует фон: выбирает случайную звёздную систему текущей вселенной,
    /// генерирует планету и обновляет живую 3D-сцену космоса (и запасной 2D-шейдер).
    /// </summary>
    public void RefreshBackground()
    {
        RefreshBackground(null, null, null, preferStationHost: false, animate: true);
    }

    /// <summary>
    /// Показывает космос сетевой сессии: та же система и планета у станции, что будут в общем
    /// полёте (мир хоста для клиента, мир комнаты для хоста).
    /// </summary>
    public void ShowNetworkSessionBackground()
    {
        if (_netSession is null || !_netSession.IsActive || _netSession.WorldSeed == 0UL)
        {
            return;
        }

        ulong worldSeed = _netSession.WorldSeed;
        int systemIndex = GameContext.FindFirstStationSystemIndex(worldSeed);
        RefreshBackground(worldSeed, systemIndex, null, preferStationHost: true, animate: true);
    }

    private void RefreshBackground(
        ulong? worldSeedOverride,
        int? systemIndexOverride,
        int? planetIndexOverride,
        bool preferStationHost,
        bool animate)
    {
        ulong backgroundSeed = ((ulong)GD.Randi() << 32) ^ GD.Randi();
        var rng = new DeterministicRandom(backgroundSeed);

        ulong worldSeed = worldSeedOverride ?? GameContext.GetOrCreate().WorldSeed;
        int galaxyIndex = worldSeedOverride.HasValue ? 0 : rng.NextInt(0, GalaxyGenerator.MaxGalaxyCount);
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
        int systemIndex = systemIndexOverride ?? rng.NextInt(0, galaxy.StarCount);

        // Одна генерация модели на фон: из неё берём и планету-героя, и 3D-сцену.
        // Свободный ролл меню обходит системы с чёрной дырой (иначе кадр почти чёрный);
        // мир сетевой сессии показываем как есть — это реальный мир будущего полёта.
        StarSystemModel? model = null;
        for (int attempt = 0; attempt < MaxBackgroundSystems; attempt++)
        {
            try
            {
                model = StarSystemModel.Create(galaxy, systemIndex);
            }
            catch (Exception ex)
            {
                Log.Warning("MainMenu", $"3D-космос меню недоступен (система {systemIndex}): {ex.Message}");
                model = null;
                break;
            }

            bool lastAttempt = attempt == MaxBackgroundSystems - 1;
            if (systemIndexOverride.HasValue || model.System.Star != SpectralClass.BlackHole || lastAttempt)
            {
                break;
            }

            systemIndex = rng.NextInt(0, galaxy.StarCount);
        }

        StarSystemData system = model?.System ?? StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
        int planetCount = model is { BodyCount: > 0 } ? model.BodyCount : Math.Max(1, system.PlanetCount);
        int defaultIndex = preferStationHost && model?.Station is { } station
            ? station.HostBodyIndex
            : rng.NextInt(0, planetCount);
        int planetIndex = Math.Clamp(planetIndexOverride ?? defaultIndex, 0, planetCount - 1);
        PlanetData planet = model is not null
            ? model.Body(planetIndex).Planet
            : PlanetGenerator.GeneratePlanet(system, planetIndex);

        ApplyPlanet(planet);
        ApplyCosmos(model, planetIndex, animate);
        AudioDirector.SetMenuAmbience(true, planet.Seed, MenuAmbienceFadeInSeconds);
        _statusBar.SetText(
            $"Система «{system.Name}» · {planet.Name} · {planet.Type} · сигнал 0x{planet.Seed & 0xFFFFFF:X6}");
        Log.Info("MainMenu", $"Фон меню: {system.Name} / {planet.Name} ({planet.Type}).");
    }

    /// <summary>
    /// Передаёт реальную модель системы в 3D-космос меню. При любой ошибке генерации
    /// остаётся прежний 2D-шейдер <c>planet_background.gdshader</c> — он не удалён.
    /// </summary>
    private void ApplyCosmos(StarSystemModel? model, int planetIndex, bool animate)
    {
        if (model is null || model.BodyCount <= 0)
        {
            _cosmosActive = false;
            _background.Visible = true;
            _cosmos.Visible = false;
            return;
        }

        _cosmos.SetSpinEnabled(_settingsPanel.SpinEnabled);
        _cosmos.SetStarsEnabled(_settingsPanel.StarsEnabled);
        _cosmos.ShowSystem(model, planetIndex, animate);
        _cosmosActive = _cosmos.HasContent;
        _background.Visible = !_cosmosActive;
        _cosmos.Visible = _cosmosActive;
        _cosmos.SetPaused(!_cosmosActive);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_hubPauseOpen && _hubPauseMenu != null)
        {
            _hubPauseOpen = false;
            _hubPauseMenu.Close(playSound: false, animate: false);
        }

        if (_netSession != null)
        {
            _netSession.GameStarted -= OnNetGameStarted;
        }

        // Плееры живут в autoload'е AudioDirector, поэтому эмбиент меню нужно явно погасить при уходе сцены.
        AudioDirector.SetMenuAmbience(false, 0UL, MenuAmbienceFadeOutSeconds);
        SettingsStore.SaveNowIfDirty();
        WeeklyGatheringStore.SaveNowIfDirty();
        PlayerProfileStore.SaveNowIfDirty();
        CharacterSetupStore.SaveNowIfDirty();
    }

    private void ApplyPlanet(PlanetData planet)
    {
        PlanetVisuals.Palette palette = PlanetVisuals.For(planet.Type);

        _material.SetShaderParameter("aspect", _aspect);
        _material.SetShaderParameter("planet_center", new Vector2(_aspect * 0.28f, 0.0f));
        _material.SetShaderParameter("planet_radius", 0.33f);
        _material.SetShaderParameter("color_deep", ToVec3(palette.Deep));
        _material.SetShaderParameter("color_land", ToVec3(palette.Land));
        _material.SetShaderParameter("color_high", ToVec3(palette.High));
        _material.SetShaderParameter("color_atmosphere", ToVec3(palette.Atmosphere));
        _material.SetShaderParameter("seed", (planet.Seed % 1000000) / 1000000.0f);
        _material.SetShaderParameter("has_water", palette.HasWater ? 1.0f : 0.0f);
        _material.SetShaderParameter("gas_bands", palette.GasBands ? 1.0f : 0.0f);
        _material.SetShaderParameter("sea_level", palette.SeaLevel);
        _material.SetShaderParameter("cloud_amount", palette.Clouds);
        _material.SetShaderParameter("emissive", palette.Emissive);
        _material.SetShaderParameter("emissive_color", ToVec3(palette.EmissiveColor));
        _material.SetShaderParameter("spin_speed", _settingsPanel.SpinEnabled ? SpinSpeed : 0.0f);
        _material.SetShaderParameter("star_amount", _settingsPanel.StarsEnabled ? 1.0f : 0.0f);
    }

    private static Vector3 ToVec3(Color c) => new(c.R, c.G, c.B);
}
