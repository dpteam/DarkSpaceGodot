using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// QA шейдерных пресетов материалов: 18 id каталога (10 семей Serious Engine) резолвятся в
/// <c>assets/shaders/materials/*.gdshader</c>, шейдеры объявляют required uniform'ы, не используют
/// <c>SCREEN_TEXTURE</c>/<c>DEPTH_TEXTURE</c>/<c>hint_screen_texture</c>/кубмапы, укладываются в
/// бюджет текстурных выборок, держат двусторонность на <c>FRONT_FACING</c>+<c>discard</c> и
/// анимируются только через <c>time_seconds</c>.
/// </summary>
/// <remarks>
/// Тесты читают исходники/шейдеры как текст и не тянут движок: <c>tests/UnitTests</c> ссылается
/// только на <c>DarkSpace.Core</c>. Каталог ниже — единственное место в тестах, где перечислены все
/// 18 id; <c>docs/shader-presets.md</c> обязан совпадать с ним (см. <c>ShaderPresetNamingTests</c>).
/// Файловые проверки включаются, когда волна шейдеров влита (в папке есть первый <c>.gdshader</c>).
/// </remarks>
public sealed class ShaderPresetAssetsTests
{
    /// <summary>Папка шейдеров материалов внутри репозитория.</summary>
    private const string ShaderDirectoryRelative = "assets/shaders/materials";

    /// <summary>Общий файл контракта: константы uniform'ов и хелперы (families его не переписывают).</summary>
    private const string SharedPresetSource = "src/UI/Rendering/MaterialPresets.cs";

    /// <summary>Описание одного id каталога: семья Serious и файл шейдера.</summary>
    /// <param name="Id">Идентификатор пресета — имя публичного метода <c>MaterialPresets</c>.</param>
    /// <param name="Family">Семья Serious Engine.</param>
    /// <param name="Shader">Имя шейдера без расширения; <c>null</c> для engine-only пресетов.</param>
    internal sealed record PresetSpec(string Id, string Family, string? Shader);

    /// <summary>Десять семей Serious Engine, на которые опирается каталог Dark Space.</summary>
    internal static readonly string[] SeriousFamilies =
    {
        "Add",
        "Base",
        "Color",
        "Detail",
        "LavaDisplace",
        "MultiLayer",
        "Reflection",
        "Specular",
        "Translucent",
        "Invisible",
    };

    /// <summary>Канонический каталог из 18 id (по одному публичному фабричному методу на id).</summary>
    internal static readonly PresetSpec[] Catalog =
    {
        new("Base", "Base", "base"),
        new("BaseTransparent", "Base", "base_transparent"),
        new("BaseDoubleSided", "Base", "base_ds"),
        new("BaseTransparentDoubleSided", "Base", "base_transparent_ds"),
        new("Add", "Add", "add"),
        new("AddDoubleSided", "Add", "add_ds"),
        new("Color", "Color", "color"),
        new("Invisible", "Invisible", "invisible"),
        new("Translucent", "Translucent", "translucent"),
        new("Detail", "Detail", "detail"),
        new("MultiLayer", "MultiLayer", "multilayer"),
        new("LavaDisplace", "LavaDisplace", "lava_displace"),
        new("Specular", "Specular", "specular"),
        new("SpecularDoubleSided", "Specular", "specular_ds"),
        new("Reflection", "Reflection", "reflection"),
        new("ReflectionDoubleSided", "Reflection", "reflection_ds"),
        new("ReflectionAndSpecular", "Specular", "reflection_specular"),
        new("ReflectionAndSpecularDoubleSided", "Specular", "reflection_specular_ds"),
    };

    /// <summary>Канонические имена uniform'ов общего контракта (таблица §4 документации).</summary>
    internal static readonly string[] ContractUniforms =
    {
        "base_texture",
        "detail_texture",
        "base_color",
        "detail_color",
        "detail_tiling",
        "base_tiling",
        "reflection_texture",
        "reflection_color",
        "specular_texture",
        "specular_color",
        "amplitude",
        "ripples",
        "frequency",
        "time_seconds",
        "emission_color",
        "ambient_fill",
        "double_sided",
        "full_bright",
        "overbright",
    };

