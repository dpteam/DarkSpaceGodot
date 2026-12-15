using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using DarkSpace.Core.Companion;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты марковского генератора реплик «Фаната Архитектора»: корпус, детерминизм,
/// контексты, ограничения длины/запрещённых слов, культурная независимость и бюджет времени.
/// </summary>
public sealed class CompanionMarkovTests
{
    private static readonly string[] AddressMarkers = { "капитан", "шеф", "святейш", "пилот", "командир" };

    [Fact]
    public void Corpus_BuiltIn_IsValid_AndCoversLoreAndContexts()
    {
        Assert.Empty(FanCompanionCorpus.ValidateAll());
        Assert.Empty(FanCompanionCorpus.Base.Validate());
        Assert.True(FanCompanionCorpus.BasePhraseCount >= 120);
        Assert.Equal(FanEventTags.All.Count, FanCompanionCorpus.ContextTags.Count);

        foreach (string tag in FanEventTags.All)
        {
            IReadOnlyList<string> extra = FanCompanionCorpus.PhrasesFor(tag);
            Assert.True(extra.Count >= 10, $"Контекст {tag} слишком мал: {extra.Count}.");
            MarkovCorpus forContext = FanCompanionCorpus.ForContext(tag);
            Assert.True(forContext.Count >= FanCompanionCorpus.BasePhraseCount + 10);
            Assert.Empty(forContext.Validate());
        }

        string lore = string.Join(' ', FanCompanionCorpus.Base.Phrases);
        Assert.Contains("Архитектор", lore, StringComparison.Ordinal);
        Assert.Contains("Вселенское Православие", lore, StringComparison.Ordinal);
        Assert.Contains("десятина", lore, StringComparison.Ordinal);
        Assert.Contains("бэкап души", lore, StringComparison.Ordinal);
        Assert.Contains("колобк", lore, StringComparison.Ordinal);
        Assert.Contains("компот", lore, StringComparison.Ordinal);
        Assert.Contains("Каскадёр", lore, StringComparison.Ordinal);
        Assert.Contains("суперкруиз", lore, StringComparison.Ordinal);
        Assert.Contains("топливо", lore, StringComparison.Ordinal);
        Assert.Contains("самый преданный фанат", lore, StringComparison.Ordinal);
    }

    [Fact]
    public void GenerateLine_IsDeterministic_ForSameSeedIndexAndTag()
    {
        foreach (string tag in FanEventTags.All)
        {
            for (int call = 0; call < 8; call++)
            {
                string a = MarkovTextGenerator.GenerateLineAt(0x51A7UL, call, tag);
                string b = MarkovTextGenerator.GenerateLineAt(0x51A7UL, call, tag);
                Assert.Equal(a, b);
            }
        }

        Assert.Equal(MarkovTextGenerator.ReactToAt("cascade", 42, 3), MarkovTextGenerator.ReactToAt("cascade", 42, 3));
        Assert.Equal(MarkovTextGenerator.GenerateLineAt(7, -5, "random"), MarkovTextGenerator.GenerateLineAt(7, -5, "random"));
    }

    [Fact]
    public void DifferentSeedsAndCalls_ProduceDifferentLines()
    {
        var bySeed = new HashSet<string>(StringComparer.Ordinal);
        var byCall = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 40; i++)
        {
            bySeed.Add(MarkovTextGenerator.GenerateLineAt((ulong)i, 0, "random"));
            byCall.Add(MarkovTextGenerator.GenerateLineAt(123UL, i, "random"));
        }

