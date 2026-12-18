using System;
using DarkSpace.Core.Station;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Карта «элемент 3D-хаба → пресет материала»: маппинг, флаги Serious-семантики и бюджет LowSpec.
/// </summary>
/// <remarks>
/// Тесты чистые (ядро, без Godot): проверяют ту самую таблицу, из которой
/// <c>HubMaterialTheme</c> собирает материалы существующих мешей хаба.
/// </remarks>
public sealed class HubMaterialThemeMapTests
{
    /// <summary>Все объявленные элементы хаба получают рецепт «про себя».</summary>
    [Fact]
    public void EveryKindMapsToItsOwnRecipe()
    {
        HubSurfaceKind[] kinds = HubMaterialThemeMap.AllKinds();
        Assert.Equal(9, kinds.Length);

        foreach (HubSurfaceKind kind in kinds)
        {
            foreach (bool lowSpec in new[] { true, false })
            {
                HubSurfaceRecipe recipe = HubMaterialThemeMap.For(kind, lowSpec);
                Assert.Equal(kind, recipe.Kind);
                Assert.False(string.IsNullOrWhiteSpace(recipe.ShaderName));
                Assert.EndsWith(".gdshader", recipe.ShaderFileName, StringComparison.Ordinal);
                Assert.DoesNotContain("/", recipe.ShaderFileName, StringComparison.Ordinal);
                Assert.DoesNotContain("\\", recipe.ShaderFileName, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// CRT-контент — Base с full bright: текстура вьюпорта уходит в эмиссию 1:1.
    /// Пресет Color текстуру не выбирает и нарисовал бы белый прямоугольник вместо табло.
    /// </summary>
    [Fact]
    public void CrtScreenStaysFullBrightTextureAtUnitBrightness()
    {
        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(HubSurfaceKind.CrtScreen, lowSpec: true);

        Assert.Equal(HubSurfacePreset.Base, recipe.Preset);
        Assert.True(recipe.FullBright);
        Assert.True(recipe.UsesBaseTexture);
        Assert.False(recipe.AdditiveBlend);
        Assert.False(recipe.AlphaBlend);
        Assert.True(recipe.WritesDepth);
        Assert.Equal(HubMaterialThemeMap.MinOverbright, recipe.Overbright);
        Assert.Equal(1, recipe.TextureSampleCount);
    }

    /// <summary>Свечение CRT — аддитивный слой без записи глубины (SRC_ALPHA, ONE).</summary>
    [Fact]
    public void CrtGlowIsAdditiveWithoutDepthWrite()
    {
        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(HubSurfaceKind.CrtGlow, lowSpec: false);

        Assert.Equal(HubSurfacePreset.Add, recipe.Preset);
        Assert.True(recipe.AdditiveBlend);
        Assert.False(recipe.AlphaBlend);
        Assert.False(recipe.WritesDepth);
        Assert.True(recipe.DoubleSided);
        Assert.True(recipe.FullBright);
    }

    /// <summary>Неон и вывески — Color full bright, палитра хаба не переярчается.</summary>
    [Fact]
    public void NeonSignsAreColorFullBrightWithoutOverbright()
    {
        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(HubSurfaceKind.NeonSign, lowSpec: true);

        Assert.Equal(HubSurfacePreset.Color, recipe.Preset);
        Assert.True(recipe.FullBright);
        Assert.False(recipe.AdditiveBlend);
        Assert.Equal(1.0f, recipe.Overbright, 6);
        Assert.Equal(0, recipe.TextureSampleCount);
    }

    /// <summary>Голограммы/ореолы — Add, окна и стекло — Translucent без записи глубины.</summary>
    [Fact]
    public void HologramIsAddAndGlassIsTranslucent()
    {
        HubSurfaceRecipe hologram = HubMaterialThemeMap.For(HubSurfaceKind.Hologram, lowSpec: true);
        Assert.Equal(HubSurfacePreset.Add, hologram.Preset);
        Assert.True(hologram.AdditiveBlend);
        Assert.False(hologram.WritesDepth);
        Assert.True(hologram.UsesBaseTexture);

        HubSurfaceRecipe glass = HubMaterialThemeMap.For(HubSurfaceKind.WindowGlass, lowSpec: true);
        Assert.Equal(HubSurfacePreset.Translucent, glass.Preset);
        Assert.True(glass.AlphaBlend);
        Assert.False(glass.AdditiveBlend);
        Assert.False(glass.WritesDepth);
        Assert.True(glass.DoubleSided);
    }

    /// <summary>Пол — Detail (одна выборка текстуры), стены и панели — MultiLayer с тайлингом.</summary>
    [Fact]
    public void FloorUsesDetailAndWallsUseMultiLayerWithTiling()
    {
        HubSurfaceRecipe floor = HubMaterialThemeMap.For(HubSurfaceKind.FloorTile, lowSpec: false);
        Assert.Equal(HubSurfacePreset.Detail, floor.Preset);
        Assert.True(floor.UsesBaseTexture);
        Assert.Equal(1, floor.TextureSampleCount);
        Assert.Equal(HubMaterialThemeMap.FloorTiling, floor.BaseTiling, 6);

        HubSurfaceRecipe wall = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: false);
        Assert.Equal(HubSurfacePreset.MultiLayer, wall.Preset);
        Assert.True(wall.UsesDetailLayer);
        Assert.Equal(2, wall.TextureSampleCount);
        Assert.True(wall.DetailTiling > wall.BaseTiling, "Второй слой стен должен тайлиться мельче первого");
    }

    /// <summary>LowSpec экономит выборку текстуры у стен, но ничего не выключает в геометрии.</summary>
    [Fact]
    public void LowSpecDropsWallSecondLayerWithoutExtraDrawCalls()
    {
        HubSurfaceRecipe hifi = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: false);
        HubSurfaceRecipe low = HubMaterialThemeMap.For(HubSurfaceKind.WallPanel, lowSpec: true);

        Assert.True(hifi.UsesDetailLayer);
        Assert.False(low.UsesDetailLayer);
        Assert.Equal(1, low.TextureSampleCount);
        Assert.Equal(hifi.Preset, low.Preset);
    }

    /// <summary>Хаб не тянет отражения/блик-слои ни в одном профиле (Compatibility/ANGLE).</summary>
    [Fact]
    public void NoProfileUsesReflectionOrSpecularLayers()
    {
        foreach (HubSurfaceKind kind in HubMaterialThemeMap.AllKinds())
        {
            foreach (bool lowSpec in new[] { true, false })
            {
                HubSurfaceRecipe recipe = HubMaterialThemeMap.For(kind, lowSpec);
                Assert.False(recipe.UsesReflection, $"{kind} не должен тянуть отражения");
                Assert.InRange(recipe.TextureSampleCount, 0, 2);
                Assert.InRange(recipe.Overbright, HubMaterialThemeMap.MinOverbright, HubMaterialThemeMap.MaxOverbright);
            }
        }
    }

    /// <summary>Невидимый якорь не рисуется и не пишет глубину.</summary>
    [Fact]
    public void InvisibleAnchorIsNotDrawn()
    {
        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(HubSurfaceKind.InvisibleAnchor, lowSpec: true);

        Assert.Equal(HubSurfacePreset.Invisible, recipe.Preset);
        Assert.False(recipe.IsDrawn);
        Assert.False(recipe.WritesDepth);
        Assert.False(recipe.FullBright);
    }

    /// <summary>Переборка остаётся обычным лит-материалом без слоёв (мебель/корпус не дорожают).</summary>
    [Fact]
    public void BulkheadStaysPlainLitBase()
    {
        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(HubSurfaceKind.Bulkhead, lowSpec: false);

        Assert.Equal(HubSurfacePreset.Base, recipe.Preset);
        Assert.True(recipe.WritesDepth);
        Assert.False(recipe.FullBright);
        Assert.Equal(0, recipe.TextureSampleCount);
    }

    /// <summary>Таблица детерминирована: один и тот же вход даёт тот же рецепт.</summary>
    [Fact]
    public void MappingIsDeterministic()
    {
        foreach (HubSurfaceKind kind in HubMaterialThemeMap.AllKinds())
        {
            Assert.Equal(HubMaterialThemeMap.For(kind, false), HubMaterialThemeMap.For(kind, false));
            Assert.Equal(HubMaterialThemeMap.For(kind, true), HubMaterialThemeMap.For(kind, true));
        }
    }

    /// <summary>Неизвестный элемент падает в безопасную переборку, а не в исключение.</summary>
    [Fact]
    public void UnknownKindFallsBackToBulkhead()
    {
        HubSurfaceRecipe unknown = HubMaterialThemeMap.For((HubSurfaceKind)999, lowSpec: true);

        Assert.Equal(HubMaterialThemeMap.For(HubSurfaceKind.Bulkhead, lowSpec: true), unknown);
    }
}