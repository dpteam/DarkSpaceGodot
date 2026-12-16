using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Utils;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Редактор пилота» главного меню: слева прокручиваемый список
/// формы/цветов/косметики/одежды/пресетов, справа — живое процедурное 2D-превью колобка.
/// </summary>
/// <remarks>
/// <para>
/// Вся графика рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на 640×480, без внешних ассетов. Модель и каталоги
/// живут в <c>DarkSpace.Core.PlayerEditor</c>, сохранение — в <see cref="PlayerProfileStore"/>
/// (<c>user://player_profile.json</c>, дебаунс и атомарная запись).
/// </para>
/// <para>
/// Клавиатуру и геймпад (навигация, изменение значений, применить, назад) маршрутизирует хост —
/// <c>MainMenu</c>; мышь (выбор строки, стрелки значения, колесо, кнопки «Сохранить»/«Сбросить»/
/// «Закрыть», правый клик) обрабатывается в <c>_GuiInput</c>. Открытие/закрытие идёт через
/// <see cref="UiPortalTransition"/>.
/// </para>
/// </remarks>
public partial class PlayerEditorPanel : Control
{
    /// <summary>Пользователь запросил закрыть панель (кнопка мышью, правый клик).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelMargin = 14f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentTopOffset = 62f;
    private const float ContentBottomInset = 42f;
    private const float FooterLineFromBottom = 30f;
    private const float FooterBaselineFromBottom = 11f;
    private const float LeftDividerOffset = 360f;
    private const float ColumnGap = 12f;
    private const float SectionHeight = 16f;
    private const float RowHeight = 15f;
    private const float SectionGap = 4f;
    private const float ValueZoneOffset = 138f;
    private const float ValueArrowZone = 16f;
    private const float ScrollBarWidth = 2f;
    private const float ScrollBarInset = 6f;
    private const float ScrollBarMinThumb = 12f;
    private const float ScrollStepPx = 18f;
    private const float PreviewHeight = 188f;
    private const float PreviewTopGap = 2f;
    private const float ButtonHeight = 20f;
    private const float ButtonGap = 4f;
    private const float CloseButtonWidth = 90f;
    private const float CloseButtonTopGap = 8f;
    private const float StatusFlashSeconds = 2.2f;

    private const int HeaderTitleFont = 18;
    private const int HeaderSubtitleFont = 10;
    private const int HeaderStatusFont = 10;
    private const int SectionFont = 10;
    private const int RowFont = 11;
    private const int HintsFont = 10;
    private const int PreviewPresetFont = 12;
    private const int PreviewDescFont = 10;
    private const int PreviewValueFont = 11;
    private const int SmallLabelFont = 10;
    private const int ButtonFont = 10;

    private const int PreviewSegments = 24;
    private const int TierPipCount = 3;
    private const float SizePiPipWidth = 5f;
    private const float SizePiPipHeight = 3f;
    private const float SizePiPipGap = 2f;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.25f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color ErrorColor = new(1f, 0.42f, 0.36f);
    private static readonly Color SelectedRowBackground = new(0f, 0.9f, 0.9f, 0.2f);
    private static readonly Color HoverRowBackground = new(0f, 0.9f, 0.9f, 0.08f);
    private static readonly Color SelectedRowText = new(0.85f, 0.97f, 1f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color ButtonHoverBackground = new(0.05f, 0.12f, 0.16f, 0.95f);
    private static readonly Color PreviewBackground = new(0.02f, 0.028f, 0.05f, 1f);
    private static readonly Color PreviewBorder = new(0f, 0.9f, 0.9f, 0.35f);
    private static readonly Color VisorColor = new(0.03f, 0.065f, 0.16f, 1f);
    private static readonly Color DarkInk = new(0.04f, 0.06f, 0.10f, 1f);
    private static readonly Color BeardColor = new(0.3f, 0.22f, 0.17f, 1f);
    private static readonly Color HardHatColor = new(0.95f, 0.77f, 0.24f, 1f);
    private static readonly Color MiterColor = new(0.92f, 0.86f, 0.62f, 1f);
    private static readonly Color AntennaColor = new(0.66f, 0.73f, 0.86f, 1f);
    private static readonly Color SteelColor = new(0.62f, 0.68f, 0.78f, 1f);
    private static readonly Color GlassFrameColor = new(0.88f, 0.93f, 0.98f, 1f);

    private readonly record struct RowLayout(PilotEditorParameter? Parameter, int ParameterIndex, string Header, float Top, float Height);

    private PilotAppearance _appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
    private bool _open;
    private int _selectedIndex;
    private float _scrollPx;
    private float _maxScrollPx;
    private int _hoverRow = -1;
    private int _hoverButton;
    private int _randomCounter;
    private float _time;
    private string _statusText = string.Empty;
    private Color _statusColor = PsxMenuTheme.Green;
    private float _statusLeft;

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Индекс выбранной строки в <see cref="PilotEditorCatalog.AllParameters"/>.</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>Поставщик мирового сида для строки «Случайный образ»; по умолчанию — <see cref="GameContext"/>.</summary>
    public Func<ulong> WorldSeedProvider { get; set; } = () => GameContext.GetOrCreate().WorldSeed;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        PlayerProfileStore.EnsureLoaded();
        _appearance = PlayerProfileStore.Current.Clone();
        _appearance.Normalize();
    }

