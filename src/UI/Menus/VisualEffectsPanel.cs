using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Video;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Панель «Графика и эффекты» (616×444 при базовых 640×480): под-вкладки «PS1», «ПОСТ»,
/// «КАМЕРА», «ЭКРАН», «HUD», «ИНТЕРФЕЙС». Каждая ручка каталога <see cref="VisualEffectsCatalog"/>
/// превращается в переключатель или ползунок, значения сразу пишутся в <c>SettingsStore</c>
/// и применяются к шейдеру/движку через <see cref="VisualEffectsApplier"/>.
/// </summary>
/// <remarks>
/// <para>
/// Панель строится кодом (без отдельной сцены), чтобы не раздувать <c>SettingsPanel.tscn</c>:
/// она добавляется дочерним контролом во весь экран поверх вкладок настроек, как
/// <c>TtsAdvancedPanel</c>. Список ручек берётся из ядра, поэтому новая настройка появляется
/// в UI без правок разметки.
/// </para>
/// <para>
/// Управление: ↑/↓ или W/S (D-pad) — выбор строки, ←/→ или A/D — значение, Enter/Space/A —
/// переключить, Tab/Shift+Tab или LB/RB — под-вкладка, «СБРОС» — дефолты эффектов,
/// «ПРИМЕНИТЬ» — сохранить файл настроек, «НАЗАД»/Esc/B — вернуться к настройкам.
/// </para>
/// </remarks>
public partial class VisualEffectsPanel : Control
{
    /// <summary>Панель закрывается кнопкой «НАЗАД» или Esc/B.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const int PanelWidth = 616;
    private const int PanelHeight = 444;
    private const int BorderWidth = 1;
    private const int SideMargin = 14;
    private const int VerticalMargin = 10;
    private const int LabelWidth = 226;
    private const int ValueWidth = 62;
    private const int SliderWidth = 140;
    private const float SliderCueOffsetDb = -6f;
    private const float StatusSeconds = 2.5f;
    private const string AppliedStatus = "Применено";
    private const string ResetStatus = "Эффекты сброшены";

    private static readonly Color PanelBackground = new(0.03f, 0.05f, 0.08f, 0.96f);
    private static readonly Color PanelBorder = new(0.0f, 0.9f, 1.0f, 1f);
    private static readonly Color TabActiveColor = new(0.49f, 0.99f, 0f);
    private static readonly Color TabInactiveColor = new(0.55f, 0.66f, 0.78f);
    private static readonly Color SectionColor = new(0.0f, 0.9f, 0.9f);
    private static readonly Color HintColor = new(0.5f, 0.6f, 0.75f, 1f);

    private sealed record RowWidget(
        VisualEffectsOption Option,
        HSlider? Slider,
        CheckButton? Toggle,
        Label? ValueLabel);

    private readonly List<RowWidget> _rows = new();
    private readonly List<Button> _tabButtons = new();
    private readonly Dictionary<VisualEffectsGroup, Control> _pages = new();
    private readonly Dictionary<VisualEffectsGroup, List<Control>> _focusables = new();

    private VBoxContainer _pageHost = null!;
    private Label _status = null!;
    private Label _hint = null!;
    private Button _resetButton = null!;
    private Button _applyButton = null!;
    private Button _backButton = null!;
    private VisualEffectsGroup _activeGroup = VisualEffectsGroup.Ps1;
    private bool _open;
    private bool _syncing;
    private float _statusLeft;

    /// <summary>Открыта ли панель логически (между <see cref="Open"/> и закрытием/«НАЗАД»).</summary>
    public bool IsOpen => _open;

