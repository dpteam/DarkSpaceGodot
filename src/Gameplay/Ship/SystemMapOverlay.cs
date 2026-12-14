using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Живая карта звёздной системы как оверлей поверх полёта: рисует реальные кеплеровы орбиты,
/// планеты, станцию и корабль по текущему снимку симуляции и позволяет выбрать цель.
/// </summary>
/// <remarks>
/// Чистое представление: не двигает время и не мутирует мир. <see cref="Snapshot"/> и
/// <see cref="Model"/> задаёт вид полёта; навигация — <see cref="SelectNext"/>,
/// выбор цели подтверждает хост через команду <c>SetTargetCommand</c>.
/// </remarks>
public partial class SystemMapOverlay : Control
{
    private const int PanelMargin = 14;
    private const float MapSize = 350f;
    private const float MapPadding = 22f;
    private const int OrbitSamples = 72;
    private const int HeaderFontSize = 16;
    private const int InfoFontSize = 11;
    private const int TitleFontSize = 13;
    private const int SmallFontSize = 10;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color OrbitColor = new(0.25f, 0.35f, 0.55f, 0.7f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.75f, 1f);
    private static readonly Color TextMain = new(0.75f, 0.82f, 0.9f, 1f);
    private static readonly Color Accent = new(0f, 0.9f, 0.9f, 1f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color SelectionColor = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color ShipColor = new(1f, 0.95f, 0.6f, 1f);
    private static readonly Color StationColor = new(0.4f, 1f, 0.8f, 1f);

    /// <summary>Последний снимок симуляции (время, позиция корабля, цель, скорость).</summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Модель текущей системы (орбиты, планеты, станция).</summary>
    public StarSystemModel? Model { get; set; }

    /// <summary>Индекс выбранного на карте тела (0..BodyCount-1), либо -1.</summary>
    public int SelectedBody { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <inheritdoc />
    public override void _Process(double delta) => QueueRedraw();

    /// <summary>Сдвигает выбор по списку планет с закольцовыванием.</summary>
    /// <param name="delta">Шаг выбора: +1 — следующая планета, -1 — предыдущая.</param>
    public void SelectNext(int delta)
    {
        if (Model is null || Model.BodyCount == 0)
        {
            SelectedBody = -1;
            return;
        }

        int current = SelectedBody < 0 ? 0 : Math.Clamp(SelectedBody, 0, Model.BodyCount - 1);
        SelectedBody = ((current + delta) % Model.BodyCount + Model.BodyCount) % Model.BodyCount;
    }

    /// <summary>Гарантирует, что выбранное тело принадлежит текущей модели.</summary>
    public void ClampSelection()
    {
        if (Model is null || Model.BodyCount == 0)
        {
            SelectedBody = -1;
            return;
        }

        if (SelectedBody < 0 || SelectedBody >= Model.BodyCount)
        {
            SelectedBody = 0;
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

        DrawRect(new Rect2(Vector2.Zero, Size), Backdrop);
        var panel = new Rect2(PanelMargin, PanelMargin, Size.X - (PanelMargin * 2f), Size.Y - (PanelMargin * 2f));
        DrawRect(panel, PanelBackground);
        DrawRect(panel, PanelBorder, false, 2f);
        DrawRect(panel.Grow(-3f), InnerBorder, false, 1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, panel, model, snapshot);

        var mapRect = new Rect2(panel.Position.X + 16f, panel.Position.Y + 44f, MapSize, MapSize);
        DrawMap(font, mapRect, model, snapshot);
        DrawInfo(font, panel, mapRect, model, snapshot);
        DrawFooter(font, panel, snapshot);
    }

    private void DrawHeader(Font font, Rect2 panel, StarSystemModel model, SimulationSnapshot snapshot)
    {
        float baseline = panel.Position.Y + 22f;
        DrawString(font, new Vector2(panel.Position.X + 16f, baseline),
            $"КАРТА: «{model.System.Name}»", HorizontalAlignment.Left, -1f, HeaderFontSize, Green);
        DrawString(font, new Vector2(panel.Position.X + 230f, baseline),
            $"звезда {model.System.Star} · фракция {model.System.ControllingFaction} · t = {snapshot.SimTime:0.0} с",
            HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
        DrawLine(
            new Vector2(panel.Position.X + 16f, panel.Position.Y + 34f),
            new Vector2(panel.Position.X + panel.Size.X - 16f, panel.Position.Y + 34f),
            InnerBorder,
            1f);
    }

    private void DrawMap(Font font, Rect2 rect, StarSystemModel model, SimulationSnapshot snapshot)
    {
        DrawRect(rect, new Color(0.005f, 0.008f, 0.018f, 0.9f));
        DrawRect(rect, new Color(0.2f, 0.3f, 0.45f, 0.8f), false, 1f);

        Vector2 center = rect.Position + (rect.Size * 0.5f);
        double maxOrbit = 1.0;
        for (int i = 0; i < model.BodyCount; i++)
        {
            OrbitData orbit = model.Body(i).Orbit;
            double apoapsis = orbit.SemiMajorAxis * (1.0 + orbit.Eccentricity);
            if (apoapsis > maxOrbit)
            {
                maxOrbit = apoapsis;
            }
        }

        float scale = (rect.Size.X * 0.5f - MapPadding) / (float)maxOrbit;
        double time = snapshot.SimTime;

        // Орбиты: выборка реальных положений из кеплерова решателя.
        for (int i = 0; i < model.BodyCount; i++)
        {
            OrbitData orbit = model.Body(i).Orbit;
            Vector2 previous = MapPoint(OrbitalMechanics.PositionAt(orbit, 0.0), center, scale);
            for (int s = 1; s <= OrbitSamples; s++)
            {
                double t = orbit.PeriodSeconds * s / OrbitSamples;
                Vector2 point = MapPoint(OrbitalMechanics.PositionAt(orbit, t), center, scale);
                DrawLine(previous, point, OrbitColor, 1f);
                previous = point;
            }
        }

        // Звезда.
        (Color starColor, _) = PlanetVisuals.Star(model.System.Star);
        DrawCircle(center, 5.0f, starColor);

        // Планеты.
        for (int i = 0; i < model.BodyCount; i++)
        {
            SystemBody body = model.Body(i);
            Vector3D world = model.BodyPosition(i, time);
            Vector2 point = MapPoint(world, center, scale);
            Color color = PlanetVisuals.BaseColor(body.Planet.Type);
            DrawCircle(point, 3.5f, color);
            DrawArc(point, 6.0f, 0f, Mathf.Tau, 16, new Color(0.5f, 0.6f, 0.75f, 0.5f), 1f);

            if (i == snapshot.TargetBodyIndex)
            {
                DrawArc(point, 10.0f, 0f, Mathf.Tau, 20, Accent, 1.5f);
            }

            if (i == SelectedBody)
            {
                DrawArc(point, 13.0f, 0f, Mathf.Tau, 24, SelectionColor, 2f);
            }

            DrawString(font, point + new Vector2(7f, -5f), (i + 1).ToString(),
                HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
        }

        // Станция.
        if (model.Station is not null)
        {
            Vector2 stationPoint = MapPoint(model.StationPosition(time), center, scale);
            DrawRect(new Rect2(stationPoint.X - 3.5f, stationPoint.Y - 3.5f, 7f, 7f), StationColor);
            DrawString(font, stationPoint + new Vector2(7f, 10f), "S",
                HorizontalAlignment.Left, -1f, SmallFontSize, StationColor);
        }

        // Корабль: треугольник по фактической ориентации.
        Vector3D forward = snapshot.Orientation.Rotate(ShipAxes.Forward);
        var forward2 = new Vector2((float)forward.X, -(float)forward.Y);
        if (forward2.LengthSquared() < 1e-6f)
        {
            forward2 = new Vector2(0f, -1f);
        }

        forward2 = forward2.Normalized();
        var right2 = new Vector2(-forward2.Y, forward2.X);
        Vector2 shipPoint = MapPoint(snapshot.Position, center, scale);
        Vector2 nose = shipPoint + (forward2 * 8f);
        Vector2 left = shipPoint - (forward2 * 5f) - (right2 * 4f);
        Vector2 right = shipPoint - (forward2 * 5f) + (right2 * 4f);
        DrawLine(left, nose, ShipColor, 2f);
        DrawLine(right, nose, ShipColor, 2f);
        DrawLine(left, right, ShipColor, 2f);
        DrawString(font, shipPoint + new Vector2(9f, 14f), "ВЫ",
            HorizontalAlignment.Left, -1f, SmallFontSize, ShipColor);
    }

    private void DrawInfo(Font font, Rect2 panel, Rect2 mapRect, StarSystemModel model, SimulationSnapshot snapshot)
    {
        float x = mapRect.Position.X + mapRect.Size.X + 16f;
        float rightEdge = panel.Position.X + panel.Size.X - 14f;
        float y = mapRect.Position.Y + 12f;
        const float lineHeight = 15f;

        DrawString(font, new Vector2(x, y), "СИСТЕМА", HorizontalAlignment.Left, -1f, TitleFontSize, Accent);
        y += lineHeight + 2f;
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Планет: {model.BodyCount} · пояс: {(model.System.HasAsteroidBelt ? "да" : "нет")}", TextMain, InfoFontSize);
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Станция: {(model.Station?.Name ?? "нет")}", TextMain, InfoFontSize);
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Экономика: {model.System.Economy}", TextMain, InfoFontSize);
        y += 6f;

        if (SelectedBody >= 0 && SelectedBody < model.BodyCount)
        {
            SystemBody body = model.Body(SelectedBody);
            double distance = model.DistanceToBody(SelectedBody, snapshot.Position, snapshot.SimTime);
            DrawString(font, new Vector2(x, y), $"ВЫБРАНО: {SelectedBody + 1}. {body.Planet.Name}",
                HorizontalAlignment.Left, -1f, TitleFontSize, SelectionColor);
            y += lineHeight + 2f;
            y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Тип: {body.Planet.Type} · g {body.Planet.Gravity:0.00}", TextMain, InfoFontSize);
            y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Радиус: {body.Radius:0.0} SU", TextMain, InfoFontSize);
            y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"До тела: {distance:0.0} SU", TextMain, InfoFontSize);
            y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Темп.: {body.Planet.TemperatureCelsius:0} °C", TextMain, InfoFontSize);
            if (body.Planet.Resources.Count > 0)
            {
                y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Ресурсы: {string.Join(", ", body.Planet.Resources)}", TextDim, InfoFontSize);
            }
        }

        y += 8f;
        string target = snapshot.TargetBodyIndex >= 0 && snapshot.TargetBodyIndex < model.BodyCount
            ? $"{snapshot.TargetBodyIndex + 1}. {model.Body(snapshot.TargetBodyIndex).Planet.Name}"
            : "не выбрана";
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Текущая цель: {target}", Accent, InfoFontSize);
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Корабль: {snapshot.Speed:0.0} SU/с", TextMain, InfoFontSize);
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Топливо: {snapshot.Fuel:0.0} · заряд ПК: {snapshot.Computer.JumpCharge / 10}%", TextMain, InfoFontSize);
        y = DrawWrapped(font, x, rightEdge, y, lineHeight, $"Кредиты: {snapshot.Credits:0}", TextMain, InfoFontSize);

        if (snapshot.DockedStation || snapshot.DockedBodyIndex >= 0)
        {
            string docked = snapshot.DockedStation ? $"СТЫКОВКА: {snapshot.StationName}" : $"ПОСАДКА: {model.Body(snapshot.DockedBodyIndex).Planet.Name}";
            DrawWrapped(font, x, rightEdge, y + 6f, lineHeight, docked, Green, InfoFontSize);
        }
    }

    private void DrawFooter(Font font, Rect2 panel, SimulationSnapshot snapshot)
    {
        float lineY = panel.Position.Y + panel.Size.Y - 22f;
        DrawLine(
            new Vector2(panel.Position.X + 16f, lineY - 16f),
            new Vector2(panel.Position.X + panel.Size.X - 16f, lineY - 16f),
            InnerBorder,
            1f);
        DrawString(font, new Vector2(panel.Position.X + 16f, lineY),
            "↑↓ — выбор тела · Enter/T — назначить цель · Tab/Esc — назад в полёт",
            HorizontalAlignment.Left, -1f, InfoFontSize, Green);
        DrawString(font, new Vector2(panel.Position.X + panel.Size.X - 140f, lineY),
            $"выбор: {SelectedBody + 1}/{Model?.BodyCount ?? 0}",
            HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
    }

    private static Vector2 MapPoint(Vector3D world, Vector2 center, float scale)
        => center + new Vector2((float)world.X * scale, -(float)world.Y * scale);

    private float DrawWrapped(Font font, float x, float rightEdge, float y, float lineHeight, string text, Color color, int fontSize)
    {
        // Простейший перенос по словам, чтобы длинные названия не вылезали за панель.
        float maxWidth = Mathf.Max(40f, rightEdge - x);
        string[] words = text.Split(' ');
        string line = string.Empty;
        foreach (string word in words)
        {
            string candidate = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, fontSize).X > maxWidth)
            {
                DrawString(font, new Vector2(x, y), line, HorizontalAlignment.Left, -1f, fontSize, color);
                y += lineHeight;
                line = word;
            }
            else
            {
                line = candidate;
            }
        }

        if (line.Length > 0)
        {
            DrawString(font, new Vector2(x, y), line, HorizontalAlignment.Left, -1f, fontSize, color);
            y += lineHeight;
        }

        return y;
    }
}
