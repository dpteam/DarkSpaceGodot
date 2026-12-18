using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.Quests;
using DarkSpace.Core.UI;
using DarkSpace.UI.Hud;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay.Quests;

/// <summary>Куда прижимать плашку журнала: полёт (левая колонка) или хаб станции.</summary>
public enum QuestHudPlacement
{
    /// <summary>Полёт/поверхность: свободная левая зона между системами и чатом.</summary>
    Flight,

    /// <summary>Хаб станции: левая колонка под онбордингом.</summary>
    Station,
}

/// <summary>
/// Компактная HUD-плашка заданий: видимая подсказка клавиши журнала, счётчики активных/отслеживаемых
/// и текущая цель отслеживаемого задания. Не перехватывает ввод.
/// </summary>
/// <remarks>
/// <para>
/// Плашка только читает <see cref="QuestRuntime"/> и банк наград <c>GameContext.QuestRewards</c>
/// (через <see cref="QuestRuntime"/>-события) — состояние мира не меняет. Хост задаёт
/// <see cref="CanShow"/> (например, «нет открытых модалок») и <see cref="Placement"/>.
/// </para>
/// <para>
/// Раскладка 640×480: в полёте зона ниже панели систем и выше чата, в хабе — под карточкой
/// онбординга; обе зоны не пересекаются с зарезервированными зонами HUD.
/// </para>
/// </remarks>
public partial class QuestHudPrompt : Control
{
    private const float FlightX = 8f;
    private const float FlightY = 276f;
    private const float FlightWidth = 340f;
    private const float StationX = 8f;
    private const float StationY = 144f;
    private const float StationWidth = 316f;
    private const float PanelHeight = 36f;
    private const int TitleFont = 9;
    private const int LineFont = 8;

    private QuestRuntime? _runtime;

    /// <summary>Дополнительное условие показа (модалки, пауза, старт сцены).</summary>
    public Func<bool>? CanShow { get; set; }

    /// <summary>Поставщик игрового времени для тика сроков заданий (0/отрицательное — нет времени).</summary>
    public Func<double>? SimTimeProvider { get; set; }

    /// <summary>Прижатие плашки к зоне полёта или хаба.</summary>
    public QuestHudPlacement Placement { get; set; } = QuestHudPlacement.Flight;

    /// <summary>Хост скрывает плашку, не трогая рантайм.</summary>
    public bool Suppressed { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        SetProcess(true);
    }

    /// <summary>Подключает рантайм заданий (повторный вызов переподписывается безопасно).</summary>
    /// <param name="runtime">Рантайм заданий или <see langword="null"/>.</param>
    public void Attach(QuestRuntime? runtime)
    {
        if (ReferenceEquals(_runtime, runtime))
        {
            return;
        }

        if (_runtime is not null)
        {
            _runtime.Changed -= OnRuntimeChanged;
        }

        _runtime = runtime;
        if (_runtime is not null)
        {
            _runtime.Changed += OnRuntimeChanged;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_runtime is not null)
        {
            _runtime.Changed -= OnRuntimeChanged;
            _runtime = null;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        HudSettingsAccess.ApplyOpacity(this);
        if (SimTimeProvider is not null && _runtime is not null)
        {
            double simTime = SimTimeProvider();
            if (simTime > 0.0)
            {
                _runtime.AdvanceTime(simTime);
            }
        }

        if (!Suppressed && ShouldShow())
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!ShouldShow())
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null || _runtime is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        float x = Placement == QuestHudPlacement.Station ? StationX : FlightX;
        float y = Placement == QuestHudPlacement.Station ? StationY : FlightY;
        float width = Math.Min(Placement == QuestHudPlacement.Station ? StationWidth : FlightWidth, Math.Max(120f, size.X - x - 8f));
        var panel = new Rect2(x, y, width, PanelHeight);
        DrawRect(panel, new Color(0.02f, 0.05f, 0.04f, 0.82f));
        DrawRect(panel, RunUiFormat.WithAlpha(RunUiFormat.Green, 0.55f), false, 1f);
        DrawRect(new Rect2(panel.Position.X, panel.Position.Y, 3f, panel.Size.Y), RunUiFormat.Green);

        string glyph = Controls.Glyph(InputAction.QuestJournal);
        string summary = _runtime.BuildJournalSummary();
        string first = string.IsNullOrEmpty(glyph)
            ? "ЖУРНАЛ ЗАДАНИЙ · " + summary
            : "[" + glyph + "] ЖУРНАЛ ЗАДАНИЙ · " + summary;
        DrawString(
            font,
            new Vector2(panel.Position.X + 8f, panel.Position.Y + 14f),
            RunUiFormat.FitSingleLine(font, first, panel.Size.X - 14f, TitleFont),
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            RunUiFormat.Green);

        string second;
        QuestWaypoint? waypoint = _runtime.TrackedWaypoint();
        if (waypoint is not null)
        {
            second = "◆ " + waypoint.Title
                + (string.IsNullOrEmpty(waypoint.ObjectiveText) ? string.Empty : ": " + waypoint.ObjectiveText);
        }
        else
        {
            second = "Активных заданий нет — загляните к NPC или на доску.";
        }

        DrawString(
            font,
            new Vector2(panel.Position.X + 8f, panel.Position.Y + 27f),
            RunUiFormat.FitSingleLine(font, second, panel.Size.X - 14f, LineFont),
            HorizontalAlignment.Left,
            -1f,
            LineFont,
            waypoint is null ? RunUiFormat.TextDim : RunUiFormat.Cyan);
    }

    private bool ShouldShow()
    {
        if (Suppressed || _runtime is null || _runtime.IsJournalOpen)
        {
            return false;
        }

        // Настройки HUD («ИНТЕРФЕЙС / HUD»): трекер можно выключить целиком или оставить
        // только одну строку смены в минимальном режиме. Хост по-прежнему задаёт CanShow.
        if (!HudVisibilityPolicy.ShowQuestTracker(HudSettingsAccess.Current))
        {
            return false;
        }

        if (CanShow is not null && !CanShow())
        {
            return false;
        }

        return Visible;
    }

    private void OnRuntimeChanged() => QueueRedraw();
}