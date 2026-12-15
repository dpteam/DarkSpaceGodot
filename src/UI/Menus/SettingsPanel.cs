using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная панель настроек главного меню в две колонки (600×346 при базовых 640×480):
/// слева «ЗВУК» (общая громкость, музыка/меню, эмбиент, эффекты, интерфейс, Mute,
/// космические плазменные волны), справа «ИНТЕРФЕЙС И ВИД» (вращение планеты, звёзды,
/// PS1-эффект, полноэкранный режим, «Другая планета»), снизу — подсказка и «Закрыть».
/// </summary>
/// <remarks>
/// <para>
/// Все изменения применяются сразу (громкости — вживую через <see cref="AudioDirector"/>
/// с тестовым блипом; переключатели — мгновенно) и сохраняются в <c>user://settings.json</c>
/// через <see cref="SettingsStore"/> (дебаунс 0.35 с, при закрытии — немедленно).
/// </para>
/// <para>
/// Навигация: мышь + клавиатура (↑/↓/Tab — фокус, ←/→ — значение ползунка, Enter/Space —
/// переключатель, Esc — закрыть). При открытии фокус уходит на первый ползунок; при закрытии
/// хост (<see cref="MainMenu"/>) возвращает фокус на кнопку «Настройки».
/// </para>
/// </remarks>
public partial class SettingsPanel : PanelContainer
{
    private const string Ps1OverlayPath = "/root/Ps1Overlay";
    private const string HeadlessDisplayName = "headless";
    private const int PanelWidth = 600;
    private const int PanelHeight = 330;
    private const int BorderWidth = 1;
    private const int SideMargin = 14;
    private const int VerticalMargin = 10;
    private const float SliderTestVolumeOffsetDb = -6f;

    private static readonly Color PanelBackground = new(0.03f, 0.05f, 0.08f, 0.94f);
    private static readonly Color PanelBorder = new(0.0f, 0.9f, 1.0f, 1.0f);

    /// <summary>Переключатель «Вращение планеты» изменён пользователем.</summary>
    /// <param name="enabled">Новое состояние: true — планета вращается.</param>
    [Signal]
    public delegate void SpinToggledEventHandler(bool enabled);

    /// <summary>Переключатель «Звёзды» изменён пользователем.</summary>
    /// <param name="enabled">Новое состояние: true — звёзды видны.</param>
    [Signal]
    public delegate void StarsToggledEventHandler(bool enabled);

    /// <summary>Переключатель «PS1-эффект» изменён пользователем.</summary>
    /// <param name="enabled">Новое состояние PS1-постобработки.</param>
    [Signal]
    public delegate void Ps1ToggledEventHandler(bool enabled);

    /// <summary>Пользователь запросил другую планету для фона меню.</summary>
    [Signal]
    public delegate void RerollRequestedEventHandler();

    /// <summary>Панель закрыта пользователем (кнопка «Закрыть» или Esc).</summary>
    [Signal]
    public delegate void ClosedEventHandler();

    private readonly List<VolumeRow> _volumeRows = new();
    private PanelContainer _frame = null!;
    private HSlider _masterSlider = null!;
    private CheckButton _muteToggle = null!;
    private CheckButton _spacePlasmaToggle = null!;
    private CheckButton _spinToggle = null!;
    private CheckButton _starsToggle = null!;
    private CheckButton _ps1Toggle = null!;
    private CheckButton _fullscreenToggle = null!;
    private Button _rerollButton = null!;
    private Button _closeButton = null!;
    private Ps1Overlay? _ps1Overlay;
    private bool _fullscreenAvailable;
    private bool _syncing;

    private bool _spinEnabled = true;
    private bool _starsEnabled = true;

    private readonly record struct VolumeRow(AudioGroup Group, HSlider Slider, Label ValueLabel);

    /// <summary>
    /// Состояние переключателя «Вращение планеты». Установка значения не эмитит
    /// <see cref="SpinToggledEventHandler"/>.
    /// </summary>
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

    /// <summary>
    /// Состояние переключателя «Звёзды». Установка значения не эмитит
    /// <see cref="StarsToggledEventHandler"/>.
    /// </summary>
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

    /// <summary>Открыта ли панель настроек в данный момент.</summary>
    public bool IsOpen => Visible;

