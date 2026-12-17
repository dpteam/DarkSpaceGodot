using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Naming;
using Xunit;
using Xunit.Sdk;

namespace DarkSpace.Tests.Unit;

/// <summary>Детерминизм, грамматика, границы и превью процедурных названий построек.</summary>
public sealed class StructureNameGeneratorTests
{
    [Fact]
    public void Generate_SameSeedKindAndId_IsDeterministic()
    {
        ulong[] seeds = { 0UL, 1UL, 42UL, 0xDEADBEEFCAFEBABEUL, ulong.MaxValue };
        string[] ids = { "a", "station:1", "faction:free-traders:station:17", string.Empty };
        foreach (ulong seed in seeds)
        {
            foreach (StructureKind kind in StructureKindInfo.All)
            {
                foreach (string id in ids)
                {
                    StructureName first = StructureNameGenerator.Generate(seed, kind, id);
                    StructureName second = StructureNameGenerator.Generate(seed, kind, id);
                    Assert.Equal(first.Name, second.Name);
                    Assert.Equal(first.Kind, second.Kind);
                    Assert.Equal(first.Pattern, second.Pattern);
                    Assert.Equal(first.EntityId, second.EntityId);
                    Assert.True(first.Kind == kind);
                    Assert.True(first.DisplayLength == first.Name.Length);

                    var registryA = new StructureNameRegistry(seed);
                    var registryB = new StructureNameRegistry(seed);
                    StructureName uniqueA = StructureNameGenerator.GenerateUnique(seed, kind, id + ":u", registryA);
                    StructureName uniqueB = StructureNameGenerator.GenerateUnique(seed, kind, id + ":u", registryB);
                    Assert.Equal(uniqueA.Name, uniqueB.Name);
                    Assert.Equal(uniqueA.Pattern, uniqueB.Pattern);
                }
            }
        }
    }

    [Fact]
    public void Generate_NumericId_MatchesCanonicalStringId()
    {
        foreach (StructureKind kind in StructureKindInfo.All)
        {
            StructureName numeric = StructureNameGenerator.Generate(777UL, kind, 42UL);
            StructureName text = StructureNameGenerator.Generate(777UL, kind, "entity:42");
            Assert.Equal(text.Name, numeric.Name);
            Assert.Equal(text.Pattern, numeric.Pattern);
            Assert.Equal("entity:42", numeric.EntityId);
        }
    }

    [Fact]
    public void Generate_DifferentSeedsAndIds_ProduceVariety()
    {
        var seedA = new HashSet<string>(StringComparer.Ordinal);
        var seedB = new HashSet<string>(StringComparer.Ordinal);
        var seedARepeat = new HashSet<string>(StringComparer.Ordinal);
        int differences = 0;
        for (int i = 0; i < 32; i++)
        {
            string id = "variety:" + i.ToString(CultureInfo.InvariantCulture);
            StructureName a = StructureNameGenerator.Generate(101UL, StructureKind.Ship, id);
            StructureName b = StructureNameGenerator.Generate(202UL, StructureKind.Ship, id);
            StructureName aRepeat = StructureNameGenerator.Generate(101UL, StructureKind.Ship, id);
            seedA.Add(a.Name);
            seedB.Add(b.Name);
            seedARepeat.Add(aRepeat.Name);
            if (!string.Equals(a.Name, b.Name, StringComparison.Ordinal))
            {
                differences++;
            }
        }

        Assert.True(seedA.Count >= 16, $"Ожидалось разнообразие имён, получено {seedA.Count}.");
        Assert.True(seedB.Count >= 16, $"Ожидалось разнообразие имён, получено {seedB.Count}.");
        Assert.Equal(seedA, seedARepeat);
        Assert.True(differences >= 16, $"Смена сида должна менять большинство имён, изменено {differences}.");
    }

