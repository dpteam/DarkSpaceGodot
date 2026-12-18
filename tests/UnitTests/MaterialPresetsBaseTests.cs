using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты семейства Base (<c>BASE_*</c> Serious Engine): непрозрачный и прозрачный одиночный
/// слой, оба в одностороннем и двустороннем исполнении. Тесты читают исходники шейдеров и
/// <c>MaterialPresets.Base.cs</c>, чтобы не тянуть Godot в unit-тесты: юниформы, режимы
/// отрисовки, бюджет LowSpec и имена uniform'ов проверяются по тексту.
/// </summary>
public sealed class MaterialPresetsBaseTests
{
    private const string MaterialsDir = "assets/shaders/materials/";
    private const string FactoryPath = "src/UI/Rendering/MaterialPresets.Base.cs";
    private const string SharedFactoryPath = "src/UI/Rendering/MaterialPresets.cs";

    private static readonly string[] ShaderNames =
    {
        "base",
        "base_transparent",
        "base_ds",
        "base_transparent_ds",
    };

    /// <summary>Юниформы, которые выставляет фабрика Base-семьи (общие + alpha_scissor).</summary>
    private static readonly string[] BaseUniforms =
    {
        "base_texture",
        "base_color",
        "overbright",
        "full_bright",
        "alpha_scissor",
    };

