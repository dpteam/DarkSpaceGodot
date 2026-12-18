using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Встроенный проигрыватель процедурной музыки (616×444 при базовых 640×480): список треков
/// каталога, play/pause, next/prev, громкость группы «Музыка», кроссфейд и авто-выбор по контексту.
/// </summary>
/// <remarks>
/// <para>
/// Панель строится кодом (без отдельной сцены) и открывается из вкладки «ЗВУК» настроек, как
/// <see cref="VisualEffectsPanel"/>. Она не меняет разметку <c>SettingsPanel.tscn</c>, поэтому
/// не конфликтует с stretch-UI и HUD-оверлеями.
/// </para>
/// <para>
/// Все значения сразу пишутся в <c>SettingsStore.Current.Music</c> и применяются
/// <see cref="AudioDirector"/>; сохранение файла выполняет панель настроек при закрытии.
/// </para>
/// </remarks>
public partial class MusicPlayerPanel : Control
{
    /// <summary>Панель закрывается кнопкой «НАЗАД» или Esc/B.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const int PanelWidth = 616;
    private const int PanelHeight = 444;
    private const int BorderWidth = 1;
    private const int SideMargin = 14;
    private const int VerticalMargin = 10;
    private const float SliderCueOffsetDb = -6f;

    private static readonly Color PanelBackground = new(0.03f, 0.05f, 0.08f, 0.96f);
    private static readonly Color PanelBorder = new(0.0f, 0.9f, 1.0f, 1f);
    private static readonly Color ActiveColor = new(0.49f, 0.99f, 0f);
    private static readonly Color InactiveColor = new(0.55f, 0.66f, 0.78f);
    private static readonly Color HintColor = new(0.5f, 0.6f, 0.75f, 1f);

    private readonly List<Button> _trackButtons = new();
    private readonly List<Control> _focusables = new();

    private Button _playButton = null!;
    private Button _previousButton = null!;
    private Button _nextButton = null!;
    private Button _backButton = null!;
    private CheckButton _autoToggle = null!;
    private CheckButton _enabledToggle = null!;
    private HSlider _volumeSlider = null!;
    private Label _volumeValue = null!;
    private HSlider _crossfadeSlider = null!;
    private Label _crossfadeValue = null!;
    private Label _status = null!;
    private bool _open;
    private bool _syncing;