    [Fact]
    public void AllKinds_ProduceNonEmptySensibleUniqueNames()
    {
        const ulong Seed = 12345UL;
        const int Samples = 300;
        var allPatterns = new HashSet<StructureNamePattern>();
        foreach (StructureKind kind in StructureKindInfo.All)
        {
            var registry = new StructureNameRegistry(Seed);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var patterns = new HashSet<StructureNamePattern>();
            for (int i = 0; i < Samples; i++)
            {
                string id = string.Create(CultureInfo.InvariantCulture, $"test:{StructureKindInfo.Key(kind)}:{i}");
                StructureName item = StructureNameGenerator.GenerateUnique(Seed, kind, id, registry);
                Assert.True(item.Kind == kind);
                Assert.Equal(kind, item.Kind);
                Assert.Equal(item.Kind, StructureKindInfo.All[(int)kind]);
                Assert.Equal(id, item.EntityId);
                Assert.False(string.IsNullOrWhiteSpace(item.Name));
                Assert.True(NameIsSane(item.Name), "Неразумное имя: " + item.Name);
                Assert.True(item.Name.Length >= StructureNamingLimits.MinDisplayLength);
                Assert.True(item.Name.Length <= StructureNamingLimits.MaxDisplayLength, "Длина имени: " + item.Name);
                Assert.True(char.IsUpper(item.Name[0]), "Имя должно начинаться с заглавной: " + item.Name);
                Assert.DoesNotContain("{", item.Name, StringComparison.Ordinal);
                Assert.DoesNotContain("}", item.Name, StringComparison.Ordinal);
                Assert.DoesNotContain("  ", item.Name, StringComparison.Ordinal);
                Assert.Equal(item.Name, item.Name.Trim());
                Assert.Equal(item.KindTitle, StructureKindInfo.Title(kind));
                Assert.False(string.IsNullOrWhiteSpace(item.PatternTitle));
                Assert.True(registry.IsNameUsed(item.Name));
                Assert.True(names.Add(item.Name), "Дубликат имени: " + item.Name);
                patterns.Add(item.Pattern);
                allPatterns.Add(item.Pattern);
                AssertGrammarValid(item);
            }

            Assert.Equal(Samples, registry.Count);
            Assert.True(patterns.Count >= 5, $"Вид {kind} дал слишком мало шаблонов: {patterns.Count}.");
        }

        Assert.Equal(StructureNameCatalog.Patterns.Count, allPatterns.Count);
        foreach (StructureNamePattern pattern in Enum.GetValues<StructureNamePattern>())
        {
            Assert.Contains(pattern, allPatterns);
        }
    }

    [Fact]
    public void Generate_AcrossManySeeds_StaysWithinBounds()
    {
        for (ulong seed = 0; seed < 64; seed++)
        {
            foreach (StructureKind kind in StructureKindInfo.All)
            {
                for (int i = 0; i < 8; i++)
                {
                    string id = string.Create(CultureInfo.InvariantCulture, $"seeds:{i}");
                    StructureName item = StructureNameGenerator.Generate(seed, kind, id);
                    Assert.False(string.IsNullOrWhiteSpace(item.Name));
                    Assert.InRange(item.Name.Length, StructureNamingLimits.MinDisplayLength, StructureNamingLimits.MaxDisplayLength);
                    Assert.Equal(item.Name, item.Name.Trim());
                }
            }
        }
    }

