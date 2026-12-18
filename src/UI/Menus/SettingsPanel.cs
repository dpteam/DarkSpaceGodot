using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Audio;
using DarkSpace.UI.Display;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Video;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная панель настроек главного меню (616×444 при базовых 640×480) с вкладками
/// «ЗВУК», «ВИД», «МИР», «УПРАВЛЕНИЕ». Вкладки переключаются кликом, Tab/Shift+Tab или LB/RB;
/// изменения сохраняются в <c>user://settings.json</c>. Профиль полёта применяется при старте новой игры,
/// настройки качества мира применяются сразу и читаются рендером/симуляцией из <c>SettingsStore</c>.
/// На вкладке «ВИД» кнопка «ГРАФИКА И ЭФФЕКТЫ» открывает <see cref="VisualEffectsPanel"/> с
/// PS1-переключателями, пост-эффектами, камерой, экранными и интерфейсными ручками.
/// </summary>
public partial class SettingsPanel : PanelContainer
{
    private const string Ps1OverlayPath = "/root/Ps1Overlay";
    private const string HeadlessDisplayName = "headless";
    private const int PanelWidth = 616;
    private const int PanelHeight = 444;
    private const int BorderWidth = 1;
    private const int SideMargin = 14;
    private const int VerticalMargin = 10;
    private const float SliderTestVolumeOffsetDb = -6f;
    private const int TabCount = 5;
    private const float DiagnosticsStatusSeconds = 2.5f;
    private const int PresetCount = 4;

    private static readonly int WorldPresetIndexMax = WorldQualityPresets.MaxTier;

    private static readonly Color PanelBackground = new(0.03f, 0.05f, 0.08f, 0.94f);
    private static readonly Color PanelBorder = new(0.0f, 0.9f, 1.0f, 1.0f);
    private static readonly Color TabActiveColor = new(0.49f, 0.99f, 0f);
    private static readonly Color TabInactiveColor = new(0.55f, 0.66f, 0.78f);

    private static readonly string[] TabTitles = { "ЗВУК", "ВИД", "МИР", "УПРАВЛЕНИЕ", "ГОЛОС" };
    private static readonly string[] HintLayoutNames = { "Авто", "Клавиатура", "Xbox", "PlayStation" };

    /// <summary>Переключатель «Вращение планеты» изменён пользователем.</summary>
    [Signal]
    public delegate void SpinToggledEventHandler(bool enabled);

    /// <summary>Переключатель «Звёзды» изменён пользователем.</summary>
    [Signal]
    public delegate void StarsToggledEventHandler(bool enabled);

    /// <summary>Переключатель «PS1-эффект» изменён пользователем.</summary>
    [Signal]
    public delegate void Ps1ToggledEventHandler(bool enabled);

    /// <summary>Панель закрыта пользователем (кнопка «Закрыть» или Esc).</summary>
    [Signal]
    public delegate void ClosedEventHandler();

    private readonly record struct VolumeRow(AudioGroup Group, HSlider Slider, Label ValueLabel);

    private sealed record WorldSliderRow(
        HSlider Slider,
        Label ValueLabel,
        Func<WorldQualitySettings, int> Getter,
        Action<WorldQualitySettings, int> Setter,
        Func<int, string> Format);

    private readonly List<VolumeRow> _volumeRows = new();
    private readonly List<WorldSliderRow> _worldRows = new();
    private readonly List<HSlider> _allSliders = new();
    private readonly List<Control>[] _pageFocusables = { new(), new(), new(), new(), new() };
    private readonly Button[] _tabButtons = new Button[TabCount];
    private readonly Control[] _pages = new Control[TabCount];
    private readonly Button[] _presetButtons = new Button[PresetCount];

    private PanelContainer _frame = null!;
    private HSlider _masterSlider = null!;
    private CheckButton _muteToggle = null!;
    private CheckButton _spacePlasmaToggle = null!;
    private CheckButton _spinToggle = null!;
    private CheckButton _starsToggle = null!;
    private CheckButton _ps1Toggle = null!;
    private CheckButton _fullscreenToggle = null!;
    private CheckButton _adhdToggle = null!;
    private DisplaySettingsSection _displaySection = null!;
    private Button _closeButton = null!;
    private Label _footerHint = null!;
    private Label _soundHint = null!;
    private Label _videoHint = null!;
    private Label _presetCaption = null!;
    private Label _diagnosticsStatus = null!;
    private Button _copyDiagnosticsButton = null!;
    private Button _soundProfileButton = null!;
    private readonly SoundProfileSecretCode _soundProfileCode = new();
    private Button _effectsButton = null!;
    private VisualEffectsPanel _effectsPanel = null!;
    private Button _musicButton = null!;
    private MusicPlayerPanel _musicPanel = null!;
    private Ps1Overlay? _ps1Overlay;
    private bool _fullscreenAvailable;
    private bool _open;
    private bool _syncing;
    private bool _spinEnabled = true;
    private bool _starsEnabled = true;
    private int _activeTab;
    private float _diagnosticsStatusLeft;
    private string _lastFooterHint = string.Empty;
    private string _lastSoundHint = string.Empty;
    private string _lastVideoHint = string.Empty;
    private string _lastWorldHint = string.Empty;

    // Вкладка «Мир»
    private HSlider _worldPresetSlider = null!;
    private Label _worldPresetValue = null!;
    private Button _applyWorldPresetButton = null!;
    private Label _worldStatus = null!;
    private Label _worldHint = null!;
    private CheckButton _worldPowerSavingToggle = null!;

    // Вкладка «Управление»
    private Button _flightProfileButton = null!;
    private HSlider _hintLayoutSlider = null!;
    private Label _hintLayoutValue = null!;
    private HSlider _mouseSensSlider = null!;
    private Label _mouseSensValue = null!;
    private HSlider _stickSensSlider = null!;
    private Label _stickSensValue = null!;
    private HSlider _deadzoneSlider = null!;
    private Label _deadzoneValue = null!;
    private HSlider _stickExpSlider = null!;
    private Label _stickExpValue = null!;
    private HSlider _lookSensSlider = null!;
    private Label _lookSensValue = null!;
    private CheckButton _invertFlightToggle = null!;
    private CheckButton _invertLookToggle = null!;
    private CheckButton _vibrationToggle = null!;
    private CheckButton _holdConfirmToggle = null!;
    private CheckButton _holdExitToggle = null!;
    private CheckButton _showHintsToggle = null!;
    private CheckButton _touchControlsToggle = null!;
    private Button _resetControlsButton = null!;

    // Вкладка «Голос»
    private CheckButton _voiceEnabledToggle = null!;
    private CheckButton _importantOnlyToggle = null!;
    private Button _voiceModeButton = null!;
    private Button _voiceLangButton = null!;
    private HSlider _voiceSlider = null!;
    private Label _voiceValue = null!;
    private HSlider _voiceVolumeSlider = null!;
    private Label _voiceVolumeValue = null!;
    private HSlider _voiceRateSlider = null!;
    private Label _voiceRateValue = null!;
    private HSlider _voicePitchSlider = null!;
    private Label _voicePitchValue = null!;
    private CheckButton _subtitlesToggle = null!;
    private HSlider _subtitleSizeSlider = null!;
    private Label _subtitleSizeValue = null!;
    private Button _advancedTtsButton = null!;
    private Button _chatterButton = null!;
    private Label _voiceHint = null!;
    private TtsAdvancedPanel _ttsAdvanced = null!;
    private TtsChatterBox? _chatter;
    private string _lastVoiceHint = string.Empty;
    private readonly List<(string Id, string Label)> _voiceOptions = new();

    /// <summary>Состояние переключателя «Вращение планеты» (без эмиссии сигнала).</summary>
    public bool SpinEnabled
    {
        get => _spinEnabled;
        set
        {
            if (_spinEnabled == value)
            {
                return;
            }

            _spinEnabled = value;
            _spinToggle?.SetPressedNoSignal(value);
        }
    }

    /// <summary>Состояние переключателя «Звёзды» (без эмиссии сигнала).</summary>
    public bool StarsEnabled
    {
        get => _starsEnabled;
        set
        {
            if (_starsEnabled == value)
            {
                return;
            }

            _starsEnabled = value;
            _starsToggle?.SetPressedNoSignal(value);
        }
    }

    /// <summary>
    /// Открыта ли панель настроек логически (сразу после <c>Open</c>; во время
    /// портального закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Индекс активной вкладки (0 — звук, 1 — вид, 2 — мир, 3 — управление).</summary>
    public int ActiveTab => _activeTab;

    /// <inheritdoc />
    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        MouseFilter = MouseFilterEnum.Stop;

        const string content = "Center/Frame/Content";
        const string pages = content + "/Pages";
        _frame = GetNode<PanelContainer>("Center/Frame");
        _tabButtons[0] = GetNode<Button>($"{content}/Tabs/TabSound");
        _tabButtons[1] = GetNode<Button>($"{content}/Tabs/TabVideo");
        _tabButtons[2] = GetNode<Button>($"{content}/Tabs/TabWorld");
        _tabButtons[3] = GetNode<Button>($"{content}/Tabs/TabControls");
        _tabButtons[4] = GetNode<Button>($"{content}/Tabs/TabVoice");
        _pages[0] = GetNode<Control>($"{pages}/SoundPage");
        _pages[1] = GetNode<Control>($"{pages}/VideoPage");
        _pages[2] = GetNode<Control>($"{pages}/WorldPage");
        _pages[3] = GetNode<Control>($"{pages}/ControlsPage");
        _pages[4] = GetNode<Control>($"{pages}/VoicePage");

