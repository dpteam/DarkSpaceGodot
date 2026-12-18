using System.Globalization;
using System.Threading;
using DarkSpace.Core.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Кэш строк чисел <see cref="ToStringExtensions"/> — порт XNA-прототипа Dark Space:
/// таблица <c>"0"</c>…<c>"255"</c>, суффиксы стопки <c>" (N)"</c>, инвариантная культура
/// и чтение без аллокаций. Тесты фиксируют и намеренное отличие от прототипа:
/// отрицательные значения стопки не бросают исключение, а форматируются.
/// </summary>
public sealed class TextCacheTests
{
    // ------------------------------------------------------- ToStringLookup

    [Fact]
    public void ToStringLookup_Int_CoversWholeCache()
    {
        for (int value = 0; value <= ToStringExtensions.CacheTop; value++)
        {
            Assert.Equal(value.ToString(CultureInfo.InvariantCulture), value.ToStringLookup());
        }
    }

    [Fact]
    public void ToStringLookup_Short_CoversWholeCache()
    {
        for (short value = 0; value <= ToStringExtensions.CacheTop; value++)
        {
            Assert.Equal(value.ToString(CultureInfo.InvariantCulture), value.ToStringLookup());
        }
    }

    [Fact]
    public void ToStringLookup_Int_BoundariesAndMisses_UseInvariantCulture()
    {
        int[] values = [256, 257, 1000, -1, -255, -256, -1000, int.MinValue, int.MaxValue];

        foreach (int value in values)
        {
            Assert.Equal(value.ToString(CultureInfo.InvariantCulture), value.ToStringLookup());
        }
    }

    [Fact]
    public void ToStringLookup_Short_BoundariesAndMisses_UseInvariantCulture()
    {
        short[] values = [256, 257, 1000, -1, -255, -256, -1000, short.MinValue, short.MaxValue];

        foreach (short value in values)
        {
            Assert.Equal(value.ToString(CultureInfo.InvariantCulture), value.ToStringLookup());
        }
    }

    [Fact]
    public void ToStringLookup_LongerNumbersAreNotTruncated()
    {
        Assert.Equal("12345", 12345.ToStringLookup());
        Assert.Equal("-98765", (-98765).ToStringLookup());
        Assert.Equal("32767", short.MaxValue.ToStringLookup());
    }

    [Fact]
    public void ToStringLookup_CacheHit_ReturnsSameInstanceForBothWidths()
    {
        // Совпадение ссылок доказывает, что int и short берут строки из общей таблицы.
        Assert.Same(42.ToStringLookup(), 42.ToStringLookup());
        Assert.Same(((short)42).ToStringLookup(), 42.ToStringLookup());
        Assert.Same(255.ToStringLookup(), ((short)255).ToStringLookup());
    }