    [Fact]
    public void Catalog_GrammarData_IsCompleteAndFitsBounds()
    {
        Assert.Equal(13, StructureKindInfo.All.Count);
        foreach (StructureKind kind in StructureKindInfo.All)
        {
            Assert.True(StructureKindInfo.IsDefined(kind));
            Assert.False(string.IsNullOrWhiteSpace(StructureKindInfo.Title(kind)));
            Assert.False(string.IsNullOrWhiteSpace(StructureKindInfo.Key(kind)));
            Assert.Equal(StructureNameCatalog.Patterns.Count, StructureNameCatalog.GetPatterns(kind).Count);
        }

        foreach (StructureNamePattern pattern in Enum.GetValues<StructureNamePattern>())
        {
            StructureNamePatternInfo info = StructureNameCatalog.PatternInfo(pattern);
            Assert.True(info.Pattern == pattern);
            Assert.False(string.IsNullOrWhiteSpace(info.Template));
            Assert.False(string.IsNullOrWhiteSpace(info.Title));
            Assert.False(string.IsNullOrWhiteSpace(info.Grammar));
        }

        Assert.NotEmpty(StructureNameCatalog.Adjectives);
        foreach (NameAdjective adjective in StructureNameCatalog.Adjectives)
        {
            foreach (GrammaticalGender gender in Enum.GetValues<GrammaticalGender>())
            {
                string form = adjective.Form(gender);
                Assert.False(string.IsNullOrWhiteSpace(form));
                Assert.Equal(form, form.Trim());
            }
        }

        Assert.NotEmpty(StructureNameCatalog.GenitivePhrases);
        Assert.NotEmpty(StructureNameCatalog.Aliases);
        Assert.NotEmpty(StructureNameCatalog.Dedications);
        AssertNoWhitespaceIssues(StructureNameCatalog.GenitivePhrases);
        AssertNoWhitespaceIssues(StructureNameCatalog.Aliases);
        AssertNoWhitespaceIssues(StructureNameCatalog.Dedications);

        int longestNoun = 0;
        foreach (StructureKind kind in StructureKindInfo.All)
        {
            IReadOnlyList<NameNoun> nouns = StructureNameCatalog.GetNouns(kind);
            Assert.True(nouns.Count >= 4, $"Мало существительных для {kind}.");
            foreach (NameNoun noun in nouns)
            {
                Assert.False(string.IsNullOrWhiteSpace(noun.Nominative));
                Assert.Equal(noun.Nominative, noun.Nominative.Trim());
                Assert.True(Enum.IsDefined(noun.Gender));
                longestNoun = Math.Max(longestNoun, noun.Nominative.Length);
            }
        }

        foreach (NameNoun noun in StructureNameCatalog.GetNouns(StructureKind.Ruin))
        {
            Assert.True(Enum.IsDefined(noun.Gender));
        }

        foreach (string alias in StructureNameCatalog.Aliases)
        {
            Assert.True(alias.Length + 3 + longestNoun <= StructureNamingLimits.MaxDisplayLength, "Прозвище не влезает: " + alias);
        }

        foreach (string dedication in StructureNameCatalog.Dedications)
        {
            Assert.True(dedication.Length + 6 + longestNoun <= StructureNamingLimits.MaxDisplayLength, "Посвящение не влезает: " + dedication);
        }

        // Хотя бы один оборот в родительном падеже должен помещаться в лимит с самым длинным существительным.
        bool anyGenitiveFits = false;
        foreach (string genitive in StructureNameCatalog.GenitivePhrases)
        {
            if (genitive.Length + 1 + longestNoun <= StructureNamingLimits.MaxDisplayLength)
            {
                anyGenitiveFits = true;
                break;
            }
        }

        Assert.True(anyGenitiveFits);
    }

    [Fact]
    public void Query_Preview_IsDeterministicUniqueAndCyclesKinds()
    {
        const ulong Seed = 555UL;
        IReadOnlyList<StructureNamePreview> first = StructureNameGenerator.Query(Seed, StructureKind.Station, 24);
        IReadOnlyList<StructureNamePreview> second = StructureNameGenerator.Query(Seed, StructureKind.Station, 24);
        Assert.Equal(24, first.Count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(i, first[i].Index);
            Assert.Equal(StructureKind.Station, first[i].Kind);
            Assert.Equal(first[i].Name, second[i].Name);
            Assert.Equal(first[i].Pattern, second[i].Pattern);
            Assert.Equal(first[i].EntityId, second[i].EntityId);
            Assert.StartsWith("preview:station:", first[i].EntityId, StringComparison.Ordinal);
            Assert.True(names.Add(first[i].Name), "Дубликат в превью: " + first[i].Name);
            Assert.True(first[i].Name.Length <= StructureNamingLimits.MaxDisplayLength);
            Assert.Equal(StructureKindInfo.Title(StructureKind.Station), first[i].KindTitle);
            Assert.False(string.IsNullOrWhiteSpace(first[i].PatternTemplate));
        }

        IReadOnlyList<StructureNamePreview> all = StructureNameGenerator.PreviewAll(Seed, 26);
        Assert.Equal(26, all.Count);
        var allNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < all.Count; i++)
        {
            Assert.Equal(StructureKindInfo.All[i % StructureKindInfo.All.Count], all[i].Kind);
            Assert.True(allNames.Add(all[i].Name), "Дубликат в общем превью: " + all[i].Name);
            Assert.StartsWith("preview:all:", all[i].EntityId, StringComparison.Ordinal);
        }

