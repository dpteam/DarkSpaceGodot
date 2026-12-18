using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace DarkSpace.Core.Network.Net;

/// <summary>Общие константы сетевого слоя комнаты (listen-server, Option A «общий корабль»).</summary>
public static class NetDefaults
{
    /// <summary>Версия игрового протокола в сообщении <c>hello</c>.</summary>
    public const int ProtocolVersion = 1;

    /// <summary>TCP-порт прямого подключения хоста по умолчанию (эксклюзивный для Dark Space).</summary>
    public const int DirectPort = 27502;

    /// <summary>TCP-порт relay по умолчанию (эксклюзивный для Dark Space).</summary>
    public const int RelayPort = 27501;

    /// <summary>HTTP-порт мастер-сервера по умолчанию (используется серверным агентом и UI).</summary>
    public const int MasterHttpPort = 27500;

    /// <summary>Максимальное число игроков в комнате (хост + 3 удалённых).</summary>
    public const int MaxPlayers = 4;

    /// <summary>PlayerId хоста (слот 0).</summary>
    public const int HostPlayerId = 1;

    /// <summary>Слот хоста.</summary>
    public const int HostSlot = 0;

    /// <summary>Длительность фиксированного тика симуляции (60 Гц).</summary>
    public const double TickSeconds = 1.0 / 60.0;

    /// <summary>Каждый N-й тик хоста рассылается удалённым клиентам (20 Гц).</summary>
    public const int SnapshotEveryTicks = 3;

    /// <summary>Максимальная длина имени игрока после санитизации.</summary>
    public const int MaxNameLength = 24;

    /// <summary>Максимальная длина сообщения чата после санитизации.</summary>
    public const int MaxChatLength = 200;

    /// <summary>
    /// Максимум кадров в исходящей очереди одного соединения (backpressure-предохранитель).
    /// </summary>
    /// <remarks>
    /// Очередь заполняется, только если принимающая сторона перестала читать сокет. Без лимита
    /// один «залипший» клиент копил бы снимки хоста (20 Гц) до исчерпания памяти всего процесса.
    /// При переполнении соединение закрывается с причиной <c>queue_overflow</c>.
    /// </remarks>
    public const int MaxQueuedOutboundFrames = 1024;

    /// <summary>
    /// Максимум соединений хоста, которые ещё не прислали <c>hello</c> (pending).
    /// </summary>
    /// <remarks>
    /// Такие соединения не занимают слот игрока, но держат сокет, поток чтения и сессию.
    /// Лимит защищает хост от потока «пустых» подключений: самое старое молчащее соединение
    /// вытесняется с причиной <c>pending_evicted</c>, поэтому новые игроки входят всегда.
    /// </remarks>
    public const int MaxPendingPeers = 16;
}

/// <summary>
/// Кодек кадров поверх TCP: 4-байтовая длина big-endian + UTF-8 JSON-объект.
/// </summary>
/// <remarks>
/// Максимальный размер полезной нагрузки (JSON) — <see cref="MaxFrameBytes"/> (1 МиБ).
/// Нулевая длина и превышение лимита считаются ошибкой протокола.
/// </remarks>
public static class NetFrameCodec
{
    /// <summary>Размер префикса длины кадра в байтах.</summary>
    public const int LengthPrefixBytes = 4;

    /// <summary>Максимальный размер полезной нагрузки кадра (1 048 576 байт).</summary>
    public const int MaxFrameBytes = 1_048_576;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>
    /// Терпимый UTF-8-кодировщик исходящих кадров: непарный суррогат в строке заменяется
    /// на U+FFFD вместо исключения (см. <see cref="EncodeFrame(string)"/>).
    /// </summary>
    private static readonly UTF8Encoding LenientUtf8 = new(false, false);

    /// <summary>Кодирует JSON-строку в кадр (префикс длины + UTF-8).</summary>
    /// <param name="json">Текст JSON-объекта.</param>
    /// <exception cref="ArgumentException">Строка пуста или <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Размер JSON превышает <see cref="MaxFrameBytes"/>.</exception>
    /// <remarks>
    /// Исходящая строка может содержать непарный суррогат (например, имя игрока, обрезанное
    /// посреди эмодзи, или управляющий символ из чужого JSON). Раньше строгий кодировщик бросал
    /// <c>EncoderFallbackException</c>, и один такой кадр навсегда ломал широковещание лобби хоста.
    /// Теперь такой символ кодируется как U+FFFD: кадр остаётся валидным UTF-8, а битый текст
    /// виден как «заменитель», но не ломает соединение.
    /// </remarks>
    public static byte[] EncodeFrame(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            throw new ArgumentException("Кадр не может быть пустым.", nameof(json));
        }

        byte[] payload = LenientUtf8.GetBytes(json);
        return EncodeFrame(payload);
    }

    /// <summary>Кодирует готовую полезную нагрузку в кадр (префикс длины + байты).</summary>
    /// <param name="payload">Байты полезной нагрузки (UTF-8 JSON).</param>
    /// <exception cref="ArgumentException">Полезная нагрузка пуста.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Размер превышает <see cref="MaxFrameBytes"/>.</exception>
    public static byte[] EncodeFrame(ReadOnlySpan<byte> payload)
    {
        if (payload.Length == 0)
        {
            throw new ArgumentException("Кадр не может быть пустым.", nameof(payload));
        }

        if (payload.Length > MaxFrameBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payload),
                payload.Length,
                $"Размер кадра превышает лимит {MaxFrameBytes} байт.");
        }

        byte[] frame = new byte[LengthPrefixBytes + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(0, LengthPrefixBytes), (uint)payload.Length);
        payload.CopyTo(frame.AsSpan(LengthPrefixBytes));
        return frame;
    }

    /// <summary>Читает длину полезной нагрузки из 4-байтового big-endian префикса.</summary>
    /// <param name="prefix">Префикс кадра (не менее 4 байт).</param>
    /// <exception cref="ArgumentException">Префикс короче 4 байт.</exception>
    public static uint ReadLength(ReadOnlySpan<byte> prefix)
    {
        if (prefix.Length < LengthPrefixBytes)
        {
            throw new ArgumentException("Префикс длины кадра должен быть не короче 4 байт.", nameof(prefix));
        }

        return BinaryPrimitives.ReadUInt32BigEndian(prefix);
    }

    /// <summary>Проверяет длину полезной нагрузки и возвращает её как <see cref="int"/>.</summary>
    /// <param name="length">Длина из префикса кадра.</param>
    /// <exception cref="InvalidDataException">Длина равна нулю или превышает <see cref="MaxFrameBytes"/>.</exception>
    public static int ValidateLength(uint length)
    {
        if (length == 0 || length > MaxFrameBytes)
        {
            throw new InvalidDataException($"Недопустимая длина кадра: {length}.");
        }

        return (int)length;
    }

    /// <summary>Декодирует полезную нагрузку кадра как строгий UTF-8.</summary>
    /// <param name="payload">Байты полезной нагрузки.</param>
    /// <exception cref="InvalidDataException">Байты не являются корректным UTF-8.</exception>
    public static string DecodeJson(ReadOnlySpan<byte> payload)
    {
        try
        {
            return StrictUtf8.GetString(payload);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("Кадр не является корректным UTF-8.", ex);
        }
    }
}
