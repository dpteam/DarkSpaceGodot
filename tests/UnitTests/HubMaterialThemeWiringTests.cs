using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты подключения пресетов к 3D-хабу: тема используется точечно (CRT, неон, пол/стены,
/// стекло, аддитивное свечение), LowSpec не тянет тяжёлых слоёв, а при отсутствии общего шейдера
/// материал деградирует в <c>StandardMaterial3D</c>, не ломая сборку зала.
/// </summary>
/// <remarks>
/// Тесты читают исходники (как <c>VisualEffectsApplicationTests</c>): unit-проект не тянет Godot,
/// а проверять надо именно точки подключения в presentation-слое. Headless-смоук самого хаба
/// требует установленного Godot 4.7.1 .NET — он выполняется вручную (см. отчёт/MEMORY.md).
/// </remarks>
public sealed class HubMaterialThemeWiringTests
{
    [Fact]
    public void ThemeIsBuiltFromPlatformProfileOnceAndUsedByHub()
    {
        string world = ReadSource("src/Gameplay/Station/StationHubView.World.cs");

        int built = world.IndexOf("_built = true;", StringComparison.Ordinal);
        int created = world.IndexOf("_materialTheme = HubMaterialTheme.CreateForPlatform();", StringComparison.Ordinal);
        int buildConcourse = world.IndexOf("BuildConcourse();", StringComparison.Ordinal);
        Assert.True(created >= 0, "Хаб должен собирать тему материалов в EnsureBuilt");
        Assert.True(created > built && created < buildConcourse,
            "Тема должна создаваться в начале EnsureBuilt — до сборки зала");

        Assert.Contains("private HubMaterialTheme _materialTheme", world, StringComparison.Ordinal);
    }

    [Fact]
    public void HubUsesPresetsForCrtNeonFloorWallsGlassAndGlow()
    {
        string world = ReadSource("src/Gameplay/Station/StationHubView.World.cs");
        string labs = ReadSource("src/Gameplay/Station/StationHubView.Labs.cs");
        string crt = ReadSource("src/Gameplay/Station/HubCrtScreen.cs");

        // CRT: контент экрана берёт пресет из самого экрана, свечение — отдельный Add.
        Assert.Contains("_materialTheme.Screen(screen.SurfaceKind, view.GetTexture())", world, StringComparison.Ordinal);
        Assert.Contains("HubSurfaceKind.CrtGlow", world, StringComparison.Ordinal);
        Assert.Contains("public HubSurfaceKind SurfaceKind => HubSurfaceKind.CrtScreen;", crt, StringComparison.Ordinal);

        // Неон/вывески: Unshaded-помощник больше не собирает материал сам, а идёт через пресет Color.
        Assert.Contains("private Material Unshaded(Color color)", world, StringComparison.Ordinal);
        Assert.Contains("_materialTheme.Surface(HubSurfaceKind.NeonSign, color)", world, StringComparison.Ordinal);

        // Пол/стены: Detail (вершинные цвета плитки) и MultiLayer (панели отсеков).
        Assert.Contains("_materialTheme.VertexColorSurface(HubSurfaceKind.FloorTile)", world, StringComparison.Ordinal);
        Assert.Contains("_materialTheme.Surface(HubSurfaceKind.WallPanel, wallColor)", world, StringComparison.Ordinal);
        Assert.Contains("_materialTheme.Surface(HubSurfaceKind.WallPanel, wall)", world, StringComparison.Ordinal);

        // Стекло: пробирки научного поста — Translucent.
        Assert.Contains("_materialTheme.Surface(HubSurfaceKind.WindowGlass", labs, StringComparison.Ordinal);

        // Глоу-билборды — пресет Add через тему.
        Assert.Contains("_materialTheme.Glow(texture, tint, billboard)", world, StringComparison.Ordinal);
    }

    [Fact]
    public void FloorMeshHasUvsSoDetailLayerTilesInMeters()
    {
        string world = ReadSource("src/Gameplay/Station/StationHubView.World.cs");

        Assert.Contains("var uvs = new List<Vector2>();", world, StringComparison.Ordinal);
        Assert.Contains("Mesh.ArrayType.TexUV", world, StringComparison.Ordinal);
        Assert.Contains("uvs.Add(new Vector2(p0.X, p0.Z));", world, StringComparison.Ordinal);
    }

    [Fact]
    public void InvisiblePresetHidesAnchorInsteadOfDrawingIt()
    {
        string world = ReadSource("src/Gameplay/Station/StationHubView.World.cs");
        string theme = ReadSource("src/Gameplay/Station/HubMaterialTheme.cs");

        Assert.Contains("_materialTheme.ApplyInvisible(_windowPlanet);", world, StringComparison.Ordinal);
        Assert.Contains("mesh.Visible = recipe.IsDrawn;", theme, StringComparison.Ordinal);
        Assert.Contains("ShadowCastingSetting.Off", theme, StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeFallsBackToStandardMaterialWhenSharedShaderIsMissing()
    {
        string theme = ReadSource("src/Gameplay/Station/HubMaterialTheme.cs");

        Assert.Contains("MaterialPresets.ShaderDirectory", theme, StringComparison.Ordinal);
        Assert.Contains("ResourceLoader.Exists(path)", theme, StringComparison.Ordinal);
        Assert.Contains("MaterialPresets.LoadShaderMaterial(recipe.ShaderName)", theme, StringComparison.Ordinal);
        Assert.Contains("?? BuildStandard(recipe, tint, texture, vertexColor, billboard)", theme, StringComparison.Ordinal);
        Assert.Contains("private Material BuildStandard(", theme, StringComparison.Ordinal);

        // Общие хелперы контракта — единственный способ ставить флаги пресета.
        Assert.Contains("MaterialPresets.SetFullBright(material, recipe.FullBright)", theme, StringComparison.Ordinal);
        Assert.Contains("MaterialPresets.SetDoubleSided(material, recipe.DoubleSided)", theme, StringComparison.Ordinal);
        Assert.Contains(
            "MaterialPresets.SetOverbright(material, HubMaterialThemeMap.ClampOverbright(recipe.Overbright))",
            theme,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Палитра поверхностей: слой стен красится тинтом и включается весом, а плитка пола
    /// умножается на вершинный цвет — иначе пол/стены выглядят белыми (регрессия волны 6).
    /// </summary>
    [Fact]
    public void WallLayerIsTintedAndFloorKeepsVertexColors()
    {
        string theme = ReadSource("src/Gameplay/Station/HubMaterialTheme.cs");

        Assert.Contains("HubMaterialThemeMap.LayerStrength(recipe)", theme, StringComparison.Ordinal);
        Assert.Contains("new Color(tint.R, tint.G, tint.B, layerStrength)", theme, StringComparison.Ordinal);
        Assert.Contains("MaterialPresets.UseVertexColorParam", theme, StringComparison.Ordinal);
        Assert.Contains("HubMaterialThemeMap.ClampOverbright(recipe.Overbright)", theme, StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeKeepsLowSpecBudgetAndDeterminism()
    {
        string theme = ReadSource("src/Gameplay/Station/HubMaterialTheme.cs");

        // Ноль экранных/кубических текстур и тяжёлых слоёв — только цвет/зерно.
        Assert.DoesNotContain("SCREEN_TEXTURE", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("DEPTH_TEXTURE", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("hint_screen_texture", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("Cubemap", theme, StringComparison.Ordinal);

        // Детерминизм: никакого System.Random/часов в процедурной текстуре зерна.
        Assert.DoesNotContain("System.Random", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", theme, StringComparison.Ordinal);

        // LowSpec доезжает до карты пресетов и не добавляет draw calls: материалы кэшируются.
        Assert.Contains("HubMaterialThemeMap.For(kind, LowSpec)", theme, StringComparison.Ordinal);
        Assert.Contains("_cache.TryGetValue(key, out Material? cached)", theme, StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeDoesNotAddScenesOrLoadingScreens()
    {
        string theme = ReadSource("src/Gameplay/Station/HubMaterialTheme.cs");
        string world = ReadSource("src/Gameplay/Station/StationHubView.World.cs");

        Assert.DoesNotContain("PackedScene", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("ChangeScene", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("ChangeScene", world, StringComparison.Ordinal);
        Assert.DoesNotContain("LoadingScreen", theme, StringComparison.Ordinal);
    }

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Gameplay", "Station")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/Gameplay/Station.");
    }
}