        IReadOnlyList<StructureNamePreview> page0 = StructureNameGenerator.Preview(Seed, StructureKind.Tower, 8, 0);
        IReadOnlyList<StructureNamePreview> page1 = StructureNameGenerator.Preview(Seed, StructureKind.Tower, 8, 1);
        for (int i = 0; i < page0.Count; i++)
        {
            Assert.NotEqual(page0[i].EntityId, page1[i].EntityId);
            Assert.Equal(i, page1[i].Index);
        }

        IReadOnlyList<StructureNamePreview> preview = StructureNameGenerator.Preview(Seed, StructureKind.Farm, 8, 3);
        Assert.Equal(8, preview.Count);
        foreach (StructureNamePreview item in preview)
        {
            Assert.Equal(StructureKind.Farm, item.Kind);
            Assert.True(item.DisplayLength <= StructureNamingLimits.MaxDisplayLength);
            Assert.False(string.IsNullOrWhiteSpace(item.PatternTitle));
        }
    }

    [Fact]
    public void Query_And_Generate_ValidateBoundsAndKinds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameGenerator.Query(1UL, StructureKind.Building, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameGenerator.Query(1UL, StructureKind.Building, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureNameGenerator.Query(1UL, StructureKind.Building, StructureNamingLimits.MaxPreviewCount + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameGenerator.Query(1UL, StructureKind.Building, 8, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameGenerator.Query(1UL, (StructureKind)999, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameGenerator.Generate(1UL, (StructureKind)(-1), "id"));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameGenerator.Generate(1UL, (StructureKind)999, "id"));
        Assert.Throws<ArgumentNullException>(() => StructureNameGenerator.Generate(1UL, StructureKind.Building, (string)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = StructureKindInfo.Title((StructureKind)999); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = StructureKindInfo.Key((StructureKind)999); });
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameCatalog.PatternInfo((StructureNamePattern)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameCatalog.GetNouns((StructureKind)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureNameCatalog.GetPatterns((StructureKind)999));
        IReadOnlyList<StructureNamePreview> max = StructureNameGenerator.PreviewAll(1UL, StructureNamingLimits.MaxPreviewCount);
        Assert.Equal(StructureNamingLimits.MaxPreviewCount, max.Count);
        var maxNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (StructureNamePreview item in max)
        {
            Assert.True(maxNames.Add(item.Name), "Дубликат в максимальном превью: " + item.Name);
        }
    }

    private static bool NameIsSane(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        foreach (char c in name)
        {
            if (c == '\n' || c == '\r' || c == '\t')
            {
                return false;
            }
        }

        return true;
    }

    private static void AssertNoWhitespaceIssues(IReadOnlyList<string> values)
    {
        foreach (string value in values)
        {
            Assert.False(string.IsNullOrWhiteSpace(value));
            Assert.Equal(value, value.Trim());
            Assert.DoesNotContain("  ", value, StringComparison.Ordinal);
        }
    }

    private static void AssertGrammarValid(StructureName item)
    {
        string name = item.Name;
        IReadOnlyList<NameNoun> nouns = StructureNameCatalog.GetNouns(item.Kind);
        switch (item.Pattern)
        {
            case StructureNamePattern.AdjectiveKind:
            {
                int split = name.IndexOf(' ');
                Assert.True(split > 0, "Нет пробела в шаблоне AdjectiveKind: " + name);
                string adjective = name[..split];
                string nounText = name[(split + 1)..];
                NameNoun noun = RequireNounExact(nouns, nounText);
                Assert.True(HasAdjectiveForm(adjective, noun.Gender), "Нет согласования: " + name);
                break;
            }

            case StructureNamePattern.KindOfGenitive:
            {
                NameNoun noun = RequireNounWithSeparator(nouns, name, " ");
                string genitive = name[(noun.Nominative.Length + 1)..];
                Assert.Contains(genitive, StructureNameCatalog.GenitivePhrases);
                break;
            }

            case StructureNamePattern.KindQuotedAlias:
            {
                NameNoun noun = RequireNounWithSeparator(nouns, name, " «");
                Assert.EndsWith("»", name, StringComparison.Ordinal);
                string alias = name[(noun.Nominative.Length + 2)..^1];
                Assert.Contains(alias, StructureNameCatalog.Aliases);
                break;
            }

            case StructureNamePattern.KindNumber:
            {
                NameNoun noun = RequireNounWithSeparator(nouns, name, " №");
                string numberText = name[(noun.Nominative.Length + 2)..];
                Assert.True(
                    int.TryParse(numberText, NumberStyles.None, CultureInfo.InvariantCulture, out int number),
                    "Некорректный номер: " + name);
                Assert.InRange(number, 2, 999);
                break;
            }

            case StructureNamePattern.KindDedication:
            {
                const string Link = " имени ";
                NameNoun noun = RequireNounWithSeparator(nouns, name, Link);
                string dedication = name[(noun.Nominative.Length + Link.Length)..];
                Assert.Contains(dedication, StructureNameCatalog.Dedications);
                break;
            }

            case StructureNamePattern.AdjectiveKindQuotedAlias:
            {
                int quoteIndex = name.IndexOf(" «", StringComparison.Ordinal);
                Assert.True(quoteIndex > 0, "Нет прозвища в шаблоне: " + name);
                Assert.EndsWith("»", name, StringComparison.Ordinal);
                string alias = name[(quoteIndex + 2)..^1];
                Assert.Contains(alias, StructureNameCatalog.Aliases);
                string before = name[..quoteIndex];
                int split = before.IndexOf(' ');
                Assert.True(split > 0, "Нет прилагательного в шаблоне: " + name);
                string adjective = before[..split];
                string nounText = before[(split + 1)..];
                NameNoun noun = RequireNounExact(nouns, nounText);
                Assert.True(HasAdjectiveForm(adjective, noun.Gender), "Нет согласования: " + name);
                break;
            }

            default:
                throw new XunitException("Неизвестный шаблон: " + item.Pattern);
        }
    }

    private static bool HasAdjectiveForm(string adjective, GrammaticalGender gender)
    {
        foreach (NameAdjective candidate in StructureNameCatalog.Adjectives)
        {
            if (string.Equals(candidate.Form(gender), adjective, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static NameNoun RequireNounExact(IReadOnlyList<NameNoun> nouns, string nounText)
    {
        foreach (NameNoun noun in nouns)
        {
            if (string.Equals(noun.Nominative, nounText, StringComparison.Ordinal))
            {
                return noun;
            }
        }

        throw new XunitException("Существительное не из каталога: " + nounText);
    }

    private static NameNoun RequireNounWithSeparator(IReadOnlyList<NameNoun> nouns, string name, string separator)
    {
        foreach (NameNoun noun in nouns)
        {
            if (name.StartsWith(noun.Nominative + separator, StringComparison.Ordinal))
            {
                return noun;
            }
        }

        throw new XunitException("Имя не начинается с существительного вида и разделителя: " + name);
    }
}
