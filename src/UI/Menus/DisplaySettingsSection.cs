using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.UI.Display;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Компактная секция «ЭКРАН» на вкладке «ВИД»: режим окна (окно/borderless/полный экран),
/// разрешение, режим экрана (вписать/растянуть/пиксели/вручную), ось растяжения, масштаб
/// 640×480, пиксель-перфект, VSync и масштаб UI.
/// </summary>
/// <remarks>
/// Строится кодом, чтобы не раздувать <c>SettingsPanel.tscn</c> и не плодить ручные узлы.
/// Все изменения сразу применяются через <see cref="DisplayManager"/> и сразу же пишутся в
/// <c>user://settings.json</c> (<see cref="SettingsStore.SaveNow"/>), поэтому выход в меню или
/// закрытие игры не откатывает окно к прежним значениям. Секция занимает три строки (без
/// заголовка), чтобы панель 616×444 оставалась в пределах базовых 640×480.
/// </remarks>
public partial class DisplaySettingsSection : VBoxContainer
{
    private const int TitleFontSize = 11;
    private const int RowFontSize = 11;
    private const int RowHeight = 20;
    private const int SliderStep = 5;
    private const int ValueWidth = 38;

    private static readonly Color TitleColor = new(0.0f, 0.9f, 0.9f);

    private readonly List<Control> _focusables = new();
    private Button _windowModeButton = null!;
    private Button _resolutionButton = null!;
    private Button _stretchButton = null!;
    private Button _aspectButton = null!;
    private Button _scaleModeButton = null!;
    private Button _axisButton = null!;
    private CheckButton _pixelPerfectToggle = null!;
    private CheckButton _vsyncToggle = null!;
    private HSlider _uiScaleSlider = null!;
    private Label _uiScaleValue = null!;
    private bool _built;
    private bool _syncing;

    /// <summary>Контролы секции в порядке вертикальной навигации (для focus-neighbors панели).</summary>
    public IReadOnlyList<Control> Focusables => _focusables;