        const string sound = pages + "/SoundPage";
        _masterSlider = GetNode<HSlider>($"{sound}/MasterRow/MasterSlider");
        _muteToggle = GetNode<CheckButton>($"{sound}/MuteToggle");
        _spacePlasmaToggle = GetNode<CheckButton>($"{sound}/SpacePlasmaToggle");
        _presetCaption = GetNode<Label>($"{sound}/PresetRow/PresetCaption");
        _presetButtons[0] = GetNode<Button>($"{sound}/PresetRow/PresetStandard");
        _presetButtons[1] = GetNode<Button>($"{sound}/PresetRow/PresetQuiet");
        _presetButtons[2] = GetNode<Button>($"{sound}/PresetRow/PresetHeadphones");
        _presetButtons[3] = GetNode<Button>($"{sound}/PresetRow/PresetLoud");
        _copyDiagnosticsButton = GetNode<Button>($"{sound}/DiagnosticsRow/CopyDiagnosticsButton");
        _diagnosticsStatus = GetNode<Label>($"{sound}/DiagnosticsRow/DiagnosticsStatus");
        _soundHint = GetNode<Label>($"{sound}/SoundHint");
        const string video = pages + "/VideoPage";
        _spinToggle = GetNode<CheckButton>($"{video}/SpinToggle");
        _starsToggle = GetNode<CheckButton>($"{video}/StarsToggle");
        _ps1Toggle = GetNode<CheckButton>($"{video}/Ps1Toggle");
        _fullscreenToggle = GetNode<CheckButton>($"{video}/FullscreenToggle");
        _adhdToggle = GetNode<CheckButton>($"{video}/AdhdToggle");
        _adhdToggle.Text = GuidanceTexts.ToggleLabel;
        _adhdToggle.TooltipText = GuidanceTexts.ToggleTooltip;
        _videoHint = GetNode<Label>($"{video}/VideoHint");
        const string world = pages + "/WorldPage";
        _worldPresetSlider = GetNode<HSlider>($"{world}/PresetRow/PresetSlider");
        _worldPresetValue = GetNode<Label>($"{world}/PresetRow/PresetValue");
        _applyWorldPresetButton = GetNode<Button>($"{world}/WorldActionsRow/ApplyPresetButton");
        _worldStatus = GetNode<Label>($"{world}/WorldActionsRow/WorldStatus");
        _worldHint = GetNode<Label>($"{world}/WorldHint");

        _worldPowerSavingToggle = GetNode<CheckButton>($"{world}/WorldColumns/WorldRight/PowerSavingToggle");

        _worldRows.Clear();
        const string worldLeft = world + "/WorldColumns/WorldLeft";
        const string worldRight = world + "/WorldColumns/WorldRight";
        AddWorldSlider(worldLeft, "RenderScaleRow", s => s.RenderScale, (s, v) => s.RenderScale = v, PercentText);
        AddWorldSlider(worldLeft, "FpsLimitRow", s => s.FpsLimit, (s, v) => s.FpsLimit = v, FpsText);
        AddWorldSlider(worldLeft, "ShadowsRow", s => s.Shadows, (s, v) => s.Shadows = v, IntText);
        AddWorldSlider(worldLeft, "ParticlesRow", s => s.Particles, (s, v) => s.Particles = v, IntText);
        AddWorldSlider(worldLeft, "TextureDetailRow", s => s.TextureDetail, (s, v) => s.TextureDetail = v, IntText);
        AddWorldSlider(worldLeft, "GenerationSpeedRow", s => s.GenerationSpeed, (s, v) => s.GenerationSpeed = v, PercentText);
        AddWorldSlider(worldLeft, "GenerationRateRow", s => s.GenerationRate, (s, v) => s.GenerationRate = v, RateText);
        AddWorldSlider(worldLeft, "StreamingBudgetRow", s => s.StreamingBudget, (s, v) => s.StreamingBudget = v, IntText);
        AddWorldSlider(worldLeft, "LandLodRow", s => s.LandLod, (s, v) => s.LandLod = v, IntText);
        AddWorldSlider(worldRight, "ObjectDetailRow", s => s.ObjectDetail, (s, v) => s.ObjectDetail = v, IntText);
        AddWorldSlider(worldRight, "ObjectDistanceRow", s => s.ObjectDistance, (s, v) => s.ObjectDistance = v, PercentText);
        AddWorldSlider(worldRight, "AtmosphereQualityRow", s => s.AtmosphereQuality, (s, v) => s.AtmosphereQuality = v, IntText);
        AddWorldSlider(worldRight, "TerrainDetailRow", s => s.TerrainDetail, (s, v) => s.TerrainDetail = v, IntText);
        AddWorldSlider(worldRight, "MaxActiveObjectsRow", s => s.MaxActiveObjects, (s, v) => s.MaxActiveObjects = v, IntText);
        AddWorldSlider(worldRight, "ChunkBudgetRow", s => s.ChunkBudget, (s, v) => s.ChunkBudget = v, IntText);
        AddWorldSlider(worldRight, "RamBudgetMbRow", s => s.RamBudgetMb, (s, v) => s.RamBudgetMb = v, MbText);
        AddWorldSlider(worldRight, "StarCountRow", s => s.StarCount, (s, v) => s.StarCount = v, IntText);
        AddWorldSlider(worldRight, "DustDensityRow", s => s.DustDensity, (s, v) => s.DustDensity = v, IntText);

        _closeButton = GetNode<Button>($"{content}/Footer/CloseButton");
        _footerHint = GetNode<Label>($"{content}/Footer/FooterHint");

        const string controls = pages + "/ControlsPage/ControlsLeft";
        _flightProfileButton = GetNode<Button>($"{controls}/FlightProfileButton");
        _hintLayoutSlider = GetNode<HSlider>($"{controls}/HintLayoutRow/HintLayoutSlider");
        _hintLayoutValue = GetNode<Label>($"{controls}/HintLayoutRow/HintLayoutValue");
        _mouseSensSlider = GetNode<HSlider>($"{controls}/MouseSensRow/MouseSensSlider");
        _mouseSensValue = GetNode<Label>($"{controls}/MouseSensRow/MouseSensValue");
        _stickSensSlider = GetNode<HSlider>($"{controls}/StickSensRow/StickSensSlider");
        _stickSensValue = GetNode<Label>($"{controls}/StickSensRow/StickSensValue");
        _deadzoneSlider = GetNode<HSlider>($"{controls}/DeadzoneRow/DeadzoneSlider");
        _deadzoneValue = GetNode<Label>($"{controls}/DeadzoneRow/DeadzoneValue");
        _stickExpSlider = GetNode<HSlider>($"{controls}/StickExpRow/StickExpSlider");
        _stickExpValue = GetNode<Label>($"{controls}/StickExpRow/StickExpValue");
        _lookSensSlider = GetNode<HSlider>($"{controls}/LookSensRow/LookSensSlider");
        _lookSensValue = GetNode<Label>($"{controls}/LookSensRow/LookSensValue");
        _invertFlightToggle = GetNode<CheckButton>($"{controls}/InvertFlightToggle");
        _invertLookToggle = GetNode<CheckButton>($"{controls}/InvertLookToggle");
        _vibrationToggle = GetNode<CheckButton>($"{controls}/VibrationToggle");
        _holdConfirmToggle = GetNode<CheckButton>($"{controls}/HoldConfirmToggle");
        _holdExitToggle = GetNode<CheckButton>($"{controls}/HoldExitToggle");
        _showHintsToggle = GetNode<CheckButton>($"{controls}/ShowHintsToggle");
        _touchControlsToggle = GetNode<CheckButton>($"{controls}/TouchControlsToggle");
        _resetControlsButton = GetNode<Button>($"{controls}/ResetControlsButton");

        const string voice = pages + "/VoicePage";
        _voiceEnabledToggle = GetNode<CheckButton>($"{voice}/VoiceTogglesRow/VoiceEnabledToggle");
        _importantOnlyToggle = GetNode<CheckButton>($"{voice}/VoiceTogglesRow/ImportantOnlyToggle");
        _voiceModeButton = GetNode<Button>($"{voice}/ModeRow/ModeButton");
        _voiceLangButton = GetNode<Button>($"{voice}/LangRow/LangButton");
        _voiceSlider = GetNode<HSlider>($"{voice}/VoiceRow/VoiceSlider");
        _voiceValue = GetNode<Label>($"{voice}/VoiceRow/VoiceValue");
        _voiceVolumeSlider = GetNode<HSlider>($"{voice}/VoiceVolumeRow/VoiceVolumeSlider");
        _voiceVolumeValue = GetNode<Label>($"{voice}/VoiceVolumeRow/VoiceVolumeValue");
        _voiceRateSlider = GetNode<HSlider>($"{voice}/VoiceRateRow/VoiceRateSlider");
        _voiceRateValue = GetNode<Label>($"{voice}/VoiceRateRow/VoiceRateValue");
        _voicePitchSlider = GetNode<HSlider>($"{voice}/VoicePitchRow/VoicePitchSlider");
        _voicePitchValue = GetNode<Label>($"{voice}/VoicePitchRow/VoicePitchValue");
        _subtitlesToggle = GetNode<CheckButton>($"{voice}/SubtitleRow/SubtitlesToggle");
        _subtitleSizeSlider = GetNode<HSlider>($"{voice}/SubtitleRow/SubtitleSizeSlider");
        _subtitleSizeValue = GetNode<Label>($"{voice}/SubtitleRow/SubtitleSizeValue");
        _advancedTtsButton = GetNode<Button>($"{voice}/AdvancedTtsButton");
        _chatterButton = GetNode<Button>($"{voice}/ChatterButton");
        _voiceHint = GetNode<Label>($"{voice}/VoiceHint");

