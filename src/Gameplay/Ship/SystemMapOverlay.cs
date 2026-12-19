using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Живая карта звёздной системы как оверлей поверх полёта: рисует реальные кеплеровы орбиты,
/// планеты, станцию и корабль по текущему снимку симуляции и позволяет выбрать цель.
/// </summary>
/// <remarks>
/// <para>
/// Чистое представление: не двигает время и не мутирует мир. <see cref="Snapshot"/> и
/// <see cref="Model"/> задаёт вид полёта; навигация — <see cref="SelectNext"/>,
/// выбор цели подтверждает хост через команду <c>SetTargetCommand</c>.
/// </para>
/// <para>
/// Макет рассчитан на логическое разрешение 640x480 (далее PsxOverlay пикселизует его x2)
/// и разбит на непересекающиеся зоны: шапка (y 10..46), квадратная карта слева
/// (22, 54, 372, 372), информационная колонка справа (404, 54, 214, 372) и две строки
/// подсказки внизу (y 432..466). Подписи планет у карты заменены номерами, а имя выбранного
/// тела вынесено в отдельную плашку в углу карты, чтобы текст не накладывался на графику.
/// </para>
/// <para>
/// Мышь работает напрямую: наведение подсвечивает маркер, ЛКМ выбирает тело/станцию/диковинку,
/// двойной клик назначает цель, колесо меняет зум вокруг курсора, ЛКМ/СКМ тянут панораму,
/// ПКМ закрывает карту. Зум и сдвиг хранит чистая <see cref="SystemMapViewport"/>; панель только
/// переводит пиксели в координаты карты, поэтому поведение проверяется unit-тестами без движка.
/// </para>
/// <para>
/// Семантика клавиш одна на всю игру: Tab открывает и закрывает карту, Shift+Tab поднимает слой
/// карты мироздания, Esc/ПКМ закрывают карту и возвращают захват мыши полёту. Решение о команде
/// принимает чистая <see cref="SystemMapInputModel"/>, панель лишь отдаёт намерения хосту
/// через <see cref="TryConsumeConfirm"/>/<see cref="TryConsumeClose"/>.
/// </para>
/// </remarks>
public partial class SystemMapOverlay : Control, IUiHandTarget
{
    // ---------------------------------------------------------------------
    // Тексты интерфейса
    // ---------------------------------------------------------------------

    private const string TitleText = "КАРТА СИСТЕМЫ";
    private const string LegendText = "▲ корабль  ◆ станция  ◎ цель";
    private const string NoSelectionText = "выбрано: —";
    private const string EmptySelectionText = "Тело не выбрано";
    private const string NoTargetText = "не назначена";
    private const string NoResourcesText = "нет данных";
    private const string Ellipsis = "…";

    // ---------------------------------------------------------------------
    // Геометрия логического кадра 640x480
    // ---------------------------------------------------------------------

    private const int PanelX = 10;
    private const int PanelY = 10;
    private const int PanelWidth = 620;
    private const int PanelHeight = 460;
    private const int PanelBorderWidth = 2;
    private const int InnerBorderInset = 3;

    // Шапка: заголовок слева, имя системы по центру слева, сводка справа.
    private const int HeaderLeft = 22;
    private const int HeaderRight = 618;
    private const int HeaderTitleBaseline = 33;
    private const int HeaderNameGap = 12;
    private const int HeaderInfoGap = 8;
    private const int HeaderInfoMaxWidth = 300;
    private const int HeaderMinNameWidth = 90;
    private const int HeaderSeparatorY = 46;

    // Карта: квадрат слева, всё содержимое остаётся внутри его границ.
    private const int MapLeft = 22;
    private const int MapTop = 54;
    private const int MapSize = 372;
    private const int MapPadding = 26;
    private const int MapInnerInset = 3;
    private const int MapIconInset = 10;
    private const int OrbitSamples = 96;
    private const int GridDivisions = 4;

    // Информационная колонка справа.
    private const int InfoLeft = 404;
    private const int InfoTop = 54;
    private const int InfoWidth = 214;
    private const int InfoHeight = 372;
    private const int InfoPaddingX = 10;
    private const int InfoFirstBaselineOffset = 18;
    private const int InfoBottomMargin = 9;
    private const int InfoBlockCount = 3;
    private const int LineStep = 15;
    private const int HeaderStep = 17;
    private const int BlockGap = 4;

    private const int InfoFirstBaseline = InfoTop + InfoFirstBaselineOffset;
    private const int InfoBottomBaseline = InfoTop + InfoHeight - InfoBottomMargin;
    private const int InfoContentWidth = InfoWidth - (2 * InfoPaddingX);

    /// <summary>Число режимов фильтра планет-сирот (<see cref="PlanemoMapFilter"/>).</summary>
    private const int PlanemoFilterCount = 5;

    // Сколько строк контента помещается в колонку с учётом заголовков блоков и отступов.
    private const int MaxInfoContentLines =
        ((InfoBottomBaseline - InfoFirstBaseline - (InfoBlockCount * HeaderStep) - ((InfoBlockCount - 1) * BlockGap))
            / LineStep) + 1;

    // Нижняя подсказка: две строки — клавиатура/геймпад и мышь.
    private const int FooterSeparatorY = 432;
    private const int FooterHintBaseline = 444;
    private const int FooterMouseBaseline = 458;
    private const int FooterHintFontSize = 12;
    private const int FooterMouseFontSize = 11;
    private const string MouseHintText =
        "мышь: клик — выбор · 2×клик — цель · колесо — зум · drag — пан · ПКМ — закрыть";

    // Угловые плашки карты: выбранное тело (сверху слева), карта мироздания (сверху справа),
    // легенда (снизу слева), масштаб (снизу справа).
    private const int MapChipMargin = 6;
    private const int ChipHeight = 22;
    private const int ChipPaddingX = 6;
    private const int ChipBaselineOffset = 15;
    private const int ChipGap = 6;

    // 1 px рамка на 640×480 теряется в PS1-пикселизации (и в 2× апскейле), поэтому плашки
    // рисуются двухпиксельной рамкой — иначе уголки карты читаются как «текст без кнопки».
    private const float ChipBorderWidth = 2f;
    private const int SelectedChipLeft = MapLeft + MapChipMargin;
    private const int SelectedChipTop = MapTop + MapChipMargin;
    private const int BottomChipTop = MapTop + MapSize - MapChipMargin - ChipHeight;
    private const int ScaleChipPaddingLeft = 8;
    private const int ScaleChipPaddingRight = 8;
    private const int ScaleBarCenterOffsetY = 11;
    private const int ScaleBarTickHalf = 4;
    private const float ScaleBarTargetPx = 30f;
    private const float ScaleBarMinPx = 8f;
    private const float ScaleBarMaxPx = 60f;
    private const string UniverseChipText = "мироздание ›";
    private const int UniverseChipFontSize = 11;

    // Мышь: допуск клика по маркеру и порог, после которого нажатие считается перетаскиванием.
    private const float MarkerClickTolerance = SystemMapPicker.DefaultTolerance;
    private const float DragThresholdPx = 4f;
    private const float ZoomPivotHalfExtent = MapSize * 0.5f;
    private const int HoverLabelAscent = 11;
    private const int HoverLabelStep = 8;

    // ---------------------------------------------------------------------
    // Размеры шрифтов (не меньше 11 px, иначе PS1-пикселизация съедает текст)
    // ---------------------------------------------------------------------

    private const int TitleFontSize = 17;
    private const int HeaderNameFontSize = 15;
    private const int HeaderInfoFontSize = 11;
    private const int SectionFontSize = 13;
    private const int BodyFontSize = 12;
    private const int SelectedTagFontSize = 12;
    private const int LabelFontSize = 11;

    // ---------------------------------------------------------------------
    // Размеры маркеров карты и подписей-номеров
    // ---------------------------------------------------------------------

    private const float PlanetRadiusSmall = 3f;
    private const float PlanetRadiusMedium = 4f;
    private const float PlanetRadiusLarge = 5f;
    private const float MarkerOutlineExtra = 1f;
    private const float TargetRingOffset = 4f;
    private const float SelectedRingOffset = 7f;
    private const float TargetRingWidth = 2f;
    private const float SelectedRingWidth = 2f;
    private const int TargetRingSegments = 20;
    private const int SelectedRingSegments = 24;
    private const float StarGlowOuterRadius = 12f;
    private const float StarGlowInnerRadius = 8f;
    private const float StarCoreRadius = 4f;
    private const float StarRingRadius = 6f;
    private const float StarRingWidth = 1f;
    private const float StationOutlineRadius = 6f;
    private const float StationCoreRadius = 4f;

    /// <summary>Радиус ромба-маркера планеты-сироты на карте, px.</summary>
    private const float PlanemoMarkerRadius = 5f;
    private const float ShipNoseLength = 9f;
    private const float ShipTailLength = 6f;
    private const float ShipHalfWidth = 5f;
    private const float ShipOutlineNoseLength = 11.5f;
    private const float ShipOutlineTailLength = 8.5f;
    private const float ShipOutlineHalfWidth = 7f;
    private const float ShipMinDirectionSq = 0.0001f;
    private const float LabelOffsetX = 6f;
    private const float LabelOffsetY = -5f;
    private const float LabelAscent = 11f;
    private const float LabelHeight = 14f;
    private const float LabelMinSpacing = 12f;
    private const float LabelCollisionPadding = 1f;
    private const float LabelBackdropGrow = 1f;
    private const double MinScale = 0.000001;

    // ---------------------------------------------------------------------
    // Палитра (производная от PsxMenuTheme)
    // ---------------------------------------------------------------------

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = PsxMenuTheme.Green;
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLine = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLine = new(0.49f, 0.99f, 0f, 0.35f);
    private static readonly Color MapBackground = new(0.005f, 0.008f, 0.018f, 0.94f);
    private static readonly Color MapBorder = new(0f, 0.9f, 0.9f, 0.5f);
    private static readonly Color InfoBackground = new(0.022f, 0.03f, 0.05f, 0.96f);
    private static readonly Color InfoBorder = new(0f, 0.9f, 0.9f, 0.4f);
    private static readonly Color GridColor = new(0.2f, 0.3f, 0.45f, 0.1f);
    private static readonly Color CrosshairColor = new(0.2f, 0.3f, 0.45f, 0.18f);
    private static readonly Color OrbitColor = new(0.25f, 0.35f, 0.55f, 0.6f);
    private static readonly Color OrbitSelectedColor = new(1f, 0.85f, 0.3f, 0.6f);
    private static readonly Color OrbitTargetColor = new(0f, 0.9f, 0.9f, 0.55f);
    private static readonly Color TextDim = PsxMenuTheme.TextDim;
    private static readonly Color TextMain = PsxMenuTheme.TextMain;
    private static readonly Color Accent = PsxMenuTheme.Cyan;
    private static readonly Color Green = PsxMenuTheme.Green;
    private static readonly Color SelectionColor = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color ShipColor = new(1f, 0.95f, 0.4f, 1f);
    private static readonly Color ShipOutline = new(0.08f, 0.06f, 0f, 0.95f);
    private static readonly Color StationColor = new(0.4f, 1f, 0.8f, 1f);
    private static readonly Color MarkerOutline = new(0f, 0f, 0f, 0.9f);
    private static readonly Color LabelColor = new(0.85f, 0.9f, 0.98f, 1f);
    private static readonly Color LabelBackdrop = new(0.005f, 0.008f, 0.018f, 0.72f);
    private static readonly Color ChipBackground = new(0.01f, 0.016f, 0.03f, 0.92f);
    private static readonly Color ScaleBarColor = new(0.75f, 0.82f, 0.9f, 1f);

