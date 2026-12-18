using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DarkSpace.Core.Attractors;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты визуальной модели слоя «Аттракторы»: отдельные объекты вместо пузырей, форма и цвет
/// по типу гиперскопления, детализация по зуму, отсутствие заливных примитивов и детерминизм.
/// </summary>
public sealed class AttractorsVisualTests
{
    private const ulong Seed = 0x51A7UL;

    private static readonly AttractorHyperclusterKind[] AllKinds =
    {
        AttractorHyperclusterKind.Funnel,
        AttractorHyperclusterKind.MirrorSpiral,
        AttractorHyperclusterKind.ShatteredRift,
        AttractorHyperclusterKind.CollapsedCore,
        AttractorHyperclusterKind.EchoLattice,
        AttractorHyperclusterKind.TideTrench,
        AttractorHyperclusterKind.DarkCurrent,
        AttractorHyperclusterKind.WeepingVoid,
    };

    private static AttractorNode NodeOfKind(AttractorHyperclusterKind kind)
    {
        foreach (AttractorNode node in AttractorGenerator.GenerateAll(Seed))
        {
            if (node.Kind == kind)
            {
                return node;
            }
        }

        throw new InvalidOperationException("Не найден узел типа " + kind);
    }

    private static string Signature(IReadOnlyList<AttractorGlyphPrimitive> primitives)
    {
        var builder = new StringBuilder();
        foreach (AttractorGlyphPrimitive primitive in primitives)
        {
            builder.Append((int)primitive.Kind).Append(':').Append((int)primitive.Ink)
                .Append(':').Append(primitive.Radius.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))
                .Append(':').Append(primitive.StartAngleDegrees.ToString("F1", System.Globalization.CultureInfo.InvariantCulture))
                .Append(':').Append(primitive.EndAngleDegrees.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            foreach (AttractorGlyphPoint point in primitive.Points)
            {
                builder.Append('|')
                    .Append(point.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(point.Y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }

            builder.Append(';');
        }

        return builder.ToString();
    }

    [Fact]
    public void Shapes_EveryHyperclusterKind_HasOwnGlyphGeometry()
    {
        Assert.Equal(8, AllKinds.Length);
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (AttractorHyperclusterKind kind in AllKinds)
        {
            AttractorGlyphShape shape = AttractorRenderModel.ShapeFor(kind);
            IReadOnlyList<AttractorGlyphPrimitive> glyph =
                AttractorRenderModel.PrimitivesFor(shape, AttractorGlyphDetail.Galaxy);
            Assert.True(glyph.Count >= 4, kind + ": слишком простой глиф");
            signatures.Add(Signature(glyph));
        }

        Assert.Equal(AllKinds.Length, signatures.Count);
        Assert.Equal(AttractorGlyphShape.Funnel, AttractorRenderModel.ShapeFor(AttractorHyperclusterKind.Funnel));
        Assert.Equal(AttractorGlyphShape.WeepingVoid, AttractorRenderModel.ShapeFor((AttractorHyperclusterKind)99));
    }

    [Fact]
    public void Shapes_SymbolDetail_IsSimplerButStillRecognizable()
    {
        foreach (AttractorHyperclusterKind kind in AllKinds)
        {
            AttractorGlyphShape shape = AttractorRenderModel.ShapeFor(kind);
            IReadOnlyList<AttractorGlyphPrimitive> symbol =
                AttractorRenderModel.PrimitivesFor(shape, AttractorGlyphDetail.Symbol);
            IReadOnlyList<AttractorGlyphPrimitive> galaxy =
                AttractorRenderModel.PrimitivesFor(shape, AttractorGlyphDetail.Galaxy);
            IReadOnlyList<AttractorGlyphPrimitive> cluster =
                AttractorRenderModel.PrimitivesFor(shape, AttractorGlyphDetail.Cluster);

            Assert.True(symbol.Count >= 3);
            Assert.True(symbol.Count < galaxy.Count);
            Assert.Equal(3, cluster.Count);
            Assert.All(cluster, p => Assert.NotEqual(AttractorGlyphInk.Rift, p.Ink));
        }
    }

    [Fact]
    public void Primitives_AreStrokedOnly_NoFilledBubbles()
    {
        foreach (AttractorHyperclusterKind kind in AllKinds)
        {
            AttractorGlyphShape shape = AttractorRenderModel.ShapeFor(kind);
            foreach (AttractorGlyphDetail detail in new[]
                     {
                         AttractorGlyphDetail.Cluster,
                         AttractorGlyphDetail.Symbol,
                         AttractorGlyphDetail.Galaxy,
                     })
            {
                IReadOnlyList<AttractorGlyphPrimitive> glyph = AttractorRenderModel.PrimitivesFor(shape, detail);
                foreach (AttractorGlyphPrimitive primitive in glyph)
                {
                    Assert.Contains(
                        primitive.Kind,
                        new[]
                        {
                            AttractorGlyphPrimitiveKind.Line,
                            AttractorGlyphPrimitiveKind.Polyline,
                            AttractorGlyphPrimitiveKind.Arc,
                            AttractorGlyphPrimitiveKind.Point,
                        });

                    // Заливной фигуры быть не может: точки — без радиуса, дуги — тонкие обводки.
                    Assert.InRange(primitive.Width, 0.1, 1.2);
                    if (primitive.Kind == AttractorGlyphPrimitiveKind.Point)
                    {
                        Assert.Equal(0.0, primitive.Radius);
                        Assert.True(primitive.Points.Count <= 1);
                    }

                    if (primitive.Kind == AttractorGlyphPrimitiveKind.Arc)
                    {
                        Assert.InRange(primitive.Radius, 0.1, 1.0);
                        Assert.NotEqual(primitive.StartAngleDegrees, primitive.EndAngleDegrees);
                        Assert.Empty(primitive.Points);
                    }

                    if (primitive.Kind is AttractorGlyphPrimitiveKind.Line or AttractorGlyphPrimitiveKind.Polyline)
                    {
                        Assert.True(primitive.Points.Count >= 2);
                        Assert.Equal(0.0, primitive.Radius);
                    }
                }
            }
        }
    }

    [Fact]
    public void Radius_GrowsWithZoom_AndStaysInsidePixelBudget()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -100);
        double far = AttractorRenderModel.RadiusPixels(node, AttractorRenderModel.MinZoomScale);
        double middle = AttractorRenderModel.RadiusPixels(node, 1.0);
        double near = AttractorRenderModel.RadiusPixels(node, AttractorRenderModel.MaxZoomScale);

        Assert.True(far < middle);
        Assert.True(middle < near);
        Assert.InRange(far, AttractorRenderModel.MinRadiusPixels, AttractorRenderModel.MaxRadiusPixels);
        Assert.InRange(near, AttractorRenderModel.MinRadiusPixels, AttractorRenderModel.MaxRadiusPixels);

        foreach (double zoom in new[] { 0.0, -3.0, double.NaN })
        {
            Assert.Equal(middle, AttractorRenderModel.RadiusPixels(node, zoom));
        }
    }

