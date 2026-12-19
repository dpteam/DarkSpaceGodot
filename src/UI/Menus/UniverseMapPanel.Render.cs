using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

public partial class UniverseMapPanel
{
    private readonly record struct MapPoint(
        UniverseNode Node,
        double X,
        double Y,
        double Depth,
        double Radius,
        bool Known);

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open || _map is null || _nav is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), Backdrop);
        DrawRect(PanelRect, PanelBackground);
        DrawRect(PanelRect, PanelBorder, false, PanelBorderWidth);
        DrawRect(
            new Rect2(
                PanelX + InnerBorderInset,
                PanelY + InnerBorderInset,
                PanelWidth - (2 * InnerBorderInset),
                PanelHeight - (2 * InnerBorderInset)),
            InnerBorder,
            false,
            1f);

        DrawHeader(font);
        DrawMap(font);
        DrawInfo(font);
        DrawFooter(font);
        if (SearchMode)
        {
            DrawSearchOverlay(font);
        }

        if (LayerMode)
        {
            DrawLayerPanel(font);
        }

        if (HelpMode)
        {
            DrawHelpPanel(font);
        }
    }

    private void DrawHeader(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        DrawString(
            font,
            new Vector2(HeaderLeft, HeaderTitleBaseline),
            TitleText,
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            Green);
        float titleWidth = Measure(font, TitleText, TitleFontSize);

        float nameX = HeaderLeft + titleWidth + HeaderNameGap;
        if (SearchMode)
        {
            float searchWidth = Mathf.Max(80f, HeaderRight - nameX);
            var searchRect = new Rect2(nameX, HeaderTitleBaseline - 16, searchWidth, 21);
            DrawRect(searchRect, ButtonBackground);
            DrawRect(searchRect, Yellow, false, 1f);
            string typed = _searchBuffer.Length == 0 ? "_" : _searchBuffer + "_";
            DrawString(
                font,
                new Vector2(nameX + 5, HeaderTitleBaseline),
                FitText(font, "поиск: " + typed, searchWidth - 10, HeaderNameFontSize),
                HorizontalAlignment.Left,
                -1f,
                HeaderNameFontSize,
                Yellow);
        }
        else
        {
            float headerWidth = HeaderRight - HeaderLeft;
            float fixedWidth = titleWidth + HeaderNameGap + HeaderInfoGap + HeaderMinNameWidth;
            float infoMaxWidth = Mathf.Max(80f, Mathf.Min(HeaderInfoMaxWidth, headerWidth - fixedWidth));
            string infoText = FitText(font, BuildHeaderInfo(), infoMaxWidth, HeaderInfoFontSize);
            float infoWidth = Measure(font, infoText, HeaderInfoFontSize);
            float infoX = HeaderRight - infoWidth;
            DrawString(
                font,
                new Vector2(infoX, HeaderTitleBaseline - 2),
                infoText,
                HorizontalAlignment.Left,
                -1f,
                HeaderInfoFontSize,
                TextDim);

            float nameMaxWidth = Mathf.Max(24f, infoX - HeaderInfoGap - nameX);
            string focusName = _nav.ViewFocus.Name;
            DrawString(
                font,
                new Vector2(nameX, HeaderTitleBaseline),
                FitText(font, "«" + focusName + "»", nameMaxWidth, HeaderNameFontSize),
                HorizontalAlignment.Left,
                -1f,
                HeaderNameFontSize,
                TextMain);
        }

        DrawLine(
            new Vector2(HeaderLeft, HeaderSeparatorY),
            new Vector2(HeaderRight, HeaderSeparatorY),
            HeaderLine,
            1f);
    }

    private string BuildHeaderInfo()
    {
        if (_nav is null)
        {
            return string.Empty;
        }

        return "ур. " + MapUxLevels.ProgressLabel(_nav.Level)
            + " · " + UniverseMapText.Distance(_nav.VisibleRadiusLy)
            + " · " + UniverseMapViewModes.Label(_nav.ViewMode)
            + " · " + ShortTechLabel(_tech);
    }

    private static string ShortTechLabel(JumpTech tech) => tech switch
    {
        JumpTech.PartialLightCheat => "обман ×2.5",
        JumpTech.PhysicsHack => "взлом физики",
        _ => "обычный прыжок",
    };

    // ---------------------------------------------------------------------
    // Карта
    // ---------------------------------------------------------------------

    private void DrawMap(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        DrawRect(MapRect, MapBackground);
        DrawSpaceBackdrop();

        UniverseMapFrame frame = CreateDisplayFrame();
        if (frame.IsPerspective)
        {
            DrawDepthGrid(frame);
        }
        else
        {
            DrawGrid();
        }

        UniverseNode viewFocus = _nav.ViewFocus;
        Vector3D origin = viewFocus.PositionLy;
        IReadOnlyList<UniverseNode> visible = _nav.VisibleNodes();
        var points = new MapPoint[visible.Count];
        for (int i = 0; i < visible.Count; i++)
        {
            UniverseNode node = visible[i];
            (double x, double y, double depth) = frame.Project(node.PositionLy, origin);
            points[i] = new MapPoint(
                node,
                x,
                y,
                depth,
                UniverseMapMarkers.RadiusPixels(node, frame, depth),
                IsKnownNode(node));
        }

        if (frame.IsPerspective)
        {
            DrawDepthStems(frame, origin, points);
        }

        DrawEdges(points, frame);
        DrawRouteLines(font, points, frame);
        DrawNodes(points, frame);
        DrawLabels(font, points);
        if (IsFilterEnabled(MapUxFilter.Attractors))
        {
            DrawAttractors(font);
        }

        DrawMiniMap(font, points, frame);
        DrawMapChips(font, frame);
        DrawRect(MapRect, MapBorder, false, 1f);
    }

    private void DrawSpaceBackdrop()
    {
        if (_nav is null || _backdrop is null)
        {
            return;
        }

        double yawRad = _nav.YawDegrees * Math.PI / 180.0;
        float rotX = Mathf.Cos((float)yawRad) * 10f;
        float rotY = Mathf.Sin((float)yawRad) * 10f;
        float panX = (float)_viewPanX;
        float panY = (float)_viewPanY;
        float mapLeft = MapLeft;
        float mapTop = MapTop;

        for (int i = 0; i < _backdrop.Blobs.Count; i++)
        {
            MapUxBackdrop.MapUxBackdropBlob blob = _backdrop.Blobs[i];
            float radius = (float)(blob.Radius * MapSize);
            float cx = mapLeft + ((float)blob.X * MapSize) + (panX * 0.04f) + (rotX * 0.3f);
            float cy = mapTop + ((float)blob.Y * MapSize) + (panY * 0.04f) + (rotY * 0.3f);
            cx = Mathf.Clamp(cx, mapLeft + radius, mapLeft + MapSize - radius);
            cy = Mathf.Clamp(cy, mapTop + radius, mapTop + MapSize - radius);
            Color color = BlobColor(blob.Hue);
            var center = new Vector2(cx, cy);
            DrawCircle(center, radius, WithAlpha(color, (float)blob.Alpha * 0.35f));
            DrawCircle(center, radius * 0.62f, WithAlpha(color, (float)blob.Alpha * 0.55f));
            DrawCircle(center, radius * 0.34f, WithAlpha(color, (float)blob.Alpha * 0.8f));
        }

        for (int i = 0; i < _backdrop.Stars.Count; i++)
        {
            MapUxBackdrop.MapUxBackdropStar star = _backdrop.Stars[i];
            float factor = 0.015f + (star.DepthLayer * 0.035f);
            float x = mapLeft + ((float)star.X * MapSize) + (panX * factor) + (rotX * factor * 0.9f);
            float y = mapTop + ((float)star.Y * MapSize) + (panY * factor) + (rotY * factor * 0.9f);
            if (x < MapLeft + 1f || x > MapLeft + MapSize - 1f || y < MapTop + 1f || y > MapTop + MapSize - 1f)
            {
                continue;
            }

            float twinkle = 0.62f + (0.38f * Mathf.Sin((_animTime * 1.7f) + (i * 1.31f)));
            float alpha = (float)star.Brightness * twinkle * 0.9f;
            Color color = i % 7 == 0
                ? new Color(0.65f, 0.9f, 1f)
                : i % 11 == 0 ? new Color(1f, 0.85f, 0.65f) : new Color(0.9f, 0.94f, 1f);
            DrawCircle(new Vector2(x, y), Mathf.Max(0.45f, (float)star.Size * 0.5f), WithAlpha(color, alpha));
        }
    }

    private static Color BlobColor(int hue) => hue switch
    {
        0 => new Color(0f, 0.85f, 0.9f),
        1 => new Color(0.3f, 0.5f, 1f),
        2 => new Color(0.68f, 0.38f, 1f),
        _ => new Color(0.3f, 0.9f, 0.55f),
    };

    private void DrawGrid()
    {
        float left = MapRect.Position.X + 1f;
        float right = MapRect.End.X - 1f;
        float top = MapRect.Position.Y + 1f;
        float bottom = MapRect.End.Y - 1f;

        for (int i = 1; i < GridDivisions; i++)
        {
            int gridX = MapLeft + ((MapSize * i) / GridDivisions);
            int gridY = MapTop + ((MapSize * i) / GridDivisions);
            Color color = i == GridDivisions / 2 ? CrosshairColor : GridColor;
            DrawLine(new Vector2(gridX, top), new Vector2(gridX, bottom), color, 1f);
            DrawLine(new Vector2(left, gridY), new Vector2(right, gridY), color, 1f);
        }

        DrawArc(MapCenter, MapSize * 0.25f, 0f, Mathf.Tau, 32, RingColor, 1f);
        DrawArc(MapCenter, MapSize * 0.5f - 1f, 0f, Mathf.Tau, 48, RingColor, 1f);
    }

    /// <summary>
    /// Сетка объёмного режима: линии плоскости карты в мировых координатах проецируются
    /// вместе с узлами, поэтому наклон и перспектива читаются как «пол» объёмной сцены.
    /// </summary>
    private void DrawDepthGrid(in UniverseMapFrame frame)
    {
        if (_nav is null)
        {
            return;
        }

        const int divisions = 4;
        const int samples = 14;
        Vector3D origin = _nav.ViewFocusPosition;
        double radius = Math.Max(frame.VisibleRadiusLy, UniverseMapFrame.MinVisibleRadiusLy);
        double step = radius / divisions;
        double minX = origin.X - radius;
        double maxX = origin.X + radius;
        double minY = origin.Y - radius;
        double maxY = origin.Y + radius;
        double planeZ = origin.Z;

        for (int i = -divisions; i <= divisions; i++)
        {
            double offset = i * step;
            Color color = i == 0 ? CrosshairColor : GridColor;
            DrawProjectedLine(
                frame,
                origin,
                new Vector3D(minX, origin.Y + offset, planeZ),
                new Vector3D(maxX, origin.Y + offset, planeZ),
                color,
                i == 0 ? 1.1f : 0.8f,
                samples);
            DrawProjectedLine(
                frame,
                origin,
                new Vector3D(origin.X + offset, minY, planeZ),
                new Vector3D(origin.X + offset, maxY, planeZ),
                color,
                i == 0 ? 1.1f : 0.8f,
                samples);
        }
    }

    /// <summary>Рисует мировой отрезок только теми участками, что попадают в область карты.</summary>
    private void DrawProjectedLine(
        in UniverseMapFrame frame,
        Vector3D origin,
        Vector3D from,
        Vector3D to,
        Color color,
        float width,
        int samples)
    {
        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        (double fx, double fy, double fz) = frame.Project(from, origin);
        var previous = new Vector2((float)fx, (float)fy);
        bool previousInside = bounds.HasPoint(previous);
        float alpha = (float)frame.DepthFactor(fz);
        Color faded = WithAlpha(color, color.A * Mathf.Clamp(alpha, 0.45f, 1.1f));
        for (int i = 1; i <= samples; i++)
        {
            double t = (double)i / samples;
            var point = new Vector3D(
                from.X + ((to.X - from.X) * t),
                from.Y + ((to.Y - from.Y) * t),
                from.Z + ((to.Z - from.Z) * t));
            (double x, double y, _) = frame.Project(point, origin);
            var current = new Vector2((float)x, (float)y);
            bool inside = bounds.HasPoint(current);
            if (previousInside && inside)
            {
                DrawLine(previous, current, faded, width);
            }

            previous = current;
            previousInside = inside;
        }
    }

    /// <summary>
    /// Вертикальные «ножки» от узлов к плоскости карты: главный признак объёма — видно,
    /// насколько звезда/галактика выше или ниже плоскости.
    /// </summary>
    private void DrawDepthStems(in UniverseMapFrame frame, Vector3D origin, MapPoint[] points)
    {
        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        for (int i = 0; i < points.Length; i++)
        {
            MapPoint point = points[i];
            Vector3D position = point.Node.PositionLy;
            double dz = position.Z - origin.Z;
            if (Math.Abs(dz) <= frame.VisibleRadiusLy * 0.02)
            {
                continue;
            }

            var nodePoint = new Vector2((float)point.X, (float)point.Y);
            (double bx, double by, _) = frame.Project(new Vector3D(position.X, position.Y, origin.Z), origin);
            var basePoint = new Vector2((float)bx, (float)by);
            if (!bounds.HasPoint(nodePoint) || !bounds.HasPoint(basePoint))
            {
                continue;
            }

            Color color = NodeColor(point.Node);
            float alpha = (float)UniverseMapDepthCue.AlphaScale(point.Depth, frame.VisibleRadiusLy) * 0.35f;
            DrawLine(basePoint, nodePoint, WithAlpha(color, alpha), 1f);
            DrawCircle(basePoint, 0.9f, WithAlpha(color, alpha * 0.8f));
        }
    }

    private void DrawEdges(MapPoint[] points, in UniverseMapFrame frame)
    {
        if (points.Length < 2)
        {
            return;
        }

        var index = new Dictionary<string, (double X, double Y, double Depth)>(StringComparer.Ordinal);
        for (int i = 0; i < points.Length; i++)
        {
            index[points[i].Node.Id] = (points[i].X, points[i].Y, points[i].Depth);
        }

        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        string? selectedId = _nav?.SelectedId;
        string? focusId = _nav?.FocusId;
        for (int i = 0; i < points.Length; i++)
        {
            MapPoint point = points[i];
            if (point.Node.ParentId is not { } parentId || !index.TryGetValue(parentId, out (double X, double Y, double Depth) parent))
            {
                continue;
            }

            var from = new Vector2((float)parent.X, (float)parent.Y);
            var to = new Vector2((float)point.X, (float)point.Y);
            if (!bounds.HasPoint(from) || !bounds.HasPoint(to))
            {
                continue;
            }

            bool highlight = string.Equals(point.Node.Id, selectedId, StringComparison.Ordinal)
                || string.Equals(point.Node.Id, focusId, StringComparison.Ordinal)
                || string.Equals(point.Node.ParentId, selectedId, StringComparison.Ordinal)
                || string.Equals(point.Node.ParentId, focusId, StringComparison.Ordinal);
            Color color = highlight ? EdgeHighlight : EdgeColor;
            if (!point.Known)
            {
                color = WithAlpha(color, color.A * 0.55f);
            }

            if (frame.IsPerspective)
            {
                // Ребро иерархии тоже живёт в объёме: у дальних оно бледнее.
                double midDepth = (point.Depth + parent.Depth) * 0.5;
                float cue = (float)UniverseMapDepthCue.AlphaScale(midDepth, frame.VisibleRadiusLy);
                color = WithAlpha(color, color.A * cue);
            }

            DrawLine(from, to, color, highlight ? 1.2f : 1f);
        }
    }

    private void DrawRouteLines(Font font, MapPoint[] points, in UniverseMapFrame frame)
    {
        if (!IsFilterEnabled(MapUxFilter.Routes) || _map is null || _nav is null)
        {
            return;
        }

        UniverseNode? selected = _nav.Selected;
        MapUxRouteResult? route;
        bool chain = _waypoints.Count > 0;
        if (chain)
        {
            EnsureChainRoute();
            route = _routeResult;
        }
        else
        {
            if (selected is null)
            {
                return;
            }

            EnsurePreviewRoute(selected);
            route = _previewRoute;
        }

        if (route is null || route.IsEmpty)
        {
            return;
        }

        Vector3D origin = _nav.ViewFocusPosition;
        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        Color color = chain
            ? (route.IsFeasible ? RoutePreparedColor : RouteDeniedColor)
            : RouteColor;
        float dashPhase = _animTime * 11f;

        int drawnLegs = 0;
        for (int s = 0; s < route.Steps.Count && drawnLegs < 64; s++)
        {
            MapUxRouteStep step = route.Steps[s];
            if (step.IsFeasible && step.Plan.Route is { } legRoute)
            {
                for (int l = 0; l < legRoute.Legs.Count && drawnLegs < 64; l++)
                {
                    UniverseRouteLeg leg = legRoute.Legs[l];
                    UniverseNode? fromNode = _map.GetNode(leg.FromId);
                    UniverseNode? toNode = _map.GetNode(leg.ToId);
                    if (fromNode is null || toNode is null)
                    {
                        continue;
                    }

                    (double fx, double fy, _) = frame.Project(fromNode.PositionLy, origin);
                    (double tx, double ty, _) = frame.Project(toNode.PositionLy, origin);
                    var from = new Vector2((float)fx, (float)fy);
                    var to = new Vector2((float)tx, (float)ty);
                    drawnLegs++;
                    if (!bounds.HasPoint(from) || !bounds.HasPoint(to))
                    {
                        continue;
                    }

                    DrawDashedLine(from, to, WithAlpha(color, 0.85f), chain ? 1.8f : 1.5f, 7f, 4f, dashPhase);
                    DrawCircle(to, 1.8f, WithAlpha(color, 0.85f));
                }
            }
            else
            {
                UniverseNode? fromNode = _map.GetNode(step.FromId);
                UniverseNode? toNode = _map.GetNode(step.ToId);
                if (fromNode is null || toNode is null)
                {
                    continue;
                }

                (double fx, double fy, _) = frame.Project(fromNode.PositionLy, origin);
                (double tx, double ty, _) = frame.Project(toNode.PositionLy, origin);
                var from = new Vector2((float)fx, (float)fy);
                var to = new Vector2((float)tx, (float)ty);
                if (bounds.HasPoint(from) && bounds.HasPoint(to))
                {
                    DrawDashedLine(from, to, RouteDeniedColor, 1.3f, 4f, 4f, dashPhase);
                }
            }
        }

        // Номера точек маршрута.
        for (int i = 0; i < _waypoints.Count; i++)
        {
            UniverseNode? node = _map.GetNode(_waypoints[i]);
            if (node is null)
            {
                continue;
            }

            (double x, double y, _) = frame.Project(node.PositionLy, origin);
            var center = new Vector2((float)x, (float)y);
            if (!bounds.HasPoint(center))
            {
                continue;
            }

            DrawCircle(center, 7.5f, ChipBackground);
            DrawArc(center, 7.5f, 0f, Mathf.Tau, 16, color, 1.4f);
            string label = (i + 1).ToString(CultureInfo.InvariantCulture);
            float width = Measure(font, label, HelpSmallFontSize);
            DrawString(
                font,
                new Vector2(center.X - (width * 0.5f), center.Y + 3.5f),
                label,
                HorizontalAlignment.Left,
                -1f,
                HelpSmallFontSize,
                color);
        }
    }

    private void DrawDashedLine(Vector2 from, Vector2 to, Color color, float width, float dash, float gap, float phase)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length < 0.01f)
        {
            return;
        }

        Vector2 dir = delta / length;
        float period = dash + gap;
        float startOffset = -((phase % period + period) % period);
        int guard = 0;
        for (float pos = startOffset; pos < length && guard < 64; pos += period, guard++)
        {
            float start = Mathf.Max(0f, pos);
            float end = Mathf.Min(length, pos + dash);
            if (end > start)
            {
                DrawLine(from + (dir * start), from + (dir * end), color, width);
            }
        }
    }

    private void DrawNodes(MapPoint[] points, in UniverseMapFrame frame)
    {
        if (_nav is null)
        {
            return;
        }

        var order = new List<int>(points.Length);
        for (int i = 0; i < points.Length; i++)
        {
            order.Add(i);
        }

        order.Sort((a, b) => points[b].Depth.CompareTo(points[a].Depth));

        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        float pulse = 0.5f + (0.5f * Mathf.Sin(_animTime * 4.2f));
        bool showBlackHoles = IsFilterEnabled(MapUxFilter.BlackHoles);
        bool showPulsars = IsFilterEnabled(MapUxFilter.Pulsars);
        bool showSettlements = IsFilterEnabled(MapUxFilter.Settlements);

        for (int k = 0; k < order.Count; k++)
        {
            MapPoint point = points[order[k]];
            UniverseNode node = point.Node;
            var center = new Vector2((float)point.X, (float)point.Y);
            if (!bounds.HasPoint(center))
            {
                continue;
            }

            float radius = (float)Math.Max(1.5, point.Radius);
            float depthAlpha = frame.IsPerspective
                ? (float)UniverseMapDepthCue.AlphaScale(point.Depth, frame.VisibleRadiusLy)
                : 1f;
            bool isSelected = string.Equals(node.Id, _nav.SelectedId, StringComparison.Ordinal);
            bool isFocus = string.Equals(node.Id, _nav.FocusId, StringComparison.Ordinal);
            bool isHover = string.Equals(node.Id, _hoverNodeId, StringComparison.Ordinal);
            bool isTarget = string.Equals(node.Id, _preparedTargetId, StringComparison.Ordinal);
            bool isHome = string.Equals(node.Id, _homeNodeId, StringComparison.Ordinal);
            MapUxBookmarkEntry? bookmark = MapUxBookmarks.Find(_preferences, node.Id);

            if (!point.Known)
            {
                Color fog = WithAlpha(FogColor, FogColor.A * depthAlpha);
                if (IsFilterEnabled(MapUxFilter.UnknownFog))
                {
                    DrawGlow(center, radius + 8f, fog, 3, 0.16f * depthAlpha);
                    DrawCircle(center, radius + 1.2f, WithAlpha(fog, 0.55f));
                    DrawArc(center, radius + 3.5f, 0f, Mathf.Tau, 14, WithAlpha(fog, 0.55f), 1f);
                }
                else
                {
                    DrawCircle(center, Mathf.Max(1.4f, radius * 0.7f), WithAlpha(fog, 0.5f));
                }
            }
            else
            {
                Color color = WithAlpha(NodeColor(node), depthAlpha);
                if (isSelected || isFocus || isHover)
                {
                    DrawGlow(center, radius + (isSelected ? 7f : 4f), color, 3, 0.18f);
                }

                DrawNodeMarker(node, center, radius, color);

                if (showBlackHoles && node.StarClass == SpectralClass.BlackHole)
                {
                    DrawArc(center, radius + 3f, 0f, Mathf.Tau, 16, BlackHoleColor, 1.4f);
                    DrawArc(center, radius + 5f, _animTime * 0.8f, (_animTime * 0.8f) + 2.2f, 10, WithAlpha(BlackHoleColor, 0.5f), 1f);
                }

                if (showPulsars && node.StarClass == SpectralClass.NeutronStar)
                {
                    float arm = radius + 2.5f;
                    DrawLine(center + new Vector2(-arm, 0f), center + new Vector2(arm, 0f), PulsarColor, 1f);
                    DrawLine(center + new Vector2(0f, -arm), center + new Vector2(0f, arm), PulsarColor, 1f);
                    float angle = _animTime * 2.1f;
                    var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius + 5f);
                    DrawLine(center, center + dir, WithAlpha(PulsarColor, 0.45f), 1f);
                }

                if (showSettlements && node.IsCatalogStar && GetSystemData(node) is { HasStation: true })
                {
                    var stationPoint = center + new Vector2(radius + 3f, -radius - 3f);
                    DrawRect(new Rect2(stationPoint.X - 2f, stationPoint.Y - 2f, 4f, 4f), MarkerOutline);
                    DrawRect(new Rect2(stationPoint.X - 1.4f, stationPoint.Y - 1.4f, 2.8f, 2.8f), StationColor);
                }
            }

            if (isHome)
            {
                DrawArc(center, radius + 4f, 0.6f, 2.5f, 10, WithAlpha(Accent, 0.75f), 1.2f);
            }

            if (bookmark is not null)
            {
                Color bookmarkColor = BookmarkColor(bookmark.Kind);
                var diamondCenter = center + new Vector2(radius + 5.5f, -radius - 5.5f);
                DrawDiamond(diamondCenter, 3.4f, MarkerOutline, 2.4f);
                DrawDiamond(diamondCenter, 3.4f, bookmarkColor, 1.4f);
                DrawCircle(diamondCenter, 1.1f, bookmarkColor);
            }

            VisitedPlace? visited = _showVisited && point.Known ? FindVisitedPlaceForNode(node.Id) : null;
            if (visited is not null)
            {
                var visitedCenter = center + new Vector2(-radius - 5.0f, radius + 5.0f);
                DrawCircle(visitedCenter, 2.4f, MarkerOutline);
                DrawCircle(visitedCenter, 1.6f, VisitedColor);
                if (string.Equals(_visitedLedger?.ReturnPinId, visited.Id, StringComparison.Ordinal))
                {
                    DrawArc(center, radius + 7.5f, 0f, Mathf.Tau, 20, ReturnPinColor, 1.4f);
                    DrawDiamond(visitedCenter, 3.8f, ReturnPinColor, 1.2f);
                }
            }

            if (isTarget)
            {
                DrawArc(center, radius + 5.5f, 0f, Mathf.Tau, 18, Green, 1.6f);
            }

            if (isHover && !isSelected)
            {
                DrawArc(center, radius + 2.8f, 0f, Mathf.Tau, 14, HoverColor, 1f);
            }

            if (isSelected)
            {
                DrawGlow(center, radius + 10f + (2f * pulse), SelectionColor, 3, 0.16f + (0.08f * pulse));
                DrawArc(center, radius + 8.5f + (2f * pulse), 0f, Mathf.Tau, 24, WithAlpha(SelectionColor, 0.35f + (0.2f * pulse)), 1f);
                DrawArc(center, radius + 5f, 0f, Mathf.Tau, 20, SelectionColor, 2f);
                DrawLine(center + new Vector2(-radius - 12f, 0f), center + new Vector2(-radius - 7f, 0f), SelectionColor, 1.6f);
                DrawLine(center + new Vector2(radius + 7f, 0f), center + new Vector2(radius + 12f, 0f), SelectionColor, 1.6f);
                DrawLine(center + new Vector2(0f, -radius - 12f), center + new Vector2(0f, -radius - 7f), SelectionColor, 1.6f);
                DrawLine(center + new Vector2(0f, radius + 7f), center + new Vector2(0f, radius + 12f), SelectionColor, 1.6f);
            }

            if (isFocus && !isSelected)
            {
                DrawArc(center, radius + 4f, 0f, Mathf.Tau, 18, Accent, 1.2f);
            }

            if (isFocus)
            {
                DrawLine(center + new Vector2(-radius - 7f, 0f), center + new Vector2(-radius - 3f, 0f), Accent, 1.4f);
                DrawLine(center + new Vector2(radius + 3f, 0f), center + new Vector2(radius + 7f, 0f), Accent, 1.4f);
                DrawLine(center + new Vector2(0f, -radius - 7f), center + new Vector2(0f, -radius - 3f), Accent, 1.4f);
                DrawLine(center + new Vector2(0f, radius + 3f), center + new Vector2(0f, radius + 7f), Accent, 1.4f);
            }
        }
    }

    private void DrawNodeMarker(UniverseNode node, Vector2 center, float radius, Color color)
    {
        (Color starColor, _) = PlanetVisuals.Star(node.StarClass ?? SpectralClass.G);
        switch (node.Kind)
        {
            case UniverseNodeKind.Universe:
                DrawCircle(center, radius + 1f, MarkerOutline);
                DrawCircle(center, radius, Green);
                DrawArc(center, radius + 4f, 0f, Mathf.Tau, 20, Green, 1f);
                DrawArc(center, radius + 7f, _animTime * 0.6f, (_animTime * 0.6f) + 1.2f, 8, WithAlpha(Green, 0.6f), 1.2f);
                break;
            case UniverseNodeKind.Cluster:
                DrawArc(center, radius, 0f, Mathf.Tau, 24, MarkerOutline, 3f);
                DrawArc(center, radius, 0f, Mathf.Tau, 24, color, 1.4f);
                DrawArc(center, radius + 3f, _animTime * 0.4f, (_animTime * 0.4f) + 1.6f, 10, WithAlpha(color, 0.35f), 1f);
                DrawCircle(center, 1.6f, color);
                break;
            case UniverseNodeKind.LocalGroup:
                DrawArc(center, radius, 0f, Mathf.Tau, 18, MarkerOutline, 2.6f);
                DrawArc(center, radius, 0f, Mathf.Tau, 18, color, 1.2f);
                DrawCircle(center, 1.3f, WithAlpha(color, 0.85f));
                break;
            case UniverseNodeKind.Galaxy:
                DrawCircle(center, radius + 1.2f, MarkerOutline);
                DrawCircle(center, radius, color);
                DrawArc(center, radius + 2.2f, 0f, Mathf.Tau, 16, WithAlpha(color, 0.55f), 1f);
                DrawArc(center, radius + 4.5f, _animTime * 0.3f, (_animTime * 0.3f) + 1.4f, 10, WithAlpha(color, 0.35f), 1f);
                break;
            default:
                DrawCircle(center, radius + 1f, MarkerOutline);
                DrawCircle(center, radius, starColor);
                if (radius >= 2.6f)
                {
                    DrawCircle(center + new Vector2(-radius * 0.25f, -radius * 0.25f), radius * 0.35f, WithAlpha(new Color(1f, 1f, 1f), 0.45f));
                }

                break;
        }
    }

    private void DrawLabels(Font font, MapPoint[] points)
    {
        if (_nav is null || !IsFilterEnabled(MapUxFilter.Labels))
        {
            return;
        }

        Rect2 clip = MapRect.Grow(-MapInnerInset);
        var requests = new List<MapUxLabelRequest>(Math.Min(points.Length, 64));
        for (int i = 0; i < points.Length; i++)
        {
            MapPoint point = points[i];
            if (!clip.HasPoint(new Vector2((float)point.X, (float)point.Y)))
            {
                continue;
            }

            UniverseNode node = point.Node;
            string text = point.Known ? node.Name : "???";
            int priority = MapUxLabels.BasePriority(node.Kind);
            if (string.Equals(node.Id, _nav.SelectedId, StringComparison.Ordinal))
            {
                priority = Math.Max(priority, 100);
            }

            if (string.Equals(node.Id, _nav.FocusId, StringComparison.Ordinal))
            {
                priority = Math.Max(priority, 90);
            }

            if (string.Equals(node.Id, _hoverNodeId, StringComparison.Ordinal))
            {
                priority = Math.Max(priority, 80);
            }

            if (string.Equals(node.Id, _preparedTargetId, StringComparison.Ordinal))
            {
                priority = Math.Max(priority, 70);
            }

            if (string.Equals(node.Id, _homeNodeId, StringComparison.Ordinal))
            {
                priority = Math.Max(priority, 65);
            }

            if (MapUxBookmarks.Find(_preferences, node.Id) is not null)
            {
                priority = Math.Max(priority, 60);
            }

            if (!point.Known)
            {
                priority -= 10;
            }

            float width = Measure(font, text, ChipFontSize) + 8f;
            requests.Add(new MapUxLabelRequest(
                node.Id,
                point.X,
                point.Y,
                Math.Max(1.5, point.Radius),
                width,
                12f,
                priority));
        }

        var bounds = new MapUxRect(clip.Position.X, clip.Position.Y, clip.Size.X, clip.Size.Y);
        int maxLabels = Math.Min(MaxLabelCount, MapUxLabels.MaxLabelsForLevel(_nav.Level));
        IReadOnlyList<MapUxLabelPlacement> placements = MapUxLabels.Place(requests, bounds, maxLabels);
        for (int i = 0; i < placements.Count; i++)
        {
            MapUxLabelPlacement placement = placements[i];
            UniverseNode? node = _map?.GetNode(placement.NodeId);
            bool known = IsKnownNode(node);
            bool selected = string.Equals(placement.NodeId, _nav.SelectedId, StringComparison.Ordinal);
            bool focus = string.Equals(placement.NodeId, _nav.FocusId, StringComparison.Ordinal);
            bool hover = string.Equals(placement.NodeId, _hoverNodeId, StringComparison.Ordinal);
            MapUxBookmarkEntry? bookmark = MapUxBookmarks.Find(_preferences, placement.NodeId);
            Color color = selected
                ? SelectionColor
                : focus ? Accent
                : hover ? HoverColor
                : bookmark is not null ? BookmarkColor(bookmark.Kind)
                : !known ? FogColor
                : TextMain;
            var rect = new Rect2((float)placement.X, (float)placement.Y, (float)placement.Width, (float)placement.Height);
            DrawRect(rect, LabelBackdrop);
            if (selected || focus || hover)
            {
                DrawRect(rect, WithAlpha(color, 0.45f), false, 1f);
            }

            string text = known ? node?.Name ?? placement.NodeId : "???";
            DrawString(
                font,
                new Vector2((float)placement.X + 4f, (float)placement.Y + 10f),
                FitText(font, text, (float)placement.Width - 8f, ChipFontSize),
                HorizontalAlignment.Left,
                -1f,
                ChipFontSize,
                color);
        }
    }

    private void DrawMiniMap(Font font, MapPoint[] points, in UniverseMapFrame frame)
    {
        if (_nav is null || _map is null)
        {
            return;
        }

        DrawRect(MiniMapRect, ChipBackground);
        DrawRect(MiniMapRect, WithAlpha(Accent, 0.4f), false, 1f);
        DrawString(
            font,
            new Vector2(MiniMapRect.Position.X + 4f, MiniMapRect.Position.Y + 11f),
            "ОБЗОР",
            HorizontalAlignment.Left,
            -1f,
            HelpSmallFontSize,
            TextDim);

        var source = new MapUxRect(MapLeft, MapTop, MapSize, MapSize);
        var destination = new MapUxRect(
            MiniMapRect.Position.X + 4f,
            MiniMapRect.Position.Y + 15f,
            MiniMapRect.Size.X - 8f,
            MiniMapRect.Size.Y - 19f);
        Rect2 mapBounds = MapRect.Grow(-MapInnerInset);
        for (int i = 0; i < points.Length; i++)
        {
            MapPoint point = points[i];
            if (!mapBounds.HasPoint(new Vector2((float)point.X, (float)point.Y)))
            {
                continue;
            }

            (double x, double y) = MapUxMiniMap.Project(point.X, point.Y, source, destination);
            bool selected = string.Equals(point.Node.Id, _nav.SelectedId, StringComparison.Ordinal);
            bool focus = string.Equals(point.Node.Id, _nav.FocusId, StringComparison.Ordinal);
            float radius = selected ? 2.4f : focus ? 2f : point.Node.Kind == UniverseNodeKind.Galaxy ? 1.4f : 0.9f;
            Color color = selected ? SelectionColor
                : focus ? Accent
                : !point.Known ? WithAlpha(FogColor, 0.6f)
                : NodeColor(point.Node);
            DrawCircle(new Vector2((float)x, (float)y), radius, WithAlpha(color, point.Known ? 0.9f : 0.55f));
        }

        DrawLine(
            new Vector2((float)destination.X + ((float)destination.Width * 0.5f), (float)destination.Y),
            new Vector2((float)destination.X + ((float)destination.Width * 0.5f), (float)destination.Bottom),
            WithAlpha(Accent, 0.25f),
            1f);
        DrawLine(
            new Vector2((float)destination.X, (float)destination.Y + ((float)destination.Height * 0.5f)),
            new Vector2((float)destination.Right, (float)destination.Y + ((float)destination.Height * 0.5f)),
            WithAlpha(Accent, 0.25f),
            1f);

        if (_homeNode is not null)
        {
            (double hx, double hy, _) = frame.Project(_homeNode.PositionLy, _nav.ViewFocusPosition);
            string glyph = MapUxCompass.DirectionGlyph(hx - MapCenter.X, hy - MapCenter.Y);
            DrawString(
                font,
                new Vector2(MiniMapRect.End.X - 13f, MiniMapRect.Position.Y + 11f),
                glyph,
                HorizontalAlignment.Left,
                -1f,
                HelpSmallFontSize,
                Accent);
        }
    }

    private void DrawMapChips(Font font, in UniverseMapFrame frame)
    {
        if (_nav is null)
        {
            return;
        }

        float maxChipWidth = ZoomInButtonRect.Position.X - ChipGap - SelectedChipLeft - (2 * ChipPaddingX);
        UniverseNode? selected = _nav.Selected;
        string? selectedName = selected is null ? null : IsKnownNode(selected) ? selected.Name : "???";
        MapUxBookmarkEntry? selectedBookmark = selected is null ? null : MapUxBookmarks.Find(_preferences, selected.Id);
        string selectedText = selectedName is null
            ? NoSelectionText
            : "выбрано: " + selectedName + (selectedBookmark is not null ? " " + MapUxText.BookmarkKindGlyph(selectedBookmark.Kind) : string.Empty);
        selectedText = FitText(font, selectedText, Mathf.Max(60f, maxChipWidth), ChipFontSize);
        int chipWidth = Mathf.CeilToInt(Measure(font, selectedText, ChipFontSize)) + (2 * ChipPaddingX);
        var selectedChip = new Rect2(SelectedChipLeft, SelectedChipTop, chipWidth, ChipHeight);
        DrawRect(selectedChip, ChipBackground);
        DrawRect(selectedChip, WithAlpha(SelectionColor, 0.7f), false, 1f);
        DrawString(
            font,
            new Vector2(selectedChip.Position.X + ChipPaddingX, selectedChip.Position.Y + ChipBaselineOffset),
            selectedText,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            SelectionColor);

        int chipRow = 1;

        if (_hoverNodeId is { } hoverId && FindTargetStatus(hoverId) is { } hoverStatus)
        {
            string hoverText = "цель: " + UniverseMapText.Status(hoverStatus);
            DrawChipBelow(font, hoverText, chipRow, maxChipWidth, hoverStatus.IsReachable ? ReachableColor : UnreachableColor);
            chipRow++;
        }

        MapUxRouteResult? route;
        if (_waypoints.Count > 0)
        {
            EnsureChainRoute();
            route = _routeResult;
        }
        else if (selected is not null)
        {
            EnsurePreviewRoute(selected);
            route = _previewRoute;
        }
        else
        {
            route = null;
        }

        if (route is not null && !route.IsEmpty)
        {
            string routeText;
            Color routeChipColor;
            if (route.IsFeasible)
            {
                routeText = (_waypoints.Count > 0 ? "маршрут: " : "цель: ✓ ")
                    + (_waypoints.Count > 0 ? _waypoints.Count.ToString(CultureInfo.InvariantCulture) + " точк. · " : string.Empty)
                    + UniverseMapText.Distance(route.DistanceLy) + " · " + UniverseMapText.Eta(route.EtaSeconds);
                routeChipColor = _waypoints.Count > 0 ? RoutePreparedColor : ReachableColor;
            }
            else
            {
                routeText = "маршрут: × " + (route.FailedStepIndex >= 0
                    ? "участок " + (route.FailedStepIndex + 1).ToString(CultureInfo.InvariantCulture) + " · "
                    : string.Empty) + UniverseMapText.Denial(route.DenialReason);
                routeChipColor = ErrorColor;
            }

            DrawChipBelow(font, routeText, chipRow, maxChipWidth, routeChipColor);
        }

        DrawMapButton(font, ZoomInButtonRect, "+");
        DrawMapButton(font, ZoomOutButtonRect, "−");
        DrawMapButton(font, LayersButtonRect, "≡", LayerMode);
        DrawMapButton(font, HelpButtonRect, "?", HelpMode);
        DrawMapButton(font, CenterButtonRect, "◎");
        DrawMapButton(font, BackButtonRect, "<");
        DrawMapButton(font, VisitedButtonRect, "I");

        (string scaleText, int barPixels) = LayoutScaleBar(font);
        int scaleChipWidth = ChipPaddingX + barPixels + ChipGap + Mathf.CeilToInt(Measure(font, scaleText, ChipFontSize)) + ChipPaddingX;
        int scaleLeft = MapLeft + MapSize - MapChipMargin - scaleChipWidth;
        var scaleChip = new Rect2(scaleLeft, BottomChipTop, scaleChipWidth, ChipHeight);
        DrawRect(scaleChip, ChipBackground);
        DrawRect(scaleChip, WithAlpha(Accent, 0.45f), false, 1f);
        int barStartX = (int)scaleChip.Position.X + ChipPaddingX;
        int barEndX = barStartX + barPixels;
        int barY = BottomChipTop + (ChipHeight / 2) + 2;
        DrawLine(new Vector2(barStartX, barY), new Vector2(barEndX, barY), ScaleBarColor, 2f);
        DrawLine(new Vector2(barStartX, barY - 4), new Vector2(barStartX, barY + 4), ScaleBarColor, 2f);
        DrawLine(new Vector2(barEndX, barY - 4), new Vector2(barEndX, barY + 4), ScaleBarColor, 2f);
        DrawString(
            font,
            new Vector2(barEndX + ChipGap, scaleChip.Position.Y + ChipBaselineOffset),
            scaleText,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            TextMain);

        float legendMaxWidth = scaleChip.Position.X - ChipGap - SelectedChipLeft - (2 * ChipPaddingX);
        string legend = FitText(font, LegendText, Mathf.Max(60f, legendMaxWidth), ChipFontSize);
        int legendWidth = Mathf.CeilToInt(Measure(font, legend, ChipFontSize)) + (2 * ChipPaddingX);
        var legendChip = new Rect2(SelectedChipLeft, BottomChipTop, legendWidth, ChipHeight);
        DrawRect(legendChip, ChipBackground);
        DrawRect(legendChip, WithAlpha(Accent, 0.45f), false, 1f);
        DrawString(
            font,
            new Vector2(legendChip.Position.X + ChipPaddingX, legendChip.Position.Y + ChipBaselineOffset),
            legend,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            TextMain);
    }

    private void DrawChipBelow(Font font, string text, int row, float maxWidth, Color color)
    {
        string fitted = FitText(font, text, Mathf.Max(80f, maxWidth), ChipFontSize);
        int width = Mathf.CeilToInt(Measure(font, fitted, ChipFontSize)) + (2 * ChipPaddingX);
        int top = SelectedChipTop + (row * (ChipHeight + 3));
        var rect = new Rect2(SelectedChipLeft, top, width, ChipHeight);
        DrawRect(rect, ChipBackground);
        DrawRect(rect, color, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X + ChipPaddingX, rect.Position.Y + ChipBaselineOffset),
            fitted,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            color);
    }

    private void DrawMapButton(Font font, Rect2 rect, string label, bool active = false)
    {
        // Наведение считается по позиции указателя, снятой в _Input: GetLocalMousePosition()
        // возвращает мусор, когда мышь захвачена или окно без фокуса.
        bool hover = rect.HasPoint(_pointer);
        DrawRect(rect, active ? LayerSelectedBackground : hover ? ButtonHoverBackground : ButtonBackground);
        DrawRect(rect, active ? SelectionColor : hover ? Accent : WithAlpha(Accent, 0.5f), false, active ? 1.5f : 1f);
        float width = Measure(font, label, 12);
        DrawString(
            font,
            new Vector2(rect.Position.X + ((rect.Size.X - width) * 0.5f), rect.Position.Y + 15f),
            label,
            HorizontalAlignment.Left,
            -1f,
            12,
            active || hover ? HoverColor : TextMain);
    }

    private (string Text, int BarPixels) LayoutScaleBar(Font font)
    {
        if (_nav is null)
        {
            return ("—", 8);
        }

        double radius = Math.Max(_viewRadius, UniverseMapFrame.MinVisibleRadiusLy);
        double pixelsPerLy = (MapSize * 0.5) / radius;
        double units = ZoomScaleBarTargetPx / Math.Max(pixelsPerLy, 1e-12);
        double nice = NiceScaleValue(units);
        int pixels = (int)Math.Round(Math.Clamp(nice * pixelsPerLy, ZoomScaleBarMinPx, ZoomScaleBarMaxPx));
        return (UniverseMapText.Distance(nice), Mathf.Max(pixels, 4));
    }

    private static double NiceScaleValue(double raw)
    {
        if (!(raw > 0.0) || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 1.0;
        }

        double exponent = Math.Floor(Math.Log10(raw));
        double power = Math.Pow(10.0, exponent);
        double fraction = raw / power;
        double niceFraction = fraction < 1.5 ? 1.0 : fraction < 3.5 ? 2.0 : fraction < 7.5 ? 5.0 : 10.0;
        return niceFraction * power;
    }

    // ---------------------------------------------------------------------
    // Информационная колонка (карточка объекта + маршрут + цели)
    // ---------------------------------------------------------------------

    private void DrawInfo(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        DrawRect(InfoRect, InfoBackground);
        DrawRect(InfoRect, InfoBorder, false, 1f);

        float x = InfoLeft + InfoPaddingX;
        float y = InfoFirstBaseline;
        bool hasTarget = HasFlightTarget();
        float bottom = InfoTop + InfoHeight - InfoBottomMargin;
        if (hasTarget)
        {
            bottom = InfoTop + InfoHeight - (_creativeMode ? 52 : 30);
        }

        if (_selectedAttractorOrdinal > 0 && _attractors is not null
            && _attractors.FindByOrdinal(_selectedAttractorOrdinal) is { } attractor)
        {
            DrawAttractorInfo(font, attractor, x, y, bottom);
            return;
        }

        UniverseNode? selected = _nav.Selected;

        if (selected is null)
        {
            DrawString(font, new Vector2(x, y), "ОБЪЕКТ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
            y += HeaderStep;
            DrawSectionLine(font, ref y, bottom, new MapUxCardLine("выбрано", "—", MapUxCardTone.Dim));
            DrawSectionLine(font, ref y, bottom, new MapUxCardLine("подсказка", "кликните маркер или нажмите /", MapUxCardTone.Dim));
            DrawSectionLine(font, ref y, bottom, new MapUxCardLine("поиск", "имя, id или тип (звезда:)", MapUxCardTone.Dim));
            y += BlockGap;
            DrawTargetsBlock(font, x, ref y, bottom);
            return;
        }

        MapUxRouteResult? routeForCard;
        if (_waypoints.Count > 0)
        {
            EnsureChainRoute();
            routeForCard = _routeResult;
        }
        else
        {
            EnsurePreviewRoute(selected);
            routeForCard = _previewRoute;
        }

        MapUxCard card = MapUxCardBuilder.Build(BuildCardInput(selected, routeForCard));
        DrawString(
            font,
            new Vector2(x, y),
            FitText(font, card.Title, InfoContentWidth, BodyFontSize),
            HorizontalAlignment.Left,
            -1f,
            BodyFontSize,
            card.IsKnown ? SelectionColor : FogColor);
        y += LineStep;

        for (int s = 0; s < card.Sections.Count && y + HeaderStep <= bottom; s++)
        {
            MapUxCardSection section = card.Sections[s];
            DrawString(font, new Vector2(x, y), section.Title, HorizontalAlignment.Left, -1f, SectionFontSize, Green);
            y += HeaderStep;
            int cap = section.Title switch
            {
                "ОБЪЕКТ" => 6,
                "СИСТЕМА" => 3,
                "МАРШРУТ" => 3,
                _ => 3,
            };
            int shown = Math.Min(cap, section.Lines.Count);
            for (int i = 0; i < shown; i++)
            {
                if (y > bottom)
                {
                    return;
                }

                DrawSectionLine(font, ref y, bottom, section.Lines[i]);
            }

            y += BlockGap;
        }

        DrawFlightPlanBlock(font, x, ref y, bottom);
        if (HasFlightTarget())
        {
            DrawFlightButtons(font);
        }

        if (y + HeaderStep <= bottom)
        {
            DrawTargetsBlock(font, x, ref y, bottom);
        }
    }

    private void DrawAttractorInfo(Font font, AttractorNode node, float x, float y, float bottom)
    {
        MapUxCard card = AttractorCardBuilder.Build(node, _attractorState, _creativeMode);
        DrawString(
            font,
            new Vector2(x, y),
            FitText(font, card.Title, InfoContentWidth, BodyFontSize),
            HorizontalAlignment.Left,
            -1f,
            BodyFontSize,
            SelectionColor);
        y += LineStep;
        for (int s = 0; s < card.Sections.Count && y + HeaderStep <= bottom; s++)
        {
            MapUxCardSection section = card.Sections[s];
            Color titleColor = section.Title == "КРЕАТИВ-ХАОС" ? Yellow : Green;
            DrawString(font, new Vector2(x, y), section.Title, HorizontalAlignment.Left, -1f, SectionFontSize, titleColor);
            y += HeaderStep;
            int cap = section.Title switch
            {
                "АТТРАКТОР" => 6,
                "ДОСТУП" => 4,
                "АНОМАЛИИ" => 3,
                "КРЕАТИВ-ХАОС" => 3,
                "РЕКОРДЫ" => 2,
                "НАГРАДЫ" => 2,
                _ => 3,
            };
            int shown = Math.Min(cap, section.Lines.Count);
            for (int i = 0; i < shown; i++)
            {
                if (y > bottom)
                {
                    return;
                }

                DrawSectionLine(font, ref y, bottom, section.Lines[i]);
            }

            y += BlockGap;
        }

        DrawFlightPlanBlock(font, x, ref y, bottom);
        DrawFlightButtons(font);
    }

    private void DrawFlightPlanBlock(Font font, float x, ref float y, float bottom)
    {
        if (y + HeaderStep > bottom)
        {
            return;
        }

        DrawString(font, new Vector2(x, y), "ПОЛЁТ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        y += HeaderStep;
        TravelPlan? plan = EnsureFlightPlan(_creativeMode);
        if (plan is null)
        {
            if (y <= bottom)
            {
                DrawString(font, new Vector2(x, y), "выберите цель или Аттрактор", HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            }

            return;
        }

        Color summaryColor = plan.IsFeasible ? ReachableColor : ErrorColor;
        if (y <= bottom)
        {
            DrawString(font, new Vector2(x, y), FitText(font, NavigationText.PlanSummary(plan), InfoContentWidth, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, summaryColor);
            y += LineStep;
        }

        if (_travelProgress is not null && y <= bottom)
        {
            string techLine = "технология: " + UniverseRouteRules.DescribeTech(_tech);
            if (_unlockStatus is not null)
            {
                techLine += " · " + _unlockStatus.Message;
            }

            DrawString(font, new Vector2(x, y), FitText(font, techLine, InfoContentWidth, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, Yellow);
            y += LineStep;
        }

        if (plan.IsFeasible && plan.Steps.Count > 0 && y <= bottom)
        {
            TravelStep step = plan.Steps[0];
            string stepLine = "шаг 1/" + plan.Steps.Count.ToString(CultureInfo.InvariantCulture) + ": " + step.Title;
            DrawString(font, new Vector2(x, y), FitText(font, stepLine, InfoContentWidth, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, TextMain);
            y += LineStep;
        }
        else if (!plan.IsFeasible && plan.DenialHint.Length > 0 && y <= bottom)
        {
            DrawString(font, new Vector2(x, y), FitText(font, plan.DenialHint, InfoContentWidth, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, Yellow);
            y += LineStep;
        }

        if (plan.IsFeasible && plan.IsCreative && plan.HasArrivalSystem && y <= bottom)
        {
            string arrival = "прибытие: " + plan.ArrivalGalaxyIndex.ToString(CultureInfo.InvariantCulture)
                + ":" + plan.ArrivalSystemIndex.ToString(CultureInfo.InvariantCulture)
                + (string.IsNullOrWhiteSpace(plan.ArrivalSystemName) ? string.Empty : " «" + plan.ArrivalSystemName + "»")
                + " · " + CreativeTransitionKindText(plan.TransitionKind);
            DrawString(font, new Vector2(x, y), FitText(font, arrival, InfoContentWidth, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, Yellow);
            y += LineStep;
        }

        if (_creativeMode && y <= bottom)
        {
            string creativeLine = plan.IsReposition
                ? "КРЕАТИВ: вы уже здесь — свободная перестановка"
                : "КРЕАТИВ: бесплатно и мгновенно";
            DrawString(font, new Vector2(x, y), FitText(font, creativeLine, InfoContentWidth, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, Yellow);
            y += LineStep;
        }

        y += BlockGap;
    }

    private void DrawFlightButtons(Font font)
    {
        TravelPlan? plan = EnsureFlightPlan(_creativeMode);
        bool enabled = NavigationActionRules.CanTravel(_flightTarget, plan);
        Color labelColor = enabled ? ReachableColor : TextDisabledColor;
        Rect2 fly = FlyButtonRect();
        DrawRect(fly, enabled ? new Color(0.02f, 0.11f, 0.08f, 0.96f) : new Color(0.03f, 0.04f, 0.05f, 0.9f));
        DrawRect(fly, labelColor, false, 1.2f);
        DrawString(
            font,
            new Vector2(fly.Position.X + 4f, fly.Position.Y + 14f),
            FitText(font, NavigationActionRules.ActionLabel(plan), fly.Size.X - 8f, BodyFontSize),
            HorizontalAlignment.Center,
            fly.Size.X - 8f,
            BodyFontSize,
            labelColor);
        if (!_creativeMode)
        {
            return;
        }

        bool creativeEnabled = NavigationActionRules.CanTravelCreative(_flightTarget, plan, _creativeMode);
        Color creativeColor = creativeEnabled ? Yellow : TextDisabledColor;
        Rect2 creative = CreativeButtonRect;
        DrawRect(creative, creativeEnabled ? new Color(0.12f, 0.09f, 0.02f, 0.96f) : new Color(0.03f, 0.04f, 0.05f, 0.9f));
        DrawRect(creative, creativeColor, false, 1.2f);
        DrawString(
            font,
            new Vector2(creative.Position.X + 4f, creative.Position.Y + 14f),
            FitText(font, "КРЕАТИВ: К ЦЕЛИ (бесплатно)", creative.Size.X - 8f, BodyFontSize),
            HorizontalAlignment.Center,
            creative.Size.X - 8f,
            BodyFontSize,
            creativeColor);
    }

    private MapUxCardInput BuildCardInput(UniverseNode selected, MapUxRouteResult? route)
    {
        bool known = IsKnownNode(selected);
        string breadcrumb = known && _map is not null
            ? MapUxLevels.FormatBreadcrumbs(MapUxLevels.Breadcrumbs(_map, selected))
            : string.Empty;
        double distanceToFocus = selected.DistanceTo(_nav?.ViewFocusPosition ?? Vector3D.Zero);
        double distanceToHome = _homeNode is not null ? selected.DistanceTo(_homeNode) : distanceToFocus;
        bool isHome = string.Equals(selected.Id, _homeNodeId, StringComparison.Ordinal);
        MapUxBookmarkEntry? bookmark = MapUxBookmarks.Find(_preferences, selected.Id);
        StarSystemData? system = selected.Kind == UniverseNodeKind.Star ? GetSystemData(selected) : null;
        GalaxyData? galaxy = selected.Kind == UniverseNodeKind.Galaxy ? GetGalaxyData(selected.GalaxyIndex) : null;
        return new MapUxCardInput
        {
            Node = selected,
            DistanceToFocusLy = distanceToFocus,
            DistanceToHomeLy = distanceToHome,
            IsHome = isHome,
            IsKnown = known,
            Breadcrumb = breadcrumb,
            Bookmark = bookmark,
            System = system,
            Galaxy = galaxy,
            Route = route,
            MultiStar = known && system is not null ? GetMultiStarCard(selected, system) : null,
        };
    }

    private void DrawSectionLine(Font font, ref float y, float bottom, MapUxCardLine line)
    {
        if (y > bottom)
        {
            return;
        }

        string text = line.Label.Length > 0 ? line.Label + ": " + line.Value : line.Value;
        float x = InfoLeft + InfoPaddingX;
        string fitted = FitText(font, text, InfoContentWidth, BodyFontSize);
        DrawString(
            font,
            new Vector2(x, y),
            fitted,
            HorizontalAlignment.Left,
            -1f,
            BodyFontSize,
            ToneColor(line.Tone));
        y += LineStep;
    }

    private void DrawTargetsBlock(Font font, float x, ref float y, float bottom)
    {
        if (y + HeaderStep > bottom || _map is null || _homeNodeId is null)
        {
            return;
        }

        DrawString(font, new Vector2(x, y), "ЦЕЛИ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        y += HeaderStep;
        EnsureTargets();
        if (_targets.Count == 0)
        {
            if (y <= bottom)
            {
                DrawString(font, new Vector2(x, y), "нет доступных целей", HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            }

            return;
        }

        for (int i = 0; i < _targets.Count; i++)
        {
            if (y > bottom)
            {
                break;
            }

            UniverseDestinationStatus status = _targets[i];
            bool isSelected = string.Equals(status.NodeId, _nav?.SelectedId, StringComparison.Ordinal);
            string text = FitText(font, UniverseMapText.TargetLine(status), InfoContentWidth, BodyFontSize);
            DrawString(
                font,
                new Vector2(x, y),
                text,
                HorizontalAlignment.Left,
                -1f,
                BodyFontSize,
                isSelected ? SelectionColor : status.IsReachable ? ReachableColor : UnreachableColor);
            y += LineStep;
        }
    }

    private static Color ToneColor(MapUxCardTone tone) => tone switch
    {
        MapUxCardTone.Dim => TextDim,
        MapUxCardTone.Accent => Accent,
        MapUxCardTone.Good => ReachableColor,
        MapUxCardTone.Warning => Yellow,
        MapUxCardTone.Danger => ErrorColor,
        MapUxCardTone.Selection => SelectionColor,
        _ => TextMain,
    };

    // ---------------------------------------------------------------------
    // Футер, поиск, слои, справка
    // ---------------------------------------------------------------------

    private void DrawFooter(Font font)
    {
        DrawLine(
            new Vector2(HeaderLeft, FooterSeparatorY),
            new Vector2(HeaderRight, FooterSeparatorY),
            FooterLine,
            1f);

        bool gamepad = Controls.LastDevice != InputDeviceKind.KeyboardMouse;
        MapUxHintContext context = HelpMode
            ? MapUxHintContext.Help
            : LayerMode
                ? MapUxHintContext.Layers
                : SearchMode ? MapUxHintContext.Search : MapUxHintContext.Map;
        (string First, string Second) hints = MapUxHints.Footer(context, gamepad);
        string first = hints.First;
        string second = hints.Second;
        if (gamepad)
        {
            first = Controls.Format(first);
            second = Controls.Format(second);
        }

        float width = HeaderRight - HeaderLeft;
        DrawString(
            font,
            new Vector2(HeaderLeft, FooterHintBaseline),
            FitText(font, first, width, FooterFontSize),
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            TextDim);

        if (_statusText.Length > 0)
        {
            DrawString(
                font,
                new Vector2(HeaderLeft, FooterStatusBaseline),
                FitText(font, _statusText, width, FooterFontSize),
                HorizontalAlignment.Left,
                -1f,
                FooterFontSize,
                _statusColor);
            return;
        }

        DrawString(
            font,
            new Vector2(HeaderLeft, FooterStatusBaseline),
            FitText(font, second, width, FooterFontSize),
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            TextDim);
    }

    private void DrawSearchOverlay(Font font)
    {
        int rows = _searchResults.Count + _attractorResults.Count;
        int visibleRows = Math.Max(1, rows);
        int height = 26 + (visibleRows * 15) + 16;
        var rect = new Rect2(MapLeft + 6, MapTop + 6, 306, height);
        DrawRect(rect, LayerPanelBackground);
        DrawRect(rect, WithAlpha(Yellow, 0.75f), false, 1f);

        float x = rect.Position.X + 8f;
        float y = rect.Position.Y + 16f;
        string header = _searchBuffer.Length == 0
            ? "ПОИСК · имя, id или тип"
            : "ПОИСК · «" + _searchBuffer + "»";
        DrawString(font, new Vector2(x, y), FitText(font, header, rect.Size.X - 16f, ChipFontSize), HorizontalAlignment.Left, -1f, ChipFontSize, Yellow);
        y += 4f;

        if (rows == 0)
        {
            DrawString(
                font,
                new Vector2(x, y + 13f),
                FitText(font, MapUxSearch.EmptyHint(_searchBuffer), rect.Size.X - 16f, HelpSmallFontSize),
                HorizontalAlignment.Left,
                -1f,
                HelpSmallFontSize,
                TextDim);
        }
        else
        {
            for (int i = 0; i < rows; i++)
            {
                bool active = i == _searchIndex;
                float rowY = y + (i * 15f) + 10f;
                if (active)
                {
                    DrawRect(new Rect2(rect.Position.X + 4f, rowY - 10f, rect.Size.X - 8f, 14f), LayerSelectedBackground);
                }

                string glyph;
                string name;
                string right;
                Color rowColor;
                if (i < _searchResults.Count)
                {
                    MapUxSearchResult result = _searchResults[i];
                    glyph = MapUxText.NodeKindGlyph(result.Node.Kind);
                    name = IsKnownNode(result.Node) ? result.Node.Name : "???";
                    right = UniverseMapText.Level(result.Node.Level);
                    rowColor = active ? SelectionColor : TextMain;
                }
                else
                {
                    AttractorNode attractor = _attractorResults[i - _searchResults.Count].Node;
                    glyph = "⊘";
                    name = "−" + attractor.Index.Ordinal.ToString(CultureInfo.InvariantCulture) + " " + attractor.Name;
                    right = "АТТРАКТОР · ХАРДКОР";
                    rowColor = active ? SelectionColor : ErrorColor;
                }

                float rightWidth = Measure(font, right, HelpSmallFontSize);
                string leftText = FitText(font, glyph + " " + name, rect.Size.X - 30f - rightWidth, ChipFontSize);
                DrawString(
                    font,
                    new Vector2(x, rowY),
                    leftText,
                    HorizontalAlignment.Left,
                    -1f,
                    ChipFontSize,
                    rowColor);
                DrawString(
                    font,
                    new Vector2(rect.End.X - 8f - rightWidth, rowY),
                    right,
                    HorizontalAlignment.Left,
                    -1f,
                    HelpSmallFontSize,
                    i < _searchResults.Count ? TextDim : ErrorColor);
            }
        }

        DrawString(
            font,
            new Vector2(x, rect.End.Y - 5f),
            "↑↓ выбор · Enter прыжок · Esc отмена",
            HorizontalAlignment.Left,
            -1f,
            HelpSmallFontSize,
            TextDim);
    }

    private void DrawLayerPanel(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        int rows = LayerRowCount;
        float height = LayerPanelTitleHeight + (rows * LayerPanelRowHeight) + (LayerPanelPadding * 2);
        var rect = new Rect2(LayerPanelLeft, LayerPanelTop, LayerPanelWidth, height);
        DrawRect(rect, LayerPanelBackground);
        DrawRect(rect, WithAlpha(Accent, 0.7f), false, 1f);

        float x = rect.Position.X + LayerPanelPadding;
        float y = rect.Position.Y + LayerPanelPadding + 13f;
        DrawString(font, new Vector2(x, y), "СЛОИ И ФИЛЬТРЫ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        string counter = MapUxFilters.CountEnabled(_filters).ToString(CultureInfo.InvariantCulture) + " вкл";
        DrawString(
            font,
            new Vector2(rect.End.X - LayerPanelPadding - Measure(font, counter, FooterFontSize), y),
            counter,
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            TextDim);
        y += LayerPanelTitleHeight - 8f;

        for (int i = 0; i < rows; i++)
        {
            MapUxFilterInfo info = LayerInfoAt(i);
            bool enabled = info.HasData && MapUxFilters.IsEnabled(_filters, info.Filter);
            bool attractorRow = info.Filter == MapUxFilter.Attractors;
            var row = new Rect2(x - 4f, y - 12f, rect.Size.X - (2 * LayerPanelPadding) + 8f, LayerPanelRowHeight - 2f);
            if (i == _layerCursor)
            {
                DrawRect(row, LayerSelectedBackground);
                DrawRect(row, Accent, false, 1f);
            }

            string mark = info.HasData ? (enabled ? "[x]" : "[ ]") : "[–]";
            string hotkey = i < MapUxFilters.Catalog.Count ? (i + 1).ToString(CultureInfo.InvariantCulture) : "G";
            Color labelColor = info.HasData
                ? (attractorRow ? (enabled ? ErrorColor : Yellow) : enabled ? TextMain : TextDim)
                : TextDisabledColor;
            DrawString(
                font,
                new Vector2(x, y),
                mark + " " + hotkey + " " + info.Title,
                HorizontalAlignment.Left,
                -1f,
                LayerFontSize,
                labelColor);

            DrawString(
                font,
                new Vector2(x + 118f, y),
                FitText(font, info.Note, rect.Size.X - 128f - LayerPanelPadding, FooterFontSize),
                HorizontalAlignment.Left,
                -1f,
                FooterFontSize,
                info.HasData ? (attractorRow ? ErrorColor : TextDim) : ErrorColor);

            y += LayerPanelRowHeight;
        }
    }

    private void DrawHelpPanel(Font font)
    {
        DrawRect(HelpRect, LayerPanelBackground);
        DrawRect(HelpRect, WithAlpha(Accent, 0.8f), false, 1.2f);

        float left = HelpRect.Position.X + 12f;
        float top = HelpRect.Position.Y + 18f;
        DrawString(font, new Vector2(left, top), "СПРАВКА · КАРТА МИРОЗДАНИЯ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        bool gamepad = Controls.LastDevice != InputDeviceKind.KeyboardMouse;
        string device = gamepad ? "управление: геймпад" : "управление: клавиатура и мышь";
        DrawString(
            font,
            new Vector2(HelpRect.End.X - 12f - Measure(font, device, HelpSmallFontSize), top),
            device,
            HorizontalAlignment.Left,
            -1f,
            HelpSmallFontSize,
            TextDim);
        DrawLine(
            new Vector2(left, top + 6f),
            new Vector2(HelpRect.End.X - 12f, top + 6f),
            WithAlpha(Accent, 0.35f),
            1f);

        float y = top + 23f;
        const float lineStep = 13f;
        DrawString(font, new Vector2(left, y), "ЛЕГЕНДА", HorizontalAlignment.Left, -1f, FooterFontSize, Green);
        y += lineStep + 1f;
        string[] legendLines =
        {
            "◎ скопление · ○ группа · ● галактика",
            "· звезда · ◉ чёрная дыра · ✳ пульсар",
            "▣ станция · ◆ закладка · ⊘ аттрактор",
            "─ ребро иерархии · ┄ маршрут (анимация)",
            "│ высота над плоскостью карты (3D)",
            "кольцо — выбор · крест — фокус · зелёный — цель",
        };
        for (int i = 0; i < legendLines.Length; i++)
        {
            DrawString(font, new Vector2(left, y), FitText(font, legendLines[i], 224f, HelpSmallFontSize), HorizontalAlignment.Left, -1f, HelpSmallFontSize, TextMain);
            y += lineStep;
        }

        y += 5f;
        DrawString(font, new Vector2(left, y), "ПОДСКАЗКИ", HorizontalAlignment.Left, -1f, FooterFontSize, Green);
        y += lineStep + 1f;
        string[] tipLines =
        {
            "1–6 — уровень: вселенная … системы",
            "Tab / Y — слои и фильтры; [–] — нет данных",
            "1–9 в панели слоёв — быстрый выбор фильтра",
            "Enter / X — ЛЕТЕТЬ СЮДА · T — план",
            "R — +точка · Shift+R — убрать · C — очистить",
            "B — закладка · Shift+B — вид · L — подписи",
            "I — посещённые места · M — метки мест",
            "/ — поиск: имя, id или «звезда:имя»",
            "F — фокус · Space — центр · X — тех",
            "Q/E — поворот · Home/End — наклон",
            "Z — 2D/3D · [ / ] — перебор видимых узлов",
            "мышь: drag, колесо, 2×клик = лететь",
            "G — аттракторы −1…−256 · V — креатив-хаос",
            "Аттракторы: только уровень Архитектора",
        };
        for (int i = 0; i < tipLines.Length; i++)
        {
            DrawString(font, new Vector2(left, y), FitText(font, tipLines[i], 224f, HelpSmallFontSize), HorizontalAlignment.Left, -1f, HelpSmallFontSize, TextMain);
            y += lineStep;
        }

        float right = HelpRect.Position.X + 244f;
        float rightWidth = HelpRect.End.X - 12f - right;
        float ry = top + 23f;
        DrawString(font, new Vector2(right, ry), "УПРАВЛЕНИЕ", HorizontalAlignment.Left, -1f, FooterFontSize, Green);
        ry += lineStep + 2f;
        float descX = right + 142f;
        float descWidth = rightWidth - 142f;

        IReadOnlyList<MapUxHotkeyInfo> catalog = MapUxHotkeys.Catalog;
        for (int i = 0; i < catalog.Count; i++)
        {
            MapUxHotkeyInfo info = catalog[i];
            string keys = gamepad ? FormatPadTemplate(info.Pad) : info.Keys;
            bool none = keys == "—";
            DrawString(
                font,
                new Vector2(right, ry),
                FitText(font, keys, 136f, HelpSmallFontSize),
                HorizontalAlignment.Left,
                -1f,
                HelpSmallFontSize,
                none ? TextDisabledColor : Yellow);
            DrawString(
                font,
                new Vector2(descX, ry),
                FitText(font, info.Description, descWidth, HelpSmallFontSize),
                HorizontalAlignment.Left,
                -1f,
                HelpSmallFontSize,
                TextMain);
            ry += lineStep;
        }
    }

    private static string FormatPadTemplate(string template)
    {
        if (string.IsNullOrEmpty(template) || template == "—")
        {
            return "—";
        }

        return Controls.Instance is null ? template : Controls.Format(template);
    }

    // ---------------------------------------------------------------------
    // Примитивы отрисовки
    // ---------------------------------------------------------------------

    private void DrawGlow(Vector2 center, float radius, Color color, int layers, float alpha)
    {
        for (int i = layers; i >= 1; i--)
        {
            float factor = i / (float)layers;
            DrawCircle(center, radius * factor, WithAlpha(color, alpha * (1f - (factor * 0.6f))));
        }
    }

    private void DrawDiamond(Vector2 center, float radius, Color color, float width)
    {
        var top = new Vector2(center.X, center.Y - radius);
        var right = new Vector2(center.X + radius, center.Y);
        var bottom = new Vector2(center.X, center.Y + radius);
        var left = new Vector2(center.X - radius, center.Y);
        DrawLine(top, right, color, width);
        DrawLine(right, bottom, color, width);
        DrawLine(bottom, left, color, width);
        DrawLine(left, top, color, width);
    }

    private static Color BookmarkColor(MapUxBookmarkKind kind) => kind switch
    {
        MapUxBookmarkKind.Resource => BookmarkResourceColor,
        MapUxBookmarkKind.Danger => BookmarkDangerColor,
        MapUxBookmarkKind.Interesting => BookmarkInterestingColor,
        _ => BookmarkNoteColor,
    };

    private Color NodeColor(UniverseNode node) => node.Kind switch
    {
        UniverseNodeKind.Universe => Green,
        UniverseNodeKind.Cluster => ClusterColor,
        UniverseNodeKind.LocalGroup => GroupColor,
        UniverseNodeKind.Galaxy => GalaxyColor,
        _ => node.StarClass == SpectralClass.BlackHole
            ? BlackHoleColor
            : node.StarClass == SpectralClass.NeutronStar
                ? PulsarColor
                : PlanetVisuals.Star(node.StarClass ?? SpectralClass.G).Color,
    };

    // ---------------------------------------------------------------------
    // Слой «Аттракторы»: инвертированные галактики −1…−256
    //
    // Рисуются как отдельные объекты, а не пузыри: у каждого типа гиперскопления своя
    // геометрия (форма, палитра, поворот), детализация зависит от зума, а заливных
    // кругов/ореолов нет вовсе — только обводки, дуги и точки (см. AttractorRenderModel).
    // ---------------------------------------------------------------------

    private Vector2 AttractorPointOnMap(AttractorNode node)
    {
        // Раскладка слоя следует за обзором карты (поворот/панорама) и слегка расходится
        // при приближении, чтобы соседние объекты не слипались в «пену».
        const double maxRadiusLy = 135000.0;
        double yawRad = (_nav?.YawDegrees ?? 0.0) * Math.PI / 180.0;
        double angle = Math.Atan2(node.Z, node.X) + (yawRad * 0.25);
        double radiusLy = Math.Sqrt((node.X * node.X) + (node.Z * node.Z));
        double spread = AttractorRenderModel.ProjectionSpread(AttractorZoomScale());
        float radiusPx = (float)(radiusLy / maxRadiusLy * MapSize * 0.44 * spread);
        float cx = MapCenter.X + (float)(Math.Cos(angle) * radiusPx) + (float)(_viewPanX * 0.35);
        float cy = MapCenter.Y + (float)(Math.Sin(angle) * radiusPx * 0.82) + (float)(node.Y * 0.008)
            + (float)(_viewPanY * 0.35);
        return new Vector2(cx, cy);
    }

    private double AttractorZoomScale() => AttractorRenderModel.ZoomScaleFor(_viewRadius);

    private bool IsAttractorVisited(AttractorNode node)
    {
        if (_attractorState.VisitedIndices is null)
        {
            return false;
        }

        for (int i = 0; i < _attractorState.VisitedIndices.Count; i++)
        {
            int raw = _attractorState.VisitedIndices[i];
            if (raw == node.SignedIndex || raw == -node.SignedIndex)
            {
                return true;
            }
        }

        return false;
    }

    private AttractorNode? HitAttractorAt(Vector2 position)
    {
        if (_attractors is null || !MapRect.HasPoint(position))
        {
            return null;
        }

        AttractorNode? best = null;
        float bestDistance = 9f;
        IReadOnlyList<AttractorNode> nodes = _attractors.Nodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            Vector2 point = AttractorPointOnMap(nodes[i]);
            float distance = point.DistanceTo(position);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = nodes[i];
            }
        }

        return best;
    }

    private void DrawAttractors(Font font)
    {
        if (_attractors is null || _nav is null)
        {
            return;
        }

        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        bool fog = IsFilterEnabled(MapUxFilter.UnknownFog);
        bool labels = IsFilterEnabled(MapUxFilter.Labels);
        bool lowSpec = PlatformProfile.LowSpec;
        double zoom = AttractorZoomScale();
        float pulse = 0.5f + (0.5f * Mathf.Sin(_animTime * 4.6f));
        IReadOnlyList<AttractorNode> nodes = _attractors.Nodes;

        for (int i = 0; i < nodes.Count; i++)
        {
            AttractorNode node = nodes[i];
            bool selected = _selectedAttractorOrdinal == node.Index.Ordinal;
            Vector2 point = AttractorPointOnMap(node);
            if (selected)
            {
                // Выбранный Аттрактор остаётся видимым даже у края кадра: подсветка выбора
                // не должна теряться при сильном зуме.
                point = new Vector2(
                    Mathf.Clamp(point.X, bounds.Position.X + 6f, bounds.End.X - 6f),
                    Mathf.Clamp(point.Y, bounds.Position.Y + 6f, bounds.End.Y - 6f));
            }

            if (!bounds.HasPoint(point))
            {
                continue;
            }

            bool visited = IsAttractorVisited(node);
            if (_creativeMode)
            {
                point += new Vector2(
                    Mathf.Sin((_animTime * 9.3f) + (i * 1.7f)) * 2.4f,
                    Mathf.Cos((_animTime * 7.1f) + (i * 2.3f)) * 2.4f);
                if (!bounds.HasPoint(point))
                {
                    continue;
                }
            }

            var context = new AttractorRenderContext(zoom, visited, selected, fog, _creativeMode, lowSpec);
            AttractorGlyphModel glyph = AttractorRenderModel.Build(node, context);
            if (glyph.ClusterLinkVisible)
            {
                DrawAttractorClusterLink(nodes, i, point, glyph);
            }

            DrawAttractorGlyph(point, glyph, pulse);

            VisitedPlace? visitedAttractor = _showVisited ? FindVisitedAttractor(node.SignedIndex) : null;
            if (visitedAttractor is not null)
            {
                var visitedPoint = point + new Vector2(-(float)glyph.RadiusPx - 4f, (float)glyph.RadiusPx + 4f);
                DrawDiamond(visitedPoint, 2.4f, MarkerOutline, 1.6f);
                DrawDiamond(visitedPoint, 1.6f, VisitedColor, 1f);
                if (string.Equals(_visitedLedger?.ReturnPinId, visitedAttractor.Id, StringComparison.Ordinal))
                {
                    DrawDiamond(visitedPoint, 4.4f, ReturnPinColor, 1.2f);
                }
            }

            if (glyph.SelectionBrackets)
            {
                DrawAttractorSelection(point, glyph, pulse);
                if (labels && glyph.LabelVisible)
                {
                    DrawAttractorLabel(font, point, glyph, node);
                }
            }
        }

        if (_creativeMode)
        {
            string fittedBanner = FitText(font, AttractorCreativePolicy.Banner, MapSize - 16f, HelpSmallFontSize);
            float bx = MapLeft + 8f;
            float by = MapTop + MapSize - 10f;
            DrawRect(new Rect2(bx - 4f, by - 11f, MapSize - 8f, 15f), WithAlpha(new Color(0.1f, 0.02f, 0.12f), 0.86f));
            DrawString(font, new Vector2(bx, by), fittedBanner, HorizontalAlignment.Left, -1f, HelpSmallFontSize, Yellow);
        }
    }

    /// <summary>Рисует глиф Аттрактора строго по чистой модели (обводки/дуги/точки, без заливок).</summary>
    private void DrawAttractorGlyph(Vector2 center, AttractorGlyphModel glyph, float pulse)
    {
        float scale = (float)glyph.RadiusPx;
        float rotation = (float)(glyph.RotationDegrees * Math.PI / 180.0);
        IReadOnlyList<AttractorGlyphPrimitive> primitives = glyph.Primitives;
        for (int i = 0; i < primitives.Count; i++)
        {
            AttractorGlyphPrimitive primitive = primitives[i];
            Color color = AttractorInkColor(glyph, primitive.Ink);
            float width = (float)primitive.Width;
            switch (primitive.Kind)
            {
                case AttractorGlyphPrimitiveKind.Line:
                case AttractorGlyphPrimitiveKind.Polyline:
                    DrawAttractorStroke(center, scale, rotation, primitive.Points, color, width);
                    break;
                case AttractorGlyphPrimitiveKind.Arc:
                    float start = rotation + (float)(primitive.StartAngleDegrees * Math.PI / 180.0);
                    float end = rotation + (float)(primitive.EndAngleDegrees * Math.PI / 180.0);
                    int segments = Mathf.Max(5, (int)(Mathf.Abs(end - start) * 6f));
                    DrawArc(center, scale * (float)primitive.Radius, start, end, segments, color, width);
                    break;
                case AttractorGlyphPrimitiveKind.Point:
                    DrawAttractorPoint(center, scale, rotation, primitive.Points, color);
                    break;
            }
        }

        if (glyph.AnomalyTickCount > 0)
        {
            // Геометрия аномалий: короткие засечки по числу аномалий узла.
            Color tickColor = ParseHexColor(glyph.RiftHex, ErrorColor);
            for (int i = 0; i < glyph.AnomalyTickCount; i++)
            {
                double angleDegrees = glyph.AnomalyTickStartDegrees
                    + (i * (360.0 / glyph.AnomalyTickCount));
                float angle = (float)(angleDegrees * Math.PI / 180.0);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                DrawLine(
                    center + (direction * (scale + 1.0f)),
                    center + (direction * (scale + 2.2f)),
                    tickColor,
                    1f);
            }
        }

        if (glyph.RiftShard > 0.0)
        {
            float shard = scale * (1.1f + ((float)glyph.RiftShard * 0.9f));
            DrawLine(
                center + new Vector2(-shard * 0.8f, shard * 0.55f),
                center + new Vector2(shard * 0.8f, -shard * 0.55f),
                WithAlpha(ParseHexColor(glyph.RiftHex, ErrorColor), 0.55f),
                1f);
        }

        if (glyph.CreativeHalo)
        {
            float sweep = (_animTime * 2.2f) % Mathf.Tau;
            DrawArc(
                center,
                scale + 4.5f + (pulse * 2f),
                sweep,
                sweep + 2.4f,
                10,
                WithAlpha(BlackHoleColor, 0.6f),
                1.2f);
        }
    }

    private void DrawAttractorStroke(
        Vector2 center,
        float scale,
        float rotation,
        IReadOnlyList<AttractorGlyphPoint> points,
        Color color,
        float width)
    {
        if (points.Count < 2)
        {
            return;
        }

        float cos = Mathf.Cos(rotation);
        float sin = Mathf.Sin(rotation);
        Vector2 previous = AttractorLocalPoint(center, scale, cos, sin, points[0]);
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 current = AttractorLocalPoint(center, scale, cos, sin, points[i]);
            DrawLine(previous, current, color, width);
            previous = current;
        }
    }

    private static Vector2 AttractorLocalPoint(
        Vector2 center,
        float scale,
        float cos,
        float sin,
        AttractorGlyphPoint point)
    {
        float x = (float)point.X * scale;
        float y = (float)point.Y * scale;
        return center + new Vector2((x * cos) - (y * sin), (x * sin) + (y * cos));
    }

    private void DrawAttractorPoint(
        Vector2 center,
        float scale,
        float rotation,
        IReadOnlyList<AttractorGlyphPoint> points,
        Color color)
    {
        Vector2 position = center;
        if (points.Count > 0)
        {
            float cos = Mathf.Cos(rotation);
            float sin = Mathf.Sin(rotation);
            position = AttractorLocalPoint(center, scale, cos, sin, points[0]);
        }

        // 1 px точка, а не заливной круг: объект не «замыливает» карту.
        DrawRect(new Rect2(position - new Vector2(0.5f, 0.5f), Vector2.One), color);
    }

    private void DrawAttractorClusterLink(
        IReadOnlyList<AttractorNode> nodes,
        int index,
        Vector2 point,
        AttractorGlyphModel glyph)
    {
        if (index + 1 >= nodes.Count)
        {
            return;
        }

        AttractorNode next = nodes[index + 1];
        if (AttractorRenderModel.RingIndexFor(next) != glyph.RingIndex)
        {
            return;
        }

        Vector2 nextPoint = AttractorPointOnMap(next);
        if (!MapRect.Grow(-MapInnerInset).HasPoint(nextPoint))
        {
            return;
        }

        DrawLine(point, nextPoint, WithAlpha(ParseHexColor(glyph.RingHex, ClusterColor), 0.28f), 0.8f);
    }

    private void DrawAttractorSelection(Vector2 center, AttractorGlyphModel glyph, float pulse)
    {
        float radius = (float)glyph.RadiusPx + 3.5f + (pulse * 1.2f);
        float arm = Mathf.Max(2.2f, radius * 0.34f);
        Color color = WithAlpha(SelectionColor, 0.75f + (0.25f * pulse));
        for (int corner = 0; corner < 4; corner++)
        {
            float signX = (corner & 1) == 0 ? -1f : 1f;
            float signY = (corner & 2) == 0 ? -1f : 1f;
            var cornerPoint = new Vector2(center.X + (signX * radius), center.Y + (signY * radius));
            DrawLine(cornerPoint, cornerPoint + new Vector2(-signX * arm, 0f), color, 1.4f);
            DrawLine(cornerPoint, cornerPoint + new Vector2(0f, -signY * arm), color, 1.4f);
        }
    }

    private void DrawAttractorLabel(Font font, Vector2 point, AttractorGlyphModel glyph, AttractorNode node)
    {
        string label = "⊘ −" + node.Index.Ordinal.ToString(CultureInfo.InvariantCulture) + " " + node.Name;
        float width = Measure(font, label, HelpSmallFontSize);
        float radius = (float)glyph.RadiusPx;
        float lx = Mathf.Clamp(point.X + radius + 6f, MapLeft + 4f, MapLeft + MapSize - width - 8f);
        float ly = Mathf.Clamp(point.Y - 8f, MapTop + 15f, MapTop + MapSize - 6f);
        DrawRect(new Rect2(lx - 3f, ly - 10f, width + 6f, 13f), LabelBackdrop);
        DrawString(font, new Vector2(lx, ly), label, HorizontalAlignment.Left, -1f, HelpSmallFontSize, SelectionColor);
    }

    private Color AttractorInkColor(AttractorGlyphModel glyph, AttractorGlyphInk ink)
    {
        Color color = ink switch
        {
            AttractorGlyphInk.Accent => ParseHexColor(glyph.AccentHex, ErrorColor),
            AttractorGlyphInk.Rift => ParseHexColor(glyph.RiftHex, ErrorColor),
            AttractorGlyphInk.Ring => ParseHexColor(glyph.RingHex, ClusterColor),
            _ => ParseHexColor(glyph.CoreHex, ErrorColor),
        };

        // Неисследованные узлы приглушены, посещённые и выбранный — в полную яркость.
        return glyph.Visited ? color : WithAlpha(color, 0.72f);
    }

    private static Color ParseHexColor(string? hex, Color fallback)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#')
        {
            return fallback;
        }

        if (!int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            return fallback;
        }

        return new Color(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            1f);
    }
}
