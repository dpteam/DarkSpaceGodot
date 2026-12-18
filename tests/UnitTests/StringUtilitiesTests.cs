using System.Globalization;
using System.Text;
using DarkSpace.Core.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Строковые утилиты ядра (<c>DarkSpace.Core.Text</c>): срезы, карта без учёта регистра
/// и детерминированный хеш. Тесты фиксируют поведение и золотые значения FNV-1a.
/// </summary>
public sealed class StringUtilitiesTests
{
    private static readonly string[] Letters = ["a", "b", "c", "d", "e"];

    // ---------------------------------------------------------------- Join

    [Fact]
    public void Join_CombinesWithSeparator()
    {
        IReadOnlyList<string> list = ["звёзды", "планеты", "станции"];
        Assert.Equal("звёзды, планеты, станции", list.Join(", "));
    }

    [Fact]
    public void Join_EmptyList_ReturnsEmptyString()
    {
        Assert.Equal(string.Empty, Array.Empty<string>().Join(", "));
    }

    [Fact]
    public void Join_SingleElement_ReturnsElementWithoutSeparator()
    {
        IReadOnlyList<string> list = ["Дарк"];
        Assert.Equal("Дарк", list.Join(", "));
    }

    [Fact]
    public void Join_NullElements_TreatedAsEmptyStrings()
    {
        IReadOnlyList<string> list = ["a", null!, "c"];
        Assert.Equal("a,,c", list.Join(","));
    }

    // ------------------------------------------------------------- TrimAll

    [Fact]
    public void TrimAll_RemovesWhitespaceFromEveryElement()
    {
        IReadOnlyList<string> list = ["  корпус ", "\tдвигатель\n", " бак"];
        Assert.Equal(["корпус", "двигатель", "бак"], list.TrimAll());
    }

    [Fact]
    public void TrimAll_RemovesPatternCharacters()
    {
        IReadOnlyList<string> list = ["--dark--", "__space__", "---", ""];
        Assert.Equal(["dark", "space", string.Empty, string.Empty], list.TrimAll("-_"));
    }

    [Fact]
    public void TrimAll_RemovesUnicodeWhitespace()
    {
        IReadOnlyList<string> list = ["\u00A0звёзды\u00A0"];
        Assert.Equal(["звёзды"], list.TrimAll());
    }

    [Fact]
    public void TrimAll_DoesNotMutateSourceList()
    {
        IReadOnlyList<string> list = [" a "];
        IReadOnlyList<string> trimmed = list.TrimAll();

        Assert.Equal(" a ", list[0]);
        Assert.Equal("a", trimmed[0]);
    }

    [Fact]
    public void TrimAll_EmptyList_ReturnsEmptyList()
    {
        Assert.Empty(Array.Empty<string>().TrimAll());
        Assert.Empty(Array.Empty<string>().TrimAll("-"));
    }

    // ------------------------------------------------------------ Contains

    [Fact]
    public void Contains_IsCaseSensitiveByDefault()
    {
        IReadOnlyList<string> list = ["Alpha", "beta"];

        Assert.True(list.Contains("Alpha"));
        Assert.False(list.Contains("alpha"));
    }

    [Fact]
    public void Contains_CanIgnoreCase()
    {
        IReadOnlyList<string> list = ["Alpha", "Ключ"];

        Assert.True(list.Contains("alpha", caseSensitive: false));
        Assert.True(list.Contains("КЛЮЧ", caseSensitive: false));
        Assert.False(list.Contains("Ключ!", caseSensitive: false));
    }

    [Fact]
    public void Contains_EmptyList_ReturnsFalse()
    {
        Assert.False(Array.Empty<string>().Contains("a"));
    }

    // --------------------------------------------------------------- Slice

    [Theory]
    [InlineData(1, 4, 1, "b,c,d")]
    [InlineData(-2, null, 1, "d,e")]
    [InlineData(0, -2, 1, "a,b,c")]
    [InlineData(null, null, 2, "a,c,e")]
    [InlineData(null, null, -1, "e,d,c,b,a")]
    [InlineData(3, 0, -1, "d,c,b")]
    [InlineData(-1, -6, -1, "e,d,c,b,a")]
    [InlineData(-100, 100, 1, "a,b,c,d,e")]
    [InlineData(-100, 2, 1, "a,b")]
    [InlineData(10, 20, 1, "")]
    [InlineData(2, 2, 1, "")]
    [InlineData(100, null, 1, "")]
    [InlineData(null, 100, 2, "a,c,e")]
    [InlineData(4, 0, -2, "e,c")]
    [InlineData(null, -3, -1, "e,d")]
    [InlineData(-1, null, -2, "e,c,a")]
    [InlineData(0, -6, -1, "a")]
    [InlineData(2, -1, -1, "")]
    public void Slice_FollowsPythonSemantics(int? start, int? end, int step, string expected)
    {
        IReadOnlyList<string> slice = Letters.Slice(new SliceIndex(start, end, step));
        Assert.Equal(expected, slice.Join(","));
    }

