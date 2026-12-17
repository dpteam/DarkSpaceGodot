using System;
using System.Collections.Generic;
using DarkSpace.Core.Localization;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Автономная PS1-панель предпросмотра локализации (Phase 1): переключение языка,
/// образцы строк из <see cref="SampleLocalizationCatalog"/> и диагностика пропусков/вёрстки 640×480.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на базовом разрешении 640×480, без сцен и внешних
/// ассетов. Она намеренно не подключена к меню/игре: это витрина и ручной стенд для
/// <see cref="LocalizationService"/>, <see cref="LocalizationDiagnostics"/>,
/// <see cref="LocalizationTextFitter"/> и <see cref="PseudoLocalization"/>.
/// </para>
/// <para>
/// Управление: ←/→ или A/D — язык; 1–4 — прямой выбор RU/EN/LT/PL; ↑/↓ или W/S, колесо,
/// PageUp/PageDown, Home/End — прокрутка образцов; P — псевдолокализация; Esc/B, правый клик
/// или кнопка «Закрыть» (локализованная через <c>common.close</c>) — запрос закрытия.
/// Мышь и тач обрабатывают вкладки языка, переключатель PSEUDO, кнопку закрытия и
/// вертикальную прокрутку списка. Панель не меняет состояние мира и открывается на месте
/// через <see cref="UiPortalTransition"/> (без подмены сцены).
/// </para>
/// </remarks>
public partial class LocalizationPreviewPanel : Control, IUiHandTarget
{
    /// <summary>Пользователь запросил закрыть панель (Esc/B, правый клик, кнопка «Закрыть»).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelMargin = 12f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 12f;
    private const float TabsTopOffset = 58f;
    private const float TabHeight = 22f;
    private const float TabWidth = 52f;
    private const float TabGap = 6f;
    private const float PseudoGap = 16f;
    private const float PseudoWidth = 140f;
    private const float DiagFirstBaselineOffset = 94f;
    private const float DiagLineHeight = 13f;
    private const float DiagSeparatorOffset = 141f;
    private const float SamplesTopOffset = 146f;
    private const float RowHeight = 32f;
    private const float FooterLineFromBottom = 32f;
    private const float CloseButtonWidth = 118f;
    private const float CloseButtonHeight = 20f;
    private const float CloseButtonRightGap = 14f;
    private const float CloseButtonBottomGap = 8f;
    private const float ScrollBarWidth = 2f;
    private const float ScrollBarInset = 7f;
    private const float ScrollBarMinThumb = 12f;
    private const float TouchHitGrow = 6f;
    private const float SampleTextRightPadding = 10f;
    private const int SampleCount = 2;