    private static readonly Rect2 PanelRect = new(PanelX, PanelY, PanelWidth, PanelHeight);
    private static readonly Rect2 InnerPanelRect = new(
        PanelX + InnerBorderInset,
        PanelY + InnerBorderInset,
        PanelWidth - (2 * InnerBorderInset),
        PanelHeight - (2 * InnerBorderInset));
    private static readonly Rect2 MapRect = new(MapLeft, MapTop, MapSize, MapSize);
    private static readonly Rect2 OrbitClipRect = MapRect.Grow(-MapInnerInset);
    private static readonly Rect2 InfoRect = new(InfoLeft, InfoTop, InfoWidth, InfoHeight);
    private static readonly Vector2 MapCenter = new(MapLeft + (MapSize * 0.5f), MapTop + (MapSize * 0.5f));

    private readonly SystemMapViewport _viewport = new();
    private readonly List<SystemMapMarker> _markers = new(16);
    private readonly List<Vector2> _orbitRun = new(OrbitSamples + 1);

    private PlanetRotationSet? _rotations;
    private StarSystemModel? _rotationsOwner;

    private SystemMapMarker? _hoverMarker;
    private Rect2 _universeChipRect;
    private bool _universeChipVisible;
    private bool _pointerDown;
    private bool _dragging;
    private bool _dragIsPan;
    private float _dragTravel;
    private Vector2 _dragLastPosition;
    private bool _confirmRequested;
    private bool _closeRequested;
    private bool _universeLayerRequested;

    /// <summary>Последний снимок симуляции (время, позиция корабля, цель, скорость).</summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Модель текущей системы (орбиты, планеты, станция).</summary>
    public StarSystemModel? Model { get; set; }

    /// <summary>Мировой сид (для производных данных планет-сирот: исследование, контракт, стоянка).</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс выбранного на карте тела (0..BodyCount-1), либо -1.</summary>
    public int SelectedBody { get; set; }

    /// <summary>Диковинки текущей системы (для маркеров и панели сведений).</summary>
    public IReadOnlyList<CuriosityInstance> Curiosities { get; set; } = Array.Empty<CuriosityInstance>();

    /// <summary>Журнал открытий сессии (для статуса «открыто/не открыто» и фильтра).</summary>
    public CuriosityDiscoveryLog? DiscoveryLog { get; set; }

    /// <summary>Текущий фильтр отображения диковинок на карте.</summary>
    public CuriosityMapFilter Filter { get; set; } = CuriosityMapFilter.All;

    /// <summary>Индекс выбранной диковинки в <see cref="Curiosities"/> или −1, если выбрано тело/станция.</summary>
    public int SelectedCuriosityIndex { get; set; } = -1;

    /// <summary>Планеты-сироты текущей системы (для маркеров, карточки и маршрута).</summary>
    public IReadOnlyList<PlanemoInstance> Planemos { get; set; } = Array.Empty<PlanemoInstance>();

    /// <summary>Журнал открытий и заявок планет-сирот (статус маркеров и фильтр).</summary>
    public PlanemoJournal? PlanemoLog { get; set; }

    /// <summary>Текущий фильтр отображения планет-сирот на карте.</summary>
    /// <remarks>
    /// По умолчанию — окраина: межзвёздный дрейф живёт в сотнях а.е. и иначе сжимал бы
    /// всю систему в точку. Дрейф показывается переключением фильтра (F) и на сканере.
    /// </remarks>
    public PlanemoMapFilter PlanemoFilter { get; set; } = PlanemoMapFilter.Outskirts;

    /// <summary>Индекс выбранной планеты-сироты в <see cref="Planemos"/> или −1.</summary>
    public int SelectedPlanemoIndex { get; set; } = -1;

    /// <summary>Выбранная планета-сирота или <see langword="null"/>.</summary>
    public PlanemoInstance? SelectedPlanemo
        => SelectedPlanemoIndex >= 0 && SelectedPlanemoIndex < Planemos.Count
            ? Planemos[SelectedPlanemoIndex]
            : null;

    /// <summary>Выбранная диковинка или <see langword="null"/>, если выбрано тело/станция.</summary>
    public CuriosityInstance? SelectedCuriosity
        => SelectedCuriosityIndex >= 0 && SelectedCuriosityIndex < Curiosities.Count
            ? Curiosities[SelectedCuriosityIndex]
            : null;

    /// <inheritdoc />
    public override void _Ready()
    {
        // Скрытая карта не перехватывает мышь: фильтр включается вместе с видимостью панели.
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Кадр 640×480 центрируется в логическом viewport (Expand/масштаб UI), а не съезжает влево.
        UiDesignFrame.Apply(this);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what != NotificationVisibilityChanged)
        {
            return;
        }

