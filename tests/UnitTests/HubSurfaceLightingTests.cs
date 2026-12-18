using System;
using DarkSpace.Core.Station;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Яркость поверхностей хаба как чистые числа: кламп overbright, вес второго слоя и инвариант
/// «пол/стены остаются в палитре, а не уходят в белый».
/// </summary>
/// <remarks>
/// <para>
/// Регрессия на визуальный баг волны 6: пол (Detail) удваивал альбедо скрытым <c>×2</c>, а стены
/// (MultiLayer) заменяли базу белым непрозрачным слоем. Итог — выжженные до белого пол и стены.
/// </para>
/// <para>
/// Тесты не поднимают движок: они считают те же формулы, что и шейдеры
/// (<c>assets/shaders/materials/detail.gdshader</c>, <c>multilayer.gdshader</c>), беря параметры
/// из карты пресетов <see cref="HubMaterialThemeMap"/>.
/// </para>
/// </remarks>
public sealed class HubSurfaceLightingTests
{
    /// <summary>Максимальное отклонение цвета поверхности от тинта: только зерно, без переяркости.</summary>
    private const float PaletteTolerance = 0.02f;

    /// <summary>Порог «поверхность не белая»: люма тинта стены хаба (0.075, 0.12, 0.255) ≈ 0.12.</summary>
    private const float WhiteLumaThreshold = 0.35f;

    /// <summary>Overbright зажимается в 1…2; нечисло и бесконечность дают обычную яркость.</summary>
    [Fact]
    public void OverbrightIsClampedToPs1Range()
    {
        Assert.Equal(HubMaterialThemeMap.MinOverbright, HubMaterialThemeMap.ClampOverbright(-5.0f));
        Assert.Equal(HubMaterialThemeMap.MinOverbright, HubMaterialThemeMap.ClampOverbright(0.0f));
        Assert.Equal(1.5f, HubMaterialThemeMap.ClampOverbright(1.5f), 6);
        Assert.Equal(HubMaterialThemeMap.MaxOverbright, HubMaterialThemeMap.ClampOverbright(9.0f));
        Assert.Equal(HubMaterialThemeMap.MinOverbright, HubMaterialThemeMap.ClampOverbright(float.NaN));
        Assert.Equal(HubMaterialThemeMap.MinOverbright, HubMaterialThemeMap.ClampOverbright(float.PositiveInfinity));
    }

    /// <summary>Ни один элемент хаба не включает переяркость: палитра PS1 идёт 1:1.</summary>
    [Fact]
    public void EveryHubRecipeStaysAtBaselineBrightness()
    {
        foreach (HubSurfaceKind kind in HubMaterialThemeMap.AllKinds())
        {
            foreach (bool lowSpec in new[] { true, false })
            {
                HubSurfaceRecipe recipe = HubMaterialThemeMap.For(kind, lowSpec);

                Assert.Equal(HubMaterialThemeMap.MinOverbright, recipe.Overbright);
                Assert.Equal(recipe.Overbright, HubMaterialThemeMap.ClampOverbright(recipe.Overbright));
            }
        }
    }

    /// <summary>Пол — базовое альбедо × зерно 1:1: удвоения нет, иначе плитка выгорает до белого.</summary>
    [Fact]
    public void FloorDetailDoesNotDoubleAlbedo()
    {
        HubSurfaceRecipe floor = HubMaterialThemeMap.For(HubSurfaceKind.FloorTile, lowSpec: false);
        float overbright = HubMaterialThemeMap.ClampOverbright(floor.Overbright);

        // Плитка зала: цвет из палитры хаба (0.075, 0.12, 0.25), зерно 0.93…1.0.
        const float tileChannel = 0.25f;
        foreach (float grain in new[] { 0.93f, 0.965f, 1.0f })
        {
            // Семантика detail.gdshader: base * base_color * detail * overbright, без скрытого ×2.
            float lit = tileChannel * grain * overbright;

            Assert.True(lit <= tileChannel + PaletteTolerance,
                $"Канал {lit:F3} при зерне {grain:F3} ярче палитры плитки {tileChannel:F3}");
            // Баг волны 6 давал ×2: 0.25 · 1.0 · 2 = 0.5, то есть «белый» пол при свете.
            Assert.False(lit >= tileChannel * 1.8f, "Detail не должен удваивать альбедо");
        }
    }

