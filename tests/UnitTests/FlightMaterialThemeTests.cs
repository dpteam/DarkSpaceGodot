using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Visuals;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Правила пресетов материалов полёта (<see cref="FlightMaterialCatalog"/>): какой Serious-пресет
/// получает каждая поверхность, какие флаги (двусторонность, полная яркость, переяркость) и что
/// именно делает LowSpec. Движок не запускается: проверяется чистая таблица правил.
/// </summary>
public sealed class FlightMaterialThemeTests
{
    public static IEnumerable<object[]> SurfacePresetPairs()
    {
        yield return new object[] { FlightSurfaceKind.ShipHull, FlightMaterialPreset.Base };
        yield return new object[] { FlightSurfaceKind.StationPanel, FlightMaterialPreset.Detail };
        yield return new object[] { FlightSurfaceKind.InteriorPanel, FlightMaterialPreset.Detail };
        yield return new object[] { FlightSurfaceKind.InteriorScreen, FlightMaterialPreset.Add };
        yield return new object[] { FlightSurfaceKind.Asteroid, FlightMaterialPreset.Detail };
        yield return new object[] { FlightSurfaceKind.Ring, FlightMaterialPreset.MultiLayer };
        yield return new object[] { FlightSurfaceKind.Lava, FlightMaterialPreset.LavaDisplace };
        yield return new object[] { FlightSurfaceKind.Gate, FlightMaterialPreset.Add };
        yield return new object[] { FlightSurfaceKind.Portal, FlightMaterialPreset.Translucent };
        yield return new object[] { FlightSurfaceKind.Glow, FlightMaterialPreset.Add };
        yield return new object[] { FlightSurfaceKind.Marker, FlightMaterialPreset.Invisible };
    }

    [Theory]
    [MemberData(nameof(SurfacePresetPairs))]
    public void EverySurface_MapsToItsSeriousPreset(FlightSurfaceKind surface, FlightMaterialPreset preset)
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(surface, lowSpec: false);