        Assert.True(bySeed.Count >= 30, $"Мало разнообразия по сидам: {bySeed.Count}.");
        Assert.True(byCall.Count >= 30, $"Мало разнообразия по вызовам: {byCall.Count}.");
    }

    [Fact]
    public void Instance_Sequence_MatchesStateless_AndIncrementsCallIndex()
    {
        var first = new MarkovTextGenerator();
        var second = new MarkovTextGenerator();
        string? previous = null;
        for (int i = 0; i < 20; i++)
        {
            string tag = FanEventTags.All[i % FanEventTags.All.Count];
            Assert.Equal(i, first.CallCount);
            string lineA = first.GenerateLine(0xBEEFUL, tag);
            string lineB = second.GenerateLine(0xBEEFUL, tag);
            string expected = MarkovTextGenerator.GenerateLineAt(0xBEEFUL, i, tag, previous);
            Assert.Equal(lineA, lineB);
            Assert.Equal(expected, lineA);
            Assert.Equal(lineA, first.LastLine);
            Assert.Equal(i + 1, first.CallCount);
            Assert.NotEqual(previous, lineA);
            previous = lineA;
        }

        first.Reset();
        Assert.Equal(0, first.CallCount);
        Assert.Null(first.LastLine);
        Assert.Equal(MarkovTextGenerator.GenerateLineAt(0xBEEFUL, 0, FanEventTags.All[0]), first.GenerateLine(0xBEEFUL, FanEventTags.All[0]));
    }

    [Fact]
    public void GeneratedLines_AcrossAllContexts_AreCleanAndBounded()
    {
        ulong[] seeds = { 0UL, 1UL, 42UL, 0x51A7UL, 0xDEADBEEFCAFEUL };
        foreach (ulong seed in seeds)
        {
            foreach (string tag in FanEventTags.All)
            {
                string? previous = null;
                for (int call = 0; call < 24; call++)
                {
                    string line = MarkovTextGenerator.GenerateLineAt(seed, call, tag, previous);
                    AssertValidLine(line);
                    if (previous != null)
                    {
                        Assert.NotEqual(previous, line);
                    }

                    previous = line;
                }
            }
        }
    }

    [Fact]
    public void GeneratedLines_OftenAddressPlayer()
    {
        int addressed = 0;
        const int total = 300;
        for (int i = 0; i < total; i++)
        {
            string line = MarkovTextGenerator.GenerateLineAt(0xABCDEFUL, i, "random");
            if (ContainsAddress(line))
            {
                addressed++;
            }
        }

        Assert.True(addressed >= (total * 3) / 5, $"Обращений к игроку слишком мало: {addressed}/{total}.");
    }

    [Fact]
    public void Contexts_ProduceDistinctReactions_WithOwnVocabulary()
    {
        var linesByTag = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (string tag in FanEventTags.All)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            for (int call = 0; call < 80; call++)
            {
                string line = MarkovTextGenerator.ReactToAt(tag, 0xF00DUL, call);
                AssertValidLine(line);
                set.Add(line);
            }

            Assert.True(set.Count >= 50, $"Контекст {tag} даёт мало разнообразия: {set.Count}.");
            linesByTag[tag] = set;
        }

        Assert.NotEqual(linesByTag[FanEventTags.Found], linesByTag[FanEventTags.FuelLow]);
        Assert.NotEqual(linesByTag[FanEventTags.Supercruise], linesByTag[FanEventTags.Cascade]);
        Assert.NotEqual(linesByTag[FanEventTags.Quiz], linesByTag[FanEventTags.Random]);

        Assert.True(CountContaining(linesByTag[FanEventTags.Cascade], "каскадёр", "автопосадк") > 0);
        Assert.True(CountContaining(linesByTag[FanEventTags.FuelLow], "топлив", "бак ") > 0);
        Assert.True(CountContaining(linesByTag[FanEventTags.Supercruise], "суперкруиз", "полоск") > 0);
        Assert.True(CountContaining(linesByTag[FanEventTags.Landing], "посадк", "планет") > 0);
        Assert.True(CountContaining(linesByTag[FanEventTags.Docked], "док", "станц", "шлюз") > 0);
        Assert.True(CountContaining(linesByTag[FanEventTags.Combat], "пират", "враг", "бой", "опасн", "атаку") > 0);
        Assert.True(CountContaining(linesByTag[FanEventTags.Quiz], "вопрос", "угадай", "викторин", "загадк") > 0);
    }

    [Fact]
    public void EventTags_NormalizeAliasesAndUnknown()
    {
        Assert.Equal(FanEventTags.FuelLow, FanEventTags.Normalize("Fuel"));
        Assert.Equal(FanEventTags.FuelLow, FanEventTags.Normalize("  LOW-FUEL "));
        Assert.Equal(FanEventTags.Cascade, FanEventTags.Normalize("cascader"));
        Assert.Equal(FanEventTags.Supercruise, FanEventTags.Normalize("super_cruise"));
        Assert.Equal(FanEventTags.Docked, FanEventTags.Normalize("station"));
        Assert.Equal(FanEventTags.Found, FanEventTags.Normalize("find"));
        Assert.Equal(FanEventTags.Quiz, FanEventTags.Normalize("question"));
        Assert.Equal(FanEventTags.Random, FanEventTags.Normalize(null));
        Assert.Equal(FanEventTags.Random, FanEventTags.Normalize(""));
        Assert.Equal(FanEventTags.Random, FanEventTags.Normalize("   "));
        Assert.Equal(FanEventTags.Random, FanEventTags.Normalize("неизвестный тег"));
        Assert.True(FanEventTags.IsKnown("follow"));
        Assert.True(FanEventTags.IsKnown(" FUEL "));
        Assert.False(FanEventTags.IsKnown("nope"));
        Assert.False(FanEventTags.IsKnown(null));

        // Неизвестный/пустой тег детерминированно совпадает с random.
        Assert.Equal(MarkovTextGenerator.GenerateLineAt(99, 2, "random"), MarkovTextGenerator.GenerateLineAt(99, 2, "unknown"));
        Assert.Equal(MarkovTextGenerator.GenerateLineAt(99, 2, "random"), MarkovTextGenerator.GenerateLineAt(99, 2, null));
        Assert.Equal(MarkovTextGenerator.GenerateLineAt(99, 2, "random"), MarkovTextGenerator.GenerateLineAt(99, 2, "  "));
        Assert.Equal(MarkovTextGenerator.ReactToAt("fuel", 99, 2), MarkovTextGenerator.ReactToAt("fuel_low", 99, 2));
    }

    [Fact]
    public void Generator_IsCultureIndependent()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var expected = new List<string>();
            for (int call = 0; call < 12; call++)
            {
                expected.Add(MarkovTextGenerator.GenerateLineAt(0xCAFEUL, call, FanEventTags.All[call % FanEventTags.All.Count]));
            }

            bool expectedSpawn = FanCompanionState.IsSpawnStation(0xCAFEUL, 23);
            int expectedHideout = FanCompanionState.ResolveHideoutIndex(0xCAFEUL, 23);

            foreach (string cultureName in new[] { "tr-TR", "ru-RU", "en-US", "" })
            {
                CultureInfo culture = cultureName.Length == 0 ? CultureInfo.InvariantCulture : new CultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;

                for (int call = 0; call < 12; call++)
                {
                    string line = MarkovTextGenerator.GenerateLineAt(0xCAFEUL, call, FanEventTags.All[call % FanEventTags.All.Count]);
                    Assert.Equal(expected[call], line);
                }

                Assert.Equal(expectedSpawn, FanCompanionState.IsSpawnStation(0xCAFEUL, 23));
                Assert.Equal(expectedHideout, FanCompanionState.ResolveHideoutIndex(0xCAFEUL, 23));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void BannedWords_AreFiltered_AndNeverGenerated_FromCustomCorpus()
    {
        string bad = "б" + "лядь";
        string bad2 = "с" + "ука";
        var corpus = new MarkovCorpus(new[]
        {
            bad + " " + bad + " " + bad + " капитан",
            bad2 + " " + bad + " " + bad2 + " шеф",
            "капитан " + bad + " Архитектор",
            "я твой самый преданный фанат",
            "капитан я твой фанат навсегда",
        });

        Assert.NotEmpty(corpus.Validate());

        var generator = new MarkovTextGenerator(corpus);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? previous = null;
        for (int i = 0; i < 80; i++)
        {
            string line = generator.GenerateLine(0xBADF00DUL, i % 2 == 0 ? "random" : "fuel_low");
            AssertValidLine(line);
            Assert.False(FanLineSanitizer.ContainsBannedWord(line));
            Assert.NotEqual(previous, line);
            previous = line;
            seen.Add(line);
        }

        Assert.True(seen.Count >= 2, "Анти-повтор должен был выдать разные безопасные строки.");
    }

    [Fact]
    public void Sanitizer_HandlesSpacesControlsLengthAndBanned()
    {
        Assert.Equal(string.Empty, FanLineSanitizer.Clean(null));
        Assert.Equal(string.Empty, FanLineSanitizer.Clean(string.Empty));
        Assert.Equal(string.Empty, FanLineSanitizer.Clean("   \t\r\n  "));
        Assert.Equal("Привет, капитан!", FanLineSanitizer.Clean("  Привет,\t капитан!\n "));
        Assert.Equal("Раз два три", FanLineSanitizer.Clean("Раз\u00A0два\u0001 три"));

        string longText = string.Join(' ', new string('а', 30), new string('б', 30), new string('в', 30), new string('г', 30), new string('д', 30));
        string cut = FanLineSanitizer.Clean(longText, 70);
        Assert.InRange(cut.Length, 1, 70);
        Assert.EndsWith("…", cut, StringComparison.Ordinal);

        string bad = "б" + "ля";
        Assert.Equal(string.Empty, FanLineSanitizer.Clean("это " + bad + " слово"));
        Assert.False(FanLineSanitizer.ContainsBannedWord("корабля и рубля"));
        Assert.False(FanLineSanitizer.ContainsBannedWord("капитан и шеф"));
        Assert.False(FanLineSanitizer.ContainsBannedWord(null));
        Assert.True(FanLineSanitizer.ContainsBannedWord("корабль, " + bad + "дь!"));
        Assert.True(FanLineSanitizer.ContainsBannedWord("с" + "ука"));
        Assert.True(FanLineSanitizer.ContainsBannedWord("х" + "уйня"));
        Assert.Throws<ArgumentOutOfRangeException>(() => FanLineSanitizer.Clean("текст", 3));
    }

    [Fact]
    public void MarkovChain_TokenizeAndValidation_HandleEdgeCases()
    {
        Assert.Empty(MarkovChain.Tokenize(null));
        Assert.Empty(MarkovChain.Tokenize("   ... !!! "));
        Assert.Equal(new[] { "Шеф-капитан", "это", "Архитектор", "1" }, MarkovChain.Tokenize("Шеф-капитан, это — «Архитектор №1»!"));
        Assert.Equal(new[] { "я", "твой", "фанат" }, MarkovChain.Tokenize("  я   твой   фанат  "));

        Assert.Throws<ArgumentNullException>(() => MarkovChain.Train((MarkovCorpus)null!));
        Assert.Throws<ArgumentNullException>(() => MarkovChain.Train((IEnumerable<string>)null!));
        Assert.Throws<ArgumentException>(() => MarkovChain.Train(new MarkovCorpus(new[] { "слишком", "коротко" })));

        var corpus = new MarkovCorpus(new[] { "капитан я твой фанат", "фанат я твой капитан", "ты мой капитан" });
        Assert.Empty(corpus.Validate());
        MarkovChain chain = MarkovChain.Train(corpus);
        Assert.Equal(3, chain.PhraseCount);
        Assert.Equal(11, chain.TokenCount);
        Assert.True(chain.StartStateCount >= 3);
        Assert.True(chain.StateCount >= 4);
        Assert.True(chain.UniqueWordCount >= 5);

        var output = new List<string>();
        Assert.Throws<ArgumentNullException>(() => chain.GenerateWords(null!, 4, 10, output));
        Assert.Throws<ArgumentNullException>(() => chain.GenerateWords(new DeterministicRandom(1), 4, 10, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => chain.GenerateWords(new DeterministicRandom(1), 1, 10, output));
        Assert.Throws<ArgumentOutOfRangeException>(() => chain.GenerateWords(new DeterministicRandom(1), 5, 4, output));

        int count = chain.GenerateWords(new DeterministicRandom(123), 3, 12, output);
        Assert.InRange(count, 2, 12);
        var output2 = new List<string>();
        int count2 = chain.GenerateWords(new DeterministicRandom(123), 3, 12, output2);
        Assert.Equal(count, count2);
        Assert.Equal(output, output2);
        for (int i = 2; i < output.Count; i++)
        {
            Assert.False(output[i] == output[i - 1] && output[i - 1] == output[i - 2], "Три одинаковых слова подряд недопустимы.");
        }
    }

    [Fact]
    public void Corpus_Validation_ReportsBrokenPhrases()
    {
        var broken = new MarkovCorpus(new[]
        {
            "раз два",
            "капитан  шеф",
            "латиница captain здесь",
            "корабля корабля корабля",
            "корабля корабля корабля",
            "запрещённое " + "с" + "ука" + " слово тут",
        });
        IReadOnlyList<string> errors = broken.Validate();
        Assert.True(errors.Count >= 4, $"Ожидалось не меньше 4 ошибок, получено {errors.Count}.");
    }

    [Fact]
    public void GenerateLine_PerformanceAndVariety_Budget()
    {
        var stopwatch = Stopwatch.StartNew();
        var distinct = new HashSet<string>(StringComparer.Ordinal);
        const int total = 2000;
        for (int i = 0; i < total; i++)
        {
            string tag = FanEventTags.All[i % FanEventTags.All.Count];
            string line = MarkovTextGenerator.GenerateLineAt((ulong)i * 2654435761UL, i, tag);
            AssertValidLine(line);
            distinct.Add(line);
        }

        stopwatch.Stop();
        Assert.True(stopwatch.ElapsedMilliseconds < 3000, $"2000 реплик заняли {stopwatch.ElapsedMilliseconds} мс (бюджет 3000 мс).");
        Assert.True(distinct.Count >= 1500, $"Уникальных реплик слишком мало: {distinct.Count}/{total}.");
    }

    private static bool ContainsAddress(string line)
    {
        for (int i = 0; i < AddressMarkers.Length; i++)
        {
            if (line.IndexOf(AddressMarkers[i], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountContaining(HashSet<string> lines, params string[] substrings)
    {
        int count = 0;
        foreach (string line in lines)
        {
            foreach (string substring in substrings)
            {
                if (line.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    count++;
                    break;
                }
            }
        }

        return count;
    }

    private static void AssertValidLine(string line)
    {
        Assert.False(string.IsNullOrEmpty(line));
        Assert.InRange(line.Length, MarkovTextGenerator.MinLineLength, MarkovTextGenerator.MaxLineLength);
        Assert.Equal(line.Trim(), line);
        Assert.DoesNotContain("  ", line, StringComparison.Ordinal);
        Assert.False(FanLineSanitizer.ContainsBannedWord(line));
        Assert.True(char.IsUpper(line[0]), $"Первая буква не заглавная: «{line}».");
        char last = line[^1];
        Assert.True(last is '!' or '.' or '?' or '…', $"Строка не заканчивается знаком: «{line}».");
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            Assert.False(char.IsControl(c), $"Управляющий символ в «{line}».");
            Assert.NotEqual('\u00A0', c);
            if (c == ',')
            {
                Assert.True(i + 1 < line.Length && line[i + 1] == ' ', $"Запятая без пробела в «{line}».");
            }
        }
    }
}