    private const int HeaderTitleFont = 17;
    private const int HeaderSubtitleFont = 9;
    private const int TabFont = 10;
    private const int DiagFont = 9;
    private const int KeyFont = 8;
    private const int ValueFont = 10;
    private const int HintsFont = 8;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.18f);
    private static readonly Color TabSelectedColor = new(0f, 0.9f, 0.9f, 0.14f);
    private static readonly Color TabHoverColor = new(0f, 0.9f, 0.9f, 0.06f);
    private static readonly Color FieldBorder = new(0f, 0.9f, 0.9f, 0.32f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color WarningColor = new(1f, 0.62f, 0.45f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color ScrollTrackColor = new(0f, 0.9f, 0.9f, 0.18f);
    private static readonly Color ScrollThumbColor = new(0.49f, 0.99f, 0f, 0.85f);

    private readonly LocalizationService _service = new(SampleLocalizationCatalog.Create());
    private readonly List<string> _sampleKeys = new();
    private readonly int[] _glyphCounts = new int[4];
    private LocalizationAuditReport? _audit;
    private bool _initialized;
    private bool _open;
    private int _scrollRow;
    private int _hoverTab = -1;
    private bool _pseudoHover;
    private bool _closeHover;
    private int _touchIndex = -1;
    private float _touchStartY;
    private int _touchStartRow;
    private bool _touchScrollArea;

    /// <summary>
    /// Открыта ли панель логически (сразу после <see cref="Open"/>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться <see langword="true"/>).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Текущий язык предпросмотра.</summary>
    public GameLanguage Language => _service.Language;

    /// <summary>Включена ли псевдолокализация образцов.</summary>
    public bool PseudoLocalized => _service.PseudoLocalized;

    /// <summary>Сервис локализации, используемый панелью (для QA и ручных проверок).</summary>
    public LocalizationService Service
    {
        get
        {
            EnsureInitialized();
            return _service;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        EnsureInitialized();
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_hoverTab >= 0 || _pseudoHover || _closeHover)
            {
                _hoverTab = -1;
                _pseudoHover = false;
                _closeHover = false;
                QueueRedraw();
            }
        };

        if (!_open)
        {
            Visible = false;
        }
    }

    /// <summary>Открывает панель на месте (через портальный переход) и сбрасывает прокрутку.</summary>
    public void Open()
    {
        EnsureInitialized();
        _open = true;
        _scrollRow = 0;
        _hoverTab = -1;
        _pseudoHover = false;
        _closeHover = false;
        _touchIndex = -1;
        _touchScrollArea = false;
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
        });
    }

    /// <summary>Закрывает панель с портальным переходом; сигнал <see cref="CloseRequested"/> не эмитится.</summary>
    public void Close()
    {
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
        _touchIndex = -1;
        _touchScrollArea = false;
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            QueueRedraw();
        });
    }

    /// <summary>Переключает язык предпросмотра.</summary>
    /// <param name="language">Новый язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public void SetLanguage(GameLanguage language)
    {
        EnsureInitialized();
        _service.SetLanguage(language);
        _scrollRow = Math.Clamp(_scrollRow, 0, GetMaxScrollRow());
        QueueRedraw();
    }

    /// <summary>Включает или выключает псевдолокализацию образцов.</summary>
    public void TogglePseudoLocalization()
    {
        EnsureInitialized();
        _service.SetPseudoLocalized(!_service.PseudoLocalized);
        QueueRedraw();
    }

    /// <summary>Прокручивает список образцов на заданное число строк (отрицательное — вверх).</summary>
    /// <param name="rows">Число строк прокрутки.</param>
    public void ScrollBy(int rows)
    {
        EnsureInitialized();
        int next = Math.Clamp(_scrollRow + rows, 0, GetMaxScrollRow());
        if (next == _scrollRow)
        {
            return;
        }

        _scrollRow = next;
        QueueRedraw();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        EnsureInitialized();
        if (!_open || !Visible)
        {
            return false;
        }

        Rect2 panel = GetPanelRect();
        return FindTabAt(panel, localPosition, touch: false) >= 0
            || IsPseudoButtonAt(panel, localPosition, touch: false)
            || IsCloseButtonAt(panel, localPosition, touch: false);
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        EnsureInitialized();
        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            HandleTouch(@event);
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            HandleKey(key);
            return;
        }

        if (@event is InputEventKey echoKey && echoKey.Echo)
        {
            // Эхо удерживаемой клавиши не должно крутить список бесконечно.
            if (echoKey.Keycode is Key.Left or Key.Right or Key.Up or Key.Down or Key.A or Key.D
                or Key.W or Key.S or Key.P or Key.Escape or Key.B or Key.Key1 or Key.Key2 or Key.Key3
                or Key.Key4 or Key.Pageup or Key.Pagedown or Key.Home or Key.End)
            {
                GetViewport().SetInputAsHandled();
            }
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            UpdateHover(motion.Position);
            return;
        }

        if (@event is not InputEventMouseButton mouse || !mouse.Pressed)
        {
            return;
        }

        if (mouse.ButtonIndex == MouseButton.WheelUp)
        {
            ScrollBy(-1);
            AcceptEvent();
            return;
        }

        if (mouse.ButtonIndex == MouseButton.WheelDown)
        {
            ScrollBy(1);
            AcceptEvent();
            return;
        }

        if (mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
            return;
        }

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        Rect2 panel = GetPanelRect();
        int tab = FindTabAt(panel, mouse.Position, touch: false);
        if (tab >= 0)
        {
            SetLanguage(LocalizationLanguages.All[tab]);
            AcceptEvent();
            return;
        }

        if (IsPseudoButtonAt(panel, mouse.Position, touch: false))
        {
            TogglePseudoLocalization();
            AcceptEvent();
            return;
        }

        if (IsCloseButtonAt(panel, mouse.Position, touch: false))
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        EnsureInitialized();
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(LocalizationTextLayout.ScreenWidth, LocalizationTextLayout.ScreenHeight);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), BackdropColor);
        Rect2 panel = GetPanelRect();
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            InnerBorderColor,
            false,
            1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, panel);
        DrawTabs(font, panel);
        DrawDiagnostics(font, panel);
        DrawSamples(font, panel);
        DrawFooter(font, panel);
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _audit = LocalizationDiagnostics.Audit(_service.Catalog);
        _sampleKeys.Clear();
        _sampleKeys.AddRange(_service.Catalog.Keys);
        for (int i = 0; i < LocalizationLanguages.All.Count; i++)
        {
            _glyphCounts[i] = LocalizationGlyphs.GetRequiredCodepoints(LocalizationLanguages.All[i]).Count;
        }

        _initialized = true;
    }

    private void HandleKey(InputEventKey key)
    {
        switch (key.Keycode)
        {
            case Key.Escape:
            case Key.B:
                EmitSignal(SignalName.CloseRequested);
                break;
            case Key.Left:
            case Key.A:
                CycleLanguage(-1);
                break;
            case Key.Right:
            case Key.D:
                CycleLanguage(1);
                break;
            case Key.Key1:
            case Key.Kp1:
                SetLanguage(GameLanguage.Ru);
                break;
            case Key.Key2:
            case Key.Kp2:
                SetLanguage(GameLanguage.En);
                break;
            case Key.Key3:
            case Key.Kp3:
                SetLanguage(GameLanguage.Lt);
                break;
            case Key.Key4:
            case Key.Kp4:
                SetLanguage(GameLanguage.Pl);
                break;
            case Key.Up:
            case Key.W:
                ScrollBy(-1);
                break;
            case Key.Down:
            case Key.S:
                ScrollBy(1);
                break;
            case Key.Pageup:
                ScrollBy(-GetVisibleRowCount());
                break;
            case Key.Pagedown:
                ScrollBy(GetVisibleRowCount());
                break;
            case Key.Home:
                ScrollBy(-GetMaxScrollRow());
                break;
            case Key.End:
                ScrollBy(GetMaxScrollRow());
                break;
            case Key.P:
                TogglePseudoLocalization();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    private void HandleTouch(InputEvent @event)
    {
        Rect2 panel = GetPanelRect();
        if (@event is InputEventScreenTouch touch)
        {
            if (!touch.Pressed)
            {
                if (touch.Index == _touchIndex)
                {
                    _touchIndex = -1;
                    _touchScrollArea = false;
                }

                return;
            }

            Vector2 local = PointerGestureTracker.ToLocal(this, touch.Position);
            int tab = FindTabAt(panel, local, touch: true);
            if (tab >= 0)
            {
                SetLanguage(LocalizationLanguages.All[tab]);
                _touchIndex = -1;
                GetViewport().SetInputAsHandled();
                return;
            }

            if (IsPseudoButtonAt(panel, local, touch: true))
            {
                TogglePseudoLocalization();
                _touchIndex = -1;
                GetViewport().SetInputAsHandled();
                return;
            }

            if (IsCloseButtonAt(panel, local, touch: true))
            {
                _touchIndex = -1;
                GetViewport().SetInputAsHandled();
                EmitSignal(SignalName.CloseRequested);
                return;
            }

            if (GetSamplesArea(panel).Grow(TouchHitGrow).HasPoint(local))
            {
                _touchIndex = touch.Index;
                _touchStartY = local.Y;
                _touchStartRow = _scrollRow;
                _touchScrollArea = true;
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (@event is InputEventScreenDrag drag && _touchScrollArea && drag.Index == _touchIndex)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, drag.Position);
            int deltaRows = (int)((_touchStartY - local.Y) / RowHeight);
            int target = Math.Clamp(_touchStartRow + deltaRows, 0, GetMaxScrollRow());
            if (target != _scrollRow)
            {
                _scrollRow = target;
                QueueRedraw();
            }

            GetViewport().SetInputAsHandled();
        }
    }

    private void CycleLanguage(int delta)
    {
        int count = LocalizationLanguages.All.Count;
        int current = (int)_service.Language;
        int next = ((current + delta) % count + count) % count;
        SetLanguage((GameLanguage)next);
    }

    private void UpdateHover(Vector2 local)
    {
        Rect2 panel = GetPanelRect();
        int nextTab = FindTabAt(panel, local, touch: false);
        bool nextPseudo = IsPseudoButtonAt(panel, local, touch: false);
        bool nextClose = IsCloseButtonAt(panel, local, touch: false);
        if (nextTab == _hoverTab && nextPseudo == _pseudoHover && nextClose == _closeHover)
        {
            return;
        }

        _hoverTab = nextTab;
        _pseudoHover = nextPseudo;
        _closeHover = nextClose;
        QueueRedraw();
    }

    private Rect2 GetPanelRect()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(LocalizationTextLayout.ScreenWidth, LocalizationTextLayout.ScreenHeight);
        }

        return new Rect2(
            PanelMargin,
            PanelMargin,
            Math.Max(0f, viewport.X - (PanelMargin * 2f)),
            Math.Max(0f, viewport.Y - (PanelMargin * 2f)));
    }

    private static Rect2 GetTabRect(Rect2 panel, int index)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float top = panel.Position.Y + TabsTopOffset;
        return new Rect2(left + (index * (TabWidth + TabGap)), top, TabWidth, TabHeight);
    }

    private static Rect2 GetPseudoRect(Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float top = panel.Position.Y + TabsTopOffset;
        float x = left + (4f * TabWidth) + (3f * TabGap) + PseudoGap;
        return new Rect2(x, top, PseudoWidth, TabHeight);
    }

    private static Rect2 GetCloseButtonRect(Rect2 panel)
    {
        return new Rect2(
            panel.Position.X + panel.Size.X - HeaderPaddingX - CloseButtonRightGap - CloseButtonWidth,
            panel.Position.Y + panel.Size.Y - CloseButtonBottomGap - CloseButtonHeight,
            CloseButtonWidth,
            CloseButtonHeight);
    }

    private static Rect2 GetSamplesArea(Rect2 panel)
    {
        float top = panel.Position.Y + SamplesTopOffset;
        float bottom = panel.Position.Y + panel.Size.Y - FooterLineFromBottom - 4f;
        return new Rect2(
            panel.Position.X + HeaderPaddingX,
            top,
            Math.Max(1f, panel.Size.X - (HeaderPaddingX * 2f)),
            Math.Max(1f, bottom - top));
    }

    private int GetVisibleRowCount()
    {
        Rect2 area = GetSamplesArea(GetPanelRect());
        return Math.Max(1, (int)MathF.Floor(area.Size.Y / RowHeight));
    }

    private int GetMaxScrollRow() => Math.Max(0, _sampleKeys.Count - GetVisibleRowCount());

    private static int FindTabAt(Rect2 panel, Vector2 local, bool touch)
    {
        for (int i = 0; i < LocalizationLanguages.All.Count; i++)
        {
            Rect2 rect = GetTabRect(panel, i);
            if ((touch ? rect.Grow(TouchHitGrow) : rect).HasPoint(local))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsPseudoButtonAt(Rect2 panel, Vector2 local, bool touch)
    {
        Rect2 rect = GetPseudoRect(panel);
        return (touch ? rect.Grow(TouchHitGrow) : rect).HasPoint(local);
    }

    private static bool IsCloseButtonAt(Rect2 panel, Vector2 local, bool touch)
    {
        Rect2 rect = GetCloseButtonRect(panel);
        return (touch ? rect.Grow(TouchHitGrow) : rect).HasPoint(local);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 25f),
            "LOCALIZATION PREVIEW",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 42f),
            "Phase 1 sandbox: RU / EN / LT / PL - fallback, plurals, formatting, 640x480 fit",
            HorizontalAlignment.Left,
            right - left,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 50f),
            new Vector2(right, panel.Position.Y + 50f),
            HeaderLineColor,
            1f);
    }

    private void DrawTabs(Font font, Rect2 panel)
    {
        for (int i = 0; i < LocalizationLanguages.All.Count; i++)
        {
            GameLanguage language = LocalizationLanguages.All[i];
            Rect2 rect = GetTabRect(panel, i);
            bool active = language == _service.Language;
            bool hover = i == _hoverTab;
            DrawRect(rect, active ? TabSelectedColor : hover ? TabHoverColor : ButtonBackground);
            DrawRect(
                rect,
                active ? PsxMenuTheme.Green : hover ? PsxMenuTheme.Cyan : FieldBorder,
                false,
                active ? 2f : 1f);
            string code = LocalizationLanguages.GetCode(language).ToUpperInvariant();
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 15f),
                code,
                HorizontalAlignment.Center,
                rect.Size.X,
                TabFont,
                active ? PsxMenuTheme.Green : PsxMenuTheme.TextMain);
        }

        Rect2 pseudo = GetPseudoRect(panel);
        DrawRect(pseudo, _pseudoHover ? TabHoverColor : ButtonBackground);
        DrawRect(pseudo, _service.PseudoLocalized ? Yellow : FieldBorder, false, 1f);
        DrawString(
            font,
            new Vector2(pseudo.Position.X, pseudo.Position.Y + 15f),
            _service.PseudoLocalized ? "PSEUDO: ON" : "PSEUDO: OFF",
            HorizontalAlignment.Center,
            pseudo.Size.X,
            TabFont,
            _service.PseudoLocalized ? Yellow : PsxMenuTheme.TextDim);
    }

    private void DrawDiagnostics(Font font, Rect2 panel)
    {
        LocalizationAuditReport audit = _audit!;
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float width = Math.Max(1f, right - left);
        LocalizationLanguageInfo info = LocalizationLanguages.GetInfo(_service.Language);
        string line1 = $"Language: {info.NativeName} ({info.Code})   Keys: {_service.Catalog.Count}"
            + $"   Samples: {_sampleKeys.Count}";
        string line2 = $"Missing translations: {audit.MissingCount}"
            + $"   Runtime misses: {_service.MissingKeys.Count}"
            + $"   Fit issues: {audit.LayoutIssueCount}";
        string line3 = $"Required glyphs: RU {_glyphCounts[0]}  EN {_glyphCounts[1]}"
            + $"  LT {_glyphCounts[2]}  PL {_glyphCounts[3]}   Pseudo: {(_service.PseudoLocalized ? "ON" : "OFF")}";
        string line4 = BuildDiagnosticsLine(audit);
        Color line4Color = audit.IsClean && _service.MissingKeys.Count == 0 ? PsxMenuTheme.Green : WarningColor;

        DrawClipped(font, new Vector2(left, panel.Position.Y + DiagFirstBaselineOffset), line1, width, DiagFont,
            PsxMenuTheme.TextDim);
        DrawClipped(font, new Vector2(left, panel.Position.Y + DiagFirstBaselineOffset + DiagLineHeight), line2,
            width, DiagFont, PsxMenuTheme.TextDim);
        DrawClipped(font, new Vector2(left, panel.Position.Y + DiagFirstBaselineOffset + (DiagLineHeight * 2f)),
            line3, width, DiagFont, PsxMenuTheme.TextDim);
        DrawClipped(font, new Vector2(left, panel.Position.Y + DiagFirstBaselineOffset + (DiagLineHeight * 3f)),
            line4, width, DiagFont, line4Color);
        DrawLine(
            new Vector2(left, panel.Position.Y + DiagSeparatorOffset),
            new Vector2(right, panel.Position.Y + DiagSeparatorOffset),
            DividerColor,
            1f);
    }

    private string BuildDiagnosticsLine(LocalizationAuditReport audit)
    {
        if (audit.MissingCount > 0)
        {
            MissingTranslation first = audit.MissingTranslations[0];
            return $"Diagnostics: missing {LocalizationLanguages.GetCode(first.Language)} '{first.Key}'"
                + $" (+{audit.MissingCount - 1} more)";
        }

        if (audit.LayoutIssueCount > 0)
        {
            LocalizationLayoutIssue first = audit.LayoutIssues[0];
            return $"Diagnostics: fit {LocalizationLanguages.GetCode(first.Language)} '{first.Key}'"
                + $" [{first.Reason}] (+{audit.LayoutIssueCount - 1} more)";
        }

        IReadOnlyList<MissingKeyRecord> runtime = _service.GetMissingKeys();
        if (runtime.Count > 0)
        {
            MissingKeyRecord first = runtime[0];
            return $"Diagnostics: runtime miss [{LocalizationLanguages.GetCode(first.Language)}]"
                + $" '{first.Key}' (+{runtime.Count - 1} more)";
        }

        return "Diagnostics: OK - 0 missing keys, 0 fit issues in 640x480 budgets";
    }

    private void DrawSamples(Font font, Rect2 panel)
    {
        Rect2 area = GetSamplesArea(panel);
        int visibleRows = GetVisibleRowCount();
        int maxScroll = Math.Max(0, _sampleKeys.Count - visibleRows);
        _scrollRow = Math.Clamp(_scrollRow, 0, maxScroll);
        float textWidth = Math.Max(1f, area.Size.X - ScrollBarInset - SampleTextRightPadding);
        float dividerRight = area.Position.X + area.Size.X - ScrollBarInset;
        var singleLine = new LocalizationTextFitOptions(textWidth, ValueFont, MaxLines: 1, AllowWordWrap: false);

        for (int row = 0; row < visibleRows; row++)
        {
            int index = _scrollRow + row;
            if (index >= _sampleKeys.Count)
            {
                break;
            }

            string key = _sampleKeys[index];
            bool plural = _service.Catalog.GetEntry(key) is { IsPlural: true };
            float y = area.Position.Y + (row * RowHeight);
            if (row > 0)
            {
                DrawLine(
                    new Vector2(area.Position.X, y),
                    new Vector2(dividerRight, y),
                    DividerColor,
                    1f);
            }

            string label = plural ? key + "  [plural]" : key;
            DrawClipped(font, new Vector2(area.Position.X, y + 11f), label, textWidth, KeyFont,
                PsxMenuTheme.Cyan);

            string value = plural ? _service.GetPlural(key, SampleCount) : _service.Get(key);
            LocalizationTextFitResult fit = LocalizationTextFitter.Fit(value, singleLine);
            DrawString(
                font,
                new Vector2(area.Position.X, y + 26f),
                fit.FittedText,
                HorizontalAlignment.Left,
                -1f,
                ValueFont,
                fit.Fits ? PsxMenuTheme.TextMain : WarningColor);
        }

        DrawScrollBar(area, visibleRows, maxScroll);
    }

    private void DrawScrollBar(Rect2 area, int visibleRows, int maxScroll)
    {
        if (maxScroll <= 0 || _sampleKeys.Count == 0)
        {
            return;
        }

        float x = area.Position.X + area.Size.X - ScrollBarInset;
        float trackTop = area.Position.Y;
        float trackHeight = area.Size.Y;
        DrawRect(new Rect2(x, trackTop, ScrollBarWidth, trackHeight), ScrollTrackColor);
        float thumbHeight = Math.Max(ScrollBarMinThumb, trackHeight * visibleRows / _sampleKeys.Count);
        float travel = Math.Max(0f, trackHeight - thumbHeight);
        float thumbOffset = maxScroll > 0 ? travel * _scrollRow / maxScroll : 0f;
        DrawRect(new Rect2(x, trackTop + thumbOffset, ScrollBarWidth, thumbHeight), ScrollThumbColor);
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float lineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(new Vector2(left, lineY), new Vector2(right, lineY), FooterLineColor, 1f);

        Rect2 closeButton = GetCloseButtonRect(panel);
        float hintsWidth = Math.Max(1f, closeButton.Position.X - left - 8f);
        string hints = "Left/Right or 1-4: language   Up/Down or wheel: scroll   P: pseudo   Esc/B: close";
        DrawClipped(font, new Vector2(left, panel.Position.Y + panel.Size.Y - 16f), hints, hintsWidth,
            HintsFont, PsxMenuTheme.TextDim);

        DrawRect(closeButton, _closeHover ? TabHoverColor : ButtonBackground);
        DrawRect(closeButton, _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan, false, _closeHover ? 2f : 1f);
        string closeLabel = _service.Get("common.close");
        DrawString(
            font,
            new Vector2(closeButton.Position.X, closeButton.Position.Y + 14f),
            closeLabel,
            HorizontalAlignment.Center,
            closeButton.Size.X,
            TabFont,
            _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.TextMain);
    }

    private void DrawClipped(Font font, Vector2 position, string text, float maxWidth, int fontSize, Color color)
    {
        if (maxWidth <= 1f)
        {
            return;
        }

        LocalizationTextFitResult fit = LocalizationTextFitter.Fit(
            text,
            new LocalizationTextFitOptions(maxWidth, fontSize, MaxLines: 1, AllowWordWrap: false));
        if (fit.FittedText.Length == 0)
        {
            return;
        }

        DrawString(
            font,
            position,
            fit.FittedText,
            HorizontalAlignment.Left,
            -1f,
            fontSize,
            color);
    }
}
