using System;
using System.Collections.Generic;
using DarkSpace.Core.Social;
using DarkSpace.Core.UI;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная панель «Сходка недели» главного меню: текущая неделя, тема, описание, цель,
/// награда, локальная доска почёта и последние печати признания.
/// </summary>
/// <remarks>
/// Вся графика рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на 640×480, без внешних ассетов. Ввод клавиатуры и
/// геймпада (назад) маршрутизирует хост — <c>MainMenu</c>; мышь (клик по кнопке «Закрыть» или
/// правый клик) обрабатывается в <c>_GuiInput</c> и поднимает <see cref="CloseRequested"/>.
/// </remarks>
public partial class WeeklyGatheringPanel : Control, IUiHandTarget
{
    /// <summary>Пользователь запросил закрыть панель (кнопка мышью, правый клик).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelMargin = 14f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentTopOffset = 62f;
    private const float FooterLineFromBottom = 34f;
    private const float CloseButtonWidth = 118f;
    private const float CloseButtonHeight = 20f;
    private const float CloseButtonRightGap = 14f;
    private const float CloseButtonBottomGap = 8f;
    private const float LeftColumnDividerOffset = 366f;
    private const float ColumnGap = 14f;

    private const int HeaderTitleFont = 18;
    private const int HeaderSubtitleFont = 10;
    private const int HeaderCodeFont = 13;
    private const int GatheringTitleFont = 14;
    private const int SectionFont = 11;
    private const int BodyFont = 11;
    private const int SmallFont = 10;
    private const int SealTitleFont = 11;
    private const int HintsFont = 11;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.25f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color LongHaulColor = new(1f, 0.6f, 0.25f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);

    private WeeklyGathering? _gathering;
    private readonly PointerGestureTracker _touch = new();
    private bool _closeHover;
    private bool _open;

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Поставщик абсолютного номера недели; по умолчанию — локальная дата на границе UI.</summary>
    public Func<int> WeekNumberProvider { get; set; } = WeeklyGatheringStore.CurrentWeekNumber;

