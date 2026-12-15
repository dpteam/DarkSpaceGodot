using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Social;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Экран «Полётный лист» (дебрифинг смены): показывается поверх полёта, когда смена закрыта
/// (<c>Run.Status != Active</c>). Содержит статус, квоту, статистику рейса, репутацию, звание
/// и подсказки <c>Enter</c> — «Ещё рейс» / <c>Esc</c> — «В меню».
/// </summary>
/// <remarks>
/// Все цифры берутся из <see cref="Snapshot"/> (<see cref="RunSnapshot"/> + топливо/кредиты/трюм
/// корабля). Ввод обрабатывает вид полёта: панель только рисует и блокирует полётные команды.
/// </remarks>
public partial class RunSummaryPanel : Control
{
    private const float PanelX = 24f;
    private const float PanelY = 14f;
    private const float PanelW = 592f;
    private const float PanelH = 452f;
    private const int TitleFont = 14;
    private const int HeadlineFont = 26;
    private const int VerdictFont = 11;
    private const int QuotaFont = 12;
    private const int StatFont = 11;
    private const int StatStep = 19;
    private const int RankFont = 13;
    private const int SealTitleFont = 11;
    private const int SealTextFont = 10;
    private const int SealGlyphFont = 18;
    private const int ButtonFont = 13;
    private const float SealBoxTop = 346f;
    private const float SealBoxHeight = 54f;
    private static readonly Color LongHaulSealColor = new(1f, 0.6f, 0.25f);

    private SimulationSnapshot? _snapshot;
    private RecognitionSeal _seal = RecognitionSeal.None;
    private WeeklyGathering? _gathering;
    private bool _socialCached;
    private ulong _socialRunSeed;
    private int _socialRunIndex;
    private RunStatus _socialStatus;

    /// <summary>Последний дискретный снимок симуляции (источник итогов смены).</summary>
    /// <remarks>
    /// Присвоение обновляет печать признания и строку сходки; для закрытой смены один раз
    /// записывает итог в локальную доску почёта (без влияния на снимок и симуляцию).
    /// </remarks>
    public SimulationSnapshot? Snapshot
    {
        get => _snapshot;
        set
        {
            _snapshot = value;
            UpdateSocialState(value);
        }
    }

