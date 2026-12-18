using System.Text;
using DarkSpace.Core.Hashing;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты CRC-32: известные векторы, инкрементальность, UTF-8, большие буферы.</summary>
public sealed class Crc32Tests
{
    /// <summary>Отражённый полином CRC-32 (для эталонной побитовой реализации в тестах).</summary>
    private const uint ReflectedPolynomial = 0xEDB88320u;

    [Fact]
    public void Compute_Empty_IsZero()
    {
        Assert.Equal(0u, Crc32.Compute(Array.Empty<byte>()));
        Assert.Equal("00000000", Crc32.ToHex(Crc32.Compute(ReadOnlySpan<byte>.Empty)));
    }

    [Theory]
    [InlineData("123456789", 0xCBF43926u)]
    [InlineData("The quick brown fox jumps over the lazy dog", 0x414FA339u)]
    [InlineData("a", 0xE8B7BE43u)]
    public void ComputeText_MatchesKnownVectors(string text, uint expected)
    {
        Assert.Equal(expected, Crc32.ComputeText(text));
        Assert.Equal(Crc32.ToHex(expected), Crc32.ToHex(Crc32.ComputeText(text)));
    }

    [Fact]
    public void ComputeText_Utf8_KnownVectors()
    {
        // Кириллица, греческий и эмодзи: результат считается по UTF-8 байтам, а не по UTF-16.
        Assert.Equal(0x391651BCu, Crc32.ComputeText("Привет, мир!"));
        Assert.Equal(0xEBAFF750u, Crc32.ComputeText("ΔσЖ"));
        Assert.Equal(0x377BD7C6u, Crc32.ComputeText("🚀"));
    }

    [Fact]
    public void ComputeText_EqualsComputeOverUtf8Bytes()
    {
        const string text = "Тёмная глубина: 128 систем, 3 расы, станция «Гидро».";
        Assert.Equal(Crc32.Compute(Encoding.UTF8.GetBytes(text)), Crc32.ComputeText(text));
    }

    [Fact]
    public void ComputeText_EmptyString_IsZero()
    {
        Assert.Equal(0u, Crc32.ComputeText(string.Empty));
    }

    [Fact]
    public void Compute_AllZeroBytes_MatchesReference()
    {
        byte[] data = new byte[32];
        Assert.Equal(0x190A55ADu, Crc32.Compute(data));
        Assert.Equal(ReferenceCrc32(data), Crc32.Compute(data));
    }

    [Fact]
    public void Update_InParts_EqualsWholeBuffer()
    {
        byte[] data = CreatePatternBuffer(1021); // не кратно 8, чтобы проверить хвост
        uint whole = Crc32.Compute(data);

        foreach (int chunk in new[] { 1, 2, 3, 7, 8, 9, 64, 333 })
        {
            var crc = Crc32.Create();
            for (int offset = 0; offset < data.Length; offset += chunk)
            {
                int count = Math.Min(chunk, data.Length - offset);
                crc.Update(data.AsSpan(offset, count));
            }

            Assert.Equal(Crc32.ToHex(whole), Crc32.ToHex(crc.GetValue()));
        }
    }

    [Fact]
    public void UpdateByte_OneByOne_EqualsWholeBuffer()
    {
        byte[] data = CreatePatternBuffer(777);
        var crc = Crc32.Create();
        foreach (byte value in data)
        {
            crc.UpdateByte(value);
        }

        Assert.Equal(Crc32.Compute(data), crc.GetValue());
    }

    [Fact]
    public void Update_MixedChunksAndBytes_EqualsWholeBuffer()
    {
        byte[] data = CreatePatternBuffer(500);
        var crc = Crc32.Create();
        crc.Update(data.AsSpan(0, 5));
        for (int i = 5; i < 40; i++)
        {
            crc.UpdateByte(data[i]);
        }

        crc.Update(data.AsSpan(40, 13));
        crc.Update(data.AsSpan(53));

        Assert.Equal(Crc32.Compute(data), crc.GetValue());
    }