    [Fact]
    public void Slice_WithExplicitBounds_MatchesSliceIndexForm()
    {
        Assert.Equal(["b", "c"], Letters.Slice(1, 3));
        Assert.Equal(["a", "c", "e"], Letters.Slice(0, 5, 2));
        Assert.Equal(Letters.Slice(new SliceIndex(-1, null, -1)), Letters.From(-1, -1));
    }

    [Fact]
    public void Slice_EmptyList_ReturnsEmpty()
    {
        Assert.Empty(Array.Empty<string>().Slice(SliceIndex.All));
        Assert.Empty(Array.Empty<string>().Slice(new SliceIndex(null, null, -1)));
    }

    [Fact]
    public void Slice_ZeroStep_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Letters.Slice(new SliceIndex(0, 2, 0)));
    }

    [Fact]
    public void Slice_ReturnsNewList_AndDoesNotMutateSource()
    {
        IReadOnlyList<string> slice = Letters.Slice(0, 2);
        Assert.Equal(["a", "b"], slice);
        Assert.Equal(["a", "b", "c", "d", "e"], Letters);
    }

    [Fact]
    public void Slice_WorksForNonStringElements()
    {
        IReadOnlyList<int> numbers = [1, 2, 3, 4, 5];
        Assert.Equal([5, 3, 1], numbers.Slice(new SliceIndex(null, null, -2)));
    }

    [Fact]
    public void FromAndTo_UseOpenEndedBounds()
    {
        Assert.Equal(["c", "d", "e"], Letters.From(2));
        Assert.Equal(["e"], Letters.From(-1));
        Assert.Equal(["a", "b"], Letters.To(2));
        Assert.Equal(["a", "b", "c", "d"], Letters.To(-1));
        Assert.Equal(["a", "c"], Letters.To(4, 2));
        Assert.Empty(Letters.To(0));
        Assert.Empty(Letters.From(10));
    }

    // ---------------------------------------------------------- SliceIndex

    [Fact]
    public void SliceIndex_Resolve_ClampsToLength()
    {
        SliceRange range = new SliceIndex(-100, 100).Resolve(Letters.Length);

        Assert.Equal(0, range.Start);
        Assert.Equal(5, range.Count);
        Assert.Equal(1, range.Step);
        Assert.False(range.IsEmpty);
        Assert.Equal(4, range.LastIndex);
    }

    [Fact]
    public void SliceIndex_Resolve_NegativeStepStartsFromEnd()
    {
        SliceRange range = new SliceIndex(null, null, -1).Resolve(Letters.Length);

        Assert.Equal(4, range.Start);
        Assert.Equal(5, range.Count);
        Assert.Equal(0, range.IndexAt(4));
    }

    [Fact]
    public void SliceIndex_All_IsFullForwardRange()
    {
        SliceRange range = SliceIndex.All.Resolve(Letters.Length);

        Assert.Equal(new SliceRange(0, 5, 1), range);
        Assert.Equal("[::1]", SliceIndex.All.ToString());
    }

    [Fact]
    public void SliceIndex_DefaultStruct_MeansFullRange()
    {
        SliceIndex index = default;

        Assert.Equal(SliceIndex.DefaultStep, index.EffectiveStep);
        Assert.Equal(new SliceRange(0, Letters.Length, 1), index.Resolve(Letters.Length));
    }

    [Fact]
    public void SliceIndex_Resolve_NegativeLength_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SliceIndex.All.Resolve(-1));
    }

    [Fact]
    public void SliceIndex_ToString_ShowsBounds()
    {
        Assert.Equal("[1:3:1]", new SliceIndex(1, 3).ToString());
        Assert.Equal("[-2::1]", new SliceIndex(-2).ToString());
        Assert.Equal("[::-1]", new SliceIndex(null, null, -1).ToString());
    }

    [Fact]
    public void SliceRange_IndexAt_OutOfRange_Throws()
    {
        SliceRange range = new SliceRange(0, 3, 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => range.IndexAt(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => range.IndexAt(-1));
    }

    // --------------------------------------------- CaseInsensitiveStringMap

    [Fact]
    public void Map_Get_IgnoresCaseAndKeepsFirstSpelling()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("Alpha", 1);

        Assert.Equal(1, map.Get("alpha"));
        Assert.Equal(1, map.Get("ALPHA"));
        Assert.Equal("Alpha", map.Keys[0]);
        Assert.Equal(1, map.Count);
    }

    [Fact]
    public void Map_Get_MissingKey_Throws()
    {
        var map = new CaseInsensitiveStringMap<int>();
        Assert.Throws<KeyNotFoundException>(() => map.Get("нет"));
    }

    [Fact]
    public void Map_KeysKeepInsertionOrder()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("b", 2);
        map.Add("A", 1);
        map.Add("c", 3);
        map.Set("a", 10);

        Assert.Equal(["b", "A", "c"], map.Keys);
        Assert.Equal([2, 10, 3], map.Values);
        Assert.Equal(10, map["a"]);
    }

    [Fact]
    public void Map_Value_ReturnsFallbackWhenMissing()
    {
        var map = new CaseInsensitiveStringMap<string>();
        map.Add("корпус", "Корвет");

        Assert.Equal("Корвет", map.Value("КОРПУС", "нет"));
        Assert.Equal("нет", map.Value("бак", "нет"));
    }

    [Fact]
    public void Map_Maybe_ReturnsNullForMissingKey()
    {
        var map = new CaseInsensitiveStringMap<string>();
        map.Add("key", "value");

        Assert.Equal("value", map.Maybe("KEY"));
        Assert.Null(map.Maybe("missing"));
    }

    [Fact]
    public void Map_TryGet_ReportsPresence()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("one", 1);

        Assert.True(map.TryGet("ONE", out int value));
        Assert.Equal(1, value);
        Assert.False(map.TryGet("two", out _));
    }

    [Fact]
    public void Map_Take_RemovesAndReturnsValue()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("a", 1);
        map.Add("b", 2);

        Assert.Equal(1, map.Take("A"));
        Assert.False(map.ContainsKey("a"));
        Assert.Equal(["b"], map.Keys);
        Assert.Throws<KeyNotFoundException>(() => map.Take("a"));
    }

    [Fact]
    public void Map_Add_DuplicateInAnyCase_Throws()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("Seed", 1);

        ArgumentException error = Assert.Throws<ArgumentException>(() => map.Add("seed", 2));
        Assert.Contains("уже есть", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, map.Count);
        Assert.Equal(1, map.Get("SEED"));
    }

    [Fact]
    public void Map_TryAdd_ReturnsFalseForDuplicate()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.TryAdd("a", 1);

        Assert.False(map.TryAdd("A", 2));
        Assert.True(map.TryAdd("b", 3));
        Assert.Equal(2, map.Count);
        Assert.Equal(1, map.Get("a"));
    }

    [Fact]
    public void Map_Merge_OverwritesExistingAndAppendsNewKeys()
    {
        var left = new CaseInsensitiveStringMap<int>();
        left.Add("a", 1);
        left.Add("b", 2);

        var right = new CaseInsensitiveStringMap<int>();
        right.Add("B", 20);
        right.Add("c", 3);

        left.Merge(right);

        Assert.Equal(["a", "b", "c"], left.Keys);
        Assert.Equal([1, 20, 3], left.Values);
    }

    [Fact]
    public void Map_MergeFromPairs_WorksWithPlainEnumerable()
    {
        var map = new CaseInsensitiveStringMap<string>();
        map.Merge(new Dictionary<string, string> { ["Планета"] = "Марс" });
        map.Merge([new KeyValuePair<string, string>("ПЛАНЕТА", "Венера")]);

        Assert.Equal("Венера", map.Get("планета"));
        Assert.Single(map.Keys);
    }

    [Fact]
    public void Map_Remove_KeepsOrderOfRemainingKeys()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("a", 1);
        map.Add("b", 2);
        map.Add("c", 3);

        Assert.True(map.Remove("B"));
        Assert.False(map.Remove("B"));
        Assert.Equal(["a", "c"], map.Keys);
    }

    [Fact]
    public void Map_Pairs_FollowInsertionOrder()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("первый", 1);
        map.Add("второй", 2);

        Assert.Equal(
            [new KeyValuePair<string, int>("первый", 1), new KeyValuePair<string, int>("второй", 2)],
            map.Pairs);
        Assert.Equal(2, map.Pairs.Count(pair => pair.Value > 0));
    }

    [Fact]
    public void Map_Clear_EmptiesEverything()
    {
        var map = new CaseInsensitiveStringMap<int>();
        map.Add("a", 1);
        map.Clear();

        Assert.Empty(map);
        Assert.Empty(map.Keys);
        Assert.Empty(map.Pairs);
        Assert.False(map.ContainsKey("a"));
    }

    [Fact]
    public void Map_NullKey_Throws()
    {
        var map = new CaseInsensitiveStringMap<int>();

        Assert.Throws<ArgumentNullException>(() => map.Add(null!, 1));
        Assert.Throws<ArgumentNullException>(() => map.Get(null!));
        Assert.Throws<ArgumentNullException>(() => map.ContainsKey(null!));
    }

    // ----------------------------------------------------- StableStringHash

    [Theory]
    [InlineData("", "811c9dc5", "cbf29ce484222325")]
    [InlineData("a", "e40c292c", "af63dc4c8601ec8c")]
    [InlineData("foo", "a9f37ed7", "dcb27518fed9d577")]
    [InlineData("foobar", "bf9cf968", "85944171f73967e8")]
    [InlineData("Hello, Dark Space!", "da05726c", "1a72277dc3bb5b6c")]
    [InlineData("привет", "8148137f", "1bd8a912173e871f")]
    [InlineData("Привет", "33db115f", "8c0ef3aed579cbff")]
    [InlineData("ё", "3ac0a717", "0af17307b7402b17")]
    public void Hash_MatchesPublishedFnv1aVectors(string text, string expected32, string expected64)
    {
        Assert.Equal(expected32, StableStringHash.ComputeHex32(text));
        Assert.Equal(expected64, StableStringHash.ComputeHex64(text));
    }

    [Fact]
    public void Hash_EmptyString_IsOffsetBasis()
    {
        Assert.Equal(StableStringHash.OffsetBasis32, StableStringHash.Compute32(string.Empty));
        Assert.Equal(StableStringHash.OffsetBasis64, StableStringHash.Compute64(string.Empty));
    }

    [Fact]
    public void Hash_IsStableAcrossCultures()
    {
        string[] texts = ["I", "i", "Istanbul", "istanbul", "Ключ", "ключ"];

        uint[] baseline32 = texts.Select(StableStringHash.Compute32).ToArray();
        ulong[] baseline64 = texts.Select(StableStringHash.Compute64).ToArray();

        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            foreach (string name in new[] { "tr-TR", "ru-RU", "en-US" })
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(name);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;

                Assert.Equal(baseline32, texts.Select(StableStringHash.Compute32).ToArray());
                Assert.Equal(baseline64, texts.Select(StableStringHash.Compute64).ToArray());
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void Hash_IsCaseSensitiveOrdinal()
    {
        Assert.NotEqual(StableStringHash.Compute64("I"), StableStringHash.Compute64("i"));
        Assert.NotEqual(StableStringHash.Compute64("Ключ"), StableStringHash.Compute64("ключ"));
        Assert.NotEqual(StableStringHash.Compute64("ё"), StableStringHash.Compute64("е"));
    }

    [Fact]
    public void Hash_Utf8Path_MatchesEncodingOfSameText()
    {
        const string text = "привет, мир";

        Assert.Equal(StableStringHash.Compute32(text), StableStringHash.Compute32(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(StableStringHash.Compute64(text), StableStringHash.Compute64(Encoding.UTF8.GetBytes(text)));
    }

    [Fact]
    public void Hash_Continue_EqualsWholePass()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("детерминизм");

        uint hash32 = StableStringHash.OffsetBasis32;
        ulong hash64 = StableStringHash.OffsetBasis64;
        foreach (byte value in bytes)
        {
            hash32 = StableStringHash.Continue32(hash32, [value]);
            hash64 = StableStringHash.Continue64(hash64, [value]);
        }

        Assert.Equal(StableStringHash.Compute32(bytes), hash32);
        Assert.Equal(StableStringHash.Compute64(bytes), hash64);
    }

    [Fact]
    public void Hash_DifferentTextsProduceDifferentValues()
    {
        string[] texts = ["", " ", "a", "а", "a ", "a b", "ab"];
        HashSet<ulong> hashes = [.. texts.Select(StableStringHash.Compute64)];

        Assert.Equal(texts.Length, hashes.Count);
    }

    [Fact]
    public void Hash_HexOutput_HasFixedWidth()
    {
        Assert.Equal(8, StableStringHash.ComputeHex32("срез").Length);
        Assert.Equal(16, StableStringHash.ComputeHex64("срез").Length);
        Assert.Equal(StableStringHash.ComputeHex64("срез").ToLowerInvariant(), StableStringHash.ComputeHex64("срез"));
    }

    [Fact]
    public void Hash_NullText_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => StableStringHash.Compute64((string)null!));
        Assert.Throws<ArgumentNullException>(() => StableStringHash.Compute32((string)null!));
    }
}