    /// <summary>Активная под-вкладка (группа ручек).</summary>
    public VisualEffectsGroup ActiveGroup => _activeGroup;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsPreset(LayoutPreset.FullRect);
        BuildUi();
        SettingsStore.EnsureLoaded();
        SyncFromSettings();
        SwitchGroup(VisualEffectsCatalog.Groups[0], focus: false);
    }

    /// <summary>Открывает панель, подтягивает значения из настроек и ставит фокус на первую строку.</summary>
    public void Open()
    {
        SettingsStore.EnsureLoaded();
        SyncFromSettings();
        Visible = true;
        _open = true;
        SwitchGroup(_activeGroup, focus: true);
    }

    /// <summary>Закрывает панель без эмиссии <see cref="CloseRequestedEventHandler"/>.</summary>
    public void CloseImmediate()
    {
        _open = false;
        Visible = false;
    }

    /// <summary>Переключает под-вкладку по индексу (0 — PS1, 1 — пост, 2 — камера, 3 — экран, 4 — HUD, 5 — интерфейс).</summary>
    /// <param name="index">Индекс группы в <see cref="VisualEffectsCatalog.Groups"/>.</param>
    public void SelectGroup(int index)
    {
        IReadOnlyList<VisualEffectsGroup> groups = VisualEffectsCatalog.Groups;
        int normalized = ((index % groups.Count) + groups.Count) % groups.Count;
        SwitchGroup(groups[normalized], focus: Visible);
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible || _syncing)
        {
            return;
        }

        if (@event.IsActionPressed("ui_tab_prev"))
        {
            GetViewport().SetInputAsHandled();
            SelectGroup(IndexOfGroup(_activeGroup) - 1);
            AudioDirector.PlayUi(UiCue.Click, -4f);
            return;
        }

        if (@event.IsActionPressed("ui_tab_next"))
        {
            GetViewport().SetInputAsHandled();
            SelectGroup(IndexOfGroup(_activeGroup) + 1);
            AudioDirector.PlayUi(UiCue.Click, -4f);
            return;
        }

        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            RequestClose();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_statusLeft > 0f)
        {
            _statusLeft -= (float)delta;
            if (_statusLeft <= 0f)
            {
                _statusLeft = 0f;
                _status.Text = string.Empty;
            }
        }
    }

    /// <summary>Строит разметку панели: заголовок, под-вкладки, страницы ручек и подвал.</summary>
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

        var header = new Label { Text = "ГРАФИКА И ЭФФЕКТЫ" };
        header.AddThemeColorOverride("font_color", TabActiveColor);
        header.AddThemeFontSizeOverride("font_size", 16);
        content.AddChild(header);

        content.AddChild(BuildTabs());

        _pageHost = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(0, 312),
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        content.AddChild(_pageHost);
        BuildPages(_pageHost);

        content.AddChild(BuildFooter());
    }

    private HBoxContainer BuildTabs()
    {
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 4);
        foreach (VisualEffectsGroup group in VisualEffectsCatalog.Groups)
        {
            var button = new Button
            {
                Text = VisualEffectsCatalog.GroupShortTitle(group),
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 24),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            button.AddThemeFontSizeOverride("font_size", 12);
            VisualEffectsGroup captured = group;
            button.Pressed += () => OnTabPressed(captured);
            tabs.AddChild(button);
            _tabButtons.Add(button);
        }

        return tabs;
    }

    private void BuildPages(VBoxContainer host)
    {
        foreach (VisualEffectsGroup group in VisualEffectsCatalog.Groups)
        {
            var scroll = new ScrollContainer
            {
                Name = group + "Page",
                Visible = false,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };

            var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            list.AddThemeConstantOverride("separation", 2);

            var title = new Label { Text = VisualEffectsCatalog.GroupTitle(group) };
            title.AddThemeColorOverride("font_color", SectionColor);
            title.AddThemeFontSizeOverride("font_size", 13);
            list.AddChild(title);

            var focusables = new List<Control>();
            foreach (VisualEffectsOption option in VisualEffectsCatalog.ForGroup(group))
            {
                AddRow(list, focusables, option);
            }

            scroll.AddChild(list);
            host.AddChild(scroll);
            _pages[group] = scroll;
            _focusables[group] = focusables;
        }
    }

    private HBoxContainer BuildFooter()
    {
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 8);

        _hint = new Label
        {
            CustomMinimumSize = new Vector2(0, 28),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _hint.AddThemeColorOverride("font_color", HintColor);
        _hint.AddThemeFontSizeOverride("font_size", 9);
        footer.AddChild(_hint);

        _status = new Label
        {
            CustomMinimumSize = new Vector2(104, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _status.AddThemeColorOverride("font_color", TabActiveColor);
        _status.AddThemeFontSizeOverride("font_size", 10);
        footer.AddChild(_status);

        _resetButton = CreateFooterButton("СБРОС", 74);
        _resetButton.TooltipText = "Вернуть все эффекты, экран, HUD и интерфейс к значениям по умолчанию.";
        _resetButton.Pressed += OnResetPressed;
        footer.AddChild(_resetButton);

        _applyButton = CreateFooterButton("ПРИМЕНИТЬ", 96);
        _applyButton.TooltipText = "Сохранить настройки в файл и применить к рендеру сейчас.";
        _applyButton.Pressed += OnApplyPressed;
        footer.AddChild(_applyButton);

        _backButton = CreateFooterButton("НАЗАД", 76);
        _backButton.TooltipText = "Вернуться к вкладкам настроек (Esc/B).";
        _backButton.Pressed += RequestClose;
        footer.AddChild(_backButton);

        return footer;
    }

    private static Button CreateFooterButton(string text, int width)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(width, 26),
            FocusMode = FocusModeEnum.All,
        };
        button.AddThemeFontSizeOverride("font_size", 11);
        return button;
    }

    private void AddRow(VBoxContainer parent, List<Control> focusables, VisualEffectsOption option)
    {
        if (option.IsToggle)
        {
            var toggle = new CheckButton
            {
                Text = option.Label,
                TooltipText = option.Hint ?? string.Empty,
            };
            toggle.AddThemeFontSizeOverride("font_size", 12);
            toggle.Toggled += pressed => OnToggleChanged(option, pressed);
            parent.AddChild(toggle);
            focusables.Add(toggle);
            _rows.Add(new RowWidget(option, null, toggle, null));
            return;
        }

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);

        var label = new Label
        {
            Text = option.Label,
            CustomMinimumSize = new Vector2(LabelWidth, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TooltipText = option.Hint ?? string.Empty,
        };
        label.AddThemeFontSizeOverride("font_size", 12);

        var slider = new HSlider
        {
            MinValue = option.Min,
            MaxValue = option.Max,
            Step = option.Step,
            CustomMinimumSize = new Vector2(SliderWidth, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        ApplySliderStyle(slider);
        slider.ValueChanged += value => OnSliderChanged(option, value);

        var valueLabel = new Label
        {
            CustomMinimumSize = new Vector2(ValueWidth, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        valueLabel.AddThemeFontSizeOverride("font_size", 11);

        row.AddChild(label);
        row.AddChild(slider);
        row.AddChild(valueLabel);
        parent.AddChild(row);
        focusables.Add(slider);
        _rows.Add(new RowWidget(option, slider, null, valueLabel));
    }

    private static void ApplySliderStyle(HSlider slider)
    {
        StyleBoxFlat track = CreateFlat(new Color(0.08f, 0.11f, 0.16f, 1f), new Color(0f, 0.9f, 1f, 0.45f), 3);
        StyleBoxFlat fill = CreateFlat(new Color(0f, 0.72f, 0.78f, 1f), new Color(0f, 0.9f, 1f, 0.9f), 3);
        StyleBoxFlat fillHover = CreateFlat(new Color(0.49f, 0.99f, 0f, 1f), PsxMenuTheme.Green, 3);
        StyleBoxFlat grabber = CreateFlat(new Color(0.85f, 0.95f, 1f, 1f), new Color(0f, 0.9f, 1f, 1f), 4);
        StyleBoxFlat grabberHover = CreateFlat(Colors.White, PsxMenuTheme.Green, 4);
        var empty = new StyleBoxEmpty();

        slider.AddThemeStyleboxOverride("slider", track);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fillHover);
        slider.AddThemeStyleboxOverride("grabber", grabber);
        slider.AddThemeStyleboxOverride("grabber_highlight", grabberHover);
        slider.AddThemeStyleboxOverride("grabber_disabled", grabber);
        slider.AddThemeStyleboxOverride("focus", empty);
        slider.AddThemeConstantOverride("center_grabber", 0);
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

    private void SwitchGroup(VisualEffectsGroup group, bool focus)
    {
        _activeGroup = group;
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            VisualEffectsGroup candidate = VisualEffectsCatalog.Groups[i];
            bool active = candidate == group;
            _pages[candidate].Visible = active;
            Button tab = _tabButtons[i];
            tab.Text = (active ? "▸ " : "  ") + VisualEffectsCatalog.GroupShortTitle(candidate);
            tab.AddThemeColorOverride("font_color", active ? TabActiveColor : TabInactiveColor);
            tab.AddThemeColorOverride("font_hover_color", active ? TabActiveColor : Colors.White);
            tab.AddThemeColorOverride("font_pressed_color", active ? TabActiveColor : Colors.White);
        }

        UpdateFocusChain();
        UpdateHint();
        if (focus)
        {
            List<Control> list = _focusables[group];
            if (list.Count > 0)
            {
                list[0].CallDeferred(Control.MethodName.GrabFocus);
            }
            else
            {
                _backButton.CallDeferred(Control.MethodName.GrabFocus);
            }
        }
    }

    /// <summary>
    /// Связывает фокус активной под-вкладки в вертикальную цепочку: строки, затем
    /// «СБРОС» → «ПРИМЕНИТЬ» → «НАЗАД» и обратно к первой строке.
    /// </summary>
    private void UpdateFocusChain()
    {
        var chain = new List<Control>(_focusables[_activeGroup])
        {
            _resetButton,
            _applyButton,
            _backButton,
        };

        for (int i = 0; i < chain.Count; i++)
        {
            Control control = chain[i];
            Control up = i == 0 ? chain[^1] : chain[i - 1];
            Control down = i == chain.Count - 1 ? chain[0] : chain[i + 1];
            control.FocusNeighborTop = control.GetPathTo(up);
            control.FocusNeighborBottom = control.GetPathTo(down);
            control.FocusNeighborLeft = control.GetPathTo(control);
            control.FocusNeighborRight = control.GetPathTo(control);
            control.FocusNext = control.GetPathTo(down);
            control.FocusPrevious = control.GetPathTo(up);
        }
    }

    private void UpdateHint()
    {
        string change = Controls.Format("{left}/{right} — значение · {confirm} — переключить");
        _hint.Text = "Tab — раздел · " + change + " · Esc — назад";
    }

    private void OnTabPressed(VisualEffectsGroup group)
    {
        if (_activeGroup == group)
        {
            return;
        }

        SwitchGroup(group, focus: true);
        AudioDirector.PlayUi(UiCue.Click, -4f);
    }

    private void OnToggleChanged(VisualEffectsOption option, bool pressed)
    {
        if (_syncing)
        {
            return;
        }

        option.Apply(SettingsStore.Current, pressed ? 1.0 : 0.0);
        PersistAndApply();
        SyncFromSettings();
        AudioDirector.PlayUi(pressed ? UiCue.ToggleOn : UiCue.ToggleOff);
    }

    private void OnSliderChanged(VisualEffectsOption option, double value)
    {
        if (_syncing)
        {
            return;
        }

        option.Apply(SettingsStore.Current, value);
        PersistAndApply();
        SyncFromSettings();
        AudioDirector.PlayUi(UiCue.Slider, SliderCueOffsetDb);
    }

    private void OnResetPressed()
    {
        SettingsStore.Current.VisualEffects.ResetToDefaults();
        SettingsStore.Current.Hud.ResetToDefaults();
        SettingsStore.Current.Normalize();
        PersistAndApply();
        SyncFromSettings();
        ShowStatus(ResetStatus);
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void OnApplyPressed()
    {
        SettingsStore.SaveNowIfDirty();
        VisualEffectsApplier.ApplyAll(SettingsStore.Current);
        ShowStatus(AppliedStatus);
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void RequestClose()
    {
        if (!_open)
        {
            return;
        }

        SettingsStore.SaveNowIfDirty();
        _open = false;
        EmitSignal(SignalName.CloseRequested);
    }

    private void PersistAndApply()
    {
        SettingsStore.MarkDirty();
        Controls.NotifySettingsChanged();
        VisualEffectsApplier.ApplyAll(SettingsStore.Current);
    }

    private void ShowStatus(string text)
    {
        _status.Text = text;
        _statusLeft = StatusSeconds;
    }

    /// <summary>Синхронизирует все контролы с настройками (без эмиссии сигналов).</summary>
    private void SyncFromSettings()
    {
        SettingsStore.EnsureLoaded();
        _syncing = true;
        try
        {
            GameSettings settings = SettingsStore.Current;
            foreach (RowWidget row in _rows)
            {
                double value = row.Option.Read(settings);
                if (row.Toggle is not null)
                {
                    row.Toggle.SetPressedNoSignal(value >= 0.5);
                }

                if (row.Slider is not null)
                {
                    row.Slider.SetValueNoSignal(value);
                }

                if (row.ValueLabel is not null)
                {
                    row.ValueLabel.Text = row.Option.FormatValue(settings);
                }
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private static int IndexOfGroup(VisualEffectsGroup group)
    {
        IReadOnlyList<VisualEffectsGroup> groups = VisualEffectsCatalog.Groups;
        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i] == group)
            {
                return i;
            }
        }

        return 0;
    }
}