        _displaySection = new DisplaySettingsSection { Name = "DisplaySettingsSection" };
        GetNode<Control>(video).AddChild(_displaySection);
        GetNode<Control>(video).MoveChild(_displaySection, _videoHint.GetIndex());

        _volumeRows.Add(new VolumeRow(AudioGroup.Master, _masterSlider, GetNode<Label>($"{sound}/MasterRow/MasterValue")));
        _volumeRows.Add(new VolumeRow(AudioGroup.Music, GetNode<HSlider>($"{sound}/MusicRow/MusicSlider"), GetNode<Label>($"{sound}/MusicRow/MusicValue")));
        _volumeRows.Add(new VolumeRow(AudioGroup.Ambience, GetNode<HSlider>($"{sound}/AmbienceRow/AmbienceSlider"), GetNode<Label>($"{sound}/AmbienceRow/AmbienceValue")));
        _volumeRows.Add(new VolumeRow(AudioGroup.Effects, GetNode<HSlider>($"{sound}/EffectsRow/EffectsSlider"), GetNode<Label>($"{sound}/EffectsRow/EffectsValue")));
        _volumeRows.Add(new VolumeRow(AudioGroup.Ui, GetNode<HSlider>($"{sound}/UiRow/UiSlider"), GetNode<Label>($"{sound}/UiRow/UiValue")));

        _allSliders.Clear();
        foreach (VolumeRow row in _volumeRows)
        {
            _allSliders.Add(row.Slider);
        }

        _allSliders.Add(_hintLayoutSlider);
        _allSliders.Add(_mouseSensSlider);
        _allSliders.Add(_stickSensSlider);
        _allSliders.Add(_deadzoneSlider);
        _allSliders.Add(_stickExpSlider);
        _allSliders.Add(_lookSensSlider);
        _allSliders.Add(_worldPresetSlider);
        _allSliders.Add(_voiceSlider);
        _allSliders.Add(_voiceVolumeSlider);
        _allSliders.Add(_voiceRateSlider);
        _allSliders.Add(_voicePitchSlider);
        _allSliders.Add(_subtitleSizeSlider);
        _allSliders.Add(_displaySection.UiScaleSlider);
        foreach (WorldSliderRow row in _worldRows)
        {
            _allSliders.Add(row.Slider);
        }

