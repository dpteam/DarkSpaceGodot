using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Согласованность дизайн-документа <c>docs/liquid-flow-3d.md</c> с ядром: бюджеты LowSpec берутся
/// из <see cref="SeamlessQualityProfile"/>, типы жидкостей — из <see cref="SurfaceLiquid"/>, golden
/// снимка и ограничения бесшовного мира зафиксированы в тексте.
/// </summary>
/// <remarks>
/// Движок не поднимается: тест читает только файлы репозитория и константы ядра. Нужен, чтобы
/// документ не разъехался с кодом при следующем изменении профиля качества или перечня жидкостей.
/// </remarks>
public sealed class LiquidFlow3DDocsTests
{
    /// <summary>Путь к документу проектирования жидкости (через <c>/</c> от корня репозитория).</summary>
    private const string DocsPath = "docs/liquid-flow-3d.md";

    /// <summary>Префикс reviewed golden-хеша снимка мира.</summary>
    private const string GoldenPrefix = "7dcd9848";

    /// <summary>Документ существует, содержит таблицы и ключевые разделы дизайна.</summary>
    [Fact]
    public void DocHasDesignSectionsAndTables()
    {
        string docs = ReadDocs();

        string[] requiredSections =
        {
            "## 1. Место в архитектуре",
            "## 2. Что переносим из 2D FlowingLiquidAgent",
            "## 3. Адаптация 2D → 3D",
            "## 4. Типы жидкостей",
            "## 5. Океаны и endless-разливы",
            "## 6. Испарение и старение",
            "## 7. Блокообразование и реакции",
            "## 8. Детерминизм и сид",
            "## 9. Производительность",
            "## 10. Интеграция с процедурной поверхностью",
            "## 11. Снимки, сейвы и сеть",
            "## 13. Тест-матрица",
            "## 14. Фазы",
        };

        foreach (string section in requiredSections)
        {
            Assert.Contains(section, docs, StringComparison.Ordinal);
        }

        int tableRows = 0;
        foreach (string line in Normalize(docs).Split('\n'))
        {
            if (line.StartsWith("|---", StringComparison.Ordinal))
            {
                tableRows++;
            }
        }

        Assert.True(tableRows >= 10, $"Документ должен оставаться табличным: найдено {tableRows} таблиц.");
    }

    /// <summary>Формулы тика, пороги уровней и перевод в метры задокументированы.</summary>
    [Fact]
    public void DocDocumentsFlowPressureAndLevelFormulas()
    {
        string docs = ReadDocs();

        Assert.Contains("0 <= Trivial < Full <= OverflowFull <= Max", docs, StringComparison.Ordinal);
        Assert.Contains("flow = min(Level, room, DownUnits)", docs, StringComparison.Ordinal);
        Assert.Contains("head = 1 + (Level − OverflowFull − 1) · PressurePerLevel", docs, StringComparison.Ordinal);
        Assert.Contains("flow = min(head, room, UpUnits)", docs, StringComparison.Ordinal);
        Assert.Contains("flow = min((Level − LevelSide) / 2, SideUnits, room)", docs, StringComparison.Ordinal);
        Assert.Contains("height_meters = lerp(0, cellHeight, Level / Full)", docs, StringComparison.Ordinal);
        Assert.Contains("src/Core/Liquids", docs, StringComparison.Ordinal);
    }

    /// <summary>Числа бюджета LowSpec в документе совпадают с профилем качества ядра.</summary>
    [Fact]
    public void DocLowSpecBudgetMatchesCoreProfile()
    {
        string docs = ReadDocs();
        SeamlessQualityProfile lowSpec = SeamlessQualityProfile.ForLevel(SeamlessQualityLevel.LowSpec);

        AssertDocNumber(docs, "MaxChunksPerFrame", lowSpec.MaxChunksPerFrame);
        AssertDocNumber(docs, "MaxTrianglesPerFrame", lowSpec.MaxTrianglesPerFrame);
        AssertDocNumber(docs, "MaxMemoryBytesPerFrame", lowSpec.MaxMemoryBytesPerFrame);
        AssertDocNumber(docs, "MaxCachedChunks", lowSpec.MaxCachedChunks);
        AssertDocNumber(docs, "MaxCachedTriangles", lowSpec.MaxCachedTriangles);
        AssertDocNumber(docs, "MaxConcurrentGenerations", lowSpec.MaxConcurrentGenerations);
    }

    /// <summary>Все типы <see cref="SurfaceLiquid"/> упомянуты, нефть описана как расширение каталога.</summary>
    [Fact]
    public void DocCoversEverySurfaceLiquidKind()
    {
        string docs = ReadDocs();

        foreach (string name in Enum.GetNames<SurfaceLiquid>())
        {
            Assert.Matches("\\b" + name + "\\b", docs);
        }

        Assert.Contains("`SurfaceLiquid`", docs, StringComparison.Ordinal);
        Assert.Contains("`LiquidId`", docs, StringComparison.Ordinal);

        // Нефть пока не входит в SurfaceLiquid и описана как жидкость фазы P4.4.
        Assert.Contains("Нефть", docs, StringComparison.Ordinal);
        Assert.Contains("LiquidId = 4", docs, StringComparison.Ordinal);
    }