        MouseFilter = Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (!Visible)
        {
            ResetPointerState();
        }
    }

    /// <summary>
    /// Сбрасывает камеру карты к «вся система целиком» и чистит состояние указателя.
    /// Вызывается при открытии панели, чтобы повторные циклы открытия не оставляли зум/сдвиг.
    /// </summary>
    public void ResetView()
    {
        _viewport.Reset();
        _markers.Clear();
        ResetPointerState();
    }

    /// <summary>
    /// Вращения планет для текущей модели: кешируются по ссылке на модель, чтобы терминатор и
    /// подписи карты не перегенерировали сиды каждый кадр.
    /// </summary>
    private PlanetRotationSet EnsureRotations(StarSystemModel model)
    {
        if (_rotations is null || !ReferenceEquals(_rotationsOwner, model))
        {
            _rotations = PlanetRotationGenerator.GenerateAll(model);
            _rotationsOwner = model;
        }

        return _rotations;
    }

    /// <summary>Сбрасывает наведение, перетаскивание и накопленные команды мыши.</summary>
    public void ResetPointerState()
    {
        _hoverMarker = null;
        _pointerDown = false;
        _dragging = false;
        _dragIsPan = false;
        _dragTravel = 0f;
        _dragLastPosition = Vector2.Zero;
        _confirmRequested = false;
        _closeRequested = false;
        _universeLayerRequested = false;
    }

    /// <summary>Есть ли запрос «назначить выбранное целью», пришедший мышью (двойной клик).</summary>
    /// <returns><see langword="true"/> один раз на двойной клик по маркеру.</returns>
    public bool TryConsumeConfirm()
    {
        if (!_confirmRequested)
        {
            return false;
        }

        _confirmRequested = false;
        return true;
    }

    /// <summary>Есть ли запрос «закрыть карту», пришедший мышью (ПКМ).</summary>
    /// <returns><see langword="true"/> один раз на запрос.</returns>
    public bool TryConsumeClose()
    {
        if (!_closeRequested)
        {
            return false;
        }

        _closeRequested = false;
        return true;
    }

    /// <summary>Есть ли запрос «поднять слой карты мироздания», пришедший кликом по плашке.</summary>
    /// <returns><see langword="true"/> один раз на клик по плашке.</returns>
    public bool TryConsumeUniverseLayer()
    {
        if (!_universeLayerRequested)
        {
            return false;
        }

        _universeLayerRequested = false;
        return true;
    }

    /// <summary>Снимает выбор диковинки (возврат к телам/станции).</summary>
    public void ClearCuriositySelection()
    {
        SelectedCuriosityIndex = -1;
    }

    /// <summary>Снимает выбор диковинки и планеты-сироты (возврат к телам/станции).</summary>
    public void ClearSpecialSelection()
    {
        SelectedCuriosityIndex = -1;
        SelectedPlanemoIndex = -1;
    }

    /// <inheritdoc />
    /// <remarks>«Рука» появляется над маркерами тел/станции/диковинок и плашкой «мироздание ›».</remarks>
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!Visible)
        {
            return false;
        }

        if (_universeChipVisible && _universeChipRect.HasPoint(localPosition))
        {
            return true;
        }

        return MapRect.HasPoint(localPosition) && TryHitMarker(localPosition, out _);
    }

    /// <summary>
    /// Мышь карты: колесо — зум вокруг курсора, ЛКМ/СКМ — панорама и выбор, двойной клик —
    /// назначить цель, ПКМ — закрыть. Клики принимаются только внутри квадрата карты.
    /// </summary>
    /// <param name="event">Событие, пришедшее в панель (фильтр <c>Stop</c>, пока карта видима).</param>
    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton button:
                HandleMouseButton(button);
                AcceptEvent();
                break;

            case InputEventMouseMotion motion:
                HandlePointerMotion(motion.Position);
                break;

            case InputEventScreenDrag drag:
                HandlePointerMotion(drag.Position);
                break;
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                ZoomAt(button.Position, 1);
                break;

            case MouseButton.WheelDown:
                ZoomAt(button.Position, -1);
                break;

            case MouseButton.Right:
                if (button.Pressed)
                {
                    _closeRequested = true;
                }

                break;

            case MouseButton.Middle:
                if (button.Pressed)
                {
                    if (MapRect.HasPoint(button.Position))
                    {
                        _pointerDown = true;
                        _dragging = true;
                        _dragIsPan = true;
                        _dragTravel = 0f;
                        _dragLastPosition = button.Position;
                    }
                }
                else
                {
                    _pointerDown = false;
                    _dragging = false;
                }

                break;

            case MouseButton.Left:
                HandleLeftButton(button);
                break;
        }
    }

    private void HandleLeftButton(InputEventMouseButton button)
    {
        if (button.Pressed)
        {
            // Двойной клик — это команда «назначить цель», как Enter/T на клавиатуре.
            if (button.DoubleClick)
            {
                if (SelectUnderPointer(button.Position))
                {
                    _confirmRequested = true;
                }

                _pointerDown = false;
                _dragging = false;
                return;
            }

            if (_universeChipVisible && _universeChipRect.HasPoint(button.Position))
            {
                _universeLayerRequested = true;
                return;
            }

            if (!MapRect.HasPoint(button.Position))
            {
                return;
            }

            _pointerDown = true;
            _dragging = false;
            _dragIsPan = true;
            _dragTravel = 0f;
            _dragLastPosition = button.Position;
            return;
        }

        bool wasClick = _pointerDown && !_dragging && _dragTravel <= DragThresholdPx;
        _pointerDown = false;
        _dragging = false;
        _dragIsPan = false;
        if (wasClick && MapRect.HasPoint(button.Position))
        {
            SelectUnderPointer(button.Position);
        }
    }

    private void HandlePointerMotion(Vector2 position)
    {
        if (_pointerDown && _dragIsPan)
        {
            Vector2 step = position - _dragLastPosition;
            _dragLastPosition = position;
            if (!_dragging)
            {
                _dragTravel += Mathf.Abs(step.X) + Mathf.Abs(step.Y);
                _dragging = _dragTravel >= DragThresholdPx;
            }

            if (_dragging)
            {
                _viewport.PanBy(step.X, step.Y, ZoomPivotHalfExtent);
            }
        }

        UpdateHover(position);
    }

    private void ZoomAt(Vector2 position, int stops)
    {
        if (!MapRect.HasPoint(position))
        {
            return;
        }

        Vector2 pivot = position - MapCenter;
        if (_viewport.ZoomByStops(stops, pivot.X, pivot.Y, ZoomPivotHalfExtent))
        {
            UpdateHover(position);
        }
    }

    private void UpdateHover(Vector2 position)
    {
        SystemMapMarker? next = null;
        if (MapRect.HasPoint(position) && TryHitMarker(position, out SystemMapMarker marker))
        {
            next = marker;
        }

        _hoverMarker = next;
    }

    /// <summary>Выбирает маркер под указателем; возвращает <see langword="false"/>, если клик мимо.</summary>
    private bool SelectUnderPointer(Vector2 position)
    {
        if (!MapRect.HasPoint(position) || !TryHitMarker(position, out SystemMapMarker marker))
        {
            return false;
        }

        switch (marker.Kind)
        {
            case SystemMapMarkerKind.Body:
                SelectedBody = marker.Index;
                SelectedCuriosityIndex = -1;
                SelectedPlanemoIndex = -1;
                break;

            case SystemMapMarkerKind.Station:
                SelectedBody = WorldSimulation.StationTargetIndex;
                SelectedCuriosityIndex = -1;
                SelectedPlanemoIndex = -1;
                break;

            case SystemMapMarkerKind.Curiosity:
                SelectedCuriosityIndex = marker.Index;
                SelectedPlanemoIndex = -1;
                SelectedBody = -1;
                break;

            case SystemMapMarkerKind.Planemo:
                SelectedPlanemoIndex = marker.Index;
                SelectedCuriosityIndex = -1;
                SelectedBody = -1;
                break;
        }

        _hoverMarker = marker;
        return true;
    }

    private bool TryHitMarker(Vector2 position, out SystemMapMarker marker)
        => SystemMapPicker.TryPick(_markers, position.X, position.Y, MarkerClickTolerance, out marker);

    /// <summary>Переключает фильтры диковинок и планет-сирот по кругу и корректирует выбор.</summary>
    public void CycleFilter()
    {
        Filter = (CuriosityMapFilter)(((int)Filter + 1) % 4);
        PlanemoFilter = (PlanemoMapFilter)(((int)PlanemoFilter + 1) % PlanemoFilterCount);
        if (SelectedCuriosityIndex >= 0)
        {
            if (SelectedCuriosity is not { } current || !MatchesCuriosityFilter(current))
            {
                List<int> visible = VisibleCuriosityIndices();
                if (visible.Count > 0)
                {
                    SelectedCuriosityIndex = visible[0];
                    SelectedPlanemoIndex = -1;
                    SelectedBody = -1;
                }
                else
                {
                    SelectedCuriosityIndex = -1;
                    ClampSelection();
                }
            }
        }

        if (SelectedPlanemoIndex >= 0)
        {
            if (SelectedPlanemo is not { } planemo || !MatchesPlanemoFilter(planemo))
            {
                List<int> visible = VisiblePlanemoIndices();
                if (visible.Count > 0)
                {
                    SelectedPlanemoIndex = visible[0];
                    SelectedCuriosityIndex = -1;
                    SelectedBody = -1;
                }
                else
                {
                    SelectedPlanemoIndex = -1;
                    ClampSelection();
                }
            }
        }
    }

    /// <summary>Сколько слотов выбора: тела системы + станция (если есть).</summary>
    private int SelectableCount => Model is null ? 0 : Model.BodyCount + (Model.HasStation ? 1 : 0);

    private bool IsPlanemoDiscovered(ulong planemoId)
        => PlanemoLog is not null && PlanemoLog.IsDiscovered(planemoId);

    private bool IsPlanemoClaimed(ulong planemoId)
        => PlanemoLog is not null && PlanemoLog.IsClaimed(planemoId);

    private bool MatchesPlanemoFilter(PlanemoInstance item)
        => PlanemoSession.MatchesFilter(item, PlanemoLog, PlanemoFilter);

    private List<int> VisiblePlanemoIndices()
    {
        var result = new List<int>(Planemos.Count);
        for (int i = 0; i < Planemos.Count; i++)
        {
            if (MatchesPlanemoFilter(Planemos[i]))
            {
                result.Add(i);
            }
        }

        return result;
    }

    private List<PlanemoInstance> VisiblePlanemoItems()
    {
        var result = new List<PlanemoInstance>(Planemos.Count);
        for (int i = 0; i < Planemos.Count; i++)
        {
            if (MatchesPlanemoFilter(Planemos[i]))
            {
                result.Add(Planemos[i]);
            }
        }

        return result;
    }

    private bool IsCuriosityDiscovered(ulong curiosityId)
        => DiscoveryLog is not null && DiscoveryLog.IsDiscovered(curiosityId);

    private bool MatchesCuriosityFilter(CuriosityInstance item)
        => CuriositySession.MatchesFilter(item, DiscoveryLog, Filter);

    private List<int> VisibleCuriosityIndices()
    {
        var result = new List<int>(Curiosities.Count);
        for (int i = 0; i < Curiosities.Count; i++)
        {
            if (MatchesCuriosityFilter(Curiosities[i]))
            {
                result.Add(i);
            }
        }

        return result;
    }

    /// <summary>Сдвигает выбор по телам, станции, диковинкам и планетам-сиротам с закольцовыванием.</summary>
    /// <param name="delta">Шаг выбора: +1 — следующий слот, -1 — предыдущий.</param>
    public void SelectNext(int delta)
    {
        if (Model is null)
        {
            SelectedBody = -1;
            SelectedCuriosityIndex = -1;
            SelectedPlanemoIndex = -1;
            return;
        }

        int bodyCount = Model.BodyCount;
        bool hasStation = Model.HasStation;
        List<int> visible = VisibleCuriosityIndices();
        List<int> visiblePlanemos = VisiblePlanemoIndices();
        int fixedCount = bodyCount + (hasStation ? 1 : 0);
        int planemoStart = fixedCount + visible.Count;
        int total = planemoStart + visiblePlanemos.Count;
        if (total == 0)
        {
            SelectedBody = -1;
            SelectedCuriosityIndex = -1;
            SelectedPlanemoIndex = -1;
            return;
        }

        int currentSlot = -1;
        if (SelectedPlanemoIndex >= 0)
        {
            int k = visiblePlanemos.IndexOf(SelectedPlanemoIndex);
            if (k >= 0)
            {
                currentSlot = planemoStart + k;
            }
        }
        else if (SelectedCuriosityIndex >= 0)
        {
            int k = visible.IndexOf(SelectedCuriosityIndex);
            if (k >= 0)
            {
                currentSlot = fixedCount + k;
            }
        }
        else if (SelectedBody == WorldSimulation.StationTargetIndex && hasStation)
        {
            currentSlot = bodyCount;
        }
        else if (SelectedBody >= 0 && SelectedBody < bodyCount)
        {
            currentSlot = SelectedBody;
        }

        int slot = currentSlot < 0 ? 0 : currentSlot;
        int next = ((slot + delta) % total + total) % total;
        if (next < bodyCount)
        {
            SelectedBody = next;
            SelectedCuriosityIndex = -1;
            SelectedPlanemoIndex = -1;
        }
        else if (hasStation && next == bodyCount)
        {
            SelectedBody = WorldSimulation.StationTargetIndex;
            SelectedCuriosityIndex = -1;
            SelectedPlanemoIndex = -1;
        }
        else if (next < planemoStart)
        {
            int k = next - fixedCount;
            SelectedCuriosityIndex = visible[k];
            SelectedPlanemoIndex = -1;
            SelectedBody = -1;
        }
        else
        {
            int k = next - planemoStart;
            SelectedPlanemoIndex = visiblePlanemos[k];
            SelectedCuriosityIndex = -1;
            SelectedBody = -1;
        }
    }

    /// <summary>Гарантирует, что выбранные тело/станция/диковинка/планета-сирота принадлежат модели и фильтру.</summary>
    public void ClampSelection()
    {
        if (SelectedPlanemoIndex >= 0)
        {
            if (SelectedPlanemo is { } planemo && MatchesPlanemoFilter(planemo))
            {
                SelectedBody = -1;
                SelectedCuriosityIndex = -1;
                return;
            }

            SelectedPlanemoIndex = -1;
        }

        if (SelectedCuriosityIndex >= 0)
        {
            if (SelectedCuriosity is { } selected && MatchesCuriosityFilter(selected))
            {
                SelectedBody = -1;
                return;
            }

            SelectedCuriosityIndex = -1;
        }

        int count = SelectableCount;
        if (Model is null || count == 0)
        {
            SelectedBody = -1;
            return;
        }

        if (SelectedBody == WorldSimulation.StationTargetIndex && Model.HasStation)
        {
            return;
        }

        if (SelectedBody < 0 || SelectedBody >= Model.BodyCount)
        {
            SelectedBody = 0;
            return;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = Snapshot;
        StarSystemModel? model = Model;
        if (snapshot is null || model is null)
        {
            return;
        }

        ClampSelection();

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), Backdrop);
        DrawRect(PanelRect, PanelBackground);
        DrawRect(PanelRect, PanelBorder, false, PanelBorderWidth);
        DrawRect(InnerPanelRect, InnerBorder, false, 1f);

        DrawHeader(font, model, snapshot);
        DrawMap(font, model, snapshot);
        DrawInfo(font, model, snapshot);
        DrawFooter(font);
    }

    private static Color CuriosityRarityColor(CuriosityRarity rarity) => rarity switch
    {
        CuriosityRarity.Legendary => new Color(1.0f, 0.38f, 0.82f, 1f),
        CuriosityRarity.Rare => new Color(1.0f, 0.78f, 0.28f, 1f),
        _ => new Color(0.42f, 0.95f, 0.95f, 1f),
    };

    // ---------------------------------------------------------------------
    // Шапка
    // ---------------------------------------------------------------------

    private void DrawHeader(Font font, StarSystemModel model, SimulationSnapshot snapshot)
    {
        DrawString(
            font,
            new Vector2(HeaderLeft, HeaderTitleBaseline),
            TitleText,
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            Green);
        float titleWidth = Measure(font, TitleText, TitleFontSize);

        // Сводка прижата к правому краю; её ширина ограничена, чтобы имени системы осталось место.
        float headerWidth = HeaderRight - HeaderLeft;
        float fixedWidth = titleWidth + HeaderNameGap + HeaderInfoGap + HeaderMinNameWidth;
        float infoMaxWidth = Mathf.Max(80f, Mathf.Min(HeaderInfoMaxWidth, headerWidth - fixedWidth));
        string info = FitText(font, BuildHeaderInfo(model, snapshot), infoMaxWidth, HeaderInfoFontSize);
        float infoWidth = Measure(font, info, HeaderInfoFontSize);
        float infoX = HeaderRight - infoWidth;
        DrawString(
            font,
            new Vector2(infoX, HeaderTitleBaseline - 2),
            info,
            HorizontalAlignment.Left,
            -1f,
            HeaderInfoFontSize,
            TextDim);

        float nameX = HeaderLeft + titleWidth + HeaderNameGap;
        float nameMaxWidth = Mathf.Max(24f, infoX - HeaderInfoGap - nameX);
        string systemName = FitText(font, model.System.Name, nameMaxWidth, HeaderNameFontSize);
        DrawString(
            font,
            new Vector2(nameX, HeaderTitleBaseline),
            systemName,
            HorizontalAlignment.Left,
            -1f,
            HeaderNameFontSize,
            TextMain);

        DrawLine(
            new Vector2(HeaderLeft, HeaderSeparatorY),
            new Vector2(HeaderRight, HeaderSeparatorY),
            HeaderLine,
            1f);
    }

    private static string BuildHeaderInfo(StarSystemModel model, SimulationSnapshot snapshot)
        => FormatInvariant(
            $"t = {snapshot.SimTime:0.0} с · звезда: {StarLabel(model.System.Star)} · фракция: {FactionLabel(model.System.ControllingFaction)}");

    // ---------------------------------------------------------------------
    // Карта системы
    // ---------------------------------------------------------------------

    private void DrawMap(Font font, StarSystemModel model, SimulationSnapshot snapshot)
    {
        DrawRect(MapRect, MapBackground);
        DrawGrid();

        float baseScale = ComputeScale(model, Curiosities, VisiblePlanemoItems());
        var center = new Vector2(MapCenter.X + _viewport.PanX, MapCenter.Y + _viewport.PanY);
        float scale = baseScale * _viewport.Zoom;
        double time = snapshot.SimTime;
        int targetIndex = snapshot.TargetBodyIndex;

        DrawOrbits(model, center, scale, targetIndex);
        DrawSelectedCuriosityOrbit(center, scale, time);

        Rect2 iconBounds = MapRect.Grow(-MapIconInset);
        Vector2[] planetPoints = LayoutMarkers(model, time, center, scale, iconBounds);

        DrawStar(center, model.System.Star);
        DrawPlanets(model, planetPoints, targetIndex, time);
        DrawStation(model, targetIndex);
        DrawCuriosities();
        DrawPlanemos();
        DrawSelectedPlanemoRoute(center, scale, snapshot);
        DrawShip(snapshot, center, scale, iconBounds);
        DrawHoverMarker(font);

        (Rect2 selectedChip, string selectedText) = LayoutSelectedChip(font, model);
        (Rect2 scaleChip, string scaleText, int scaleBarPx) = LayoutScaleChip(font, scale);
        (Rect2 legendChip, string legendText) = LayoutLegendChip(font, scaleChip);
        (Rect2 universeChip, string universeText) = LayoutUniverseChip(font, selectedChip);
        _universeChipRect = universeChip;
        _universeChipVisible = universeText.Length > 0;

        DrawBodyLabels(font, planetPoints, targetIndex, selectedChip, legendChip, scaleChip, universeChip);

        // Плашки рисуются поверх графики карты, но под её финальной рамкой.
        DrawChip(selectedChip, WithAlpha(SelectionColor, 0.7f));
        DrawString(
            font,
            new Vector2(selectedChip.Position.X + ChipPaddingX, selectedChip.Position.Y + ChipBaselineOffset),
            selectedText,
            HorizontalAlignment.Left,
            -1f,
            SelectedTagFontSize,
            SelectionColor);

        if (_universeChipVisible)
        {
            bool hovered = universeChip.HasPoint(GetLocalMousePosition());
            DrawChip(universeChip, hovered ? Accent : WithAlpha(Accent, 0.45f));
            DrawString(
                font,
                new Vector2(universeChip.Position.X + ChipPaddingX, universeChip.Position.Y + ChipBaselineOffset),
                universeText,
                HorizontalAlignment.Left,
                -1f,
                UniverseChipFontSize,
                hovered ? Colors.White : TextMain);
        }

        DrawChip(legendChip, WithAlpha(Accent, 0.45f));
        DrawString(
            font,
            new Vector2(legendChip.Position.X + ChipPaddingX, legendChip.Position.Y + ChipBaselineOffset),
            legendText,
            HorizontalAlignment.Left,
            -1f,
            LabelFontSize,
            TextMain);

        DrawChip(scaleChip, WithAlpha(Accent, 0.45f));
        int barStartX = (int)scaleChip.Position.X + ScaleChipPaddingLeft;
        int barEndX = barStartX + scaleBarPx;
        int barY = BottomChipTop + ScaleBarCenterOffsetY;
        DrawLine(new Vector2(barStartX, barY), new Vector2(barEndX, barY), ScaleBarColor, 2f);
        DrawLine(
            new Vector2(barStartX, barY - ScaleBarTickHalf),
            new Vector2(barStartX, barY + ScaleBarTickHalf),
            ScaleBarColor,
            2f);
        DrawLine(
            new Vector2(barEndX, barY - ScaleBarTickHalf),
            new Vector2(barEndX, barY + ScaleBarTickHalf),
            ScaleBarColor,
            2f);
        DrawString(
            font,
            new Vector2(barEndX + ChipGap, scaleChip.Position.Y + ChipBaselineOffset),
            scaleText,
            HorizontalAlignment.Left,
            -1f,
            LabelFontSize,
            TextMain);

        DrawRect(MapRect, MapBorder, false, 1f);
    }

    private void DrawGrid()
    {
        float left = MapRect.Position.X + 1f;
        float right = MapRect.End.X - 1f;
        float top = MapRect.Position.Y + 1f;
        float bottom = MapRect.End.Y - 1f;

        // Сетка 4x4: средние линии (i == GridDivisions / 2) совпадают с перекрестием в центре.
        for (int i = 1; i < GridDivisions; i++)
        {
            int gridX = MapLeft + ((MapSize * i) / GridDivisions);
            int gridY = MapTop + ((MapSize * i) / GridDivisions);
            Color color = i == GridDivisions / 2 ? CrosshairColor : GridColor;
            DrawLine(new Vector2(gridX, top), new Vector2(gridX, bottom), color, 1f);
            DrawLine(new Vector2(left, gridY), new Vector2(right, gridY), color, 1f);
        }
    }

    private static float ComputeScale(
        StarSystemModel model,
        IReadOnlyList<CuriosityInstance> curiosities,
        IReadOnlyList<PlanemoInstance> planemos)
    {
        double maxApoapsis = 1.0;
        for (int i = 0; i < model.BodyCount; i++)
        {
            OrbitData orbit = model.Body(i).Orbit;
            double apoapsis = orbit.SemiMajorAxis * (1.0 + orbit.Eccentricity);
            if (apoapsis > maxApoapsis)
            {
                maxApoapsis = apoapsis;
            }
        }

        for (int i = 0; i < curiosities.Count; i++)
        {
            if (curiosities[i].Orbit is { } orbit)
            {
                double apoapsis = orbit.SemiMajorAxis * (1.0 + orbit.Eccentricity);
                if (apoapsis > maxApoapsis)
                {
                    maxApoapsis = apoapsis;
                }
            }
        }

        // Планеты-сироты живут далеко за поясом планет; масштаб карты учитывает и их,
        // иначе маркеры прижимались бы к рамке и налезали друг на друга.
        for (int i = 0; i < planemos.Count; i++)
        {
            double distance = planemos[i].OrbitRadiusAu;
            if (distance > maxApoapsis)
            {
                maxApoapsis = distance;
            }
        }

        return ((MapSize * 0.5f) - MapPadding) / (float)maxApoapsis;
    }

    private void DrawSelectedCuriosityOrbit(Vector2 center, float scale, double time)
    {
        if (SelectedCuriosity is not { Orbit: { } orbit })
        {
            return;
        }

        _orbitRun.Clear();
        for (int sample = 0; sample <= OrbitSamples; sample++)
        {
            double t = orbit.PeriodSeconds * sample / OrbitSamples;
            AppendOrbitPoint(MapPoint(OrbitalMechanics.PositionAt(orbit, t), center, scale), OrbitSelectedColor);
        }

        FlushOrbitRun(OrbitSelectedColor);
    }

    /// <summary>
    /// Добавляет точку орбиты к текущему видимому отрезку. За границей карты отрезок
    /// закрывается и начинается заново: при зуме орбита уходит за кадр, и «сшивать» её по краю
    /// нельзя — иначе на рамке появляются ложные прямые линии.
    /// </summary>
    private void AppendOrbitPoint(Vector2 point, Color color)
    {
        if (OrbitClipRect.HasPoint(point))
        {
            _orbitRun.Add(point);
            return;
        }

        FlushOrbitRun(color);
    }

    private void FlushOrbitRun(Color color)
    {
        if (_orbitRun.Count >= 2)
        {
            DrawPolyline(_orbitRun.ToArray(), color, 1f);
        }

        _orbitRun.Clear();
    }

    private Vector2[] LayoutMarkers(
        StarSystemModel model,
        double time,
        Vector2 center,
        float scale,
        Rect2 iconBounds)
    {
        _markers.Clear();
        var planetPoints = new Vector2[model.BodyCount];
        for (int i = 0; i < model.BodyCount; i++)
        {
            Vector3D world = model.BodyPosition(i, time);
            Vector2 point = Snap(ClampPoint(MapPoint(world, center, scale), iconBounds));
            planetPoints[i] = point;
            SystemBody body = model.Body(i);
            float radius = PlanetMarkerRadius(body.Planet.Type);
            _markers.Add(new SystemMapMarker(
                SystemMapMarkerKind.Body,
                i,
                point.X,
                point.Y,
                radius + MarkerOutlineExtra,
                body.Planet.Name));
        }

        if (model.Station is { } station)
        {
            Vector2 point = Snap(ClampPoint(MapPoint(model.StationPosition(time), center, scale), iconBounds));
            _markers.Add(new SystemMapMarker(
                SystemMapMarkerKind.Station,
                -1,
                point.X,
                point.Y,
                StationOutlineRadius + MarkerOutlineExtra,
                station.Name));
        }

        List<int> visible = VisibleCuriosityIndices();
        for (int k = 0; k < visible.Count; k++)
        {
            int index = visible[k];
            CuriosityInstance item = Curiosities[index];
            Vector2? point = CuriosityMapPoint(model, item, time, center, scale, iconBounds, out float radius);
            if (point is not { } anchored)
            {
                continue;
            }

            _markers.Add(new SystemMapMarker(
                SystemMapMarkerKind.Curiosity,
                index,
                anchored.X,
                anchored.Y,
                radius,
                item.Name));
        }

        List<int> visiblePlanemos = VisiblePlanemoIndices();
        for (int k = 0; k < visiblePlanemos.Count; k++)
        {
            int index = visiblePlanemos[k];
            PlanemoInstance item = Planemos[index];
            Vector2 point = Snap(ClampPoint(MapPoint(item.PositionAt(time), center, scale), iconBounds));
            _markers.Add(new SystemMapMarker(
                SystemMapMarkerKind.Planemo,
                index,
                point.X,
                point.Y,
                PlanemoMarkerRadius,
                item.Name));
        }

        return planetPoints;
    }

    /// <summary>
    /// Пиксельная точка диковинки: бейдж аномалии смещён от планеты-хозяина, чтобы клик по планете
    /// выбирал планету, а клик по ромбу — диковинку. Радиус — размер видимого ромба.
    /// </summary>
    private static Vector2? CuriosityMapPoint(
        StarSystemModel model,
        CuriosityInstance item,
        double time,
        Vector2 center,
        float scale,
        Rect2 iconBounds,
        out float radius)
    {
        radius = 0f;
        Vector3D world;
        if (item.Anchor == CuriosityAnchor.PlanetBody)
        {
            if (item.HostBodyIndex < 0 || item.HostBodyIndex >= model.BodyCount)
            {
                return null;
            }

            world = model.BodyPosition(item.HostBodyIndex, time);
        }
        else if (item.Orbit is { } orbit)
        {
            world = OrbitalMechanics.PositionAt(orbit, time);
        }
        else
        {
            return null;
        }

        Vector2 point = Snap(ClampPoint(MapPoint(world, center, scale), iconBounds));
        if (item.Kind == CuriosityKind.PlanetAnomaly)
        {
            radius = 4.6f;
            return point + new Vector2(6f, -6f);
        }

        radius = 5.6f;
        return point;
    }

    private void DrawCuriosities()
    {
        if (Model is null)
        {
            return;
        }

        for (int i = 0; i < _markers.Count; i++)
        {
            SystemMapMarker marker = _markers[i];
            if (marker.Kind != SystemMapMarkerKind.Curiosity
                || marker.Index < 0
                || marker.Index >= Curiosities.Count)
            {
                continue;
            }

            CuriosityInstance item = Curiosities[marker.Index];
            Vector2 point = new(marker.X, marker.Y);
            bool discovered = IsCuriosityDiscovered(item.Id);
            Color color = CuriosityRarityColor(item.Rarity);
            bool selected = marker.Index == SelectedCuriosityIndex;

            if (item.Kind == CuriosityKind.PlanetAnomaly)
            {
                // Аномальная планета: кольцо-аномалия вокруг планеты и ромб-бейдж рядом.
                // Бейдж смещён на (6, −6) в LayoutMarkers, поэтому кольцо возвращаем к планете.
                Vector2 planetPoint = point - new Vector2(6f, -6f);
                DrawArc(
                    planetPoint,
                    PlanetRadiusLarge + 2.5f,
                    0f,
                    Mathf.Tau,
                    SelectedRingSegments,
                    discovered ? color : WithAlpha(color, 0.75f),
                    1.3f);
                DrawCuriosityDiamond(point, 3.6f, color, discovered);
            }
            else
            {
                DrawCuriosityDiamond(point, 4.6f, color, discovered);
            }

            if (selected)
            {
                DrawArc(
                    point,
                    marker.Radius + 4f,
                    0f,
                    Mathf.Tau,
                    SelectedRingSegments,
                    SelectionColor,
                    SelectedRingWidth);
            }
        }
    }

    private void DrawCuriosityDiamond(Vector2 center, float radius, Color color, bool discovered)
    {
        var points = new[]
        {
            center + new Vector2(0f, -radius),
            center + new Vector2(radius, 0f),
            center + new Vector2(0f, radius),
            center + new Vector2(-radius, 0f),
            center + new Vector2(0f, -radius),
        };
        if (discovered)
        {
            DrawColoredPolygon(new[] { points[0], points[1], points[2], points[3] }, color);
            DrawPolyline(points, MarkerOutline, 1.2f);
            DrawCircle(center, 1.1f, new Color(0.02f, 0.03f, 0.05f, 0.9f));
        }
        else
        {
            DrawPolyline(points, WithAlpha(color, 0.95f), 1.4f);
            DrawCircle(center, 1.1f, WithAlpha(color, 0.9f));
        }
    }

    private static Color PlanemoRarityColor(PlanemoRarity rarity) => rarity switch
    {
        PlanemoRarity.Legendary => new Color(1.0f, 0.38f, 0.82f, 1f),
        PlanemoRarity.Rare => new Color(1.0f, 0.78f, 0.28f, 1f),
        _ => new Color(0.45f, 0.78f, 1.0f, 1f),
    };

    /// <summary>
    /// Рисует маркеры планет-сирот: полый ромб — ещё не открыт, залитый — открыт, зелёная точка —
    /// находка заявлена. Цвет — по редкости архетипа, выбранный маркер обводится кольцом.
    /// </summary>
    private void DrawPlanemos()
    {
        for (int i = 0; i < _markers.Count; i++)
        {
            SystemMapMarker marker = _markers[i];
            if (marker.Kind != SystemMapMarkerKind.Planemo
                || marker.Index < 0
                || marker.Index >= Planemos.Count)
            {
                continue;
            }

            PlanemoInstance item = Planemos[marker.Index];
            Vector2 point = new(marker.X, marker.Y);
            bool discovered = IsPlanemoDiscovered(item.Id);
            bool claimed = IsPlanemoClaimed(item.Id);
            Color color = PlanemoRarityColor(item.Rarity);
            DrawCuriosityDiamond(point, 4.2f, color, discovered);
            if (claimed)
            {
                DrawCircle(point, 1.5f, Green);
            }

            if (marker.Index == SelectedPlanemoIndex)
            {
                DrawArc(
                    point,
                    marker.Radius + 4f,
                    0f,
                    Mathf.Tau,
                    SelectedRingSegments,
                    SelectionColor,
                    SelectedRingWidth);
            }
        }
    }

    /// <summary>Рисует пунктирный маршрут от корабля к выбранной планете-сироте.</summary>
    private void DrawSelectedPlanemoRoute(Vector2 center, float scale, SimulationSnapshot snapshot)
    {
        if (SelectedPlanemo is not { } planemo)
        {
            return;
        }

        Rect2 iconBounds = MapRect.Grow(-MapIconInset);
        Vector2 ship = Snap(ClampPoint(MapPoint(snapshot.Position, center, scale), iconBounds));
        Vector2 target = Snap(ClampPoint(
            MapPoint(planemo.PositionAt(snapshot.SimTime), center, scale),
            iconBounds));
        if (ship.DistanceSquaredTo(target) < 4f)
        {
            return;
        }

        DrawDashedLine(ship, target, WithAlpha(Accent, 0.6f), 1f, 4f);
    }

    private void DrawOrbits(StarSystemModel model, Vector2 center, float scale, int targetIndex)
    {
        // Два прохода: сперва обычные орбиты, затем подсвеченные (выбранное тело и цель) поверх них.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < model.BodyCount; i++)
            {
                bool highlighted = i == SelectedBody || i == targetIndex;
                if ((pass == 0) == highlighted)
                {
                    continue;
                }

                OrbitData orbit = model.Body(i).Orbit;
                Color orbitColor = i == SelectedBody
                    ? OrbitSelectedColor
                    : i == targetIndex ? OrbitTargetColor : OrbitColor;

                _orbitRun.Clear();
                for (int sample = 0; sample <= OrbitSamples; sample++)
                {
                    double t = orbit.PeriodSeconds * sample / OrbitSamples;
                    AppendOrbitPoint(MapPoint(OrbitalMechanics.PositionAt(orbit, t), center, scale), orbitColor);
                }

                FlushOrbitRun(orbitColor);
            }
        }
    }

    private void DrawStar(Vector2 center, SpectralClass starClass)
    {
        (Color starColor, _) = PlanetVisuals.Star(starClass);
        Color bright = starColor.Lerp(Colors.White, 0.25f);
        DrawCircle(center, StarGlowOuterRadius, WithAlpha(bright, 0.1f));
        DrawCircle(center, StarGlowInnerRadius, WithAlpha(bright, 0.22f));
        DrawCircle(center, StarCoreRadius, bright);
        DrawArc(center, StarRingRadius, 0f, Mathf.Tau, SelectedRingSegments, WithAlpha(bright, 0.85f), StarRingWidth);
    }

    private void DrawPlanets(StarSystemModel model, Vector2[] points, int targetIndex, double time)
    {
        for (int i = 0; i < model.BodyCount; i++)
        {
            SystemBody body = model.Body(i);
            Vector2 point = points[i];
            float radius = PlanetMarkerRadius(body.Planet.Type);
            Color color = PlanetVisuals.BaseColor(body.Planet.Type).Lerp(Colors.White, 0.18f);
            Vector2 sunDirection = MapDirection(
                PlanetIllumination.MapSunDirection(model.BodyPosition(i, time)));

            // Тёмная окантовка + заливка: маркер не теряется на фоне орбит и сетки.
            DrawCircle(point, radius + MarkerOutlineExtra, MarkerOutline);
            DrawCircle(point, radius, color);
            DrawNightSide(point, radius, sunDirection, color);
            if (radius >= PlanetRadiusMedium)
            {
                // Блик смещён к светилу: диск читается как освещённая сфера, а не плоский кружок.
                Vector2 highlight = point + (sunDirection * (radius * 0.45f));
                DrawCircle(highlight, 1f, color.Lerp(Colors.White, 0.55f));
            }

            if (i == targetIndex)
            {
                DrawArc(point, radius + TargetRingOffset, 0f, Mathf.Tau, TargetRingSegments, Accent, TargetRingWidth);
            }

            if (i == SelectedBody)
            {
                DrawArc(
                    point,
                    radius + SelectedRingOffset,
                    0f,
                    Mathf.Tau,
                    SelectedRingSegments,
                    SelectionColor,
                    SelectedRingWidth);
            }
        }
    }

    /// <summary>
    /// Затемняет ночную половину маркера планеты. Терминатор — диаметр, перпендикулярный
    /// направлению на звезду в плоскости карты; рисуем полукруг со стороны, противоположной светилу.
    /// </summary>
    private void DrawNightSide(Vector2 center, float radius, Vector2 sunDirection, Color planetColor)
    {
        if (radius < 2f || sunDirection.LengthSquared() < 1e-6f)
        {
            return;
        }

        Vector2 antiSun = -sunDirection;
        float baseAngle = Mathf.Atan2(antiSun.Y, antiSun.X);
        float halfPi = Mathf.Pi * 0.5f;
        int segments = radius >= PlanetRadiusMedium ? 10 : 8;
        var polygon = new Vector2[segments + 2];
        polygon[0] = center + FromAngle(baseAngle - halfPi, radius);
        for (int i = 0; i <= segments; i++)
        {
            float angle = baseAngle - halfPi + (Mathf.Pi * i / segments);
            polygon[i + 1] = center + FromAngle(angle, radius);
        }

        DrawColoredPolygon(polygon, WithAlpha(planetColor.Darkened(0.62f), 0.94f));
    }

    /// <summary>Переводит направление ядра (X вправо, Y вверх) в экранное (Y вниз).</summary>
    private static Vector2 MapDirection(Vector2D direction)
        => new((float)direction.X, -(float)direction.Y);

    private static Vector2 FromAngle(float angle, float radius)
        => new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

    private void DrawStation(StarSystemModel model, int targetIndex)
    {
        if (model.Station is null || !TryFindMarker(SystemMapMarkerKind.Station, -1, out SystemMapMarker marker))
        {
            return;
        }

        var point = new Vector2(marker.X, marker.Y);
        DrawDiamond(point, StationOutlineRadius, MarkerOutline);
        DrawDiamond(point, StationCoreRadius, StationColor);
        if (targetIndex == WorldSimulation.StationTargetIndex)
        {
            DrawArc(point, StationOutlineRadius + TargetRingOffset, 0f, Mathf.Tau, TargetRingSegments, Accent, TargetRingWidth);
        }

        if (SelectedBody == WorldSimulation.StationTargetIndex)
        {
            DrawArc(
                point,
                StationOutlineRadius + SelectedRingOffset,
                0f,
                Mathf.Tau,
                SelectedRingSegments,
                SelectionColor,
                SelectedRingWidth);
        }
    }

    /// <summary>Ищет маркер нужного вида в раскладке текущего кадра.</summary>
    private bool TryFindMarker(SystemMapMarkerKind kind, int index, out SystemMapMarker marker)
    {
        for (int i = 0; i < _markers.Count; i++)
        {
            if (_markers[i].Kind == kind && _markers[i].Index == index)
            {
                marker = _markers[i];
                return true;
            }
        }

        marker = default;
        return false;
    }

    /// <summary>Подсветка маркера под курсором: кольцо и подпись, чтобы выбор был очевиден.</summary>
    private void DrawHoverMarker(Font font)
    {
        if (_hoverMarker is not { } marker)
        {
            return;
        }

        DrawArc(
            new Vector2(marker.X, marker.Y),
            marker.Radius + 3f,
            0f,
            Mathf.Tau,
            SelectedRingSegments,
            WithAlpha(Accent, 0.9f),
            1f);

        string text = FitText(font, marker.Name, MapSize - (3 * MapChipMargin), UniverseChipFontSize);
        if (text.Length == 0)
        {
            return;
        }

        float textWidth = Measure(font, text, UniverseChipFontSize);
        float labelX = Mathf.Clamp(
            marker.X - (textWidth * 0.5f),
            MapRect.Position.X + MapChipMargin,
            Mathf.Max(MapRect.Position.X + MapChipMargin, MapRect.End.X - MapChipMargin - textWidth));
        float labelY = marker.Y - marker.Radius - HoverLabelStep;
        if (labelY - HoverLabelAscent < MapRect.Position.Y + MapChipMargin)
        {
            labelY = marker.Y + marker.Radius + HoverLabelAscent + HoverLabelStep;
        }

        var labelRect = new Rect2(
            labelX - LabelBackdropGrow,
            labelY - HoverLabelAscent,
            textWidth + (2 * LabelBackdropGrow),
            LabelHeight);
        DrawRect(labelRect, ChipBackground);
        DrawString(
            font,
            new Vector2(labelX, labelY),
            text,
            HorizontalAlignment.Left,
            -1f,
            UniverseChipFontSize,
            TextMain);
    }

    private void DrawDiamond(Vector2 center, float radius, Color color)
    {
        var points = new[]
        {
            new Vector2(center.X, center.Y - radius),
            new Vector2(center.X + radius, center.Y),
            new Vector2(center.X, center.Y + radius),
            new Vector2(center.X - radius, center.Y),
        };
        DrawColoredPolygon(points, color);
    }

    private void DrawShip(SimulationSnapshot snapshot, Vector2 center, float scale, Rect2 iconBounds)
    {
        Vector3D forward = snapshot.Orientation.Rotate(ShipAxes.Forward);
        var direction = new Vector2((float)forward.X, -(float)forward.Y);
        if (direction.LengthSquared() < ShipMinDirectionSq)
        {
            // Корабль смотрит вдоль оси Z и проецируется в точку — берём проекцию скорости.
            Vector3D velocity = snapshot.Velocity;
            var velocityDirection = new Vector2((float)velocity.X, -(float)velocity.Y);
            direction = velocityDirection.LengthSquared() > ShipMinDirectionSq
                ? velocityDirection
                : new Vector2(0f, -1f);
        }

        direction = direction.Normalized();
        var right = new Vector2(-direction.Y, direction.X);
        Vector2 point = Snap(ClampPoint(MapPoint(snapshot.Position, center, scale), iconBounds));

        // Тёмный контур чуть большего размера, затем яркая заливка — треугольник читается на любом фоне.
        Vector2 outlineNose = point + (direction * ShipOutlineNoseLength);
        Vector2 outlineLeft = point - (direction * ShipOutlineTailLength) - (right * ShipOutlineHalfWidth);
        Vector2 outlineRight = point - (direction * ShipOutlineTailLength) + (right * ShipOutlineHalfWidth);
        DrawColoredPolygon(new[] { outlineNose, outlineRight, outlineLeft }, ShipOutline);

        Vector2 nose = point + (direction * ShipNoseLength);
        Vector2 left = point - (direction * ShipTailLength) - (right * ShipHalfWidth);
        Vector2 rightWing = point - (direction * ShipTailLength) + (right * ShipHalfWidth);
        DrawColoredPolygon(new[] { nose, rightWing, left }, ShipColor);
    }

    private (Rect2 Rect, string Text) LayoutSelectedChip(Font font, StarSystemModel model)
    {
        string text = SelectedCuriosity is { } selectedCuriosity
            ? $"выбрано: ◇ {selectedCuriosity.Name}"
            : SelectedBody == WorldSimulation.StationTargetIndex && model.HasStation
                ? $"выбрано: станция «{model.Station?.Name ?? "станция"}»"
                : SelectedBody >= 0 && SelectedBody < model.BodyCount
                    ? $"выбрано: {SelectedBody + 1}. {model.Body(SelectedBody).Planet.Name}"
                    : NoSelectionText;
        float maxTextWidth = MapSize - (2 * MapChipMargin) - (2 * ChipPaddingX);
        text = FitText(font, text, maxTextWidth, SelectedTagFontSize);
        int chipWidth = Mathf.CeilToInt(Measure(font, text, SelectedTagFontSize)) + (2 * ChipPaddingX);
        var rect = new Rect2(SelectedChipLeft, SelectedChipTop, chipWidth, ChipHeight);
        return (rect, text);
    }

    private (Rect2 Rect, string Text, int BarPixels) LayoutScaleChip(Font font, float scale)
    {
        // Подбираем «круглое» число единиц, чтобы длина отрезка была в пределах ~17..43 px.
        double rawUnits = ScaleBarTargetPx / Math.Max(scale, (float)MinScale);
        double niceUnits = NiceScaleValue(rawUnits);
        float barLength = Mathf.Clamp((float)(niceUnits * scale), ScaleBarMinPx, ScaleBarMaxPx);
        int barPixels = Mathf.RoundToInt(barLength);
        string text = "масштаб: " + niceUnits.ToString("0.###", CultureInfo.InvariantCulture) + " а.е.";
        float textWidth = Measure(font, text, LabelFontSize);
        int chipWidth = ScaleChipPaddingLeft + barPixels + ChipGap + Mathf.CeilToInt(textWidth) + ScaleChipPaddingRight;
        int chipLeft = MapLeft + MapSize - MapChipMargin - chipWidth;
        var rect = new Rect2(chipLeft, BottomChipTop, chipWidth, ChipHeight);
        return (rect, text, barPixels);
    }

    private (Rect2 Rect, string Text) LayoutLegendChip(Font font, Rect2 scaleChip)
    {
        int left = MapLeft + MapChipMargin;
        float maxTextWidth = scaleChip.Position.X - ChipGap - left - (2 * ChipPaddingX);
        string text = FitText(font, LegendText, Mathf.Max(40f, maxTextWidth), LabelFontSize);
        int chipWidth = Mathf.CeilToInt(Measure(font, text, LabelFontSize)) + (2 * ChipPaddingX);
        var rect = new Rect2(left, BottomChipTop, chipWidth, ChipHeight);
        return (rect, text);
    }

    private void DrawChip(Rect2 rect, Color borderColor)
    {
        DrawRect(rect, ChipBackground);
        DrawRect(rect, borderColor, false, ChipBorderWidth);
    }

    /// <summary>
    /// Плашка «мироздание ›» в свободном правом верхнем углу карты: мышиный путь к слою
    /// карты мироздания (то же, что Shift+Tab). Сжимается, чтобы не наезжать на выбранное тело.
    /// </summary>
    private (Rect2 Rect, string Text) LayoutUniverseChip(Font font, Rect2 selectedChip)
    {
        float right = MapLeft + MapSize - MapChipMargin;
        float maxWidth = right - (selectedChip.Position.X + selectedChip.Size.X) - ChipGap - (2 * ChipPaddingX);
        if (maxWidth < 40f)
        {
            return (default, string.Empty);
        }

        string text = FitText(font, UniverseChipText, maxWidth, UniverseChipFontSize);
        if (text.Length == 0)
        {
            return (default, string.Empty);
        }

        int chipWidth = Mathf.CeilToInt(Measure(font, text, UniverseChipFontSize)) + (2 * ChipPaddingX);
        var rect = new Rect2(right - chipWidth, SelectedChipTop, chipWidth, ChipHeight);
        return (rect, text);
    }

    private void DrawBodyLabels(
        Font font,
        Vector2[] points,
        int targetIndex,
        Rect2 selectedChip,
        Rect2 legendChip,
        Rect2 scaleChip,
        Rect2 universeChip)
    {
        int count = points.Length;
        if (count == 0)
        {
            return;
        }

        // Приоритет у выбранного тела и цели; остальные номера идут от внешних планет к внутренним,
        // потому что внутренние орбиты сжаты к центру и их подписи чаще всего сталкиваются.
        var order = new List<int>(count);
        if (SelectedBody >= 0 && SelectedBody < count)
        {
            order.Add(SelectedBody);
        }

        if (targetIndex >= 0 && targetIndex < count && targetIndex != SelectedBody)
        {
            order.Add(targetIndex);
        }

        for (int i = count - 1; i >= 0; i--)
        {
            if (i == SelectedBody || i == targetIndex)
            {
                continue;
            }

            order.Add(i);
        }

        var placed = new List<Rect2>(count);
        var occupied = new[] { selectedChip, legendChip, scaleChip, universeChip };
        float minX = MapRect.Position.X + MapInnerInset + 1f;
        float maxX = MapRect.End.X - MapInnerInset - 1f;
        float minY = MapRect.Position.Y + MapInnerInset + LabelAscent;
        float maxY = MapRect.End.Y - MapInnerInset - 2f;

        foreach (int index in order)
        {
            Vector2 point = points[index];
            string text = (index + 1).ToString(CultureInfo.InvariantCulture);
            float textWidth = Measure(font, text, LabelFontSize);
            float labelX = Mathf.Round(point.X + LabelOffsetX);
            float labelY = Mathf.Round(point.Y + LabelOffsetY);

            // У правого края зеркалим номер влево, затем прижимаем к границам карты.
            if (labelX + textWidth > maxX)
            {
                labelX = Mathf.Round(point.X - LabelOffsetX - textWidth);
            }

            labelX = Mathf.Clamp(labelX, minX, Mathf.Max(minX, maxX - textWidth));
            labelY = Mathf.Clamp(labelY, minY, maxY);

            var labelRect = new Rect2(labelX, labelY - LabelAscent, textWidth, LabelHeight);
            if (IsLabelBlocked(labelRect, placed, occupied))
            {
                continue;
            }

            placed.Add(labelRect);
            DrawRect(labelRect.Grow(LabelBackdropGrow), LabelBackdrop);
            Color color = index == SelectedBody
                ? SelectionColor
                : index == targetIndex ? Accent : LabelColor;
            DrawString(font, new Vector2(labelX, labelY), text, HorizontalAlignment.Left, -1f, LabelFontSize, color);
        }
    }

    private static bool IsLabelBlocked(Rect2 rect, List<Rect2> placed, Rect2[] occupied)
    {
        Rect2 padded = rect.Grow(LabelCollisionPadding);
        for (int i = 0; i < occupied.Length; i++)
        {
            if (padded.Intersects(occupied[i]))
            {
                return true;
            }
        }

        Vector2 center = rect.Position + (rect.Size * 0.5f);
        for (int i = 0; i < placed.Count; i++)
        {
            Rect2 other = placed[i];
            if (padded.Intersects(other.Grow(LabelCollisionPadding)))
            {
                return true;
            }

            Vector2 otherCenter = other.Position + (other.Size * 0.5f);
            if (center.DistanceTo(otherCenter) < LabelMinSpacing)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------------
    // Информационная колонка
    // ---------------------------------------------------------------------

    private void DrawInfo(Font font, StarSystemModel model, SimulationSnapshot snapshot)
    {
        DrawRect(InfoRect, InfoBackground);
        DrawRect(InfoRect, InfoBorder, false, 1f);

        float x = InfoLeft + InfoPaddingX;
        float contentWidth = InfoContentWidth;

        // ----- Блок 1: система -----
        InfoField systemNameField = new(string.Empty, model.System.Name, TextMain, 2, truncatable: true);
        string planetCountText = model.System.HasAsteroidBelt
            ? FormatInvariant($"{model.BodyCount} · пояс: есть")
            : FormatInvariant($"{model.BodyCount} · пояса нет");
        InfoField stationField = new("Станция: ", model.Station?.Name ?? "нет", TextMain, 2, truncatable: true);
        var systemFields = new List<InfoField>
        {
            systemNameField,
            new("Звезда: ", StarLabel(model.System.Star), TextMain, 1),
            new("Фракция: ", FactionLabel(model.System.ControllingFaction), TextMain, 1),
            new("Экономика: ", EconomyLabel(model.System.Economy), TextMain, 1),
            new("Планет: ", planetCountText, TextMain, 1),
            stationField,
        };

        // ----- Блок 2: выбранное тело / диковинка -----
        var selectedFields = new List<InfoField>();
        InfoField? selectedTitleField = null;
        InfoField? resourcesField = null;
        InfoField? curiosityDescriptionField = null;
        InfoField? rotationDayField = null;
        InfoField? rotationTiltField = null;
        if (SelectedCuriosity is { } selectedCuriosity)
        {
            bool discovered = IsCuriosityDiscovered(selectedCuriosity.Id);
            Vector3D world = ResolveCuriosityWorld(model, selectedCuriosity, snapshot.SimTime);
            double distance = (world - snapshot.Position).Length;
            selectedTitleField = new InfoField(
                string.Empty,
                FormatInvariant($"◇ {selectedCuriosity.Name}"),
                SelectionColor,
                2,
                truncatable: true);
            selectedFields.Add(selectedTitleField);
            selectedFields.Add(new InfoField(
                "Тип: ",
                CuriosityUiText.FormatTypeLine(selectedCuriosity),
                TextMain,
                2,
                truncatable: true));
            selectedFields.Add(new InfoField("Редкость: ", CuriosityUiText.FormatRarityLine(selectedCuriosity), TextMain, 1));
            selectedFields.Add(new InfoField(
                "Статус: ",
                CuriosityUiText.FormatStatusLabel(discovered),
                discovered ? Green : TextDim,
                1));
            selectedFields.Add(new InfoField("Дистанция: ", FlightScaleBands.FormatDistanceAu(distance), TextMain, 1));
            curiosityDescriptionField = new InfoField(
                "Описание: ",
                selectedCuriosity.Description,
                TextMain,
                3,
                truncatable: true,
                droppable: true);
            selectedFields.Add(curiosityDescriptionField);
        }
        else if (SelectedPlanemo is { } selectedPlanemo)
        {
            PlanemoJournalEntry? entry = PlanemoLog?.GetEntry(selectedPlanemo.Id);
            PlanemoRoutePlan route = PlanemoRoute.Plan(
                selectedPlanemo,
                snapshot.Position,
                snapshot.Velocity,
                snapshot.SimTime);
            PlanemoSurveyResult? survey = entry is { Claimed: true } && selectedPlanemo.HasPayload
                ? PlanemoSurvey.Evaluate(WorldSeed, selectedPlanemo, claimed: true)
                : null;
            IReadOnlyList<string> card = PlanemoUiText.FormatCardLines(selectedPlanemo, entry, route, survey);
            selectedTitleField = new InfoField(
                string.Empty,
                card[0],
                SelectionColor,
                2,
                truncatable: true);
            selectedFields.Add(selectedTitleField);
            for (int i = 1; i < card.Count; i++)
            {
                selectedFields.Add(new InfoField(
                    string.Empty,
                    card[i],
                    TextMain,
                    2,
                    truncatable: true,
                    droppable: i >= 4));
            }
        }
        else if (SelectedBody == WorldSimulation.StationTargetIndex && model.HasStation && model.Station is { } selectedStation)
        {
            double stationDistance = model.DistanceToStation(snapshot.Position, snapshot.SimTime);
            int hostIndex = Math.Clamp(selectedStation.HostBodyIndex, 0, Math.Max(0, model.BodyCount - 1));
            string hostName = model.BodyCount > 0 ? model.Body(hostIndex).Planet.Name : "—";
            selectedTitleField = new InfoField(
                string.Empty,
                FormatInvariant($"Станция «{selectedStation.Name}»"),
                SelectionColor,
                2,
                truncatable: true);
            selectedFields.Add(selectedTitleField);
            selectedFields.Add(new InfoField("Тип: ", selectedStation.Type.ToString(), TextMain, 1));
            selectedFields.Add(new InfoField("Хозяин: ", hostName, TextMain, 1));
            selectedFields.Add(new InfoField("До корабля: ", FlightScaleBands.FormatDistanceAu(stationDistance), TextMain, 1));
            selectedFields.Add(new InfoField("Стыковка: ", Controls.Format("цель доступна ({dock} / {autonav})"), Accent, 2, truncatable: true));
        }
        else if (SelectedBody >= 0 && SelectedBody < model.BodyCount)
        {
            SystemBody body = model.Body(SelectedBody);
            double distance = model.DistanceToBody(SelectedBody, snapshot.Position, snapshot.SimTime);
            selectedTitleField = new InfoField(
                string.Empty,
                FormatInvariant($"{SelectedBody + 1}. {body.Planet.Name}"),
                SelectionColor,
                2,
                truncatable: true);
            resourcesField = new InfoField(
                "Ресурсы: ",
                body.Planet.Resources.Count > 0 ? string.Join(", ", body.Planet.Resources) : NoResourcesText,
                TextMain,
                2,
                truncatable: true,
                droppable: true);
            selectedFields.Add(selectedTitleField);
            selectedFields.Add(new InfoField("Тип: ", PlanetTypeLabel(body.Planet.Type), TextMain, 1));
            double gravityG = body.Planet.Gravity;
            double gravityMs2 = FlightScaleBands.GravityMetersPerSecondSquared(gravityG);
            selectedFields.Add(new InfoField(
                "Гравитация: ",
                FormatInvariant($"{gravityG:0.00} g ({gravityMs2:0.0} м/с²)"),
                TextMain,
                1));
            double radiusKm = body.Radius * FlightScaleBands.AuKm;
            selectedFields.Add(new InfoField("Радиус: ", FormatInvariant($"{radiusKm:0} км"), TextMain, 1));

            PlanetRotationData rotation = EnsureRotations(model).Body(SelectedBody);
            Vector3D planetPosition = model.BodyPosition(SelectedBody, snapshot.SimTime);
            PlanetSeason season = PlanetIllumination.NorthernSeason(rotation, planetPosition);
            rotationDayField = new InfoField("Сутки: ", FormatDayLength(rotation), TextMain, 1, droppable: true);
            rotationTiltField = new InfoField(
                "Наклон: ",
                FormatInvariant($"{rotation.ObliquityDegrees:0.#}° · {SeasonLabel(season)}"),
                TextMain,
                1,
                droppable: true);
            selectedFields.Add(rotationDayField);
            selectedFields.Add(rotationTiltField);

            selectedFields.Add(new InfoField("До корабля: ", FlightScaleBands.FormatDistanceAu(distance), TextMain, 1));
            selectedFields.Add(
                new InfoField("Температура: ", FormatInvariant($"{body.Planet.TemperatureCelsius:0} °C"), TextMain, 1));
            selectedFields.Add(resourcesField);
        }
        else
        {
            selectedFields.Add(new InfoField(string.Empty, EmptySelectionText, TextDim, 1));
        }

        // ----- Блок 3: корабль -----
        var shipFields = new List<InfoField>();
        InfoField? dockedField = null;
        InfoField? supercruiseField = null;
        InfoField? autoNavField = null;
        InfoField? cascadeField = null;
        int dockedBody = snapshot.DockedBodyIndex;
        if (snapshot.DockedStation || (dockedBody >= 0 && dockedBody < model.BodyCount))
        {
            string dockedText;
            if (snapshot.DockedStation)
            {
                string stationName = string.IsNullOrWhiteSpace(snapshot.StationName)
                    ? model.Station?.Name ?? "станция"
                    : snapshot.StationName;
                dockedText = "СТЫКОВКА: " + stationName;
            }
            else
            {
                dockedText = "ПОСАДКА: " + model.Body(dockedBody).Planet.Name;
            }

            dockedField = new InfoField(string.Empty, dockedText, Green, 2, truncatable: true, droppable: true);
            shipFields.Add(dockedField);
        }
        else if (snapshot.Landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff
            && snapshot.Landing.BodyIndex >= 0
            && snapshot.Landing.BodyIndex < model.BodyCount)
        {
            string phaseText = snapshot.Landing.Phase == LandingPhase.Descent ? "СНИЖЕНИЕ: " : "ВЗЛЁТ: ";
            dockedField = new InfoField(
                string.Empty,
                phaseText + model.Body(snapshot.Landing.BodyIndex).Planet.Name,
                Green,
                2,
                truncatable: true,
                droppable: true);
            shipFields.Add(dockedField);
        }

        string targetText = snapshot.TargetBodyIndex >= 0 && snapshot.TargetBodyIndex < model.BodyCount
            ? FormatInvariant($"{snapshot.TargetBodyIndex + 1}. {model.Body(snapshot.TargetBodyIndex).Planet.Name}")
            : snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex && model.HasStation
                ? "станция «" + (string.IsNullOrWhiteSpace(snapshot.StationName) ? model.Station?.Name ?? "станция" : snapshot.StationName) + "»"
                : NoTargetText;
        InfoField targetField = new("Цель: ", targetText, Accent, 2, truncatable: true);
        if (snapshot.Supercruise)
        {
            supercruiseField = new InfoField("Режим: ", "СУПЕРКРУИЗ", Accent, 1, droppable: true);
            shipFields.Add(supercruiseField);
        }

        if (snapshot.SpeedMode == FlightSpeedMode.Cascade)
        {
            CascadeDriveSnapshot cascade = snapshot.CascadeDrive;
            string cascadeText = cascade.Phase switch
            {
                CascadeDrivePhase.Charging => FormatInvariant($"КАСКАДЁР: ЗАРЯД {cascade.ChargeProgress * 100.0:0}%"),
                CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3 => FormatInvariant($"КАСКАДЁР {Math.Clamp(cascade.Stage, 1, WorldSimulation.CascadeStageCount)}/{WorldSimulation.CascadeStageCount}"),
                CascadeDrivePhase.Cooldown => FormatInvariant($"КУЛДАУН {cascade.CooldownRemainingSeconds:0.0} с"),
                _ => "КАСКАДЁР",
            };
            cascadeField = new InfoField("Режим: ", cascadeText, Accent, 1, droppable: true);
            shipFields.Add(cascadeField);
        }
        else if (snapshot.AutoNav.Active)
        {
            string phaseText = snapshot.AutoNav.Phase switch
            {
                AutoNavPhase.Align => "разворот",
                AutoNavPhase.Cruise => "суперкруиз",
                AutoNavPhase.Approach => "заход",
                AutoNavPhase.Brake => "торможение",
                AutoNavPhase.Arrived => "прибытие",
                _ => "активен",
            };
            autoNavField = new InfoField("Автопилот: ", "АКТИВЕН (" + phaseText + ")", Accent, 1, droppable: true);
            shipFields.Add(autoNavField);
        }

        string speedText = FlightScaleBands.FormatSpeedAu(snapshot.Speed, snapshot.Supercruise);
        shipFields.Add(new InfoField("Скорость: ", speedText, TextMain, 1));
        shipFields.Add(new InfoField("Топливо: ", FormatInvariant($"{snapshot.Fuel:0.0}"), TextMain, 1));
        shipFields.Add(new InfoField("Δv: ", FlightScaleBands.FormatDeltaVAu(snapshot.RemainingDeltaV), TextMain, 1));
        shipFields.Add(
            new InfoField("Заряд прыжка: ", FormatInvariant($"{snapshot.Computer.JumpCharge / 10}%"), TextMain, 1));
        shipFields.Add(new InfoField("Кредиты: ", FormatInvariant($"{snapshot.Credits:0}"), TextMain, 1));
        shipFields.Add(targetField);

        // Если строк больше, чем помещается в колонку, сначала укорачиваем второстепенные поля
        // до одной строки, затем при необходимости убираем ресурсы и статус стыковки.
        while (CountWrappedLines(font, systemFields, selectedFields, shipFields, contentWidth) > MaxInfoContentLines)
        {
            if (TruncateField(curiosityDescriptionField)
                || TruncateField(resourcesField)
                || TruncateField(dockedField)
                || TruncateField(stationField)
                || TruncateField(systemNameField)
                || TruncateField(targetField)
                || TruncateField(selectedTitleField)
                || DropField(supercruiseField)
                || DropField(autoNavField)
                || DropField(cascadeField)
                || DropField(curiosityDescriptionField)
                || DropField(resourcesField)
                || DropField(dockedField)
                || DropField(rotationTiltField)
                || DropField(rotationDayField))
            {
                continue;
            }

            break;
        }

        List<InfoLine> systemLines = WrapFields(font, systemFields, contentWidth);
        List<InfoLine> selectedLines = WrapFields(font, selectedFields, contentWidth);
        List<InfoLine> shipLines = WrapFields(font, shipFields, contentWidth);

        // Страховка от выхода за нижнюю границу: лишние строки срезаются с конца, а не рисуются поверх.
        int overflow = systemLines.Count + selectedLines.Count + shipLines.Count - MaxInfoContentLines;
        while (overflow > 0 && shipLines.Count > 0)
        {
            shipLines.RemoveAt(shipLines.Count - 1);
            overflow--;
        }

        while (overflow > 0 && selectedLines.Count > 0)
        {
            selectedLines.RemoveAt(selectedLines.Count - 1);
            overflow--;
        }

        while (overflow > 0 && systemLines.Count > 0)
        {
            systemLines.RemoveAt(systemLines.Count - 1);
            overflow--;
        }

        float y = InfoFirstBaseline;
        DrawInfoBlock(font, ref y, x, contentWidth, "СИСТЕМА", Accent, systemLines);
        y += BlockGap;
        DrawInfoBlock(font, ref y, x, contentWidth, "ВЫБРАНО", SelectionColor, selectedLines);
        y += BlockGap;
        DrawInfoBlock(font, ref y, x, contentWidth, "КОРАБЛЬ", Green, shipLines);
    }

    private void DrawInfoBlock(
        Font font,
        ref float y,
        float x,
        float contentWidth,
        string title,
        Color titleColor,
        List<InfoLine> lines)
    {
        DrawString(font, new Vector2(x, y), title, HorizontalAlignment.Left, -1f, SectionFontSize, titleColor);
        float titleWidth = Measure(font, title, SectionFontSize);
        float lineStart = x + titleWidth + 8f;
        if (lineStart < x + contentWidth)
        {
            // Тонкая линия-разделитель уходит вправо от заголовка и не пересекает буквы.
            DrawLine(
                new Vector2(lineStart, y - 4f),
                new Vector2(x + contentWidth, y - 4f),
                WithAlpha(titleColor, 0.35f),
                1f);
        }

        y += HeaderStep;
        foreach (InfoLine line in lines)
        {
            if (line.Label.Length > 0)
            {
                DrawString(font, new Vector2(x, y), line.Label, HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            }

            DrawString(font, new Vector2(x + line.Indent, y), line.Text, HorizontalAlignment.Left, -1f, BodyFontSize, line.TextColor);
            y += LineStep;
        }
    }

    private static int CountWrappedLines(
        Font font,
        List<InfoField> systemFields,
        List<InfoField> selectedFields,
        List<InfoField> shipFields,
        float contentWidth)
        => WrapFields(font, systemFields, contentWidth).Count
            + WrapFields(font, selectedFields, contentWidth).Count
            + WrapFields(font, shipFields, contentWidth).Count;

    private static List<InfoLine> WrapFields(Font font, List<InfoField> fields, float maxWidth)
    {
        var lines = new List<InfoLine>();
        foreach (InfoField field in fields)
        {
            if (field.Dropped || field.MaxLines <= 0)
            {
                continue;
            }

            // Подпись занимает левую колонку; значение переносится с висячим отступом на её ширину.
            float labelWidth = field.Label.Length == 0 ? 0f : Measure(font, field.Label, BodyFontSize);
            float valueWidth = Mathf.Max(32f, maxWidth - labelWidth);
            string[] wrapped = WrapLines(font, field.Value, valueWidth, BodyFontSize, field.MaxLines);
            for (int i = 0; i < wrapped.Length; i++)
            {
                lines.Add(new InfoLine(labelWidth, i == 0 ? field.Label : string.Empty, wrapped[i], field.TextColor));
            }
        }

        return lines;
    }

    private static bool TruncateField(InfoField? field)
    {
        if (field is null || field.Dropped || !field.Truncatable || field.MaxLines <= 1)
        {
            return false;
        }

        field.MaxLines -= 1;
        return true;
    }

    private static bool DropField(InfoField? field)
    {
        if (field is null || field.Dropped || !field.Droppable)
        {
            return false;
        }

        field.Dropped = true;
        return true;
    }

    // ---------------------------------------------------------------------
    // Нижняя подсказка
    // ---------------------------------------------------------------------

    private void DrawFooter(Font font)
    {
        DrawLine(
            new Vector2(HeaderLeft, FooterSeparatorY),
            new Vector2(HeaderRight, FooterSeparatorY),
            FooterLine,
            1f);
        float width = HeaderRight - HeaderLeft;
        string hint = FitText(font, BuildFooterHint(), width, FooterHintFontSize);
        DrawString(
            font,
            new Vector2(HeaderLeft, FooterHintBaseline),
            hint,
            HorizontalAlignment.Left,
            -1f,
            FooterHintFontSize,
            Green);

        // Вторая строка — мышь: клавиатурная подсказка не должна прятать способы работы мышью.
        string mouseHint = FitText(font, BuildMouseHint(), width, FooterMouseFontSize);
        DrawString(
            font,
            new Vector2(HeaderLeft, FooterMouseBaseline),
            mouseHint,
            HorizontalAlignment.Left,
            -1f,
            FooterMouseFontSize,
            TextDim);
    }

    private string BuildMouseHint()
    {
        if (Curiosities.Count == 0 && Planemos.Count == 0)
        {
            return MouseHintText;
        }

        string hint = MouseHintText;
        if (Curiosities.Count > 0)
        {
            hint += " · F — диковинки: " + CuriosityUiText.FormatMapFilterLabel(Filter);
        }

        if (Planemos.Count > 0)
        {
            hint += " · сироты: " + PlanemoUiText.FormatMapFilterLabel(PlanemoFilter);
        }

        return hint;
    }

    private string BuildFooterHint()
    {
        if (Curiosities.Count == 0 && Planemos.Count == 0)
        {
            return Controls.MapHint();
        }

        if (SelectedPlanemo is not null)
        {
            return "↑↓ / W S — выбор   Z — скан в полёте   Tab/Esc — закрыть   Shift+Tab — мироздание";
        }

        if (SelectedCuriosity is { } selected)
        {
            string targetHint = selected.Kind == CuriosityKind.PlanetAnomaly
                ? "Enter/T — цель планеты-хозяина   "
                : string.Empty;
            return "↑↓ / W S — выбор   " + targetHint + "Tab/Esc — закрыть   Shift+Tab — мироздание";
        }

        return Controls.MapHint();
    }

    private static Vector3D ResolveCuriosityWorld(StarSystemModel model, CuriosityInstance item, double time)
    {
        if (item.Anchor == CuriosityAnchor.PlanetBody)
        {
            int host = Math.Clamp(item.HostBodyIndex, 0, Math.Max(0, model.BodyCount - 1));
            return model.BodyCount > 0 ? model.BodyPosition(host, time) : Vector3D.Zero;
        }

        return item.Orbit is { } orbit ? OrbitalMechanics.PositionAt(orbit, time) : Vector3D.Zero;
    }

    // ---------------------------------------------------------------------
    // Подписи данных
    // ---------------------------------------------------------------------

    private static string StarLabel(SpectralClass star) => star switch
    {
        SpectralClass.O => "O",
        SpectralClass.B => "B",
        SpectralClass.A => "A",
        SpectralClass.F => "F",
        SpectralClass.G => "G",
        SpectralClass.K => "K",
        SpectralClass.M => "M",
        SpectralClass.NeutronStar => "нейтронная",
        SpectralClass.BlackHole => "чёрная дыра",
        SpectralClass.Binary => "двойная",
        _ => "неизвестная",
    };

    private static string FactionLabel(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => "Империя Зари",
        FactionType.VoidSyndicate => "Синдикат Пустоты",
        FactionType.OrderOfKeepers => "Орден Хранителей",
        FactionType.FreeClans => "Свободные Кланы",
        _ => faction.ToString(),
    };

    private static string EconomyLabel(EconomyType economy) => economy switch
    {
        EconomyType.Agricultural => "Аграрная",
        EconomyType.Industrial => "Индустриальная",
        EconomyType.Technocratic => "Технократическая",
        EconomyType.Religious => "Религиозная",
        EconomyType.Military => "Военная",
        EconomyType.Pirate => "Пиратская",
        _ => economy.ToString(),
    };

    private static string PlanetTypeLabel(PlanetType type) => type switch
    {
        PlanetType.Rocky => "Каменистая",
        PlanetType.GasGiant => "Газовый гигант",
        PlanetType.Ice => "Ледяная",
        PlanetType.Oceanic => "Океаническая",
        PlanetType.Volcanic => "Вулканическая",
        PlanetType.Toxic => "Токсичная",
        PlanetType.Radioactive => "Радиоактивная",
        PlanetType.Desert => "Пустынная",
        PlanetType.Jungle => "Джунглевая",
        PlanetType.Exotic => "Экзотическая",
        _ => "Неизвестная",
    };

    private static float PlanetMarkerRadius(PlanetType type) => type switch
    {
        PlanetType.GasGiant => PlanetRadiusLarge,
        PlanetType.Ice or PlanetType.Oceanic or PlanetType.Jungle or PlanetType.Exotic => PlanetRadiusMedium,
        _ => PlanetRadiusSmall,
    };

    /// <summary>
    /// Сутки планеты для карточки: игровые секунды и физический эквивалент (κ-сжатие времени).
    /// </summary>
    private static string FormatDayLength(PlanetRotationData rotation)
    {
        if (rotation.TidallyLocked)
        {
            return "захват (одно полушарие)";
        }

        double gameSeconds = rotation.SolarDaySeconds;
        if (!double.IsFinite(gameSeconds))
        {
            return "∞";
        }

        double physicalHours = rotation.SolarDayPhysicalHours;
        return physicalHours >= 72.0
            ? FormatInvariant($"{gameSeconds:0.#} с ({physicalHours / 24.0:0.#} сут)")
            : FormatInvariant($"{gameSeconds:0.##} с ({physicalHours:0.#} ч)");
    }

    private static string SeasonLabel(PlanetSeason season) => season switch
    {
        PlanetSeason.Spring => "весна (с.ш.)",
        PlanetSeason.Summer => "лето (с.ш.)",
        PlanetSeason.Autumn => "осень (с.ш.)",
        PlanetSeason.Winter => "зима (с.ш.)",
        _ => "сезоны слабые",
    };

    private static string FormatInvariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static double NiceScaleValue(double raw)
    {
        if (raw <= 0.0 || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 1.0;
        }

        double magnitude = Math.Pow(10.0, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;
        double niceNormalized = normalized < 1.5 ? 1.0 : normalized < 3.5 ? 2.0 : normalized < 7.5 ? 5.0 : 10.0;
        return niceNormalized * magnitude;
    }

    // ---------------------------------------------------------------------
    // Текстовые и геометрические помощники
    // ---------------------------------------------------------------------

    private static float Measure(Font font, string text, int fontSize)
        => string.IsNullOrEmpty(text) ? 0f : font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X;

    /// <summary>Обрезает строку по ширине, добавляя «…», если текст не помещается.</summary>
    private static string FitText(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0 || Measure(font, text, fontSize) <= maxWidth)
        {
            return text;
        }

        if (Measure(font, Ellipsis, fontSize) > maxWidth)
        {
            return string.Empty;
        }

        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            string candidate = text[..mid].TrimEnd() + Ellipsis;
            if (Measure(font, candidate, fontSize) <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        if (low <= 0)
        {
            return Ellipsis;
        }

        return low >= text.Length
            ? text
            : text[..low].TrimEnd() + Ellipsis;
    }

    private static int LongestPrefix(Font font, string text, float maxWidth, int fontSize)
    {
        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (Measure(font, text[..mid], fontSize) <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low;
    }

    /// <summary>
    /// Переносит текст по словам в пределах <paramref name="maxWidth"/>; слишком длинные слова
    /// режутся посимвольно. Если строк больше <paramref name="maxLines"/>, последняя обрезается с «…».
    /// </summary>
    private static string[] WrapLines(Font font, string text, float maxWidth, int fontSize, int maxLines)
    {
        if (maxLines <= 0 || string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>();
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        foreach (string rawWord in words)
        {
            string word = rawWord;
            while (word.Length > 0)
            {
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (Measure(font, candidate, fontSize) <= maxWidth)
                {
                    current = candidate;
                    break;
                }

                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = string.Empty;
                    continue;
                }

                // Слово шире строки: переносим по символам, чтобы не выйти за границу блока.
                int take = LongestPrefix(font, word, maxWidth, fontSize);
                if (take <= 0)
                {
                    take = 1;
                }

                lines.Add(word[..take]);
                word = word[take..];
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        if (lines.Count <= maxLines)
        {
            return lines.ToArray();
        }

        var trimmed = new string[maxLines];
        for (int i = 0; i < maxLines; i++)
        {
            trimmed[i] = lines[i];
        }

        trimmed[maxLines - 1] = FitText(font, trimmed[maxLines - 1] + Ellipsis, maxWidth, fontSize);
        return trimmed;
    }

    private static Vector2 MapPoint(Vector3D world, Vector2 center, float scale)
        => new(center.X + ((float)world.X * scale), center.Y - ((float)world.Y * scale));

    private static Vector2 ClampPoint(Vector2 point, Rect2 bounds)
        => new(
            Mathf.Clamp(point.X, bounds.Position.X, bounds.End.X),
            Mathf.Clamp(point.Y, bounds.Position.Y, bounds.End.Y));

    private static Vector2 Snap(Vector2 point) => new(Mathf.Round(point.X), Mathf.Round(point.Y));

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    // ---------------------------------------------------------------------
    // Вспомогательные типы раскладки информационной колонки
    // ---------------------------------------------------------------------

    private sealed class InfoField
    {
        public InfoField(string label, string value, Color textColor, int maxLines, bool truncatable = false, bool droppable = false)
        {
            Label = label;
            Value = value;
            TextColor = textColor;
            MaxLines = maxLines;
            Truncatable = truncatable;
            Droppable = droppable;
        }

        public string Label { get; }

        public string Value { get; }

        public Color TextColor { get; }

        public int MaxLines { get; set; }

        public bool Truncatable { get; }

        public bool Droppable { get; }

        public bool Dropped { get; set; }
    }

    private readonly record struct InfoLine(float Indent, string Label, string Text, Color TextColor);
}