        ApplyPanelStyle();
        WireButtons();
        SetupEffectsRow();
        SetupSoundProfileRow();
        SetupEffectsPanel();
        SetupMusicRow();
        SetupMusicPanel();
        SetupPs1Row();
        SetupFullscreenRow();
        SetupPageFocusables();
        SetupFocusNavigation();
        SetupAdvancedTtsPanel();
        SetupChatter();
        SettingsStore.EnsureLoaded();
        SyncFromSettings();
        SyncControlsFromSettings();
        SyncWorldFromSettings();
        SyncVoiceFromSettings();
        SwitchTab(0, focus: false);
    }

    private void AddWorldSlider(
        string columnPath,
        string rowName,
        Func<WorldQualitySettings, int> getter,
        Action<WorldQualitySettings, int> setter,
        Func<int, string> format)
    {
        string stem = rowName.EndsWith("Row", StringComparison.Ordinal) ? rowName[..^3] : rowName;
        _worldRows.Add(new WorldSliderRow(
            GetNode<HSlider>($"{columnPath}/{rowName}/{stem}Slider"),
            GetNode<Label>($"{columnPath}/{rowName}/{stem}Value"),
            getter,
            setter,
            format));
    }

    private void SetupPageFocusables()
    {
        foreach (Button presetButton in _presetButtons)
        {
            _pageFocusables[0].Add(presetButton);
        }

        foreach (VolumeRow row in _volumeRows)
        {
            _pageFocusables[0].Add(row.Slider);
        }

        _pageFocusables[0].Add(_muteToggle);
        _pageFocusables[0].Add(_spacePlasmaToggle);
_pageFocusables[0].Add(_musicButton);
        _pageFocusables[0].Add(_soundProfileButton);
        _pageFocusables[0].Add(_copyDiagnosticsButton);

        if (_spinToggle.Visible)
        {
            _pageFocusables[1].Add(_spinToggle);
        }

        if (_starsToggle.Visible)
        {
            _pageFocusables[1].Add(_starsToggle);
        }

        if (_ps1Toggle.Visible)
        {
            _pageFocusables[1].Add(_ps1Toggle);
        }

        if (_fullscreenToggle.Visible)
        {
            _pageFocusables[1].Add(_fullscreenToggle);
        }

        if (_displaySection.Visible)
        {
            foreach (Control control in _displaySection.Focusables)
            {
                _pageFocusables[1].Add(control);
            }
        }

        _pageFocusables[1].Add(_adhdToggle);
        _pageFocusables[1].Add(_effectsButton);
        _pageFocusables[2].Add(_worldPresetSlider);
        _pageFocusables[2].Add(_applyWorldPresetButton);
        foreach (WorldSliderRow row in _worldRows)
        {
            _pageFocusables[2].Add(row.Slider);
        }

        _pageFocusables[2].Add(_worldPowerSavingToggle);

        _pageFocusables[3].Add(_flightProfileButton);
        _pageFocusables[3].Add(_hintLayoutSlider);
        _pageFocusables[3].Add(_mouseSensSlider);
        _pageFocusables[3].Add(_stickSensSlider);
        _pageFocusables[3].Add(_deadzoneSlider);
        _pageFocusables[3].Add(_stickExpSlider);
        _pageFocusables[3].Add(_lookSensSlider);
        _pageFocusables[3].Add(_invertFlightToggle);
        _pageFocusables[3].Add(_invertLookToggle);
        _pageFocusables[3].Add(_vibrationToggle);
        _pageFocusables[3].Add(_holdConfirmToggle);
        _pageFocusables[3].Add(_holdExitToggle);
        _pageFocusables[3].Add(_showHintsToggle);
        _pageFocusables[3].Add(_touchControlsToggle);
        _pageFocusables[3].Add(_resetControlsButton);

        _pageFocusables[4].Add(_voiceEnabledToggle);
        _pageFocusables[4].Add(_importantOnlyToggle);
        _pageFocusables[4].Add(_voiceModeButton);
        _pageFocusables[4].Add(_voiceLangButton);
        _pageFocusables[4].Add(_voiceSlider);
        _pageFocusables[4].Add(_voiceVolumeSlider);
        _pageFocusables[4].Add(_voiceRateSlider);
        _pageFocusables[4].Add(_voicePitchSlider);
        _pageFocusables[4].Add(_subtitlesToggle);
        _pageFocusables[4].Add(_subtitleSizeSlider);
        _pageFocusables[4].Add(_advancedTtsButton);
        _pageFocusables[4].Add(_chatterButton);
    }

    private void SetupAdvancedTtsPanel()
    {
        _ttsAdvanced = new TtsAdvancedPanel { Name = "TtsAdvancedPanel", Visible = false };
        AddChild(_ttsAdvanced);
        _ttsAdvanced.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _ttsAdvanced.CloseRequested += OnAdvancedTtsCloseRequested;
        _ttsAdvanced.VisibilityChanged += () =>
        {
            if (_ttsAdvanced is { IsOpen: true })
            {
                StopChatter();
            }
        };
    }

    private void SetupChatter()
    {
        _chatter = new TtsChatterBox { Name = "TtsChatterBox" };
        AddChild(_chatter);
        UpdateChatterButton();
    }

    private void OnChatterPressed()
    {
        if (_chatter is null)
        {
            return;
        }

        if (_chatter.IsActive)
        {
            _chatter.Stop();
            AudioDirector.PlayUi(UiCue.ToggleOff);
        }
        else
        {
            _chatter.ApplySettings(SettingsStore.Current);
            _chatter.Start(SettingsStore.Current);
            AudioDirector.PlayUi(UiCue.ToggleOn);
        }

        _lastVoiceHint = string.Empty;
        UpdateChatterButton();
        QueueRedraw();
    }

    private void StopChatter()
    {
        if (_chatter is null || !_chatter.IsActive)
        {
            UpdateChatterButton();
            return;
        }

        _chatter.Stop();
        _lastVoiceHint = string.Empty;
        UpdateChatterButton();
    }

    private void UpdateChatterButton()
    {
        if (_chatterButton is null)
        {
            return;
        }

        _chatterButton.Text = _chatter is { IsActive: true } ? "ЗАТКНИСЬ" : "ЗАБОЛТАЙ";
    }

    /// <summary>
    /// Явная навигация внутри активной вкладки: вертикальная цепочка контролов, «Закрыть» на
    /// концах цепочки, стрелки влево/вправо не уводят фокус со слайдера/переключателя.
    /// </summary>
    private void SetupFocusNavigation()
    {
        foreach (List<Control> list in _pageFocusables)
        {
            if (list.Count == 0)
            {
                continue;
            }

            for (int i = 0; i < list.Count; i++)
            {
                Control control = list[i];
                Control up = i == 0 ? _closeButton : list[i - 1];
                Control down = i == list.Count - 1 ? _closeButton : list[i + 1];
                control.FocusNeighborTop = control.GetPathTo(up);
                control.FocusNeighborBottom = control.GetPathTo(down);
                control.FocusNeighborLeft = control.GetPathTo(control);
                control.FocusNeighborRight = control.GetPathTo(control);
                control.FocusNext = control.GetPathTo(down);
                control.FocusPrevious = control.GetPathTo(up);
            }
        }

        _closeButton.FocusNeighborLeft = _closeButton.GetPathTo(_closeButton);
        _closeButton.FocusNeighborRight = _closeButton.GetPathTo(_closeButton);
    }

    private void UpdateCloseNeighbors()
    {
        List<Control> list = _pageFocusables[_activeTab];
        if (list.Count == 0)
        {
            return;
        }

        _closeButton.FocusNeighborTop = _closeButton.GetPathTo(list[^1]);
        _closeButton.FocusNeighborBottom = _closeButton.GetPathTo(list[0]);
        _closeButton.FocusNext = _closeButton.GetPathTo(list[0]);
        _closeButton.FocusPrevious = _closeButton.GetPathTo(list[^1]);
    }

    private void SwitchTab(int index, bool focus)
    {
        _activeTab = ((index % TabCount) + TabCount) % TabCount;
        _soundProfileCode.Reset();
        for (int i = 0; i < TabCount; i++)
        {
            _pages[i].Visible = i == _activeTab;
            Button tab = _tabButtons[i];
            bool active = i == _activeTab;
            tab.Text = (active ? "▸ " : "  ") + TabTitles[i];
            tab.AddThemeColorOverride("font_color", active ? TabActiveColor : TabInactiveColor);
            tab.AddThemeColorOverride("font_hover_color", active ? TabActiveColor : Colors.White);
            tab.AddThemeColorOverride("font_pressed_color", active ? TabActiveColor : Colors.White);
        }

        UpdateCloseNeighbors();
        if (_activeTab != 4)
        {
            StopChatter();
        }

        if (focus)
        {
            FocusFirstOnActiveTab();
        }
    }

    private void FocusFirstOnActiveTab()
    {
        List<Control> list = _pageFocusables[_activeTab];
        if (list.Count > 0)
        {
            list[0].CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>Открывает указанную вкладку (0 — звук, 1 — вид, 2 — мир, 3 — управление).</summary>
    public void SelectTab(int index)
    {
        SwitchTab(index, focus: Visible);
    }

    /// <summary>Показывает панель, синхронизирует контролы с настройками и ставит фокус на первую вкладку.</summary>
    /// <remarks>Появление панели происходит на пике короткого портального перехода.</remarks>
    public void Open()
    {
        StopChatter();
        _ttsAdvanced?.CloseImmediate();
        _effectsPanel?.CloseImmediate();
        _musicPanel?.CloseImmediate();
        SyncFromSettings();
        SyncControlsFromSettings();
        SyncWorldFromSettings();
        SyncVoiceFromSettings();
        SwitchTab(0, focus: false);
        _open = true;
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
            _masterSlider.CallDeferred(Control.MethodName.GrabFocus);
        });
    }

    /// <summary>Скрывает панель без эмиссии <see cref="ClosedEventHandler"/> и сохраняет настройки.</summary>
    /// <remarks>Скрытие происходит на пике короткого портального перехода; фокус снимается тогда же.</remarks>
    public void Close()
    {
        StopChatter();
        _soundProfileCode.Reset();
        if (_ttsAdvanced is { IsOpen: true })
        {
            _ttsAdvanced.CloseImmediate();
        }

        _effectsPanel?.CloseImmediate();
        _musicPanel?.CloseImmediate();

        if (!_open)
        {
            if (Visible)
            {
                Visible = false;
                UiPortalTransition.ReleaseFocusInside(this);
            }

            return;
        }

        _open = false;
        SettingsStore.SaveNowIfDirty();
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            UiPortalTransition.ReleaseFocusInside(this);
        });
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open
            || !Visible
            || _syncing
            || _ttsAdvanced is { IsOpen: true }
            || _effectsPanel is { IsOpen: true }
            || _musicPanel is { IsOpen: true })
        {
            return;
        }

        // Вкладки: Tab / Shift+Tab (и LB/RB на геймпаде). Shift+Tab матчит оба действия — сначала prev.
        if (@event.IsActionPressed("ui_tab_prev"))
        {
            GetViewport().SetInputAsHandled();
            SwitchTab(_activeTab - 1, focus: true);
            AudioDirector.PlayUi(UiCue.Click, -4f);
            return;
        }

        if (@event.IsActionPressed("ui_tab_next"))
        {
            GetViewport().SetInputAsHandled();
            SwitchTab(_activeTab + 1, focus: true);
            AudioDirector.PlayUi(UiCue.Click, -4f);
            return;
        }

        // Вкладка «ЗВУК»: секретный код TTS-профиля. Остальные буквы не перехватываются.
        if (_activeTab == 0 && TryFeedSoundProfileCode(@event))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_open
            || !Visible
            || _ttsAdvanced is { IsOpen: true }
            || _effectsPanel is { IsOpen: true }
            || _musicPanel is { IsOpen: true }
            || !@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        Dismiss();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            StopChatter();
            return;
        }

        string voiceHint = _chatter is { IsActive: true }
            ? (_chatter.LastPhrase.Length > 0 ? "Болтаю: " + _chatter.LastPhrase : "Болтаю…")
            : Controls.Format("{up}/{down} — выбор · {left}/{right} — значение · {confirm} — переключить");
        if (!string.Equals(voiceHint, _lastVoiceHint, StringComparison.Ordinal))
        {
            _lastVoiceHint = voiceHint;
            _voiceHint.Text = voiceHint;
        }

        string hint = Controls.SettingsFooterHint();
        if (!string.Equals(hint, _lastFooterHint, StringComparison.Ordinal))
        {
            _lastFooterHint = hint;
            _footerHint.Text = hint;
        }

        string soundHint = Controls.Format("{left}/{right} — изменить значение · {confirm} — переключить");
        if (!string.Equals(soundHint, _lastSoundHint, StringComparison.Ordinal))
        {
            _lastSoundHint = soundHint;
            _soundHint.Text = soundHint;
        }

        string videoHint = Controls.Format("{up}/{down} — выбор · {confirm} — переключить");
        if (!string.Equals(videoHint, _lastVideoHint, StringComparison.Ordinal))
        {
            _lastVideoHint = videoHint;
            _videoHint.Text = videoHint;
        }

        string worldHint = Controls.Format("{up}/{down} — выбор · {left}/{right} — значение · {confirm} — применить");
        if (!string.Equals(worldHint, _lastWorldHint, StringComparison.Ordinal))
        {
            _lastWorldHint = worldHint;
            _worldHint.Text = worldHint;
        }

        if (_diagnosticsStatusLeft > 0f)
        {
            _diagnosticsStatusLeft -= (float)delta;
            if (_diagnosticsStatusLeft <= 0f)
            {
                _diagnosticsStatusLeft = 0f;
                _diagnosticsStatus.Text = string.Empty;
            }
        }
    }

    private void ApplyPanelStyle()
    {
        ApplySliderStyle();
        _frame.CustomMinimumSize = new Vector2(PanelWidth, PanelHeight);
        _frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PanelBackground,
            BorderColor = PanelBorder,
            BorderWidthLeft = BorderWidth,
            BorderWidthTop = BorderWidth,
            BorderWidthRight = BorderWidth,
            BorderWidthBottom = BorderWidth,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            ContentMarginLeft = SideMargin,
            ContentMarginRight = SideMargin,
            ContentMarginTop = VerticalMargin,
            ContentMarginBottom = VerticalMargin,
        });
    }

    private void ApplySliderStyle()
    {
        StyleBoxFlat track = CreateFlat(new Color(0.08f, 0.11f, 0.16f, 1f), new Color(0.0f, 0.9f, 1.0f, 0.45f), 3);
        StyleBoxFlat fill = CreateFlat(new Color(0.0f, 0.72f, 0.78f, 1f), new Color(0.0f, 0.9f, 1.0f, 0.9f), 3);
        StyleBoxFlat fillHover = CreateFlat(new Color(0.49f, 0.99f, 0.0f, 1f), PsxMenuTheme.Green, 3);
        StyleBoxFlat grabber = CreateFlat(new Color(0.85f, 0.95f, 1.0f, 1f), new Color(0.0f, 0.9f, 1.0f, 1f), 4);
        StyleBoxFlat grabberHover = CreateFlat(Colors.White, PsxMenuTheme.Green, 4);
        var empty = new StyleBoxEmpty();

        foreach (HSlider slider in _allSliders)
        {
            slider.AddThemeStyleboxOverride("slider", track);
            slider.AddThemeStyleboxOverride("grabber_area", fill);
            slider.AddThemeStyleboxOverride("grabber_area_highlight", fillHover);
            slider.AddThemeStyleboxOverride("grabber", grabber);
            slider.AddThemeStyleboxOverride("grabber_highlight", grabberHover);
            slider.AddThemeStyleboxOverride("grabber_disabled", grabber);
            slider.AddThemeStyleboxOverride("focus", empty);
            slider.AddThemeConstantOverride("center_grabber", 0);
        }
    }

    private static StyleBoxFlat CreateFlat(Color background, Color border, int verticalMargin)
    {
        return new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            ContentMarginLeft = 0,
            ContentMarginRight = 0,
            ContentMarginTop = verticalMargin,
            ContentMarginBottom = verticalMargin,
        };
    }

    private void WireButtons()
    {
        for (int i = 0; i < TabCount; i++)
        {
            int captured = i;
            _tabButtons[i].Pressed += () => OnTabPressed(captured);
        }

        foreach (VolumeRow row in _volumeRows)
        {
            VolumeRow captured = row;
            captured.Slider.ValueChanged += value => OnVolumeChanged(captured, (float)value);
            captured.Slider.DragEnded += changed =>
            {
                if (changed && !_syncing)
                {
                    AudioDirector.PlayUi(UiCue.Click, SliderTestVolumeOffsetDb);
                }
            };
        }

        for (int i = 0; i < _presetButtons.Length; i++)
        {
            int captured = i;
            _presetButtons[i].Pressed += () => OnPresetPressed((MenuAudioPresetId)captured);
        }

        _copyDiagnosticsButton.Pressed += OnCopyDiagnosticsPressed;

        _muteToggle.Toggled += OnMuteToggled;
        _spacePlasmaToggle.Toggled += OnSpacePlasmaToggled;
        _spinToggle.Toggled += OnSpinToggled;
        _starsToggle.Toggled += OnStarsToggled;
        _ps1Toggle.Toggled += OnPs1Toggled;
        _fullscreenToggle.Toggled += OnFullscreenToggled;
        _adhdToggle.Toggled += OnAdhdToggled;
        _closeButton.Pressed += OnClosePressed;

        _flightProfileButton.Pressed += OnFlightProfilePressed;
        _hintLayoutSlider.ValueChanged += OnHintLayoutChanged;
        _mouseSensSlider.ValueChanged += value => OnControlFloatChanged((s, v) => s.MouseSensitivity = v, (float)value / 100f, _mouseSensValue);
        _stickSensSlider.ValueChanged += value => OnControlFloatChanged((s, v) => s.StickSensitivity = v, (float)value / 100f, _stickSensValue);
        _deadzoneSlider.ValueChanged += value => OnControlFloatChanged((s, v) => s.StickDeadzone = v, (float)value / 100f, _deadzoneValue);
        _stickExpSlider.ValueChanged += value => OnControlFloatChanged((s, v) => s.StickExponent = v, (float)value / 100f, _stickExpValue);
        _lookSensSlider.ValueChanged += value => OnControlFloatChanged((s, v) => s.LookSensitivity = v, (float)value / 100f, _lookSensValue);

        _invertFlightToggle.Toggled += pressed => OnControlToggleChanged((s, v) => s.InvertFlightY = v, pressed);
        _invertLookToggle.Toggled += pressed => OnControlToggleChanged((s, v) => s.InvertLookY = v, pressed);
        _vibrationToggle.Toggled += pressed => OnControlToggleChanged((s, v) => s.VibrationEnabled = v, pressed);
        _holdConfirmToggle.Toggled += pressed => OnControlToggleChanged((s, v) => s.HoldToConfirm = v, pressed);
        _holdExitToggle.Toggled += pressed => OnControlToggleChanged((s, v) => s.HoldToExitKeyboard = v, pressed);
        _showHintsToggle.Toggled += pressed => OnControlToggleChanged((s, v) => s.ShowHints = v, pressed);
        _touchControlsToggle.Toggled += OnTouchControlsToggled;
        _resetControlsButton.Pressed += OnResetControlsPressed;

        _worldPresetSlider.ValueChanged += OnWorldPresetChanged;
        _applyWorldPresetButton.Pressed += OnApplyWorldPresetPressed;
        _worldPowerSavingToggle.Toggled += OnWorldPowerSavingToggled;
        foreach (WorldSliderRow row in _worldRows)
        {
            WorldSliderRow captured = row;
            captured.Slider.ValueChanged += value => OnWorldSliderChanged(captured, value);
        }

        _voiceEnabledToggle.Toggled += OnVoiceEnabledToggled;
        _importantOnlyToggle.Toggled += OnImportantOnlyToggled;
        _voiceModeButton.Pressed += OnVoiceModePressed;
        _voiceLangButton.Pressed += OnVoiceLangPressed;
        _voiceSlider.ValueChanged += OnVoiceSliderChanged;
        _voiceVolumeSlider.ValueChanged += OnVoiceVolumeChanged;
        _voiceRateSlider.ValueChanged += OnVoiceRateChanged;
        _voicePitchSlider.ValueChanged += OnVoicePitchChanged;
        _subtitlesToggle.Toggled += OnSubtitlesToggled;
        _subtitleSizeSlider.ValueChanged += OnSubtitleSizeChanged;
        _advancedTtsButton.Pressed += OnAdvancedTtsPressed;
        _chatterButton.Pressed += OnChatterPressed;
    }

    private void OnAdvancedTtsPressed()
    {
        if (_ttsAdvanced is null || _ttsAdvanced.IsOpen)
        {
            return;
        }

        StopChatter();
        UiPortalTransition.ReleaseFocusInside(this);
        _ttsAdvanced.Open();
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnAdvancedTtsCloseRequested()
    {
        _ttsAdvanced.Close();
        SettingsStore.SaveNowIfDirty();
        SyncVoiceFromSettings();
        _advancedTtsButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnTabPressed(int index)
    {
        if (_activeTab == index)
        {
            return;
        }

        SwitchTab(index, focus: true);
        AudioDirector.PlayUi(UiCue.Click, -4f);
    }

    private void SetupPs1Row()
    {
        _ps1Overlay = GetNodeOrNull<Ps1Overlay>(Ps1OverlayPath);
        bool available = _ps1Overlay != null;
        _ps1Toggle.Visible = available;
        _ps1Toggle.Disabled = !available;
    }

    /// <summary>
    /// Добавляет на вкладку «ВИД» кнопку «ГРАФИКА И ЭФФЕКТЫ» (открывает <see cref="VisualEffectsPanel"/>).
    /// Кнопка создаётся кодом, чтобы не менять разметку сцены из-за одной строки.
    /// </summary>
    private void SetupEffectsRow()
    {
        _effectsButton = new Button
        {
            Name = "EffectsButton",
            Text = "ГРАФИКА И ЭФФЕКТЫ ▸",
            TooltipText = "PS1-стиль, пост-эффекты, камера, экран, HUD и интерфейс (FOV, прозрачность/масштаб HUD, субтитры).",
            CustomMinimumSize = new Vector2(0, 24),
        };
        _effectsButton.AddThemeFontSizeOverride("font_size", 12);
        _effectsButton.Pressed += OnEffectsPressed;
        _pages[1].AddChild(_effectsButton);
        _pages[1].MoveChild(_effectsButton, _videoHint.GetIndex());
    }

    private void SetupEffectsPanel()
    {
        _effectsPanel = new VisualEffectsPanel { Name = "VisualEffectsPanel", Visible = false };
        AddChild(_effectsPanel);
        _effectsPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _effectsPanel.CloseRequested += OnEffectsCloseRequested;
    }

    private void SetupSoundProfileRow()
    {
        // Кнопка создаётся кодом (как «ГРАФИКА И ЭФФЕКТЫ»): разметку PS1-панели не трогаем.
        _soundProfileButton = new Button
        {
            Name = "SoundProfileButton",
            CustomMinimumSize = new Vector2(0, 24),
        };
        _soundProfileButton.AddThemeFontSizeOverride("font_size", 11);
        _soundProfileButton.Pressed += OnSoundProfilePressed;
        _pages[0].AddChild(_soundProfileButton);
        _pages[0].MoveChild(_soundProfileButton, _soundHint.GetIndex());
        UpdateSoundProfileButton();
    }

    /// <summary>
    /// Кнопка профиля: перебирает несекретные профили по кругу. Секретный профиль в перебор не
    /// попадает, а активный секретный переключается сразу на «Классику».
    /// </summary>
    private void OnSoundProfilePressed()
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.CycleSoundProfile();
        UpdateSoundProfileButton();
        AudioDirector.PlayUi(UiCue.Click);
    }

    private void UpdateSoundProfileButton()
    {
        if (_soundProfileButton is null)
        {
            return;
        }

        SoundProfile profile = SoundProfileCatalog.FromKey(SettingsStore.Current.SoundProfile);
        _soundProfileButton.Text = $"Профиль звука: {profile.Title}";
        _soundProfileButton.TooltipText = profile.Hint;
    }

    /// <summary>
    /// Секретный код на вкладке «ЗВУК»: набранные буквы «азбука» (латиницей — «azbuka»)
    /// включают TTS-профиль. Код нигде не подписан, а выход — обычная кнопка профиля.
    /// </summary>
    private bool TryFeedSoundProfileCode(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return false;
        }

        long code = key.Unicode;
        if (code is <= 0 or > 0x10FFFF)
        {
            return false;
        }

        string text;
        try
        {
            text = char.ConvertFromUtf32((int)code);
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }

        if (text.Length != 1 || !char.IsLetter(text[0]))
        {
            return false;
        }

        if (!_soundProfileCode.Feed(text[0]))
        {
            return false;
        }

        AudioDirector.SetSoundProfile(SoundProfileId.SecretTts);
        SettingsStore.SaveNowIfDirty();
        UpdateSoundProfileButton();
        AudioDirector.PlayUi(UiCue.Confirm);
        return true;
    }

    private void OnEffectsPressed()
    {
        if (_effectsPanel is null || _effectsPanel.IsOpen)
        {
            return;
        }

        StopChatter();
        UiPortalTransition.ReleaseFocusInside(this);
        _effectsPanel.Open();
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnEffectsCloseRequested()
    {
        _effectsPanel.CloseImmediate();
        SettingsStore.SaveNowIfDirty();
        SyncFromSettings();
        SyncControlsFromSettings();
        SyncVoiceFromSettings();
        VisualEffectsApplier.ApplyAll(SettingsStore.Current);
        _effectsButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>
    /// Добавляет на вкладку «ЗВУК» кнопку «МУЗЫКА · ПРОИГРЫВАТЕЛЬ» (открывает <see cref="MusicPlayerPanel"/>).
    /// Кнопка создаётся кодом, чтобы не менять разметку сцены из-за одной строки.
    /// </summary>
    private void SetupMusicRow()
    {
        _musicButton = new Button
        {
            Name = "MusicPlayerButton",
            Text = "МУЗЫКА · ПРОИГРЫВАТЕЛЬ ▸",
            TooltipText = "Выбор процедурного трека, play/pause, next/prev, громкость и кроссфейд.",
            CustomMinimumSize = new Vector2(0, 24),
        };
        _musicButton.AddThemeFontSizeOverride("font_size", 12);
        _musicButton.Pressed += OnMusicPressed;
        _pages[0].AddChild(_musicButton);
        _pages[0].MoveChild(_musicButton, _soundHint.GetIndex());
    }

    private void SetupMusicPanel()
    {
        _musicPanel = new MusicPlayerPanel { Name = "MusicPlayerPanel", Visible = false };
        AddChild(_musicPanel);
        _musicPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _musicPanel.CloseRequested += OnMusicCloseRequested;
    }

    private void OnMusicPressed()
    {
        if (_musicPanel is null || _musicPanel.IsOpen)
        {
            return;
        }

        StopChatter();
        UiPortalTransition.ReleaseFocusInside(this);
        _musicPanel.Open();
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnMusicCloseRequested()
    {
        _musicPanel?.CloseImmediate();
        SettingsStore.SaveNowIfDirty();
        SyncFromSettings();
        AudioDirector.RefreshMusic();
        AudioDirector.PlayUi(UiCue.PanelClose);
        _musicButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void SetupFullscreenRow()
    {
        _fullscreenAvailable = !string.Equals(
            DisplayServer.GetName(),
            HeadlessDisplayName,
            StringComparison.OrdinalIgnoreCase);
        _fullscreenToggle.Visible = _fullscreenAvailable;
        _fullscreenToggle.Disabled = !_fullscreenAvailable;
    }

    private void SyncFromSettings()
    {
        SettingsStore.EnsureLoaded();
        GameSettings settings = SettingsStore.Current;
        _syncing = true;
        try
        {
            foreach (VolumeRow row in _volumeRows)
            {
                double percent = Math.Round(Math.Clamp(settings.GetVolume(row.Group), 0f, 1f) * 100f);
                row.Slider.SetValueNoSignal(percent);
                row.ValueLabel.Text = $"{Mathf.RoundToInt((float)percent)}%";
            }

            UpdatePresetHighlight();
            _muteToggle.SetPressedNoSignal(settings.Muted);
            _spacePlasmaToggle.SetPressedNoSignal(settings.SpacePlasma);

            _spinEnabled = settings.SpinEnabled;
            _starsEnabled = settings.StarsEnabled;
            _spinToggle.SetPressedNoSignal(_spinEnabled);
            _starsToggle.SetPressedNoSignal(_starsEnabled);

            if (_ps1Overlay != null)
            {
                _ps1Overlay.EffectEnabled = settings.Ps1Enabled;
                _ps1Toggle.SetPressedNoSignal(settings.Ps1Enabled);
            }

            if (_fullscreenAvailable)
            {
                _fullscreenToggle.SetPressedNoSignal(settings.Display.WindowMode != DisplayWindowMode.Windowed);
            }

            _displaySection.SyncFromSettings();
            _adhdToggle.SetPressedNoSignal(settings.AdhdMode);
            UpdateSoundProfileButton();
        }
        finally
        {
            _syncing = false;
        }
    }

    private void SyncControlsFromSettings()
    {
        SettingsStore.EnsureLoaded();
        ControlsSettings controls = SettingsStore.Current.Controls;
        _syncing = true;
        try
        {
            UpdateFlightProfileButton(controls.FlightProfile);
            _hintLayoutSlider.SetValueNoSignal(Math.Clamp((int)controls.HintLayout, 0, 3));
            _hintLayoutValue.Text = HintLayoutNames[Math.Clamp((int)controls.HintLayout, 0, HintLayoutNames.Length - 1)];

            _mouseSensSlider.SetValueNoSignal(Math.Round(Math.Clamp(controls.MouseSensitivity, ControlsSettings.MinSensitivity, ControlsSettings.MaxSensitivity) * 100f));
            _mouseSensValue.Text = FormatFloat(controls.MouseSensitivity);

            _stickSensSlider.SetValueNoSignal(Math.Round(Math.Clamp(controls.StickSensitivity, ControlsSettings.MinSensitivity, ControlsSettings.MaxSensitivity) * 100f));
            _stickSensValue.Text = FormatFloat(controls.StickSensitivity);

            _deadzoneSlider.SetValueNoSignal(Math.Round(Math.Clamp(controls.StickDeadzone, ControlsSettings.MinDeadzone, ControlsSettings.MaxDeadzone) * 100f));
            _deadzoneValue.Text = FormatFloat(controls.StickDeadzone);

            _stickExpSlider.SetValueNoSignal(Math.Round(Math.Clamp(controls.StickExponent, ControlsSettings.MinExponent, ControlsSettings.MaxExponent) * 100f));
            _stickExpValue.Text = FormatFloat(controls.StickExponent);

            _lookSensSlider.SetValueNoSignal(Math.Round(Math.Clamp(controls.LookSensitivity, ControlsSettings.MinSensitivity, ControlsSettings.MaxSensitivity) * 100f));
            _lookSensValue.Text = FormatFloat(controls.LookSensitivity);

            _invertFlightToggle.SetPressedNoSignal(controls.InvertFlightY);
            _invertLookToggle.SetPressedNoSignal(controls.InvertLookY);
            _vibrationToggle.SetPressedNoSignal(controls.VibrationEnabled);
            _holdConfirmToggle.SetPressedNoSignal(controls.HoldToConfirm);
            _holdExitToggle.SetPressedNoSignal(controls.HoldToExitKeyboard);
            _showHintsToggle.SetPressedNoSignal(controls.ShowHints);
            _touchControlsToggle.SetPressedNoSignal(TouchControlsHost.ForUi().Enabled);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void SyncWorldFromSettings()
    {
        SettingsStore.EnsureLoaded();
        WorldQualitySettings world = SettingsStore.Current.WorldQuality;
        _syncing = true;
        try
        {
            int presetIndex = Math.Clamp((int)world.Preset, 0, WorldPresetIndexMax);
            _worldPresetSlider.SetValueNoSignal(presetIndex);
            _worldPresetValue.Text = WorldQualityPresets.DisplayTitle(world.Preset, PlatformProfile.LowSpec);
            foreach (WorldSliderRow row in _worldRows)
            {
                int value = row.Getter(world);
                row.Slider.SetValueNoSignal(value);
                row.ValueLabel.Text = row.Format(value);
            }

            _worldPowerSavingToggle.SetPressedNoSignal(world.PowerSaving);
            UpdateWorldStatus();
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Синхронизирует вкладку «Голос» с секцией TTS настроек.</summary>
    private void SyncVoiceFromSettings()
    {
        SettingsStore.EnsureLoaded();
        TtsSettings tts = SettingsStore.Current.Tts;
        _syncing = true;
        try
        {
            RefreshVoiceOptions(tts);
            int index = FindVoiceIndex(tts.VoiceId);
            if (index < 0 && _voiceOptions.Count > 0)
            {
                index = 0;
                tts.VoiceId = _voiceOptions[0].Id;
                SettingsStore.MarkDirty();
            }

            _voiceEnabledToggle.SetPressedNoSignal(tts.Enabled);
            _importantOnlyToggle.SetPressedNoSignal(tts.ImportantOnly);
            _voiceModeButton.Text = VoiceModeName(tts.Mode);
            _voiceLangButton.Text = VoiceLanguageName(tts.Language);
            _voiceSlider.MaxValue = Math.Max(0, _voiceOptions.Count - 1);
            _voiceSlider.SetValueNoSignal(Math.Max(0, index));
            _voiceValue.Text = index >= 0 ? _voiceOptions[index].Label : "—";
            _voiceVolumeSlider.SetValueNoSignal(Math.Round(tts.Volume * 100f));
            _voiceVolumeValue.Text = $"{Mathf.RoundToInt(tts.Volume * 100f)}%";
            _voiceRateSlider.SetValueNoSignal(Math.Round(tts.Rate * 100f));
            _voiceRateValue.Text = FormatMultiplier(tts.Rate);
            _voicePitchSlider.SetValueNoSignal(Math.Round(tts.Pitch * 100f));
            _voicePitchValue.Text = FormatMultiplier(tts.Pitch);
            _subtitlesToggle.SetPressedNoSignal(tts.SubtitlesEnabled);
            _subtitleSizeSlider.SetValueNoSignal((int)tts.SubtitleSize);
            _subtitleSizeValue.Text = tts.SubtitleSize == TtsSubtitleSize.Large ? "Крупный" : "Обычный";
            UpdateChatterButton();
        }
        finally
        {
            _syncing = false;
        }
    }

    private void RefreshVoiceOptions(TtsSettings tts)
    {
        _voiceOptions.Clear();
        if (tts.Mode == TtsMode.System)
        {
            try
            {
                foreach (Godot.Collections.Dictionary voice in DisplayServer.TtsGetVoices())
                {
                    string id = voice.TryGetValue("id", out Variant idValue) ? idValue.AsString() : string.Empty;
                    string language = voice.TryGetValue("language", out Variant languageValue)
                            ? languageValue.AsString()
                            : string.Empty;
                    string name = voice.TryGetValue("name", out Variant nameValue) ? nameValue.AsString() : string.Empty;
                    if (id.Length > 0)
                    {
                        string label = name.Length > 0 ? name : id;
                        _voiceOptions.Add((id, $"{label} · {language}"));
                    }
                }
            }
            catch (Exception)
            {
                // В headless и на части Linux системный TTS недоступен — остаются процедурные голоса.
            }
        }

        if (_voiceOptions.Count > 0)
        {
            return;
        }

        foreach (VoiceProfile profile in VoicePresetCatalog.All)
        {
            _voiceOptions.Add((profile.Id, profile.Name));
        }
    }

    private int FindVoiceIndex(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return -1;
        }

        for (int i = 0; i < _voiceOptions.Count; i++)
        {
            if (string.Equals(_voiceOptions[i].Id, id.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string VoiceModeName(TtsMode mode) => mode switch
    {
        TtsMode.System => "Режим · Системный",
        TtsMode.Alien => "Режим · Инопланетный",
        _ => "Режим · Процедурный",
    };

    private static string VoiceLanguageName(TtsLanguage language) => language switch
    {
        TtsLanguage.English => "Язык · English",
        TtsLanguage.Lithuanian => "Язык · Lietuvių",
        TtsLanguage.Polish => "Язык · Polski",
        TtsLanguage.Alien => "Язык · Инопланетный",
        _ => "Язык · Русский",
    };

    private static string FormatMultiplier(float value)
        => value.ToString("0.00", CultureInfo.InvariantCulture) + "×";

    private void OnVoiceEnabledToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Tts.Enabled = pressed;
        ApplyTtsChange();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnImportantOnlyToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Tts.ImportantOnly = pressed;
        ApplyTtsChange();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnVoiceModePressed()
    {
        TtsSettings tts = SettingsStore.Current.Tts;
        tts.Mode = (TtsMode)(((int)tts.Mode + 1) % 3);
        ApplyTtsChange();
        SyncVoiceFromSettings();
        AudioDirector.PlayUi(UiCue.Click);
    }

    private void OnVoiceLangPressed()
    {
        TtsSettings tts = SettingsStore.Current.Tts;
        int count = 5;
        tts.Language = (TtsLanguage)(((int)tts.Language + 1) % count);
        ApplyTtsChange();
        SyncVoiceFromSettings();
        AudioDirector.PlayUi(UiCue.Click);
    }

    private void OnVoiceSliderChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        int index = Math.Clamp((int)Math.Round(value), 0, Math.Max(0, _voiceOptions.Count - 1));
        if (index < _voiceOptions.Count)
        {
            SettingsStore.Current.Tts.VoiceId = _voiceOptions[index].Id;
            _voiceValue.Text = _voiceOptions[index].Label;
            ApplyTtsChange();
        }

        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnVoiceVolumeChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        float percent = Math.Clamp((float)value, 0f, 100f);
        SettingsStore.Current.Tts.Volume = percent / 100f;
        _voiceVolumeValue.Text = $"{Mathf.RoundToInt(percent)}%";
        ApplyTtsChange();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnVoiceRateChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Tts.Rate = Math.Clamp((float)value, 50f, 200f) / 100f;
        _voiceRateValue.Text = FormatMultiplier(SettingsStore.Current.Tts.Rate);
        ApplyTtsChange();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnVoicePitchChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Tts.Pitch = Math.Clamp((float)value, 50f, 200f) / 100f;
        _voicePitchValue.Text = FormatMultiplier(SettingsStore.Current.Tts.Pitch);
        ApplyTtsChange();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnSubtitlesToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Tts.SubtitlesEnabled = pressed;
        ApplyTtsChange();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnSubtitleSizeChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        var size = (TtsSubtitleSize)Math.Clamp((int)Math.Round(value), 0, 1);
        SettingsStore.Current.Tts.SubtitleSize = size;
        _subtitleSizeValue.Text = size == TtsSubtitleSize.Large ? "Крупный" : "Обычный";
        ApplyTtsChange();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    internal static void ApplyTtsChange()
    {
        SettingsStore.Current.Tts.Normalize();
        SettingsStore.MarkDirty();
        Controls.NotifySettingsChanged();
    }

    /// <summary>
    /// Обновляет подпись состояния пресета качества мира: «Авто → …», имя активного пресета
    /// либо «вручную», если ползунки изменены относительно эталона.
    /// </summary>
    private void UpdateWorldStatus()
    {
        WorldQualitySettings world = SettingsStore.Current.WorldQuality;
        WorldQualityPreset? detected = world.DetectPreset();
        if (world.Preset == WorldQualityPreset.Auto)
        {
            bool lowSpec = PlatformProfile.LowSpec;
            WorldQualityPreset concrete = WorldQualityPresets.ResolvePreset(WorldQualityPreset.Auto, lowSpec);
            _worldStatus.Text = detected is null
                ? "Авто: ручные значения"
                : $"Активно: Авто → {WorldQualityPresets.Get(concrete).Title}";
            return;
        }

        _worldStatus.Text = detected == world.Preset
            ? $"Пресет: {WorldQualityPresets.Get(world.Preset).Title}"
            : "Пресет: вручную";
    }

    private void OnWorldPresetChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        WorldQualityPreset preset = (WorldQualityPreset)Math.Clamp(
            (int)Math.Round(value),
            0,
            WorldPresetIndexMax);
        WorldQualitySettings world = SettingsStore.Current.WorldQuality;
        world.ApplyPreset(preset, PlatformProfile.LowSpec);
        SaveWorldQualityChange();
        SyncWorldFromSettings();
        AudioDirector.PlayUi(UiCue.Click, -4f);
    }

    private void OnApplyWorldPresetPressed()
    {
        if (_syncing)
        {
            return;
        }

        WorldQualitySettings world = SettingsStore.Current.WorldQuality;
        world.ApplyPreset(world.Preset, PlatformProfile.LowSpec);
        SaveWorldQualityChange();
        SyncWorldFromSettings();
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void OnWorldSliderChanged(WorldSliderRow row, double value)
    {
        if (_syncing)
        {
            return;
        }

        WorldQualitySettings world = SettingsStore.Current.WorldQuality;
        if (world.Preset == WorldQualityPreset.Auto)
        {
            // Материализуем авто-выбор в конкретные значения, иначе ручная правка
            // была бы перетёрта при следующем Resolve(Auto).
            WorldQualitySettings effective = world.Resolve(PlatformProfile.LowSpec);
            world.CopyFrom(effective);
            world.Preset = WorldQualityPresets.ResolvePreset(WorldQualityPreset.Auto, PlatformProfile.LowSpec);
        }

        row.Setter(world, (int)Math.Round(value));
        world.Normalize();
        SaveWorldQualityChange();
        SyncWorldFromSettings();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnWorldPowerSavingToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        WorldQualitySettings world = SettingsStore.Current.WorldQuality;
        if (world.Preset == WorldQualityPreset.Auto)
        {
            WorldQualitySettings effective = world.Resolve(PlatformProfile.LowSpec);
            world.CopyFrom(effective);
            world.Preset = WorldQualityPresets.ResolvePreset(WorldQualityPreset.Auto, PlatformProfile.LowSpec);
        }

        world.PowerSaving = pressed;
        world.Normalize();
        SaveWorldQualityChange();
        SyncWorldFromSettings();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private static void SaveWorldQualityChange()
    {
        SettingsStore.MarkDirty();
        Controls.NotifySettingsChanged();
    }

    private static string FormatFloat(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string PercentText(int value) => value.ToString(CultureInfo.InvariantCulture) + "%";

    private static string RateText(int value) => value.ToString(CultureInfo.InvariantCulture) + "/с";

    private static string IntText(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string FpsText(int value) => value <= 0
        ? "Без лимита"
        : value.ToString(CultureInfo.InvariantCulture) + " FPS";

    private static string MbText(int value) => value.ToString(CultureInfo.InvariantCulture) + " МБ";

    private void UpdateFlightProfileButton(FlightProfile profile)
    {
        string model = profile == FlightProfile.Frontier6DOF ? "инерция" : "по курсу";
        _flightProfileButton.Text = $"Профиль · {profile} · {model}";
    }

    private void OnFlightProfilePressed()
    {
        ControlsSettings controls = SettingsStore.Current.Controls;
        controls.FlightProfile = controls.FlightProfile == FlightProfile.ClassicElite
            ? FlightProfile.Frontier6DOF
            : FlightProfile.ClassicElite;
        UpdateFlightProfileButton(controls.FlightProfile);
        Controls.NotifySettingsChanged();
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(UiCue.Click);
    }

    private void OnHintLayoutChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        int index = Math.Clamp((int)Math.Round(value), 0, HintLayoutNames.Length - 1);
        _hintLayoutValue.Text = HintLayoutNames[index];
        SettingsStore.Current.Controls.HintLayout = (HintLayout)index;
        Controls.NotifySettingsChanged();
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnControlFloatChanged(Action<ControlsSettings, float> setter, float value, Label valueLabel)
    {
        if (_syncing)
        {
            return;
        }

        setter(SettingsStore.Current.Controls, value);
        SettingsStore.Current.Controls.Normalize();
        valueLabel.Text = FormatFloat(value);
        Controls.NotifySettingsChanged();
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnControlToggleChanged(Action<ControlsSettings, bool> setter, bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        setter(SettingsStore.Current.Controls, pressed);
        Controls.NotifySettingsChanged();
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    /// <summary>
    /// Переключатель экранного тач-оверлея: на тач-устройстве он включён по умолчанию, на ПК его
    /// можно включить вручную. Значение живёт в секции <c>touchControls</c> настроек.
    /// </summary>
    private void OnTouchControlsToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        TouchControlsSettings touch = SettingsStore.Current.TouchControls ??= TouchControlsHost.ForUi();
        touch.Enabled = pressed;
        touch.Normalize();
        TouchControlsHost.NotifySettingsChanged();
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnResetControlsPressed()
    {
        AudioDirector.PlayUi(UiCue.Click);
        SettingsStore.Current.Controls.ResetToDefaults();

        // Сброс возвращает тач-оверлей к авто-значению платформы (на тач-устройстве — включён).
        SettingsStore.Current.TouchControls = null;
        TouchControlsHost.NotifySettingsChanged();
        SyncControlsFromSettings();
        Controls.ReloadBindings();
        SettingsStore.MarkDirty();
        SettingsStore.SaveNowIfDirty();
    }

    private void Dismiss()
    {
        if (!_open)
        {
            return;
        }

        Close();
        EmitSignal(SignalName.Closed);
    }

    private void OnVolumeChanged(VolumeRow row, float value)
    {
        if (_syncing)
        {
            return;
        }

        float percent = Math.Clamp(value, 0f, 100f);
        row.ValueLabel.Text = $"{Mathf.RoundToInt(percent)}%";
        AudioDirector.SetBusGroupVolume(row.Group, percent / 100f, save: true);
        UpdatePresetHighlight();
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnPresetPressed(MenuAudioPresetId id)
    {
        if (_syncing)
        {
            return;
        }

        MenuAudioPresets.Apply(SettingsStore.Current, id);
        AudioDirector.RefreshFromSettings();
        SettingsStore.MarkDirty();
        SyncFromSettings();
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    /// <summary>
    /// Обновляет подпись активного пресета и подсветку его кнопки по текущим значениям
    /// слайдеров; ручное изменение громкости показывает «вручную» и снимает подсветку.
    /// </summary>
    private void UpdatePresetHighlight()
    {
        MenuAudioPreset? active = MenuAudioPresets.Detect(SettingsStore.Current);
        _presetCaption.Text = active is null ? "Пресет: вручную" : $"Пресет: {active.Title}";
        for (int i = 0; i < _presetButtons.Length; i++)
        {
            var id = (MenuAudioPresetId)i;
            Button button = _presetButtons[i];
            bool selected = active is not null && active.Id == id;
            button.Text = (selected ? "▸ " : "  ") + MenuAudioPresets.Get(id).Title;
            button.AddThemeColorOverride("font_color", selected ? TabActiveColor : TabInactiveColor);
            button.AddThemeColorOverride("font_hover_color", selected ? TabActiveColor : Colors.White);
            button.AddThemeColorOverride("font_pressed_color", selected ? TabActiveColor : Colors.White);
            button.TooltipText = MenuAudioPresets.Get(id).Hint;
        }
    }

    private void OnCopyDiagnosticsPressed()
    {
        string text = BuildDiagnosticsText();
        bool headless = string.Equals(DisplayServer.GetName(), HeadlessDisplayName, StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");
        string status;
        bool copied = false;
        if (headless)
        {
            status = "Диагностика собрана (headless: буфер недоступен)";
        }
        else
        {
            try
            {
                DisplayServer.ClipboardSet(text);
                status = "Диагностика скопирована";
                copied = true;
            }
            catch (Exception)
            {
                status = "Не удалось скопировать диагностику";
            }
        }

        _diagnosticsStatus.Text = status;
        _diagnosticsStatusLeft = DiagnosticsStatusSeconds;
        AudioDirector.PlayUi(copied || headless ? UiCue.Confirm : UiCue.Denied);
    }

    private string BuildDiagnosticsText()
    {
        GameSettings settings = SettingsStore.Current;
        MenuAudioPreset? preset = MenuAudioPresets.Detect(settings);
        Vector2 logicalSize = GetViewport().GetVisibleRect().Size;
        int logicalWidth = logicalSize.X > 0f ? Mathf.RoundToInt(logicalSize.X) : 640;
        int logicalHeight = logicalSize.Y > 0f ? Mathf.RoundToInt(logicalSize.Y) : 480;
        int windowWidth = 0;
        int windowHeight = 0;
        if (!string.Equals(DisplayServer.GetName(), HeadlessDisplayName, StringComparison.OrdinalIgnoreCase))
        {
            Vector2I window = DisplayServer.WindowGetSize();
            windowWidth = window.X;
            windowHeight = window.Y;
        }

        string gpu = string.Empty;
        try
        {
            string vendor = RenderingServer.GetVideoAdapterVendor();
            string adapter = RenderingServer.GetVideoAdapterName();
            gpu = string.IsNullOrWhiteSpace(vendor) ? adapter : $"{vendor} · {adapter}";
        }
        catch (Exception)
        {
            gpu = "неизвестно";
        }

        string godotVersion = string.Empty;
        try
        {
            godotVersion = Engine.GetVersionInfo()["string"].AsString();
        }
        catch (Exception)
        {
            godotVersion = "неизвестно";
        }

        string osVersion = string.Empty;
        try
        {
            osVersion = OS.GetVersion();
        }
        catch (Exception)
        {
            osVersion = string.Empty;
        }

        string renderer = string.Empty;
        try
        {
            renderer = RenderingServer.GetCurrentRenderingMethod();
        }
        catch (Exception)
        {
            renderer = string.Empty;
        }

        var input = new DiagnosticsInput
        {
            GameVersion = ReadConfiguredVersion(),
            OsName = OS.GetName(),
            OsVersion = osVersion,
            GodotVersion = godotVersion,
            DisplayDriver = DisplayServer.GetName(),
            Renderer = renderer,
            Gpu = gpu,
            LogicalWidth = logicalWidth,
            LogicalHeight = logicalHeight,
            WindowWidth = windowWidth,
            WindowHeight = windowHeight,
            LowSpec = PlatformProfile.LowSpec,
            NetworkActive = NetSession.Instance is { IsActive: true },
            Settings = settings,
            ActivePresetTitle = preset?.Title,
        };

        return DiagnosticsReport.Build(input);
    }

    private static string ReadConfiguredVersion()
    {
        try
        {
            return WhatsNewCatalog.NormalizeVersion(
                ProjectSettings.GetSetting("application/config/version", WhatsNewCatalog.DefaultVersion).AsString());
        }
        catch (Exception)
        {
            return WhatsNewCatalog.DefaultVersion;
        }
    }

    private void OnMuteToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        if (pressed)
        {
            AudioDirector.PlayUi(UiCue.ToggleOff);
            AudioDirector.SetMuted(true, save: true);
        }
        else
        {
            AudioDirector.SetMuted(false, save: true);
            AudioDirector.PlayUi(UiCue.ToggleOn);
        }
    }

    private void OnSpacePlasmaToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.SetSpacePlasma(pressed, save: true);
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnSpinToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        _spinEnabled = pressed;
        SettingsStore.Current.SpinEnabled = pressed;
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
        EmitSignal(SignalName.SpinToggled, pressed);
    }

    private void OnStarsToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        _starsEnabled = pressed;
        SettingsStore.Current.StarsEnabled = pressed;
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
        EmitSignal(SignalName.StarsToggled, pressed);
    }

    private void OnPs1Toggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Ps1Enabled = pressed;
        SettingsStore.MarkDirty();
        if (_ps1Overlay != null)
        {
            _ps1Overlay.EffectEnabled = pressed;
        }

        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
        EmitSignal(SignalName.Ps1Toggled, pressed);
    }

    private void OnFullscreenToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.Fullscreen = pressed;
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
        if (!_fullscreenAvailable)
        {
            SettingsStore.MarkDirty();
            return;
        }

        DisplayManager.Apply(SettingsStore.Current.Display);

        // Экран сохраняем сразу: закрытие игры/выход в меню не должны вернуть прежний режим.
        SettingsStore.SaveNow();
    }

    private void OnAdhdToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        SettingsStore.Current.AdhdMode = pressed;
        SettingsStore.MarkDirty();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnClosePressed()
    {
        Dismiss();
    }
}
