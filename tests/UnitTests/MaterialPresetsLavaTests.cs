using System;
using System.IO;
using System.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты пресета <c>LavaDisplace</c>: uniform'ы шейдера совпадают с именами из
/// общего контракта <c>DarkSpace.UI.Rendering.MaterialPresets</c>, вершина смещается
/// вдоль нормали от детерминированного <c>time_seconds</c>, Base-семантика
/// (alpha-scissor/full bright/overbright) сохранена, а LowSpec-бюджет не превышен.
/// Тесты читают исходники, чтобы не тянуть Godot в unit-тесты.
/// </summary>
public sealed class MaterialPresetsLavaTests
{
    private const string ShaderPath = "assets/shaders/materials/lava_displace.gdshader";
    private const string PresetPath = "src/UI/Rendering/MaterialPresets.Lava.cs";
    private const string SharedPath = "src/UI/Rendering/MaterialPresets.cs";

    private static readonly string[] LavaUniforms =
    {
        "base_texture",
        "detail_texture",
        "base_color",
        "detail_color",
        "base_tiling",
        "detail_tiling",
        "amplitude",
        "ripples",
        "frequency",
        "time_seconds",
        "emission_color",
        "double_sided",
        "full_bright",
        "overbright",
    };

    [Fact]
    public void ShaderDeclaresEveryContractUniform()
    {
        string shader = ReadSource(ShaderPath);
        string shared = ReadSource(SharedPath);

        foreach (string uniform in LavaUniforms)
        {
            // uniform должен быть объявлен в шейдере и иметь одноимённую константу в C#.
            Assert.Contains("uniform ", shader, StringComparison.Ordinal);
            Assert.Contains(" " + uniform + " ", shader, StringComparison.Ordinal);
            Assert.Contains("\"" + uniform + "\"", shared, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void VertexWaveDisplacesAlongNormalFromDeterministicTime()
    {
        string shader = ReadSource(ShaderPath);
        string code = StripLineComments(shader);

        // Формула из контракта: sin((VERTEX.y + time*frequency)*ripples)*amplitude вдоль NORMAL.
        Assert.Contains("VERTEX += NORMAL * wave * amp", code, StringComparison.Ordinal);
        Assert.Contains("sin((VERTEX.y + lava_time() * frequency) * ripples)", code, StringComparison.Ordinal);

        // Игровое время приоритетнее рендерного: TIME — только fallback и только один раз.
        Assert.Contains("time_seconds > 0.0 ? time_seconds : TIME", code, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(code, "TIME"));

        // Амплитуда зажата и в шейдере, и в описании uniform'а.
        Assert.Contains("clamp(amplitude, 0.0, MAX_AMPLITUDE)", code, StringComparison.Ordinal);
        Assert.Contains("const float MAX_AMPLITUDE = 0.75;", code, StringComparison.Ordinal);
        Assert.Contains("uniform float amplitude : hint_range(0.0, 0.75) = 0.0;", code, StringComparison.Ordinal);
    }

    [Fact]
    public void ShaderKeepsBaseSemanticsAndRuntimeDoubleSided()
    {
        string shader = ReadSource(ShaderPath);

        // Двусторонность без второго варианта шейдера.
        Assert.Contains("render_mode cull_disabled", shader, StringComparison.Ordinal);
        Assert.Contains("if (!FRONT_FACING && !double_sided)", shader, StringComparison.Ordinal);
        Assert.Contains("discard;", shader, StringComparison.Ordinal);

        // Alpha-scissor основа как в Base-пресете.
        Assert.Contains("ALPHA = base.a;", shader, StringComparison.Ordinal);
        Assert.Contains("if (base.a < ALPHA_SCISSOR)", shader, StringComparison.Ordinal);

        // Detail-слой: вторая текстура с UV * detail_tiling и модуляцией основы.
        Assert.Contains("texture(detail_texture, UV * detail_tiling)", shader, StringComparison.Ordinal);
        Assert.Contains("vec3 tinted = base.rgb * detail.rgb * overbright;", shader, StringComparison.Ordinal);

        // Full bright: ALBEDO = 0, цвет уходит в EMISSION (с умножением на overbright).
        Assert.Contains("ALBEDO = vec3(0.0);", shader, StringComparison.Ordinal);
        Assert.Contains("EMISSION = tinted * emission_color.rgb;", shader, StringComparison.Ordinal);
        Assert.Contains("ALBEDO = tinted;", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void ShaderFitsLowSpecCompatibilityBudget()
    {
        string shader = ReadSource(ShaderPath);
        string code = StripLineComments(shader);

        Assert.StartsWith("shader_type spatial;", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("SCREEN_TEXTURE", code, StringComparison.Ordinal);
        Assert.DoesNotContain("DEPTH_TEXTURE", code, StringComparison.Ordinal);
        Assert.DoesNotContain("hint_screen_texture", code, StringComparison.Ordinal);
        Assert.DoesNotContain("hint_depth_texture", code, StringComparison.Ordinal);
        Assert.DoesNotContain("samplerCube", code, StringComparison.Ordinal);
        Assert.DoesNotContain("res://", code, StringComparison.Ordinal);
        Assert.DoesNotContain("for (", code, StringComparison.Ordinal);
        Assert.DoesNotContain("while (", code, StringComparison.Ordinal);

        // Не больше двух выборок на слой/основу: одна на base, одна на detail.
        Assert.Equal(2, CountOccurrences(code, "texture("));

        // Структурная проверка вместо компиляции движком: скобки/файл целы.
        Assert.Equal(CountOccurrences(code, "{"), CountOccurrences(code, "}"));
        Assert.Equal(CountOccurrences(code, "("), CountOccurrences(code, ")"));
        Assert.EndsWith("}\n", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void PresetSetsUniformsThroughSharedHelpersAndClampsAmplitude()
    {
        string preset = ReadSource(PresetPath);

        Assert.Contains("public static partial class MaterialPresets", preset, StringComparison.Ordinal);
        Assert.Contains("public const string LavaDisplaceShaderName = \"lava_displace\";", preset, StringComparison.Ordinal);
        Assert.Contains("public const float MaxLavaAmplitude = 0.75f;", preset, StringComparison.Ordinal);
        Assert.Contains("LoadShaderMaterial(LavaDisplaceShaderName)", preset, StringComparison.Ordinal);

        // Uniform'ы ставятся через общие константы контракта, а не «строками по месту».
        foreach (string constant in new[]
                 {
                     "BaseTextureParam",
                     "DetailTextureParam",
                     "BaseColorParam",
                     "DetailColorParam",
                     "DetailTilingParam",
                     "EmissionColorParam",
                     "TimeSecondsParam",
                     "RipplesParam",
                     "FrequencyParam",
                     "AmplitudeParam",
                 })
        {
            Assert.Contains(constant, preset, StringComparison.Ordinal);
        }

        // Общие хелперы Base-семантики переиспользуются, а не дублируются.
        Assert.Contains("SetFullBright(material, fullBright)", preset, StringComparison.Ordinal);
        Assert.Contains("SetOverbright(material, overbright)", preset, StringComparison.Ordinal);
        Assert.Contains("SetDoubleSided(material, doubleSided)", preset, StringComparison.Ordinal);

        // Амплитуда зажата в 0…0.75 и не пропускает NaN.
        Assert.Contains("Mathf.Clamp(amplitude, 0.0f, MaxLavaAmplitude)", preset, StringComparison.Ordinal);
        Assert.Contains("float.IsNaN(amplitude)", preset, StringComparison.Ordinal);
        Assert.Contains("SetLavaAmplitude(material, amplitude)", preset, StringComparison.Ordinal);

        // Время лавы — отдельный сеттер из симуляции; недетерминированных источников нет.
        Assert.Contains("public static void SetLavaTime(Material material, float seconds)", preset, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime.Now", preset, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Random", preset, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", preset, StringComparison.Ordinal);
    }

    [Fact]
    public void PresetFactoryKeepsContractSignatureAndDefaults()
    {
        string preset = ReadSource(PresetPath);

        Assert.Contains("public static ShaderMaterial LavaDisplace(", preset, StringComparison.Ordinal);
        Assert.Contains("Texture2D? baseTexture", preset, StringComparison.Ordinal);
        Assert.Contains("Texture2D? detailTexture = null", preset, StringComparison.Ordinal);
        Assert.Contains("float amplitude = DefaultLavaAmplitude", preset, StringComparison.Ordinal);
        Assert.Contains("float ripples = DefaultLavaRipples", preset, StringComparison.Ordinal);
        Assert.Contains("float frequency = DefaultLavaFrequency", preset, StringComparison.Ordinal);
        Assert.Contains("bool fullBright = false", preset, StringComparison.Ordinal);
        Assert.Contains("bool doubleSided = false", preset, StringComparison.Ordinal);

        // LowSpec: amplitude = 0 выключает смещение, материал остаётся валидным.
        Assert.Contains("public const float DefaultLavaAmplitude = 0.25f;", preset, StringComparison.Ordinal);
    }

    // Комментарии шейдера — русские пояснения; для проверок кода их убираем,
    // иначе слова вроде TIME в тексте комментария ломают подсчёт.
    private static string StripLineComments(string source)
    {
        StringBuilder builder = new();
        foreach (string line in source.Split('\n'))
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            builder.Append(comment >= 0 ? line[..comment] : line).Append('\n');
        }

        return builder.ToString();
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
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
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "UI", "Rendering")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/UI/Rendering.");
    }
}
