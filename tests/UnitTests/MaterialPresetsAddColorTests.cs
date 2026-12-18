using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты пресетов Add/Add DS/Color/Invisible/Translucent: шейдеры
/// <c>assets/shaders/materials/*.gdshader</c> и фабрика
/// <c>src/UI/Rendering/MaterialPresets.AddColor.cs</c>.
/// Тесты читают исходники, чтобы не тянуть движок в unit-тесты (как SpaceSkyRenderTests).
/// </summary>
public sealed class MaterialPresetsAddColorTests
{
    private const string AddShaderPath = "assets/shaders/materials/add.gdshader";
    private const string AddDoubleSidedShaderPath = "assets/shaders/materials/add_ds.gdshader";
    private const string ColorShaderPath = "assets/shaders/materials/color.gdshader";
    private const string InvisibleShaderPath = "assets/shaders/materials/invisible.gdshader";
    private const string TranslucentShaderPath = "assets/shaders/materials/translucent.gdshader";
    private const string FactoryPath = "src/UI/Rendering/MaterialPresets.AddColor.cs";

    private static readonly string[] AllShaderPaths =
    {
        AddShaderPath,
        AddDoubleSidedShaderPath,
        ColorShaderPath,
        InvisibleShaderPath,
        TranslucentShaderPath,
    };

