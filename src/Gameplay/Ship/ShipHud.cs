using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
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
    public readonly record struct ScannerBlip(
        float Right,
        float Forward,
        float Up,
        float Distance,
        bool Ahead,
        bool IsTarget);

    /// <summary>Текущая тяга (0..1) для индикатора.</summary>
    public float ThrustLevel;

    /// <summary>Есть ли ненулевая скорость для маркера вектора скорости.</summary>
    public bool HasVelocityMarker;

    /// <summary>Направление вектора скорости в экранных осях (−1..1).</summary>
    public Vector2 VelocityMarker;

    /// <summary>Дальность сканера в игровых единицах.</summary>
    public float ScannerRange = 90.0f;

    /// <summary>Максимальная скорость (для шкалы скорости).</summary>
    public double MaxSpeed = 60.0;

    /// <summary>Текущий предел скорости вблизи тел (для отметки на шкале).</summary>
    public double SpeedLimit = double.PositiveInfinity;

    /// <summary>Текущий снимок симуляции.</summary>
    public SimulationSnapshot? Snapshot;

    /// <summary>Блипы для сканера (заполняется видом полёта каждый кадр).</summary>
    public readonly List<ScannerBlip> Blips = new();

    private const float DashboardHeight = 132f;
    private static readonly Color Green = new(0.49f, 0.99f, 0.0f);
    private static readonly Color Cyan = new(0.0f, 0.9f, 0.9f);
    private static readonly Color PanelBg = new(0.015f, 0.02f, 0.035f, 0.94f);
    private static readonly Color DimGreen = new(0.2f, 0.5f, 0.2f, 0.8f);

    /// <inheritdoc />
    public override void _Process(double delta) => QueueRedraw();

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 size = Size;
        DrawCrosshair(size);
        DrawDashboard(size);
    }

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
            Vector2 marker = c + (dir * 190f);
            DrawArc(marker, 5f, 0f, Mathf.Tau, 20, Cyan, 1.5f);
            DrawLine(marker + new Vector2(-9f, 0f), marker + new Vector2(-6f, 0f), Cyan, 1f);
            DrawLine(marker + new Vector2(6f, 0f), marker + new Vector2(9f, 0f), Cyan, 1f);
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
        float frac = (float)Mathf.Clamp(speed / MaxSpeed, 0.0, 1.0);

        float x = 28f;
        float barTop = top + 50f;
        float barHeight = 56f;
        var frame = new Rect2(x, barTop, 22f, barHeight);
        DrawRect(frame, new Color(0f, 0f, 0f, 0.6f));
        DrawRect(frame, DimGreen, false, 1.5f);

        float fill = barHeight * frac;
        DrawRect(new Rect2(x + 2f, barTop + (barHeight - fill) + 2f, 18f, Mathf.Max(0f, fill - 3f)), Green);
        DrawTextSmall(new Vector2(x - 4f, top + 42f), "СПД");
        DrawTextSmall(new Vector2(x - 4f, top + 24f), $"{speed:0}");

        // Отметка локального предела скорости (подлёт к станции/планете).
        if (double.IsFinite(SpeedLimit) && SpeedLimit < MaxSpeed)
        {
            float limitFrac = (float)Mathf.Clamp(SpeedLimit / MaxSpeed, 0.0, 1.0);
            float limitY = barTop + (barHeight * (1.0f - limitFrac));
            DrawLine(new Vector2(x - 3f, limitY), new Vector2(x + 25f, limitY), Cyan, 1.5f);
        }

        // Тяга — отдельная вертикальная шкала: видно, сколько реально даёт двигатель.
        DrawVerticalBar(new Vector2(x + 44f, barTop), 14f, barHeight, ThrustLevel, Cyan);
        DrawTextSmall(new Vector2(x + 36f, top + 42f), "ТЯГА");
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
        // Индикатор крена: горизонтальная шкала с меткой банка корабля.
        Vector2 center = new(size.X * 0.5f, top + 18f);
        float half = 120f;
        DrawLine(new Vector2(center.X - half, center.Y), new Vector2(center.X + half, center.Y), DimGreen, 1.5f);
        DrawLine(new Vector2(center.X, center.Y - 6f), new Vector2(center.X, center.Y + 6f), DimGreen, 1.5f);

        if (Snapshot is { } s)
        {
            // Банк = проекция локального «вверх» корабля на мировое «вправо» (в плоскости эклиптики).
            var up = s.Orientation.Rotate(DarkSpace.Core.Systems.Physics.ShipAxes.Up);
            double roll = Vector3D.Dot(up, new Vector3D(1.0, 0.0, 0.0));
            float marker = center.X + (float)Mathf.Clamp(roll, -1.0, 1.0) * half;
            DrawLine(new Vector2(marker, center.Y - 8f), new Vector2(marker, center.Y + 8f), Cyan, 2f);
        }
    }

    private void DrawScanner(Vector2 size, float top)
    {
        float sw = Mathf.Min(size.X * 0.40f, 460f);
        float sh = 84f;
        float sx = (size.X - sw) * 0.5f;
        float sy = top + 28f;

        DrawRect(new Rect2(sx, sy, sw, sh), new Color(0f, 0f, 0f, 0.55f));
        DrawRect(new Rect2(sx, sy, sw, sh), DimGreen, false, 1.5f);

        var center = new Vector2(sx + (sw * 0.5f), sy + (sh * 0.72f));
        float rx = sw * 0.46f;
        float ry = sh * 0.60f;

        // Дальностные кольца: три масштаба сканера, как сектора в Elite.
        for (int ring = 1; ring <= 3; ring++)
        {
            float k = ring / 3f;
            DrawEllipse(center, rx * k, ry * k, DimGreen);
        }

        DrawLine(new Vector2(center.X, sy + 2f), new Vector2(center.X, sy + sh - 2f), DimGreen, 1f);

        foreach (ScannerBlip blip in Blips)
        {
            float nx = Mathf.Clamp(blip.Right / ScannerRange, -1f, 1f);
            float nf = Mathf.Clamp(blip.Forward / ScannerRange, -1f, 1f);
            float bx = center.X + (nx * rx);
            float by = blip.Ahead ? center.Y - (nf * ry) : center.Y + ry;

            Color col = blip.IsTarget ? Green : Cyan;
            float r = blip.IsTarget ? 3.5f : 2.5f;
            DrawRect(new Rect2(bx - r, by - r, r * 2f, r * 2f), col);

            // Высота объекта: короткий штрих вверх или вниз от блипа.
            float up = Mathf.Clamp(blip.Up / ScannerRange, -1f, 1f);
            if (Mathf.Abs(up) > 0.02f)
            {
                DrawLine(new Vector2(bx, by), new Vector2(bx, by - (up * 10f)), col, 1f);
            }

            if (blip.IsTarget)
            {
                DrawRect(new Rect2(bx - 7f, by - 7f, 14f, 14f), Green, false, 1f);
                // Подпись дистанции — над сканером, чтобы не перекрывать блипы.
                DrawTextSmall(new Vector2(sx + 6f, sy - 4f), $"{blip.Distance:0} ед.");
            }
        }

        // Метка нашего корабля — в центре.
        DrawRect(new Rect2(center.X - 3f, center.Y - 2f, 6f, 4f), Green);
        DrawTextSmall(new Vector2(sx + 6f, sy + 12f), "СКАНЕР");
        DrawTextSmall(new Vector2(sx + sw - 96f, sy + 12f), $"{ScannerRange:0} ед.");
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
        // Правый блок: топливо/энергия/прочность (заглушки-бары).
        double fuelFrac = Snapshot is { } s
            ? Mathf.Clamp(s.Fuel / DarkSpace.Core.Systems.Physics.ShipPhysicsProfile.Default.FuelMass, 0.0, 1.0)
            : 0.0;

        float x = size.X - 190f;
        DrawBar(new Vector2(x, top + 40f), 150f, 12f, (float)fuelFrac, Green, "ТОПЛИВО");
        DrawBar(new Vector2(x, top + 76f), 150f, 12f, 0.85f, Cyan, "ЭНЕРГИЯ");
        DrawBar(new Vector2(x, top + 112f), 150f, 12f, 1.0f, Cyan, "ЩИТЫ");
    }

    private void DrawBar(Vector2 pos, float width, float height, float fraction, Color color, string label)
    {
        DrawRect(new Rect2(pos.X, pos.Y, width, height), new Color(0f, 0f, 0f, 0.6f));
        DrawRect(new Rect2(pos.X, pos.Y, width, height), DimGreen, false, 1f);
        DrawRect(new Rect2(pos.X + 1f, pos.Y + 1f, (width - 2f) * Mathf.Clamp(fraction, 0f, 1f), height - 2f), color);
        DrawTextSmall(new Vector2(pos.X, pos.Y - 6f), label);
    }

    private void DrawTextSmall(Vector2 pos, string text)
    {
        Font font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawString(font, pos, text, HorizontalAlignment.Left, -1f, 11, new Color(0.55f, 0.75f, 0.55f));
    }
}