    /// <inheritdoc />
    public override void _Ready()
    {
        // Корень — прозрачный модальный слой на весь экран; видимую рамку рисует Frame.
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        MouseFilter = MouseFilterEnum.Stop;

        const string root = "Center/Frame/Content";
        _frame = GetNode<PanelContainer>("Center/Frame");
        _masterSlider = GetNode<HSlider>($"{root}/Columns/LeftColumn/MasterRow/MasterSlider");
        _muteToggle = GetNode<CheckButton>($"{root}/Columns/LeftColumn/MuteToggle");
        _spacePlasmaToggle = GetNode<CheckButton>($"{root}/Columns/LeftColumn/SpacePlasmaToggle");
        _spinToggle = GetNode<CheckButton>($"{root}/Columns/RightColumn/SpinToggle");
        _starsToggle = GetNode<CheckButton>($"{root}/Columns/RightColumn/StarsToggle");
        _ps1Toggle = GetNode<CheckButton>($"{root}/Columns/RightColumn/Ps1Toggle");
        _fullscreenToggle = GetNode<CheckButton>($"{root}/Columns/RightColumn/FullscreenToggle");
        _rerollButton = GetNode<Button>($"{root}/Columns/RightColumn/RerollButton");
        _closeButton = GetNode<Button>($"{root}/Footer/CloseButton");

        _volumeRows.Add(new VolumeRow(
            AudioGroup.Master,
            _masterSlider,
            GetNode<Label>($"{root}/Columns/LeftColumn/MasterRow/MasterValue")));
        _volumeRows.Add(new VolumeRow(
            AudioGroup.Music,
            GetNode<HSlider>($"{root}/Columns/LeftColumn/MusicRow/MusicSlider"),
            GetNode<Label>($"{root}/Columns/LeftColumn/MusicRow/MusicValue")));
        _volumeRows.Add(new VolumeRow(
            AudioGroup.Ambience,
            GetNode<HSlider>($"{root}/Columns/LeftColumn/AmbienceRow/AmbienceSlider"),
            GetNode<Label>($"{root}/Columns/LeftColumn/AmbienceRow/AmbienceValue")));
        _volumeRows.Add(new VolumeRow(
            AudioGroup.Effects,
            GetNode<HSlider>($"{root}/Columns/LeftColumn/EffectsRow/EffectsSlider"),
            GetNode<Label>($"{root}/Columns/LeftColumn/EffectsRow/EffectsValue")));
        _volumeRows.Add(new VolumeRow(
            AudioGroup.Ui,
            GetNode<HSlider>($"{root}/Columns/LeftColumn/UiRow/UiSlider"),
            GetNode<Label>($"{root}/Columns/LeftColumn/UiRow/UiValue")));

        ApplyPanelStyle();
        WireButtons();
        SetupPs1Row();
        SetupFullscreenRow();
        SetupFocusNavigation();
        SettingsStore.EnsureLoaded();
        SyncFromSettings();
    }

    /// <summary>
    /// Явная клавиатурная навигация внутри панели: вертикальные цепочки в колонках,
    /// горизонтальные переходы между колонками, Tab/Shift+Tab по всем контролам и
    /// блокировка «проваливания» фокуса на кнопки главного меню под панелью.
    /// </summary>
    private void SetupFocusNavigation()
    {
        var left = new List<Control>();
        foreach (VolumeRow row in _volumeRows)
        {
            left.Add(row.Slider);
        }

        left.Add(_muteToggle);
        left.Add(_spacePlasmaToggle);

        var right = new List<Control>();
        if (_spinToggle.Visible)
        {
            right.Add(_spinToggle);
        }

        if (_starsToggle.Visible)
        {
            right.Add(_starsToggle);
        }

        if (_ps1Toggle.Visible)
        {
            right.Add(_ps1Toggle);
        }

        if (_fullscreenToggle.Visible)
        {
            right.Add(_fullscreenToggle);
        }

        right.Add(_rerollButton);

        var tabOrder = new List<Control>();
        tabOrder.AddRange(left);
        tabOrder.AddRange(right);
        tabOrder.Add(_closeButton);

        for (int i = 0; i < tabOrder.Count; i++)
        {
            Control control = tabOrder[i];
            control.FocusNext = control.GetPathTo(tabOrder[(i + 1) % tabOrder.Count]);
            control.FocusPrevious = control.GetPathTo(tabOrder[(i - 1 + tabOrder.Count) % tabOrder.Count]);
        }

        for (int i = 0; i < left.Count; i++)
        {
            Control control = left[i];
            control.FocusNeighborTop = control.GetPathTo(left[(i - 1 + left.Count) % left.Count]);
            control.FocusNeighborBottom = control.GetPathTo(left[(i + 1) % left.Count]);
            Control target = right[Math.Min(i, right.Count - 1)];
            control.FocusNeighborLeft = control.GetPathTo(target);
            control.FocusNeighborRight = control.GetPathTo(target);
        }

        for (int i = 0; i < right.Count; i++)
        {
            Control control = right[i];
            Control verticalTop = i == 0 ? _closeButton : right[i - 1];
            Control verticalBottom = i == right.Count - 1 ? _closeButton : right[i + 1];
            control.FocusNeighborTop = control.GetPathTo(verticalTop);
            control.FocusNeighborBottom = control.GetPathTo(verticalBottom);
            Control target = left[Math.Min(i, left.Count - 1)];
            control.FocusNeighborLeft = control.GetPathTo(target);
            control.FocusNeighborRight = control.GetPathTo(left[Math.Min(i + 1, left.Count - 1)]);
        }

        _closeButton.FocusNeighborTop = _closeButton.GetPathTo(right[right.Count - 1]);
        _closeButton.FocusNeighborBottom = _closeButton.GetPathTo(left[0]);
        _closeButton.FocusNeighborLeft = _closeButton.GetPathTo(left[left.Count - 1]);
        _closeButton.FocusNeighborRight = _closeButton.GetPathTo(left[0]);
    }

