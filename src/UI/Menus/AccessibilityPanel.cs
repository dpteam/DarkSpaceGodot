using System;
using DarkSpace.Audio;
using DarkSpace.Core.Accessibility;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Автономная PS1-панель «Доступность» (Phase 1): превью палитры для дальтонизма/высокого
/// контраста, образец текста и субтитров и переключатели профиля доступности.
/// </summary>
/// <remarks>
/// <para>
/// Вся графика рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на 640×480, без внешних ассетов, сцен и автозагрузок.
/// Панель самодостаточна и пока не подключена к <c>SettingsStore</c>/меню: она владеет своим
/// <see cref="AccessibilityProfile"/>, меняет его и поднимает <see cref="ProfileChanged"/>, чтобы
/// будущий хост мог сохранить профиль. Раскладка и кегли берутся из <see cref="AccessibilityLayout"/>.
/// </para>
/// <para>
/// Управление: ↑/↓ или W/S (D-pad/стик) — выбор строки; ←/→ или A/D — изменение значения;
/// Enter/Space/A — переключить/следующее значение; Esc/B, правый клик, кнопка «ЗАКРЫТЬ» — назад.
/// Мышь: клик по строке или кнопке, колесо — прокрутка списка. Тач: тап — выбор/активация,
/// долгий тап — назад. Строки прокручиваются, выбранная строка всегда остаётся видимой.
/// </para>
/// </remarks>
public partial class AccessibilityPanel : Control, IUiHandTarget
{
    /// <summary>Пользователь запросил закрыть панель (Esc/B, правый клик, кнопка «ЗАКРЫТЬ»).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    /// <summary>Профиль доступности изменён действием пользователя (для будущего сохранения хостом).</summary>
    [Signal]
    public delegate void ProfileChangedEventHandler();

    private enum RowKind
    {
        Choice,
        Toggle,
    }

    private enum RowId
    {
        ColorVision,
        TextScale,
        Subtitles,
        SubtitleSize,
        SubtitleBackground,
        SubtitleContrast,
        ReduceScreenShake,
        ReduceFlash,
        ReduceMotion,
        PromptStyle,
        Autoplay,
        AudioCues,
        InputSensitivity,
    }

    private readonly record struct RowSpec(RowId Id, string Title, RowKind Kind);

    private readonly record struct PanelGeometry(
        AccessibilityLayoutMetrics Metrics,
        Rect2 Panel,
        Rect2 Content,
        Rect2 Footer,
        Rect2 RowsArea,
        Rect2 CloseButton,
        int VisibleRows);

    // Порядок строк — стабильный порядок обхода в UI.
    private static readonly RowSpec[] Rows =
    {
        new(RowId.ColorVision, "Цветовосприятие", RowKind.Choice),
        new(RowId.TextScale, "Масштаб текста", RowKind.Choice),
        new(RowId.Subtitles, "Субтитры", RowKind.Toggle),
        new(RowId.SubtitleSize, "Размер субтитров", RowKind.Choice),
        new(RowId.SubtitleBackground, "Фон субтитров", RowKind.Choice),
        new(RowId.SubtitleContrast, "Контраст субтитров", RowKind.Choice),
        new(RowId.ReduceScreenShake, "Меньше тряски экрана", RowKind.Toggle),
        new(RowId.ReduceFlash, "Меньше вспышек", RowKind.Toggle),
        new(RowId.ReduceMotion, "Меньше движения", RowKind.Toggle),
        new(RowId.PromptStyle, "Подсказки действий", RowKind.Choice),
        new(RowId.Autoplay, "Автозапуск", RowKind.Toggle),
        new(RowId.AudioCues, "Звуковые подсказки", RowKind.Toggle),
        new(RowId.InputSensitivity, "Чувствительность ввода", RowKind.Choice),
    };