    /// <summary>Слайдер масштаба UI (нужен панели настроек для общей стилизации).</summary>
    public HSlider UiScaleSlider
    {
        get
        {
            EnsureBuilt();
            return _uiScaleSlider;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        EnsureBuilt();
        Visible = !DisplaySettingsApplier.IsHeadless;
        SyncFromSettings();
        DisplayManager.DisplayChanged += OnDisplayChanged;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        DisplayManager.DisplayChanged -= OnDisplayChanged;
    }

    /// <summary>Перечитывает секцию из <see cref="SettingsStore"/> (после F11/Alt+Enter или загрузки).</summary>
    public void SyncFromSettings()
    {
        EnsureBuilt();
        SettingsStore.EnsureDisplayLoaded();

        // Если игрок только что тянул рамку окна, показываем реальный размер, а не старое значение.
        DisplayManager.SyncFromWindow();
        DisplaySettings display = SettingsStore.Current.Display;
        (int windowWidth, int windowHeight) = CurrentWindowSize();
        _syncing = true;
        try
        {
            display.Normalize();
            _windowModeButton.Text = WindowModeLabel(display.WindowMode);
            _windowModeButton.TooltipText = "Режим окна: " + WindowModeLabel(display.WindowMode)
                + ". F11 / Alt+Enter — быстрое переключение полноэкранного режима.";
            _resolutionButton.Text = display.WindowWidth + "×" + display.WindowHeight;
            _resolutionButton.Disabled = display.WindowMode != DisplayWindowMode.Windowed;
            _stretchButton.Text = StretchModeLabel(display.StretchMode);
            _scaleModeButton.Text = ScaleModeLabel(display.ScaleMode);
            _scaleModeButton.TooltipText =
                "Режим экрана: ВПИСАТЬ — кадр 640×480 целиком с полосами; РАСТЯНУТЬ — залить окно "
                + "целиком (без чёрных полей); ПИКСЕЛЬ-ПЕРФЕКТ — целый масштаб и чёрные поля (PS1); ВРУЧНУЮ — "
                + "аспект и пиксели ниже. Сейчас: " + ScaleModeHint(display.ScaleMode) + ".";
            _axisButton.Text = AxisLabel(display.StretchAxis);
            _axisButton.Disabled = display.ScaleMode != DisplayScaleMode.Stretch;
            _axisButton.TooltipText = display.ScaleMode == DisplayScaleMode.Stretch
                ? "Ось растяжения: АВТО/БЕЗ ПРОПОРЦИЙ — кадр заливает окно целиком (пропорции кадра растягиваются); "
                    + "ШИРИНА/ВЫСОТА — сохранить пропорции кадра, вписать по оси (возможны чёрные поля)."
                : "Ось растяжения доступна в режиме РАСТЯНУТЬ.";
            _aspectButton.Text = AspectLabel(display.ResolveAspect(windowWidth, windowHeight));
            _aspectButton.TooltipText = display.ScaleMode == DisplayScaleMode.Custom
                ? "Как вписывать кадр: полосы, обрезка или растяжение."
                : "Как вписывать кадр вручную. Нажатие переключит режим экрана в ВРУЧНУЮ.";
            _pixelPerfectToggle.SetPressedNoSignal(display.ResolveIntegerScale());
            _pixelPerfectToggle.TooltipText = display.ScaleMode == DisplayScaleMode.Custom
                ? "Пиксель-перфект: целые множители 640×480 и чёрные полосы вместо дробного размытия."
                : "Пиксель-перфект вручную. Нажатие переключит режим экрана в ВРУЧНУЮ.";
            _vsyncToggle.SetPressedNoSignal(display.VSync);
            _uiScaleSlider.SetValueNoSignal(display.UiScale);
            _uiScaleValue.Text = display.UiScale + "%";
        }
        finally
        {
            _syncing = false;
        }
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        AddThemeConstantOverride("separation", 1);
        Visible = !DisplaySettingsApplier.IsHeadless;

        Label title = new() { Text = "ЭКРАН" };
        title.AddThemeColorOverride("font_color", TitleColor);
        title.AddThemeFontSizeOverride("font_size", TitleFontSize);
        AddChild(title);

        HBoxContainer displayRow = CreateRow("DisplayRow");
        _windowModeButton = CreateButton(
            "WindowModeButton",
            WindowModeLabel(DisplayWindowMode.Windowed),
            "Режим окна: окно, без рамки, полный экран, эксклюзив. F11 / Alt+Enter — быстрый переключатель.");
        _resolutionButton = CreateButton(
            "ResolutionButton",
            "1280×960",
            "Размер окна в оконном режиме; в полноэкранном берётся размер монитора.");
        _stretchButton = CreateButton(
            "StretchButton",
            StretchModeLabel(DisplayStretchMode.CanvasItems),
            "Масштаб: UI (canvas) — чёткое 3D и масштабируемый интерфейс; КАДР — весь кадр 640×480; 1:1 — без масштаба.");
        _aspectButton = CreateButton(
            "AspectButton",
            AspectLabel(DisplayStretchAspect.Keep),
            "Как вписывать кадр в окно: полосы, обрезка или растяжение.");
        displayRow.AddChild(_windowModeButton);
        displayRow.AddChild(_resolutionButton);
        displayRow.AddChild(_stretchButton);
        displayRow.AddChild(_aspectButton);
        AddChild(displayRow);

        HBoxContainer scaleRow = CreateRow("ScaleRow");
        _scaleModeButton = CreateButton(
            "ScaleModeButton",
            ScaleModeLabel(DisplayScaleMode.PixelPerfect),
            "Режим экрана: ВПИСАТЬ, РАСТЯНУТЬ на весь экран, ПИКСЕЛИ (целый масштаб) или ВРУЧНУЮ.");
        _axisButton = CreateButton(
            "AxisButton",
            AxisLabel(DisplayStretchAxis.Auto),
            "Ось растяжения: АВТО, ШИРИНА, ВЫСОТА или БЕЗ ПРОПОРЦИЙ.");
        _scaleModeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _axisButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _axisButton.CustomMinimumSize = new Vector2(140, RowHeight);
        scaleRow.AddChild(_scaleModeButton);
        scaleRow.AddChild(_axisButton);
        AddChild(scaleRow);

        HBoxContainer optionsRow = CreateRow("OptionsRow");
        _pixelPerfectToggle = CreateToggle(
            "PixelPerfectToggle",
            "ПИКСЕЛИ",
            "Пиксель-перфект: целые множители 640×480 и чёрные полосы вместо дробного размытия.");
        _vsyncToggle = CreateToggle("VsyncToggle", "VSYNC", "Вертикальная синхронизация: убирает разрывы кадра.");
        Label scaleLabel = new() { Text = "UI" };
        scaleLabel.AddThemeFontSizeOverride("font_size", RowFontSize);
        scaleLabel.TooltipText = "Масштаб интерфейса относительно базовых 640×480.";
        _uiScaleSlider = new HSlider
        {
            Name = "UiScaleSlider",
            MinValue = DisplaySettings.MinUiScale,
            MaxValue = DisplaySettings.MaxUiScale,
            Step = SliderStep,
            Value = DisplaySettings.DefaultUiScale,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(60, RowHeight),
            TooltipText = scaleLabel.TooltipText,
        };
        _uiScaleValue = new Label { Text = DisplaySettings.DefaultUiScale + "%" };
        _uiScaleValue.AddThemeFontSizeOverride("font_size", RowFontSize);
        _uiScaleValue.CustomMinimumSize = new Vector2(ValueWidth, 0);
        optionsRow.AddChild(_pixelPerfectToggle);
        optionsRow.AddChild(_vsyncToggle);
        optionsRow.AddChild(scaleLabel);
        optionsRow.AddChild(_uiScaleSlider);
        optionsRow.AddChild(_uiScaleValue);
        AddChild(optionsRow);

        Wire();
        _focusables.Add(_windowModeButton);
        _focusables.Add(_resolutionButton);
        _focusables.Add(_stretchButton);
        _focusables.Add(_scaleModeButton);
        _focusables.Add(_axisButton);
        _focusables.Add(_aspectButton);
        _focusables.Add(_pixelPerfectToggle);
        _focusables.Add(_vsyncToggle);
        _focusables.Add(_uiScaleSlider);
    }

    private void Wire()
    {
        _windowModeButton.Pressed += () =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.CycleWindowMode(1);
            Commit();
        };
        _resolutionButton.Pressed += () =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.CycleResolution(1);
            Commit();
        };
        _stretchButton.Pressed += () =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.CycleStretchMode(1);
            Commit();
        };
        _scaleModeButton.Pressed += () =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.CycleScaleMode(1);
            Commit();
        };
        _axisButton.Pressed += () =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.CycleStretchAxis(1);
            Commit();
        };
        _aspectButton.Pressed += () =>
        {
            if (_syncing)
            {
                return;
            }

            DisplaySettings display = SettingsStore.Current.Display;
            AdoptManualScale(display);
            display.CycleAspect(1);
            Commit();
        };
        _pixelPerfectToggle.Toggled += pressed =>
        {
            if (_syncing)
            {
                return;
            }

            DisplaySettings display = SettingsStore.Current.Display;
            AdoptManualScale(display);
            display.PixelPerfect = pressed;
            Commit();
        };
        _vsyncToggle.Toggled += pressed =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.VSync = pressed;
            Commit();
        };
        _uiScaleSlider.ValueChanged += value =>
        {
            if (_syncing)
            {
                return;
            }

            SettingsStore.Current.Display.UiScale = (int)Math.Round(value);
            Commit();
        };
    }

    private void Commit()
    {
        DisplaySettings display = SettingsStore.Current.Display;
        display.Normalize();
        DisplayManager.Apply(display);

        // Экран пишем сразу, без дебаунса: выход в меню/закрытие игры в пределах 0.35 с
        // не должен возвращать старый режим или размер окна с диска.
        SettingsStore.SaveNow();
        AudioDirector.PlayUi(UiCue.ToggleOn);
    }

    /// <summary>
    /// Переводит пресет («Вписать»/«Растянуть»/«Пиксели») в ручной режим, перенося текущие
    /// действующие аспект и целочисленность в поля <c>aspect</c>/<c>pixelPerfect</c>.
    /// </summary>
    /// <remarks>
    /// Так ручные кнопки честно показывают то, что видно на экране, и не «теряют» клик:
    /// без переноса пресет всё равно перекрыл бы их значения.
    /// </remarks>
    private static void AdoptManualScale(DisplaySettings display)
    {
        if (display.ScaleMode == DisplayScaleMode.Custom)
        {
            return;
        }

        (int windowWidth, int windowHeight) = CurrentWindowSize();
        display.Aspect = display.ResolveAspect(windowWidth, windowHeight);
        display.PixelPerfect = display.ResolveIntegerScale();
        display.SetScaleMode(DisplayScaleMode.Custom);
    }

    private static (int Width, int Height) CurrentWindowSize()
    {
        Vector2I size = DisplayManager.RootWindow?.Size
            ?? new Vector2I(DisplaySettings.DefaultWindowWidth, DisplaySettings.DefaultWindowHeight);
        return (size.X, size.Y);
    }

    private void OnDisplayChanged(DisplaySettings _)
    {
        if (!IsInsideTree())
        {
            return;
        }

        SyncFromSettings();
    }

    private static HBoxContainer CreateRow(string name)
        => new()
        {
            Name = name,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };

    private static Button CreateButton(string name, string text, string tooltip)
    {
        var button = new Button
        {
            Name = name,
            Text = text,
            TooltipText = tooltip,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, RowHeight),
        };
        button.AddThemeFontSizeOverride("font_size", RowFontSize);
        return button;
    }

    private static CheckButton CreateToggle(string name, string text, string tooltip)
    {
        var toggle = new CheckButton
        {
            Name = name,
            Text = text,
            TooltipText = tooltip,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(0, RowHeight),
        };
        toggle.AddThemeFontSizeOverride("font_size", RowFontSize);
        return toggle;
    }

    private static string WindowModeLabel(DisplayWindowMode mode) => mode switch
    {
        DisplayWindowMode.Borderless => "БЕЗ РАМКИ",
        DisplayWindowMode.Fullscreen => "ЭКРАН",
        DisplayWindowMode.ExclusiveFullscreen => "ЭКСКЛЮЗИВ",
        _ => "ОКНО",
    };

    private static string StretchModeLabel(DisplayStretchMode mode) => mode switch
    {
        DisplayStretchMode.Viewport => "КАДР",
        DisplayStretchMode.Disabled => "1:1",
        _ => "UI",
    };

    private static string AspectLabel(DisplayStretchAspect aspect) => aspect switch
    {
        DisplayStretchAspect.Expand => "РАСШИРИТЬ",
        DisplayStretchAspect.KeepWidth => "ШИРИНА",
        DisplayStretchAspect.KeepHeight => "ВЫСОТА",
        DisplayStretchAspect.Ignore => "РАСТЯНУТЬ",
        _ => "ВПИСАТЬ",
    };

    private static string ScaleModeLabel(DisplayScaleMode mode) => mode switch
    {
        DisplayScaleMode.Stretch => "РАСТЯНУТЬ",
        DisplayScaleMode.Fit => "ВПИСАТЬ",
        DisplayScaleMode.Custom => "ВРУЧНУЮ",
        _ => "ПИКСЕЛЬ-ПЕРФЕКТ",
    };

    private static string AxisLabel(DisplayStretchAxis axis) => axis switch
    {
        DisplayStretchAxis.Width => "ОСЬ: ШИРИНА",
        DisplayStretchAxis.Height => "ОСЬ: ВЫСОТА",
        DisplayStretchAxis.Free => "БЕЗ ПРОПОРЦИЙ",
        _ => "ОСЬ: АВТО",
    };

    private static string ScaleModeHint(DisplayScaleMode mode) => mode switch
    {
        DisplayScaleMode.Stretch => "кадр заполняет окно целиком, без чёрных полей",
        DisplayScaleMode.Fit => "кадр вписан целиком, полосы по краям",
        DisplayScaleMode.Custom => "аспект и пиксели заданы вручную",
        _ => "целый масштаб 640×480 и чёрные поля",
    };
}
