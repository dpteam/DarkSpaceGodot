using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Кокпит-HUD в духе Elite: прицел по центру и приборная панель снизу со сканером.
/// </summary>
/// <remarks>
/// Рисуется в 2D поверх 3D-вида. Данные берутся из <see cref="Snapshot"/> и списка блипов сканера
/// (<see cref="Blips"/>), который заполняет вид полёта. Стиль — минималистичный, зелёно-циановый,
/// как в Elite.
/// </remarks>
public partial class ShipHud : Control
{
    /// <summary>Блип на сканере (объект относительно корабля).</summary>
    /// <param name="Right">Смещение вправо (положительное — справа).</param>
    /// <param name="Forward">Смещение вперёд (положительное — впереди).</param>
    /// <param name="Up">Смещение вверх в локальной системе корабля.</param>
    /// <param name="Distance">Расстояние до объекта в игровых единицах.</param>
    /// <param name="Ahead">Объект впереди корабля (для отрисовки).</param>
    /// <param name="IsTarget">Объект является текущей целью.</param>
    /// <param name="IsCuriosity">Блип диковинки космоса (рисуется отдельным цветом/ромбом).</param>
    public readonly record struct ScannerBlip(
        float Right,
        float Forward,
        float Up,
        float Distance,
        bool Ahead,
        bool IsTarget,
        bool IsCuriosity = false);

    /// <summary>Текущая тяга (0..1) для индикатора.</summary>
    public float ThrustLevel;

    /// <summary>Маркер небесного тела/станции на экране (проекция из 3D-вида полёта).</summary>
    /// <param name="Screen">Экранная позиция в логических пикселях 640×480.</param>
    /// <param name="OnScreen">Попала ли точка в экран (иначе прижата к краю как указатель).</param>
    /// <param name="IsTarget">Является ли объект выбранной целью.</param>
    /// <param name="IsStation">Станция (ромб) или планета (кружок).</param>
    /// <param name="DistanceAu">Дистанция до объекта, а.е.</param>
    /// <param name="Label">Подпись (дистанция); пустая — без подписи.</param>
    public readonly record struct SkyMarker(
        Vector2 Screen,
        bool OnScreen,
        bool IsTarget,
        bool IsStation,
        float DistanceAu,
        string Label);

    /// <summary>Есть ли ненулевая скорость для маркера вектора скорости.</summary>
    public bool HasVelocityMarker;

    /// <summary>Направление вектора скорости в экранных осях (−1..1).</summary>
    public Vector2 VelocityMarker;

    /// <summary>Дальность сканера в а.е.</summary>
    public float ScannerRange = (float)FlightScaleBands.ScannerRangeAu;

    /// <summary>Максимальная скорость обычного полёта (для шкалы скорости), а.е./с.</summary>
    public double MaxSpeed = ShipPhysicsProfile.Default.MaxSpeed;

    /// <summary>Опорная дистанция логарифмической шкалы сканера (а.е.): ближние планеты не слипаются в центре.</summary>
    public const float ScannerLogBase = (float)FlightScaleBands.ScannerLogBaseAu;

    /// <summary>Текущий предел скорости вблизи тел (для отметки на шкале), а.е./с.</summary>
    public double SpeedLimit = double.PositiveInfinity;

    /// <summary>Текущий снимок симуляции.</summary>
    public SimulationSnapshot? Snapshot;

    /// <summary>Блипы для сканера (заполняется видом полёта каждый кадр).</summary>
    public readonly List<ScannerBlip> Blips = new();

    /// <summary>Экранные маркеры тел/станции (заполняется видом полёта каждый кадр).</summary>
    public readonly List<SkyMarker> SkyMarkers = new();

    /// <summary>Показывать ли маркеры (скрываются в полосе посадки).</summary>
    public bool MarkersVisible = true;

    /// <summary>Строка событий неба планеты (метеоры, корабли, сияние, буря) или пустая.</summary>
    public string SkyEventLine = string.Empty;