    /// <summary>Открывает панель с портальным переходом, подтягивая профиль из <see cref="PlayerProfileStore"/>.</summary>
    public void Open()
    {
        PlayerProfileStore.EnsureLoaded();
        _appearance = PlayerProfileStore.Current.Clone();
        _appearance.Normalize();
        _selectedIndex = 0;
        _scrollPx = 0f;
        _hoverRow = -1;
        _hoverButton = 0;
        _statusLeft = 0f;
        _open = true;
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            EnsureSelectionVisible();
            QueueRedraw();
        });
    }

    /// <summary>Закрывает панель с портальным переходом, сбрасывая отложенную запись профиля на диск.</summary>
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
        PlayerProfileStore.SaveNowIfDirty();
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            UiPortalTransition.ReleaseFocusInside(this);
            QueueRedraw();
        });
    }

    /// <summary>Перемещает выбор по списку параметров (с закольцовыванием) и прокручивает к строке.</summary>
    /// <param name="delta">Шаг выбора: −1 вверх, +1 вниз.</param>
    public void MoveSelection(int delta)
    {
        int count = PilotEditorCatalog.AllParameters.Count;
        if (count == 0 || delta == 0)
        {
            return;
        }

        _selectedIndex = ((_selectedIndex + delta) % count + count) % count;
        EnsureSelectionVisible();
        QueueRedraw();
    }

    /// <summary>Изменяет значение выбранного параметра на шаг (влево/вправо, LB/RB).</summary>
    /// <param name="direction">Направление: −1 назад/меньше, +1 вперёд/больше.</param>
    /// <returns><see langword="true"/>, если значение изменилось.</returns>
    public bool AdjustValue(int direction)
    {
        PilotEditorParameter parameter = SelectedParameter();
        bool changed = PilotEditorCatalog.Adjust(_appearance, parameter, direction);
        if (changed)
        {
            ApplyAppearanceToStore();
        }

        QueueRedraw();
        return changed;
    }

    /// <summary>
    /// Действие Enter/Space/A для выбранной строки: применить пресет/следующее значение или
    /// сгенерировать детерминированный случайный образ по сиду мира.
    /// </summary>
    /// <returns><see langword="true"/>, если внешность изменилась.</returns>
    public bool ActivateSelected()
    {
        PilotEditorParameter parameter = SelectedParameter();
        ulong seed = SeedHelper.Combine(WorldSeedProvider(), "player-editor-random", (ulong)_randomCounter++);
        bool changed = PilotEditorCatalog.Activate(_appearance, parameter, seed);
        if (changed)
        {
            ApplyAppearanceToStore();
            if (parameter == PilotEditorParameter.RandomPreset)
            {
                ShowStatus("СЛУЧАЙНЫЙ ОБРАЗ", PsxMenuTheme.Cyan);
            }
        }
        else if (parameter == PilotEditorParameter.RandomPreset)
        {
            ShowStatus("СЛУЧАЙНЫЙ ОБРАЗ", PsxMenuTheme.Cyan);
        }

        QueueRedraw();
        return changed;
    }

    /// <summary>Прокручивает левый список на заданное число шагов (отрицательное — вверх).</summary>
    /// <param name="steps">Число шагов прокрутки (шаг — 18 px).</param>
    public void ScrollBy(int steps)
    {
        if (steps == 0)
        {
            return;
        }

        float max = ComputeMaxScroll();
        float next = Math.Clamp(_scrollPx + (steps * ScrollStepPx), 0f, max);
        if (MathF.Abs(next - _scrollPx) < 0.01f)
        {
            return;
        }

        _scrollPx = next;
        QueueRedraw();
    }

    /// <summary>Немедленно сохраняет текущую внешность в профиль (кнопка «Сохранить»).</summary>
    /// <returns><see langword="true"/>, если запись на диск удалась.</returns>
    public bool SaveNow()
    {
        _appearance.Normalize();
        PlayerProfileStore.Replace(_appearance);
        bool saved = PlayerProfileStore.SaveNow();
        if (saved)
        {
            ShowStatus("ПРОФИЛЬ СОХРАНЁН", PsxMenuTheme.Green);
        }
        else
        {
            ShowStatus("ОШИБКА ЗАПИСИ", ErrorColor);
        }

        QueueRedraw();
        return saved;
    }

    /// <summary>Сбрасывает редактируемую внешность к пресету «Пилот» (кнопка «Сбросить»).</summary>
    public void ResetToDefault()
    {
        _appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        PlayerProfileStore.Replace(_appearance);
        ShowStatus("СБРОШЕНО К ПИЛОТУ", Yellow);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_statusLeft > 0f)
        {
            _statusLeft = MathF.Max(0f, _statusLeft - (float)delta);
        }

        if (_open && Visible)
        {
            PlayerProfileStore.Tick(delta);
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        PlayerProfileStore.SaveNowIfDirty();
        base._ExitTree();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            UpdateHover(motion.Position);
            return;
        }

        if (@event is not InputEventMouseButton { Pressed: true } mouse)
        {
            return;
        }

        if (mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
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

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        Vector2 position = mouse.Position;
        Rect2 panel = GetPanelRect();
        if (GetCloseButtonRect(panel).HasPoint(position))
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
            return;
        }

        if (GetSaveButtonRect(panel).HasPoint(position))
        {
            AcceptEvent();
            AudioDirector.PlayUi(SaveNow() ? UiCue.Confirm : UiCue.Denied);
            return;
        }

        if (GetResetButtonRect(panel).HasPoint(position))
        {
            AcceptEvent();
            ResetToDefault();
            AudioDirector.PlayUi(UiCue.Click);
            return;
        }

        int rowIndex = FindRowAt(position);
        if (rowIndex < 0)
        {
            return;
        }

        AcceptEvent();
        bool selectionChanged = _selectedIndex != rowIndex;
        _selectedIndex = rowIndex;
        PilotEditorParameter parameter = SelectedParameter();
        float listX = panel.Position.X + HeaderPaddingX;
        if (parameter == PilotEditorParameter.RandomPreset)
        {
            if (position.X >= listX + ValueZoneOffset)
            {
                ActivateWithFeedback();
            }
            else if (selectionChanged)
            {
                AudioDirector.PlayUi(UiCue.Hover, -6f);
            }
        }
        else if (position.X >= listX + ValueZoneOffset)
        {
            bool decrement = position.X <= listX + ValueZoneOffset + ValueArrowZone;
            AdjustWithFeedback(decrement ? -1 : 1);
        }
        else if (selectionChanged)
        {
            AudioDirector.PlayUi(UiCue.Hover, -6f);
        }

        EnsureSelectionVisible();
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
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
        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + HeaderPaddingX, footerLineY),
            new Vector2(panel.Position.X + panel.Size.X - HeaderPaddingX, footerLineY),
            FooterLineColor,
            1f);

        float left = panel.Position.X + HeaderPaddingX;
        float dividerX = panel.Position.X + LeftDividerOffset;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawLine(new Vector2(dividerX, contentTop), new Vector2(dividerX, contentBottom + 2f), DividerColor, 1f);

        DrawList(font, panel, contentTop, contentBottom, left, dividerX);
        DrawRightPane(font, panel, contentTop, contentBottom, dividerX + ColumnGap, right);
        DrawFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 28f),
            "РЕДАКТОР ПИЛОТА",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);

        Rect2 closeButton = GetCloseButtonRect(panel);
        bool dirty = PlayerProfileStore.Dirty;
        string status = _statusLeft > 0f
            ? _statusText
            : dirty ? "ЕСТЬ ИЗМЕНЕНИЯ" : "СОХРАНЕНО";
        Color statusColor = _statusLeft > 0f
            ? _statusColor
            : dirty ? Yellow : PsxMenuTheme.Green;
        DrawString(
            font,
            new Vector2(closeButton.Position.X - 218f, closeButton.Position.Y + 14f),
            RunUiFormat.FitSingleLine(font, status, 210f, HeaderStatusFont),
            HorizontalAlignment.Right,
            210f,
            HeaderStatusFont,
            statusColor);

        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 45f),
            "Колобок-пилот · форма, цвета, косметика, одежда · всё бесплатно · мышь: клик/колесо",
            HorizontalAlignment.Left,
            -1f,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 52f),
            new Vector2(right, panel.Position.Y + 52f),
            HeaderLineColor,
            1f);

        DrawButton(font, closeButton, "ЗАКРЫТЬ", PsxMenuTheme.Cyan, _hoverButton == 1, false);
    }

    private void DrawList(Font font, Rect2 panel, float contentTop, float contentBottom, float left, float dividerX)
    {
        float listWidth = dividerX - 10f - left;
        List<RowLayout> rows = BuildRows(out float totalHeight);
        float contentHeight = Math.Max(1f, contentBottom - contentTop);
        _maxScrollPx = Math.Max(0f, MathF.Ceiling(totalHeight - contentHeight));
        _scrollPx = Math.Clamp(_scrollPx, 0f, _maxScrollPx);

        for (int i = 0; i < rows.Count; i++)
        {
            RowLayout row = rows[i];
            float rowTop = contentTop + row.Top - _scrollPx;
            float rowBottom = rowTop + row.Height;
            if (rowBottom <= contentTop || rowTop >= contentBottom)
            {
                continue;
            }

            float clippedTop = MathF.Max(contentTop, rowTop);
            float clippedBottom = MathF.Min(contentBottom, rowBottom);
            if (clippedBottom - clippedTop < 4f)
            {
                continue;
            }

            if (row.Parameter is null)
            {
                float baseline = rowTop + 11f;
                if (baseline >= contentTop + 10f && baseline <= contentBottom)
                {
                    DrawString(
                        font,
                        new Vector2(left, baseline),
                        row.Header,
                        HorizontalAlignment.Left,
                        listWidth,
                        SectionFont,
                        PsxMenuTheme.Green);
                }

                continue;
            }

            bool selected = row.ParameterIndex == _selectedIndex;
            bool hovered = row.ParameterIndex == _hoverRow;
            if (selected)
            {
                DrawRect(new Rect2(left, clippedTop, listWidth, clippedBottom - clippedTop), SelectedRowBackground);
                DrawRect(new Rect2(left, clippedTop, 2f, clippedBottom - clippedTop), PsxMenuTheme.Green);
            }
            else if (hovered)
            {
                DrawRect(new Rect2(left, clippedTop, listWidth, clippedBottom - clippedTop), HoverRowBackground);
            }

            float baselineRow = rowTop + 11f;
            if (baselineRow < contentTop + 10f || baselineRow > contentBottom)
            {
                continue;
            }

            PilotEditorParameter parameter = row.Parameter.Value;
            string label = PilotEditorCatalog.Label(parameter);
            Color labelColor = selected ? SelectedRowText : PsxMenuTheme.TextMain;
            float labelIndent = selected ? 7f : 5f;
            DrawString(
                font,
                new Vector2(left + labelIndent, baselineRow),
                RunUiFormat.FitSingleLine(font, label, ValueZoneOffset - 8f, RowFont),
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                labelColor);

            float valueStart = left + ValueZoneOffset + ValueArrowZone;
            float valueWidth = MathF.Max(10f, (left + listWidth - 18f) - valueStart);
            string value = PilotEditorCatalog.ValueText(_appearance, parameter);
            Color valueColor = selected ? Yellow : new Color(1f, 0.82f, 0.28f, 0.72f);
            DrawString(
                font,
                new Vector2(valueStart, baselineRow),
                RunUiFormat.FitSingleLine(font, value, valueWidth, RowFont),
                HorizontalAlignment.Center,
                valueWidth,
                RowFont,
                valueColor);

            Color arrowColor = selected ? PsxMenuTheme.Cyan : PsxMenuTheme.TextDim;
            DrawString(font, new Vector2(left + ValueZoneOffset + 3f, baselineRow), "<", HorizontalAlignment.Left, -1f, RowFont, arrowColor);
            DrawString(font, new Vector2(left + listWidth - 12f, baselineRow), ">", HorizontalAlignment.Left, -1f, RowFont, arrowColor);
        }

        DrawScrollBar(left + listWidth, contentTop, contentBottom);
    }

    private void DrawScrollBar(float rightEdge, float contentTop, float contentBottom)
    {
        if (_maxScrollPx <= 0f)
        {
            return;
        }

        float height = Math.Max(1f, contentBottom - contentTop);
        float x = rightEdge + ScrollBarInset;
        DrawRect(new Rect2(x, contentTop, ScrollBarWidth, height), new Color(0f, 0.9f, 0.9f, 0.18f));
        float total = height + _maxScrollPx;
        float thumb = Math.Max(ScrollBarMinThumb, height * (height / total));
        float travel = Math.Max(0f, height - thumb);
        float ratio = _maxScrollPx > 0f ? Math.Clamp(_scrollPx / _maxScrollPx, 0f, 1f) : 0f;
        DrawRect(new Rect2(x, contentTop + (travel * ratio), ScrollBarWidth, thumb), new Color(0.49f, 0.99f, 0f, 0.85f));
    }

    private void DrawRightPane(Font font, Rect2 panel, float contentTop, float contentBottom, float rightX, float rightRight)
    {
        float rightWidth = MathF.Max(1f, rightRight - rightX);
        Rect2 preview = new(rightX, contentTop + PreviewTopGap, rightWidth, PreviewHeight);
        DrawPreview(preview, _appearance);

        float infoTop = preview.Position.Y + preview.Size.Y + 16f;
        PilotPresetId? detected = PilotPresetCatalog.Detect(_appearance);
        string presetTitle = detected is null ? "Вручную" : PilotPresetCatalog.Get(detected.Value).Title;
        string description = detected is null
            ? "Ручная настройка: форма, цвета, косметика и одежда под ваш вкус."
            : PilotPresetCatalog.Get(detected.Value).Description;

        DrawString(
            font,
            new Vector2(rightX, infoTop),
            RunUiFormat.FitSingleLine(font, "ПРЕСЕТ: " + presetTitle.ToUpperInvariant(), rightWidth, PreviewPresetFont),
            HorizontalAlignment.Left,
            -1f,
            PreviewPresetFont,
            Yellow);

        List<string> descriptionLines = WrapLines(font, description, rightWidth, PreviewDescFont, 3);
        float y = infoTop + 13f;
        for (int i = 0; i < descriptionLines.Count; i++)
        {
            DrawString(
                font,
                new Vector2(rightX, y),
                RunUiFormat.FitSingleLine(font, descriptionLines[i], rightWidth, PreviewDescFont),
                HorizontalAlignment.Left,
                -1f,
                PreviewDescFont,
                PsxMenuTheme.TextDim);
            y += 12f;
        }

        float selectedTop = MathF.Max(y + 5f, infoTop + 48f);
        DrawLine(new Vector2(rightX, selectedTop), new Vector2(rightRight, selectedTop), DividerColor, 1f);
        PilotEditorParameter selected = SelectedParameter();
        DrawString(
            font,
            new Vector2(rightX, selectedTop + 14f),
            RunUiFormat.FitSingleLine(
                font,
                "ВЫБРАНО: " + PilotEditorCatalog.Label(selected).ToUpperInvariant(),
                rightWidth,
                SmallLabelFont),
            HorizontalAlignment.Left,
            -1f,
            SmallLabelFont,
            PsxMenuTheme.Cyan);
        DrawString(
            font,
            new Vector2(rightX, selectedTop + 29f),
            RunUiFormat.FitSingleLine(
                font,
                PilotEditorCatalog.ValueText(_appearance, selected),
                rightWidth,
                PreviewValueFont),
            HorizontalAlignment.Left,
            -1f,
            PreviewValueFont,
            Yellow);

        Rect2 saveButton = GetSaveButtonRect(panel);
        Rect2 resetButton = GetResetButtonRect(panel);
        DrawButton(font, saveButton, "СОХРАНИТЬ", PsxMenuTheme.Green, _hoverButton == 2, true);
        DrawButton(font, resetButton, "СБРОСИТЬ", Yellow, _hoverButton == 3, false);
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        DrawString(
            font,
            new Vector2(panel.Position.X + HeaderPaddingX, panel.Position.Y + panel.Size.Y - FooterBaselineFromBottom),
            BuildHint(),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            PsxMenuTheme.TextDim);
    }

    private static string BuildHint()
    {
        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        string template = gamepad
            ? "{pad_v} выбор/значение · {tab_prev}/{tab_next} значение · {confirm} применить · {back} назад"
            : "{move_forward}/{move_back}/{up}/{down} выбор · {move_left}/{move_right}/{left}/{right} значение · {confirm} применить · {back} назад";
        return Controls.Format(template);
    }

    private void DrawButton(Font font, Rect2 rect, string text, Color border, bool hovered, bool primary)
    {
        DrawRect(rect, hovered ? ButtonHoverBackground : ButtonBackground);
        DrawRect(rect, border, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 14f),
            text,
            HorizontalAlignment.Center,
            rect.Size.X,
            ButtonFont,
            primary ? PsxMenuTheme.Green : border);
    }

    // ------------------------------------------------------------------ Превью колобка

    private void DrawPreview(Rect2 stage, PilotAppearance appearance)
    {
        Color primary = PlayerProfileStore.ToGodotColor(appearance.PrimaryColor, new Color(1f, 0.58f, 0.2f));
        Color accent = PlayerProfileStore.ToGodotColor(appearance.AccentColor, PsxMenuTheme.Cyan);
        Color eye = PlayerProfileStore.ToGodotColor(appearance.EyeColor, new Color(0.91f, 0.93f, 0.95f));
        Color boot = PlayerProfileStore.ToGodotColor(appearance.BootColor, new Color(0.15f, 0.19f, 0.26f));
        Color suit = PlayerProfileStore.ToGodotColor(appearance.SuitColor, new Color(1f, 0.58f, 0.2f));

        DrawRect(stage, PreviewBackground);
        DrawRect(stage, PreviewBorder, false, 1f);

        // Фиксированные «звёзды» и пол сцены (без случайности и ассетов).
        DrawRect(new Rect2(stage.Position.X + 18f, stage.Position.Y + 24f, 2f, 2f), new Color(0.5f, 0.8f, 0.95f, 0.5f));
        DrawRect(new Rect2(stage.Position.X + 184f, stage.Position.Y + 38f, 2f, 2f), new Color(0.5f, 0.8f, 0.95f, 0.4f));
        DrawRect(new Rect2(stage.Position.X + 34f, stage.Position.Y + 62f, 2f, 2f), new Color(0.5f, 0.8f, 0.95f, 0.35f));
        DrawRect(new Rect2(stage.Position.X + 198f, stage.Position.Y + 84f, 2f, 2f), new Color(0.5f, 0.8f, 0.95f, 0.45f));
        float floorY = stage.Position.Y + stage.Size.Y - 22f;
        DrawLine(
            new Vector2(stage.Position.X + 12f, floorY),
            new Vector2(stage.Position.X + stage.Size.X - 12f, floorY),
            new Color(0f, 0.9f, 0.9f, 0.22f),
            1f);

        float bob = MathF.Sin(_time * 1.8f) * 1.5f;
        float cx = stage.Position.X + (stage.Size.X * 0.5f);
        float cy = stage.Position.Y + 102f + bob;
        float baseR = 38f * appearance.BodyScale;
        float rx = baseR * appearance.BodyThickness * ShapeWidthFactor(appearance.Shape);
        float ry = baseR * ShapeHeightFactor(appearance.Shape);

        // Тень на полу не качается вместе с телом.
        DrawEllipse(new Vector2(cx, floorY + 2f), rx * 1.05f, 7f, new Color(0f, 0f, 0f, 0.45f));
        DrawEllipseOutline(new Vector2(cx, floorY + 2f), rx * 1.05f, 7f, new Color(0f, 0.9f, 0.9f, 0.18f), 1f);

        DrawCloak(cx, cy, rx, ry, appearance, suit, accent);
        DrawBackpack(cx, cy, rx, ry, appearance, accent);
        DrawArmsAndBody(cx, cy, rx, ry, appearance, primary, suit, accent);
        DrawOutfitOverlay(cx, cy, rx, ry, appearance, primary, suit, accent);
        DrawBoots(cx, cy, rx, ry, appearance, boot);
        DrawFace(cx, cy, rx, ry, appearance, primary, eye, accent);
        DrawEmblem(cx, cy, rx, ry, appearance, accent);
        DrawTierPips(cx, cy, rx, ry, appearance, accent);
        DrawHat(cx, cy, rx, ry, appearance, suit, accent);
        DrawAntenna(cx, cy, rx, ry, appearance, accent);
    }

    private void DrawCloak(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color suit, Color accent)
    {
        string id = appearance.CloakId;
        if (id == PilotCosmeticCatalog.CloakNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        float length = id switch
        {
            "cloak_long" => 1.45f,
            "cloak_tattered" => 1.28f,
            _ => 1.02f,
        };
        float top = cy - (ry * 0.52f);
        float bottom = cy + (ry * length);
        float shoulder = rx * 0.92f;
        float hem = rx * (id == "cloak_long" ? 1.26f : 1.16f);
        Color cloakColor = Darken(suit, 0.56f);

        if (id == "cloak_tattered")
        {
            var points = new List<Vector2>
            {
                new(cx - shoulder, top),
                new(cx + shoulder, top),
            };
            const int teeth = 4;
            for (int i = 0; i <= teeth; i++)
            {
                float t = 1f - (i / (float)teeth);
                float toothY = i % 2 == 0 ? bottom : bottom - (ry * 0.16f);
                points.Add(new Vector2(cx + (hem * t), toothY));
            }

            DrawColoredPolygon(points.ToArray(), cloakColor);
        }
        else
        {
            Vector2[] points =
            {
                new(cx - shoulder, top),
                new(cx + shoulder, top),
                new(cx + hem, bottom),
                new(cx, bottom + (ry * 0.08f)),
                new(cx - hem, bottom),
            };
            DrawColoredPolygon(points, cloakColor);
        }

        DrawLine(
            new Vector2(cx - (hem * 0.78f), bottom - 4f),
            new Vector2(cx + (hem * 0.78f), bottom - 4f),
            WithAlpha(accent, 0.8f),
            1f);
    }

    private void DrawBackpack(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color accent)
    {
        string id = appearance.BackpackId;
        if (id == PilotCosmeticCatalog.BackpackNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        float top = cy - (ry * 0.98f);
        Color shell = new(0.36f, 0.43f, 0.55f, 1f);
        switch (id)
        {
            case "backpack_crate":
                DrawRect(new Rect2(cx - (rx * 0.72f), top, rx * 1.44f, ry * 1.05f), new Color(0.42f, 0.3f, 0.19f, 1f));
                DrawRect(new Rect2(cx - (rx * 0.72f), top, rx * 1.44f, ry * 1.05f), new Color(0.72f, 0.56f, 0.34f, 1f), false, 1f);
                DrawLine(new Vector2(cx - (rx * 0.72f), top + (ry * 0.25f)), new Vector2(cx + (rx * 0.72f), top + (ry * 0.25f)), accent, 1.5f);
                DrawLine(new Vector2(cx, top), new Vector2(cx, top + (ry * 1.05f)), Darken(accent, 0.8f), 1f);
                break;
            case "backpack_tool":
                DrawRect(new Rect2(cx - (rx * 0.65f), top, rx * 1.30f, ry * 1.12f), Darken(shell, 0.86f));
                DrawRect(new Rect2(cx - (rx * 0.65f), top, rx * 1.30f, ry * 1.12f), accent, false, 1f);
                DrawRect(new Rect2(cx - (rx * 0.45f), top + (ry * 0.12f), rx * 0.9f, 3f), accent);
                DrawRect(new Rect2(cx - (rx * 0.45f), top + (ry * 0.28f), rx * 0.9f, 3f), new Color(1f, 0.72f, 0.25f, 1f));
                break;
            case "backpack_tank":
                Color tank = new(0.56f, 0.64f, 0.74f, 1f);
                DrawEllipse(new Vector2(cx - (rx * 0.58f), top + (ry * 0.36f)), rx * 0.24f, ry * 0.36f, tank);
                DrawEllipse(new Vector2(cx + (rx * 0.58f), top + (ry * 0.36f)), rx * 0.24f, ry * 0.36f, tank);
                DrawRect(new Rect2(cx - (rx * 0.78f), top + (ry * 0.48f), rx * 0.4f, 4f), accent);
                DrawRect(new Rect2(cx + (rx * 0.38f), top + (ry * 0.48f), rx * 0.4f, 4f), accent);
                break;
            default:
                DrawRect(new Rect2(cx - (rx * 0.58f), top, rx * 1.16f, ry * 1.0f), shell);
                DrawRect(new Rect2(cx - (rx * 0.58f), top, rx * 1.16f, ry * 1.0f), new Color(0.2f, 0.26f, 0.36f, 1f), false, 1f);
                DrawRect(new Rect2(cx - (rx * 0.4f), top + (ry * 0.14f), rx * 0.8f, 3f), accent);
                break;
        }
    }

    private void DrawBoots(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color boot)
    {
        float bootY = cy + (ry * 0.9f);
        float bootRx = MathF.Max(6f, rx * 0.28f);
        float bootRy = MathF.Max(4f, ry * 0.17f);
        Color bootColor = appearance.Outfit == PilotOutfitKind.Robe ? Darken(boot, 0.85f) : boot;
        DrawEllipse(new Vector2(cx - (rx * 0.42f), bootY), bootRx, bootRy, bootColor);
        DrawEllipse(new Vector2(cx + (rx * 0.42f), bootY), bootRx, bootRy, bootColor);
        Color sole = Lighten(bootColor, 0.25f);
        DrawEllipse(new Vector2(cx - (rx * 0.42f), bootY + (bootRy * 0.45f)), bootRx * 0.85f, bootRy * 0.35f, sole);
        DrawEllipse(new Vector2(cx + (rx * 0.42f), bootY + (bootRy * 0.45f)), bootRx * 0.85f, bootRy * 0.35f, sole);
    }

    private void DrawArmsAndBody(
        float cx,
        float cy,
        float rx,
        float ry,
        PilotAppearance appearance,
        Color primary,
        Color suit,
        Color accent)
    {
        Color armColor = appearance.Outfit is PilotOutfitKind.Suit or PilotOutfitKind.Robe ? primary : suit;
        float armRx = MathF.Max(7f, rx * 0.2f);
        float armRy = MathF.Max(8f, ry * 0.22f);
        DrawEllipse(new Vector2(cx - (rx * 0.98f) - 4f, cy + (ry * 0.16f)), armRx, armRy, armColor);
        DrawEllipse(new Vector2(cx + (rx * 0.98f) + 4f, cy + (ry * 0.16f)), armRx, armRy, armColor);

        Color bodyColor = appearance.Outfit switch
        {
            PilotOutfitKind.Suit => suit,
            PilotOutfitKind.Robe => suit,
            _ => primary,
        };
        DrawEllipse(new Vector2(cx, cy), rx, ry, bodyColor);
        if (appearance.Shape == PilotBodyShape.Pear)
        {
            DrawEllipse(new Vector2(cx, cy + (ry * 0.26f)), rx * 1.04f, ry * 0.7f, bodyColor);
        }

        DrawEllipseOutline(new Vector2(cx, cy), rx, ry, WithAlpha(accent, 0.28f), 1f);
    }

    private void DrawOutfitOverlay(
        float cx,
        float cy,
        float rx,
        float ry,
        PilotAppearance appearance,
        Color primary,
        Color suit,
        Color accent)
    {
        switch (appearance.Outfit)
        {
            case PilotOutfitKind.Suit:
                DrawEllipseOutline(
                    new Vector2(cx, cy + (ry * 0.44f)),
                    rx * 0.93f,
                    ry * 0.24f,
                    Darken(suit, 0.48f),
                    4f);
                DrawEllipse(new Vector2(cx, cy + (ry * 0.44f)), rx * 0.13f, ry * 0.09f, accent);
                break;

            case PilotOutfitKind.Jumpsuit:
                DrawEllipse(new Vector2(cx, cy + (ry * 0.4f)), rx * 0.86f, ry * 0.56f, suit);
                DrawLine(
                    new Vector2(cx, cy - (ry * 0.08f)),
                    new Vector2(cx, cy + (ry * 0.86f)),
                    accent,
                    1.5f);
                DrawLine(
                    new Vector2(cx - (rx * 0.42f), cy - (ry * 0.36f)),
                    new Vector2(cx - (rx * 0.24f), cy + (ry * 0.02f)),
                    Darken(suit, 0.7f),
                    2f);
                DrawLine(
                    new Vector2(cx + (rx * 0.42f), cy - (ry * 0.36f)),
                    new Vector2(cx + (rx * 0.24f), cy + (ry * 0.02f)),
                    Darken(suit, 0.7f),
                    2f);
                break;

            case PilotOutfitKind.Armor:
                DrawEllipse(new Vector2(cx, cy + (ry * 0.28f)), rx * 0.72f, ry * 0.5f, suit);
                DrawEllipseOutline(new Vector2(cx, cy + (ry * 0.28f)), rx * 0.72f, ry * 0.5f, accent, 1.5f);
                DrawEllipse(new Vector2(cx - (rx * 0.84f), cy - (ry * 0.28f)), rx * 0.27f, ry * 0.2f, Lighten(suit, 0.12f));
                DrawEllipse(new Vector2(cx + (rx * 0.84f), cy - (ry * 0.28f)), rx * 0.27f, ry * 0.2f, Lighten(suit, 0.12f));
                DrawEllipseOutline(new Vector2(cx - (rx * 0.84f), cy - (ry * 0.28f)), rx * 0.27f, ry * 0.2f, accent, 1f);
                DrawEllipseOutline(new Vector2(cx + (rx * 0.84f), cy - (ry * 0.28f)), rx * 0.27f, ry * 0.2f, accent, 1f);
                DrawEllipse(new Vector2(cx - (rx * 0.45f), cy + (ry * 0.12f)), 2.2f, 2.2f, accent);
                DrawEllipse(new Vector2(cx + (rx * 0.45f), cy + (ry * 0.12f)), 2.2f, 2.2f, accent);
                DrawEllipseOutline(
                    new Vector2(cx, cy + (ry * 0.66f)),
                    rx * 0.86f,
                    ry * 0.14f,
                    Darken(suit, 0.45f),
                    3f);
                break;

            case PilotOutfitKind.Robe:
                Color drape = Lighten(Darken(suit, 0.82f), 0.05f);
                Vector2[] robe =
                {
                    new(cx - (rx * 0.76f), cy - (ry * 0.02f)),
                    new(cx + (rx * 0.76f), cy - (ry * 0.02f)),
                    new(cx + (rx * 1.02f), cy + (ry * 1.0f)),
                    new(cx, cy + (ry * 1.08f)),
                    new(cx - (rx * 1.02f), cy + (ry * 1.0f)),
                };
                DrawColoredPolygon(robe, drape);
                DrawLine(new Vector2(cx, cy + (ry * 0.1f)), new Vector2(cx, cy + (ry * 0.98f)), accent, 1.5f);
                DrawLine(
                    new Vector2(cx - (rx * 0.9f), cy + (ry * 0.9f)),
                    new Vector2(cx + (rx * 0.9f), cy + (ry * 0.9f)),
                    accent,
                    1.5f);
                DrawLine(
                    new Vector2(cx - (rx * 0.52f), cy - (ry * 0.2f)),
                    new Vector2(cx + (rx * 0.26f), cy + (ry * 0.22f)),
                    accent,
                    2f);
                break;
        }
    }

    private void DrawFace(
        float cx,
        float cy,
        float rx,
        float ry,
        PilotAppearance appearance,
        Color primary,
        Color eye,
        Color accent)
    {
        float hs = appearance.HeadScale;
        float faceY = cy - (ry * 0.22f);
        if (appearance.Outfit is PilotOutfitKind.Suit or PilotOutfitKind.Robe)
        {
            DrawEllipse(new Vector2(cx, faceY), rx * 0.66f, ry * 0.48f, primary);
        }

        float eyeDx = rx * 0.30f * hs;
        float eyeR = MathF.Max(4.5f, rx * 0.17f * hs);
        float eyeRy = eyeR * 0.95f;
        bool darkVisor = appearance.Outfit == PilotOutfitKind.Suit || appearance.GlassesId == "glasses_visor";
        if (darkVisor)
        {
            DrawEllipse(new Vector2(cx, faceY), rx * 0.55f, eyeR * 1.72f, VisorColor);
            DrawEllipseOutline(new Vector2(cx, faceY), rx * 0.55f, eyeR * 1.72f, WithAlpha(accent, 0.55f), 1f);
        }

        float blinkPhase = (_time + 0.35f) % 3.6f;
        float blink = blinkPhase > 3.45f ? 0.16f : 1f;
        DrawEye(new Vector2(cx - eyeDx, faceY), eyeR, eyeRy, blink, eye, darkVisor);
        DrawEye(new Vector2(cx + eyeDx, faceY), eyeR, eyeRy, blink, eye, darkVisor);

        DrawMustache(cx, faceY, rx, eyeR, appearance.MustacheId);
        if (!darkVisor)
        {
            DrawGlasses(cx, faceY, rx, eyeDx, eyeR, appearance.GlassesId, accent);
        }
        else if (appearance.GlassesId == "glasses_visor")
        {
            DrawLine(
                new Vector2(cx - (rx * 0.34f), faceY - (eyeR * 0.85f)),
                new Vector2(cx - (rx * 0.06f), faceY - (eyeR * 0.85f)),
                WithAlpha(accent, 0.85f),
                1.5f);
        }
    }

    private void DrawEye(Vector2 center, float eyeR, float eyeRy, float blink, Color eye, bool darkVisor)
    {
        if (blink <= 0.4f)
        {
            DrawLine(
                new Vector2(center.X - eyeR, center.Y),
                new Vector2(center.X + eyeR, center.Y),
                eye,
                2f);
            return;
        }

        if (!darkVisor)
        {
            DrawEllipse(center, eyeR * 1.12f, eyeRy * 1.12f, Darken(eye, 0.35f));
        }

        DrawEllipse(center, eyeR, eyeRy, eye);
        DrawEllipse(center, eyeR * 0.45f, eyeRy * 0.45f, new Color(0.05f, 0.07f, 0.12f, 1f));
        DrawEllipse(
            new Vector2(center.X - (eyeR * 0.18f), center.Y - (eyeRy * 0.2f)),
            eyeR * 0.16f,
            eyeRy * 0.16f,
            new Color(1f, 1f, 1f, 0.9f));
    }

    private void DrawMustache(float cx, float faceY, float rx, float eyeR, string id)
    {
        float y = faceY + (eyeR * 1.62f);
        switch (id)
        {
            case "mustache_thin":
                DrawEllipse(new Vector2(cx - (eyeR * 0.52f), y), eyeR * 0.62f, 1.4f, BeardColor);
                DrawEllipse(new Vector2(cx + (eyeR * 0.52f), y), eyeR * 0.62f, 1.4f, BeardColor);
                break;
            case "mustache_handlebar":
                DrawEllipse(new Vector2(cx - (eyeR * 0.62f), y), eyeR * 0.85f, eyeR * 0.32f, BeardColor);
                DrawEllipse(new Vector2(cx + (eyeR * 0.62f), y), eyeR * 0.85f, eyeR * 0.32f, BeardColor);
                DrawEllipse(new Vector2(cx - (eyeR * 1.44f), y - (eyeR * 0.14f)), eyeR * 0.28f, eyeR * 0.28f, BeardColor);
                DrawEllipse(new Vector2(cx + (eyeR * 1.44f), y - (eyeR * 0.14f)), eyeR * 0.28f, eyeR * 0.28f, BeardColor);
                break;
            case "mustache_beard":
                DrawEllipse(new Vector2(cx, faceY + (eyeR * 2.25f)), rx * 0.5f, eyeR * 1.08f, BeardColor);
                DrawEllipse(new Vector2(cx - (eyeR * 0.6f), y), eyeR * 0.82f, eyeR * 0.3f, Lighten(BeardColor, 0.08f));
                DrawEllipse(new Vector2(cx + (eyeR * 0.6f), y), eyeR * 0.82f, eyeR * 0.3f, Lighten(BeardColor, 0.08f));
                break;
        }
    }

    private void DrawGlasses(float cx, float faceY, float rx, float eyeDx, float eyeR, string id, Color accent)
    {
        switch (id)
        {
            case "glasses_round":
                DrawEllipseOutline(new Vector2(cx - eyeDx, faceY), eyeR * 1.42f, eyeR * 1.42f, GlassFrameColor, 1.6f);
                DrawEllipseOutline(new Vector2(cx + eyeDx, faceY), eyeR * 1.42f, eyeR * 1.42f, GlassFrameColor, 1.6f);
                DrawLine(new Vector2(cx - eyeDx + (eyeR * 1.42f), faceY), new Vector2(cx + eyeDx - (eyeR * 1.42f), faceY), GlassFrameColor, 1.4f);
                break;
            case "glasses_monocle":
                DrawEllipseOutline(new Vector2(cx + eyeDx, faceY), eyeR * 1.55f, eyeR * 1.55f, new Color(0.85f, 0.71f, 0.29f, 1f), 1.8f);
                DrawLine(
                    new Vector2(cx + eyeDx + (eyeR * 0.6f), faceY + (eyeR * 1.4f)),
                    new Vector2(cx + (rx * 0.5f), faceY + (eyeR * 3.6f)),
                    new Color(0.85f, 0.71f, 0.29f, 0.9f),
                    1f);
                break;
            case "glasses_goggles":
                DrawLine(new Vector2(cx - (rx * 0.8f), faceY), new Vector2(cx + (rx * 0.8f), faceY), new Color(0.17f, 0.21f, 0.28f, 1f), 2.5f);
                DrawEllipseOutline(new Vector2(cx - eyeDx, faceY), eyeR * 1.48f, eyeR * 1.42f, SteelColor, 3f);
                DrawEllipseOutline(new Vector2(cx + eyeDx, faceY), eyeR * 1.48f, eyeR * 1.42f, SteelColor, 3f);
                DrawLine(new Vector2(cx - eyeDx + (eyeR * 1.45f), faceY), new Vector2(cx + eyeDx - (eyeR * 1.45f), faceY), accent, 1.5f);
                break;
        }
    }

    private void DrawEmblem(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color accent)
    {
        string id = appearance.EmblemId;
        if (id == PilotCosmeticCatalog.EmblemNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        Vector2 center = new(cx, cy + (ry * 0.26f));
        float badge = MathF.Max(5.5f, rx * 0.17f);
        DrawEllipse(center, badge, badge, Darken(accent, 0.55f));
        DrawEllipse(center, badge * 0.86f, badge * 0.86f, accent);
        Color ink = DarkInk;
        switch (id)
        {
            case "emblem_arch":
                DrawRect(new Rect2(center.X - (badge * 0.52f), center.Y - (badge * 0.2f), badge * 0.2f, badge * 0.7f), ink);
                DrawRect(new Rect2(center.X + (badge * 0.32f), center.Y - (badge * 0.2f), badge * 0.2f, badge * 0.7f), ink);
                DrawRect(new Rect2(center.X - (badge * 0.52f), center.Y - (badge * 0.48f), badge * 1.04f, badge * 0.22f), ink);
                break;
            case "emblem_cross":
                DrawRect(new Rect2(center.X - (badge * 0.16f), center.Y - (badge * 0.62f), badge * 0.32f, badge * 1.24f), ink);
                DrawRect(new Rect2(center.X - (badge * 0.56f), center.Y - (badge * 0.14f), badge * 1.12f, badge * 0.3f), ink);
                break;
            case "emblem_gear":
                DrawEllipse(center, badge * 0.55f, badge * 0.55f, ink);
                DrawEllipse(center, badge * 0.24f, badge * 0.24f, accent);
                for (int i = 0; i < 4; i++)
                {
                    float angle = (MathF.PI / 2f) * i;
                    Vector2 tooth = new(center.X + (MathF.Cos(angle) * badge * 0.62f), center.Y + (MathF.Sin(angle) * badge * 0.62f));
                    DrawRect(new Rect2(tooth.X - 1.6f, tooth.Y - 1.6f, 3.2f, 3.2f), ink);
                }

                break;
            case "emblem_coin":
                DrawEllipseOutline(center, badge * 0.55f, badge * 0.55f, ink, 1.6f);
                DrawLine(new Vector2(center.X, center.Y - (badge * 0.38f)), new Vector2(center.X, center.Y + (badge * 0.38f)), ink, 1.6f);
                break;
            case "emblem_star":
                DrawStar(center, badge * 0.68f, badge * 0.28f, 5, ink);
                break;
        }
    }

    private void DrawStar(Vector2 center, float outerRadius, float innerRadius, int points, Color color)
    {
        Vector2 last = Vector2.Zero;
        for (int i = 0; i < points * 2; i++)
        {
            float angle = (-MathF.PI / 2f) + (i * MathF.PI / points);
            float radius = i % 2 == 0 ? outerRadius : innerRadius;
            Vector2 current = new(center.X + (MathF.Cos(angle) * radius), center.Y + (MathF.Sin(angle) * radius));
            if (i > 0)
            {
                Vector2[] triangle = { center, last, current };
                DrawColoredPolygon(triangle, color);
            }

            last = current;
        }
    }

    private void DrawTierPips(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color accent)
    {
        int tier = Math.Clamp(appearance.OutfitTier, PilotAppearance.MinOutfitTier, PilotAppearance.MaxOutfitTier);
        float pipW = MathF.Min(SizePiPipWidth, MathF.Max(3f, rx * 0.09f));
        float pipH = MathF.Min(SizePiPipHeight, MathF.Max(2f, ry * 0.05f));
        float gap = SizePiPipGap;
        float total = (TierPipCount * pipW) + ((TierPipCount - 1) * gap);
        float startX = cx - (total * 0.5f);
        float y = cy + (ry * 0.68f);
        for (int i = 0; i < TierPipCount; i++)
        {
            Color color = i < tier ? accent : new Color(0f, 0f, 0f, 0.35f);
            DrawRect(new Rect2(startX + (i * (pipW + gap)), y, pipW, pipH), color);
        }
    }

    private void DrawHat(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color suit, Color accent)
    {
        string id = appearance.HatId;
        if (id == PilotCosmeticCatalog.HatNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        float top = cy - ry;
        float hs = MathF.Min(1.15f, appearance.HeadScale);
        float hw = rx * 0.62f * hs;
        switch (id)
        {
            case "hat_cap":
                DrawRect(new Rect2(cx - hw, top + 2f, hw * 2f, ry * 0.32f), Darken(suit, 0.55f));
                DrawRect(new Rect2(cx - hw, top + 2f, hw * 2f, ry * 0.32f), accent, false, 1f);
                DrawRect(new Rect2(cx - hw * 0.86f, top + (ry * 0.3f), hw * 1.72f, ry * 0.11f), DarkInk);
                DrawRect(new Rect2(cx - (hw * 0.84f), top + (ry * 0.22f), hw * 1.68f, 3f), accent);
                DrawEllipse(new Vector2(cx, top + (ry * 0.16f)), 2.6f, 2.6f, Yellow);
                break;

            case "hat_officer":
                DrawRect(new Rect2(cx - hw, top - (ry * 0.1f), hw * 2f, ry * 0.46f), suit);
                DrawRect(new Rect2(cx - hw, top - (ry * 0.1f), hw * 2f, ry * 0.46f), accent, false, 1f);
                DrawRect(new Rect2(cx - hw * 0.9f, top + (ry * 0.3f), hw * 1.8f, ry * 0.12f), DarkInk);
                DrawRect(new Rect2(cx - hw * 0.86f, top + (ry * 0.22f), hw * 1.72f, 3f), accent);
                DrawEllipse(new Vector2(cx, top + (ry * 0.12f)), 3.2f, 3.2f, Yellow);
                DrawEllipse(new Vector2(cx, top + (ry * 0.12f)), 1.5f, 1.5f, accent);
                break;

            case "hat_hardhat":
                DrawEllipse(new Vector2(cx, top + (ry * 0.26f)), hw * 1.05f, ry * 0.38f, HardHatColor);
                DrawEllipse(new Vector2(cx, top + (ry * 0.48f)), hw * 1.3f, ry * 0.1f, Darken(HardHatColor, 0.78f));
                DrawLine(
                    new Vector2(cx, top - (ry * 0.12f)),
                    new Vector2(cx, top + (ry * 0.26f)),
                    Lighten(HardHatColor, 0.35f),
                    2f);
                break;

            case "hat_wide":
                Color hatColor = Darken(suit, 0.62f);
                DrawEllipse(new Vector2(cx, top + (ry * 0.3f)), hw * 1.5f, ry * 0.13f, hatColor);
                DrawEllipse(new Vector2(cx, top - (ry * 0.02f)), hw * 0.82f, ry * 0.4f, hatColor);
                DrawRect(new Rect2(cx - (hw * 0.8f), top + (ry * 0.12f), hw * 1.6f, 3.5f), accent);
                break;

            case "hat_tophat":
                Color topHat = Darken(suit, 0.42f);
                DrawRect(new Rect2(cx - (hw * 1.05f), top - (ry * 0.3f), hw * 2.1f, ry * 0.6f), topHat);
                DrawRect(new Rect2(cx - (hw * 1.05f), top - (ry * 0.3f), hw * 2.1f, ry * 0.6f), accent, false, 1f);
                DrawEllipse(new Vector2(cx, top + (ry * 0.3f)), hw * 1.42f, ry * 0.11f, topHat);
                DrawRect(new Rect2(cx - (hw * 1.03f), top + (ry * 0.16f), hw * 2.06f, 4f), accent);
                break;

            case "hat_miter":
                Vector2[] miter =
                {
                    new(cx - (hw * 0.72f), top + (ry * 0.26f)),
                    new(cx - (hw * 0.54f), top - (ry * 0.36f)),
                    new(cx, top - (ry * 0.64f)),
                    new(cx + (hw * 0.54f), top - (ry * 0.36f)),
                    new(cx + (hw * 0.72f), top + (ry * 0.26f)),
                };
                DrawColoredPolygon(miter, MiterColor);
                DrawPolyline(
                    new[]
                    {
                        miter[0], miter[1], miter[2], miter[3], miter[4], miter[0],
                    },
                    accent,
                    1.5f);
                DrawLine(new Vector2(cx, top - (ry * 0.6f)), new Vector2(cx, top + (ry * 0.24f)), accent, 1.8f);
                DrawLine(
                    new Vector2(cx - (hw * 0.52f), top + (ry * 0.04f)),
                    new Vector2(cx + (hw * 0.52f), top + (ry * 0.04f)),
                    accent,
                    1.8f);
                break;
        }
    }

    private void DrawAntenna(float cx, float cy, float rx, float ry, PilotAppearance appearance, Color accent)
    {
        string id = appearance.AntennaId;
        if (id == PilotCosmeticCatalog.AntennaNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        if (id == "antenna_twin")
        {
            DrawAntennaRod(
                new Vector2(cx - (rx * 0.4f), cy - (ry * 0.84f)),
                new Vector2(cx - (rx * 0.56f), cy - (ry * 1.32f)),
                accent);
            DrawAntennaRod(
                new Vector2(cx + (rx * 0.4f), cy - (ry * 0.84f)),
                new Vector2(cx + (rx * 0.56f), cy - (ry * 1.32f)),
                accent);
            return;
        }

        float lift = id == "antenna_tall" ? 1.52f : 1.18f;
        Vector2 basePoint = new(cx + (rx * 0.42f), cy - (ry * 0.84f));
        Vector2 endPoint = new(cx + (rx * 0.58f), cy - (ry * lift));
        DrawAntennaRod(basePoint, endPoint, accent);
    }

    private void DrawAntennaRod(Vector2 start, Vector2 end, Color accent)
    {
        DrawLine(start, end, AntennaColor, 2f);
        DrawEllipse(end, 4.8f, 4.8f, WithAlpha(accent, 0.28f));
        DrawEllipse(end, 3f, 3f, accent);
    }

    // ------------------------------------------------------------------ Геометрия и ввод

    private PilotEditorParameter SelectedParameter()
    {
        IReadOnlyList<PilotEditorParameter> all = PilotEditorCatalog.AllParameters;
        if (all.Count == 0)
        {
            return PilotEditorParameter.Shape;
        }

        int index = Math.Clamp(_selectedIndex, 0, all.Count - 1);
        return all[index];
    }

    private void ApplyAppearanceToStore()
    {
        _appearance.Normalize();
        PlayerProfileStore.Replace(_appearance);
        _statusLeft = 0f;
    }

    private void AdjustWithFeedback(int direction)
    {
        bool changed = AdjustValue(direction);
        AudioDirector.PlayUi(changed ? UiCue.Click : UiCue.Hover, -4f);
    }

    private void ActivateWithFeedback()
    {
        bool changed = ActivateSelected();
        AudioDirector.PlayUi(changed ? UiCue.Confirm : UiCue.Click, -4f);
    }

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusFlashSeconds;
    }

    private void UpdateHover(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        int button = 0;
        if (GetCloseButtonRect(panel).HasPoint(position))
        {
            button = 1;
        }
        else if (GetSaveButtonRect(panel).HasPoint(position))
        {
            button = 2;
        }
        else if (GetResetButtonRect(panel).HasPoint(position))
        {
            button = 3;
        }

        int row = button == 0 ? FindRowAt(position) : -1;
        if (row != _hoverRow || button != _hoverButton)
        {
            _hoverRow = row;
            _hoverButton = button;
            QueueRedraw();
        }
    }

    private int FindRowAt(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        float listX = panel.Position.X + HeaderPaddingX;
        float listRight = panel.Position.X + LeftDividerOffset - 10f;
        if (position.X < listX || position.X > listRight || position.Y < contentTop || position.Y > contentBottom)
        {
            return -1;
        }

        List<RowLayout> rows = BuildRows(out _);
        foreach (RowLayout row in rows)
        {
            if (row.Parameter is null)
            {
                continue;
            }

            float rowTop = contentTop + row.Top - _scrollPx;
            if (position.Y >= rowTop && position.Y < rowTop + row.Height)
            {
                return row.ParameterIndex;
            }
        }

        return -1;
    }

    private List<RowLayout> BuildRows(out float totalHeight)
    {
        var rows = new List<RowLayout>(48);
        float y = 0f;
        int parameterIndex = 0;
        foreach (PilotEditorSection section in PilotEditorCatalog.Sections)
        {
            rows.Add(new RowLayout(null, -1, section.Title, y, SectionHeight));
            y += SectionHeight;
            foreach (PilotEditorParameter parameter in section.Parameters)
            {
                rows.Add(new RowLayout(parameter, parameterIndex, string.Empty, y, RowHeight));
                y += RowHeight;
                parameterIndex++;
            }

            y += SectionGap;
        }

        totalHeight = y;
        return rows;
    }

    private float ComputeContentAreaHeight()
    {
        Rect2 panel = GetPanelRect();
        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        return Math.Max(1f, contentBottom - contentTop);
    }

    private float ComputeMaxScroll()
    {
        BuildRows(out float totalHeight);
        return Math.Max(0f, MathF.Ceiling(totalHeight - ComputeContentAreaHeight()));
    }

    private void EnsureSelectionVisible()
    {
        List<RowLayout> rows = BuildRows(out float totalHeight);
        float contentHeight = ComputeContentAreaHeight();
        _maxScrollPx = Math.Max(0f, MathF.Ceiling(totalHeight - contentHeight));
        foreach (RowLayout row in rows)
        {
            if (row.ParameterIndex != _selectedIndex || row.Parameter is null)
            {
                continue;
            }

            float top = row.Top;
            float bottom = row.Top + row.Height;
            if (top < _scrollPx)
            {
                _scrollPx = top;
            }
            else if (bottom > _scrollPx + contentHeight)
            {
                _scrollPx = bottom - contentHeight;
            }

            break;
        }

        _scrollPx = Math.Clamp(_scrollPx, 0f, _maxScrollPx);
    }

    private Rect2 GetPanelRect()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        return new Rect2(
            PanelMargin,
            PanelMargin,
            Math.Max(0f, size.X - (PanelMargin * 2f)),
            Math.Max(0f, size.Y - (PanelMargin * 2f)));
    }

    private static Rect2 GetCloseButtonRect(Rect2 panel)
        => new(
            panel.Position.X + panel.Size.X - HeaderPaddingX - CloseButtonWidth,
            panel.Position.Y + CloseButtonTopGap,
            CloseButtonWidth,
            ButtonHeight);

    private static Rect2 GetSaveButtonRect(Rect2 panel)
    {
        float rightX = panel.Position.X + LeftDividerOffset + ColumnGap;
        float rightWidth = panel.Position.X + panel.Size.X - HeaderPaddingX - rightX;
        float width = MathF.Floor((rightWidth - ButtonGap) * 0.54f);
        float y = panel.Position.Y + panel.Size.Y - ContentBottomInset - ButtonHeight;
        return new Rect2(rightX, y, width, ButtonHeight);
    }

    private static Rect2 GetResetButtonRect(Rect2 panel)
    {
        float rightX = panel.Position.X + LeftDividerOffset + ColumnGap;
        float rightWidth = panel.Position.X + panel.Size.X - HeaderPaddingX - rightX;
        float saveWidth = MathF.Floor((rightWidth - ButtonGap) * 0.54f);
        float y = panel.Position.Y + panel.Size.Y - ContentBottomInset - ButtonHeight;
        return new Rect2(rightX + saveWidth + ButtonGap, y, rightWidth - saveWidth - ButtonGap, ButtonHeight);
    }

    // ------------------------------------------------------------------ Примитивы рисования

    private void DrawEllipse(Vector2 center, float rx, float ry, Color color, int segments = PreviewSegments)
    {
        if (rx <= 0.01f || ry <= 0.01f)
        {
            return;
        }

        var points = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float angle = MathF.Tau * i / segments;
            points[i] = new Vector2(center.X + (MathF.Cos(angle) * rx), center.Y + (MathF.Sin(angle) * ry));
        }

        DrawColoredPolygon(points, color);
    }

    private void DrawEllipseOutline(Vector2 center, float rx, float ry, Color color, float width, int segments = PreviewSegments)
    {
        if (rx <= 0.01f || ry <= 0.01f)
        {
            return;
        }

        var points = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float angle = MathF.Tau * (i % segments) / segments;
            points[i] = new Vector2(center.X + (MathF.Cos(angle) * rx), center.Y + (MathF.Sin(angle) * ry));
        }

        DrawPolyline(points, color, width);
    }

    private static Color Darken(Color color, float factor)
        => new(
            Math.Clamp(color.R * factor, 0f, 1f),
            Math.Clamp(color.G * factor, 0f, 1f),
            Math.Clamp(color.B * factor, 0f, 1f),
            color.A);

    private static Color Lighten(Color color, float amount)
        => color.Lerp(Colors.White, Math.Clamp(amount, 0f, 1f));

    private static Color WithAlpha(Color color, float alpha)
        => new(color.R, color.G, color.B, Math.Clamp(alpha, 0f, 1f));

    private static float ShapeWidthFactor(PilotBodyShape shape) => shape switch
    {
        PilotBodyShape.Tall => 0.88f,
        PilotBodyShape.Squat => 1.14f,
        PilotBodyShape.Pear => 1.05f,
        _ => 1.0f,
    };

    private static float ShapeHeightFactor(PilotBodyShape shape) => shape switch
    {
        PilotBodyShape.Tall => 1.18f,
        PilotBodyShape.Squat => 0.86f,
        PilotBodyShape.Pear => 1.0f,
        _ => 1.0f,
    };

    private static List<string> WrapLines(Font font, string text, float maxWidth, int fontSize, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0f || maxLines <= 0)
        {
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
                if (lines.Count >= maxLines)
                {
                    return lines;
                }
            }

            current = word;
        }

        if (current.Length > 0 && lines.Count < maxLines)
        {
            lines.Add(current);
        }

        return lines;
    }
}
