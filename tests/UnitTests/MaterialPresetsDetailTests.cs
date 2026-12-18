using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракт двухслойных пресетов материала: <c>detail.gdshader</c> (база × деталь) и
/// <c>multilayer.gdshader</c> (два слоя с alpha-mix), плюс partial-методы
/// <c>MaterialPresets.Detail</c>/<c>MultiLayer</c> в <c>src/UI/Rendering/MaterialPresets.Detail.cs</c>.
/// </summary>
/// <remarks>
/// Тесты читают исходники, а не запускают движок: Godot-типы недоступны в unit-тестах, а проверять надо
/// именно контракт (uniform'ы, режимы рендера, формулы слоёв, кламп тайлинга, отсутствие тяжёлых
/// screen/depth-выборок для LowSpec/H700).
/// </remarks>
public sealed class MaterialPresetsDetailTests
{
    private const string ContractPath = "src/UI/Rendering/MaterialPresets.cs";
    private const string PresetsPath = "src/UI/Rendering/MaterialPresets.Detail.cs";
    private const string DetailShaderPath = "assets/shaders/materials/detail.gdshader";
    private const string MultiLayerShaderPath = "assets/shaders/materials/multilayer.gdshader";

    private static readonly string[] DetailUniforms =
    {
        "base_texture",
        "detail_texture",
        "base_color",
        "detail_color",
        "detail_tiling",
        "double_sided",
        "full_bright",
        "use_vertex_color",
        "overbright",
    };

    private static readonly string[] MultiLayerUniforms =
    {
        "base_texture",
        "detail_texture",
        "base_color",
        "detail_color",
        "base_tiling",
        "detail_tiling",
        "double_sided",
        "full_bright",
        "overbright",
    };