    [Fact]
    public void Detail_FollowsRadius_AndLowSpecCapsIt()
    {
        double cluster = AttractorRenderModel.ClusterDetailMaxPixels;
        double symbol = AttractorRenderModel.SymbolDetailMaxPixels;

        Assert.Equal(AttractorGlyphDetail.Cluster, AttractorRenderModel.DetailFor(1.8, false));
        Assert.Equal(AttractorGlyphDetail.Cluster, AttractorRenderModel.DetailFor(cluster, false));
        Assert.Equal(AttractorGlyphDetail.Symbol, AttractorRenderModel.DetailFor(cluster + 0.01, false));
        Assert.Equal(AttractorGlyphDetail.Symbol, AttractorRenderModel.DetailFor(symbol, false));
        Assert.Equal(AttractorGlyphDetail.Galaxy, AttractorRenderModel.DetailFor(symbol + 0.01, false));

        Assert.Equal(AttractorGlyphDetail.Cluster, AttractorRenderModel.DetailFor(cluster, true));
        Assert.Equal(AttractorGlyphDetail.Symbol, AttractorRenderModel.DetailFor(symbol, true));
        Assert.Equal(AttractorGlyphDetail.Symbol,
            AttractorRenderModel.DetailFor(AttractorRenderModel.MaxRadiusPixels, true));
    }