    /// <summary>Уровень опасности события неба 0..3 (цвет строки).</summary>
    public int SkyEventDanger;

    /// <summary>
    /// Непрозрачность процедурной рамы кокпита 0..1: 1 — вид из кабины, 0 — внешний вид.
    /// Плавно ведёт <see cref="DarkSpace.Core.Cameras.FlightViewCameraModel"/> через вид полёта.
    /// </summary>
    public float CockpitFrameOpacity;

    // Геометрия рамы кокпита пересобирается только при смене размера кадра (без аллокаций в _Draw).
    private Vector2 _cockpitFrameSize = Vector2.Zero;
    private readonly Vector2[] _cockpitLeftPillar = new Vector2[5];
    private readonly Vector2[] _cockpitRightPillar = new Vector2[5];
    // Маркер корабля на сканере: треугольник и его замкнутый контур (без аллокаций в _Draw).
    private readonly Vector2[] _shipMarkerTriangle = new Vector2[3];
    private readonly Vector2[] _shipMarkerOutline = new Vector2[4];
    private Vector2 _cockpitLeftEdgeA;
    private Vector2 _cockpitLeftEdgeB;
    private Vector2 _cockpitLeftEdgeC;
    private Vector2 _cockpitRightEdgeA;
    private Vector2 _cockpitRightEdgeB;
    private Vector2 _cockpitRightEdgeC;

