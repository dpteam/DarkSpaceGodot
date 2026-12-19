using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.Gameplay.Ship;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Оверлей пинг-маркеров экипажа (PS1, 640×480): рисует последний пинг каждого игрока
/// поверх полётного HUD, проецирует точку/цель через камеру полёта и прижимает маркер
/// со стрелкой к краю экрана, если цель вне экрана или за кормой.
/// </summary>
/// <remarks>
/// <para>
/// Данные приходят из <see cref="NetSession.PingMarkerReceived"/> (host-authoritative broadcast);
/// локальные маркеры живут в <see cref="PingMarkerBoard"/> и затухают через
/// <see cref="PingMarkerRules.LifetimeSeconds"/> секунд или заменяются следующим пингом того же игрока.
/// </para>
/// <para>
/// Оверлей не меняет состояние мира и не владеет сетью: проекцию и текущий снимок передаёт
/// <c>SystemFlightView</c> через <see cref="Present"/>.
/// </para>
/// </remarks>
public partial class PingMarkersOverlay : Control
{
    private const float MarkerMargin = 24.0f;
    private const float MarkerRadius = 7.0f;
    private const float LabelFontSize = 9.0f;

    private readonly PingMarkerBoard _board = new();
    private NetSession? _session;
    private double _clock;
    private SimulationSnapshot? _snapshot;
    private StarSystemModel? _model;
    private Camera3D? _camera;
    private FlightRenderBand _band = FlightRenderBand.Orbit;
    // Фактический кадр HUD: в широком окне viewport шире 640×480, а рисуем мы в кадре.
    private HudFrameTransform _frame = new(1f, 1f, 0f, 0f);