    /// <summary>Открыта ли панель логически (между <see cref="Open"/> и закрытием).</summary>
    public bool IsOpen => _open;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsPreset(LayoutPreset.FullRect);
        BuildUi();
        SettingsStore.EnsureLoaded();
        SyncFromSettings();
    }

    /// <summary>Открывает панель, подтягивает значения из настроек и ставит фокус на текущий трек.</summary>
    public void Open()
    {
        SettingsStore.EnsureLoaded();
        SyncFromSettings();
        Visible = true;
        _open = true;
        FocusCurrentTrack();
    }

    /// <summary>Закрывает панель без эмиссии <see cref="CloseRequestedEventHandler"/>.</summary>
    public void CloseImmediate()
    {
        _open = false;
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible || _syncing)
        {
            return;
        }

        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            EmitSignal(SignalName.CloseRequested);
        }
    }

    /// <summary>Строит разметку: заголовок, список треков, транспорт, громкость/кроссфейд и подвал.</summary>
    private void BuildUi()
    {
        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.72f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(PanelWidth, PanelHeight),
            MouseFilter = MouseFilterEnum.Stop,
        };
        frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PanelBackground,
            BorderColor = PanelBorder,
            BorderWidthLeft = BorderWidth,
            BorderWidthTop = BorderWidth,
            BorderWidthRight = BorderWidth,
            BorderWidthBottom = BorderWidth,
            ContentMarginLeft = SideMargin,
            ContentMarginRight = SideMargin,
            ContentMarginTop = VerticalMargin,
            ContentMarginBottom = VerticalMargin,
        });
        center.AddChild(frame);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 4);
        frame.AddChild(content);

        var header = new Label { Text = "МУЗЫКА · ПРОИГРЫВАТЕЛЬ" };
        header.AddThemeColorOverride("font_color", ActiveColor);
        header.AddThemeFontSizeOverride("font_size", 16);
        content.AddChild(header);

        var subtitle = new Label
        {
            Text = "Процедурные треки: меню, хаб, полёт, тревога. Внешних файлов нет — всё считается по сиду.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        subtitle.AddThemeColorOverride("font_color", HintColor);
        subtitle.AddThemeFontSizeOverride("font_size", 10);
        content.AddChild(subtitle);

        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 2);
        content.AddChild(list);
        foreach (MusicTrackDefinition track in MusicCatalog.All)
        {
            var button = new Button
            {
                Text = track.Title + "  ·  " + track.Mood,
                CustomMinimumSize = new Vector2(0, 25),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = HorizontalAlignment.Left,
            };
            button.AddThemeFontSizeOverride("font_size", 12);
            MusicTrackId captured = track.Id;
            button.Pressed += () => OnTrackPressed(captured);
            list.AddChild(button);
            _trackButtons.Add(button);
            _focusables.Add(button);
        }

        _status = new Label
        {
            CustomMinimumSize = new Vector2(0, 18),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _status.AddThemeColorOverride("font_color", ActiveColor);
        _status.AddThemeFontSizeOverride("font_size", 11);
        content.AddChild(_status);

        var transport = new HBoxContainer();
        transport.AddThemeConstantOverride("separation", 6);
        _previousButton = CreateTransportButton("◀◀", 76);
        _previousButton.Pressed += OnPreviousPressed;
        _playButton = CreateTransportButton("ПАУЗА", 120);
        _playButton.Pressed += OnPlayPressed;
        _nextButton = CreateTransportButton("▶▶", 76);
        _nextButton.Pressed += OnNextPressed;
        transport.AddChild(_previousButton);
        transport.AddChild(_playButton);
        transport.AddChild(_nextButton);
        content.AddChild(transport);
        _focusables.Add(_previousButton);
        _focusables.Add(_playButton);
        _focusables.Add(_nextButton);

        (_volumeSlider, _volumeValue) = AddSliderRow(content, "Громкость музыки", 0, 100, 1);
        _volumeSlider.ValueChanged += OnVolumeChanged;
        _volumeSlider.DragEnded += changed =>
        {
            if (changed && !_syncing)
            {
                AudioDirector.PlayUi(UiCue.Click, SliderCueOffsetDb);
            }
        };
        _focusables.Add(_volumeSlider);

        (_crossfadeSlider, _crossfadeValue) = AddSliderRow(content, "Кроссфейд", 2, 40, 1);
        _crossfadeSlider.ValueChanged += OnCrossfadeChanged;
        _focusables.Add(_crossfadeSlider);

        var toggles = new HBoxContainer();
        toggles.AddThemeConstantOverride("separation", 10);
        _autoToggle = new CheckButton { Text = "АВТО ПО КОНТЕКСТУ" };
        _autoToggle.AddThemeFontSizeOverride("font_size", 11);
        _autoToggle.Toggled += OnAutoToggled;
        _enabledToggle = new CheckButton { Text = "ПРОИГРЫВАТЕЛЬ ВКЛ." };
        _enabledToggle.AddThemeFontSizeOverride("font_size", 11);
        _enabledToggle.Toggled += OnEnabledToggled;
        toggles.AddChild(_autoToggle);
        toggles.AddChild(_enabledToggle);
        content.AddChild(toggles);
        _focusables.Add(_autoToggle);
        _focusables.Add(_enabledToggle);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 8);
        var hint = new Label
        {
            Text = "↑/↓ — выбор · Enter — действие · Esc — назад",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
        };
        hint.AddThemeColorOverride("font_color", HintColor);
        hint.AddThemeFontSizeOverride("font_size", 9);
        footer.AddChild(hint);
        _backButton = new Button
        {
            Text = "НАЗАД",
            CustomMinimumSize = new Vector2(76, 26),
        };
        _backButton.AddThemeFontSizeOverride("font_size", 11);
        _backButton.Pressed += () => EmitSignal(SignalName.CloseRequested);
        footer.AddChild(_backButton);
        content.AddChild(footer);
        _focusables.Add(_backButton);

        ApplySliderStyle();
        UpdateFocusChain();
    }

    private static Button CreateTransportButton(string text, int width)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(width, 28),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        button.AddThemeFontSizeOverride("font_size", 12);
        return button;
    }

    private (HSlider Slider, Label Value) AddSliderRow(
        VBoxContainer parent,
        string title,
        double min,
        double max,
        double step)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var label = new Label
        {
            Text = title,
            CustomMinimumSize = new Vector2(260, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeFontSizeOverride("font_size", 12);
        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            CustomMinimumSize = new Vector2(180, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var value = new Label
        {
            CustomMinimumSize = new Vector2(58, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        value.AddThemeFontSizeOverride("font_size", 11);
        row.AddChild(label);
        row.AddChild(slider);
        row.AddChild(value);
        parent.AddChild(row);
        return (slider, value);
    }

    private void ApplySliderStyle()
    {
        StyleBoxFlat track = CreateFlat(new Color(0.08f, 0.11f, 0.16f, 1f), new Color(0f, 0.9f, 1f, 0.45f), 3);
        StyleBoxFlat fill = CreateFlat(new Color(0f, 0.72f, 0.78f, 1f), new Color(0f, 0.9f, 1f, 0.9f), 3);
        StyleBoxFlat fillHover = CreateFlat(new Color(0.49f, 0.99f, 0f, 1f), PsxMenuTheme.Green, 3);
        StyleBoxFlat grabber = CreateFlat(new Color(0.85f, 0.95f, 1f, 1f), new Color(0f, 0.9f, 1f, 1f), 4);
        StyleBoxFlat grabberHover = CreateFlat(Colors.White, PsxMenuTheme.Green, 4);
        var empty = new StyleBoxEmpty();
        foreach (HSlider slider in new[] { _volumeSlider, _crossfadeSlider })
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
            ContentMarginTop = verticalMargin,
            ContentMarginBottom = verticalMargin,
        };
    }

    private void UpdateFocusChain()
    {
        for (int i = 0; i < _focusables.Count; i++)
        {
            Control control = _focusables[i];
            Control up = i == 0 ? _focusables[^1] : _focusables[i - 1];
            Control down = i == _focusables.Count - 1 ? _focusables[0] : _focusables[i + 1];
            control.FocusNeighborTop = control.GetPathTo(up);
            control.FocusNeighborBottom = control.GetPathTo(down);
            control.FocusNeighborLeft = control.GetPathTo(control);
            control.FocusNeighborRight = control.GetPathTo(control);
            control.FocusNext = control.GetPathTo(down);
            control.FocusPrevious = control.GetPathTo(up);
        }
    }

    private void FocusCurrentTrack()
    {
        MusicSettings music = SettingsStore.Current.Music;
        int index = MusicCatalog.IndexOf(music.Track);
        if (index >= 0 && index < _trackButtons.Count)
        {
            _trackButtons[index].CallDeferred(Control.MethodName.GrabFocus);
            return;
        }

        _focusables[0].CallDeferred(Control.MethodName.GrabFocus);
    }

    private void SyncFromSettings()
    {
        SettingsStore.EnsureLoaded();
        MusicSettings music = SettingsStore.Current.Music;
        _syncing = true;
        try
        {
            _enabledToggle.SetPressedNoSignal(music.Enabled);
            _autoToggle.SetPressedNoSignal(music.AutoByContext);
            _playButton.Text = music.Playing ? "ПАУЗА" : "ИГРАТЬ";
            for (int i = 0; i < _trackButtons.Count; i++)
            {
                MusicTrackDefinition track = MusicCatalog.Get(i);
                bool active = track.Id == music.Track;
                Button button = _trackButtons[i];
                button.Text = (active ? "▸ " : "  ") + track.Title + "  ·  " + track.Mood;
                button.AddThemeColorOverride("font_color", active ? ActiveColor : InactiveColor);
                button.AddThemeColorOverride("font_hover_color", active ? ActiveColor : Colors.White);
                button.AddThemeColorOverride("font_pressed_color", active ? ActiveColor : Colors.White);
            }

            double volume = Math.Round(Math.Clamp(SettingsStore.Current.MusicVolume, 0f, 1f) * 100.0);
            _volumeSlider.SetValueNoSignal(volume);
            _volumeValue.Text = $"{Mathf.RoundToInt((float)volume)}%";
            _crossfadeSlider.SetValueNoSignal(Math.Round(music.CrossfadeSeconds * 10.0));
            _crossfadeValue.Text = $"{music.CrossfadeSeconds:0.0} с";
            UpdateStatus();
        }
        finally
        {
            _syncing = false;
        }
    }

    private void UpdateStatus()
    {
        MusicSettings music = SettingsStore.Current.Music;
        string playback = music.Playing ? "играет" : "пауза";
        string mode = music.AutoByContext ? "авто" : "вручную";
        string disabled = music.Enabled ? string.Empty : " · выключен";
        _status.Text = $"«{MusicCatalog.Get(music.Track).Title}» · {playback} · {mode}{disabled}";
    }

    private void OnTrackPressed(MusicTrackId track)
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.SetMusicTrack(track);
        SyncFromSettings();
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void OnPlayPressed()
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.ToggleMusicPlayback();
        SyncFromSettings();
        AudioDirector.PlayUi(UiCue.Click);
    }

    private void OnPreviousPressed()
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.PreviousMusicTrack();
        SyncFromSettings();
        AudioDirector.PlayUi(UiCue.Click, SliderCueOffsetDb);
    }

    private void OnNextPressed()
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.NextMusicTrack();
        SyncFromSettings();
        AudioDirector.PlayUi(UiCue.Click, SliderCueOffsetDb);
    }

    private void OnVolumeChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        float volume = (float)Math.Clamp(value / 100.0, 0.0, 1.0);
        AudioDirector.SetBusGroupVolume(AudioGroup.Music, volume);
        _volumeValue.Text = $"{Mathf.RoundToInt((float)value)}%";
        AudioDirector.PlayUi(UiCue.Slider, SliderCueOffsetDb);
    }

    private void OnCrossfadeChanged(double value)
    {
        if (_syncing)
        {
            return;
        }

        MusicSettings music = SettingsStore.Current.Music;
        music.CrossfadeSeconds = (float)(value / 10.0);
        music.Normalize();
        SettingsStore.MarkDirty();
        _crossfadeValue.Text = $"{music.CrossfadeSeconds:0.0} с";
        AudioDirector.PlayUi(UiCue.Slider, SliderCueOffsetDb);
    }

    private void OnAutoToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.SetMusicAutoByContext(pressed);
        SyncFromSettings();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnEnabledToggled(bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        AudioDirector.SetMusicEnabled(pressed);
        SyncFromSettings();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }
}