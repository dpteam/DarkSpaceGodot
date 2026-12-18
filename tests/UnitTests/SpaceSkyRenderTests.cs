using System;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Visuals;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты звёздного неба полёта: <c>space_sky.gdshader</c> объявляет ровно те юниформы, которые
/// выставляет <c>SystemFlightView</c>, звёзды многослойные и антиалиасные, галактическая полоса на
/// месте, а в космосе нет «белых линий» (пыль — круглые искры, а не вытянутые штрихи).
/// Тесты читают исходники, чтобы не тянуть движок в unit-тесты.
/// </summary>
public sealed class SpaceSkyRenderTests
{
    private const string SkyShaderPath = "assets/shaders/space_sky.gdshader";
    private const string FlightViewPath = "src/Gameplay/Ship/SystemFlightView.cs";
    private const string FlightViewStarfieldPath = "src/Gameplay/Ship/SystemFlightView.Starfield.cs";
    private const string FlightViewQualityPath = "src/Gameplay/Ship/SystemFlightView.Quality.cs";
    private const string FlightSurfacePath = "src/Gameplay/Ship/SystemFlightView.Surface.cs";

    private static readonly string[] StarUniforms =
    {
        "seed",
        "star_density",
        "low_spec",
        "star_layer_density",
        "star_layer_cells",
        "star_layer_size",
        "star_layer_brightness",
        "star_layer_temperature",
        "star_layer_parallax",
        "star_parallax",
        "star_pixel_angle",
        "star_min_pixels",
    };

    [Fact]
    public void ShaderDeclaresEveryStarUniformTheFlightViewSets()
    {
        string shader = ReadSource(SkyShaderPath);
        string starfield = ReadSource(FlightViewStarfieldPath);
        string quality = ReadSource(FlightViewQualityPath);

        Assert.Contains("shader_type sky;", shader, StringComparison.Ordinal);
        foreach (string uniform in StarUniforms)
        {
            Assert.Contains("uniform ", shader, StringComparison.Ordinal);
            Assert.Contains(" " + uniform + " ", shader, StringComparison.Ordinal);
            string quoted = "\"" + uniform + "\"";
            Assert.True(
                starfield.Contains(quoted, StringComparison.Ordinal) || quality.Contains(quoted, StringComparison.Ordinal),
                $"Юниформа {uniform} нет ни в одном месте SystemFlightView");
        }
    }