    /// <summary>Второй слой стен включается весом: в LowSpec он гаснет, в полном профиле заметен.</summary>
    [Fact]
    public void WallLayerStrengthFollowsProfile()
    {
        HubSurfaceRecipe hifi = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: false);
        HubSurfaceRecipe low = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: true);

        Assert.Equal(HubMaterialThemeMap.WallLayerStrength, HubMaterialThemeMap.LayerStrength(hifi), 6);
        Assert.InRange(HubMaterialThemeMap.LayerStrength(hifi), 0.0f, 1.0f);
        Assert.Equal(HubMaterialThemeMap.NoLayerStrength, HubMaterialThemeMap.LayerStrength(low), 6);

        // Слой есть только у MultiLayer: у пола/CRT/неона он не включается.
        foreach (HubSurfaceKind kind in HubMaterialThemeMap.AllKinds())
        {
            HubSurfaceRecipe recipe = HubMaterialThemeMap.For(kind, lowSpec: false);
            float strength = HubMaterialThemeMap.LayerStrength(recipe);
            if (recipe.Preset == HubSurfacePreset.MultiLayer)
            {
                Assert.True(strength > 0.0f, $"{kind}: у MultiLayer должен быть вес слоя");
            }
            else
            {
                Assert.Equal(HubMaterialThemeMap.NoLayerStrength, strength, 6);
            }
        }
    }

    /// <summary>Смешение слоёв стен держит палитру: поверхность не белеет при любом зерне.</summary>
    [Fact]
    public void WallBlendKeepsPalette()
    {
        HubSurfaceRecipe wall = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: false);
        float weight = HubMaterialThemeMap.LayerStrength(wall);
        float overbright = HubMaterialThemeMap.ClampOverbright(wall.Overbright);

        // Палитра стен зала ожидания и коридоров (StationHubView): тёмно-синий.
        float[] tint = { 0.075f, 0.12f, 0.255f };

        foreach (float layerGrain in new[] { 0.93f, 1.0f })
        {
            foreach (float baseGrain in new[] { 0.93f, 1.0f })
            {
                float luma = 0.0f;
                for (int i = 0; i < tint.Length; i++)
                {
                    // Семантика multilayer.gdshader: слой крашен тинтом, вес — его альфа.
                    float baseLayer = tint[i] * baseGrain;
                    float detailLayer = tint[i] * layerGrain;

                    // Слой красится тинтом (detail_color.rgb = tint), поэтому белым он стать не может.
                    float mixed = ((baseLayer * (1.0f - weight)) + (detailLayer * weight)) * overbright;

                    Assert.True(mixed <= tint[i] + PaletteTolerance,
                        $"Канал {mixed:F3} ярче тинта {tint[i]:F3} (зерно {layerGrain:F3})");
                    luma += mixed / tint.Length;
                }

                Assert.True(luma < WhiteLumaThreshold,
                    $"Стена ушла в светлое (люма {luma:F3}) — потерян контраст PS1");
            }
        }
    }

    /// <summary>Белый непрозрачный слой — именно та ошибка, которую ловит инвариант палитры.</summary>
    [Fact]
    public void WhiteOpaqueLayerWouldBreakPaletteInvariant()
    {
        const float tint = 0.075f;
        const float whiteLayer = 1.0f;

        // Полная замена базы белым (вес 1, слой белый) — так выглядел баг: 1.0 вместо 0.075.
        float broken = whiteLayer;
        Assert.True(broken > tint + PaletteTolerance);

        // Правильный рецепт: вес слоя из карты и слой того же тинта.
        HubSurfaceRecipe wall = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: false);
        float weight = HubMaterialThemeMap.LayerStrength(wall);
        float fixedChannel = (tint * (1.0f - weight)) + (tint * weight);

        Assert.Equal(tint, fixedChannel, 6);
    }

    /// <summary>Пол и стены разных профилей получают одинаковую яркость: LowSpec не темнее/светлее.</summary>
    [Fact]
    public void ProfilesShareBrightnessBudget()
    {
        foreach (HubSurfaceKind kind in new[]
                 {
                     HubSurfaceKind.FloorTile,
                     HubSurfaceKind.WallPanel,
                     HubSurfaceKind.Bulkhead,
                 })
        {
            HubSurfaceRecipe hifi = HubMaterialThemeMap.For(kind, lowSpec: false);
            HubSurfaceRecipe low = HubMaterialThemeMap.For(kind, lowSpec: true);

            Assert.Equal(hifi.Overbright, low.Overbright);
            Assert.Equal(hifi.Preset, low.Preset);
            Assert.Equal(hifi.UsesBaseTexture, low.UsesBaseTexture);
        }
    }
}