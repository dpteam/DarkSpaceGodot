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
/// Компактная HUD-плашка заданий: счётчики активных/отслеживаемых и текущая цель. При пустом
/// журнале плашка не висит постоянно: показывается только короткий намёк после изменения состояния.
/// </summary>
/// <remarks>
/// <para>
/// Плашка только читает <see cref="QuestRuntime"/> и банк наград <c>GameContext.QuestRewards</c>
/// (через <see cref="QuestRuntime"/>-события) — состояние мира не меняет. Хост задаёт
/// <see cref="CanShow"/> (например, «нет открытых модалок») и <see cref="Placement"/>.
/// </para>
/// <para>
/// Пустое состояние живёт окном <see cref="HudHintSchedule"/> (4–6 секунд, повтор — только после
/// изменения журнала), а не постоянной карточкой: правила вынесены в
/// <see cref="HudAmbientPolicy.ShowQuestTracker"/> и <see cref="HudAmbientPolicy.ShowEmptyQuestHint"/>.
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
    private const float HintHeight = 22f;
    private const int TitleFont = 9;
    private const int LineFont = 8;

    /// <summary>Стабильный идентификатор подсказки «журнал пуст» в расписании подсказок.</summary>
    private const string EmptyHintId = "quest-hud-empty";

    private QuestRuntime? _runtime;
    private readonly HudHintSchedule _hints = new();
    private double _time;
    private bool _hintActive;
    private int _lastRevision = -1;

    /// <summary>Дополнительное условие показа (модалки, пауза, старт сцены).</summary>
    public Func<bool>? CanShow { get; set; }

    /// <summary>Поставщик игрового времени для тика сроков заданий (0/отрицательное — нет времени).</summary>
    public Func<double>? SimTimeProvider { get; set; }

    /// <summary>Прижатие плашки к зоне полёта или хаба.</summary>
    public QuestHudPlacement Placement { get; set; } = QuestHudPlacement.Flight;

    /// <summary>Хост скрывает плашку, не трогая рантайм.</summary>
    public bool Suppressed { get; set; }

    /// <summary>
    /// Показывается ли сейчас содержимое трекера (задания есть) — для диагностики и интеграционных
    /// проверок. Короткий намёк пустого журнала сюда не входит.
    /// </summary>
    public bool HasTrackerContent => _runtime is not null
        && HudAmbientPolicy.ShowQuestTracker(_runtime.ActiveCount, _runtime.TrackedCount);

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

        // Новый рейс/станция — новое окно подсказки, старые сигнатуры не переиспользуем.
        _hints.Clear();
        _hintActive = false;
        _lastRevision = -1;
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
        // Часы подсказок локальные: они не зависят от паузы симуляции и не читают системное время.
        _time += Math.Clamp(delta, 0.0, 0.25);

        if (SimTimeProvider is not null && _runtime is not null)
        {
            double simTime = SimTimeProvider();
            if (simTime > 0.0)
            {
                _runtime.AdvanceTime(simTime);
            }
        }

        bool show = ComputeVisibility();
        if (Visible != show)
        {
            // Смена видимости очищает закэшированные команды отрисовки: раньше плашка могла
            // остаться на экране поверх открытой панели, потому что _Process не просил перерисовку.
            Visible = show;
        }

        if (show)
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

        int active = _runtime.ActiveCount;
        int tracked = _runtime.TrackedCount;
        bool hasTracker = HudAmbientPolicy.ShowQuestTracker(active, tracked);
        if (!HudAmbientPolicy.ShowQuestPanel(hostAllowed: true, active, tracked, _hintActive))
        {
            return;
        }

        float x = Placement == QuestHudPlacement.Station ? StationX : FlightX;
        float y = Placement == QuestHudPlacement.Station ? StationY : FlightY;
        float zoneWidth = Placement == QuestHudPlacement.Station ? StationWidth : FlightWidth;
        float width = Math.Min(zoneWidth, Math.Max(120f, size.X - x - 8f));
        float height = hasTracker ? PanelHeight : HintHeight;
        var panel = new Rect2(x, y, width, height);
        DrawRect(panel, new Color(0.02f, 0.05f, 0.04f, 0.82f));
        DrawRect(panel, RunUiFormat.WithAlpha(RunUiFormat.Green, 0.55f), false, 1f);
        DrawRect(new Rect2(panel.Position.X, panel.Position.Y, 3f, panel.Size.Y), RunUiFormat.Green);

        string glyph = Controls.Glyph(InputAction.QuestJournal);
        string prefix = string.IsNullOrEmpty(glyph) ? "ЖУРНАЛ ЗАДАНИЙ" : "[" + glyph + "] ЖУРНАЛ ЗАДАНИЙ";
        if (!hasTracker)
        {
            // Пустой журнал: одна короткая строка-намёк, которая убирается сама.
            string hint = prefix + " · пока пусто — NPC или доска";
            DrawString(
                font,
                new Vector2(panel.Position.X + 8f, panel.Position.Y + 14f),
                RunUiFormat.FitSingleLine(font, hint, panel.Size.X - 14f, LineFont),
                HorizontalAlignment.Left,
                HudTextFit.NoWrap,
                LineFont,
                RunUiFormat.TextDim);
            return;
        }

        string summary = "АКТИВНЫХ " + active.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " · ОТСЛЕЖИВАЕТСЯ " + tracked.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " / " + QuestLimits.MaxTracked.ToString(System.Globalization.CultureInfo.InvariantCulture);
        DrawString(
            font,
            new Vector2(panel.Position.X + 8f, panel.Position.Y + 14f),
            RunUiFormat.FitSingleLine(font, prefix + " · " + summary, panel.Size.X - 14f, TitleFont),
            HorizontalAlignment.Left,
            HudTextFit.NoWrap,
            TitleFont,
            RunUiFormat.Green);

        string second;
        QuestWaypoint? waypoint = _runtime.TrackedWaypoint();
        if (waypoint is not null)
        {
            second = "◆ " + waypoint.Title
                + (string.IsNullOrEmpty(waypoint.ObjectiveText) ? string.Empty : ": " + waypoint.ObjectiveText);
            double remaining = _runtime.TrackedDeadlineRemaining();
            if (remaining > 0.0)
            {
                // Срок виден прямо в трекере: не нужно открывать журнал, чтобы понять, успеваешь ли.
                second += " · " + QuestDeadline.Format(remaining);
            }
        }
        else
        {
            second = "Возьмите задание на слежение (T) — цель появится здесь";
        }

        DrawString(
            font,
            new Vector2(panel.Position.X + 8f, panel.Position.Y + 27f),
            RunUiFormat.FitSingleLine(font, second, panel.Size.X - 14f, LineFont),
            HorizontalAlignment.Left,
            HudTextFit.NoWrap,
            LineFont,
            waypoint is null ? RunUiFormat.TextDim : RunUiFormat.Cyan);
    }

    private bool ComputeVisibility()
    {
        _hintActive = false;
        if (!Allowed())
        {
            return false;
        }

        if (_runtime is null)
        {
            return false;
        }

        int active = _runtime.ActiveCount;
        int tracked = _runtime.TrackedCount;
        if (HudAmbientPolicy.ShowQuestTracker(active, tracked))
        {
            return true;
        }

        // Изменение журнала при пустом трекере — новый короткий намёк (окно 4–6 с).
        if (_runtime.Revision != _lastRevision)
        {
            _lastRevision = _runtime.Revision;
            _hints.Clear();
        }

        string signature = HudHintLifetime.ComposeContext(
            Placement == QuestHudPlacement.Station ? "station" : "flight",
            "empty");
        _hintActive = _hints.Present(EmptyHintId, signature, _time);
        return HudAmbientPolicy.ShowQuestPanel(hostAllowed: true, active, tracked, _hintActive);
    }

    private bool Allowed()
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

        // Здесь нельзя опираться на собственный Visible: решение считается из состояния мира и
        // хоста, иначе плашка, один раз скрывшись, больше не показывается (видимость проверяется
        // отдельно в ShouldShow/_Draw).
        return true;
    }

    private bool ShouldShow() => Visible && Allowed();

    private void OnRuntimeChanged() => QueueRedraw();
}