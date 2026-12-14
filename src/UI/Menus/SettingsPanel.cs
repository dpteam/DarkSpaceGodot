using DarkSpace.UI.Overlays;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная панель настроек главного меню: вращение планеты, звёзды, PS1-эффект,
/// полноэкранный режим, перегенерация планеты и закрытие.
/// </summary>
/// <remarks>
/// <para>
/// Самодостаточная сцена <c>res://src/UI/Menus/SettingsPanel.tscn</c>: корень — этот
/// <see cref="PanelContainer"/> на весь экран (прозрачная подложка, перехватывает ввод),
/// внутри — затемнение <c>Dim</c>, центрирующая рамка <c>Center/Frame</c> 360×250
/// и колонка <c>Center/Frame/Content</c>. Стиль рамки создаётся в коде, чтобы не зависеть
/// от темы главного меню.
/// </para>
/// <para>
/// Подключение в родителе (например, <see cref="MainMenu"/>):
/// <code>
/// var settings = GD.Load&lt;PackedScene&gt;("res://src/UI/Menus/SettingsPanel.tscn")
///     .Instantiate&lt;SettingsPanel&gt;();
/// AddChild(settings);
/// settings.SpinToggled += on =&gt; _material.SetShaderParameter("spin_speed", on ? SpinSpeed : 0.0f);
/// settings.StarsToggled += on =&gt; _material.SetShaderParameter("star_amount", on ? 1.0f : 0.0f);
/// settings.RerollRequested += RefreshBackground;
/// settings.Closed += () =&gt; settingsButton.ButtonPressed = false;
/// settings.Open();
/// </code>
/// Панель обрабатывает Esc только пока видима и в этом случае тоже шлёт <see cref="ClosedEventHandler"/>.
/// </para>
/// </remarks>
public partial class SettingsPanel : PanelContainer
{
    private const string Ps1OverlayPath = "/root/Ps1Overlay";
    private const string HeadlessDisplayName = "headless";
    private const int PanelWidth = 360;
    private const int PanelHeight = 250;
    private const int BorderWidth = 1;
    private const int SideMargin = 14;
    private const int VerticalMargin = 10;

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

    /// <summary>Пользователь запросил другую планету для фона меню.</summary>
    [Signal]
    public delegate void RerollRequestedEventHandler();

    /// <summary>Панель закрыта пользователем (кнопка «Закрыть» или Esc).</summary>
    [Signal]
    public delegate void ClosedEventHandler();

    private PanelContainer _frame = null!;
    private CheckButton _spinToggle = null!;
    private CheckButton _starsToggle = null!;
    private CheckButton _ps1Toggle = null!;
    private CheckButton _fullscreenToggle = null!;
    private Button _rerollButton = null!;
    private Button _closeButton = null!;
    private Ps1Overlay? _ps1Overlay;
    private bool _fullscreenAvailable;

    private bool _spinEnabled = true;
    private bool _starsEnabled = true;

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

        _frame = GetNode<PanelContainer>("Center/Frame");
        _spinToggle = GetNode<CheckButton>("Center/Frame/Content/SpinToggle");
        _starsToggle = GetNode<CheckButton>("Center/Frame/Content/StarsToggle");
        _ps1Toggle = GetNode<CheckButton>("Center/Frame/Content/Ps1Toggle");
        _fullscreenToggle = GetNode<CheckButton>("Center/Frame/Content/FullscreenToggle");
        _rerollButton = GetNode<Button>("Center/Frame/Content/RerollButton");
        _closeButton = GetNode<Button>("Center/Frame/Content/CloseButton");

        ApplyPanelStyle();
        WireButtons();
        SetupPs1Row();
        SetupFullscreenRow();
        SyncTogglesFromSources();
    }

    /// <summary>
    /// Показывает панель и синхронизирует переключатели с текущим состоянием источников
    /// (без эмиссии сигналов). Родитель должен добавить панель в дерево до вызова.
    /// </summary>
    public void Open()
    {
        SyncTogglesFromSources();
        Visible = true;
    }

    /// <summary>
    /// Скрывает панель без эмиссии <see cref="ClosedEventHandler"/>.
    /// </summary>
    public void Close()
    {
        Visible = false;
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

    private void WireButtons()
    {
        _spinToggle.Toggled += OnSpinToggled;
        _starsToggle.Toggled += OnStarsToggled;
        _ps1Toggle.Toggled += OnPs1Toggled;
        _fullscreenToggle.Toggled += OnFullscreenToggled;
        _rerollButton.Pressed += OnRerollPressed;
        _closeButton.Pressed += Dismiss;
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

    private void SyncTogglesFromSources()
    {
        _spinToggle.SetPressedNoSignal(_spinEnabled);
        _starsToggle.SetPressedNoSignal(_starsEnabled);

        if (_ps1Overlay != null)
        {
            _ps1Toggle.SetPressedNoSignal(_ps1Overlay.EffectEnabled);
        }

        if (_fullscreenAvailable)
        {
            _fullscreenToggle.SetPressedNoSignal(IsFullscreenActive());
        }
    }

    private void Dismiss()
    {
        Close();
        EmitSignal(SignalName.Closed);
    }

    private void OnSpinToggled(bool pressed)
    {
        _spinEnabled = pressed;
        EmitSignal(SignalName.SpinToggled, pressed);
    }

    private void OnStarsToggled(bool pressed)
    {
        _starsEnabled = pressed;
        EmitSignal(SignalName.StarsToggled, pressed);
    }

    private void OnPs1Toggled(bool pressed)
    {
        if (_ps1Overlay != null)
        {
            _ps1Overlay.EffectEnabled = pressed;
        }
    }

    private void OnFullscreenToggled(bool pressed)
    {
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
        EmitSignal(SignalName.RerollRequested);
    }

    private static bool IsFullscreenActive()
    {
        DisplayServer.WindowMode mode = DisplayServer.WindowGetMode();
        return mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
    }
}