    /// <summary>
    /// Минимальный набор контрактных uniform'ов на файл шейдера. Семейные добавки
    /// (<c>alpha_scissor</c>, <c>specular_power</c>, <c>reflection_fresnel</c>, <c>low_spec</c>)
    /// проверяются тем, что шейдер компилируется, и здесь не перечислены.
    /// </summary>
    internal static readonly Dictionary<string, string[]> RequiredUniforms = new(StringComparer.Ordinal)
    {
        ["base"] = new[] { "base_texture", "base_color", "overbright", "full_bright", "ambient_fill" },
        ["base_transparent"] = new[] { "base_texture", "base_color", "overbright", "full_bright" },
        ["base_ds"] = new[] { "base_texture", "base_color", "overbright", "full_bright", "double_sided" },
        ["base_transparent_ds"] = new[] { "base_texture", "base_color", "overbright", "full_bright", "double_sided" },
        ["add"] = new[] { "base_texture", "base_color", "overbright", "full_bright", "double_sided" },
        ["add_ds"] = new[] { "base_texture", "base_color", "overbright", "full_bright", "double_sided" },
        ["color"] = new[] { "base_color", "double_sided" },
        ["invisible"] = Array.Empty<string>(),
        ["translucent"] = new[] { "base_texture", "base_color", "overbright", "full_bright", "double_sided" },
        ["detail"] = new[]
        {
            "base_texture", "detail_texture", "base_color", "detail_color", "detail_tiling",
            "overbright", "full_bright", "double_sided", "ambient_fill",
        },
        ["multilayer"] = new[]
        {
            "base_texture", "detail_texture", "base_color", "detail_color", "base_tiling",
            "detail_tiling", "overbright", "full_bright", "double_sided", "ambient_fill",
        },
        ["lava_displace"] = new[]
        {
            "base_texture", "detail_texture", "base_color", "detail_color", "base_tiling",
            "detail_tiling", "amplitude", "ripples", "frequency", "time_seconds",
            "emission_color", "overbright", "full_bright", "double_sided",
        },
        ["specular"] = new[]
        {
            "base_texture", "base_color", "specular_texture", "specular_color",
            "overbright", "full_bright", "double_sided", "ambient_fill",
        },
        ["specular_ds"] = new[]
        {
            "base_texture", "base_color", "specular_texture", "specular_color",
            "overbright", "full_bright", "double_sided", "ambient_fill",
        },
        ["reflection"] = new[]
        {
            "base_texture", "base_color", "reflection_texture", "reflection_color",
            "overbright", "full_bright", "double_sided", "ambient_fill",
        },
        ["reflection_ds"] = new[]
        {
            "base_texture", "base_color", "reflection_texture", "reflection_color",
            "overbright", "full_bright", "double_sided", "ambient_fill",
        },
        ["reflection_specular"] = new[]
        {
            "base_texture", "base_color", "specular_texture", "specular_color",
            "reflection_texture", "reflection_color", "overbright", "full_bright", "double_sided",
            "ambient_fill",
        },
        ["reflection_specular_ds"] = new[]
        {
            "base_texture", "base_color", "specular_texture", "specular_color",
            "reflection_texture", "reflection_color", "overbright", "full_bright", "double_sided",
            "ambient_fill",
        },
    };

    /// <summary>Запрещённые в Compatibility/LowSpec выборки экрана, глубины и кубмапы.</summary>
    private static readonly string[] ForbiddenSampling =
    {
        "SCREEN_TEXTURE",
        "DEPTH_TEXTURE",
        "hint_screen_texture",
        "hint_depth_texture",
        "samplerCube",
        "samplerCubeArray",
        "hint_cube",
        "cubemap",
    };

