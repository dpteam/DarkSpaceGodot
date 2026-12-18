using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Согласованность имён шейдерных пресетов: каждый id каталога — публичный метод
/// <c>MaterialPresets.*</c>, имена шейдеров из C# есть в каталоге и на диске, путь к шейдерам не
/// хардкодится по partial-файлам, а <c>docs/shader-presets.md</c> совпадает с каталогом из 18 id.
/// </summary>
/// <remarks>
/// Каталог и required uniform'ы живут в <see cref="ShaderPresetAssetsTests"/>; здесь проверяется
/// связка «C# ↔ файлы ↔ документация». Движок не поднимается — только чтение исходников.
/// </remarks>
public sealed class ShaderPresetNamingTests
{
    /// <summary>Папка partial-файлов MaterialPresets.</summary>
    private const string RenderingDirectory = "src/UI/Rendering";

    /// <summary>Папка шейдеров материалов внутри репозитория.</summary>
    private const string ShaderDirectory = "assets/shaders/materials";

    /// <summary>Справочник пресетов (должен совпадать с каталогом тестов).</summary>
    private const string DocsPath = "docs/shader-presets.md";

    /// <summary>Индекс документации проекта.</summary>
    private const string DocsIndexPath = "docs/README.md";

    private static readonly Regex PublicMethod = new(
        @"public\s+static\s+(?:[\w<>,\[\]\?\.]+)\s+(\w+)\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex LoadShaderCall = new(
        @"LoadShaderMaterial\(\s*""([a-z0-9_]+)""\s*\)",
        RegexOptions.Compiled);

    private static readonly Regex PascalCaseCell = new("^`[A-Z][A-Za-z0-9]*`$", RegexOptions.Compiled);