    [Fact]
    public void ToStringLookup_CacheHit_DoesNotAllocate()
    {
        const int Iterations = 4096;
        int warmup = 0;
        for (int i = 0; i < Iterations; i++)
        {
            int value = i % 256;
            warmup += value.ToStringLookup().Length;
            warmup += ((short)value).ToStringLookup().Length;
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        int length = 0;
        for (int i = 0; i < Iterations; i++)
        {
            int value = i % 256;
            length += value.ToStringLookup().Length;
            length += ((short)value).ToStringLookup().Length;
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(warmup > 0);
        Assert.True(length > 0);
        Assert.Equal(0, allocated);
    }

    // -------------------------------------------------------- ToStackString

    [Fact]
    public void ToStackString_ZeroAndOne_AreNull()
    {
        Assert.Null(0.ToStackString());
        Assert.Null(1.ToStackString());
        Assert.Null(((short)0).ToStackString());
        Assert.Null(((short)1).ToStackString());
    }

    [Fact]
    public void ToStackString_Int_CoversWholeCache()
    {
        for (int value = 2; value <= ToStringExtensions.CacheStackTop; value++)
        {
            Assert.Equal(" (" + value.ToString(CultureInfo.InvariantCulture) + ")", value.ToStackString());
        }
    }

    [Fact]
    public void ToStackString_Short_CoversWholeCache()
    {
        for (short value = 2; value <= ToStringExtensions.CacheStackTop; value++)
        {
            Assert.Equal(" (" + value.ToString(CultureInfo.InvariantCulture) + ")", value.ToStackString());
        }
    }

    [Theory]
    [InlineData(2, " (2)")]
    [InlineData(3, " (3)")]
    [InlineData(250, " (250)")]
    [InlineData(251, " (251)")]
    [InlineData(1000, " (1000)")]
    [InlineData(int.MaxValue, " (2147483647)")]
    [InlineData(-1, " (-1)")]
    [InlineData(-251, " (-251)")]
    [InlineData(int.MinValue, " (-2147483648)")]
    public void ToStackString_Int_FormatsBoundariesAndMisses(int value, string expected)
    {
        Assert.Equal(expected, value.ToStackString());
    }

    [Fact]
    public void ToStackString_Short_FormatsBoundariesAndMisses()
    {
        Assert.Equal(" (250)", ((short)250).ToStackString());
        Assert.Equal(" (251)", ((short)251).ToStackString());
        Assert.Equal(" (32767)", short.MaxValue.ToStackString());
        Assert.Equal(" (-1)", ((short)(-1)).ToStackString());
        Assert.Equal(" (-32768)", short.MinValue.ToStackString());
    }

    [Fact]
    public void ToStackString_NegativeValues_DoNotThrow()
    {
        // В XNA-прототипе отрицательное значение индексировало массив и бросало IndexOutOfRangeException.
        Assert.Equal(" (-5)", (-5).ToStackString());
        Assert.Equal(" (-5)", ((short)(-5)).ToStackString());
    }

    [Fact]
    public void ToStackString_CacheHit_ReturnsSameInstance()
    {
        Assert.Same(250.ToStackString(), 250.ToStackString());
        Assert.Same(((short)250).ToStackString(), 250.ToStackString());
    }

    [Fact]
    public void ToStackString_CacheHit_DoesNotAllocate()
    {
        const int Iterations = 4096;
        int warmup = 0;
        for (int i = 0; i < Iterations; i++)
        {
            int value = i % (ToStringExtensions.CacheStackTop + 1);
            warmup += value.ToStackString()?.Length ?? 0;
            warmup += ((short)value).ToStackString()?.Length ?? 0;
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        int length = 0;
        for (int i = 0; i < Iterations; i++)
        {
            int value = i % (ToStringExtensions.CacheStackTop + 1);
            length += value.ToStackString()?.Length ?? 0;
            length += ((short)value).ToStackString()?.Length ?? 0;
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(warmup > 0);
        Assert.True(length > 0);
        Assert.Equal(0, allocated);
    }

    // ------------------------------------------------- Инвариантность культуры

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("sv-SE")]
    [InlineData("ru-RU")]
    [InlineData("en-US")]
    public void Formatting_DoesNotDependOnCurrentCulture(string cultureName)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        try
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            Assert.Equal("0", 0.ToStringLookup());
            Assert.Equal("255", 255.ToStringLookup());
            Assert.Equal("256", 256.ToStringLookup());
            Assert.Equal("-1000", (-1000).ToStringLookup());
            Assert.Equal(" (250)", 250.ToStackString());
            Assert.Equal(" (251)", 251.ToStackString());
            Assert.Equal(" (-7)", (-7).ToStackString());
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    // ------------------------------------------------------ Потокобезопасность

    [Fact]
    public void Reads_AreThreadSafe()
    {
        int mismatches = 0;

        Parallel.For(0, 2048, i =>
        {
            int value = i % 300;
            string expectedNumber = value.ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(expectedNumber, value.ToStringLookup(), StringComparison.Ordinal)
                || !string.Equals(expectedNumber, ((short)value).ToStringLookup(), StringComparison.Ordinal))
            {
                Interlocked.Increment(ref mismatches);
            }

            if (value > 1 && value <= ToStringExtensions.CacheStackTop)
            {
                string expectedStack = " (" + expectedNumber + ")";
                if (!string.Equals(expectedStack, value.ToStackString(), StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref mismatches);
                }
            }
        });

        Assert.Equal(0, mismatches);
    }

    // ------------------------------------------------------- Детерминизм кода

    [Fact]
    public void Source_DoesNotUseNondeterministicApis()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepoRoot(), "src", "Core", "Text", "ToStringExtensions.cs"));

        Assert.Contains("InvariantCulture", source, StringComparison.Ordinal);

        // Проверяем именно вызовы: слово GetHashCode встречается в XML-документации как «не используем».
        Assert.DoesNotContain("GetHashCode()", source, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Random", source, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", source, StringComparison.Ordinal);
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
}