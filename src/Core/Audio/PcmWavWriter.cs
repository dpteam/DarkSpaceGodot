using System;
using System.Buffers.Binary;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Формирует RIFF/WAVE-файл (PCM 16-bit) в памяти — только для отладочных дампов и тестов.
/// </summary>
/// <remarks>В игре WAV-файлы не используются: банк живёт в памяти как <c>AudioStreamWav</c>.</remarks>
public static class PcmWavWriter
{
    private const int HeaderSize = 44;
    private const short FormatPcm = 1;
    private const short BitsPerSample = 16;

    /// <summary>Сериализует буфер в WAV-контейнер.</summary>
    /// <param name="buffer">PCM-буфер.</param>
    /// <returns>Полный файл WAV (заголовок + данные).</returns>
    public static byte[] ToWavBytes(PcmBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        byte[] pcm = PcmEncoder.Encode16Le(buffer);
        byte[] wav = new byte[HeaderSize + pcm.Length];
        Span<byte> span = wav;
        WriteAscii(span, 0, "RIFF");
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(4), 36 + pcm.Length);
        WriteAscii(span, 8, "WAVE");
        WriteAscii(span, 12, "fmt ");
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(20), FormatPcm);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(22), (short)buffer.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(24), buffer.SampleRate);
        int byteRate = buffer.SampleRate * buffer.Channels * (BitsPerSample / 8);
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(28), byteRate);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(32), (short)(buffer.Channels * (BitsPerSample / 8)));
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(34), BitsPerSample);
        WriteAscii(span, 36, "data");
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(40), pcm.Length);
        pcm.CopyTo(span.Slice(HeaderSize));
        return wav;
    }

    private static void WriteAscii(Span<byte> span, int offset, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            span[offset + i] = (byte)text[i];
        }
    }
}
