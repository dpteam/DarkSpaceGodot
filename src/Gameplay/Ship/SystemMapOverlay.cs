using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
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
/// (22, 54, 372, 372), информационная колонка справа (404, 54, 214, 372) и подсказка
/// внизу (y 432..466). Подписи планет у карты заменены номерами, а имя выбранного тела
/// вынесено в отдельную плашку в углу карты, чтобы текст не накладывался на графику.
/// </para>
/// </remarks>
public partial class SystemMapOverlay : Control
{
    // ---------------------------------------------------------------------
    // Тексты интерфейса
    // ---------------------------------------------------------------------

    private const string TitleText = "КАРТА СИСТЕМЫ";
    private const string LegendText = "▲ корабль  ◆ станция  ◎ цель";
    private const string FooterHintText =
        "↑↓ / W S — выбор тела   Enter/T — назначить цель   Tab — карта мироздания   Esc — назад в полёт";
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

    // Сколько строк контента помещается в колонку с учётом заголовков блоков и отступов.
    private const int MaxInfoContentLines =
        ((InfoBottomBaseline - InfoFirstBaseline - (InfoBlockCount * HeaderStep) - ((InfoBlockCount - 1) * BlockGap))
            / LineStep) + 1;

    // Нижняя подсказка.
    private const int FooterSeparatorY = 432;
    private const int FooterBaseline = 453;

    // Угловые плашки карты: выбранное тело (сверху слева), легенда (снизу слева), масштаб (снизу справа).
    private const int MapChipMargin = 6;
    private const int ChipHeight = 22;
    private const int ChipPaddingX = 6;
    private const int ChipBaselineOffset = 15;
    private const int ChipGap = 6;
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

    // ---------------------------------------------------------------------
    // Размеры шрифтов (не меньше 11 px, иначе PS1-пикселизация съедает текст)
    // ---------------------------------------------------------------------

    private const int TitleFontSize = 17;
    private const int HeaderNameFontSize = 15;
    private const int HeaderInfoFontSize = 11;
    private const int SectionFontSize = 13;
    private const int BodyFontSize = 12;
    private const int SelectedTagFontSize = 12;
    private const int FooterFontSize = 12;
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
    private static readonly Rect2 InfoRect = new(InfoLeft, InfoTop, InfoWidth, InfoHeight);
    private static readonly Vector2 MapCenter = new(MapLeft + (MapSize * 0.5f), MapTop + (MapSize * 0.5f));

    /// <summary>Последний снимок симуляции (время, позиция корабля, цель, скорость).</summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Модель текущей системы (орбиты, планеты, станция).</summary>
    public StarSystemModel? Model { get; set; }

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

    /// <summary>Выбранная диковинка или <see langword="null"/>, если выбрано тело/станция.</summary>
    public CuriosityInstance? SelectedCuriosity
        => SelectedCuriosityIndex >= 0 && SelectedCuriosityIndex < Curiosities.Count
            ? Curiosities[SelectedCuriosityIndex]
            : null;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <inheritdoc />
    public override void _Process(double delta) => QueueRedraw();

    /// <summary>Снимает выбор диковинки (возврат к телам/станции).</summary>
    public void ClearCuriositySelection()
    {
        SelectedCuriosityIndex = -1;
    }

    /// <summary>Переключает фильтр диковинок по кругу и корректирует выбор.</summary>
    public void CycleFilter()
    {
        Filter = (CuriosityMapFilter)(((int)Filter + 1) % 4);
        if (SelectedCuriosityIndex < 0)
        {
            return;
        }

        if (SelectedCuriosity is { } current && MatchesCuriosityFilter(current))
        {
            return;
        }

        List<int> visible = VisibleCuriosityIndices();
        if (visible.Count > 0)
        {
            SelectedCuriosityIndex = visible[0];
            SelectedBody = -1;
        }
        else
        {
            SelectedCuriosityIndex = -1;
            ClampSelection();
        }
    }

    /// <summary>Сколько слотов выбора: тела системы + станция (если есть).</summary>
    private int SelectableCount => Model is null ? 0 : Model.BodyCount + (Model.HasStation ? 1 : 0);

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

