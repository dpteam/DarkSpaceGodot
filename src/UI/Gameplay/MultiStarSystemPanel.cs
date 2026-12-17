using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Systems.MultiStar;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель кратной звёздной системы (логическая сетка 640×480, без ассетов и сцены):
/// вкладки «Схема» (иерархия), «Орбиты», «Зоны», «Затмения», «Превью».
/// </summary>
/// <remarks>
/// <para>
/// Панель не подключена к игровым сценам (Phase 1, standalone-превью) и не меняет состояние мира:
/// она только читает <see cref="MultiStarSystem"/>, строит сводку <see cref="MultiStarDisplaySummary"/>
/// и рисует её через <c>_Draw</c> процедурными примитивами. Все данные детерминированы ядром.
/// </para>
/// <para>
/// Управление: <c>Tab/E</c> / <c>Q</c> — вкладки; <c>W/S</c>, <c>↑/↓</c> — выбор звезды (или зоны/события);
/// <c>A/D</c>, <c>←/→</c> — шаг модельного времени на 1 час; <c>Space</c> — +6 часов; <c>R</c> — сброс времени;
/// <c>PgUp/PgDn</c> — прокрутка затмений; <c>Esc</c>/ПКМ — закрыть.
/// Мышь: клик по вкладкам, звёздам схемы и строкам зон/затмений; колесо — прокрутка/вкладки.
/// Геймпад: D-pad/Stick, плечи (Tab/Shift+Tab), Confirm (вперёд по времени), Back/B — закрыть.
/// </para>
/// </remarks>
public partial class MultiStarSystemPanel : Control
{
    private const float PanelX = 10f;
    private const float PanelY = 8f;
    private const float PanelW = 620f;
    private const float PanelH = 464f;
    private const float TabY = 62f;
    private const float TabH = 20f;
    private const float TabW = 114f;
    private const float TabGap = 6f;
    private const float ContentY = 86f;
    private const float ContentH = 354f;
    private const float FooterY = 458f;
    private const float EventRowH = 22f;
    private const int VisibleEventRows = 13;
    private const float ZoneRowY = 112f;
    private const float ZoneRowH = 24f;
    private const int TabCount = 5;
    private const int TitleFont = 14;
    private const int SubtitleFont = 10;
    private const int TabFont = 9;
    private const int BodyFont = 9;
    private const int SmallFont = 8;
    private const double TimeStepSeconds = 3600.0;
    private const double BigTimeStepSeconds = 6.0 * 3600.0;

    private static readonly string[] TabTitles = { "СХЕМА", "ОРБИТЫ", "ЗОНЫ", "ЗАТМЕНИЯ", "ПРЕВЬЮ" };

    private MultiStarSystem? _system;
    private MultiStarStabilityReport? _report;
    private MultiStarDisplaySummary? _summary;
    private List<MultiStarEclipseEvent> _events = new();
    private Action? _onClosed;
    private bool _isOpen;
    private int _selectedStarIndex;
    private int _selectedTab;
    private int _selectedZoneIndex = -1;
    private int _eventScrollTop;
    private int _hoverStarIndex = -1;
    private double _timeSeconds;
    private ulong _openedFrame;

    /// <summary>Панель закрыта (<c>Esc</c>, ПКМ, Back или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Выбрана другая звезда.</summary>
    public event Action<int>? StarSelected;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущая система (или <see langword="null"/>).</summary>
    public MultiStarSystem? System => _system;

    /// <summary>Текущая сводка для отображения.</summary>
    public MultiStarDisplaySummary? Summary => _summary;

    /// <summary>Отчёт устойчивости текущей системы.</summary>
    public MultiStarStabilityReport? Report => _report;

    /// <summary>Текущее расписание затмений/транзитов.</summary>
    public IReadOnlyList<MultiStarEclipseEvent> Events => _events;

    /// <summary>Выбранная вкладка 0..4.</summary>
    public int SelectedTab => _selectedTab;

    /// <summary>Выбранная звезда.</summary>
    public int SelectedStarIndex => _selectedStarIndex;

    /// <summary>Выбранная планетная зона (−1 — нет).</summary>
    public int SelectedZoneIndex => _selectedZoneIndex;

    /// <summary>Модельное время превью/расписания, с.</summary>
    public double SimTimeSeconds => _timeSeconds;

    /// <summary>Верхняя строка списка событий.</summary>
    public int EventScrollTop => _eventScrollTop;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает панель для готовой системы.</summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Начальное модельное время, с (отрицательное зажимается в 0).</param>
    /// <param name="onClosed">Колбэк после <see cref="Closed"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public void Open(MultiStarSystem system, double timeSeconds = 0.0, Action? onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        _system = system;
        _timeSeconds = double.IsFinite(timeSeconds) && timeSeconds > 0.0 ? timeSeconds : 0.0;
        _selectedStarIndex = 0;
        _selectedTab = 0;
        _selectedZoneIndex = -1;
        _eventScrollTop = 0;
        _hoverStarIndex = -1;
        _onClosed = onClosed;
        _report = MultiStarStability.Validate(system);
        RefreshDerived();
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Генерирует и открывает систему по мировому сиду и индексу.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="forcedStarCount">Необязательное число звёзд 2..5.</param>
    /// <param name="onClosed">Колбэк закрытия.</param>
    public void OpenGenerated(ulong worldSeed, int systemIndex, int? forcedStarCount = null, Action? onClosed = null)
    {
        MultiStarSystem system = MultiStarGenerator.Generate(worldSeed, systemIndex, forcedStarCount);
        Open(system, 0.0, onClosed);
    }