    [Fact]
    public void ZoomScale_MonotonicInVisibleRadius_AndBounded()
    {
        Assert.Equal(1.0, AttractorRenderModel.ZoomScaleFor(AttractorRenderModel.ReferenceZoomLy), 1e-9);
        double near = AttractorRenderModel.ZoomScaleFor(300.0);
        double middle = AttractorRenderModel.ZoomScaleFor(60_000.0);
        double far = AttractorRenderModel.ZoomScaleFor(2_000_000.0);
        Assert.True(near > middle);
        Assert.True(middle > far);
        Assert.InRange(near, AttractorRenderModel.MinZoomScale, AttractorRenderModel.MaxZoomScale);
        Assert.InRange(far, AttractorRenderModel.MinZoomScale, AttractorRenderModel.MaxZoomScale);
        Assert.Equal(1.0, AttractorRenderModel.ZoomScaleFor(double.NaN), 1e-9);
        Assert.Equal(1.0, AttractorRenderModel.ZoomScaleFor(0.0), 1e-9);
    }

    [Fact]
    public void ProjectionSpread_KeepsClusterSeparatedAndBounded()
    {
        Assert.Equal(1.0, AttractorRenderModel.ProjectionSpread(1.0), 1e-9);
        double near = AttractorRenderModel.ProjectionSpread(AttractorRenderModel.MaxZoomScale);
        double far = AttractorRenderModel.ProjectionSpread(AttractorRenderModel.MinZoomScale);
        Assert.True(near > 1.0);
        Assert.True(far < 1.0);
        Assert.InRange(near, AttractorRenderModel.MinProjectionSpread, AttractorRenderModel.MaxProjectionSpread);
        Assert.InRange(far, AttractorRenderModel.MinProjectionSpread, AttractorRenderModel.MaxProjectionSpread);
    }

    [Fact]
    public void Palette_IsDistinctPerKind_AndValidHex()
    {
        var core = new HashSet<string>(StringComparer.Ordinal);
        var accent = new HashSet<string>(StringComparer.Ordinal);
        foreach (AttractorHyperclusterKind kind in AllKinds)
        {
            (string coreHex, string accentHex) = AttractorRenderModel.ShapePalette(kind);
            Assert.Matches("^#[0-9A-F]{6}$", coreHex);
            Assert.Matches("^#[0-9A-F]{6}$", accentHex);
            core.Add(coreHex);
            accent.Add(accentHex);
        }

        Assert.Equal(AllKinds.Length, core.Count);
        Assert.Equal(AllKinds.Length, accent.Count);
    }

    [Fact]
    public void RingTones_AreDistinctAndSharedInsideSector()
    {
        var tones = new HashSet<string>(StringComparer.Ordinal);
        for (int ring = 0; ring < AttractorRenderModel.RingCount; ring++)
        {
            string tone = AttractorRenderModel.RingToneHex(ring);
            Assert.Matches("^#[0-9A-F]{6}$", tone);
            tones.Add(tone);
        }

        Assert.Equal(AttractorRenderModel.RingCount, tones.Count);
        Assert.Equal(AttractorRenderModel.RingToneHex(0), AttractorRenderModel.RingToneHex(-5));
        Assert.Equal(AttractorRenderModel.RingToneHex(15), AttractorRenderModel.RingToneHex(99));

        var layer = new AttractorLayer(Seed);
        AttractorNode first = layer.FindBySigned(-1)!;
        AttractorNode sameRing = layer.FindBySigned(-16)!;
        Assert.Equal(AttractorRenderModel.RingIndexFor(first), AttractorRenderModel.RingIndexFor(sameRing));
        Assert.NotEqual(
            AttractorRenderModel.RingIndexFor(first),
            AttractorRenderModel.RingIndexFor(layer.FindBySigned(-17)!));
    }

    [Fact]
    public void Model_UsesShapePalettePlusRingTone_ForEveryNode()
    {
        var layer = new AttractorLayer(Seed);
        var ringByOrdinal = new Dictionary<int, string>();
        foreach (AttractorNode node in layer.Nodes)
        {
            AttractorGlyphModel glyph = AttractorRenderModel.Build(
                node,
                new AttractorRenderContext(1.5, Visited: true));
            Assert.Matches("^#[0-9A-F]{6}$", glyph.CoreHex);
            Assert.Matches("^#[0-9A-F]{6}$", glyph.AccentHex);
            Assert.Matches("^#[0-9A-F]{6}$", glyph.RiftHex);
            Assert.Matches("^#[0-9A-F]{6}$", glyph.RingHex);
            Assert.Equal(AttractorRenderModel.RingToneHex(glyph.RingIndex), glyph.RingHex);
            Assert.Equal(AttractorRenderModel.ShapeFor(node.Kind), glyph.Shape);
            Assert.False(glyph.IsUnknown);

            if (ringByOrdinal.TryGetValue(glyph.RingIndex, out string? tone))
            {
                Assert.Equal(tone, glyph.RingHex);
            }
            else
            {
                ringByOrdinal[glyph.RingIndex] = glyph.RingHex;
            }
        }

        Assert.Equal(AttractorRenderModel.RingCount, ringByOrdinal.Count);
    }