    /// <summary>Сдвигает выбор по списку тел, станции и видимых диковинок с закольцовыванием.</summary>
    /// <param name="delta">Шаг выбора: +1 — следующий слот, -1 — предыдущий.</param>
    public void SelectNext(int delta)
    {
        if (Model is null)
        {
            SelectedBody = -1;
            SelectedCuriosityIndex = -1;
            return;
        }

        int bodyCount = Model.BodyCount;
        bool hasStation = Model.HasStation;
        List<int> visible = VisibleCuriosityIndices();
        int fixedCount = bodyCount + (hasStation ? 1 : 0);
        int total = fixedCount + visible.Count;
        if (total == 0)
        {
            SelectedBody = -1;
            SelectedCuriosityIndex = -1;
            return;
        }

        int currentSlot = -1;
        if (SelectedCuriosityIndex >= 0)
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
        }
        else if (hasStation && next == bodyCount)
        {
            SelectedBody = WorldSimulation.StationTargetIndex;
            SelectedCuriosityIndex = -1;
        }
        else
        {
            int k = next - fixedCount;
            SelectedCuriosityIndex = visible[k];
            SelectedBody = -1;
        }
    }

    /// <summary>Гарантирует, что выбранное тело/станция/диковинка принадлежит текущей модели и фильтру.</summary>
    public void ClampSelection()
    {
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

        Vector2 center = MapCenter;
        float scale = ComputeScale(model, Curiosities);
        double time = snapshot.SimTime;
        int targetIndex = snapshot.TargetBodyIndex;

        DrawOrbits(model, center, scale, targetIndex);
        DrawSelectedCuriosityOrbit(center, scale, time);

        Rect2 iconBounds = MapRect.Grow(-MapIconInset);
        var planetPoints = new Vector2[model.BodyCount];
        for (int i = 0; i < model.BodyCount; i++)
        {
            Vector3D world = model.BodyPosition(i, time);
            planetPoints[i] = Snap(ClampPoint(MapPoint(world, center, scale), iconBounds));
        }

        DrawStar(center, model.System.Star);
        DrawPlanets(model, planetPoints, targetIndex);
        DrawStation(model, center, scale, time, iconBounds, targetIndex);
        DrawCuriosities(center, scale, time, iconBounds);
        DrawShip(snapshot, center, scale, iconBounds);

        (Rect2 selectedChip, string selectedText) = LayoutSelectedChip(font, model);
        (Rect2 scaleChip, string scaleText, int scaleBarPx) = LayoutScaleChip(font, scale);
        (Rect2 legendChip, string legendText) = LayoutLegendChip(font, scaleChip);

        DrawBodyLabels(font, planetPoints, targetIndex, selectedChip, legendChip, scaleChip);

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

    private static float ComputeScale(StarSystemModel model, IReadOnlyList<CuriosityInstance> curiosities)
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

        return ((MapSize * 0.5f) - MapPadding) / (float)maxApoapsis;
    }

    private void DrawSelectedCuriosityOrbit(Vector2 center, float scale, double time)
    {
        if (SelectedCuriosity is not { Orbit: { } orbit } selected)
        {
            return;
        }

        Rect2 clip = MapRect.Grow(-MapInnerInset);
        var points = new Vector2[OrbitSamples + 1];
        for (int sample = 0; sample <= OrbitSamples; sample++)
        {
            double t = orbit.PeriodSeconds * sample / OrbitSamples;
            Vector2 point = MapPoint(OrbitalMechanics.PositionAt(orbit, t), center, scale);
            points[sample] = ClampPoint(point, clip);
        }

        DrawPolyline(points, OrbitSelectedColor, 1f);
    }

    private void DrawCuriosities(Vector2 center, float scale, double time, Rect2 iconBounds)
    {
        StarSystemModel? model = Model;
        if (model is null || Curiosities.Count == 0)
        {
            return;
        }

        List<int> visible = VisibleCuriosityIndices();
        for (int k = 0; k < visible.Count; k++)
        {
            int index = visible[k];
            CuriosityInstance item = Curiosities[index];
            Vector3D world;
            if (item.Anchor == CuriosityAnchor.PlanetBody)
            {
                if (item.HostBodyIndex < 0 || item.HostBodyIndex >= model.BodyCount)
                {
                    continue;
                }

                world = model.BodyPosition(item.HostBodyIndex, time);
            }
            else if (item.Orbit is { } orbit)
            {
                world = OrbitalMechanics.PositionAt(orbit, time);
            }
            else
            {
                continue;
            }

            Vector2 point = Snap(ClampPoint(MapPoint(world, center, scale), iconBounds));
            bool discovered = IsCuriosityDiscovered(item.Id);
            Color color = CuriosityRarityColor(item.Rarity);
            bool selected = index == SelectedCuriosityIndex;

            if (item.Kind == CuriosityKind.PlanetAnomaly)
            {
                // Аномальная планета: кольцо-аномалия вокруг планеты и ромб-бейдж рядом.
                DrawArc(
                    point,
                    PlanetRadiusLarge + 2.5f,
                    0f,
                    Mathf.Tau,
                    SelectedRingSegments,
                    discovered ? color : WithAlpha(color, 0.75f),
                    1.3f);
                Vector2 badge = point + new Vector2(6f, -6f);
                DrawCuriosityDiamond(badge, 3.6f, color, discovered);
            }
            else
            {
                DrawCuriosityDiamond(point, 4.6f, color, discovered);
            }

            if (selected)
            {
                float ringRadius = item.Kind == CuriosityKind.PlanetAnomaly
                    ? PlanetRadiusLarge + 6.5f
                    : 8.5f;
                DrawArc(
                    point,
                    ringRadius,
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

    private void DrawOrbits(StarSystemModel model, Vector2 center, float scale, int targetIndex)
    {
        Rect2 clip = MapRect.Grow(-MapInnerInset);
        var points = new Vector2[OrbitSamples + 1];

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

                for (int sample = 0; sample <= OrbitSamples; sample++)
                {
                    double t = orbit.PeriodSeconds * sample / OrbitSamples;
                    Vector2 point = MapPoint(OrbitalMechanics.PositionAt(orbit, t), center, scale);
                    points[sample] = ClampPoint(point, clip);
                }

                DrawPolyline(points, orbitColor, 1f);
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

    private void DrawPlanets(StarSystemModel model, Vector2[] points, int targetIndex)
    {
        for (int i = 0; i < model.BodyCount; i++)
        {
            SystemBody body = model.Body(i);
            Vector2 point = points[i];
            float radius = PlanetMarkerRadius(body.Planet.Type);
            Color color = PlanetVisuals.BaseColor(body.Planet.Type).Lerp(Colors.White, 0.18f);

            // Тёмная окантовка + заливка: маркер не теряется на фоне орбит и сетки.
            DrawCircle(point, radius + MarkerOutlineExtra, MarkerOutline);
            DrawCircle(point, radius, color);
            if (radius >= PlanetRadiusMedium)
            {
                DrawCircle(point + new Vector2(-1f, -1f), 1f, color.Lerp(Colors.White, 0.5f));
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

    private void DrawStation(StarSystemModel model, Vector2 center, float scale, double time, Rect2 iconBounds, int targetIndex)
    {
        if (model.Station is null)
        {
            return;
        }

        Vector3D world = model.StationPosition(time);
        Vector2 point = Snap(ClampPoint(MapPoint(world, center, scale), iconBounds));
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
        DrawRect(rect, borderColor, false, 1f);
    }

    private void DrawBodyLabels(
        Font font,
        Vector2[] points,
        int targetIndex,
        Rect2 selectedChip,
        Rect2 legendChip,
        Rect2 scaleChip)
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
        var occupied = new[] { selectedChip, legendChip, scaleChip };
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
                || DropField(dockedField))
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
        string hint = BuildFooterHint();
        hint = FitText(font, hint, HeaderRight - HeaderLeft, FooterFontSize);
        DrawString(
            font,
            new Vector2(HeaderLeft, FooterBaseline),
            hint,
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            Green);
    }

    private string BuildFooterHint()
    {
        if (Curiosities.Count == 0)
        {
            return Controls.MapHint();
        }

        string filter = CuriosityUiText.FormatMapFilterLabel(Filter);
        if (SelectedCuriosity is { } selected)
        {
            string targetHint = selected.Kind == CuriosityKind.PlanetAnomaly
                ? "Enter/T — цель планеты-хозяина   "
                : string.Empty;
            return "↑↓ / W S — выбор   " + targetHint + "F — фильтр: " + filter + "   Tab/Esc — назад";
        }

        return Controls.MapHint() + "  ·  F — фильтр: " + filter;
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