    [Fact]
    public void EveryBaseShaderDeclaresTheContractUniforms()
    {
        foreach (string name in ShaderNames)
        {
            string shader = ReadSource(MaterialsDir + name + ".gdshader");

            Assert.Contains("shader_type spatial;", shader, StringComparison.Ordinal);
            foreach (string uniform in BaseUniforms)
            {
                Assert.Contains("uniform ", shader, StringComparison.Ordinal);
                Assert.Contains(" " + uniform + " ", shader, StringComparison.Ordinal);
            }

            // Один слой — одна выборка альбедо по UV.
            Assert.Contains("texture(base_texture, UV)", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OpaqueBaseCullsBackFacesAndWritesDepth()
    {
        string shader = ReadSource(MaterialsDir + "base.gdshader");

        Assert.Contains("render_mode cull_back, depth_draw_opaque", shader, StringComparison.Ordinal);
        Assert.Contains("diffuse_lambert", shader, StringComparison.Ordinal);
        Assert.Contains("specular_disabled", shader, StringComparison.Ordinal);
        // Непрозрачный проход: глубина пишется, прозрачность не включается вовсе —
        // запись ALPHA увела бы материал в прозрачную сортировку.
        Assert.DoesNotContain("depth_draw_never", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("ALPHA =", shader, StringComparison.Ordinal);
        // Alpha-scissor вместо alpha blend: листва не попадает в сортировку прозрачности.
        Assert.Contains("if (tint.a < alpha_scissor) {", shader, StringComparison.Ordinal);
        Assert.Contains("discard;", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void TransparentBaseBlendsAlphaWithoutDepthWrite()
    {
        string shader = ReadSource(MaterialsDir + "base_transparent.gdshader");

        Assert.Contains("render_mode cull_back, blend_mix, depth_draw_never", shader, StringComparison.Ordinal);
        Assert.Contains("ALPHA = tint.a;", shader, StringComparison.Ordinal);
        // Alpha-тест идёт до смешивания, иначе почти непрозрачные пиксели сортируются зря.
        int scissor = shader.IndexOf("if (tint.a < alpha_scissor) {", StringComparison.Ordinal);
        int alpha = shader.IndexOf("ALPHA = tint.a;", StringComparison.Ordinal);
        Assert.True(scissor >= 0 && alpha > scissor, "Alpha-scissor должен стоять до записи ALPHA");
    }

    [Fact]
    public void DoubleSidedVariantsDiscardBackFacesAtRuntime()
    {
        foreach (string name in new[] { "base_ds", "base_transparent_ds" })
        {
            string shader = ReadSource(MaterialsDir + name + ".gdshader");

            // Двух материалов не нужно: грань не отсекается, сторону решает флаг.
            Assert.Contains("cull_disabled", shader, StringComparison.Ordinal);
            Assert.Contains("uniform bool double_sided = true;", shader, StringComparison.Ordinal);
            Assert.Contains("if (!FRONT_FACING && !double_sided) {", shader, StringComparison.Ordinal);
            // Нормаль задней грани разворачивает движок (cull_disabled): в шейдере её не крутим,
            // иначе двойной разворот делает изнанку чёрной (регрессия flight-lighting).
            Assert.DoesNotContain("NORMAL = -NORMAL", shader, StringComparison.Ordinal);
        }

        Assert.Contains(
            "render_mode cull_disabled, depth_draw_opaque",
            ReadSource(MaterialsDir + "base_ds.gdshader"),
            StringComparison.Ordinal);
        Assert.Contains(
            "render_mode cull_disabled, blend_mix, depth_draw_never",
            ReadSource(MaterialsDir + "base_transparent_ds.gdshader"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void FullBrightMovesColourIntoEmissionOnEveryVariant()
    {
        foreach (string name in ShaderNames)
        {
            string shader = ReadSource(MaterialsDir + name + ".gdshader");

            int branch = shader.IndexOf("if (full_bright) {", StringComparison.Ordinal);
            int unlit = shader.IndexOf("EMISSION = tint.rgb * overbright;", StringComparison.Ordinal);
            int lit = shader.IndexOf("ALBEDO = tint.rgb * overbright;", StringComparison.Ordinal);

            Assert.True(branch >= 0, $"{name}: нет ветки full_bright");
            Assert.True(unlit > branch, $"{name}: EMISSION должен включаться в ветке full_bright");
            Assert.True(lit > unlit, $"{name}: обычная ветка ALBEDO должна идти после full-bright");
            // Без света альбедо обязано быть нулевым, иначе полная яркость «сереет» от ламп.
            Assert.Contains("ALBEDO = vec3(0.0);", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OverbrightAndTintReachTheFinalColour()
    {
        foreach (string name in ShaderNames)
        {
            string shader = ReadSource(MaterialsDir + name + ".gdshader");

            // Тинт слоя умножается на текстуру (Serious Engine Color), overbright — множитель PS1.
            Assert.Contains("* base_color;", shader, StringComparison.Ordinal);
            Assert.Equal(2, CountOccurrences(shader, "tint.rgb * overbright"));
            Assert.Contains("uniform float overbright : hint_range(1.0, 2.0) = 1.0;", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ShadersStayInsideLowSpecBudget()
    {
        foreach (string name in ShaderNames)
        {
            string shader = StripComments(ReadSource(MaterialsDir + name + ".gdshader"));

            // LowSpec: без экранных текстур, кубмапов, циклов и лишних выборок.
            Assert.DoesNotContain("SCREEN_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("DEPTH_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_screen_texture", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("cubemap", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("for (", shader, StringComparison.Ordinal);
            Assert.Equal(1, CountOccurrences(shader, "texture("));

            // Встроенный туман не выключаем: дымка дистанции общая для всего мира.
            Assert.DoesNotContain("fog_disabled", shader, StringComparison.Ordinal);
            // Никакой анимации по TIME в Base-семье: статичный слой, ноль зависимости от FPS.
            Assert.DoesNotContain("TIME", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FactoryStaysInsideTheSharedContract()
    {
        string factory = ReadSource(FactoryPath);
        string shared = ReadSource(SharedFactoryPath);

        // Новый файл — тот же partial-класс в том же namespace, без своих копий общих имён.
        Assert.Contains("namespace DarkSpace.UI.Rendering;", factory, StringComparison.Ordinal);
        Assert.Contains("public static partial class MaterialPresets", factory, StringComparison.Ordinal);
        Assert.Contains("public const string ShaderDirectory", shared, StringComparison.Ordinal);
        Assert.Contains("res://assets/shaders/materials/", shared, StringComparison.Ordinal);
        Assert.DoesNotContain("public const string ShaderDirectory", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("public static ShaderMaterial LoadShaderMaterial(", factory, StringComparison.Ordinal);

        // Методы семьи на месте и с контрактными значениями по умолчанию.
        Assert.Contains("public static ShaderMaterial Base(", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial BaseTransparent(", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial BaseDoubleSided(", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial BaseTransparentDoubleSided(", factory, StringComparison.Ordinal);
        Assert.Contains("bool doubleSided = false", factory, StringComparison.Ordinal);
        Assert.Contains("bool fullBright = false", factory, StringComparison.Ordinal);
        Assert.Contains("float overbright = BaseMinOverbright", factory, StringComparison.Ordinal);
        Assert.Contains("float alphaScissor = BaseDefaultAlphaScissor", factory, StringComparison.Ordinal);

        // Собираем через общие хелперы, а не дублируем установку uniform'ов.
        Assert.Contains("LoadShaderMaterial(shaderName)", factory, StringComparison.Ordinal);
        Assert.Contains("SetFullBright(material, fullBright)", factory, StringComparison.Ordinal);
        Assert.Contains("SetOverbright(material,", factory, StringComparison.Ordinal);
        Assert.Contains("SetDoubleSided(material, true)", factory, StringComparison.Ordinal);
        Assert.Contains("BaseTextureParam", factory, StringComparison.Ordinal);
        Assert.Contains("BaseColorParam", factory, StringComparison.Ordinal);
        Assert.Contains("public const string BaseAlphaScissorParam = \"alpha_scissor\";", factory, StringComparison.Ordinal);
    }

    [Fact]
    public void FactoryShaderNamesResolveToRealFiles()
    {
        string factory = ReadSource(FactoryPath);
        MatchCollection matches = Regex.Matches(
            factory,
            "public const string \\w*ShaderName = \"(?<name>[a-z0-9_]+)\";");

        var resolved = new List<string>();
        foreach (Match match in matches)
        {
            string name = match.Groups["name"].Value;
            resolved.Add(name);
            Assert.True(
                File.Exists(Path.Combine(RequireRepoRoot(), MaterialsDir, name + ".gdshader")),
                "Фабрика ссылается на несуществующий шейдер: " + name);
        }

        // Все четыре варианта семьи описаны константами, и каждый ведёт на свой файл.
        foreach (string name in ShaderNames)
        {
            Assert.Contains(name, resolved);
        }

        Assert.Equal(ShaderNames.Length, resolved.Count);
    }

    [Fact]
    public void FactoryRespectsDeterminismAndEngineBoundaries()
    {
        string factory = ReadSource(FactoryPath);

        // Детерминизм: фабрика материалов не бросает кости и не смотрит на часы.
        Assert.DoesNotContain("System.Random", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", factory, StringComparison.Ordinal);
        // В продакшн-коде никаких GD.Print/Console.WriteLine: предупреждения уже в LoadShaderMaterial.
        Assert.DoesNotContain("Console.WriteLine", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("GD.Print", factory, StringComparison.Ordinal);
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