    [Fact]
    public void AnomalyTicks_FollowDetailLevel()
    {
        var layer = new AttractorLayer(Seed);
        AttractorNode deep = layer.FindBySigned(-200)!;
        AttractorNode shallow = layer.FindBySigned(-1)!;

        AttractorGlyphModel full = AttractorRenderModel.Build(
            deep,
            new AttractorRenderContext(AttractorRenderModel.MaxZoomScale, Visited: true));
        Assert.Equal(AttractorGlyphDetail.Galaxy, full.Detail);
        Assert.Equal(deep.Anomalies.Count, full.AnomalyTickCount);

        AttractorGlyphModel lowSpec = AttractorRenderModel.Build(
            deep,
            new AttractorRenderContext(AttractorRenderModel.MaxZoomScale, Visited: true, LowSpec: true));
        Assert.Equal(AttractorGlyphDetail.Symbol, lowSpec.Detail);
        Assert.Equal(Math.Min(2, deep.Anomalies.Count), lowSpec.AnomalyTickCount);

        AttractorGlyphModel far = AttractorRenderModel.Build(
            shallow,
            new AttractorRenderContext(AttractorRenderModel.MinZoomScale, Visited: true));
        Assert.Equal(AttractorGlyphDetail.Cluster, far.Detail);
        Assert.Equal(0, far.AnomalyTickCount);
        Assert.False(far.ClusterLinkVisible);
    }