    [Fact]
    public void ShadersDeclareEveryContractUniform()
    {
        string contract = ReadSource(ContractPath);

        foreach ((string path, string[] uniforms) in new[]
                 {
                     (DetailShaderPath, DetailUniforms),
                     (MultiLayerShaderPath, MultiLayerUniforms),
                 })
        {
            string shader = ReadSource(path);
            Assert.Contains("shader_type spatial;", shader, StringComparison.Ordinal);

            foreach (string uniform in uniforms)
            {
                Assert.Contains("uniform ", shader, StringComparison.Ordinal);
                Assert.Contains(" " + uniform + " ", shader, StringComparison.Ordinal);
                // Имя юниформы обязано совпадать с константой общего контракта.
                Assert.Contains("\"" + uniform + "\"", contract, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void PresetsSetEveryUniformTheShadersDeclare()
    {
        string presets = ReadSource(PresetsPath);

        Assert.Contains("namespace DarkSpace.UI.Rendering;", presets, StringComparison.Ordinal);
        Assert.Contains("public static partial class MaterialPresets", presets, StringComparison.Ordinal);

        string[] parameterConstants =
        {
            "BaseTextureParam",
            "DetailTextureParam",
            "BaseColorParam",
            "DetailColorParam",
            "BaseTilingParam",
            "DetailTilingParam",
        };

        foreach (string constant in parameterConstants)
        {
            Assert.Contains(constant, presets, StringComparison.Ordinal);
        }

        // Флаги и overbright ставятся общими хелперами контракта, а не дублирующими SetShaderParameter.
        Assert.Contains("SetDoubleSided(material, doubleSided);", presets, StringComparison.Ordinal);
        Assert.Contains("SetFullBright(material, fullBright);", presets, StringComparison.Ordinal);
        Assert.Contains("SetOverbright(material, overbright);", presets, StringComparison.Ordinal);

        // Шейдеры грузятся по имени из общего каталога res://assets/shaders/materials/.
        Assert.Contains("LoadShaderMaterial(DetailShaderName)", presets, StringComparison.Ordinal);
        Assert.Contains("LoadShaderMaterial(MultiLayerShaderName)", presets, StringComparison.Ordinal);
        Assert.Contains("public const string DetailShaderName = \"detail\";", presets, StringComparison.Ordinal);
        Assert.Contains("public const string MultiLayerShaderName", presets, StringComparison.Ordinal);
        Assert.Contains("\"multilayer\";", presets, StringComparison.Ordinal);
    }

    [Fact]
    public void TilingIsClampedToSafeRange()
    {
        string presets = ReadSource(PresetsPath);
        string detail = ReadSource(DetailShaderPath);
        string multiLayer = ReadSource(MultiLayerShaderPath);

        // 0.01…64: ниже — текстура «размазывается», выше — деталь вырождается в мерцающий шум на 640×480.
        Assert.Contains("public const float MinTiling = 0.01f;", presets, StringComparison.Ordinal);
        Assert.Contains("public const float MaxTiling = 64.0f;", presets, StringComparison.Ordinal);
        Assert.Contains("Mathf.Clamp(tiling, MinTiling, MaxTiling)", presets, StringComparison.Ordinal);
        Assert.Contains("ClampTiling(tiling)", presets, StringComparison.Ordinal);
        Assert.Contains("ClampTiling(baseTiling)", presets, StringComparison.Ordinal);
        Assert.Contains("ClampTiling(layerTiling)", presets, StringComparison.Ordinal);

        // Тот же диапазон закреплён подсказкой редактора в шейдерах.
        Assert.Equal(1, CountOccurrences(detail, "hint_range(0.01, 64.0)"));
        Assert.Equal(2, CountOccurrences(multiLayer, "hint_range(0.01, 64.0)"));
    }

    [Fact]
    public void DetailShaderModulatesBaseByNeutralDetailWithoutHiddenGain()
    {
        string shader = StripComments(ReadSource(DetailShaderPath));

        // UV детали масштабируется отдельно: аналог detail_tiling у Serious Engine.
        Assert.Contains("texture(base_texture, UV)", shader, StringComparison.Ordinal);
        Assert.Contains("texture(detail_texture, UV * detail_tiling)", shader, StringComparison.Ordinal);
        // Деталь центрирована около 1.0 (процедурное зерно 0.93…1.0): скрытого удвоения нет,
        // иначе пол хаба выгорает вдвое ярче палитры (регрессия волны 6).
        Assert.DoesNotContain("* 2.0", shader, StringComparison.Ordinal);
        Assert.Contains("base_sample.rgb * base_color.rgb", shader, StringComparison.Ordinal);
        Assert.Contains("detail_color.rgb", shader, StringComparison.Ordinal);
        // Единственный множитель переяркости — явный overbright (1…2).
        Assert.Contains("* overbright;", shader, StringComparison.Ordinal);

        // Плитка пола красится вершинными цветами: без COLOR пол теряет палитру и белеет.
        Assert.Contains("uniform bool use_vertex_color = false;", shader, StringComparison.Ordinal);
        Assert.Contains("if (use_vertex_color) {", shader, StringComparison.Ordinal);
        Assert.Contains("tinted *= COLOR.rgb;", shader, StringComparison.Ordinal);

        // Alpha-scissor берётся от базы, деталь альфу не меняет.
        Assert.Contains("ALPHA = base_sample.a * base_color.a;", shader, StringComparison.Ordinal);
        Assert.Contains("ALPHA_SCISSOR_THRESHOLD", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void MultiLayerShaderUsesIndependentTilingAndAlphaMix()
    {
        string shader = StripComments(ReadSource(MultiLayerShaderPath));

        // У каждого слоя свой UV-масштаб — иначе MultiLayer вырождается в Detail.
        Assert.Contains("texture(base_texture, UV * base_tiling)", shader, StringComparison.Ordinal);
        Assert.Contains("texture(detail_texture, UV * detail_tiling)", shader, StringComparison.Ordinal);
        // Вес слоя = альфа текстуры × альфа тинта: у непрозрачного зерна силу задаёт материал,
        // иначе второй слой заменял базу целиком и крашеные стены становились бело-серыми.
        Assert.Contains("clamp(layer_sample.a * detail_color.a, 0.0, 1.0)", shader, StringComparison.Ordinal);
        Assert.Contains("mix(base_rgb, layer_rgb, layer_weight)", shader, StringComparison.Ordinal);
        Assert.Contains("ALPHA = base_sample.a * base_color.a;", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void ShadersAreDoubleSidedWithoutSecondVariant()
    {
        foreach (string path in new[] { DetailShaderPath, MultiLayerShaderPath })
        {
            string shader = StripComments(ReadSource(path));

            // Один шейдер на оба режима: cull_disabled + отбраковка изнанки по uniform'у.
            Assert.Contains("render_mode cull_disabled", shader, StringComparison.Ordinal);
            Assert.Contains("if (!FRONT_FACING && !double_sided) {", shader, StringComparison.Ordinal);
            Assert.Contains("discard;", shader, StringComparison.Ordinal);
            // Нормаль задней грани разворачивает движок (cull_disabled): в шейдере её не крутим,
            // иначе двойной разворот делает изнанку панели чёрной.
            Assert.DoesNotContain("NORMAL = -NORMAL", shader, StringComparison.Ordinal);
            // Alpha-scissor: прозрачные пиксели не пишут глубину, иначе появляются чёрные ореолы.
            Assert.Contains("depth_prepass_alpha", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ShadersKeepFullBrightAndOverbrightContract()
    {
        foreach (string path in new[] { DetailShaderPath, MultiLayerShaderPath })
        {
            string shader = StripComments(ReadSource(path));

            Assert.Contains("if (full_bright) {", shader, StringComparison.Ordinal);
            Assert.Contains("ALBEDO = vec3(0.0);", shader, StringComparison.Ordinal);
            Assert.Contains("EMISSION = tinted;", shader, StringComparison.Ordinal);
            Assert.Contains("ALBEDO = tinted;", shader, StringComparison.Ordinal);
            Assert.Contains("* overbright", shader, StringComparison.Ordinal);
            Assert.Contains("uniform float overbright : hint_range(1.0, 2.0)", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ShadersStayLowSpecFriendlyWithoutScreenOrDepthTextures()
    {
        foreach (string path in new[] { DetailShaderPath, MultiLayerShaderPath })
        {
            string shader = StripComments(ReadSource(path));

            // Compatibility/ANGLE + LowSpec/H700: никаких screen/depth/cubemap выборок.
            Assert.DoesNotContain("SCREEN_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("SCREEN_UV", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("DEPTH_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_screen_texture", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_depth_texture", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("samplerCube", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_cube", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("res://", shader, StringComparison.Ordinal);

            // Никаких циклов и анимаций: ровно две выборки текстуры, шейдер статичный.
            Assert.DoesNotContain("for (", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("while (", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("TIME", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("time_seconds", shader, StringComparison.Ordinal);
            Assert.Equal(2, CountOccurrences(shader, "uniform sampler2D "));
        }
    }

    [Fact]
    public void PresetMethodsAreDocumentedAndDeterministic()
    {
        string presets = ReadSource(PresetsPath);

        // Публичные методы: XML-документация и стабильные имена (их зовут другие подсистемы).
        Assert.Contains("/// <summary>", presets, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial Detail(", presets, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial MultiLayer(", presets, StringComparison.Ordinal);
        Assert.Contains("public static float ClampTiling(float tiling)", presets, StringComparison.Ordinal);

        // Исходный partial-файл контракта не переписан: только общий класс и хелперы.
        string contract = ReadSource(ContractPath);
        Assert.Contains(
            "public static ShaderMaterial LoadShaderMaterial(string shaderName)",
            contract,
            StringComparison.Ordinal);

        // Детерминизм: визуал не зависит от системного времени, GUID'ов и рандома.
        Assert.DoesNotContain("System.Random", presets, StringComparison.Ordinal);
        Assert.DoesNotContain("new Random", presets, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime", presets, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", presets, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", presets, StringComparison.Ordinal);
        Assert.DoesNotContain("GD.Print", presets, StringComparison.Ordinal);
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