    /// <summary>Количество активных маркеров (для отладки/тестов сцены).</summary>
    public int ActiveCount => _board.Count;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _session = NetSession.Instance;
        if (_session is not null)
        {
            _session.PingMarkerReceived += OnPingMarkerReceived;
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_session is not null)
        {
            _session.PingMarkerReceived -= OnPingMarkerReceived;
        }
    }

    /// <summary>Обновляет данные кадра для проекции маркеров (вызывает полётный вид).</summary>
    /// <param name="snapshot">Текущий интерполированный снимок мира.</param>
    /// <param name="model">Модель текущей звёздной системы.</param>
    /// <param name="camera">Активная камера полёта.</param>
    /// <param name="band">Текущая полоса масштаба рендера.</param>
    /// <param name="frame">Фактический кадр HUD (перевод «кадр 640×480 ↔ логический viewport»).</param>
    public void Present(
        SimulationSnapshot snapshot,
        StarSystemModel model,
        Camera3D camera,
        FlightRenderBand band,
        HudFrameTransform frame)
    {
        _snapshot = snapshot;
        _model = model;
        _camera = camera;
        _band = band;
        _frame = frame;
    }

    /// <summary>Добавляет входящий проверенный пинг-маркер (локальное время — часы оверлея).</summary>
    /// <param name="message">Сообщение <c>ping_marker</c> от хоста.</param>
    public void AddMarker(PingMarkerMessage message)
    {
        if (_board.Add(message, _clock))
        {
            QueueRedraw();
        }
    }

    /// <summary>Убирает маркер игрока (например, при выходе из комнаты).</summary>
    /// <param name="playerId">PlayerId игрока.</param>
    public void RemovePlayer(int playerId)
    {
        if (_board.RemovePlayer(playerId))
        {
            QueueRedraw();
        }
    }

    /// <summary>Очищает все маркеры.</summary>
    public void ClearMarkers()
    {
        _board.Clear();
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!double.IsFinite(delta) || delta < 0.0)
        {
            return;
        }

        _clock += delta;
        bool removed = _board.Tick(_clock);
        if (removed || _board.Count > 0)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_snapshot is null || _model is null || _camera is null || _board.Count == 0)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = new(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);

        double unitsPerAu = FlightScaleBands.UnitsPerAu(_band);
        for (int i = 0; i < _board.Markers.Count; i++)
        {
            ActivePingMarker marker = _board.Markers[i];
            double alpha = marker.Alpha(_clock);
            if (alpha <= 0.01)
            {
                continue;
            }

            PingMarkerDefinition? definition = PingMarkerCatalog.Get(PingMarkerCatalog.IndexOf(marker.Kind));
            if (definition is null)
            {
                continue;
            }

            Vector3D targetAu = ResolveTargetAu(marker);
            Vector3D relAu = targetAu - _snapshot.Position;
            double distanceAu = relAu.Length;
            if (!double.IsFinite(distanceAu))
            {
                continue;
            }

            Vector3 world = ToGodot(relAu * unitsPerAu);
            ComputeScreen(world, size, out Vector2 screen, out bool onScreen, out Vector2 arrowDir);
            DrawMarker(font, marker, definition, screen, onScreen, arrowDir, distanceAu, (float)alpha, size);
        }
    }

    private void OnPingMarkerReceived(PingMarkerMessage message) => AddMarker(message);

    private Vector3D ResolveTargetAu(ActivePingMarker marker)
    {
        PingMarkerMessage message = marker.Message;
        if (marker.Kind == PingMarkerKind.Target && _model is not null && _snapshot is not null)
        {
            int target = message.TargetBodyIndex;
            if (target == PingMarkerRules.StationTargetIndex && _model.HasStation)
            {
                return _model.StationPosition(_snapshot.SimTime);
            }

            if (target >= 0 && target < _model.BodyCount)
            {
                return _model.BodyPosition(target, _snapshot.SimTime);
            }
        }

        return new Vector3D(message.X, message.Y, message.Z);
    }

    private void ComputeScreen(Vector3 world, Vector2 size, out Vector2 screen, out bool onScreen, out Vector2 arrowDir)
    {
        // Прижимаем оффскрин-стрелки к безопасному полю маркеров, чтобы они не залезали
        // на верхние подписи/тост, нижний промпт и приборную панель.
        HudRect field = HudLayoutZones.FlightMarkerField;
        Vector2 center = size * 0.5f;
        Vector2 half = new(
            Mathf.Max(1.0f, (size.X * 0.5f) - MarkerMargin),
            Mathf.Max(1.0f, (size.Y * 0.5f) - MarkerMargin));
        var fieldMin = new Vector2(field.X + MarkerMargin, field.Top + MarkerMargin);
        var fieldMax = new Vector2(field.Right - MarkerMargin, field.Bottom - MarkerMargin);
        Camera3D camera = _camera!;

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
            screen = new Vector2(
                Mathf.Clamp(screen.X, fieldMin.X, fieldMax.X),
                Mathf.Clamp(screen.Y, fieldMin.Y, fieldMax.Y));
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
            Mathf.Clamp(raw.X, fieldMin.X, fieldMax.X),
            Mathf.Clamp(raw.Y, fieldMin.Y, fieldMax.Y));
        var offscreenDir = raw - center;
        if (offscreenDir.LengthSquared() < 1e-8f)
        {
            offscreenDir = screen - center;
        }

        arrowDir = offscreenDir.LengthSquared() < 1e-8f ? Vector2.Down : offscreenDir.Normalized();
        onScreen = false;
    }

    private void DrawMarker(
        Font font,
        ActivePingMarker marker,
        PingMarkerDefinition definition,
        Vector2 screen,
        bool onScreen,
        Vector2 arrowDir,
        double distanceAu,
        float alpha,
        Vector2 size)
    {
        Color color = Rgb(definition.Rgb);
        Color fill = new(color.R, color.G, color.B, 0.88f * alpha);
        Color border = new(1f, 1f, 0.94f, 0.95f * alpha);

        if (!onScreen)
        {
            Vector2 dir = arrowDir.LengthSquared() < 1e-6f ? Vector2.Down : arrowDir.Normalized();
            var perp = new Vector2(-dir.Y, dir.X);
            Vector2 tip = screen + (dir * (MarkerRadius + 7.0f));
            Vector2 baseCenter = screen - (dir * 5.0f);
            Vector2 left = baseCenter + (perp * 6.0f);
            Vector2 right = baseCenter - (perp * 6.0f);
            DrawColoredPolygon(new[] { tip, left, right }, fill);
            DrawPolyline(new[] { tip, left, right, tip }, border, 1.4f);
        }

        float radius = onScreen ? MarkerRadius + 2.0f : MarkerRadius - 1.0f;
        var diamond = new[]
        {
            screen + new Vector2(0f, -radius),
            screen + new Vector2(radius, 0f),
            screen + new Vector2(0f, radius),
            screen + new Vector2(-radius, 0f),
        };
        DrawColoredPolygon(diamond, fill);
        DrawPolyline(new[] { diamond[0], diamond[1], diamond[2], diamond[3], diamond[0] }, border, 1.5f);
        DrawCircle(screen, 2.0f, new Color(0.02f, 0.03f, 0.05f, 0.9f * alpha));

        string name = marker.Message.PlayerName;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = "Игрок " + marker.Message.PlayerId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        string text = $"{name} · {definition.Title.ToUpperInvariant()} · {FlightScaleBands.FormatDistanceAu(distanceAu)}";
        float maxLabelWidth = Mathf.Min(240.0f, Mathf.Max(80.0f, size.X - 16.0f));
        string fitted = StationHubUiTheme.FitSingleLine(font, text, maxLabelWidth - 14.0f, (int)LabelFontSize);
        Vector2 textSize = font.GetStringSize(fitted, HorizontalAlignment.Left, -1f, (int)LabelFontSize);
        float boxWidth = textSize.X + 14.0f;
        const float boxHeight = 16.0f;
        HudRect field = HudLayoutZones.FlightMarkerField;
        float boxX = Mathf.Clamp(screen.X + 12.0f, field.X, Mathf.Max(field.X, field.Right - boxWidth));
        float boxY = Mathf.Clamp(screen.Y - 26.0f, field.Top, Mathf.Max(field.Top, field.Bottom - boxHeight));
        var box = new Rect2(boxX, boxY, boxWidth, boxHeight);
        DrawRect(box, new Color(0.02f, 0.03f, 0.055f, 0.88f * alpha));
        DrawRect(box, new Color(color.R, color.G, color.B, 0.8f * alpha), false, 1.0f);
        DrawRect(new Rect2(boxX, boxY, 3.0f, boxHeight), new Color(color.R, color.G, color.B, 0.95f * alpha));
        DrawString(
            font,
            new Vector2(boxX + 8.0f, boxY + 11.5f),
            fitted,
            HorizontalAlignment.Left,
            boxWidth - 10.0f,
            (int)LabelFontSize,
            new Color(0.94f, 0.98f, 1f, alpha));
    }

    private static Vector3 ToGodot(Vector3D v) => new((float)v.X, (float)v.Z, (float)v.Y);

    private static Color Rgb(uint rgb) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f);
}