    [Fact]
    public void AddShaderIsAdditiveUnshadedAndNeverWritesDepth()
    {
        string shader = StripComments(ReadSource(AddShaderPath));

        Assert.Contains("blend_add", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("unshaded", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("cull_disabled", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("depth_draw_never", RenderModeLine(shader), StringComparison.Ordinal);
        // Add — аддитивный слой Serious Engine: свет не считается, глубина не пишется.
        Assert.DoesNotContain("depth_draw_always", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("depth_draw_opaque", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void AddShaderSupportsDoubleSidedFullBrightAndOverbright()
    {
        string shader = StripComments(ReadSource(AddShaderPath));

        Assert.Contains("uniform sampler2D base_texture", shader, StringComparison.Ordinal);
        Assert.Contains("uniform vec4 base_color", shader, StringComparison.Ordinal);
        Assert.Contains("uniform bool double_sided", shader, StringComparison.Ordinal);
        Assert.Contains("uniform bool full_bright", shader, StringComparison.Ordinal);
        Assert.Contains("uniform float overbright", shader, StringComparison.Ordinal);

        // Двусторонность без второго варианта шейдера: cull_disabled + discard по FRONT_FACING.
        Assert.Contains("if (!FRONT_FACING && !double_sided)", shader, StringComparison.Ordinal);
        Assert.Contains("discard;", shader, StringComparison.Ordinal);
        // Full bright: ALBEDO = 0, цвет уходит в EMISSION.
        Assert.Contains("ALBEDO = vec3(0.0);", shader, StringComparison.Ordinal);
        Assert.Contains("EMISSION = col;", shader, StringComparison.Ordinal);

        // LowSpec: ровно одна выборка текстуры на слой, никаких экранных буферов.
        Assert.Equal(1, CountOccurrences(shader, "texture("));
    }

    [Fact]
    public void AddDoubleSidedVariantStartsWithTwoSidedFlagOn()
    {
        string shader = StripComments(ReadSource(AddDoubleSidedShaderPath));

        Assert.Contains("blend_add", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("depth_draw_never", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("cull_disabled", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("uniform bool double_sided = true;", shader, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(shader, "texture("));
    }

    [Fact]
    public void ColorShaderIsFlatUnshadedColourWithoutTexture()
    {
        string shader = StripComments(ReadSource(ColorShaderPath));

        Assert.Contains("unshaded", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("cull_disabled", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("uniform vec4 base_color", shader, StringComparison.Ordinal);
        Assert.Contains("ALBEDO = base_color.rgb;", shader, StringComparison.Ordinal);
        Assert.Contains("ALPHA = clamp(base_color.a, 0.0, 1.0);", shader, StringComparison.Ordinal);
        Assert.Contains("if (!FRONT_FACING && !double_sided)", shader, StringComparison.Ordinal);

        // Color — заливка без текстуры: ни семплера, ни выборок.
        Assert.DoesNotContain("sampler2D", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("texture(", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("base_texture", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void InvisibleShaderDrawsNothing()
    {
        string shader = StripComments(ReadSource(InvisibleShaderPath));

        Assert.Contains("depth_draw_never", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("shadows_disabled", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("discard;", shader, StringComparison.Ordinal);

        // Невидимый пресет ничего не выводит: ни цвета, ни текстуры, ни эмиссии.
        Assert.DoesNotContain("ALBEDO", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("EMISSION", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("ALPHA", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("sampler2D", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void TranslucentShaderBlendsAlphaAndKeepsDepthUntouched()
    {
        string shader = StripComments(ReadSource(TranslucentShaderPath));

        Assert.Contains("blend_mix", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("depth_draw_never", RenderModeLine(shader), StringComparison.Ordinal);
        Assert.Contains("cull_disabled", RenderModeLine(shader), StringComparison.Ordinal);

        // Одна выборка и один проход: задняя грань — разворот нормали, а не второй draw.
        Assert.Equal(1, CountOccurrences(shader, "texture("));
        Assert.Contains("if (!FRONT_FACING && !double_sided)", shader, StringComparison.Ordinal);
        // Нормаль задней грани разворачивает движок (cull_disabled): ручной разворот запрещён.
        Assert.DoesNotContain("NORMAL = -NORMAL", shader, StringComparison.Ordinal);
        Assert.Contains("ALPHA = clamp(tex.a * base_color.a, 0.0, 1.0);", shader, StringComparison.Ordinal);
        Assert.Contains("uniform bool full_bright", shader, StringComparison.Ordinal);
        Assert.Contains("EMISSION = col;", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void MaterialShadersStayLowSpecSafeAndDeterministic()
    {
        foreach (string path in AllShaderPaths)
        {
            string shader = StripComments(ReadSource(path));

            // Анимации нет вовсе; если появится — только через time_seconds, не через TIME.
            Assert.DoesNotContain("TIME", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("SCREEN_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("hint_screen_texture", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("DEPTH_TEXTURE", shader, StringComparison.Ordinal);
            Assert.DoesNotContain("cubemap", shader, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("res://", shader, StringComparison.Ordinal);
            // Максимум 1–2 выборки на слой: аддитивный и полупрозрачный — по одной.
            Assert.InRange(CountOccurrences(shader, "texture("), 0, 2);
        }
    }

    [Fact]
    public void FactoryBuildsEveryPresetThroughSharedConstantsAndHelpers()
    {
        string factory = ReadSource(FactoryPath);

        // Методы семейства объявлены в partial-файле и возвращают ShaderMaterial.
        Assert.Contains("public static partial class MaterialPresets", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial Add(", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial AddDoubleSided(", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial Color(Color color", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial Invisible()", factory, StringComparison.Ordinal);
        Assert.Contains("public static ShaderMaterial Translucent(", factory, StringComparison.Ordinal);

        // Имена шейдеров совпадают с файлами в assets/shaders/materials.
        Assert.Contains("LoadShaderMaterial(\"add\")", factory, StringComparison.Ordinal);
        Assert.Contains("LoadShaderMaterial(\"add_ds\")", factory, StringComparison.Ordinal);
        Assert.Contains("LoadShaderMaterial(\"color\")", factory, StringComparison.Ordinal);
        Assert.Contains("LoadShaderMaterial(\"invisible\")", factory, StringComparison.Ordinal);
        Assert.Contains("LoadShaderMaterial(\"translucent\")", factory, StringComparison.Ordinal);

        // Uniform'ы — только через общие константы контракта, без строковых литералов.
        Assert.Contains("BaseTextureParam", factory, StringComparison.Ordinal);
        Assert.Contains("BaseColorParam", factory, StringComparison.Ordinal);
        Assert.Contains("SetDoubleSided(material", factory, StringComparison.Ordinal);
        Assert.Contains("SetFullBright(material", factory, StringComparison.Ordinal);
        Assert.Contains("SetOverbright(material", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("\"base_color\"", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("\"double_sided\"", factory, StringComparison.Ordinal);

        // Детерминизм: никакой случайности/времени/хэшей платформы в фабрике материалов.
        Assert.DoesNotContain("System.Random", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", factory, StringComparison.Ordinal);
    }

    [Fact]
    public void FactoryPassesTextureOnlyWhenProvided()
    {
        string factory = ReadSource(FactoryPath);

        // null-текстура не превращается в битый Variant: остаётся белая заглушка движка.
        Assert.Contains("if (texture is not null)", factory, StringComparison.Ordinal);
        Assert.Contains("SetShaderParameter(BaseTextureParam, texture)", factory, StringComparison.Ordinal);
    }

    /// <summary>Возвращает строку <c>render_mode</c>: проверки режимов не должны ловить прозу.</summary>
    private static string RenderModeLine(string shader)
    {
        foreach (string line in shader.Split('\n'))
        {
            if (line.TrimStart().StartsWith("render_mode", StringComparison.Ordinal))
            {
                return line;
            }
        }

        Assert.Fail("В шейдере нет строки render_mode");
        return string.Empty;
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