    private static readonly Regex UniformLine = new(@"^uniform\s+(\w+)\s+(\w+)", RegexOptions.Compiled);
    private static readonly Regex PascalCaseId = new("^[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);
    private static readonly Regex IncludeLine = new(
        @"#include\s+""res://assets/shaders/materials/([\w\.]+)""",
        RegexOptions.Compiled);
    private static readonly Regex AmplitudeDeclaration = new(
        @"uniform\s+float\s+amplitude[^;=]*=\s*([0-9]*\.?[0-9]+)",
        RegexOptions.Compiled);

    [Fact]
    public void CatalogHasEighteenIdsAcrossTenSeriousFamilies()
    {
        Assert.Equal(18, Catalog.Length);
        Assert.Equal(SeriousFamilies.Length, Catalog.Select(spec => spec.Family).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            SeriousFamilies.OrderBy(name => name, StringComparer.Ordinal),
            Catalog.Select(spec => spec.Family).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal));

        foreach (string family in SeriousFamilies)
        {
            Assert.Contains(Catalog, spec => spec.Family == family);
        }

        // Разные id могут делить шейдер, но в этой волне каждый id — свой файл; engine-only нет.
        Assert.All(Catalog, spec => Assert.Matches(PascalCaseId, spec.Id));
        Assert.All(Catalog, spec => Assert.NotNull(spec.Shader));
        Assert.Equal(18, Catalog.Select(spec => spec.Shader).Distinct(StringComparer.Ordinal).Count());

        // Каждый файл шейдера из каталога описан в required-таблице, лишних ключей нет.
        Assert.Equal(
            Catalog.Select(spec => spec.Shader!).OrderBy(name => name, StringComparer.Ordinal),
            RequiredUniforms.Keys.OrderBy(name => name, StringComparer.Ordinal));
    }