    /// <summary>Поставщик мирового сида; по умолчанию — сид текущей сессии <see cref="GameContext"/>.</summary>
    public Func<ulong> WorldSeedProvider { get; set; } = () => GameContext.GetOrCreate().WorldSeed;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_closeHover)
            {
                _closeHover = false;
                QueueRedraw();
            }
        };
    }

    /// <summary>Открывает панель, заново вычисляя сходку текущей недели и освежая доску почёта.</summary>
    public void Open()
    {
        int weekNumber = WeekNumberProvider();
        ulong worldSeed = WorldSeedProvider();
        _gathering = WeeklyGatheringGenerator.Generate(weekNumber, worldSeed);
        _ = WeeklyGatheringStore.Store;
        _touch.Reset();
        _closeHover = false;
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
        });
    }

    /// <summary>Закрывает панель и сбрасывает отложенную запись доски почёта на диск.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _touch.Reset();
        _closeHover = false;
        WeeklyGatheringStore.SaveNowIfDirty();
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

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        WeeklyGatheringStore.Tick(delta);
        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            EmitSignal(SignalName.CloseRequested);
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible || @event is not (InputEventScreenTouch or InputEventScreenDrag))
        {
            return;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is { } value)
        {
            if (value.Kind == PointerGestureKind.Tap
                && IsOnCloseButton(new Vector2(value.X, value.Y), touch: true))
            {
                EmitSignal(SignalName.CloseRequested);
            }
            else if (value.Kind == PointerGestureKind.LongPress)
            {
                EmitSignal(SignalName.CloseRequested);
            }
        }

        GetViewport().SetInputAsHandled();
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private bool IsOnCloseButton(Vector2 position, bool touch)
    {
        Rect2 rect = GetCloseButtonRect(GetPanelRect());
        return touch
            ? rect.ExpandToTouch().HasPoint(position)
            : rect.Grow(4f).HasPoint(position);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        // В «Сходке» кликабельна только кнопка закрытия, остальное — текст приглашения.
        return IsOnCloseButton(localPosition, touch: false);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        WeeklyGatheringStore.SaveNowIfDirty();
        base._ExitTree();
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
            bool hover = IsOnCloseButton(motion.Position, touch: false);
            if (hover != _closeHover)
            {
                _closeHover = hover;
                QueueRedraw();
            }

            return;
        }

        if (@event is not InputEventMouseButton { Pressed: true } mouse)
        {
            return;
        }

        bool onCloseButton = mouse.ButtonIndex == MouseButton.Left
            && IsOnCloseButton(mouse.Position, touch: false);
        if (onCloseButton || mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
        }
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
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + HeaderPaddingX, footerLineY),
            new Vector2(panel.Position.X + panel.Size.X - HeaderPaddingX, footerLineY),
            FooterLineColor,
            1f);

        if (_gathering is null)
        {
            DrawString(
                font,
                new Vector2(panel.Position.X + HeaderPaddingX, contentTop + 16f),
                Controls.Format("Данные сходки недоступны. Нажмите {back}, чтобы вернуться."),
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                PsxMenuTheme.TextDim);
            DrawFooter(font, panel);
            return;
        }

        DrawGatheringColumn(font, panel, _gathering, contentTop, footerLineY);
        DrawHonorBoard(font, panel, contentTop, footerLineY);
        DrawFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 28f),
            "СХОДКА НЕДЕЛИ",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(right - 200f, panel.Position.Y + 26f),
            _gathering?.Code ?? "СХ----",
            HorizontalAlignment.Right,
            200f,
            HeaderCodeFont,
            PsxMenuTheme.Cyan);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 45f),
            "Архитектор-16 · отдел пропаганды · без штрафов за пропуск",
            HorizontalAlignment.Left,
            -1f,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 52f),
            new Vector2(right, panel.Position.Y + 52f),
            HeaderLineColor,
            1f);
    }

    private void DrawGatheringColumn(Font font, Rect2 panel, WeeklyGathering gathering, float contentTop, float footerLineY)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float dividerX = panel.Position.X + LeftColumnDividerOffset;
        float width = dividerX - left - ColumnGap;
        DrawLine(
            new Vector2(dividerX, contentTop),
            new Vector2(dividerX, footerLineY - 6f),
            DividerColor,
            1f);

        float y = contentTop + 16f;
        DrawString(
            font,
            new Vector2(left, y),
            RunUiFormat.FitSingleLine(font, gathering.Title, width, GatheringTitleFont),
            HorizontalAlignment.Left,
            -1f,
            GatheringTitleFont,
            Yellow);

        y += 18f;
        DrawString(
            font,
            new Vector2(left, y),
            RunUiFormat.FitSingleLine(font, $"{gathering.ThemeTitle} · {gathering.ModifierTitle}", width, SectionFont),
            HorizontalAlignment.Left,
            -1f,
            SectionFont,
            PsxMenuTheme.Cyan);

        y += 18f;
        List<string> description = WrapLines(font, gathering.Description, width, BodyFont, 4);
        for (int i = 0; i < description.Count; i++)
        {
            DrawString(
                font,
                new Vector2(left, y),
                RunUiFormat.FitSingleLine(font, description[i], width, BodyFont),
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                PsxMenuTheme.TextMain);
            y += 14f;
        }

        y += 6f;
        DrawString(font, new Vector2(left, y), "ЦЕЛЬ СХОДКИ", HorizontalAlignment.Left, -1f, SectionFont, PsxMenuTheme.Green);
        y += 15f;
        DrawString(font, new Vector2(left, y), RunUiFormat.FitSingleLine(font, $"Система: «{gathering.TargetSystem}»", width, BodyFont), HorizontalAlignment.Left, -1f, BodyFont, PsxMenuTheme.TextMain);
        y += 14f;
        DrawString(font, new Vector2(left, y), RunUiFormat.FitSingleLine(font, $"Планета: «{gathering.TargetPlanet}»", width, BodyFont), HorizontalAlignment.Left, -1f, BodyFont, PsxMenuTheme.TextMain);
        y += 14f;
        DrawString(font, new Vector2(left, y), RunUiFormat.FitSingleLine(font, $"Товар: «{gathering.TargetCommodity}»", width, BodyFont), HorizontalAlignment.Left, -1f, BodyFont, PsxMenuTheme.TextMain);

        y += 20f;
        DrawString(
            font,
            new Vector2(left, y),
            RunUiFormat.FitSingleLine(font, $"НАГРАДА: {gathering.RewardGlyph} {gathering.RewardTitle}", width, SectionFont),
            HorizontalAlignment.Left,
            -1f,
            SectionFont,
            Yellow);

        y += 15f;
        List<string> rewardLines = WrapLines(font, gathering.RewardDescription, width, SmallFont, 2);
        for (int i = 0; i < rewardLines.Count; i++)
        {
            DrawString(
                font,
                new Vector2(left, y),
                RunUiFormat.FitSingleLine(font, rewardLines[i], width, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                PsxMenuTheme.TextDim);
            y += 13f;
        }

        y += 3f;
        List<string> catchUpLines = WrapLines(font, WeeklyGathering.CatchUpNote, width, SmallFont, 2);
        for (int i = 0; i < catchUpLines.Count; i++)
        {
            DrawString(
                font,
                new Vector2(left, y),
                RunUiFormat.FitSingleLine(font, catchUpLines[i], width, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                PsxMenuTheme.Green);
            y += 13f;
        }
    }

    private void DrawHonorBoard(Font font, Rect2 panel, float contentTop, float footerLineY)
    {
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float x = panel.Position.X + LeftColumnDividerOffset + ColumnGap;
        float width = right - x;
        float y = contentTop + 16f;

        DrawString(font, new Vector2(x, y), "ДОСКА ПОЧЁТА · ЛОКАЛЬНО", HorizontalAlignment.Left, -1f, SealTitleFont, PsxMenuTheme.Green);
        y += 17f;
        WeeklyBoardState board = WeeklyGatheringStore.Board;
        if (board.IsEmpty)
        {
            DrawString(font, new Vector2(x, y), "Пока пусто.", HorizontalAlignment.Left, -1f, BodyFont, Yellow);
            y += 16f;
            List<string> emptyLines = WrapLines(
                font,
                "Завершите смену — здесь появится печать признания, рекорд и запись о сходке.",
                width,
                SmallFont,
                4);
            for (int i = 0; i < emptyLines.Count; i++)
            {
                DrawString(
                    font,
                    new Vector2(x, y),
                    RunUiFormat.FitSingleLine(font, emptyLines[i], width, SmallFont),
                    HorizontalAlignment.Left,
                    -1f,
                    SmallFont,
                    PsxMenuTheme.TextDim);
                y += 13f;
            }

            return;
        }

        WeeklyRunRecord? best = board.BestByEarned;
        if (best is not null)
        {
            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, $"Лучший рейс: {RunUiFormat.Integer(best.EarnedCredits)} кр", width, BodyFont),
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                Yellow);
            y += 14f;
        }

        WeeklyRunRecord? bestProfit = board.BestByTradeProfit;
        if (bestProfit is not null && bestProfit.TradeProfitCredits > 0.5)
        {
            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, $"Лучшая прибыль: {RunUiFormat.Integer(bestProfit.TradeProfitCredits)} кр", width, BodyFont),
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                PsxMenuTheme.TextMain);
            y += 14f;
        }

        y += 6f;
        DrawString(font, new Vector2(x, y), "ПОСЛЕДНИЕ ПЕЧАТИ", HorizontalAlignment.Left, -1f, SmallFont, PsxMenuTheme.Cyan);
        y += 16f;
        int shown = 0;
        for (int i = 0; i < board.Runs.Count && shown < 4 && y < footerLineY - 28f; i++)
        {
            WeeklyRunRecord run = board.Runs[i];
            RecognitionSeal seal = RecognitionSealCatalog.Get(run.SealKind);
            Color color = SealColor(run.SealKind);
            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, $"{seal.Glyph} {seal.Title}", width, SealTitleFont),
                HorizontalAlignment.Left,
                -1f,
                SealTitleFont,
                color);
            y += 13f;
            string details = $"{run.WeekCode} · {RunUiFormat.Integer(run.EarnedCredits)} кр · смена {run.RunIndex + 1}";
            DrawString(
                font,
                new Vector2(x + 12f, y),
                RunUiFormat.FitSingleLine(font, details, width - 12f, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                PsxMenuTheme.TextDim);
            y += 17f;
            shown++;
        }
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + panel.Size.Y - 12f),
            Controls.Format("{back} — назад · мышь: кнопка ЗАКРЫТЬ / ПКМ · тач: удержание"),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            PsxMenuTheme.TextDim);

        Rect2 closeButton = GetCloseButtonRect(panel);
        DrawRect(closeButton, _closeHover ? PsxMenuTheme.HoverBg : ButtonBackground);
        DrawRect(closeButton, _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan, false, _closeHover ? 2f : 1f);
        DrawString(
            font,
            new Vector2(closeButton.Position.X, closeButton.Position.Y + 14f),
            "ЗАКРЫТЬ",
            HorizontalAlignment.Center,
            closeButton.Size.X,
            HintsFont,
            _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan);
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
            panel.Position.X + panel.Size.X - CloseButtonWidth - CloseButtonRightGap,
            panel.Position.Y + panel.Size.Y - CloseButtonHeight - CloseButtonBottomGap,
            CloseButtonWidth,
            CloseButtonHeight);

    private static Color SealColor(RecognitionSealKind kind) => kind switch
    {
        RecognitionSealKind.Contract => PsxMenuTheme.Green,
        RecognitionSealKind.Profit => Yellow,
        RecognitionSealKind.Research => PsxMenuTheme.Cyan,
        RecognitionSealKind.LongHaul => LongHaulColor,
        _ => PsxMenuTheme.TextDim,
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
