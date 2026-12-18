using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты пресетов Specular/Reflection/ReflectionAndSpecular (Serious Engine-семантика):
/// шейдеры объявляют ровно те юниформы, которые выставляет
/// <c>MaterialPresets.SpecularReflection.cs</c>, блик и отражение уходят в <c>EMISSION</c> с
/// зажимом в 0..1, слой отражения выключается по <c>reflection_quality = 0</c> и LowSpec, а
/// тяжёлых фич (SCREEN_TEXTURE/DEPTH_TEXTURE/кубмап/TIME/циклы) в семье нет.
/// Тесты читают исходники: движок в unit-тесты не тянем.
/// </summary>
public sealed class MaterialPresetsSpecularReflectionTests
{
    private const string ShaderDirectory = "assets/shaders/materials/";
    private const string IncludePath = ShaderDirectory + "specular_reflection_common.gdshaderinc";
    private const string PresetSourcePath = "src/UI/Rendering/MaterialPresets.SpecularReflection.cs";
    private const string SharedSourcePath = "src/UI/Rendering/MaterialPresets.cs";

    private static readonly string[] FamilyShaders =
    {
        "specular",
        "specular_ds",
        "reflection",
        "reflection_ds",
        "reflection_specular",
        "reflection_specular_ds",
    };

    private static readonly string[] ReflectionShaders =
    {
        "reflection",
        "reflection_ds",
        "reflection_specular",
        "reflection_specular_ds",
    };

    private static readonly string[] SpecularShaders =
    {
        "specular",
        "specular_ds",
        "reflection_specular",
        "reflection_specular_ds",
    };