    [Fact]
    public void RequiredUniformsAreDeclaredInSharedContract()
    {
        string shared = ReadSource(SharedPresetSource);
        var declared = Regex.Matches(shared, @"public const string \w+Param = ""(\w+)"";")
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var required = RequiredUniforms.Values.SelectMany(names => names).Distinct(StringComparer.Ordinal).ToArray();
        Assert.Equal(ContractUniforms.OrderBy(name => name, StringComparer.Ordinal), required.OrderBy(name => name, StringComparer.Ordinal));

        foreach (string uniform in ContractUniforms)
        {
            Assert.True(declared.Contains(uniform), $"uniform {uniform} не объявлен в {SharedPresetSource}");
        }

        foreach (string helper in new[] { "LoadShaderMaterial", "SetDoubleSided", "SetFullBright", "SetOverbright" })
        {
            Assert.Contains(helper, shared, StringComparison.Ordinal);
        }

        Assert.Contains("public static partial class MaterialPresets", shared, StringComparison.Ordinal);
        Assert.Contains("namespace DarkSpace.UI.Rendering;", shared, StringComparison.Ordinal);
        Assert.Contains("public const string ShaderDirectory = \"res://assets/shaders/materials/\";", shared, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryCatalogPresetHasGdshader()
    {
        if (!ShadersLanded(out string directory))
        {
            return;
        }

        var missing = Catalog
            .Where(spec => spec.Shader is not null)
            .Select(spec => spec.Shader!)
            .Distinct(StringComparer.Ordinal)
            .Where(name => !File.Exists(Path.Combine(directory, name + ".gdshader")))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(missing.Count == 0, "Нет .gdshader для пресетов: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryShaderDeclaresRequiredUniforms()
    {
        foreach ((string shaderName, string path) in ShaderFiles())
        {
            string shader = StripComments(ReadSource(path));
            var declared = DeclaredUniforms(shader).Keys.ToHashSet(StringComparer.Ordinal);
            Assert.Contains("shader_type spatial;", Normalize(shader), StringComparison.Ordinal);

            if (!RequiredUniforms.TryGetValue(shaderName, out string[]? required))
            {
                // Шейдер вне каталога: гигиена ниже всё равно обязательна, required-набор неизвестен.
                continue;
            }

            foreach (string uniform in required)
            {
                Assert.True(declared.Contains(uniform), $"{shaderName}.gdshader: нет uniform {uniform}");
            }
        }
    }

    [Fact]
    public void ShadersAvoidScreenDepthAndCubemapSampling()
    {
        foreach ((string shaderName, string path) in AllShaderSources())
        {
            string shader = StripComments(ReadSource(path));
            foreach (string forbidden in ForbiddenSampling)
            {
                Assert.False(
                    shader.Contains(forbidden, StringComparison.Ordinal),
                    $"{shaderName} использует {forbidden}: запрещено в Compatibility/LowSpec");
            }
        }
    }

    [Fact]
    public void ShadersStayWithinTextureBudget()
    {
        const int maxTextureUniforms = 4;

        foreach ((string shaderName, string path) in ShaderFiles())
        {
            string shader = StripComments(ReadSource(path));
            int textures = DeclaredUniforms(shader).Count(pair => pair.Value.StartsWith("sampler", StringComparison.Ordinal));
            Assert.True(
                textures <= maxTextureUniforms,
                $"{shaderName}.gdshader: {textures} текстурных uniform'ов, бюджет LowSpec — {maxTextureUniforms}");
        }
    }

    [Fact]
    public void DoubleSidedUsesFrontFacingDiscard()
    {
        foreach ((string shaderName, string path) in ShaderFiles())
        {
            string shader = StripComments(ReadSource(path));
            var declared = DeclaredUniforms(shader);
            if (!declared.ContainsKey("double_sided"))
            {
                continue;
            }

            string combined = StripComments(ReadShaderWithIncludes(path));
            Assert.Contains("cull_disabled", Normalize(shader), StringComparison.Ordinal);
            Assert.Contains("FRONT_FACING", combined, StringComparison.Ordinal);
            Assert.Contains("discard", combined, StringComparison.Ordinal);

            // `_ds`-вариант обязан явно нести double_sided=true, иначе переключение стороны теряется.
            if (shaderName.EndsWith("_ds", StringComparison.Ordinal))
            {
                Assert.Matches(@"uniform\s+bool\s+double_sided\s*=\s*true", Normalize(shader));
            }
        }
    }

    [Fact]
    public void DoubleSidedShaders_DoNotFlipNormalsManually()
    {
        // Godot сам разворачивает NORMAL для задней грани при cull_disabled. Ручной разворот
        // (NORMAL = -NORMAL / n = -n) даёт двойной разворот: изнанка тора/панели чернеет —
        // именно так корабль и станция «пропадали» в полёте (регрессия flight-lighting).
        foreach ((string shaderName, string path) in AllShaderSources())
        {
            string shader = StripComments(ReadSource(path));
            Assert.False(
                shader.Contains("NORMAL = -NORMAL", StringComparison.Ordinal),
                $"{shaderName}: ручной разворот NORMAL запрещён (двойной разворот на задней грани)");
            Assert.False(
                Regex.IsMatch(shader, @"\bNORMAL\s*=\s*-NORMAL\b"),
                $"{shaderName}: ручной разворот NORMAL запрещён (двойной разворот на задней грани)");
            Assert.False(
                Regex.IsMatch(shader, @"\bn\s*=\s*-n\b"),
                $"{shaderName}: локальная нормаль блика/отражения не переворачивается вручную");
        }
    }

    [Fact]
    public void AmbientFillReachesEmissionAndDefaultsToZero()
    {
        // Ambient-пол читаемости: uniform обязан доходить до EMISSION, иначе ночная сторона
        // остаётся чёрной; дефолт 0.0 — чтобы хаб/меню и прочие потребители пресетов не менялись.
        int checkedShaders = 0;
        foreach ((string shaderName, string path) in ShaderFiles())
        {
            string shader = StripComments(ReadSource(path));
            if (!DeclaredUniforms(shader).ContainsKey("ambient_fill"))
            {
                continue;
            }

            checkedShaders++;
            string normalized = Normalize(shader);
            Assert.Matches(
                @"uniform\s+float\s+ambient_fill\s*:[^=]*=\s*0\.0",
                normalized);
            Assert.Matches(
                @"EMISSION\s*=[^;]*(ambient_fill|fill)",
                normalized);
        }

        Assert.True(checkedShaders >= 5, "Lit-пресеты полёта должны объявлять ambient_fill.");
    }

    [Fact]
    public void LitBaseSamplersDefaultToWhite()
    {
        // Без назначенной текстуры base_texture не должна читаться как чёрная (hint_default_white):
        // иначе пропавший ресурс даёт чёрную модель вместо материала базового цвета.
        foreach ((string shaderName, string path) in ShaderFiles())
        {
            if (!string.Equals(shaderName, "detail", StringComparison.Ordinal)
                && !string.Equals(shaderName, "multilayer", StringComparison.Ordinal))
            {
                continue;
            }

            string shader = Normalize(StripComments(ReadSource(path)));
            Assert.Matches(@"uniform\s+sampler2D\s+base_texture\s*:[^;]*hint_default_white", shader);
        }
    }

    [Fact]
    public void AddAndTranslucentKeepBlendAndDepthRules()
    {
        string directory = Path.Combine(FindRepoRoot(), ShaderDirectoryRelative.Replace('/', Path.DirectorySeparatorChar));

        string addPath = Path.Combine(directory, "add.gdshader");
        if (File.Exists(addPath))
        {
            string add = Normalize(StripComments(ReadSource(addPath)));
            Assert.Contains("blend_add", add, StringComparison.Ordinal);
            Assert.Contains("depth_draw_never", add, StringComparison.Ordinal);
            Assert.Contains("EMISSION", ReadSource(addPath), StringComparison.Ordinal);
        }

        string translucentPath = Path.Combine(directory, "translucent.gdshader");
        if (File.Exists(translucentPath))
        {
            string translucent = Normalize(StripComments(ReadSource(translucentPath)));
            Assert.Contains("blend_mix", translucent, StringComparison.Ordinal);
            Assert.Contains("depth_draw_never", translucent, StringComparison.Ordinal);
            Assert.Contains("ALPHA", ReadSource(translucentPath), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AnimatedShadersUseTimeSecondsUniform()
    {
        foreach ((string shaderName, string path) in ShaderFiles())
        {
            string shader = StripComments(ReadSource(path));
            var declared = DeclaredUniforms(shader);
            if (shader.Contains("TIME", StringComparison.Ordinal))
            {
                Assert.True(
                    declared.ContainsKey("time_seconds"),
                    $"{shaderName}.gdshader читает TIME без uniform time_seconds: детерминизм ломается");
            }
        }

        string lavaPath = Path.Combine(
            FindRepoRoot(),
            ShaderDirectoryRelative.Replace('/', Path.DirectorySeparatorChar),
            "lava_displace.gdshader");
        if (File.Exists(lavaPath))
        {
            Assert.Contains("time_seconds", DeclaredUniforms(StripComments(ReadSource(lavaPath))).Keys);
        }
    }

    [Fact]
    public void LavaDisplaceKeepsAmplitudeWithinLimit()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            ShaderDirectoryRelative.Replace('/', Path.DirectorySeparatorChar),
            "lava_displace.gdshader");
        if (!File.Exists(path))
        {
            return;
        }

        string shader = StripComments(ReadSource(path));
        Assert.Contains("VERTEX", shader, StringComparison.Ordinal);

        Match match = AmplitudeDeclaration.Match(shader);
        Assert.True(match.Success, "lava_displace.gdshader: у amplitude нет дефолта (нужно = <число>)");
        double amplitude = double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(amplitude, 0.0, 0.75);
    }

    [Fact]
    public void ShadersReferenceNoExternalAssets()
    {
        foreach ((string shaderName, string path) in ShaderFiles())
        {
            string source = StripComments(ReadSource(path));
            string withoutIncludes = Normalize(IncludeLine.Replace(Normalize(source), string.Empty));
            Assert.DoesNotContain("res://", withoutIncludes, StringComparison.Ordinal);
            Assert.DoesNotContain("user://", withoutIncludes, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void MaterialIncludesResolveToLocalShaderFiles()
    {
        string directory = Path.Combine(FindRepoRoot(), ShaderDirectoryRelative.Replace('/', Path.DirectorySeparatorChar));
        if (!ShadersLanded(out _))
        {
            return;
        }

        foreach ((string shaderName, string path) in ShaderFiles())
        {
            foreach (Match match in IncludeLine.Matches(Normalize(ReadSource(path))))
            {
                string include = match.Groups[1].Value;
                Assert.True(
                    File.Exists(Path.Combine(directory, include)),
                    $"{shaderName}.gdshader ссылается на отсутствующий include {include}");
            }
        }
    }

    /// <summary>Файлы шейдеров материалов каталога (имя без расширения, полный путь).</summary>
    private static IEnumerable<(string Name, string Path)> ShaderFiles()
    {
        if (!ShadersLanded(out string directory))
        {
            yield break;
        }

        foreach (string shader in Catalog.Where(spec => spec.Shader is not null).Select(spec => spec.Shader!))
        {
            string path = Path.Combine(directory, shader + ".gdshader");
            if (File.Exists(path))
            {
                yield return (shader, path);
            }
        }
    }

    /// <summary>Все источники материалов: шейдеры и общие include-файлы.</summary>
    private static IEnumerable<(string Name, string Path)> AllShaderSources()
    {
        if (!ShadersLanded(out string directory))
        {
            yield break;
        }

        foreach (string path in Directory.EnumerateFiles(directory, "*.gdshader*").OrderBy(name => name, StringComparer.Ordinal))
        {
            yield return (Path.GetFileName(path), path);
        }
    }

    /// <summary>Текст шейдера вместе с локальными include-файлами материал-папки.</summary>
    private static string ReadShaderWithIncludes(string path)
    {
        string source = ReadSource(path);
        string directory = Path.GetDirectoryName(path)!;
        foreach (Match match in IncludeLine.Matches(Normalize(source)))
        {
            string include = Path.Combine(directory, match.Groups[1].Value);
            if (File.Exists(include))
            {
                source += "\n" + File.ReadAllText(include, Encoding.UTF8);
            }
        }

        return source;
    }

    /// <summary>
    /// Гейт волны: шейдеры материалов добавляются отдельными worktree, поэтому до их мержа проверять
    /// нечего. Как только появляется первый <c>.gdshader</c>, файловые проверки становятся строгими.
    /// </summary>
    private static bool ShadersLanded(out string directory)
    {
        directory = Path.Combine(FindRepoRoot(), ShaderDirectoryRelative.Replace('/', Path.DirectorySeparatorChar));
        return Directory.Exists(directory) && Directory.EnumerateFiles(directory, "*.gdshader").Any();
    }

    /// <summary>Объявленные uniform'ы шейдера: имя → тип.</summary>
    private static Dictionary<string, string> DeclaredUniforms(string shader)
    {
        var declared = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in Normalize(shader).Split('\n'))
        {
            Match match = UniformLine.Match(line.Trim());
            if (match.Success)
            {
                declared[match.Groups[2].Value] = match.Groups[1].Value;
            }
        }

        return declared;
    }

    /// <summary>Убирает комментарии шейдера, чтобы запреты не срабатывали на пояснениях.</summary>
    private static string StripComments(string source)
    {
        var builder = new StringBuilder(source.Length);
        foreach (string line in Normalize(source).Split('\n'))
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            builder.Append(comment >= 0 ? line[..comment] : line).Append('\n');
        }

        return builder.ToString();
    }

    private static string Normalize(string source)
    {
        return source.Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>Корень репозитория (по маркеру <c>DarkSpace.sln</c>), как в остальных asset-тестах.</summary>
    private static string FindRepoRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    /// <summary>Читает файл репозитория как UTF-8 текст.</summary>
    private static string ReadSource(string relativePath)
    {
        string full = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.ReadAllText(full, Encoding.UTF8);
    }
}