    private const float DashboardHeight = CockpitFrameLayout.DashboardHeight;
    private static readonly Color Green = new(0.49f, 0.99f, 0.0f);
    private static readonly Color Cyan = new(0.0f, 0.9f, 0.9f);
    private static readonly Color Gold = new(1.0f, 0.82f, 0.32f);
    private static readonly Color PanelBg = new(0.015f, 0.02f, 0.035f, 0.94f);
    private static readonly Color DimGreen = new(0.2f, 0.5f, 0.2f, 0.8f);

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Кадр HUD (позиция/масштаб/размер 640×480) выставляет общий контейнер полётного HUD
        // (см. SystemFlightView.SetupM0Ui): в «Растянуть» он растягивает раму кокпита и зоны на
        // весь фактический кадр, в «Вписать»/«Пикселях» центрирует на 640×480.
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 size = Size;
        DrawCockpitFrame(size);
        DrawSkyMarkers();
        DrawSkyEventLine(size);
        DrawCrosshair(size);
        DrawDashboard(size);
    }

    /// <summary>
    /// Процедурная рама кокпита (PS1): верхняя балка, скошенные лобовые пилоны и приборная
    /// панель снизу. Внешних моделей и текстур нет — только плоские полигоны и линии. Рама
    /// плавно гаснет при переходе в внешний вид (<see cref="CockpitFrameOpacity"/>).
    /// </summary>
    /// <param name="size">Логический размер кадра 640×480.</param>
    private void DrawCockpitFrame(Vector2 size)
    {
        float opacity = Mathf.Clamp(CockpitFrameOpacity, 0f, 1f);
        if (opacity <= 0.01f || size.X <= 0f || size.Y <= 0f)
        {
            return;
        }

        // Полигоны пересобираются только при смене размера кадра: в _Draw нельзя аллоцировать каждый кадр.
        if (!Mathf.IsEqualApprox(size.X, _cockpitFrameSize.X) || !Mathf.IsEqualApprox(size.Y, _cockpitFrameSize.Y))
        {
            BuildCockpitFrameGeometry(size);
        }

        Color body = new(0.008f, 0.012f, 0.022f, 0.92f * opacity);
        Color shade = new(0.02f, 0.03f, 0.05f, 0.72f * opacity);
        Color edge = new(0.18f, 0.46f, 0.40f, 0.55f * opacity);
        float bottom = Mathf.Max(size.Y * 0.5f, size.Y - DashboardHeight);

        // Верхняя балка фонаря: тёмная полоса с тонкой кромкой — кадр «в кабине», а не в космосе.
        float topHeight = Mathf.Min(20f, size.Y * 0.06f);
        DrawRect(new Rect2(0f, 0f, size.X, topHeight), body);
        DrawLine(new Vector2(0f, topHeight), new Vector2(size.X, topHeight), edge, 1f);

        // Скошенные лобовые пилоны: широкие у верха, уже у приборной панели.
        DrawColoredPolygon(_cockpitLeftPillar, body);
        DrawColoredPolygon(_cockpitRightPillar, body);

        // Внутренние кромки: один пиксель в цвет приборки — читается как металл рамы.
        DrawLine(_cockpitLeftEdgeA, _cockpitLeftEdgeB, edge, 1f);
        DrawLine(_cockpitLeftEdgeB, _cockpitLeftEdgeC, edge, 1f);
        DrawLine(_cockpitRightEdgeA, _cockpitRightEdgeB, edge, 1f);
        DrawLine(_cockpitRightEdgeB, _cockpitRightEdgeC, edge, 1f);

        // Козырёк над панелью: тонкая тень, отделяющая стекло от приборов.
        float visor = Mathf.Min(14f, size.Y * 0.04f);
        DrawRect(new Rect2(0f, bottom - visor, size.X, visor), shade);
        DrawLine(new Vector2(0f, bottom - visor), new Vector2(size.X, bottom - visor), edge, 1f);
    }

    /// <summary>Пересобирает полигоны рамы кокпита под текущий логический размер кадра.</summary>
    /// <param name="size">Размер кадра (640×480 в дизайн-фрейме, растянутый контейнером HUD).</param>
    private void BuildCockpitFrameGeometry(Vector2 size)
    {
        _cockpitFrameSize = size;
        CockpitFrameShape shape = CockpitFrameLayout.Compute(size.X, size.Y);
        for (int i = 0; i < _cockpitLeftPillar.Length && i < shape.LeftPillar.Count; i++)
        {
            _cockpitLeftPillar[i] = new Vector2(shape.LeftPillar[i].X, shape.LeftPillar[i].Y);
            _cockpitRightPillar[i] = new Vector2(shape.RightPillar[i].X, shape.RightPillar[i].Y);
        }

        _cockpitLeftEdgeA = _cockpitLeftPillar[1];
        _cockpitLeftEdgeB = _cockpitLeftPillar[2];
        _cockpitLeftEdgeC = _cockpitLeftPillar[3];
        _cockpitRightEdgeA = _cockpitRightPillar[1];
        _cockpitRightEdgeB = _cockpitRightPillar[2];
        _cockpitRightEdgeC = _cockpitRightPillar[3];
    }

    private void DrawSkyEventLine(Vector2 size)
    {
        if (string.IsNullOrEmpty(SkyEventLine))
        {
            return;
        }

        // Строка событий неба — в отдельной правой нижней зоне (не поверх чата/субтитров/помощи).
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Color color = SkyEventDanger >= 2 ? new Color(1f, 0.55f, 0.32f)
            : SkyEventDanger == 1 ? Gold
            : Cyan;
        HudRect zone = HudLayoutZones.BottomRightInfo;
        string fitted = RunUiFormat.FitSingleLine(font, SkyEventLine, zone.Width - 6f, 9);
        DrawString(
            font,
            new Vector2(zone.X + 3f, zone.Y + 11f),
            fitted,
            HorizontalAlignment.Left,
            -1f,
            9,
            color);
    }

    private void DrawSkyMarkers()
    {
        if (!MarkersVisible || SkyMarkers.Count == 0)
        {
            return;
        }

        Font font = ThemeDB.FallbackFont;
        foreach (SkyMarker marker in SkyMarkers)
        {
            Color color = marker.IsTarget ? Green : Cyan;
            Vector2 p = marker.Screen;
            if (marker.IsTarget)
            {
                float r = 7f;
                DrawLine(p + new Vector2(-r, -r), p + new Vector2(-r + 3f, -r), color, 1.5f);
                DrawLine(p + new Vector2(-r, -r), p + new Vector2(-r, -r + 3f), color, 1.5f);
                DrawLine(p + new Vector2(r, -r), p + new Vector2(r - 3f, -r), color, 1.5f);
                DrawLine(p + new Vector2(r, -r), p + new Vector2(r, -r + 3f), color, 1.5f);
                DrawLine(p + new Vector2(-r, r), p + new Vector2(-r + 3f, r), color, 1.5f);
                DrawLine(p + new Vector2(-r, r), p + new Vector2(-r, r - 3f), color, 1.5f);
                DrawLine(p + new Vector2(r, r), p + new Vector2(r - 3f, r), color, 1.5f);
                DrawLine(p + new Vector2(r, r), p + new Vector2(r, r - 3f), color, 1.5f);
                DrawRect(new Rect2(p.X - 1f, p.Y - 1f, 2f, 2f), color);
            }
            else if (marker.IsStation)
            {
                const float r = 5f;
                Vector2 top = p + new Vector2(0f, -r);
                Vector2 right = p + new Vector2(r, 0f);
                Vector2 bottom = p + new Vector2(0f, r);
                Vector2 left = p + new Vector2(-r, 0f);
                DrawLine(top, right, WithAlpha(color, 0.9f), 1.2f);
                DrawLine(right, bottom, WithAlpha(color, 0.9f), 1.2f);
                DrawLine(bottom, left, WithAlpha(color, 0.9f), 1.2f);
                DrawLine(left, top, WithAlpha(color, 0.9f), 1.2f);
            }
            else
            {
                DrawArc(p, 3.5f, 0f, Mathf.Tau, 14, WithAlpha(color, 0.55f), 1f);
                DrawRect(new Rect2(p.X - 0.75f, p.Y - 0.75f, 1.5f, 1.5f), WithAlpha(color, 0.9f));
            }

            if (marker.IsTarget && marker.Label.Length > 0 && font is not null)
            {
                // Подпись цели держится внутри безопасного поля маркеров, не залезая на
                // зарезервированные зоны HUD (верхние подписи/тост, нижний промпт, панель).
                HudRect field = HudLayoutZones.FlightMarkerField;
                float labelBottom = field.Bottom - 4f;
                Vector2 textPos = new(
                    Mathf.Clamp(p.X - 24f, field.X, Mathf.Max(field.X, Size.X - 150f)),
                    Mathf.Clamp(p.Y + 20f, field.Top, Mathf.Max(field.Top, labelBottom)));
                DrawTextSmall(textPos + new Vector2(1f, 1f), marker.Label, new Color(0f, 0f, 0f, 0.85f));
                DrawTextSmall(textPos, marker.Label, color);
            }
        }
    }

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    private void DrawCrosshair(Vector2 size)
    {
        var c = new Vector2(size.X * 0.5f, size.Y * 0.5f);
        const float len = 9f;
        const float gap = 14f;

        DrawLine(new Vector2(c.X - gap - len, c.Y), new Vector2(c.X - gap, c.Y), Green, 2f);
        DrawLine(new Vector2(c.X + gap, c.Y), new Vector2(c.X + gap + len, c.Y), Green, 2f);
        DrawLine(new Vector2(c.X, c.Y - gap - len), new Vector2(c.X, c.Y - gap), Green, 2f);
        DrawLine(new Vector2(c.X, c.Y + gap), new Vector2(c.X, c.Y + gap + len), Green, 2f);
        DrawRect(new Rect2(c.X - 2f, c.Y - 2f, 4f, 4f), Green);

        // Маркер вектора скорости (prograde): в EliteAligned он совпадает с прицелом,
        // в Newtonian показывает, куда реально летит корабль.
        if (HasVelocityMarker)
        {
            Vector2 dir = new(
                Mathf.Clamp(VelocityMarker.X, -1f, 1f),
                -Mathf.Clamp(VelocityMarker.Y, -1f, 1f));
            Vector2 marker = c + (dir * 78f);
            DrawArc(marker, 4f, 0f, Mathf.Tau, 20, Cyan, 1f);
            DrawLine(marker + new Vector2(-7f, 0f), marker + new Vector2(-4f, 0f), Cyan, 1f);
            DrawLine(marker + new Vector2(4f, 0f), marker + new Vector2(7f, 0f), Cyan, 1f);
        }
    }

    private void DrawDashboard(Vector2 size)
    {
        float top = size.Y - DashboardHeight;
        DrawRect(new Rect2(0f, top, size.X, DashboardHeight), PanelBg);
        DrawLine(new Vector2(0f, top), new Vector2(size.X, top), Green, 1.5f);

        DrawSpeed(size, top);
        DrawPitchRoll(size, top);
        DrawScanner(size, top);
        DrawSystems(size, top);
    }

    private void DrawSpeed(Vector2 size, float top)
    {
        double speed = Snapshot?.Speed ?? 0.0;
        bool supercruise = Snapshot?.Supercruise ?? false;
        bool cascade = Snapshot?.SpeedMode == FlightSpeedMode.Cascade;
        CascadeDriveSnapshot cascadeDrive = Snapshot?.CascadeDrive ?? CascadeDriveSnapshot.None;
        double scaleMax = cascade ? 1.0 : supercruise ? WorldSimulation.SupercruiseMaxSpeed : MaxSpeed;
        float frac;
        string cascadeText = string.Empty;
        if (cascade)
        {
            // В «Каскадёре» скорость в снимке — кинематическая скорость стадии (или ноль на зарядке):
            // показываем статус привода вместо числа.
            switch (cascadeDrive.Phase)
            {
                case CascadeDrivePhase.Charging:
                    frac = (float)Mathf.Clamp(cascadeDrive.ChargeProgress, 0.0, 1.0);
                    cascadeText = "ЗРД " + Mathf.RoundToInt(frac * 100f).ToString(CultureInfo.InvariantCulture) + "%";
                    break;
                case CascadeDrivePhase.Stage1:
                case CascadeDrivePhase.Stage2:
                case CascadeDrivePhase.Stage3:
                    frac = (float)Mathf.Clamp(cascadeDrive.StageProgress, 0.0, 1.0);
                    cascadeText = "КСК " + Math.Clamp(cascadeDrive.Stage, 1, WorldSimulation.CascadeStageCount).ToString(CultureInfo.InvariantCulture) + "/" + WorldSimulation.CascadeStageCount.ToString(CultureInfo.InvariantCulture);
                    break;
                case CascadeDrivePhase.Cooldown:
                    frac = (float)(1.0 - Mathf.Clamp(cascadeDrive.CooldownRemainingSeconds / Math.Max(1e-6, cascadeDrive.CooldownSeconds), 0.0, 1.0));
                    cascadeText = "КУЛД";
                    break;
                default:
                    frac = 0f;
                    cascadeText = "ГОТОВ";
                    break;
            }
        }
        else
        {
            frac = (float)Mathf.Clamp(speed / scaleMax, 0.0, 1.0);
        }

        Color speedColor = cascade ? new Color(0.78f, 0.55f, 1.0f) : supercruise ? Cyan : Green;

        // Левый блок: скорость, тяга, перегрузка. Ширина рассчитана на 640×480.
        float x = 18f;
        float barTop = top + 40f;
        float barHeight = 52f;
        var frame = new Rect2(x, barTop, 18f, barHeight);
        DrawRect(frame, new Color(0f, 0f, 0f, 0.6f));
        DrawRect(frame, DimGreen, false, 1f);

        float fill = barHeight * frac;
        DrawRect(new Rect2(x + 2f, barTop + (barHeight - fill) + 2f, 14f, Mathf.Max(0f, fill - 3f)), speedColor);
        DrawTextSmall(new Vector2(x, top + 30f), cascade ? "КСК" : supercruise ? "СВХ" : "СПД");
        string speedText = cascade
            ? cascadeText
            : supercruise
                ? speed.ToString("0.00", CultureInfo.InvariantCulture)
                : speed.ToString("0.0000", CultureInfo.InvariantCulture);
        DrawTextSmall(new Vector2(x, top + 18f), speedText, cascade ? new Color(0.85f, 0.7f, 1.0f) : supercruise ? Cyan : new Color(0.55f, 0.75f, 0.55f));

        // Отметка локального предела скорости (подлёт к станции/планете); в суперкруизе/каскаде не нужна.
        if (!cascade && !supercruise && double.IsFinite(SpeedLimit) && SpeedLimit < MaxSpeed)
        {
            float limitFrac = (float)Mathf.Clamp(SpeedLimit / MaxSpeed, 0.0, 1.0);
            float limitY = barTop + (barHeight * (1.0f - limitFrac));
            DrawLine(new Vector2(x - 2f, limitY), new Vector2(x + 20f, limitY), Cyan, 1f);
        }

        // Тяга — отдельная вертикальная шкала: видно, сколько реально даёт двигатель.
        float thrustX = x + 32f;
        DrawVerticalBar(new Vector2(thrustX, barTop), 10f, barHeight, ThrustLevel, Cyan);
        DrawTextSmall(new Vector2(thrustX - 2f, top + 30f), "ТЯГА");

        // Перегрузка: цвет меняется к порогу предупреждения.
        double g = Snapshot?.GForce.Length ?? 0.0;
        Color gColor = g >= DarkSpace.Core.Systems.Physics.GForce.CriticalThreshold ? new Color(1f, 0.35f, 0.3f)
            : g >= DarkSpace.Core.Systems.Physics.GForce.WarningThreshold ? new Color(1f, 0.8f, 0.3f)
            : DimGreen;
        DrawTextSmall(new Vector2(thrustX + 16f, top + 30f), "G");
        DrawTextSmall(new Vector2(thrustX + 16f, top + 46f), $"{g:0.0}", gColor);
    }

    private void DrawVerticalBar(Vector2 pos, float width, float height, float fraction, Color color)
    {
        DrawRect(new Rect2(pos.X, pos.Y, width, height), new Color(0f, 0f, 0f, 0.6f));
        DrawRect(new Rect2(pos.X, pos.Y, width, height), DimGreen, false, 1f);

        float fill = height * Mathf.Clamp(fraction, 0f, 1f);
        DrawRect(new Rect2(pos.X + 1f, pos.Y + height - fill + 1f, width - 2f, Mathf.Max(0f, fill - 2f)), color);
    }

    private void DrawPitchRoll(Vector2 size, float top)
    {
        // Индикатор крена: короткая шкала по центру панели.
        Vector2 center = new(size.X * 0.5f, top + 14f);
        float half = 78f;
        DrawLine(new Vector2(center.X - half, center.Y), new Vector2(center.X + half, center.Y), DimGreen, 1f);
        DrawLine(new Vector2(center.X, center.Y - 4f), new Vector2(center.X, center.Y + 4f), DimGreen, 1f);

        if (Snapshot is { } s)
        {
            // Банк = проекция локального «вверх» корабля на мировое «вправо» (в плоскости эклиптики).
            var up = s.Orientation.Rotate(DarkSpace.Core.Systems.Physics.ShipAxes.Up);
            double roll = Vector3D.Dot(up, new Vector3D(1.0, 0.0, 0.0));
            float marker = center.X + (float)Mathf.Clamp(roll, -1.0, 1.0) * half;
            DrawLine(new Vector2(marker, center.Y - 5f), new Vector2(marker, center.Y + 5f), Cyan, 1.5f);
        }
    }

    private void DrawScanner(Vector2 size, float top)
    {
        // Центральный блок: сканер. При 640×480 это ~250 px ширины.
        float sw = Mathf.Min(size.X * 0.40f, 250f);
        float sh = 56f;
        float sx = (size.X - sw) * 0.5f;
        float sy = top + 22f;

        DrawRect(new Rect2(sx, sy, sw, sh), new Color(0f, 0f, 0f, 0.55f));
        DrawRect(new Rect2(sx, sy, sw, sh), DimGreen, false, 1f);

        // Центр колец — чуть выше нижней кромки, чтобы эллипсы целиком помещались в панель.
        float ry = sh * 0.30f;
        var center = new Vector2(sx + (sw * 0.5f), sy + (sh * 0.66f));
        float rx = sw * 0.44f;

        // Дальностные кольца: три масштаба сканера, как сектора в Elite.
        for (int ring = 1; ring <= 3; ring++)
        {
            float k = ring / 3f;
            DrawEllipse(center, rx * k, ry * k, DimGreen);
        }

        DrawLine(new Vector2(center.X, sy + 2f), new Vector2(center.X, sy + sh - 2f), DimGreen, 1f);

        foreach (ScannerBlip blip in Blips)
        {
            float nx = NormalizeScannerValue(blip.Right);
            float nf = NormalizeScannerValue(blip.Forward);
            float bx = center.X + (nx * rx);
            float by = Mathf.Clamp(
                blip.Ahead ? center.Y - (nf * ry) : center.Y + ry,
                sy + 3f, sy + sh - 3f);

            Color col = blip.IsTarget ? Green : blip.IsCuriosity ? Gold : Cyan;
            float r = blip.IsTarget ? 2.5f : 1.8f;
            if (blip.IsCuriosity)
            {
                // Диковинка на сканере — маленький повёрнутый ромбик, чтобы не путалась с планетами.
                float rr = 2.4f;
                DrawColoredPolygon(
                    new[]
                    {
                        new Vector2(bx, by - rr),
                        new Vector2(bx + rr, by),
                        new Vector2(bx, by + rr),
                        new Vector2(bx - rr, by),
                    },
                    col);
            }
            else
            {
                DrawRect(new Rect2(bx - r, by - r, r * 2f, r * 2f), col);
            }

            // Высота объекта: короткий штрих вверх или вниз от блипа.
            float up = NormalizeScannerValue(blip.Up);
            if (Mathf.Abs(up) > 0.02f)
            {
                DrawLine(new Vector2(bx, by), new Vector2(bx, by - (up * 7f)), col, 1f);
            }

            if (blip.IsTarget)
            {
                // Блип цели обводится рамкой; дистанция уже есть у маркера на экране и в строке
                // цели справа — второй подписи над сканером не рисуем (не дублируем текст).
                DrawRect(new Rect2(bx - 5f, by - 5f, 10f, 10f), Green, false, 1f);
            }
        }

        // Метка нашего корабля — маленький треугольник в центре: читается как корабль, а не
        // случайный глиф/квадрат поверх блипов и колец.
        _shipMarkerTriangle[0] = center + new Vector2(0f, -4f);
        _shipMarkerTriangle[1] = center + new Vector2(3.5f, 3f);
        _shipMarkerTriangle[2] = center + new Vector2(-3.5f, 3f);
        DrawColoredPolygon(_shipMarkerTriangle, new Color(0.01f, 0.03f, 0.02f, 0.95f));
        _shipMarkerOutline[0] = _shipMarkerTriangle[0];
        _shipMarkerOutline[1] = _shipMarkerTriangle[1];
        _shipMarkerOutline[2] = _shipMarkerTriangle[2];
        _shipMarkerOutline[3] = _shipMarkerTriangle[0];
        DrawPolyline(_shipMarkerOutline, Green, 1f);
        DrawTextSmall(new Vector2(sx + 4f, sy + 10f), "СКАНЕР");
        DrawTextSmall(new Vector2(sx + sw - 52f, sy + 10f), $"{ScannerRange:0} а.е.");
    }

    /// <summary>
    /// Логарифмическая радиальная шкала сканера <c>sign(v)·ln(1 + |v|/d0)</c>, нормированная
    /// на <see cref="ScannerRange"/>, чтобы внутренние орбиты (200–1000 SU) не слипались в центре.
    /// </summary>
    private float NormalizeScannerValue(float value)
    {
        float sign = value < 0f ? -1f : 1f;
        float magnitude = Mathf.Log(1f + (Mathf.Abs(value) / ScannerLogBase))
            / Mathf.Log(1f + (ScannerRange / ScannerLogBase));
        return Mathf.Clamp(sign * magnitude, -1f, 1f);
    }

    private void DrawEllipse(Vector2 center, float rx, float ry, Color color)
    {
        const int segments = 48;
        Vector2 previous = center + new Vector2(rx, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Tau * i / segments;
            var point = center + new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry);
            DrawLine(previous, point, color, 1f);
            previous = point;
        }
    }

    private void DrawSystems(Vector2 size, float top)
    {
        // Правый блок: только реальные показатели из снимка — топливо, кредиты, трюм, заряд ПК.
        // Энергия и щиты пока не смоделированы — не рисуем фальшивые бары.
        SimulationSnapshot? s = Snapshot;
        double maxFuel = ShipPhysicsProfile.Default.FuelMass;
        double fuel = s?.Fuel ?? 0.0;
        double fuelFrac = Mathf.Clamp(fuel / maxFuel, 0.0, 1.0);
        Color fuelColor = QuickWinUi.FuelColor(fuel);

        float width = 116f;
        float x = size.X - width - 14f;
        string fuelText =
            $"БАК {fuel.ToString("0.0", CultureInfo.InvariantCulture)}/{maxFuel.ToString("0.0", CultureInfo.InvariantCulture)}";
        DrawTextSmall(new Vector2(x, top + 14f), fuelText, fuelColor);
        DrawBar(new Vector2(x, top + 20f), width, 6f, (float)fuelFrac, fuelColor);

        if (s is null)
        {
            return;
        }

        int cargoUsed = 0;
        foreach (int count in s.TradeCargo.Values)
        {
            cargoUsed += count;
        }

        int capacity = s.TradeCargoCapacity;
        bool cargoFull = capacity > 0 && cargoUsed >= capacity;
        int charge = s.Computer.JumpCharge;
        int maxCharge = DarkSpace.Core.Computers.Archi16Machine.MaxJumpCharge;
        int chargePercent = maxCharge > 0 ? Mathf.Clamp((charge * 100) / maxCharge, 0, 100) : 0;

        DrawTextSmall(new Vector2(x, top + 44f), $"КРЕДИТЫ {s.Credits.ToString("0", CultureInfo.InvariantCulture)}", Cyan);
        DrawTextSmall(
            new Vector2(x, top + 58f),
            $"ТРЮМ {cargoUsed} / {capacity}",
            cargoFull ? new Color(1f, 0.4f, 0.3f) : new Color(0.55f, 0.75f, 0.55f));
        DrawTextSmall(
            new Vector2(x, top + 72f),
            $"ЗАРЯД {chargePercent}%",
            chargePercent >= 100 ? Green : new Color(0.55f, 0.75f, 0.55f));
    }

    private void DrawBar(Vector2 pos, float width, float height, float fraction, Color color)
    {
        DrawRect(new Rect2(pos.X, pos.Y, width, height), new Color(0f, 0f, 0f, 0.6f));
        DrawRect(new Rect2(pos.X, pos.Y, width, height), DimGreen, false, 1f);
        DrawRect(new Rect2(pos.X + 1f, pos.Y + 1f, (width - 2f) * Mathf.Clamp(fraction, 0f, 1f), height - 2f), color);
    }

    private void DrawTextSmall(Vector2 pos, string text)
        => DrawTextSmall(pos, text, new Color(0.55f, 0.75f, 0.55f));

    private void DrawTextSmall(Vector2 pos, string text, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawString(font, pos, text, HorizontalAlignment.Left, -1f, 11, color);
    }
}