        Assert.Equal(surface, plan.Surface);
        Assert.Equal(preset, plan.Preset);
    }

    [Fact]
    public void CatalogCoversEverySurfaceKind()
    {
        // Новая поверхность без правила — это дыра в пресетах, а не «просто не покрасили».
        Assert.Equal(Enum.GetValues<FlightSurfaceKind>().Length, FlightMaterialCatalog.AllSurfaces.Count);
        foreach (FlightSurfaceKind surface in Enum.GetValues<FlightSurfaceKind>())
        {
            Assert.Contains(surface, FlightMaterialCatalog.AllSurfaces);
            Assert.NotNull(FlightMaterialCatalog.For(surface, lowSpec: false));
            Assert.NotNull(FlightMaterialCatalog.For(surface, lowSpec: true));
        }
    }

    [Fact]
    public void ShipHull_IsBasePlusSpecular_WithoutReflection()
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(FlightSurfaceKind.ShipHull, lowSpec: false);

        Assert.Equal(FlightMaterialPreset.Base, plan.Preset);
        Assert.True(plan.SpecularEnabled, "Корпус обязан иметь фейковый блик (Base+Specular).");
        Assert.False(plan.ReflectionEnabled);
        Assert.True(plan.WritesDepth, "Корпус непрозрачный: глубина пишется.");
        Assert.False(plan.Additive);
        Assert.False(plan.Hidden);
        Assert.All(
            new[] { FlightSurfaceKind.ShipHull, FlightSurfaceKind.StationPanel, FlightSurfaceKind.InteriorPanel },
            surface => Assert.False(FlightMaterialCatalog.For(surface, lowSpec: false).Hidden));
    }

    [Fact]
    public void Ring_IsMultiLayerWithFakeReflection()
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(FlightSurfaceKind.Ring, lowSpec: false);

        Assert.Equal(FlightMaterialPreset.MultiLayer, plan.Preset);
        Assert.True(plan.ReflectionEnabled);
        Assert.True(plan.DoubleSided, "Кольцо видно с обеих сторон: иначе на LowSpec-геометрии оно исчезает.");
        Assert.True(plan.BaseTiling > plan.DetailTiling, "Структура кольца тайлится чаще пыли.");
        Assert.True(plan.WritesDepth);
    }

    [Fact]
    public void Asteroid_IsDetailSurface_WithoutSpecular()
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(FlightSurfaceKind.Asteroid, lowSpec: false);

        Assert.Equal(FlightMaterialPreset.Detail, plan.Preset);
        Assert.False(plan.SpecularEnabled);
        Assert.False(plan.ReflectionEnabled);
        Assert.False(plan.FullBright, "Камень обязан ловить свет звезды, а не светиться сам.");
    }

    [Fact]
    public void Lava_DisplacesVerticesWithinAmplitudeLimit()
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(FlightSurfaceKind.Lava, lowSpec: false);

        Assert.Equal(FlightMaterialPreset.LavaDisplace, plan.Preset);
        Assert.True(plan.DisplacementEnabled);
        Assert.True(plan.Amplitude > 0.0f);
        Assert.True(
            plan.Amplitude <= FlightMaterialCatalog.MaxAmplitude,
            $"Амплитуда {plan.Amplitude} больше предела {FlightMaterialCatalog.MaxAmplitude}: геометрия лавы взорвётся.");
        Assert.True(plan.Ripples > 0.0f);
        Assert.True(plan.Frequency > 0.0f);
        Assert.True(plan.VertexSubdivisions > 1, "Без подразбиений вершинам некуда смещаться.");
        Assert.True(plan.FullBright, "Лава светится сама: обычный свет её только затемнит.");
    }

    [Fact]
    public void AdditiveSurfaces_DoNotWriteDepth_AndUseFullBright()
    {
        foreach (FlightSurfaceKind surface in new[]
                 {
                     FlightSurfaceKind.Glow, FlightSurfaceKind.Gate, FlightSurfaceKind.InteriorScreen,
                 })
        {
            FlightMaterialPlan plan = FlightMaterialCatalog.For(surface, lowSpec: false);
            Assert.Equal(FlightMaterialPreset.Add, plan.Preset);
            Assert.True(plan.Additive);
            Assert.False(plan.WritesDepth, $"Аддитивный слой {surface} не должен писать глубину.");
            Assert.True(plan.FullBright);
        }
    }

    [Fact]
    public void Portal_IsTranslucent_AndMarkerIsInvisible()
    {
        FlightMaterialPlan portal = FlightMaterialCatalog.For(FlightSurfaceKind.Portal, lowSpec: false);
        Assert.Equal(FlightMaterialPreset.Translucent, portal.Preset);
        Assert.True(portal.Translucent);
        Assert.False(portal.WritesDepth);
        Assert.False(portal.Additive);

        FlightMaterialPlan marker = FlightMaterialCatalog.For(FlightSurfaceKind.Marker, lowSpec: false);
        Assert.Equal(FlightMaterialPreset.Invisible, marker.Preset);
        Assert.True(marker.Hidden);
        Assert.False(marker.WritesDepth);
        Assert.False(marker.Additive);
        Assert.False(marker.Translucent);
    }

    [Fact]
    public void LowSpec_DisablesSpecularReflectionAndDisplacement_ForEverySurface()
    {
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            FlightMaterialPlan normal = FlightMaterialCatalog.For(surface, lowSpec: false);
            FlightMaterialPlan low = FlightMaterialCatalog.For(surface, lowSpec: true);

            Assert.True(low.LowSpec);
            Assert.False(low.SpecularEnabled, $"{surface}: блик обязан выключаться на LowSpec.");
            Assert.False(low.ReflectionEnabled, $"{surface}: отражение обязано выключаться на LowSpec.");
            Assert.False(low.DisplacementEnabled, $"{surface}: вершинное смещение обязано выключаться на LowSpec.");
            Assert.Equal(0.0f, low.Amplitude);
            Assert.Equal(FlightMaterialCatalog.FlatSubdivisions, low.VertexSubdivisions);
            // Пресет и остальные флаги не меняются: LowSpec — это бюджет, а не другой материал.
            Assert.Equal(normal.Preset, low.Preset);
            Assert.Equal(normal.DoubleSided, low.DoubleSided);
            Assert.Equal(normal.FullBright, low.FullBright);
            Assert.Equal(normal.Layers & ~FlightMaterialLayer.Specular & ~FlightMaterialLayer.Reflection, low.Layers);
        }
    }

    [Fact]
    public void LowSpec_NeverIncreasesTextureWork()
    {
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            FlightMaterialPlan normal = FlightMaterialCatalog.For(surface, lowSpec: false);
            FlightMaterialPlan low = FlightMaterialCatalog.For(surface, lowSpec: true);

            Assert.True(low.BaseTiling <= normal.BaseTiling);
            Assert.True(low.DetailTiling <= normal.DetailTiling);
            Assert.True(low.VertexSubdivisions <= normal.VertexSubdivisions);
        }
    }

    [Fact]
    public void Plans_AreDeterministic_AndStableAcrossRepeatedCalls()
    {
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            FlightMaterialPlan first = FlightMaterialCatalog.For(surface, lowSpec: false);
            FlightMaterialPlan second = FlightMaterialCatalog.For(surface, lowSpec: false);
            FlightMaterialPlan lowFirst = FlightMaterialCatalog.For(surface, lowSpec: true);
            FlightMaterialPlan lowSecond = FlightMaterialCatalog.For(surface, lowSpec: true);

            Assert.Equal(first, second);
            Assert.Equal(lowFirst, lowSecond);
            Assert.Equal(first.Describe(), second.Describe());
        }
    }

    [Fact]
    public void OverbrightAndTiling_StayInSaneRanges()
    {
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            foreach (bool lowSpec in new[] { false, true })
            {
                FlightMaterialPlan plan = FlightMaterialCatalog.For(surface, lowSpec);
                Assert.InRange(plan.Overbright, FlightMaterialCatalog.MinOverbright, FlightMaterialCatalog.MaxOverbright);
                Assert.True(plan.BaseTiling > 0.0f, $"{surface}: нулевой тайлинг — это деление UV на ноль.");
                Assert.True(plan.DetailTiling > 0.0f, $"{surface}: нулевой тайлинг детали.");
            }
        }
    }

    [Fact]
    public void ShaderNames_AreUniqueNonEmptyFiles()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlightMaterialPreset preset in Enum.GetValues<FlightMaterialPreset>())
        {
            string name = FlightMaterialCatalog.ShaderName(preset);
            Assert.False(string.IsNullOrWhiteSpace(name));
            Assert.DoesNotContain("/", name);
            Assert.DoesNotContain(".", name);
            Assert.True(names.Add(name), $"Пресеты делят один шейдер «{name}» — материалы перестанут различаться.");
        }
    }

    [Fact]
    public void PlanetLiquids_DriveLavaPreset_ForLavaWorlds()
    {
        // Связь данных и материалов: лавовая жидкость участка обязана получить LavaDisplace,
        // иначе лава на поверхности молча останется плоской заливкой.
        bool sawLava = false;
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            SurfaceLayout layout = SurfaceLayoutGenerator.Create(
                planetSeed: 0x5EEDUL,
                planetType: type,
                gravityInEarthG: 1.0,
                siteSeed: 0xBEEFUL,
                siteKind: LandingSiteKind.OpenGround);
            if (layout.Liquid != SurfaceLiquid.Lava)
            {
                continue;
            }

            sawLava = true;
            FlightMaterialPlan plan = FlightMaterialCatalog.For(FlightSurfaceKind.Lava, lowSpec: false);
            Assert.Equal(FlightMaterialPreset.LavaDisplace, plan.Preset);
            Assert.True(plan.DisplacementEnabled);
        }

        Assert.True(sawLava, "Ни один тип планеты не даёт лаву — проверка лавового пресета потеряла смысл.");
    }

    [Fact]
    public void UnknownSurface_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FlightMaterialCatalog.For((FlightSurfaceKind)999, lowSpec: false));
    }

    /// <summary>
    /// Lit-поверхности получают ambient-пол: без него ночная сторона корпуса и станции в
    /// deep-space ambient становится чёрным силуэтом (детали не читаются).
    /// </summary>
    [Theory]
    [InlineData(FlightSurfaceKind.ShipHull)]
    [InlineData(FlightSurfaceKind.StationPanel)]
    [InlineData(FlightSurfaceKind.InteriorPanel)]
    [InlineData(FlightSurfaceKind.Asteroid)]
    [InlineData(FlightSurfaceKind.Ring)]
    public void LitSurfaces_CarryReadableAmbientFill(FlightSurfaceKind surface)
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(surface, lowSpec: false);

        Assert.False(plan.FullBright, $"{surface}: это lit-поверхность, а не эмиссия.");
        Assert.InRange(plan.AmbientFill, 0.01f, FlightMaterialCatalog.MaxAmbientFill);
    }

    [Fact]
    public void EmissivePresets_HaveNoAmbientFill()
    {
        // Add/Translucent/Invisible уже светятся или не рисуются: пол им не нужен и только
        // добавил бы пересвета (PS1-палитра).
        foreach (FlightSurfaceKind surface in new[]
                 {
                     FlightSurfaceKind.InteriorScreen, FlightSurfaceKind.Lava, FlightSurfaceKind.Gate,
                     FlightSurfaceKind.Portal, FlightSurfaceKind.Glow, FlightSurfaceKind.Marker,
                 })
        {
            FlightMaterialPlan plan = FlightMaterialCatalog.For(surface, lowSpec: false);
            Assert.Equal(FlightMaterialCatalog.MinAmbientFill, plan.AmbientFill);
        }
    }

    [Fact]
    public void AmbientFill_IsBounded_AndSurvivesLowSpec()
    {
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            FlightMaterialPlan normal = FlightMaterialCatalog.For(surface, lowSpec: false);
            FlightMaterialPlan low = FlightMaterialCatalog.For(surface, lowSpec: true);

            Assert.InRange(normal.AmbientFill, FlightMaterialCatalog.MinAmbientFill, FlightMaterialCatalog.MaxAmbientFill);
            Assert.InRange(low.AmbientFill, FlightMaterialCatalog.MinAmbientFill, FlightMaterialCatalog.MaxAmbientFill);
            // Читаемость не должна зависеть от пресета качества: слабая машина видит тот же силуэт.
            Assert.Equal(normal.AmbientFill, low.AmbientFill);
            Assert.Contains("fill=", normal.Describe(), StringComparison.Ordinal);
        }
    }
}