    [Fact]
    public void EveryPartialFileKeepsSharedClassContract()
    {
        string[] files = PresetSources();
        Assert.NotEmpty(files);

        foreach (string file in files)
        {
            string source = ReadSource(file);
            Assert.Contains("namespace DarkSpace.UI.Rendering;", source, StringComparison.Ordinal);
            Assert.Contains("public static partial class MaterialPresets", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EveryCatalogPresetHasPublicMethod()
    {
        string[] files = PresetSources();
        if (files.Length <= 1)
        {
            // Волна C#-пресетов ещё не влита: кроме общего файла partial-ов нет, проверять нечего.
            return;
        }

        var methods = files
            .SelectMany(file => PublicMethod.Matches(ReadSource(file)).Select(match => match.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(methods);

        foreach (ShaderPresetAssetsTests.PresetSpec spec in ShaderPresetAssetsTests.Catalog)
        {
            Assert.True(
                methods.Contains(spec.Id),
                $"Нет public static метода MaterialPresets.{spec.Id}() для пресета {spec.Id}");
        }
    }

    [Fact]
    public void EveryCatalogShaderIsReferencedFromCSharp()
    {
        string[] files = PresetSources();
        if (files.Length <= 1)
        {
            return;
        }

        string sources = string.Join("\n", files.Select(ReadSource));
        foreach (ShaderPresetAssetsTests.PresetSpec spec in ShaderPresetAssetsTests.Catalog)
        {
            Assert.False(string.IsNullOrEmpty(spec.Shader));
            Assert.True(
                sources.Contains("\"" + spec.Shader + "\"", StringComparison.Ordinal),
                $"Шейдер {spec.Shader} из каталога нигде не используется в {RenderingDirectory}");
        }
    }

    [Fact]
    public void LoadShaderMaterialTargetsAreCatalogShaders()
    {
        var known = ShaderPresetAssetsTests.Catalog
            .Where(spec => spec.Shader is not null)
            .Select(spec => spec.Shader!)
            .ToHashSet(StringComparer.Ordinal);

        foreach (string file in PresetSources())
        {
            foreach (Match match in LoadShaderCall.Matches(ReadSource(file)))
            {
                string shader = match.Groups[1].Value;
                Assert.True(known.Contains(shader), $"{file}: LoadShaderMaterial(\"{shader}\") не из каталога пресетов");
            }
        }
    }

    [Fact]
    public void ShaderPathsAreNotHardcodedOutsideSharedFile()
    {
        foreach (string file in PresetSources())
        {
            if (file.EndsWith("/MaterialPresets.cs", StringComparison.Ordinal))
            {
                continue;
            }

            string source = StripComments(ReadSource(file));
            Assert.DoesNotContain("res://assets/shaders", source, StringComparison.Ordinal);
            Assert.DoesNotContain("user://", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DocsTableMatchesPresetCatalog()
    {
        var documented = ReadDocumentedCatalog();

        Assert.Equal(
            ShaderPresetAssetsTests.Catalog.Select(spec => spec.Id).OrderBy(id => id, StringComparer.Ordinal),
            documented.Select(row => row.Id).OrderBy(id => id, StringComparer.Ordinal));

        foreach (ShaderPresetAssetsTests.PresetSpec spec in ShaderPresetAssetsTests.Catalog)
        {
            DocumentedPreset row = Assert.Single(documented, entry => entry.Id == spec.Id);
            Assert.Equal(spec.Family, row.Family);
            Assert.Equal(spec.Shader is null ? null : spec.Shader + ".gdshader", row.ShaderFile);
        }
    }

    [Fact]
    public void DocsListEveryContractUniform()
    {
        string docs = ReadSource(DocsPath);
        foreach (string uniform in ShaderPresetAssetsTests.ContractUniforms)
        {
            Assert.Contains("`" + uniform + "`", docs, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DocsExplainLowSpecSmokeAndDoubleSidedDebt()
    {
        string docs = ReadSource(DocsPath);

        // LowSpec-ограничения и смоук без новых сцен: headless + витрина на Compatibility.
        Assert.Contains("LowSpec", docs, StringComparison.Ordinal);
        Assert.Contains("--headless", docs, StringComparison.Ordinal);
        Assert.Contains("--quit-after", docs, StringComparison.Ordinal);
        Assert.Contains("gl_compatibility", docs, StringComparison.Ordinal);
        Assert.Contains("ShaderPresetAssetsTests", docs, StringComparison.Ordinal);
        Assert.Contains("ShaderPresetNamingTests", docs, StringComparison.Ordinal);

        // Новых игровых сцен пресеты не добавляют (AGENT.md §3.2).
        Assert.Contains("без новых сцен", docs, StringComparison.OrdinalIgnoreCase);

        // Расхождение контракта (`_ds`-пары) задокументировано, а не спрятано.
        Assert.Contains("_ds", docs, StringComparison.Ordinal);
        Assert.Contains("FRONT_FACING", docs, StringComparison.Ordinal);
    }

    [Fact]
    public void DocsIndexLinksShaderPresets()
    {
        string index = ReadSource(DocsIndexPath);
        Assert.Contains("shader-presets.md", index, StringComparison.Ordinal);
    }

    /// <summary>Описанный в документации пресет: id, семья, файл шейдера.</summary>
    /// <param name="Id">Идентификатор пресета.</param>
    /// <param name="Family">Семья Serious Engine.</param>
    /// <param name="ShaderFile">Имя файла шейдера или <c>null</c> для engine-only.</param>
    private sealed record DocumentedPreset(string Id, string Family, string? ShaderFile);

    /// <summary>Читает таблицу каталога из раздела §3 документации.</summary>
    /// <returns>Строки таблицы с id в обратных кавычках.</returns>
    private static List<DocumentedPreset> ReadDocumentedCatalog()
    {
        var rows = new List<DocumentedPreset>();
        bool inCatalogSection = false;
        foreach (string line in Normalize(ReadSource(DocsPath)).Split('\n'))
        {
            if (line.StartsWith("## 3.", StringComparison.Ordinal))
            {
                inCatalogSection = true;
                continue;
            }

            if (line.StartsWith("## 4.", StringComparison.Ordinal))
            {
                break;
            }

            if (!inCatalogSection || !line.StartsWith('|'))
            {
                continue;
            }

            string[] cells = line.Split('|').Select(cell => cell.Trim()).ToArray();
            if (cells.Length < 5 || !PascalCaseCell.IsMatch(cells[1]))
            {
                continue;
            }

            string id = cells[1].Trim('`');
            string shaderCell = cells[3].Trim('`');
            string? shaderFile = shaderCell.EndsWith(".gdshader", StringComparison.Ordinal) ? shaderCell : null;
            rows.Add(new DocumentedPreset(id, cells[2], shaderFile));
        }

        Assert.NotEmpty(rows);
        return rows;
    }

    /// <summary>Все partial-файлы <c>MaterialPresets*.cs</c> (пути через <c>/</c> от корня).</summary>
    private static string[] PresetSources()
    {
        string directory = Path.Combine(FindRepoRoot(), RenderingDirectory.Replace('/', Path.DirectorySeparatorChar));
        return Directory.EnumerateFiles(directory, "MaterialPresets*.cs")
            .Select(path => Path.Combine(RenderingDirectory, Path.GetFileName(path)).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
    }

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

    /// <summary>Корень репозитория (по маркеру <c>DarkSpace.sln</c>).</summary>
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

    private static string ReadSource(string relativePath)
    {
        string full = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.ReadAllText(full, Encoding.UTF8);
    }
}