    /// <summary>
    /// Показывает панель, синхронизирует контролы с текущими настройками/источниками
    /// (без эмиссии сигналов и без применения) и ставит фокус на первый ползунок.
    /// Родитель должен добавить панель в дерево до вызова.
    /// </summary>
    public void Open()
    {
        SyncFromSettings();
        Visible = true;
        _masterSlider.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>
    /// Скрывает панель без эмиссии <see cref="ClosedEventHandler"/> и немедленно сохраняет
    /// несохранённые настройки.
    /// </summary>
    public void Close()
    {
        bool wasOpen = Visible;
        Visible = false;
        if (wasOpen && GetViewport().GuiGetFocusOwner() is Control focused && IsAncestorOf(focused))
        {
            focused.ReleaseFocus();
        }

        SettingsStore.SaveNowIfDirty();
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || !@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        Dismiss();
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
            // Прямые углы и без скруглений — под пиксельную эстетику PS1.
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

    /// <summary>
    /// PS1-стиль для ползунков: узкая прямоугольная дорожка с рамкой и прямоугольный бегунок,
    /// чтобы панель не зависела от стандартной скруглённой темы Godot.
    /// </summary>
    private void ApplySliderStyle()
    {
        StyleBoxFlat track = CreateFlat(new Color(0.08f, 0.11f, 0.16f, 1f), new Color(0.0f, 0.9f, 1.0f, 0.45f), 3);
        StyleBoxFlat fill = CreateFlat(new Color(0.0f, 0.72f, 0.78f, 1f), new Color(0.0f, 0.9f, 1.0f, 0.9f), 3);
        StyleBoxFlat fillHover = CreateFlat(new Color(0.49f, 0.99f, 0.0f, 1f), PsxMenuTheme.Green, 3);
        StyleBoxFlat grabber = CreateFlat(new Color(0.85f, 0.95f, 1.0f, 1f), new Color(0.0f, 0.9f, 1.0f, 1f), 4);
        StyleBoxFlat grabberHover = CreateFlat(Colors.White, PsxMenuTheme.Green, 4);
        var empty = new StyleBoxEmpty();

        foreach (VolumeRow row in _volumeRows)
        {
            HSlider slider = row.Slider;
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
        foreach (VolumeRow row in _volumeRows)
        {
            VolumeRow captured = row;
            captured.Slider.CustomMinimumSize = new Vector2(110, 14);
            captured.Slider.ValueChanged += value => OnVolumeChanged(captured, (float)value);
            captured.Slider.DragEnded += changed =>
            {
                if (changed && !_syncing)
                {
                    AudioDirector.PlayUi(UiCue.Click, SliderTestVolumeOffsetDb);
                }
            };
        }

        _muteToggle.Toggled += OnMuteToggled;
        _spacePlasmaToggle.Toggled += OnSpacePlasmaToggled;
        _spinToggle.Toggled += OnSpinToggled;
        _starsToggle.Toggled += OnStarsToggled;
        _ps1Toggle.Toggled += OnPs1Toggled;
        _fullscreenToggle.Toggled += OnFullscreenToggled;
        _rerollButton.Pressed += OnRerollPressed;
        _closeButton.Pressed += OnClosePressed;
    }

    private void SetupPs1Row()
    {
        _ps1Overlay = GetNodeOrNull<Ps1Overlay>(Ps1OverlayPath);
        bool available = _ps1Overlay != null;
        _ps1Toggle.Visible = available;
        _ps1Toggle.Disabled = !available;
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
                _fullscreenToggle.SetPressedNoSignal(IsFullscreenActive());
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private void Dismiss()
    {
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
        // Живой блип при перетаскивании/стрелках: AudioDirector сам троттлит Slider (30 мс).
        AudioDirector.PlayUi(UiCue.Slider, SliderTestVolumeOffsetDb);
    }

    private void OnMuteToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        if (pressed)
        {
            // Сначала звук выключения, потом Mute — иначе клик уже не будет слышен.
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
        SettingsStore.MarkDirty();
        // Звук переключения играем до смены режима окна (она может перезапустить аудиоустройство).
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
        if (!_fullscreenAvailable)
        {
            return;
        }

        DisplayServer.WindowSetMode(pressed
            ? DisplayServer.WindowMode.Fullscreen
            : DisplayServer.WindowMode.Windowed);
    }

    private void OnRerollPressed()
    {
        AudioDirector.PlayUi(UiCue.Click);
        EmitSignal(SignalName.RerollRequested);
    }

    private void OnClosePressed()
    {
        Dismiss();
    }

    private static bool IsFullscreenActive()
    {
        DisplayServer.WindowMode mode = DisplayServer.WindowGetMode();
        return mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
    }
}