    [Fact]
    public void EveryFamilyShaderDeclaresTheSharedUniformContract()
    {
        foreach (string shaderName in FamilyShaders)
        {
            string shader = ReadSource(ShaderPath(shaderName));

            Assert.Contains("shader_type spatial;", shader, StringComparison.Ordinal);
            Assert.Contains("#include \"res://assets/shaders/materials/specular_reflection_common.gdshaderinc\"", shader, StringComparison.Ordinal);
            // Общие имена из MaterialPresets.cs — единый контракт шейдеров и C#.
            Assert.Contains("uniform sampler2D base_texture ", shader, StringComparison.Ordinal);
            Assert.Contains("uniform vec4 base_color ", shader, StringComparison.Ordinal);
            Assert.Contains("uniform bool full_bright", shader, StringComparison.Ordinal);
            Assert.Contains("uniform float overbright ", shader, StringComparison.Ordinal);
            Assert.Contains("uniform bool double_sided", shader, StringComparison.Ordinal);
            // Opaque-база с alpha-scissor: пресет не подменяет блендинг базового слоя.
            Assert.Contains("ALPHA = clamp(base.a * base_color.a", shader, StringComparison.Ordinal);
            Assert.Contains("ALPHA_SCISSOR_THRESHOLD = 0.5;", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void SpecularShadersComputeBlinnPhongInEmission()
    {
        string include = StripComments(ReadSource(IncludePath));

        // Ядро блика: половинный вектор, N·L и N·H, зажатая ширина — без источников света движка.
        Assert.Contains("vec3 h = normalize(l + v);", include, StringComparison.Ordinal);
        Assert.Contains("float ndl = max(dot(n, l), 0.0);", include, StringComparison.Ordinal);
        Assert.Contains("float ndh = max(dot(n, h), 0.0);", include, StringComparison.Ordinal);
        Assert.Contains("pow(ndh, width)", include, StringComparison.Ordinal);

        foreach (string shaderName in SpecularShaders)
        {
            string shader = StripComments(ReadSource(ShaderPath(shaderName)));

            Assert.Contains("uniform float specular_power : hint_range(1.0, 256.0)", shader, StringComparison.Ordinal);
            Assert.Contains("uniform vec3 light_direction", shader, StringComparison.Ordinal);
            // Мировое направление света переводим во view space — там же NORMAL и VIEW.
            Assert.Contains("(VIEW_MATRIX * vec4(normalize(light_direction), 0.0)).xyz", shader, StringComparison.Ordinal);
            // Сила блика живёт в альфе specular_color, маска текстуры — множитель.
            Assert.Contains("sr_specular(n, v, l, specular_power, specular_color.a * specular_mask)", shader, StringComparison.Ordinal);
            Assert.Contains("EMISSION = clamp(full_bright ? albedo : emission + fill, vec3(0.0), vec3(1.0));", shader, StringComparison.Ordinal);
            // Full bright: альбедо выключено, текстура едет в эмиссию.
            Assert.Contains("ALBEDO = full_bright ? vec3(0.0) : albedo;", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ReflectionShadersSampleEquirectMapByReflectionVector()
    {
        string include = StripComments(ReadSource(IncludePath));

        Assert.Contains("float lon = atan(r.z, r.x) * SR_INV_TAU + 0.5;", include, StringComparison.Ordinal);
        Assert.Contains("float lat = acos(clamp(r.y, -1.0, 1.0)) * SR_INV_PI;", include, StringComparison.Ordinal);

        foreach (string shaderName in ReflectionShaders)
        {
            string shader = StripComments(ReadSource(ShaderPath(shaderName)));

            Assert.Contains("texture(reflection_texture", shader, StringComparison.Ordinal);
            Assert.Contains("vec3 r = reflect(-v, n);", shader, StringComparison.Ordinal);
            Assert.Contains("sr_reflection_uv(r)", shader, StringComparison.Ordinal);
            // Белая/незаданная текстура → процедурный градиент: ассетов в проекте нет.
            Assert.Contains("sr_reflection_gradient(r)", shader, StringComparison.Ordinal);
            Assert.Contains("sr_blank_texture(reflected.rgb)", shader, StringComparison.Ordinal);
            // Alpha-смешение по альфе reflection_color: rgb — тинт, a — сила.
            Assert.Contains("clamp(reflection_color.a * reflected.a, 0.0, 1.0)", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ReflectionLayerIsGatedByQualityAndLowSpec()
    {
        string include = StripComments(ReadSource(IncludePath));

        // quality = 0 или LowSpec закрывают слой целиком — это и есть экономия выборки.
        Assert.Contains("return (quality >= 0.5 && low_spec < 0.5) ? 1.0 : 0.0;", include, StringComparison.Ordinal);

        foreach (string shaderName in ReflectionShaders)
        {
            string shader = StripComments(ReadSource(ShaderPath(shaderName)));

            Assert.Contains("uniform int reflection_quality : hint_range(0, 2)", shader, StringComparison.Ordinal);
            Assert.Contains("uniform float low_spec = 0.0;", shader, StringComparison.Ordinal);
            Assert.Contains("if (sr_reflection_layer_open(float(reflection_quality), low_spec) > 0.5)", shader, StringComparison.Ordinal);
            // Качество 2 добавляет дешёвый Френель, 1 обходится постоянным весом.
            Assert.Contains("if (reflection_quality >= 2)", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DoubleSidedVariantsUseRuntimeFlagInsteadOfCullBack()
    {
        foreach (string shaderName in FamilyShaders)
        {
            string shader = StripComments(ReadSource(ShaderPath(shaderName)));

            // Один шейдер на оба случая: cull_disabled + discard задней грани.
            Assert.Contains("render_mode cull_disabled;", shader, StringComparison.Ordinal);
            Assert.Contains("if (!FRONT_FACING && !double_sided)", shader, StringComparison.Ordinal);
            Assert.Contains("discard;", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("cull_back", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("cull_front", shader, StringComparison.Ordinal);

            bool isDoubleSided = shaderName.EndsWith("_ds", StringComparison.Ordinal);
            string expectedDefault = isDoubleSided ? "uniform bool double_sided = true;" : "uniform bool double_sided = false;";
            Assert.Contains(expectedDefault, shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FamilyAvoidsHeavyLowSpecFeatures()
    {
        string[] sources = new string[FamilyShaders.Length + 1];
        for (int i = 0; i < FamilyShaders.Length; i++)
        {
            sources[i] = ReadSource(ShaderPath(FamilyShaders[i]));
        }

        sources[^1] = ReadSource(IncludePath);

        foreach (string source in sources)
        {
            string shader = StripComments(source);

            // Ни экранных текстур, ни глубины, ни кубмапов, ни покадрового времени.
            Assert.DoesNotContain("SCREEN_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("DEPTH_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_screen_texture", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_depth_texture", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("samplerCube", shader, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TIME", shader, StringComparison.Ordinal);
            // Никаких циклов: бюджет — фиксированное число выборок.
            Assert.DoesNotContain("for (", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("while (", shader, StringComparison.Ordinal);
            // ЛОД-выборки текстур не нужны: слой плоский и фейковый.
            Assert.DoesNotContain("textureLod", shader, StringComparison.Ordinal);
            // Слои не пишут глубину и не меняют блендинг opaque-базы.
            Assert.DoesNotContain("depth_draw_always", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("blend_add", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("blend_sub", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FamilyKeepsTextureFetchBudgetPerLayer()
    {
        foreach (string shaderName in FamilyShaders)
        {
            string shader = StripComments(ReadSource(ShaderPath(shaderName)));

            int fetches = CountTextureFetches(shader);
            int layerTextures = shaderName.StartsWith("reflection_specular", StringComparison.Ordinal) ? 3 : 2;
            // База + не больше одной выборки на фейковый слой (LowSpec экономит маску блика).
            Assert.InRange(fetches, 1, layerTextures);
        }
    }

    [Fact]
    public void ShadersReferenceOnlyTheSharedInclude()
    {
        foreach (string shaderName in FamilyShaders)
        {
            string[] lines = ReadSource(ShaderPath(shaderName)).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            foreach (string line in lines)
            {
                if (line.TrimStart().StartsWith("#include", StringComparison.Ordinal))
                {
                    Assert.Contains("specular_reflection_common.gdshaderinc", line, StringComparison.Ordinal);
                    continue;
                }

                // Никаких хардкодных текстур/ассетов: только процедурные входы.
                Assert.DoesNotContain("res://", line, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void PresetFactoryUsesSharedConstantsAndHelpers()
    {
        string presets = ReadSource(PresetSourcePath);
        string shared = ReadSource(SharedSourcePath);

        // Общий файл не дублируем: имена юниформов и хелперы берём из контракта.
        Assert.Contains("public static ShaderMaterial LoadShaderMaterial(", shared, StringComparison.Ordinal);
        Assert.Contains("BaseTextureParam", presets, StringComparison.Ordinal);
        Assert.Contains("BaseColorParam", presets, StringComparison.Ordinal);
        Assert.Contains("SpecularTextureParam", presets, StringComparison.Ordinal);
        Assert.Contains("SpecularColorParam", presets, StringComparison.Ordinal);
        Assert.Contains("ReflectionTextureParam", presets, StringComparison.Ordinal);
        Assert.Contains("ReflectionColorParam", presets, StringComparison.Ordinal);
        Assert.Contains("SetDoubleSided(material, doubleSided)", presets, StringComparison.Ordinal);
        Assert.Contains("SetFullBright(material, fullBright)", presets, StringComparison.Ordinal);
        Assert.Contains("SetOverbright(material, overbright)", presets, StringComparison.Ordinal);
        // Никаких «магических» имён юниформов строками в обход констант.
        Assert.DoesNotContain("SetShaderParameter(\"", presets, StringComparison.Ordinal);
    }

    [Fact]
    public void PresetFactoryLoadsEveryFamilyShaderAndExposesDsVariants()
    {
        string presets = ReadSource(PresetSourcePath);

        foreach (string shaderName in FamilyShaders)
        {
            Assert.Contains("\"" + shaderName + "\"", presets, StringComparison.Ordinal);
        }

        string[] factories =
        {
            "public static ShaderMaterial Specular(",
            "public static ShaderMaterial SpecularDoubleSided(",
            "public static ShaderMaterial Reflection(",
            "public static ShaderMaterial ReflectionDoubleSided(",
            "public static ShaderMaterial ReflectionAndSpecular(",
            "public static ShaderMaterial ReflectionAndSpecularDoubleSided(",
        };
        foreach (string factory in factories)
        {
            Assert.Contains(factory, presets, StringComparison.Ordinal);
        }

        // Флаги/качество меняются рантаймом, поэтому сеттеры обязательны.
        Assert.Contains("public static void SetSpecularPower(", presets, StringComparison.Ordinal);
        Assert.Contains("public static void SetReflectionQuality(", presets, StringComparison.Ordinal);
        Assert.Contains("public static void SetReflectionFresnel(", presets, StringComparison.Ordinal);
        Assert.Contains("public static void SetSurfaceLowSpec(", presets, StringComparison.Ordinal);
        // Качество и ширина блика зажимаются на стороне C#, а не «как получится».
        Assert.Contains("Mathf.Clamp(power, MinSpecularPower, MaxSpecularPower)", presets, StringComparison.Ordinal);
        Assert.Contains("Mathf.Clamp(quality, MinReflectionQuality, MaxReflectionQuality)", presets, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultsStayInsideDeclaredShaderRanges()
    {
        string presets = ReadSource(PresetSourcePath);
        string specular = ReadSource(ShaderPath("specular"));
        string reflection = ReadSource(ShaderPath("reflection"));

        (double min, double max) = ParseHintRange(specular, "specular_power");
        double defaultPower = ParseFloatConstant(presets, "DefaultSpecularPower");
        Assert.InRange(defaultPower, min, max);
        Assert.Equal(min, ParseFloatConstant(presets, "MinSpecularPower"), 6);
        Assert.Equal(max, ParseFloatConstant(presets, "MaxSpecularPower"), 6);

        (double fresnelMin, double fresnelMax) = ParseHintRange(reflection, "reflection_fresnel");
        double defaultFresnel = ParseFloatConstant(presets, "DefaultReflectionFresnel");
        Assert.InRange(defaultFresnel, fresnelMin, fresnelMax);

        (double qualityMin, double qualityMax) = ParseHintRange(reflection, "reflection_quality");
        int defaultQuality = ParseIntConstant(presets, "DefaultReflectionQuality");
        Assert.InRange(defaultQuality, (int)qualityMin, (int)qualityMax);
        Assert.Equal(0, ParseIntConstant(presets, "MinReflectionQuality"));
        Assert.Equal((int)qualityMax, ParseIntConstant(presets, "MaxReflectionQuality"));
    }

    [Fact]
    public void DefaultColorsKeepStrengthInsidePs1Palette()
    {
        string presets = ReadSource(PresetSourcePath);

        double[] specular = ParseColorConstant(presets, "DefaultSpecularColor");
        double[] reflection = ParseColorConstant(presets, "DefaultReflectionColor");

        foreach (double channel in specular)
        {
            Assert.InRange(channel, 0.0, 1.0);
        }

        foreach (double channel in reflection)
        {
            Assert.InRange(channel, 0.0, 1.0);
        }

        // Сила слоя живёт в альфе: блик заметный, отражение — сдержанное.
        Assert.InRange(specular[3], 0.25, 1.0);
        Assert.InRange(reflection[3], 0.0, 0.75);
        // Эмиссия зажимается в шейдере, а не «переярчивается» на C#.
        string combined = ReadSource(ShaderPath("reflection_specular"));
        Assert.Contains("EMISSION = clamp(", combined, StringComparison.Ordinal);
    }

    [Fact]
    public void IncludeClampsEmissionAndGradientForConsistentLook()
    {
        string include = StripComments(ReadSource(IncludePath));

        Assert.Contains("return clamp(c, vec3(0.0), vec3(1.0));", include, StringComparison.Ordinal);
        // Градиент fallback тоже в 0..1: процедурное небо не выжигает палитру.
        Assert.Contains("return clamp(sky + (vec3(0.30, 0.26, 0.18) * horizon), 0.0, 1.0);", include, StringComparison.Ordinal);
        Assert.Contains("const float SR_WHITE_EPSILON = 0.985;", include, StringComparison.Ordinal);
    }

    private static string ShaderPath(string shaderName)
    {
        return ShaderDirectory + shaderName + ".gdshader";
    }

    private static (double Min, double Max) ParseHintRange(string shader, string uniformName)
    {
        Match match = Regex.Match(
            shader,
            @"uniform\s+(?:float|int)\s+" + Regex.Escape(uniformName) + @"\s*:\s*hint_range\(\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*\)");
        Assert.True(match.Success, $"Юниформ {uniformName} без hint_range — дефолт из C# нечем проверить");
        return (ParseNumber(match.Groups[1].Value), ParseNumber(match.Groups[2].Value));
    }

    private static double ParseFloatConstant(string presets, string name)
    {
        Match match = Regex.Match(presets, @"const\s+float\s+" + Regex.Escape(name) + @"\s*=\s*(-?[\d.]+)f;");
        Assert.True(match.Success, "Не найдена константа " + name);
        return ParseNumber(match.Groups[1].Value);
    }

    private static int ParseIntConstant(string presets, string name)
    {
        Match match = Regex.Match(presets, @"const\s+int\s+" + Regex.Escape(name) + @"\s*=\s*(-?\d+);");
        Assert.True(match.Success, "Не найдена целочисленная константа " + name);
        return int.Parse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static double[] ParseColorConstant(string presets, string name)
    {
        Match match = Regex.Match(
            presets,
            Regex.Escape(name) + @"\s*=\s*new\((?<channels>[\d.f,\s]+)\);");
        Assert.True(match.Success, "Не найдена цветовая константа " + name);

        string[] parts = match.Groups["channels"].Value.Split(',');
        Assert.Equal(4, parts.Length);
        var channels = new double[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            channels[i] = ParseNumber(parts[i].Trim().TrimEnd('f'));
        }

        return channels;
    }

    private static double ParseNumber(string value)
    {
        return double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>Убирает строчные комментарии: проверки «ничего не осталось» не должны ловить прозу.</summary>
    private static string StripComments(string source)
    {
        var builder = new StringBuilder(source.Length);
        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (string line in lines)
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            builder.Append(comment >= 0 ? line[..comment] : line);
            builder.Append('\n');
        }

        return builder.ToString();
    }

    /// <summary>Считает только выборки текстуры (<c>texture(</c>), не трогая <c>sr_blank_texture(</c>.</summary>
    private static int CountTextureFetches(string shader)
    {
        return Regex.Matches(shader, @"(?<![\w])texture\(").Count;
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