    [Fact]
    public void Selection_AddsBracketsAndRadius_WithoutFilledPrimitives()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -64);
        AttractorGlyphModel plain = AttractorRenderModel.Build(
            node,
            new AttractorRenderContext(1.5, Visited: true));
        AttractorGlyphModel selected = AttractorRenderModel.Build(
            node,
            new AttractorRenderContext(1.5, Visited: true, Selected: true));

        Assert.False(plain.SelectionBrackets);
        Assert.False(plain.LabelVisible);
        Assert.True(selected.SelectionBrackets);
        Assert.True(selected.LabelVisible);
        Assert.True(selected.RadiusPx > plain.RadiusPx);
        Assert.Equal(AttractorRenderModel.SelectionRadiusBonusPixels, selected.RadiusPx - plain.RadiusPx, 6);

        // Модель не плодит примитивы под выделение: скобки и подпись рисует представление,
        // а таблица геометрии остаётся общей.
        Assert.True(selected.Primitives.Count >= plain.Primitives.Count);
        AttractorGlyphModel selectedAgain = AttractorRenderModel.Build(
            node,
            new AttractorRenderContext(1.5, Visited: true, Selected: true));
        Assert.Same(selected.Primitives, selectedAgain.Primitives);
    }

    [Fact]
    public void Fog_MakesUnknownMarkSparseAndDim()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -77);
        AttractorGlyphModel unknown = AttractorRenderModel.Build(
            node,
            new AttractorRenderContext(1.5, Fog: true));
        Assert.True(unknown.IsUnknown);
        Assert.Equal(AttractorGlyphDetail.Cluster, unknown.Detail);
        Assert.Equal(AttractorRenderModel.UnknownHex, unknown.CoreHex);
        Assert.Equal(AttractorRenderModel.UnknownHex, unknown.AccentHex);
        Assert.Equal(AttractorRenderModel.UnknownHex, unknown.RiftHex);
        Assert.Equal(AttractorRenderModel.UnknownHex, unknown.RingHex);
        Assert.Equal(2, unknown.Primitives.Count);
        Assert.All(unknown.Primitives, p => Assert.Equal(AttractorGlyphInk.Core, p.Ink));
        Assert.False(unknown.LabelVisible);
        Assert.False(unknown.SelectionBrackets);
        Assert.False(unknown.Visited);
        Assert.Equal(0, unknown.AnomalyTickCount);

        AttractorGlyphModel visited = AttractorRenderModel.Build(
            node,
            new AttractorRenderContext(1.5, Visited: true, Fog: true));
        Assert.False(visited.IsUnknown);
        Assert.True(visited.Visited);

        AttractorGlyphModel selected = AttractorRenderModel.Build(
            node,
            new AttractorRenderContext(1.5, Fog: true, Selected: true));
        Assert.False(selected.IsUnknown);
        Assert.True(selected.SelectionBrackets);
        Assert.True(selected.Visited);
    }

    [Fact]
    public void Build_IsDeterministic_AndSharesPrimitiveTables()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -123);
        var context = new AttractorRenderContext(1.7, Visited: true, Creative: true);
        AttractorGlyphModel first = AttractorRenderModel.Build(node, context);
        AttractorGlyphModel second = AttractorRenderModel.Build(node, context);

        Assert.Equal(first, second);
        Assert.Same(first.Primitives, second.Primitives);
        Assert.Same(
            AttractorRenderModel.PrimitivesFor(first.Shape, first.Detail),
            AttractorRenderModel.PrimitivesFor(second.Shape, second.Detail));

        AttractorGlyphModel different = AttractorRenderModel.Build(
            AttractorGenerator.Generate(Seed, -124),
            context);
        Assert.NotEqual(first.RotationDegrees, different.RotationDegrees);
    }

    [Fact]
    public void BlendHex_MixesDeterministically_AndSanitizesInput()
    {
        Assert.Equal("#FF0000", AttractorRenderModel.BlendHex("#FF0000", "#00FF00", 0.0));
        Assert.Equal("#00FF00", AttractorRenderModel.BlendHex("#FF0000", "#00FF00", 1.0));
        Assert.Equal("#800000", AttractorRenderModel.BlendHex("#FF0000", "#000000", 0.5));
        Assert.Equal("#FFFFFF", AttractorRenderModel.BlendHex(null, "not-a-color", 0.5));
        Assert.Equal("#3C78C8", AttractorRenderModel.BlendHex("#3C78C8", "#000000", double.NaN));
    }

    [Fact]
    public void RenderModel_StaysEngineFreeAndForbiddenApiFree()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root));
        string path = Path.Combine(root!, "src", "Core", "Attractors", "AttractorRenderModel.cs");
        Assert.True(File.Exists(path));
        string text = File.ReadAllText(path);
        string[] forbidden =
        {
            "Godot",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "DateTime",
            "Guid.NewGuid",
            "Console.WriteLine",
            "DrawCircle",
            "Node2D",
            "ChangeScene",
        };

        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }

        Assert.Contains("AttractorGlyphPrimitiveKind.Arc", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MapPanel_AttractorSection_DrawsFromModelAndHasNoBubbleCircles()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root));
        string panelPath = Path.Combine(root!, "src", "UI", "Menus", "UniverseMapPanel.Render.cs");
        Assert.True(File.Exists(panelPath));
        string source = File.ReadAllText(panelPath);

        const string start = "// Слой «Аттракторы»";
        int startIndex = source.IndexOf(start, StringComparison.Ordinal);
        Assert.True(startIndex >= 0, "Секция Аттракторов не найдена");
        int endIndex = source.IndexOf("private static Color ParseHexColor", startIndex, StringComparison.Ordinal);
        Assert.True(endIndex > startIndex, "Конец секции Аттракторов не найден");
        string section = source[startIndex..endIndex];

        Assert.Contains("AttractorRenderModel.Build", section, StringComparison.Ordinal);
        Assert.Contains("DrawAttractorGlyph", section, StringComparison.Ordinal);
        Assert.Contains("AttractorGlyphPrimitiveKind.Arc", section, StringComparison.Ordinal);

        // Пузырей больше нет: ни заливных кругов, ни «свечения» из кругов, ни чёрного ореола.
        Assert.DoesNotContain("DrawCircle(", section, StringComparison.Ordinal);
        Assert.DoesNotContain("DrawGlow(", section, StringComparison.Ordinal);
        Assert.DoesNotContain("DrawArc(point, radius + 2.4f", section, StringComparison.Ordinal);
        Assert.DoesNotContain("DrawCircle(point", section, StringComparison.Ordinal);
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}