    /// <summary>Прогресс удержания выхода в меню 0..1 (0 — не показывать).</summary>
    public float HoldProgress { get; set; }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        WeeklyGatheringStore.Tick(delta);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        WeeklyGatheringStore.SaveNowIfDirty();
        base._ExitTree();
    }

    private void UpdateSocialState(SimulationSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            _seal = RecognitionSeal.None;
            _gathering = null;
            _socialCached = false;
            return;
        }

        RunSnapshot run = snapshot.Run;
        bool sameRun = _socialCached
            && _socialRunSeed == run.RunSeed
            && _socialRunIndex == run.RunIndex
            && _socialStatus == run.Status;
        if (sameRun)
        {
            return;
        }

        _socialCached = true;
        _socialRunSeed = run.RunSeed;
        _socialRunIndex = run.RunIndex;
        _socialStatus = run.Status;
        _seal = RecognitionSealCatalog.Evaluate(run);
        if (run.Status == RunStatus.Active)
        {
            return;
        }

        int weekNumber = WeeklyGatheringStore.CurrentWeekNumber();
        WeeklyGatheringStore.RecordRun(snapshot, weekNumber);
        _gathering = WeeklyGatheringGenerator.Generate(weekNumber, snapshot.WorldSeed);
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = Snapshot;
        if (snapshot is null)
        {
            return;
        }

        Font font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), new Color(0f, 0f, 0f, 0.82f));
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, RunUiFormat.PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(panel, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.55f), false, 1f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), RunUiFormat.DimBorder, false, 1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        float h = panel.Size.Y;
        RunSnapshot run = snapshot.Run;

        // Заголовок.
        DrawString(
            font,
            new Vector2(x + 18f, y + 27f),
            $"ПОЛЁТНЫЙ ЛИСТ · СМЕНА {run.RunIndex + 1}",
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(x + w - 188f, y + 27f),
            $"СИД {run.RunSeed & 0xFFFFFFUL:X6}",
            HorizontalAlignment.Right,
            170f,
            StatFont,
            RunUiFormat.TextDim);
        DrawLine(new Vector2(x + 12f, y + 37f), new Vector2(x + w - 12f, y + 37f), RunUiFormat.DimBorder, 1f);

        // Крупный статус и вердикт капитана.
        Color statusColor = RunUiFormat.StatusColor(run.Status);
        string headline = run.Status switch
        {
            RunStatus.QuotaMet => "КВОТА ВЫПОЛНЕНА",
            RunStatus.TimeExpired => "ВРЕМЯ ВЫШЛО",
            RunStatus.ShipDestroyed => "КОРАБЛЬ УНИЧТОЖЕН",
            RunStatus.Abandoned => "СМЕНА ПРЕРВАНА",
            _ => "СМЕНА ЗАКРЫТА",
        };
        DrawString(
            font,
            new Vector2(x + 20f, y + 74f),
            headline,
            HorizontalAlignment.Center,
            w - 40f,
            HeadlineFont,
            statusColor);

        string verdict = run.Status switch
        {
            RunStatus.QuotaMet => "Великий Архитектор доволен. По документам.",
            RunStatus.TimeExpired => "Великий Архитектор сделал бэкап вашей репутации. Когда-нибудь восстановит.",
            RunStatus.ShipDestroyed => "Корабль — в утиль, душа — в бэкап. Страховка не покрывает это.",
            RunStatus.Abandoned => "Смена прервана. В анкете это отметят как «по собственному желанию».",
            _ => string.Empty,
        };
        DrawString(
            font,
            new Vector2(x + 20f, y + 94f),
            RunUiFormat.FitSingleLine(font, verdict, w - 46f, VerdictFont),
            HorizontalAlignment.Center,
            w - 40f,
            VerdictFont,
            RunUiFormat.TextMain);

        // Блок квоты с прогресс-баром.
        var quotaBox = new Rect2(x + 18f, y + 104f, w - 36f, 54f);
        DrawRect(quotaBox, new Color(0.025f, 0.037f, 0.06f, 0.9f));
        DrawRect(quotaBox, RunUiFormat.DimBorder, false, 1f);
        bool quotaDone = run.EarnedCredits >= run.QuotaCredits;
        string quotaText =
            $"Квота: {RunUiFormat.Integer(run.EarnedCredits)} / {RunUiFormat.Integer(run.QuotaCredits)} кр";
        DrawString(
            font,
            new Vector2(quotaBox.Position.X + 12f, quotaBox.Position.Y + 21f),
            quotaText,
            HorizontalAlignment.Left,
            -1f,
            QuotaFont,
            RunUiFormat.TextMain);
        DrawString(
            font,
            new Vector2(quotaBox.Position.X + quotaBox.Size.X - 172f, quotaBox.Position.Y + 21f),
            quotaDone ? "ВЫПОЛНЕНА" : "НЕ ВЫПОЛНЕНА",
            HorizontalAlignment.Right,
            160f,
            QuotaFont,
            quotaDone ? RunUiFormat.Green : RunUiFormat.Yellow);

        float barX = quotaBox.Position.X + 12f;
        float barY = quotaBox.Position.Y + 31f;
        float barW = quotaBox.Size.X - 24f;
        const float barH = 14f;
        DrawRect(new Rect2(barX, barY, barW, barH), new Color(0f, 0f, 0f, 0.65f));
        DrawRect(new Rect2(barX, barY, barW, barH), RunUiFormat.DimBorder, false, 1f);
        float quotaFraction = run.QuotaCredits > 0.0
            ? (float)Math.Clamp(run.EarnedCredits / run.QuotaCredits, 0.0, 1.0)
            : 1f;
        if (quotaFraction > 0f)
        {
            Color fill = quotaDone ? RunUiFormat.Green : run.EarnedCredits > 0.0 ? RunUiFormat.Yellow : RunUiFormat.Red;
            DrawRect(new Rect2(barX + 1f, barY + 1f, (barW - 2f) * quotaFraction, barH - 2f), fill);
        }

        // Статистика в две колонки.
        var statsBox = new Rect2(x + 18f, y + 166f, w - 36f, 146f);
        DrawRect(statsBox, new Color(0.025f, 0.037f, 0.06f, 0.9f));
        DrawRect(statsBox, RunUiFormat.DimBorder, false, 1f);

        int capacity = snapshot.TradeCargoCapacity;
        int cargoUsed = 0;
        foreach (int count in snapshot.TradeCargo.Values)
        {
            cargoUsed += count;
        }

        double maxFuel = ShipPhysicsProfile.Default.FuelMass;
        float leftX = statsBox.Position.X + 14f;
        float rightX = x + 306f;
        float statsTop = statsBox.Position.Y + 25f;

        string[] leftLines =
        {
            $"Время смены: {RunUiFormat.Time(run.ElapsedSeconds)} / {RunUiFormat.Time(run.TimeLimitSeconds)}",
            run.Status == RunStatus.TimeExpired
                ? "Осталось: 00:00 (время вышло)"
                : $"Осталось: {RunUiFormat.Time(run.TimeRemainingSeconds)}",
            $"Контракты: выполнено {run.MissionsCompleted} · провалено {run.MissionsFailed}",
            $"  просрочено {run.MissionsExpired} · расторгнуто {run.MissionsAbandoned}",
            $"Награды за контракты: {RunUiFormat.Integer(run.MissionRewardCredits)} кр",
        };
        string refuelLine = run.RefuelSpentCredits > 0.0
            ? $"Заправка: −{RunUiFormat.Integer(run.RefuelSpentCredits)} кр"
            : "Заправка: 0 кр";
        // Знак «+/−» в мелком шрифте после PS1-пикселизации может терять тонкую горизонтальную
        // черту, поэтому прибыль/убыток и репутация пишутся словами — цифры читаются однозначно.
        string tradeLine;
        if (run.TradeProfitCredits > 0.5)
        {
            tradeLine = $"Торговля: прибыль {RunUiFormat.Integer(run.TradeProfitCredits)} кр";
        }
        else if (run.TradeProfitCredits < -0.5)
        {
            tradeLine = $"Торговля: убыток {RunUiFormat.Integer(-run.TradeProfitCredits)} кр";
        }
        else
        {
            tradeLine = "Торговля: 0 кр";
        }

        string reputationLine;
        if (run.ReputationDelta > 0)
        {
            reputationLine = $"Репутация: {run.FactionName} · рост {run.ReputationDelta}";
        }
        else if (run.ReputationDelta < 0)
        {
            reputationLine = $"Репутация: {run.FactionName} · штраф {-run.ReputationDelta}";
        }
        else
        {
            reputationLine = $"Репутация: {run.FactionName} · без изменений";
        }

        string[] rightLines =
        {
            tradeLine,
            refuelLine,
            $"Топливо: {RunUiFormat.Decimal1(snapshot.Fuel)} / {RunUiFormat.Decimal1(maxFuel)} · Трюм: {cargoUsed} / {capacity}",
            $"Кредиты: {RunUiFormat.Integer(snapshot.Credits)} кр",
            reputationLine,
        };
        for (int i = 0; i < leftLines.Length; i++)
        {
            float baseline = statsTop + (i * StatStep);
            DrawString(
                font,
                new Vector2(leftX, baseline),
                RunUiFormat.FitSingleLine(font, leftLines[i], rightX - leftX - 10f, StatFont),
                HorizontalAlignment.Left,
                -1f,
                StatFont,
                i == 0 ? RunUiFormat.TextMain : RunUiFormat.TextDim);
            DrawString(
                font,
                new Vector2(rightX, baseline),
                RunUiFormat.FitSingleLine(font, rightLines[i], (statsBox.Position.X + statsBox.Size.X - 12f) - rightX, StatFont),
                HorizontalAlignment.Left,
                -1f,
                StatFont,
                i == 0 || i == 4 ? RunUiFormat.TextMain : RunUiFormat.TextDim);
        }

        // Звание, примечание и печать признания.
        DrawString(
            font,
            new Vector2(x + 28f, y + 329f),
            $"Звание: «{run.RankTitle}»",
            HorizontalAlignment.Left,
            -1f,
            RankFont,
            RunUiFormat.Cyan);
        DrawString(
            font,
            new Vector2(x + 28f, y + 344f),
            "Репутация фракции и мир сохраняются между сменами.",
            HorizontalAlignment.Left,
            -1f,
            SealTextFont,
            RunUiFormat.TextDim);

        var sealBox = new Rect2(x + 18f, y + SealBoxTop, w - 36f, SealBoxHeight);
        Color sealColor = SealColor(_seal.Kind);
        DrawRect(sealBox, new Color(0.025f, 0.037f, 0.06f, 0.9f));
        DrawRect(sealBox, sealColor, false, 1f);

        float sealTextX = sealBox.Position.X + 38f;
        float sealTextW = sealBox.Size.X - 50f;
        DrawString(
            font,
            new Vector2(sealBox.Position.X + 12f, sealBox.Position.Y + 22f),
            _seal.Glyph,
            HorizontalAlignment.Left,
            -1f,
            SealGlyphFont,
            sealColor);

        string sealTitle = _seal.Awarded
            ? $"ПЕЧАТЬ ПРИЗНАНИЯ · «{_seal.Title}»"
            : "ПЕЧАТЬ ПРИЗНАНИЯ · пока не заслужена";
        DrawString(
            font,
            new Vector2(sealTextX, sealBox.Position.Y + 15f),
            RunUiFormat.FitSingleLine(font, sealTitle, sealTextW, SealTitleFont),
            HorizontalAlignment.Left,
            -1f,
            SealTitleFont,
            sealColor);
        DrawString(
            font,
            new Vector2(sealTextX, sealBox.Position.Y + 28f),
            RunUiFormat.FitSingleLine(font, _seal.Description, sealTextW, SealTextFont),
            HorizontalAlignment.Left,
            -1f,
            SealTextFont,
            RunUiFormat.TextMain);

        string gatheringLine = _gathering is { } gathering
            ? $"Сходка недели {gathering.Code}: «{gathering.Title}» · цель: {gathering.TargetSystem} / {gathering.TargetPlanet}"
            : "Сходка недели: данные недоступны.";
        DrawString(
            font,
            new Vector2(sealTextX, sealBox.Position.Y + 41f),
            RunUiFormat.FitSingleLine(font, gatheringLine, sealTextW, SealTextFont),
            HorizontalAlignment.Left,
            -1f,
            SealTextFont,
            RunUiFormat.Cyan);

        // Кнопки-подсказки внизу.
        float buttonY = y + h - 44f;
        const float buttonH = 28f;
        float enterW = Controls.HintDevice == InputDeviceKind.KeyboardMouse ? 190f : 170f;
        float escW = Controls.HintDevice == InputDeviceKind.KeyboardMouse ? 150f : 230f;
        const float buttonGap = 14f;
        float buttonsLeft = x + ((w - (enterW + escW + buttonGap)) * 0.5f);
        var enterRect = new Rect2(buttonsLeft, buttonY, enterW, buttonH);
        var escRect = new Rect2(buttonsLeft + enterW + buttonGap, buttonY, escW, buttonH);
        DrawRect(enterRect, RunUiFormat.Highlight);
        DrawRect(enterRect, RunUiFormat.Green, false, 1.5f);
        DrawRect(escRect, new Color(0.025f, 0.037f, 0.06f, 0.9f));
        DrawRect(escRect, RunUiFormat.Cyan, false, 1f);
        if (HoldProgress > 0.001f)
        {
            float fillW = Mathf.Clamp(HoldProgress, 0f, 1f) * (escW - 4f);
            DrawRect(new Rect2(escRect.Position.X + 2f, escRect.Position.Y + buttonH - 5f, fillW, 3f), RunUiFormat.Green);
        }

        DrawString(
            font,
            new Vector2(enterRect.Position.X + 6f, enterRect.Position.Y + 19f),
            RunUiFormat.FitSingleLine(font, Controls.SummaryNextLabel(), enterW - 12f, ButtonFont),
            HorizontalAlignment.Center,
            enterW - 12f,
            ButtonFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(escRect.Position.X + 6f, escRect.Position.Y + 19f),
            RunUiFormat.FitSingleLine(font, Controls.SummaryExitLabel(), escW - 12f, ButtonFont),
            HorizontalAlignment.Center,
            escW - 12f,
            ButtonFont,
            RunUiFormat.Cyan);
    }

    private static Color SealColor(RecognitionSealKind kind) => kind switch
    {
        RecognitionSealKind.Contract => RunUiFormat.Green,
        RecognitionSealKind.Profit => RunUiFormat.Yellow,
        RecognitionSealKind.Research => RunUiFormat.Cyan,
        RecognitionSealKind.LongHaul => LongHaulSealColor,
        _ => RunUiFormat.DimBorder,
    };
}
