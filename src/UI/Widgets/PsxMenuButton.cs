using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Кнопка меню в стиле PS1: акцентная рамка, курсор-стрелка при наведении/фокусе
/// и короткая анимация яркости.
/// </summary>
/// <remarks>
/// Внешние ассеты не используются: кнопка сама задаёт stylebox- и color-overrides на основе
/// <see cref="PsxMenuTheme"/> и акцентного цвета, поэтому выглядит одинаково как с темой
/// на корневом узле, так и без неё. Размер шрифта наследуется из темы или
/// <c>theme_override_font_sizes/font_size</c> сцены. Исходный текст захватывается в
/// <see cref="_Ready"/> и обновляется при входе в подсветку, поэтому кнопку можно задавать
/// в <c>.tscn</c> через <c>text</c>, <c>script</c>, <c>accent_color</c> и <c>is_primary</c>.
/// </remarks>
public partial class PsxMenuButton : Button
{
    private const string CaretGlyph = "▸ ";
    private const string FallbackCaretGlyph = "> ";
    private const long CaretGlyphCodePoint = 0x25B8;
    private const double HighlightTweenSeconds = 0.08;

    // Основная кнопка получает более заметную рамку в спокойном состоянии.
    private const float PrimaryIdleBorderAlpha = 0.6f;

    private static readonly Color IdleModulate = new(0.86f, 0.9f, 0.94f, 1.0f);
    private static readonly Color ActiveModulate = Colors.White;

    private Color _accentColor = PsxMenuTheme.Cyan;
    private bool _isPrimary;
    private string _baseText = string.Empty;
    private string _caret = CaretGlyph;
    private bool _isHovered;
    private bool _isFocused;
    private bool _isHighlighted;
    private Tween? _highlightTween;

    /// <summary>
    /// Акцентный цвет рамки и текста в фокусе/наведении. По умолчанию —
    /// <see cref="PsxMenuTheme.Cyan"/>. Не используется, если включён <see cref="IsPrimary"/>.
    /// </summary>
    [Export]
    public Color AccentColor
    {
        get => _accentColor;
        set
        {
            if (_accentColor == value)
            {
                return;
            }

            _accentColor = value;
            ApplyAccentStyles();
        }
    }

    /// <summary>
    /// Признак основной кнопки: при <see langword="true"/> акцентом всегда служит
    /// <see cref="PsxMenuTheme.Green"/> (рамка, курсор, текст в фокусе), независимо от
    /// <see cref="AccentColor"/>.
    /// </summary>
    [Export]
    public bool IsPrimary
    {
        get => _isPrimary;
        set
        {
            if (_isPrimary == value)
            {
                return;
            }

            _isPrimary = value;
            ApplyAccentStyles();
        }
    }

    private Color EffectiveAccent => _isPrimary ? PsxMenuTheme.Green : _accentColor;

    /// <inheritdoc />
    public override void _Ready()
    {
        _baseText = Text;

        // All включает и клавиатурную/геймпадную навигацию, и фокус по клику мышью.
        FocusMode = FocusModeEnum.All;

        // В стандартном шрифте Godot глиф «▸» может отсутствовать — тогда берём ASCII-стрелку.
        Font? font = GetThemeFont("font", "Button");
        _caret = font != null && font.HasChar(CaretGlyphCodePoint) ? CaretGlyph : FallbackCaretGlyph;

        FocusEntered += OnFocusEntered;
        FocusExited += OnFocusExited;
        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;

        ApplyAccentStyles();
        Modulate = IdleModulate;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        // BaseButton не шлёт сигналов при смене Disabled, но всегда перерисовывается, поэтому
        // синхронизируем подсветку здесь — без _Process и опроса каждый кадр.
        if (Disabled)
        {
            if (_isHighlighted)
            {
                RefreshHighlight(animate: false);
            }

            if (HasFocus())
            {
                // Отложенно: менять фокус прямо во время отрисовки небезопасно.
                CallDeferred(Control.MethodName.ReleaseFocus);
            }

            return;
        }

        // Кнопку включили обратно, пока курсор всё ещё над ней или на ней остался фокус.
        if (!_isHighlighted && (_isHovered || _isFocused))
        {
            RefreshHighlight(animate: false);
        }
    }