    [Fact]
    public void ShaderKeepsNebulaAndGalaxyBand()
    {
        string shader = ReadSource(SkyShaderPath);

        // Туманность и Млечный Путь не переделывались: широкий пояс с разломами и звёздной пылью.
        Assert.Contains("nebula_strength", shader, StringComparison.Ordinal);
        Assert.Contains("galaxy_strength", shader, StringComparison.Ordinal);
        Assert.Contains("mw_band", shader, StringComparison.Ordinal);
        Assert.Contains("mw_halo", shader, StringComparison.Ordinal);
        Assert.Contains("sdust_grid", shader, StringComparison.Ordinal);
        Assert.Contains("MW_COOL", shader, StringComparison.Ordinal);
        Assert.Contains("EYEDIR", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void ShaderIsDeterministicProceduralAndAssetFree()
    {
        string shader = StripComments(ReadSource(SkyShaderPath));

        // Никакой анимации по TIME и никаких текстур/ассетов: небо считается из seed и EYEDIR.
        Assert.DoesNotContain("TIME", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("res://", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("texture(", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("SourceTexture", shader, StringComparison.Ordinal);
        Assert.Contains("hash13", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void ShaderDrawsThreeTemperatureColouredStarLayers()
    {
        string shader = ReadSource(SkyShaderPath);

        int calls = CountOccurrences(shader, "star_layer(dir,");
        Assert.Equal(3, calls);
        // Дальняя оболочка считается только вне LowSpec.
        int lowSpecGate = shader.IndexOf("if (!low)", StringComparison.Ordinal);
        int farLayer = shader.IndexOf("star_layer_cells.z", StringComparison.Ordinal);
        Assert.True(lowSpecGate >= 0 && farLayer > lowSpecGate, "Дальняя оболочка должна быть за проверкой low_spec");

        // Цвет звезды — из температуры чёрного тела, а не из одной палитры.
        Assert.Contains("star_temperature_color(", shader, StringComparison.Ordinal);
        Assert.Contains("STAR_TEMPERATURE_LOW", shader, StringComparison.Ordinal);
        Assert.Contains("STAR_TEMPERATURE_SPAN", shader, StringComparison.Ordinal);
        // Звезда смещена внутри ячейки: иначе на небе видна правильная решётка.
        Assert.Contains("vec3 center = vec3(0.5) +", shader, StringComparison.Ordinal);
        // Размер и яркость звезды — из хэшей ячейки (разброс величин).
        Assert.Contains("float magnitude = pow(hash13(", shader, StringComparison.Ordinal);
        Assert.Contains("STAR_HALO_THRESHOLD", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void ShaderStarsAreAntiAliasedAndParallaxed()
    {
        string shader = StripComments(ReadSource(SkyShaderPath));

        // Субпиксельная звезда тускнеет по минимальному следу (энергосбережение), а не мигает.
        Assert.Contains("star_pixel_angle", shader, StringComparison.Ordinal);
        Assert.Contains("star_min_pixels", shader, StringComparison.Ordinal);
        Assert.Contains("float footprint = max(radius, min_footprint_cells);", shader, StringComparison.Ordinal);
        Assert.Contains("float energy = (radius * radius) / (footprint * footprint);", shader, StringComparison.Ordinal);
        // Профиль звезды — мягкая гауссиана, а не жёсткий диск (диск в 1–3 px читается квадратом).
        Assert.Contains("float core = exp(", shader, StringComparison.Ordinal);
        // Глубина: оболочки смещаются против движения с разным весом.
        Assert.Contains("star_parallax * parallax_weight", shader, StringComparison.Ordinal);
        // Полос/штрихов в небе не осталось.
        Assert.DoesNotContain("streak", shader, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FlightDustIsRoundMoteNotStreak()
    {
        string view = ReadSource(FlightViewPath);

        // Пыль — процедурная круглая искра с равным масштабом по осям.
        Assert.Contains("new SphereMesh { Radius = 0.5f, Height = 1.0f, RadialSegments = 6, Rings = 3 }", view, StringComparison.Ordinal);
        Assert.Contains("Basis.Identity.Scaled(Vector3.One * radius)", view, StringComparison.Ordinal);
        Assert.Contains("DustAngularRadius", view, StringComparison.Ordinal);

        // Вытянутых «белых линий» больше нет: ни боксов, ни штрихов, ни ориентации по скорости.
        Assert.DoesNotContain("DustStreak", view, StringComparison.Ordinal);
        Assert.DoesNotContain("DustAngularThickness", view, StringComparison.Ordinal);
        Assert.DoesNotContain("DustAngularLength", view, StringComparison.Ordinal);
        Assert.DoesNotContain("dustOrientation", view, StringComparison.Ordinal);
        Assert.DoesNotContain("BoxMesh { Size = new Vector3(1.0f, 1.0f, 1.0f) }", view, StringComparison.Ordinal);
        // Пыль по-прежнему скрыта в суперкруизе/«Каскадёре»/посадке.
        Assert.Contains("s.Supercruise", view, StringComparison.Ordinal);
        Assert.Contains("FlightSpeedMode.Cascade", view, StringComparison.Ordinal);
    }

    [Fact]
    public void SpaceSkyShadingRunsOnlyInVacuum()
    {
        string starfield = ReadSource(FlightViewStarfieldPath);
        string view = ReadSource(FlightViewPath);
        string surface = ReadSource(FlightSurfacePath);

        // Параллакс/антиалиасинг неба обновляются только вне полосы посадки и вне поверхности.
        Assert.Contains("_currentBand == FlightRenderBand.Landing", starfield, StringComparison.Ordinal);
        Assert.Contains("s.Landing.Phase != LandingPhase.None", starfield, StringComparison.Ordinal);
        Assert.Contains("SetShaderParameter(UniformStarParallax, Vector3.Zero)", starfield, StringComparison.Ordinal);
        // Кадр поверхности подменяет окружение целиком — звёздное небо в посадку не протекает.
        Assert.Contains("_flightEnvironment.Environment = _surfaceWorld.Environment", surface, StringComparison.Ordinal);
        Assert.Contains("_flightEnvironment.Environment = _flightSpaceEnvironment", surface, StringComparison.Ordinal);
        // Обновление неба вызвано из покадрового пути рядом с пылью, а не из правил симуляции.
        Assert.Contains("UpdateStarfieldShading(present, delta)", view, StringComparison.Ordinal);
    }

    [Fact]
    public void QualityPlanRebuildsStarfieldLayersForLowSpec()
    {
        string quality = ReadSource(FlightViewQualityPath);
        string starfield = ReadSource(FlightViewStarfieldPath);

        Assert.Contains("ApplyStarfieldPlan(plan.LowSpecShaders)", quality, StringComparison.Ordinal);
        Assert.Contains("StarfieldPlan.Create(", starfield, StringComparison.Ordinal);
        Assert.Contains("StarfieldRenderMath.MinPixelFootprint", starfield, StringComparison.Ordinal);
    }

    [Fact]
    public void PixelAngleGrowsWhenRenderBufferShrinks()
    {
        double hd = StarfieldRenderMath.PixelAngleRadians(70.0, 1080.0);
        double halfBuffer = StarfieldRenderMath.PixelAngleRadians(70.0, 540.0);

        Assert.InRange(hd, 0.0011, 0.0012);
        Assert.Equal(hd * 2.0, halfBuffer, 12);
        // Мусорные входы не дают деления на ноль и NaN.
        Assert.True(StarfieldRenderMath.PixelAngleRadians(double.NaN, 0.0) > 0.0);
        Assert.True(StarfieldRenderMath.PixelAngleRadians(0.0, 1080.0) > 0.0);
        Assert.True(StarfieldRenderMath.MinPixelFootprint(lowSpec: true) > StarfieldRenderMath.MinPixelFootprint(lowSpec: false));
    }

    [Fact]
    public void ParallaxIsBoundedAndFollowsVelocityDirection()
    {
        var velocity = new Vector3D(0.0, 0.01, 0.0);
        Vector3D parallax = StarfieldRenderMath.Parallax(velocity, 0.02);

        Assert.InRange(parallax.Length, 0.0, StarfieldRenderMath.MaxParallaxRadians);
        Assert.Equal(0.5, parallax.Y / StarfieldRenderMath.MaxParallaxRadians, 6);
        Assert.Equal(0.0, parallax.X, 12);
        Assert.Equal(0.0, parallax.Z, 12);

        // Предел скорости не пробивается даже на суперкруизе.
        Vector3D extreme = StarfieldRenderMath.Parallax(new Vector3D(4.0, 0.0, 0.0), 0.02);
        Assert.InRange(extreme.Length, StarfieldRenderMath.MaxParallaxRadians - 1e-9, StarfieldRenderMath.MaxParallaxRadians);
        // Нулевая скорость и нулевой лимит — без смещения.
        Assert.Equal(Vector3D.Zero, StarfieldRenderMath.Parallax(Vector3D.Zero, 0.02));
        Assert.Equal(Vector3D.Zero, StarfieldRenderMath.Parallax(velocity, 0.0));
    }

    [Fact]
    public void ParallaxSmoothingConvergesWithoutOvershoot()
    {
        var target = new Vector3D(0.004, 0.0, 0.0);
        Vector3D current = Vector3D.Zero;

        Assert.Equal(Vector3D.Zero, StarfieldRenderMath.Smooth(current, target, 0.0));
        for (int frame = 0; frame < 120; frame++)
        {
            Vector3D next = StarfieldRenderMath.Smooth(current, target, 1.0 / 60.0);
            Assert.True(next.X >= current.X && next.X <= target.X, "Сглаживание не должно перелетать цель");
            current = next;
        }

        Assert.InRange(current.X, target.X * 0.99, target.X);
        Assert.Equal(target.X, StarfieldRenderMath.Smooth(current, target, 10.0).X, 9);
    }

    /// <summary>Убирает строчные комментарии: проверки «ничего не осталось» не должны ловить прозу.</summary>
    private static string StripComments(string source)
    {
        var builder = new System.Text.StringBuilder(source.Length);
        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (string line in lines)
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            builder.Append(comment >= 0 ? line[..comment] : line);
            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static int CountOccurrences(string text, string needle)
    {
        int count = 0;
        int index = text.IndexOf(needle, StringComparison.Ordinal);
        while (index >= 0)
        {
            count++;
            index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal);
        }

        return count;
    }

    private static string ReadSource(string relativePath)
    {
        string path = Path.Combine(RequireRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string RequireRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}