    /// <summary>Детерминизм и запрет недетерминированных API зафиксированы в тексте.</summary>
    [Fact]
    public void DocKeepsDeterminismRules()
    {
        string docs = ReadDocs();

        Assert.Contains("DeterministicRandom", docs, StringComparison.Ordinal);
        Assert.Contains("SeedHelper", docs, StringComparison.Ordinal);
        Assert.Contains("`System.Random`", docs, StringComparison.Ordinal);
        Assert.Contains("`GetHashCode`", docs, StringComparison.Ordinal);
        Assert.Contains("`DateTime`", docs, StringComparison.Ordinal);
        Assert.Contains("LiquidRegionDigest", docs, StringComparison.Ordinal);
        Assert.Contains("LiquidGridSnapshot", docs, StringComparison.Ordinal);
    }

    /// <summary>Снимок мира не меняется: схема, golden и отсутствие жидкости в снимке.</summary>
    [Fact]
    public void DocKeepsSnapshotGoldenUntouched()
    {
        string docs = ReadDocs();

        Assert.Contains("darkspace-snapshot-v9", docs, StringComparison.Ordinal);
        Assert.Contains(GoldenPrefix, docs, StringComparison.Ordinal);
        Assert.Contains("**Нет.** Снимок остаётся", docs, StringComparison.Ordinal);
    }

    /// <summary>Бесшовный мир, LowSpec 640×480 и шейдер лавы учтены без новых сцен.</summary>
    [Fact]
    public void DocCoversSeamlessLowSpecAndLavaShader()
    {
        string docs = ReadDocs();

        Assert.Contains("lava_displace.gdshader", docs, StringComparison.Ordinal);
        Assert.Contains("LavaDisplace", docs, StringComparison.Ordinal);
        Assert.Contains("MaterialPresets.MaxLavaAmplitude", docs, StringComparison.Ordinal);
        Assert.Contains("640×480", docs, StringComparison.Ordinal);
        Assert.Contains("LowSpec", docs, StringComparison.Ordinal);
        Assert.Contains("AnchorKind.Planet", docs, StringComparison.Ordinal);
        Assert.Contains("без загрузок и шторок", docs, StringComparison.Ordinal);
        Assert.Contains("Новых сцен", docs, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Сеть реплицирует только видимые чанки и не трогает тик полёта.</summary>
    [Fact]
    public void DocCoversVisibleOnlyReplication()
    {
        string docs = ReadDocs();

        Assert.Contains("Реплицируются только видимые регионы", docs, StringComparison.Ordinal);
        Assert.Contains("LiquidRegionDelta", docs, StringComparison.Ordinal);
        Assert.Contains("Тик полёта | не меняется", docs, StringComparison.Ordinal);
        Assert.Contains("LiquidReplicationVisibleOnlyTests", docs, StringComparison.Ordinal);
    }

    /// <summary>Документ сверен с реализованным ядром и картой прототипа, а не с черновиком.</summary>
    [Fact]
    public void DocMatchesImplementedCoreAndPrototypeMap()
    {
        string docs = ReadDocs();

        Assert.Contains("30c79ed", docs, StringComparison.Ordinal);
        Assert.Contains("liquid3d-core.md", docs, StringComparison.Ordinal);
        Assert.Contains("prototype-mapping.md", docs, StringComparison.Ordinal);
        Assert.Contains("`LiquidGrid3D`", docs, StringComparison.Ordinal);
        Assert.Contains("`LiquidFlowSolver`", docs, StringComparison.Ordinal);
        Assert.Contains("`LiquidCell`", docs, StringComparison.Ordinal);
        Assert.Contains("`LiquidCatalog`", docs, StringComparison.Ordinal);
        Assert.Contains("`ILiquidWorldSink`", docs, StringComparison.Ordinal);
        Assert.Contains("`CellBudgetPerTick`", docs, StringComparison.Ordinal);
        Assert.Contains("DefaultCellBudgetPerTick = 4096", docs, StringComparison.Ordinal);
        Assert.Contains("LiquidFlow3DTests", docs, StringComparison.Ordinal);
        Assert.Contains("P4.0", docs, StringComparison.Ordinal);
    }

    /// <summary>Каждое число бюджета из блока документа совпадает с ожидаемым значением.</summary>
    /// <param name="docs">Текст документа.</param>
    /// <param name="name">Имя параметра профиля.</param>
    /// <param name="expected">Ожидаемое значение из ядра.</param>
    private static void AssertDocNumber(string docs, string name, long expected)
    {
        Match match = Regex.Match(
            Normalize(docs),
            "^\\s*" + Regex.Escape(name) + "\\s*=\\s*(\\d+)\\s*$",
            RegexOptions.Multiline);

        Assert.True(match.Success, $"В {DocsPath} нет строки бюджета `{name} = ...`.");
        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), match.Groups[1].Value);
    }

    /// <summary>Читает документ как UTF-8 и приводит переводы строк к <c>\n</c>.</summary>
    private static string ReadDocs()
    {
        string full = Path.Combine(FindRepositoryRoot(), DocsPath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Не найден {DocsPath}.");
        return Normalize(File.ReadAllText(full, Encoding.UTF8));
    }

    /// <summary>Нормализует переводы строк, чтобы регулярки и разбиение работали одинаково.</summary>
    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>Корень репозитория (по маркеру <c>DarkSpace.sln</c>).</summary>
    private static string FindRepositoryRoot()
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
}