    [Fact]
    public void Init_ResetsState()
    {
        var crc = Crc32.Create();
        crc.UpdateText("мусор");
        crc.Init();
        crc.UpdateText("123456789");
        Assert.Equal(0xCBF43926u, crc.GetValue());
    }

    [Fact]
    public void Instances_AreIndependent()
    {
        var first = Crc32.Create();
        var second = Crc32.Create();
        first.UpdateText("первый");
        Assert.Equal(0u, second.GetValue());
        Assert.NotEqual(first.GetValue(), second.GetValue());
    }

    [Fact]
    public void Compute_IsStable_AcrossRepeatedCalls()
    {
        byte[] data = CreatePatternBuffer(4096);
        uint first = Crc32.Compute(data);
        uint second = Crc32.Compute(data);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Compute_LargeBuffer_MatchesReferenceImplementation()
    {
        byte[] data = CreatePatternBuffer(100_000);
        Assert.Equal(ReferenceCrc32(data), Crc32.Compute(data));
    }

    [Fact]
    public void Compute_LargeChunked_MatchesReferenceImplementation()
    {
        // 1 МиБ: проверяем и скорость-безопасный путь, и совпадение с побайтовым эталоном на срезах.
        byte[] data = CreatePatternBuffer(1024 * 1024);
        uint reference = ReferenceCrc32(data);
        Assert.Equal(reference, Crc32.Compute(data));

        var crc = Crc32.Create();
        const int chunk = 4096;
        for (int offset = 0; offset < data.Length; offset += chunk)
        {
            crc.Update(data.AsSpan(offset, Math.Min(chunk, data.Length - offset)));
        }

        Assert.Equal(reference, crc.GetValue());
    }

    [Fact]
    public void Update_SpanOffset_MatchesSlice()
    {
        byte[] data = CreatePatternBuffer(300);
        byte[] slice = new byte[97];
        Array.Copy(data, 41, slice, 0, slice.Length);
        Assert.Equal(Crc32.Compute(slice), Crc32.Compute(data.AsSpan(41, 97)));
    }

    [Fact]
    public void GetValue_AppliesFinalXor()
    {
        // Для пустого входа состояние 0xFFFFFFFF инвертируется в 0.
        var crc = Crc32.Create();
        Assert.Equal(0u, crc.GetValue());
        crc.UpdateByte(0x31); // '1'
        Assert.NotEqual(0u, crc.GetValue());
    }

    [Fact]
    public void ToHex_IsEightUpperCaseDigits()
    {
        Assert.Equal("CBF43926", Crc32.ToHex(0xCBF43926u));
        Assert.Equal("00000000", Crc32.ToHex(0u));
        Assert.Equal("FFFFFFFF", Crc32.ToHex(uint.MaxValue));
        Assert.Equal(8, Crc32.ToHex(0x42u).Length);
    }

    [Fact]
    public void Update_NullArray_Throws()
    {
        var crc = Crc32.Create();
        Assert.Throws<ArgumentNullException>(() => crc.Update((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Crc32.Compute((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Crc32.ComputeText(null!));
    }

    /// <summary>Детерминированный шаблон байтов без Random: покрывает все 256 значений.</summary>
    private static byte[] CreatePatternBuffer(int length)
    {
        var data = new byte[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = (byte)((i * 31 + 7) & 0xFF);
        }

        return data;
    }

    /// <summary>Эталонная побитовая реализация CRC-32 IEEE (без таблиц) для перекрёстной проверки.</summary>
    private static uint ReferenceCrc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1u) != 0 ? (crc >> 1) ^ ReflectedPolynomial : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }

    [Fact]
    public void UpdateText_ThenGetValue_MatchesComputeText()
    {
        var crc = Crc32.Create();
        crc.UpdateText("Гидро");
        crc.UpdateText("Урано");
        Assert.Equal(Crc32.ComputeText("ГидроУрано"), crc.GetValue());
    }

    [Fact]
    public void UpdateText_EmptyChunk_KeepsState()
    {
        var crc = Crc32.Create();
        crc.UpdateText("abc");
        uint before = crc.GetValue();
        crc.UpdateText(string.Empty);
        Assert.Equal(before, crc.GetValue());
    }
}