    /// <summary>Закрывает панель и вызывает <see cref="Closed"/> и колбэк ровно один раз.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _system = null;
        _report = null;
        _summary = null;
        _events = new List<MultiStarEclipseEvent>();
        _hoverStarIndex = -1;
        Action? callback = _onClosed;
        _onClosed = null;
        QueueRedraw();
        Closed?.Invoke();
        callback?.Invoke();
    }

    /// <summary>Переключает вкладку по кругу.</summary>
    /// <param name="step">Шаг (+1 или −1).</param>
    public void CycleTab(int step)
    {
        if (!_isOpen)
        {
            return;
        }

        SetTab(((_selectedTab + step) % TabCount + TabCount) % TabCount);
    }

    /// <summary>Устанавливает вкладку 0..4 (с зажимом).</summary>
    /// <param name="tab">Индекс вкладки.</param>
    public void SetTab(int tab)
    {
        if (!_isOpen)
        {
            return;
        }

        int clamped = Math.Clamp(tab, 0, TabCount - 1);
        if (_selectedTab == clamped)
        {
            return;
        }

        _selectedTab = clamped;
        _eventScrollTop = 0;
        QueueRedraw();
    }

    /// <summary>Выбирает звезду по индексу (с зажимом в диапазон).</summary>
    /// <param name="index">Индекс звезды.</param>
    public void SelectStar(int index)
    {
        if (!_isOpen || _system is null || _system.Stars.Count == 0)
        {
            return;
        }

        int clamped = Math.Clamp(index, 0, _system.Stars.Count - 1);
        if (clamped == _selectedStarIndex)
        {
            return;
        }

        _selectedStarIndex = clamped;
        RefreshSummaryOnly();
        QueueRedraw();
        StarSelected?.Invoke(clamped);
    }

    /// <summary>Переходит к следующей/предыдущей звезде (по кругу).</summary>
    /// <param name="delta">Шаг (+1/−1).</param>
    public void MoveStarSelection(int delta)
    {
        if (!_isOpen || _system is null || _system.Stars.Count == 0)
        {
            return;
        }

        int count = _system.Stars.Count;
        SelectStar(((_selectedStarIndex + delta) % count + count) % count);
    }

    /// <summary>Выбирает планетную зону по индексу (с зажимом; −1 разрешён).</summary>
    /// <param name="index">Индекс зоны или −1.</param>
    public void SelectZone(int index)
    {
        if (!_isOpen || _system is null)
        {
            return;
        }

        int max = _system.Zones.Count - 1;
        int clamped = max < 0 ? -1 : Math.Clamp(index, -1, max);
        if (_selectedZoneIndex == clamped)
        {
            return;
        }

        _selectedZoneIndex = clamped;
        QueueRedraw();
    }

    /// <summary>Сдвигает модельное время (не меньше 0) и пересчитывает освещение/затмения.</summary>
    /// <param name="deltaSeconds">Сдвиг, с.</param>
    public void StepTime(double deltaSeconds)
    {
        if (!_isOpen || _system is null || !double.IsFinite(deltaSeconds))
        {
            return;
        }

        _timeSeconds = Math.Max(0.0, _timeSeconds + deltaSeconds);
        RefreshDerived();
        QueueRedraw();
    }

    /// <summary>Сбрасывает модельное время в 0.</summary>
    public void ResetTime()
    {
        if (!_isOpen || _system is null)
        {
            return;
        }

        _timeSeconds = 0.0;
        RefreshDerived();
        QueueRedraw();
    }

    /// <summary>Обрабатывает клавишу (keyboard-часть ввода панели).</summary>
    /// <param name="key">Код клавиши Godot.</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen || _system is null)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
                Close();
                return;
            case Key.Tab:
            case Key.E:
                CycleTab(1);
                return;
            case Key.Q:
                CycleTab(-1);
                return;
            case Key.Up:
            case Key.W:
                HandleSelectionMove(-1);
                return;
            case Key.Down:
            case Key.S:
                HandleSelectionMove(1);
                return;
            case Key.Left:
            case Key.A:
                StepTime(-TimeStepSeconds);
                return;
            case Key.Right:
            case Key.D:
                StepTime(TimeStepSeconds);
                return;
            case Key.Space:
            case Key.Enter:
            case Key.KpEnter:
                StepTime(BigTimeStepSeconds);
                return;
            case Key.R:
                ResetTime();
                return;
            case Key.Pageup:
                ScrollEvents(-5);
                return;
            case Key.Pagedown:
                ScrollEvents(5);
                return;
        }
    }

    /// <summary>Обрабатывает действие геймпада/UI.</summary>
    /// <param name="action">Действие ввода.</param>
    public void HandleAction(InputAction action)
    {
        if (!_isOpen || _system is null)
        {
            return;
        }

        switch (action)
        {
            case InputAction.UiBack:
            case InputAction.UiPause:
                Close();
                return;
            case InputAction.UiTabNext:
                CycleTab(1);
                return;
            case InputAction.UiTabPrev:
                CycleTab(-1);
                return;
            case InputAction.UiUp:
                HandleSelectionMove(-1);
                return;
            case InputAction.UiDown:
                HandleSelectionMove(1);
                return;
            case InputAction.UiLeft:
                StepTime(-TimeStepSeconds);
                return;
            case InputAction.UiRight:
                StepTime(TimeStepSeconds);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                StepTime(BigTimeStepSeconds);
                return;
            case InputAction.UiPageUp:
                ScrollEvents(-5);
                return;
            case InputAction.UiPageDown:
                ScrollEvents(5);
                return;
        }
    }

    /// <summary>Прокручивает список событий на вкладке затмений.</summary>
    /// <param name="delta">Сдвиг в строках.</param>
    public void ScrollEvents(int delta)
    {
        if (!_isOpen)
        {
            return;
        }

        int maxScroll = Math.Max(0, _events.Count - VisibleEventRows);
        _eventScrollTop = Math.Clamp(_eventScrollTop + delta, 0, maxScroll);
        QueueRedraw();
    }

    /// <summary>Обрабатывает колесо мыши (прокрутка затмений или переключение вкладок).</summary>
    /// <param name="direction">+1 вниз, −1 вверх.</param>
    public void HandleWheel(int direction)
    {
        if (!_isOpen)
        {
            return;
        }

        if (_selectedTab == 3)
        {
            ScrollEvents(direction * 3);
        }
        else
        {
            CycleTab(direction);
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        HandleActions();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || _system is null)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, motion.Position);
            int hovered = HitTestStar(local);
            if (hovered != _hoverStarIndex)
            {
                _hoverStarIndex = hovered;
                QueueRedraw();
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(local);
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.WheelUp)
            {
                HandleWheel(-1);
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.WheelDown)
            {
                HandleWheel(1);
                ConsumeInput();
                return;
            }
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } keyEvent)
        {
            Key code = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
            HandleKey(code);
            ConsumeInput();
            return;
        }

        if (@event is InputEventJoypadButton { Pressed: true } joyButton)
        {
            HandleAction(MapJoyButton(joyButton.ButtonIndex));
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _system is null || _summary is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.0f, 0.0f, 0.0f, 0.72f));
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, new Color(0.012f, 0.017f, 0.032f, 0.95f));
        DrawRect(panel, ToColor(_summary.AccentColor), false, 2f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), new Color(0.22f, 0.38f, 0.26f, 0.85f), false, 1f);

        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + 24f),
            FitSingleLine(font, _summary.Title, PanelW - 28f, TitleFont),
            HorizontalAlignment.Left,
            PanelW - 28f,
            TitleFont,
            ToColor(_summary.AccentColor));
        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + 40f),
            FitSingleLine(font, _summary.Subtitle, PanelW - 28f, SubtitleFont),
            HorizontalAlignment.Left,
            PanelW - 28f,
            SubtitleFont,
            ToColor(MultiStarPaletteColor.Cyan));
        DrawLine(new Vector2(PanelX + 12f, PanelY + 48f), new Vector2(PanelX + PanelW - 12f, PanelY + 48f), ToColor(MultiStarPaletteColor.DarkGreen), 1f);

        DrawTabs(font);
        switch (_selectedTab)
        {
            case 0:
                DrawHierarchyTab(font);
                break;
            case 1:
                DrawOrbitsTab(font);
                break;
            case 2:
                DrawZonesTab(font);
                break;
            case 3:
                DrawEclipsesTab(font);
                break;
            default:
                DrawPreviewTab(font);
                break;
        }

        string footer = "Tab/Q — вкладки · W/S — выбор · A/D — время · Space — +6ч · R — сброс · PgUp/PgDn — прокрутка · Esc — закрыть";
        DrawString(
            font,
            new Vector2(PanelX + 14f, FooterY),
            FitSingleLine(font, footer, PanelW - 28f, SmallFont),
            HorizontalAlignment.Left,
            PanelW - 28f,
            SmallFont,
            ToColor(MultiStarPaletteColor.Gray));
    }

    private void DrawTabs(Font font)
    {
        for (int i = 0; i < TabCount; i++)
        {
            Rect2 rect = TabRect(i);
            bool active = i == _selectedTab;
            DrawRect(rect, active ? new Color(0.10f, 0.20f, 0.11f, 0.95f) : new Color(0.02f, 0.03f, 0.05f, 0.85f));
            DrawRect(rect, active ? ToColor(MultiStarPaletteColor.Green) : ToColor(MultiStarPaletteColor.DarkGreen), false, active ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X + 4f, rect.Position.Y + 14f),
                FitSingleLine(font, TabTitles[i], rect.Size.X - 8f, TabFont),
                HorizontalAlignment.Left,
                rect.Size.X - 8f,
                TabFont,
                active ? ToColor(MultiStarPaletteColor.Green) : ToColor(MultiStarPaletteColor.LightGray));
        }
    }

    private void DrawHierarchyTab(Font font)
    {
        if (_system is null || _summary is null)
        {
            return;
        }

        var diagramRect = new Rect2(20f, ContentY + 6f, 306f, ContentH - 16f);
        DrawRect(diagramRect, new Color(0.02f, 0.03f, 0.05f, 0.9f));
        DrawRect(diagramRect, ToColor(MultiStarPaletteColor.DarkGreen), false, 1f);

        var rings = new List<(Vector2 Center, float Radius)>();
        Vector2[] centers = BuildHierarchyCenters(_system, diagramRect, rings);

        foreach ((Vector2 ringCenter, float radius) in rings)
        {
            DrawArc(ringCenter, radius, 0f, Mathf.Pi * 2f, 40, new Color(0.25f, 0.55f, 0.65f, 0.75f), 1.2f, true);
            DrawLine(ringCenter, ringCenter + new Vector2(-radius * 0.56f, 0f), new Color(0.18f, 0.3f, 0.36f, 0.6f), 1f);
            DrawLine(ringCenter, ringCenter + new Vector2(radius * 0.56f, 0f), new Color(0.18f, 0.3f, 0.36f, 0.6f), 1f);
        }

        for (int i = 0; i < _system.Stars.Count; i++)
        {
            MultiStarStar star = _system.Stars[i];
            Vector2 position = centers[i];
            float radius = StarGlyphRadius(star);
            Color color = ToColorRgb(star.ColorRgb);
            if (!star.IsLuminous)
            {
                DrawCircle(position, radius, ToColor(MultiStarPaletteColor.Black));
                DrawCircle(position, radius, ToColor(MultiStarPaletteColor.LightGray), false, 1.5f, true);
            }
            else
            {
                DrawCircle(position, radius + 2f, WithAlpha(color, 0.25f));
                DrawCircle(position, radius, color);
            }

            if (i == _selectedStarIndex)
            {
                DrawArc(position, radius + 5f, 0f, Mathf.Pi * 2f, 20, ToColor(MultiStarPaletteColor.Yellow), 1.5f, true);
            }
            else if (i == _hoverStarIndex)
            {
                DrawArc(position, radius + 4f, 0f, Mathf.Pi * 2f, 20, ToColor(MultiStarPaletteColor.Cyan), 1f, true);
            }

            DrawString(
                font,
                new Vector2(position.X - 16f, position.Y + radius + 11f),
                star.Id + " " + star.SpectralLabel,
                HorizontalAlignment.Center,
                32f,
                SmallFont,
                i == _selectedStarIndex ? ToColor(MultiStarPaletteColor.Yellow) : ToColor(MultiStarPaletteColor.LightGray));
        }

        float textX = 336f;
        float textY = ContentY + 12f;
        float textW = 284f;
        float bottom = ContentY + ContentH - 8f;
        foreach (MultiStarSummaryLine line in _summary.Lines)
        {
            if (textY > bottom)
            {
                break;
            }

            DrawString(
                font,
                new Vector2(textX, textY),
                FitSingleLine(font, line.Text, textW, BodyFont),
                HorizontalAlignment.Left,
                textW,
                BodyFont,
                ToColor(line.Color));
            textY += 12f;
        }

        if (_report is not null)
        {
            int shown = 0;
            foreach (MultiStarStabilityWarning warning in _report.Warnings)
            {
                if (textY > bottom || shown >= 3)
                {
                    break;
                }

                string prefix = warning.Severity == MultiStarStabilitySeverity.Info ? "i " : "! ";
                Color color = warning.Severity switch
                {
                    MultiStarStabilitySeverity.Error => ToColor(MultiStarPaletteColor.Red),
                    MultiStarStabilitySeverity.Warning => ToColor(MultiStarPaletteColor.Orange),
                    _ => ToColor(MultiStarPaletteColor.Gray),
                };
                DrawString(
                    font,
                    new Vector2(textX, textY),
                    FitSingleLine(font, prefix + warning.Scope + ": " + warning.Message, textW, SmallFont),
                    HorizontalAlignment.Left,
                    textW,
                    SmallFont,
                    color);
                textY += 10f;
                shown++;
            }
        }
    }

    private void DrawOrbitsTab(Font font)
    {
        if (_system is null)
        {
            return;
        }

        float x = PanelX + 16f;
        float y = ContentY + 8f;
        DrawString(font, new Vector2(x, y), "УЗЕЛ · ДЕТИ · a (а.е.) · e · P · i · M1/M2 (M☉) · r1/r2 (а.е.)", HorizontalAlignment.Left, -1f, BodyFont, ToColor(MultiStarPaletteColor.Cyan));
        y += 18f;
        foreach (MultiStarOrbit orbit in _system.Orbits)
        {
            string primaryLabel = orbit.PrimaryIsStar
                ? _system.Stars[orbit.PrimaryIndex].Id
                : _system.Orbits[orbit.PrimaryIndex].Id;
            string secondaryLabel = orbit.SecondaryIsStar
                ? _system.Stars[orbit.SecondaryIndex].Id
                : _system.Orbits[orbit.SecondaryIndex].Id;
            bool selected = _selectedStarIndex >= 0 && _selectedStarIndex < _system.Stars.Count &&
                ((_system.Stars[_selectedStarIndex].Id == primaryLabel && orbit.PrimaryIsStar) ||
                (_system.Stars[_selectedStarIndex].Id == secondaryLabel && orbit.SecondaryIsStar));
            Color color = orbit.IsEclipsingCandidate
                ? ToColor(MultiStarPaletteColor.Yellow)
                : (selected ? ToColor(MultiStarPaletteColor.Green) : ToColor(MultiStarPaletteColor.LightGray));
            string line1 = string.Create(
                CultureInfo.InvariantCulture,
                $"{orbit.Id} = ({primaryLabel} {secondaryLabel}) · a {orbit.SemiMajorAxisAu:0.####} · e {orbit.Eccentricity:0.###} · P {FormatPeriod(orbit.PeriodYears)} · i {orbit.InclinationRadians * 180.0 / Math.PI:0.#}°");
            string line2 = string.Create(
                CultureInfo.InvariantCulture,
                $"   M {orbit.PrimaryMassSolar:0.00}/{orbit.SecondaryMassSolar:0.00} M☉ · b1 {orbit.PrimaryBarycenterRadiusAu:0.####} / b2 {orbit.SecondaryBarycenterRadiusAu:0.####} а.е.{(orbit.IsEclipsingCandidate ? " · ЗАТМЕННАЯ" : string.Empty)}{(orbit.IsContact ? " · КОНТАКТНАЯ" : string.Empty)}");
            DrawString(font, new Vector2(x, y), FitSingleLine(font, line1, PanelW - 32f, BodyFont), HorizontalAlignment.Left, PanelW - 32f, BodyFont, color);
            y += 12f;
            DrawString(font, new Vector2(x, y), FitSingleLine(font, line2, PanelW - 32f, SmallFont), HorizontalAlignment.Left, PanelW - 32f, SmallFont, ToColor(MultiStarPaletteColor.LightBlue));
            y += 20f;
        }

        DrawString(font, new Vector2(x, y + 8f), "b1/b2 — радиусы орбит барицентров вокруг общего барицентра пары; b1+b2 = a.", HorizontalAlignment.Left, PanelW - 32f, SmallFont, ToColor(MultiStarPaletteColor.Gray));
    }

    private void DrawZonesTab(Font font)
    {
        if (_system is null)
        {
            return;
        }

        float x = PanelX + 16f;
        float y = ContentY + 8f;
        DrawString(font, new Vector2(x, y), "ЗОНА · ТИП · УСТОЙЧИВО (а.е.) · ГАБИТАЛЬНАЯ ЗОНА (а.е.) · СТАТУС", HorizontalAlignment.Left, -1f, BodyFont, ToColor(MultiStarPaletteColor.Cyan));
        for (int i = 0; i < _system.Zones.Count; i++)
        {
            MultiStarPlanetZone zone = _system.Zones[i];
            Rect2 row = ZoneRowRect(i);
            if (i == _selectedZoneIndex)
            {
                DrawRect(row, new Color(0.10f, 0.20f, 0.11f, 0.92f));
                DrawRect(new Rect2(row.Position, new Vector2(3f, row.Size.Y)), ToColor(MultiStarPaletteColor.Green));
                DrawRect(row, ToColor(MultiStarPaletteColor.Green), false, 1f);
            }

            string hz = zone.HasHabitableZone
                ? string.Create(CultureInfo.InvariantCulture, $"{zone.HabitableZoneInnerAu:0.00}–{zone.HabitableZoneOuterAu:0.00}")
                : "—";
            string status = zone.Kind == PlanetOrbitZoneKind.SType
                ? (zone.HabitableZoneFullyStable ? "устойчива" : (zone.HabitableZonePartiallyStable ? "частично" : "вне зоны"))
                : (zone.HabitableZoneFullyStable ? "P устойчива" : (zone.HabitableZonePartiallyStable ? "P частично" : "P вне зоны"));
            string line = string.Create(
                CultureInfo.InvariantCulture,
                $"{zone.Id,-5} {zone.Kind,-5} {zone.StableInnerAu:0.###}–{zone.StableOuterAu:0.##} · HZ {hz} · {status}");
            Color color = zone.Kind == PlanetOrbitZoneKind.SType
                ? ToColor(MultiStarPaletteColor.LightBlue)
                : ToColor(MultiStarPaletteColor.Orange);
            DrawString(
                font,
                new Vector2(row.Position.X + 8f, row.Position.Y + 16f),
                FitSingleLine(font, line, row.Size.X - 14f, BodyFont),
                HorizontalAlignment.Left,
                row.Size.X - 14f,
                BodyFont,
                i == _selectedZoneIndex ? ToColor(MultiStarPaletteColor.Green) : color);
        }

        y = ZoneRowY + (Math.Max(0, _system.Zones.Count - 1) * ZoneRowH) + ZoneRowH + 16f;
        DrawString(font, new Vector2(x, y), "S-type — вокруг одной звезды; P-type — вокруг пары/подсистемы (оценка по суммарной светимости).", HorizontalAlignment.Left, PanelW - 32f, SmallFont, ToColor(MultiStarPaletteColor.Gray));
    }

    private void DrawEclipsesTab(Font font)
    {
        float x = PanelX + 16f;
        float y = ContentY + 8f;
        DrawString(
            font,
            new Vector2(x, y),
            string.Create(CultureInfo.InvariantCulture, $"ЗАТМЕНИЯ/ТРАНЗИТЫ · t = {_timeSeconds / 86400.0:0.00} сут · событий {_events.Count}"),
            HorizontalAlignment.Left,
            PanelW - 32f,
            BodyFont,
            ToColor(MultiStarPaletteColor.Cyan));
        y += 16f;
        if (_events.Count == 0)
        {
            DrawString(font, new Vector2(x, y + 18f), "В ближайшем окне событий нет (орбиты не ребром к наблюдателю).", HorizontalAlignment.Left, PanelW - 32f, BodyFont, ToColor(MultiStarPaletteColor.Gray));
            return;
        }

        for (int row = 0; row < VisibleEventRows; row++)
        {
            int index = _eventScrollTop + row;
            if (index >= _events.Count)
            {
                break;
            }

            MultiStarEclipseEvent e = _events[index];
            bool nearNow = e.PeakSeconds >= _timeSeconds && e.PeakSeconds <= _timeSeconds + 6.0 * 3600.0;
            Color color = e.Kind switch
            {
                EclipseEventKind.Primary => ToColor(MultiStarPaletteColor.Yellow),
                EclipseEventKind.Secondary => ToColor(MultiStarPaletteColor.Orange),
                _ => ToColor(MultiStarPaletteColor.Cyan),
            };
            if (nearNow)
            {
                DrawRect(new Rect2(x - 4f, y - 10f + (row * EventRowH), PanelW - 24f, EventRowH - 2f), new Color(0.12f, 0.10f, 0.03f, 0.8f));
            }

            string target = e.Kind == EclipseEventKind.PlanetTransit ? "звезда" : e.OrbitId;
            string flags = e.IsTotal ? "полн" : (e.IsAnnular ? "кольц" : "част");
            string line = string.Create(
                CultureInfo.InvariantCulture,
                $"{e.PeakSeconds / 86400.0,9:0.000} сут · {MultiStarSummary.EventKindLabel(e.Kind)} · {target} · {e.DurationSeconds / 3600.0:0.00} ч · {e.DimmingFraction * 100.0:0.0}% · {flags}");
            DrawString(
                font,
                new Vector2(x, y + (row * EventRowH)),
                FitSingleLine(font, line, PanelW - 32f, BodyFont),
                HorizontalAlignment.Left,
                PanelW - 32f,
                BodyFont,
                nearNow ? ToColor(MultiStarPaletteColor.White) : color);
        }

        if (_events.Count > VisibleEventRows)
        {
            DrawString(
                font,
                new Vector2(PanelX + PanelW - 90f, FooterY - 14f),
                string.Create(CultureInfo.InvariantCulture, $"{_eventScrollTop + 1}–{Math.Min(_events.Count, _eventScrollTop + VisibleEventRows)}/{_events.Count}"),
                HorizontalAlignment.Right,
                74f,
                SmallFont,
                ToColor(MultiStarPaletteColor.Gray));
        }
    }

    private void DrawPreviewTab(Font font)
    {
        if (_system is null || _system.Stars.Count == 0)
        {
            return;
        }

        var diagramRect = new Rect2(20f, ContentY + 4f, 600f, ContentH - 26f);
        DrawRect(diagramRect, new Color(0.005f, 0.008f, 0.02f, 0.96f));
        DrawRect(diagramRect, ToColor(MultiStarPaletteColor.DarkGreen), false, 1f);
        Vector2 center = diagramRect.Position + (diagramRect.Size * 0.5f);
        float maxRadiusPx = Math.Min(diagramRect.Size.X, diagramRect.Size.Y) * 0.45f;
        double maxAu = ComputePreviewMaxAu(_system);
        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(_system, _timeSeconds);

        // Концентрические схематические орбиты (радиус в sqrt-масштабе, чтобы вложенные пары были видны).
        foreach (MultiStarOrbit orbit in _system.Orbits)
        {
            double outerAu = Math.Max(orbit.ApoapsisAu, 0.001);
            float ringRadius = maxRadiusPx * (float)Math.Sqrt(Math.Clamp(outerAu / maxAu, 0.0, 1.0));
            DrawArc(center, ringRadius, 0f, Mathf.Pi * 2f, 56, new Color(0.18f, 0.34f, 0.46f, 0.55f), 1f, true);
            DrawEllipseSchematic(center, ringRadius, 0.62f, new Color(0.2f, 0.4f, 0.5f, 0.35f));
        }

        DrawLine(center + new Vector2(-maxRadiusPx, 0f), center + new Vector2(maxRadiusPx, 0f), new Color(0.12f, 0.2f, 0.24f, 0.6f), 1f);
        DrawLine(center + new Vector2(0f, -maxRadiusPx), center + new Vector2(0f, maxRadiusPx), new Color(0.12f, 0.2f, 0.24f, 0.6f), 1f);

        for (int i = 0; i < _system.Stars.Count; i++)
        {
            MultiStarStar star = _system.Stars[i];
            Vector2 position = MapPreviewPosition(positions[i], center, maxRadiusPx, maxAu);
            float glyph = StarGlyphRadius(star);
            Color color = ToColorRgb(star.ColorRgb);
            if (star.IsLuminous)
            {
                DrawCircle(position, glyph + 3f, WithAlpha(color, 0.22f));
                DrawCircle(position, glyph, color);
            }
            else
            {
                DrawCircle(position, glyph, ToColor(MultiStarPaletteColor.Black));
                DrawCircle(position, glyph, ToColor(MultiStarPaletteColor.LightGray), false, 1.5f, true);
            }

            if (i == _selectedStarIndex)
            {
                DrawArc(position, glyph + 5f, 0f, Mathf.Pi * 2f, 20, ToColor(MultiStarPaletteColor.Yellow), 1.5f, true);
            }

            DrawString(font, new Vector2(position.X - 16f, position.Y - glyph - 4f), star.Id, HorizontalAlignment.Center, 32f, BodyFont, ToColor(MultiStarPaletteColor.White));
        }

        DrawString(
            font,
            new Vector2(diagramRect.Position.X + 8f, diagramRect.Position.Y + 14f),
            string.Create(CultureInfo.InvariantCulture, $"t = {_timeSeconds / 86400.0:0.000} сут · sqrt-масштаб · max {maxAu:0.##} а.е."),
            HorizontalAlignment.Left,
            360f,
            SmallFont,
            ToColor(MultiStarPaletteColor.Cyan));

        MultiStarLightingSummary lighting = MultiStarLighting.Describe(_system, _timeSeconds, new MultiStarVec3(1.0, 0.0, 0.0));
        string lightLine = string.Create(
            CultureInfo.InvariantCulture,
            $"СВЕТ (1 а.е.): поток {lighting.TotalRelativeFlux:0.###} S⊕ · доминирует {(lighting.DominantStarIndex >= 0 ? _system.Stars[lighting.DominantStarIndex].Id : "—")}");
        DrawString(font, new Vector2(diagramRect.Position.X + 8f, diagramRect.Position.Y + diagramRect.Size.Y - 10f), FitSingleLine(font, lightLine, diagramRect.Size.X - 16f, SmallFont), HorizontalAlignment.Left, diagramRect.Size.X - 16f, SmallFont, ToColor(MultiStarPaletteColor.Yellow));
    }

    private void DrawEllipseSchematic(Vector2 center, float radius, float flatten, Color color)
    {
        const int segments = 48;
        Vector2 previous = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = (Mathf.Pi * 2f) * i / segments;
            Vector2 current = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * flatten);
            DrawLine(previous, current, color, 1f, true);
            previous = current;
        }
    }

    private void HandleSelectionMove(int direction)
    {
        if (_system is null)
        {
            return;
        }

        if (_selectedTab == 3)
        {
            ScrollEvents(direction);
            return;
        }

        if (_selectedTab == 2)
        {
            if (_system.Zones.Count > 0)
            {
                int next = _selectedZoneIndex < 0 ? (direction > 0 ? 0 : _system.Zones.Count - 1) : (_selectedZoneIndex + direction + _system.Zones.Count) % _system.Zones.Count;
                SelectZone(next);
            }

            return;
        }

        MoveStarSelection(direction);
    }

    private void HandleClick(Vector2 local)
    {
        if (_system is null)
        {
            return;
        }

        for (int i = 0; i < TabCount; i++)
        {
            if (TabRect(i).HasPoint(local))
            {
                SetTab(i);
                return;
            }
        }

        if (_selectedTab == 0)
        {
            int star = HitTestStar(local);
            if (star >= 0)
            {
                SelectStar(star);
                return;
            }
        }
        else if (_selectedTab == 2)
        {
            for (int i = 0; i < _system.Zones.Count; i++)
            {
                if (ZoneRowRect(i).HasPoint(local))
                {
                    SelectZone(i);
                    return;
                }
            }
        }
        else if (_selectedTab == 3)
        {
            for (int row = 0; row < VisibleEventRows; row++)
            {
                int index = _eventScrollTop + row;
                if (index >= _events.Count)
                {
                    break;
                }

                var rowRect = new Rect2(PanelX + 12f, ContentY + 14f + (row * EventRowH), PanelW - 24f, EventRowH);
                if (rowRect.HasPoint(local))
                {
                    _timeSeconds = Math.Max(0.0, _events[index].PeakSeconds);
                    RefreshDerived();
                    QueueRedraw();
                    return;
                }
            }
        }
    }

    private int HitTestStar(Vector2 local)
    {
        if (!_isOpen || _system is null || _system.Stars.Count == 0)
        {
            return -1;
        }

        if (_selectedTab == 0)
        {
            var diagramRect = new Rect2(20f, ContentY + 6f, 306f, ContentH - 16f);
            Vector2[] centers = BuildHierarchyCenters(_system, diagramRect);
            int best = -1;
            float bestDistance = 16f * 16f;
            for (int i = 0; i < centers.Length; i++)
            {
                float distance = centers[i].DistanceSquaredTo(local);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        if (_selectedTab == 4)
        {
            var diagramRect = new Rect2(20f, ContentY + 4f, 600f, ContentH - 26f);
            Vector2 center = diagramRect.Position + (diagramRect.Size * 0.5f);
            float maxRadiusPx = Math.Min(diagramRect.Size.X, diagramRect.Size.Y) * 0.45f;
            double maxAu = ComputePreviewMaxAu(_system);
            MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(_system, _timeSeconds);
            int best = -1;
            float bestDistance = 16f * 16f;
            for (int i = 0; i < positions.Length; i++)
            {
                Vector2 point = MapPreviewPosition(positions[i], center, maxRadiusPx, maxAu);
                float distance = point.DistanceSquaredTo(local);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        return -1;
    }

    private void RefreshDerived()
    {
        if (_system is null)
        {
            return;
        }

        _report ??= MultiStarStability.Validate(_system);
        _events = MultiStarEclipses.ComputeSchedule(_system, _timeSeconds, ComputeEventWindowSeconds(_system), 48);
        _eventScrollTop = Math.Clamp(_eventScrollTop, 0, Math.Max(0, _events.Count - VisibleEventRows));
        RefreshSummaryOnly();
    }

    private void RefreshSummaryOnly()
    {
        if (_system is null)
        {
            return;
        }

        _report ??= MultiStarStability.Validate(_system);
        MultiStarLightingSummary lighting = MultiStarLighting.Describe(_system, _timeSeconds, new MultiStarVec3(1.0, 0.0, 0.0));
        _summary = MultiStarSummary.Build(_system, _report, _events, lighting);
    }

    private void HandleActions()
    {
        if (!_isOpen)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            Close();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiTabNext))
        {
            CycleTab(1);
        }
        else if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            CycleTab(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            HandleSelectionMove(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            HandleSelectionMove(1);
        }
        else if (Controls.RepeatPressed(InputAction.UiLeft))
        {
            StepTime(-TimeStepSeconds);
        }
        else if (Controls.RepeatPressed(InputAction.UiRight))
        {
            StepTime(TimeStepSeconds);
        }
        else if (Controls.PressedOnce(InputAction.UiPageUp))
        {
            ScrollEvents(-5);
        }
        else if (Controls.PressedOnce(InputAction.UiPageDown))
        {
            ScrollEvents(5);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            StepTime(BigTimeStepSeconds);
        }
    }

    private static InputAction MapJoyButton(JoyButton button) => button switch
    {
        JoyButton.B => InputAction.UiBack,
        JoyButton.Start => InputAction.UiPause,
        JoyButton.A => InputAction.UiConfirm,
        JoyButton.DpadUp => InputAction.UiUp,
        JoyButton.DpadDown => InputAction.UiDown,
        JoyButton.DpadLeft => InputAction.UiLeft,
        JoyButton.DpadRight => InputAction.UiRight,
        JoyButton.LeftShoulder => InputAction.UiTabPrev,
        JoyButton.RightShoulder => InputAction.UiTabNext,
        _ => (InputAction)(-1),
    };

    private static Rect2 TabRect(int index) => new(PanelX + 4f + (index * (TabW + TabGap)), TabY, TabW, TabH);

    private static Rect2 ZoneRowRect(int index) => new(PanelX + 12f, ZoneRowY + (index * ZoneRowH), PanelW - 24f, ZoneRowH - 2f);

    private static Vector2[] BuildHierarchyCenters(
        MultiStarSystem system,
        Rect2 diagramRect,
        List<(Vector2 Center, float Radius)>? rings = null)
    {
        var centers = new Vector2[system.Stars.Count];
        Vector2 fallback = diagramRect.Position + (diagramRect.Size * 0.5f);
        for (int i = 0; i < centers.Length; i++)
        {
            centers[i] = fallback;
        }

        int rootIndex = system.RootOrbit?.Index ?? -1;
        if (rootIndex >= 0)
        {
            rings ??= new List<(Vector2 Center, float Radius)>();
            CollectHierarchyLayout(system, rootIndex, fallback, diagramRect.Size.Y * 0.34f, 0, centers, rings);
        }

        return centers;
    }

    private static void CollectHierarchyLayout(
        MultiStarSystem system,
        int orbitIndex,
        Vector2 center,
        float radiusPx,
        int depth,
        Vector2[] centers,
        List<(Vector2 Center, float Radius)> rings)
    {
        if (depth > 8 || orbitIndex < 0 || orbitIndex >= system.Orbits.Count)
        {
            return;
        }

        rings.Add((center, radiusPx));
        MultiStarOrbit orbit = system.Orbits[orbitIndex];
        Vector2 primaryCenter = center + new Vector2(-radiusPx * 0.56f, 0f);
        Vector2 secondaryCenter = center + new Vector2(radiusPx * 0.56f, 0f);
        PlaceHierarchyChild(system, orbit.PrimaryIsStar, orbit.PrimaryIndex, primaryCenter, radiusPx * 0.40f, depth, centers, rings);
        PlaceHierarchyChild(system, orbit.SecondaryIsStar, orbit.SecondaryIndex, secondaryCenter, radiusPx * 0.40f, depth, centers, rings);
    }

    private static void PlaceHierarchyChild(
        MultiStarSystem system,
        bool isStar,
        int childIndex,
        Vector2 center,
        float radiusPx,
        int depth,
        Vector2[] centers,
        List<(Vector2 Center, float Radius)> rings)
    {
        if (isStar)
        {
            if (childIndex >= 0 && childIndex < centers.Length)
            {
                centers[childIndex] = center;
            }

            return;
        }

        CollectHierarchyLayout(system, childIndex, center, radiusPx, depth + 1, centers, rings);
    }

    private static double ComputePreviewMaxAu(MultiStarSystem system)
    {
        double max = 0.01;
        foreach (MultiStarOrbit orbit in system.Orbits)
        {
            max = Math.Max(max, orbit.ApoapsisAu);
        }

        return max;
    }

    private static double ComputeEventWindowSeconds(MultiStarSystem system)
    {
        double period = system.RootOrbit?.PeriodSeconds ?? 0.0;
        double window = Math.Max(period * 2.0, 86_400.0);
        return Math.Min(window, 20.0 * MultiStarCatalog.JulianYearSeconds);
    }

    private static Vector2 MapPreviewPosition(MultiStarVec3 position, Vector2 center, float maxRadiusPx, double maxAu)
    {
        double length = position.Length;
        if (!(length > 1.0e-12) || !(maxAu > 0.0))
        {
            return center;
        }

        double normalized = Math.Sqrt(Math.Clamp(length / maxAu, 0.0, 1.0));
        double scale = maxRadiusPx * normalized / length;
        return center + new Vector2((float)(position.X * scale), (float)(-position.Y * scale));
    }

    private static float StarGlyphRadius(MultiStarStar star)
    {
        double radius = Math.Max(0.0, star.RadiusSolar);
        float glyph = 5f + (float)Math.Clamp(Math.Log10(1.0 + (radius * 8.0)) * 3.2, 0.0, 8.0);
        return star.Kind switch
        {
            MultiStarStarKind.BlackHole => 6f,
            MultiStarStarKind.NeutronStar => 4f,
            MultiStarStarKind.WhiteDwarf => 4.5f,
            _ => glyph,
        };
    }

    private static string FormatPeriod(double years)
    {
        if (years < 1.0)
        {
            return (years * 365.25).ToString("0.##", CultureInfo.InvariantCulture) + " сут";
        }

        return years.ToString("0.###", CultureInfo.InvariantCulture) + " лет";
    }

    private static string FitSingleLine(Font font, string text, float maxWidth, int fontSize)
    {
        if (string.IsNullOrEmpty(text) || font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
        {
            return text;
        }

        const string Ellipsis = "…";
        int length = text.Length;
        while (length > 1)
        {
            length--;
            string candidate = text.Substring(0, length).TrimEnd() + Ellipsis;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                return candidate;
            }
        }

        return Ellipsis;
    }

    private static Color ToColor(MultiStarPaletteColor color) => ToColorRgb(MultiStarPalette.ToRgb(color));

    private static Color ToColorRgb(uint rgb)
    {
        (byte r, byte g, byte b) = MultiStarPalette.Unpack(rgb);
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }
}