    /// <summary>
    /// Задаёт акцентный цвет кнопки. Для основной кнопки (<see cref="IsPrimary"/>)
    /// акцент остаётся зелёным.
    /// </summary>
    /// <param name="color">Новый акцентный цвет рамки и текста в фокусе/наведении.</param>
    public void SetAccent(Color color)
    {
        AccentColor = color;
    }

    private void OnFocusEntered()
    {
        _isFocused = true;
        RefreshHighlight();
    }

    private void OnFocusExited()
    {
        _isFocused = false;
        RefreshHighlight();
    }

    private void OnMouseEntered()
    {
        _isHovered = true;
        RefreshHighlight();
    }

    private void OnMouseExited()
    {
        _isHovered = false;
        RefreshHighlight();
    }

    private void RefreshHighlight(bool animate = true)
    {
        bool highlighted = !Disabled && (_isHovered || _isFocused);
        if (highlighted == _isHighlighted)
        {
            return;
        }

        _isHighlighted = highlighted;
        if (highlighted)
        {
            // Текст запоминаем в момент подсветки, чтобы подхватить актуальную локализацию.
            _baseText = Text;
            Text = _caret + _baseText;
        }
        else
        {
            Text = _baseText;
        }

        Color target = highlighted ? ActiveModulate : IdleModulate;
        if (animate)
        {
            AnimateModulate(target);
        }
        else
        {
            KillHighlightTween();
            Modulate = target;
        }
    }

    private void ApplyAccentStyles()
    {
        if (!IsNodeReady())
        {
            return;
        }

        Color accent = EffectiveAccent;
        Color hoverBg = PsxMenuTheme.PanelBg.Lerp(accent, PsxMenuTheme.ButtonHoverTint);
        float idleBorderAlpha = _isPrimary ? PrimaryIdleBorderAlpha : PsxMenuTheme.ButtonIdleBorderAlpha;

        StyleBoxFlat normal = PsxMenuTheme.CreateBox(
            PsxMenuTheme.WithAlpha(PsxMenuTheme.PanelBg, PsxMenuTheme.ButtonBgAlpha),
            PsxMenuTheme.WithAlpha(accent, idleBorderAlpha));
        StyleBoxFlat hover = PsxMenuTheme.CreateBox(
            PsxMenuTheme.WithAlpha(hoverBg, PsxMenuTheme.ButtonHoverBgAlpha),
            PsxMenuTheme.WithAlpha(accent, PsxMenuTheme.ButtonActiveBorderAlpha));
        StyleBoxFlat pressed = PsxMenuTheme.CreateBox(
            PsxMenuTheme.WithAlpha(PsxMenuTheme.PressedBg, PsxMenuTheme.ButtonPressedBgAlpha),
            PsxMenuTheme.Green);
        StyleBoxFlat focus = PsxMenuTheme.CreateBox(Colors.Transparent, accent, drawCenter: false);
        StyleBoxFlat disabled = PsxMenuTheme.CreateBox(
            PsxMenuTheme.WithAlpha(PsxMenuTheme.PanelBg, PsxMenuTheme.ButtonDisabledBgAlpha),
            PsxMenuTheme.DisabledBorder);

        AddThemeStyleboxOverride("normal", normal);
        AddThemeStyleboxOverride("hover", hover);
        AddThemeStyleboxOverride("pressed", pressed);
        AddThemeStyleboxOverride("hover_pressed", pressed);
        AddThemeStyleboxOverride("focus", focus);
        AddThemeStyleboxOverride("disabled", disabled);

        Color activeText = accent.Lerp(Colors.White, PsxMenuTheme.ActiveTextWhiten);
        AddThemeColorOverride("font_color", PsxMenuTheme.TextMain);
        AddThemeColorOverride("font_hover_color", activeText);
        AddThemeColorOverride("font_focus_color", activeText);
        AddThemeColorOverride("font_pressed_color", PsxMenuTheme.Green);
        AddThemeColorOverride("font_hover_pressed_color", PsxMenuTheme.Green);
        AddThemeColorOverride("font_disabled_color", PsxMenuTheme.TextDisabled);
    }

    private void AnimateModulate(Color target)
    {
        KillHighlightTween();

        Tween tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Quad);
        tween.SetEase(Tween.EaseType.Out);
        tween.TweenProperty(this, "modulate", target, HighlightTweenSeconds);

        _highlightTween = tween;
    }

    private void KillHighlightTween()
    {
        if (_highlightTween != null && _highlightTween.IsValid())
        {
            _highlightTween.Kill();
        }

        _highlightTween = null;
    }
}