    private const float PanelMargin = AccessibilityLayout.OuterMargin;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ValueBoxWidth = 190f;
    private const float ValueBoxInset = 4f;
    private const float RowTitleInset = 10f;
    private const float RowGap = 2f;
    private const float SwatchGap = 4f;
    private const float SwatchMinHeight = 18f;
    private const float SwatchExtraHeight = 6f;
    private const float PaletteLabelGap = 4f;
    private const float PreviewGap = 6f;
    private const float SubtitleSamplePadding = 6f;
    private const float CloseButtonWidth = 118f;
    private const float CloseButtonHeight = 20f;
    private const float CloseButtonRightGap = 14f;
    private const float CloseButtonBottomGap = 8f;
    private const float ScrollTrackOffsetX = 4f;
    private const float ScrollTrackWidth = 2f;
    private const float ScrollThumbMinHeight = 12f;
    private const float HintRightGap = 10f;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color RowSelectedColor = new(0f, 0.9f, 0.9f, 0.12f);
    private static readonly Color RowHoverColor = new(0f, 0.9f, 0.9f, 0.06f);
    private static readonly Color FieldBackground = new(0.03f, 0.05f, 0.08f, 0.85f);
    private static readonly Color FieldBorder = new(0f, 0.9f, 0.9f, 0.32f);
    private static readonly Color CellSelectedBorder = new(0.49f, 0.99f, 0f, 0.85f);
    private static readonly Color SwatchBorder = new(0f, 0.9f, 0.9f, 0.45f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color ScrollTrackColor = new(0f, 0.9f, 0.9f, 0.18f);
    private static readonly Color SubtitleBacking = new(0.01f, 0.015f, 0.03f);
    private static readonly Color SubtitleDisabledBackground = new(0f, 0f, 0f, 0.3f);
    private static readonly RgbColor SubtitleSampleBase = RgbColor.FromBytes(205, 214, 230);

    private readonly PointerGestureTracker _touch = new();
    private AccessibilityProfile _profile = new();
    private bool _open;
    private int _selectedRow;
    private int _scrollOffset;
    private int _hoverRow = -1;
    private bool _closeHover;
    private ulong _openedFrame;

    /// <summary>Открыта ли панель логически (после <see cref="Open"/> и до <see cref="Close"/>).</summary>
    public bool IsOpen => _open;

    /// <summary>Живой профиль доступности, которым управляет панель (только для чтения/будущего хоста).</summary>
    public AccessibilityProfile Profile => _profile;

    /// <summary>Индекс выбранной строки (для QA и тестов).</summary>
    public int SelectedRow => _selectedRow;

    /// <summary>Индекс первой видимой строки списка (прокрутка).</summary>
    public int ScrollOffset => _scrollOffset;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_closeHover || _hoverRow >= 0)
            {
                _closeHover = false;
                _hoverRow = -1;
                QueueRedraw();
            }
        };
    }

    /// <summary>Открывает панель, сбрасывает выбор/прокрутку и запрашивает перерисовку.</summary>
    public void Open()
    {
        _open = true;
        Visible = true;
        _selectedRow = 0;
        _scrollOffset = 0;
        _hoverRow = -1;
        _closeHover = false;
        _openedFrame = Engine.GetProcessFrames();
        _touch.Reset();
        QueueRedraw();
    }

    /// <summary>Закрывает панель (сигнал <see cref="CloseRequested"/> не эмитится).</summary>
    public void Close()
    {
        _open = false;
        _touch.Reset();
        _hoverRow = -1;
        _closeHover = false;
        Visible = false;
        QueueRedraw();
    }

    /// <summary>Мгновенно скрывает панель (аналог <see cref="Close"/> без перехода; для закрытия родителем).</summary>
    public void CloseImmediate() => Close();

    /// <summary>Загружает копию профиля (нормализуется) и перерисовывает панель; сигнал не эмитится.</summary>
    /// <param name="profile">Профиль-источник.</param>
    /// <exception cref="ArgumentNullException"><paramref name="profile"/> равен <see langword="null"/>.</exception>
    public void LoadProfile(AccessibilityProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile.Clone();
        _profile.Normalize();
        _selectedRow = Math.Clamp(_selectedRow, 0, Rows.Length - 1);
        QueueRedraw();
    }

    /// <summary>Сбрасывает профиль панели к значениям по умолчанию и поднимает <see cref="ProfileChanged"/>.</summary>
    public void ResetToDefaults()
    {
        _profile.ResetToDefaults();
        EmitSignal(SignalName.ProfileChanged);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            RequestClose();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            HandleTouch(@event);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion))
        {
            return;
        }

        // Событие, которым была нажата кнопка открытия, не должно сразу срабатывать в панели.
        if (Engine.GetProcessFrames() != _openedFrame && @event is not InputEventJoypadMotion)
        {
            HandleActionInput(@event);
        }

        GetViewport().SetInputAsHandled();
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

        if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            MoveRow(mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            AcceptEvent();
            return;
        }

        if (mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            RequestClose();
            return;
        }

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        AcceptEvent();
        if (IsOnCloseButton(mouse.Position, touch: false))
        {
            RequestClose();
            return;
        }

        if (HitTestRow(mouse.Position, out int row))
        {
            _selectedRow = row;
            ActivateSelected(1);
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        return IsOnCloseButton(localPosition, touch: false) || HitTestRow(localPosition, out _);
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(AccessibilityLayout.DesignWidth, AccessibilityLayout.DesignHeight);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), BackdropColor);
        PanelGeometry geometry = ComputeGeometry();
        if (geometry.Panel.Size.X < 1f || geometry.Panel.Size.Y < 1f)
        {
            return;
        }

        Rect2 panel = geometry.Panel;
        DrawRect(panel, PanelBackground);
        DrawRect(panel, Tint(PsxMenuTheme.Green), false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            Tint(InnerBorderColor),
            false,
            1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, geometry);
        DrawPreview(font, geometry);
        DrawRows(font, geometry);
        DrawFooter(font, geometry);
    }

    private PanelGeometry ComputeGeometry()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(AccessibilityLayout.DesignWidth, AccessibilityLayout.DesignHeight);
        }

        float layoutWidth = MathF.Max(1f, size.X - (PanelMargin * 2f));
        float layoutHeight = MathF.Max(1f, size.Y - (PanelMargin * 2f));
        AccessibilityLayoutMetrics metrics = AccessibilityLayout.Compute(_profile, layoutWidth, layoutHeight);
        var panel = new Rect2(PanelMargin, PanelMargin, metrics.ViewportWidth, metrics.ViewportHeight);
        Vector2 origin = panel.Position;
        Rect2 content = OffsetRect(metrics.ContentBounds, origin);
        Rect2 footer = OffsetRect(metrics.FooterBounds, origin);

        float previewHeight = PreviewHeight(metrics);
        float rowsTop = content.Position.Y + previewHeight + AccessibilityLayout.SectionGap;
        float rowsBottom = footer.Position.Y - AccessibilityLayout.SectionGap;
        var rowsArea = new Rect2(
            content.Position.X,
            rowsTop,
            content.Size.X,
            MathF.Max(0f, rowsBottom - rowsTop));
        int visibleRows = metrics.RowHeight > 0f
            ? Math.Min(Rows.Length, Math.Max(0, (int)MathF.Floor(rowsArea.Size.Y / metrics.RowHeight)))
            : 0;
        var closeButton = new Rect2(
            panel.Position.X + panel.Size.X - CloseButtonWidth - CloseButtonRightGap,
            panel.Position.Y + panel.Size.Y - CloseButtonHeight - CloseButtonBottomGap,
            CloseButtonWidth,
            CloseButtonHeight);

        return new PanelGeometry(metrics, panel, content, footer, rowsArea, closeButton, visibleRows);
    }

    private static float PreviewHeight(in AccessibilityLayoutMetrics metrics)
        => metrics.SmallFontSize
            + PaletteLabelGap
            + SwatchHeight(metrics)
            + PreviewGap
            + metrics.LineHeight
            + PreviewGap
            + SubtitleSampleHeight(metrics);

    private static float SwatchHeight(in AccessibilityLayoutMetrics metrics)
        => MathF.Max(SwatchMinHeight, metrics.LineHeight + SwatchExtraHeight);

    private static float SubtitleSampleHeight(in AccessibilityLayoutMetrics metrics)
        => MathF.Ceiling(metrics.SubtitleFontSize * AccessibilityLayout.SubtitleLineHeightFactor)
            + (SubtitleSamplePadding * 2f);

    private static Rect2 OffsetRect(UiRect rect, Vector2 origin)
        => new(rect.X + origin.X, rect.Y + origin.Y, rect.Width, rect.Height);

    private static RgbColor ToRgb(Color color) => new(color.R, color.G, color.B);

    private static Color ToColor(RgbColor color, float alpha = 1f)
        => new(color.Clamped().R, color.Clamped().G, color.Clamped().B, alpha);

    private Color Tint(Color color) => ToColor(ColorVisionPalette.Apply(ToRgb(color), _profile.ColorVision));

    private void DrawHeader(Font font, PanelGeometry geometry)
    {
        AccessibilityLayoutMetrics metrics = geometry.Metrics;
        Rect2 header = OffsetRect(metrics.HeaderBounds, geometry.Panel.Position);
        float left = header.Position.X + HeaderPaddingX;
        float right = header.Position.X + header.Size.X - HeaderPaddingX;
        float titleBaseline = header.Position.Y + AccessibilityLayout.InnerPadding + metrics.HeadingFontSize - 2f;
        float subtitleBaseline = header.Position.Y + header.Size.Y - 5f;

        DrawString(
            font,
            new Vector2(left, titleBaseline),
            FitText(font, "ДОСТУПНОСТЬ", metrics.HeadingFontSize, right - left),
            HorizontalAlignment.Left,
            right - left,
            metrics.HeadingFontSize,
            Tint(PsxMenuTheme.Green));
        DrawString(
            font,
            new Vector2(left, subtitleBaseline),
            FitText(font, "Цвет, текст, субтитры, движение и подсказки · Phase 1", metrics.SmallFontSize, right - left),
            HorizontalAlignment.Left,
            right - left,
            metrics.SmallFontSize,
            Tint(PsxMenuTheme.TextDim));
        DrawLine(
            new Vector2(left, header.Position.Y + header.Size.Y - 1f),
            new Vector2(right, header.Position.Y + header.Size.Y - 1f),
            Tint(HeaderLineColor),
            1f);
    }

    private void DrawPreview(Font font, PanelGeometry geometry)
    {
        AccessibilityLayoutMetrics metrics = geometry.Metrics;
        Rect2 content = geometry.Content;
        float left = content.Position.X;
        float width = content.Size.X;
        float top = content.Position.Y;

        float paletteBaseline = top + metrics.SmallFontSize - 1f;
        DrawString(
            font,
            new Vector2(left, paletteBaseline),
            FitText(font, "ПАЛИТРА: СВЕРХУ — БЫЛО, СНИЗУ — СТАЛО", metrics.SmallFontSize, width),
            HorizontalAlignment.Left,
            width,
            metrics.SmallFontSize,
            Tint(PsxMenuTheme.TextDim));

        float swatchTop = top + metrics.SmallFontSize + PaletteLabelGap;
        float swatchHeight = SwatchHeight(metrics);
        int swatchCount = AccessibilityCatalog.PreviewSwatches.Count;
        float swatchWidth = MathF.Floor(
            (width - (SwatchGap * MathF.Max(0, swatchCount - 1))) / MathF.Max(1, swatchCount));
        float halfHeight = MathF.Floor(swatchHeight / 2f);
        for (int i = 0; i < swatchCount; i++)
        {
            var swatchRect = new Rect2(
                left + (i * (swatchWidth + SwatchGap)),
                swatchTop,
                swatchWidth,
                swatchHeight);
            RgbColor original = AccessibilityCatalog.PreviewSwatches[i];
            RgbColor mapped = ColorVisionPalette.Apply(original, _profile.ColorVision);
            DrawRect(new Rect2(swatchRect.Position, new Vector2(swatchWidth, halfHeight)), ToColor(original));
            var mappedRect = new Rect2(
                swatchRect.Position.X,
                swatchRect.Position.Y + halfHeight,
                swatchWidth,
                swatchHeight - halfHeight);
            DrawRect(mappedRect, ToColor(mapped));
            DrawRect(swatchRect, Tint(SwatchBorder), false, 1f);
        }

        float sampleTop = swatchTop + swatchHeight + PreviewGap;
        float sampleBaseline = sampleTop + metrics.BodyFontSize;
        string sampleText = "Образец текста: стыковка разрешена, добро пожаловать на станцию.";
        DrawString(
            font,
            new Vector2(left, sampleBaseline),
            FitText(font, sampleText, metrics.BodyFontSize, width),
            HorizontalAlignment.Left,
            width,
            metrics.BodyFontSize,
            Tint(PsxMenuTheme.TextMain));

        float subtitleTop = sampleTop + metrics.LineHeight + PreviewGap;
        float subtitleHeight = SubtitleSampleHeight(metrics);
        var subtitleRect = new Rect2(left, subtitleTop, width, subtitleHeight);
        float subtitleBaseline = subtitleRect.Position.Y
            + (subtitleRect.Size.Y * 0.5f)
            + (metrics.SubtitleFontSize * 0.35f);
        if (_profile.SubtitlesEnabled)
        {
            float alpha = _profile.SubtitleBackgroundAlpha;
            if (alpha > 0f)
            {
                DrawRect(subtitleRect, new Color(SubtitleBacking.R, SubtitleBacking.G, SubtitleBacking.B, alpha));
            }
            else
            {
                DrawRect(subtitleRect, Tint(FieldBorder), false, 1f);
            }

            RgbColor textColor = ColorVisionPalette.Apply(
                ColorVisionPalette.ApplyContrast(SubtitleSampleBase, _profile.SubtitleContrast),
                _profile.ColorVision);
            DrawString(
                font,
                new Vector2(left + SubtitleSamplePadding, subtitleBaseline),
                FitText(
                    font,
                    "СУБТИТРЫ: «Стыковка разрешена. Добро пожаловать на станцию.»",
                    metrics.SubtitleFontSize,
                    width - (SubtitleSamplePadding * 2f)),
                HorizontalAlignment.Center,
                width,
                metrics.SubtitleFontSize,
                ToColor(textColor));
        }
        else
        {
            DrawRect(subtitleRect, SubtitleDisabledBackground);
            DrawRect(subtitleRect, Tint(FieldBorder), false, 1f);
            DrawString(
                font,
                new Vector2(left, subtitleBaseline),
                FitText(font, "СУБТИТРЫ ВЫКЛЮЧЕНЫ", metrics.SubtitleFontSize, width - (SubtitleSamplePadding * 2f)),
                HorizontalAlignment.Center,
                width,
                metrics.SubtitleFontSize,
                Tint(PsxMenuTheme.TextDisabled));
        }
    }

    private void DrawRows(Font font, PanelGeometry geometry)
    {
        AccessibilityLayoutMetrics metrics = geometry.Metrics;
        Rect2 rowsArea = geometry.RowsArea;
        int visibleRows = geometry.VisibleRows;
        int maxScroll = Math.Max(0, Rows.Length - visibleRows);
        _scrollOffset = Math.Clamp(_scrollOffset, 0, maxScroll);
        if (visibleRows > 0)
        {
            if (_selectedRow < _scrollOffset)
            {
                _scrollOffset = _selectedRow;
            }
            else if (_selectedRow >= _scrollOffset + visibleRows)
            {
                _scrollOffset = _selectedRow - visibleRows + 1;
            }

            _scrollOffset = Math.Clamp(_scrollOffset, 0, maxScroll);
        }

        float valueBoxWidth = MathF.Min(ValueBoxWidth, MathF.Max(80f, rowsArea.Size.X * 0.42f));
        float rowInnerHeight = MathF.Max(1f, metrics.RowHeight - RowGap);
        for (int slot = 0; slot < visibleRows; slot++)
        {
            int rowIndex = _scrollOffset + slot;
            if (rowIndex < 0 || rowIndex >= Rows.Length)
            {
                break;
            }

            RowSpec row = Rows[rowIndex];
            var rowRect = new Rect2(
                rowsArea.Position.X,
                rowsArea.Position.Y + (slot * metrics.RowHeight),
                rowsArea.Size.X,
                rowInnerHeight);
            bool selected = rowIndex == _selectedRow;
            bool hovered = rowIndex == _hoverRow;

            if (selected)
            {
                DrawRect(rowRect, Tint(RowSelectedColor));
                var selectionBar = new Rect2(rowRect.Position.X, rowRect.Position.Y, 2f, rowRect.Size.Y);
                DrawRect(selectionBar, Tint(PsxMenuTheme.Green));
            }
            else if (hovered)
            {
                DrawRect(rowRect, Tint(RowHoverColor));
            }

            var valueRect = new Rect2(
                rowRect.Position.X + rowRect.Size.X - valueBoxWidth - ValueBoxInset,
                rowRect.Position.Y + 1f,
                valueBoxWidth,
                rowRect.Size.Y - 2f);
            float titleWidth = MathF.Max(0f, valueRect.Position.X - (rowRect.Position.X + RowTitleInset) - 6f);
            float baseline = rowRect.Position.Y + (rowRect.Size.Y * 0.5f) + (metrics.BodyFontSize * 0.35f);

            DrawString(
                font,
                new Vector2(rowRect.Position.X + RowTitleInset, baseline),
                FitText(font, row.Title, metrics.BodyFontSize, titleWidth),
                HorizontalAlignment.Left,
                titleWidth,
                metrics.BodyFontSize,
                Tint(selected ? PsxMenuTheme.TextActive : PsxMenuTheme.TextMain));

            DrawRect(valueRect, FieldBackground);
            DrawRect(
                valueRect,
                selected ? Tint(CellSelectedBorder) : Tint(FieldBorder),
                false,
                selected ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(valueRect.Position.X, baseline),
                FitText(font, ValueText(row), metrics.BodyFontSize, valueRect.Size.X - (ValueBoxInset * 2f)),
                HorizontalAlignment.Center,
                valueRect.Size.X,
                metrics.BodyFontSize,
                ValueColor(row, selected));
        }

        if (visibleRows > 0 && Rows.Length > visibleRows)
        {
            DrawScrollbar(rowsArea, visibleRows);
        }
    }

    private void DrawScrollbar(Rect2 rowsArea, int visibleRows)
    {
        float trackX = rowsArea.Position.X + rowsArea.Size.X + ScrollTrackOffsetX;
        float trackTop = rowsArea.Position.Y;
        float trackHeight = rowsArea.Size.Y;
        DrawRect(new Rect2(trackX, trackTop, ScrollTrackWidth, trackHeight), Tint(ScrollTrackColor));

        float thumbHeight = MathF.Min(
            trackHeight,
            MathF.Max(ScrollThumbMinHeight, trackHeight * visibleRows / Rows.Length));
        int maxScroll = Math.Max(1, Rows.Length - visibleRows);
        float thumbY = trackTop + ((trackHeight - thumbHeight) * (_scrollOffset / (float)maxScroll));
        DrawRect(new Rect2(trackX, thumbY, ScrollTrackWidth, thumbHeight), Tint(PsxMenuTheme.Green));
    }

    private string ValueText(RowSpec row)
    {
        switch (row.Id)
        {
            case RowId.ColorVision:
                return AccessibilityCatalog.ColorVisionTitle(_profile.ColorVision);
            case RowId.TextScale:
                return $"{MathF.Round(_profile.TextScale * 100f)}%";
            case RowId.Subtitles:
                return ToggleText(_profile.SubtitlesEnabled);
            case RowId.SubtitleSize:
                return AccessibilityCatalog.SubtitleSizeTitle(_profile.SubtitleSize);
            case RowId.SubtitleBackground:
                return AccessibilityCatalog.SubtitleBackgroundTitle(_profile.SubtitleBackground);
            case RowId.SubtitleContrast:
                return $"{MathF.Round(_profile.SubtitleContrast * 100f)}%";
            case RowId.ReduceScreenShake:
                return ToggleText(_profile.ReduceScreenShake);
            case RowId.ReduceFlash:
                return ToggleText(_profile.ReduceFlash);
            case RowId.ReduceMotion:
                return ToggleText(_profile.ReduceMotion);
            case RowId.PromptStyle:
                return AccessibilityCatalog.PromptStyleTitle(_profile.PromptStyle);
            case RowId.Autoplay:
                return ToggleText(_profile.AutoplayEnabled);
            case RowId.AudioCues:
                return ToggleText(_profile.AudioCuesEnabled);
            case RowId.InputSensitivity:
                return AccessibilityCatalog.InputSensitivityTitle(_profile.InputSensitivity);
            default:
                return string.Empty;
        }
    }

    private Color ValueColor(RowSpec row, bool selected)
    {
        if (row.Kind == RowKind.Toggle)
        {
            bool enabled = IsToggleEnabled(row.Id);
            return enabled ? Tint(PsxMenuTheme.Green) : Tint(PsxMenuTheme.TextDim);
        }

        if (selected)
        {
            return Tint(PsxMenuTheme.TextActive);
        }

        return row.Id == RowId.TextScale ? Tint(Yellow) : Tint(PsxMenuTheme.TextActive);
    }

    private bool IsToggleEnabled(RowId id) => id switch
    {
        RowId.Subtitles => _profile.SubtitlesEnabled,
        RowId.ReduceScreenShake => _profile.ReduceScreenShake,
        RowId.ReduceFlash => _profile.ReduceFlash,
        RowId.ReduceMotion => _profile.ReduceMotion,
        RowId.Autoplay => _profile.AutoplayEnabled,
        RowId.AudioCues => _profile.AudioCuesEnabled,
        _ => false,
    };

    private static string ToggleText(bool enabled) => enabled ? "ВКЛ" : "ВЫКЛ";

    private void DrawFooter(Font font, PanelGeometry geometry)
    {
        AccessibilityLayoutMetrics metrics = geometry.Metrics;
        Rect2 footer = geometry.Footer;
        float left = footer.Position.X + HeaderPaddingX;
        float right = footer.Position.X + footer.Size.X - HeaderPaddingX;

        DrawLine(
            new Vector2(left, footer.Position.Y),
            new Vector2(right, footer.Position.Y),
            Tint(FooterLineColor),
            1f);

        Rect2 closeButton = geometry.CloseButton;
        string hint = Controls.Format("{up}/{down} — выбор · {left}/{right} — изменить · {back} — закрыть");
        float hintWidth = MathF.Max(0f, closeButton.Position.X - left - HintRightGap);
        float hintsBaseline = footer.Position.Y + footer.Size.Y - AccessibilityLayout.InnerPadding;
        DrawString(
            font,
            new Vector2(left, hintsBaseline),
            FitText(font, hint, metrics.SmallFontSize, hintWidth),
            HorizontalAlignment.Left,
            hintWidth,
            metrics.SmallFontSize,
            Tint(PsxMenuTheme.TextDim));

        DrawRect(closeButton, _closeHover ? Tint(PsxMenuTheme.HoverBg) : ButtonBackground);
        DrawRect(
            closeButton,
            _closeHover ? Tint(PsxMenuTheme.Green) : Tint(PsxMenuTheme.Cyan),
            false,
            _closeHover ? 2f : 1f);
        DrawString(
            font,
            new Vector2(closeButton.Position.X, closeButton.Position.Y + 14f),
            "ЗАКРЫТЬ",
            HorizontalAlignment.Center,
            closeButton.Size.X,
            metrics.SmallFontSize + 1,
            _closeHover ? Tint(PsxMenuTheme.Green) : Tint(PsxMenuTheme.Cyan));
    }

    private void HandleActionInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            RequestClose();
            return;
        }

        if (@event.IsActionPressed("ui_up"))
        {
            MoveRow(-1);
            return;
        }

        if (@event.IsActionPressed("ui_down"))
        {
            MoveRow(1);
            return;
        }

        if (@event.IsActionPressed("ui_left"))
        {
            ActivateSelected(-1);
            return;
        }

        if (@event.IsActionPressed("ui_right") || @event.IsActionPressed("ui_accept"))
        {
            ActivateSelected(1);
        }
    }

    private void HandleTouch(InputEvent @event)
    {
        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is not { Kind: PointerGestureKind.Tap } value)
        {
            return;
        }

        var point = new Vector2(value.X, value.Y);
        if (IsOnCloseButton(point, touch: true))
        {
            RequestClose();
            return;
        }

        if (HitTestRow(point, out int row))
        {
            _selectedRow = row;
            ActivateSelected(1);
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void RequestClose()
    {
        AudioDirector.PlayUi(UiCue.Back);
        EmitSignal(SignalName.CloseRequested);
    }

    private void MoveRow(int delta)
    {
        int next = Math.Clamp(_selectedRow + delta, 0, Rows.Length - 1);
        if (next == _selectedRow)
        {
            return;
        }

        _selectedRow = next;
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    private void ActivateSelected(int direction)
    {
        if (_selectedRow < 0 || _selectedRow >= Rows.Length)
        {
            return;
        }

        RowSpec row = Rows[_selectedRow];
        UiCue cue = UiCue.Click;
        float beforeScale = _profile.TextScale;
        float beforeContrast = _profile.SubtitleContrast;

        switch (row.Id)
        {
            case RowId.ColorVision:
                _profile.ColorVision = AccessibilityCatalog.Cycle(
                    AccessibilityCatalog.ColorVisionModes,
                    _profile.ColorVision,
                    direction);
                break;
            case RowId.TextScale:
                _profile.StepTextScale(direction);
                if (_profile.TextScale == beforeScale)
                {
                    cue = UiCue.Denied;
                }

                break;
            case RowId.Subtitles:
                _profile.SubtitlesEnabled = !_profile.SubtitlesEnabled;
                cue = _profile.SubtitlesEnabled ? UiCue.ToggleOn : UiCue.ToggleOff;
                break;
            case RowId.SubtitleSize:
                _profile.SubtitleSize = AccessibilityCatalog.Cycle(
                    AccessibilityCatalog.SubtitleSizes,
                    _profile.SubtitleSize,
                    direction);
                break;
            case RowId.SubtitleBackground:
                _profile.SubtitleBackground = AccessibilityCatalog.Cycle(
                    AccessibilityCatalog.SubtitleBackgrounds,
                    _profile.SubtitleBackground,
                    direction);
                break;
            case RowId.SubtitleContrast:
                _profile.StepSubtitleContrast(direction);
                if (_profile.SubtitleContrast == beforeContrast)
                {
                    cue = UiCue.Denied;
                }

                break;
            case RowId.ReduceScreenShake:
                _profile.ReduceScreenShake = !_profile.ReduceScreenShake;
                cue = _profile.ReduceScreenShake ? UiCue.ToggleOn : UiCue.ToggleOff;
                break;
            case RowId.ReduceFlash:
                _profile.ReduceFlash = !_profile.ReduceFlash;
                cue = _profile.ReduceFlash ? UiCue.ToggleOn : UiCue.ToggleOff;
                break;
            case RowId.ReduceMotion:
                _profile.ReduceMotion = !_profile.ReduceMotion;
                cue = _profile.ReduceMotion ? UiCue.ToggleOn : UiCue.ToggleOff;
                break;
            case RowId.PromptStyle:
                _profile.PromptStyle = AccessibilityCatalog.Cycle(
                    AccessibilityCatalog.PromptStyles,
                    _profile.PromptStyle,
                    direction);
                break;
            case RowId.Autoplay:
                _profile.AutoplayEnabled = !_profile.AutoplayEnabled;
                cue = _profile.AutoplayEnabled ? UiCue.ToggleOn : UiCue.ToggleOff;
                break;
            case RowId.AudioCues:
                _profile.AudioCuesEnabled = !_profile.AudioCuesEnabled;
                cue = _profile.AudioCuesEnabled ? UiCue.ToggleOn : UiCue.ToggleOff;
                break;
            case RowId.InputSensitivity:
                _profile.InputSensitivity = AccessibilityCatalog.Cycle(
                    AccessibilityCatalog.InputSensitivityPresets,
                    _profile.InputSensitivity,
                    direction);
                break;
            default:
                return;
        }

        _profile.Normalize();
        AudioDirector.PlayUi(cue);
        EmitSignal(SignalName.ProfileChanged);
        QueueRedraw();
    }

    private void UpdateHover(Vector2 local)
    {
        int nextRow = HitTestRow(local, out int row) ? row : -1;
        bool nextClose = IsOnCloseButton(local, touch: false);
        if (nextRow == _hoverRow && nextClose == _closeHover)
        {
            return;
        }

        _hoverRow = nextRow;
        _closeHover = nextClose;
        QueueRedraw();
    }

    private bool HitTestRow(Vector2 local, out int row)
    {
        row = -1;
        PanelGeometry geometry = ComputeGeometry();
        if (geometry.VisibleRows <= 0 || !geometry.RowsArea.HasPoint(local))
        {
            return false;
        }

        int slot = (int)MathF.Floor((local.Y - geometry.RowsArea.Position.Y) / geometry.Metrics.RowHeight);
        if (slot < 0 || slot >= geometry.VisibleRows)
        {
            return false;
        }

        int rowIndex = _scrollOffset + slot;
        if (rowIndex < 0 || rowIndex >= Rows.Length)
        {
            return false;
        }

        row = rowIndex;
        return true;
    }

    private bool IsOnCloseButton(Vector2 local, bool touch)
    {
        Rect2 rect = ComputeGeometry().CloseButton;
        return touch
            ? rect.ExpandToTouch().HasPoint(local)
            : rect.Grow(4f).HasPoint(local);
    }

    private static string FitText(Font font, string text, int fontSize, float maxWidth)
    {
        if (maxWidth <= 0f || string.IsNullOrEmpty(text))
        {
            return text;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1)
        {
            trimmed = trimmed[..^1];
            string candidate = trimmed.TrimEnd() + "…";
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
            {
                return candidate;
            }
        }

        return "…";
    }
}
