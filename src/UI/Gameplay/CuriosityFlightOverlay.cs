using System;
using System.Collections.Generic;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UI;
using DarkSpace.Gameplay.Ship;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Оверлей маркеров диковинок космоса в полёте (PS1, 640×480): процедурные ромбы/звёзды
/// по редкости, подписи «имя · дистанция», подсветка цели сканирования и бейджи аномальных планет.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей только рисует: список диковинок с позициями и дистанциями приходит из
/// <see cref="CuriositySession.RankByDistance"/>, проекция — через активную камеру полёта.
/// Маркеры не перехватывают мышь и не меняют состояние мира; при открытых модальных панелях,
/// посадке, паузе и фоторежиме скрываются вызывающим <c>SystemFlightView</c>.
/// </para>
/// </remarks>
public partial class CuriosityFlightOverlay : Control
{
    private const float MarkerMargin = 20.0f;
    private const float LabelFontSize = 10.0f;
    private const float BoxHeight = 16.0f;
    private const float BoxPadX = 7.0f;
    private const float LabelMaxWidth = 196.0f;
    private static readonly float TopReserve = HudLayoutZones.FlightMarkerField.Top;
    private static readonly float BottomReserve = HudLayoutZones.DesignHeight - HudLayoutZones.FlightMarkerField.Bottom;

    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.86f);
    private static readonly Color DarkOutline = new(0f, 0f, 0f, 0.85f);
    private static readonly Color TextMain = new(0.94f, 0.97f, 1.0f, 1.0f);
    private static readonly Color ScanHighlight = new(0.49f, 0.99f, 0.0f, 1.0f);

    private SimulationSnapshot? _snapshot;
    private Camera3D? _camera;
    private FlightRenderBand _band = FlightRenderBand.Orbit;
    // Фактический кадр HUD: камера проецирует в пиксели логического viewport, а рисуем в кадре.
    private HudFrameTransform _frame = new(1f, 1f, 0f, 0f);
    private IReadOnlyList<CuriosityDistance>? _items;
    private ulong _scanCandidateId;
    private bool _hasScanCandidate;
    private bool _scanCandidateDiscovered;

    /// <summary>Число маркеров в последнем кадре (для отладки/тестов).</summary>
    public int MarkerCount => _items?.Count ?? 0;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <summary>
    /// Передаёт данные кадра для отрисовки маркеров.
    /// </summary>
    /// <param name="snapshot">Интерполированный снимок мира.</param>
    /// <param name="camera">Активная камера полёта.</param>
    /// <param name="band">Текущая полоса масштаба рендера.</param>
    /// <param name="frame">Фактический кадр HUD (перевод «кадр 640×480 ↔ логический viewport»).</param>
    /// <param name="items">Отсортированные по дистанции диковинки системы.</param>
    /// <param name="scanCandidate">Ближайшая диковинка в радиусе сканирования или <see langword="null"/>.</param>
    public void Present(
        SimulationSnapshot snapshot,
        Camera3D camera,
        FlightRenderBand band,
        HudFrameTransform frame,
        IReadOnlyList<CuriosityDistance> items,
        CuriosityDistance? scanCandidate)
    {
        _snapshot = snapshot;
        _camera = camera;
        _band = band;
        _frame = frame;
        _items = items;

        if (scanCandidate is { } candidate)
        {
            _hasScanCandidate = true;
            _scanCandidateId = candidate.Instance.Id;
            _scanCandidateDiscovered = candidate.Discovered;
        }
        else
        {
            _hasScanCandidate = false;
            _scanCandidateId = 0UL;
            _scanCandidateDiscovered = false;
        }
    }

    /// <summary>Очищает переданные данные (например, при смене системы или скрытии оверлея).</summary>
    public void Clear()
    {
        _items = null;
        _hasScanCandidate = false;
        _scanCandidateId = 0UL;
        _scanCandidateDiscovered = false;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = _snapshot;
        Camera3D? camera = _camera;
        IReadOnlyList<CuriosityDistance>? items = _items;
        if (snapshot is null || camera is null || items is null || items.Count == 0)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = new(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);

        double unitsPerAu = _band == FlightRenderBand.Landing ? 1.0 : FlightScaleBands.UnitsPerAu(_band);
        for (int i = 0; i < items.Count; i++)
        {
            CuriosityDistance item = items[i];
            Vector3D relAu = item.Position - snapshot.Position;
            if (!double.IsFinite(relAu.X) || !double.IsFinite(relAu.Y) || !double.IsFinite(relAu.Z))
            {
                continue;
            }

            Vector3 world = ToGodot(relAu * unitsPerAu);
            ComputeScreen(camera, world, size, out Vector2 screen, out bool onScreen, out Vector2 arrowDir);
            bool isCandidate = _hasScanCandidate && item.Instance.Id == _scanCandidateId;
            DrawCuriosityMarker(
                font,
                item,
                screen,
                onScreen,
                arrowDir,
                isCandidate,
                snapshot.SimTime,
                size);
        }
    }

    private void DrawCuriosityMarker(
        Font font,
        CuriosityDistance item,
        Vector2 screen,
        bool onScreen,
        Vector2 arrowDir,
        bool isCandidate,
        double time,
        Vector2 size)
    {
        Color color = RarityColor(item.Instance.Rarity);
        if (!onScreen)
        {
            DrawOffscreenMarker(font, item, screen, arrowDir, color, isCandidate, size);
            return;
        }

        if (item.Instance.Kind == CuriosityKind.PlanetAnomaly)
        {
            // Планета уже рисуется ShipHud как небесное тело: добавляем кольцо-аномалию и ромб-бейдж.
            DrawArc(screen, 8.5f, 0f, Mathf.Tau, 18, item.Discovered ? color : WithAlpha(color, 0.8f), 1.4f);
            Vector2 badge = screen + new Vector2(9.0f, -9.0f);
            DrawDiamond(badge, 4.5f, color, item.Discovered);
        }
        else
        {
            DrawDiamond(screen, 6.0f, color, item.Discovered);
        }

        if (isCandidate)
        {
            float pulse = 0.5f + (0.5f * MathF.Sin((float)(time * 4.0)));
            float ringRadius = 10.0f + (pulse * 2.5f);
            DrawArc(screen, ringRadius, 0f, Mathf.Tau, 20, WithAlpha(ScanHighlight, 0.55f + (0.35f * pulse)), 1.4f);
        }

        string text = CuriosityUiText.FormatMarkerLabel(item.Instance.Name, item.DistanceAu);
        if (isCandidate)
        {
            text = _scanCandidateDiscovered
                ? "[Z] ПОВТОР · " + text
                : "[Z] СКАН · " + text;
        }

        DrawMarkerLabel(font, screen, text, color, isCandidate, size);
    }

    private void DrawDiamond(Vector2 center, float radius, Color color, bool discovered)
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
            DrawColoredPolygon(new[] { points[0], points[1], points[2], points[3] }, WithAlpha(color, 0.9f));
            DrawPolyline(points, DarkOutline, 1.4f);
            DrawCircle(center, 1.4f, new Color(0.02f, 0.03f, 0.05f, 0.9f));
        }
        else
        {
            DrawPolyline(points, WithAlpha(color, 0.95f), 1.5f);
            DrawCircle(center, 1.3f, WithAlpha(color, 0.95f));
        }
    }

    private void DrawOffscreenMarker(
        Font font,
        CuriosityDistance item,
        Vector2 screen,
        Vector2 arrowDir,
        Color color,
        bool isCandidate,
        Vector2 size)
    {
        Vector2 dir = arrowDir.LengthSquared() < 1e-6f ? Vector2.Down : arrowDir.Normalized();
        var perp = new Vector2(-dir.Y, dir.X);
        Vector2 tip = screen + (dir * 8.0f);
        Vector2 baseCenter = screen - (dir * 5.0f);
        Vector2 left = baseCenter + (perp * 5.0f);
        Vector2 right = baseCenter - (perp * 5.0f);
        Color fill = isCandidate ? WithAlpha(ScanHighlight, 0.92f) : WithAlpha(color, 0.82f);
        DrawColoredPolygon(new[] { tip, left, right }, fill);
        DrawPolyline(new[] { tip, left, right, tip }, DarkOutline, 1.2f);
        string text = (isCandidate ? "[Z] " : string.Empty) + CuriosityUiText.FormatDistanceAu(item.DistanceAu);
        Vector2 textSize = font.GetStringSize(text, HorizontalAlignment.Left, -1f, (int)LabelFontSize);
        float boxWidth = textSize.X + 8.0f;
        float x = Mathf.Clamp(screen.X - (boxWidth * 0.5f), 4.0f, Mathf.Max(4.0f, size.X - boxWidth - 4.0f));
        float y = Mathf.Clamp(
            screen.Y - (dir.Y * 22.0f) - BoxHeight,
            TopReserve,
            Mathf.Max(TopReserve, size.Y - (BottomReserve + BoxHeight)));
        var box = new Rect2(x, y, boxWidth, BoxHeight);
        DrawRect(box, PanelBg);
        DrawRect(box, WithAlpha(fill, 0.75f), false, 1.0f);
        DrawString(
            font,
            new Vector2(x + 4.0f, y + 11.5f),
            text,
            HorizontalAlignment.Left,
            -1f,
            (int)LabelFontSize,
            TextMain);
    }

    private void DrawMarkerLabel(
        Font font,
        Vector2 marker,
        string text,
        Color color,
        bool isCandidate,
        Vector2 size)
    {
        string fitted = TruncateLabel(font, text, LabelMaxWidth - (2f * BoxPadX));
        Vector2 textSize = font.GetStringSize(fitted, HorizontalAlignment.Left, -1f, (int)LabelFontSize);
        float boxWidth = Mathf.Ceil(textSize.X + (2f * BoxPadX));
        float maxX = Mathf.Max(4.0f, size.X - boxWidth - 4.0f);
        float maxY = Mathf.Max(TopReserve, size.Y - BottomReserve - BoxHeight);
        float x = Mathf.Clamp(marker.X + 12.0f, 4.0f, maxX);
        float y = Mathf.Clamp(marker.Y - 24.0f, TopReserve, maxY);
        var box = new Rect2(x, y, boxWidth, BoxHeight);
        DrawRect(box, PanelBg);
        DrawRect(box, WithAlpha(isCandidate ? ScanHighlight : color, 0.8f), false, 1.0f);
        DrawRect(new Rect2(x, y, 2.5f, BoxHeight), WithAlpha(isCandidate ? ScanHighlight : color, 0.95f));
        DrawString(
            font,
            new Vector2(x + BoxPadX, y + 11.5f),
            fitted,
            HorizontalAlignment.Left,
            boxWidth - BoxPadX,
            (int)LabelFontSize,
            isCandidate ? ScanHighlight : TextMain);
    }

    private static string TruncateLabel(Font font, string text, float maxWidth)
    {
        if (text.Length == 0 || font.GetStringSize(text, HorizontalAlignment.Left, -1f, (int)LabelFontSize).X <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "…";
        if (font.GetStringSize(ellipsis, HorizontalAlignment.Left, -1f, (int)LabelFontSize).X > maxWidth)
        {
            return string.Empty;
        }

        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            string candidate = text[..mid].TrimEnd() + ellipsis;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, (int)LabelFontSize).X <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low <= 0 ? ellipsis : text[..low].TrimEnd() + ellipsis;
    }

    private void ComputeScreen(
        Camera3D camera,
        Vector3 world,
        Vector2 size,
        out Vector2 screen,
        out bool onScreen,
        out Vector2 arrowDir)
    {
        Vector2 center = size * 0.5f;
        Vector2 half = new(
            Mathf.Max(1.0f, (size.X * 0.5f) - MarkerMargin),
            Mathf.Max(1.0f, (size.Y * 0.5f) - MarkerMargin));

        if (camera.IsPositionBehind(world))
        {
            Vector3 local = camera.GlobalTransform.AffineInverse() * world;
            var dir = new Vector2(local.X, -local.Y);
            if (dir.LengthSquared() < 1e-12f)
            {
                dir = Vector2.Down;
            }

            dir = dir.Normalized();
            float scaleX = Mathf.Abs(dir.X) > 1e-5f ? half.X / Mathf.Abs(dir.X) : float.MaxValue;
            float scaleY = Mathf.Abs(dir.Y) > 1e-5f ? half.Y / Mathf.Abs(dir.Y) : float.MaxValue;
            screen = center + (dir * Mathf.Min(scaleX, scaleY));
            onScreen = false;
            arrowDir = dir;
            return;
        }

        Vector2 rawCamera = camera.UnprojectPosition(world);
        (float designX, float designY) = _frame.ToDesign(rawCamera.X, rawCamera.Y);
        var raw = new Vector2(designX, designY);
        bool inside = raw.X >= 0.0f && raw.X <= size.X && raw.Y >= 0.0f && raw.Y <= size.Y;
        if (inside)
        {
            screen = raw;
            onScreen = true;
            arrowDir = Vector2.Zero;
            return;
        }

        screen = new Vector2(
            Mathf.Clamp(raw.X, MarkerMargin, size.X - MarkerMargin),
            Mathf.Clamp(raw.Y, MarkerMargin, size.Y - MarkerMargin));
        Vector2 offscreenDir = raw - center;
        if (offscreenDir.LengthSquared() < 1e-8f)
        {
            offscreenDir = screen - center;
        }

        arrowDir = offscreenDir.LengthSquared() < 1e-8f ? Vector2.Down : offscreenDir.Normalized();
        onScreen = false;
    }

    private static Color RarityColor(CuriosityRarity rarity) => rarity switch
    {
        CuriosityRarity.Legendary => new Color(1.0f, 0.38f, 0.82f),
        CuriosityRarity.Rare => new Color(1.0f, 0.78f, 0.28f),
        _ => new Color(0.42f, 0.95f, 0.95f),
    };

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    private static Vector3 ToGodot(Vector3D v) => new((float)v.X, (float)v.Z, (float)v.Y);
}
