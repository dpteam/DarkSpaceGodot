using System;
using System.Buffers.Binary;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Потоковое TCP-соединение с кадрированием <see cref="NetFrameCodec"/>: асинхронные и синхронные
/// чтение/запись кадров, ограничение размера, отмена и корректное закрытие.
/// </summary>
/// <remarks>
/// Отправка сериализуется внутренним семафором, поэтому несколько потоков могут писать кадры
/// конкурентно без склейки. Чтение также защищено семафором; протокольно ожидается один читатель.
/// </remarks>
public sealed class FramedTcpConnection : IDisposable
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private readonly Stream _stream;
    private readonly TcpClient? _client;
    private readonly bool _ownsStream;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _readLock = new(1, 1);
    private volatile bool _closed;
    private volatile bool _remoteEof;

    /// <summary>Создаёт соединение поверх подключённого <see cref="TcpClient"/>.</summary>
    /// <param name="client">Подключённый TCP-клиент.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="client"/> равен <see langword="null"/>.</exception>
    public FramedTcpConnection(TcpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        client.NoDelay = true;
        _stream = client.GetStream();
        _ownsStream = true;
    }

    /// <summary>Создаёт соединение поверх произвольного <see cref="Stream"/> (удобно для тестов).</summary>
    /// <param name="stream">Поток с байтами кадров.</param>
    /// <param name="ownsStream">Закрывать ли поток при <see cref="Close"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stream"/> равен <see langword="null"/>.</exception>
    public FramedTcpConnection(Stream stream, bool ownsStream = true)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
        _ownsStream = ownsStream;
    }

    /// <summary>Признак открытого соединения (не закрыто локально и не достигнут чистый EOF).</summary>
    public bool IsConnected => !_closed && !_remoteEof;

    /// <summary>
    /// Устанавливает TCP-соединение с указанным узлом.
    /// </summary>
    /// <param name="host">Хост (IP или имя).</param>
    /// <param name="port">TCP-порт (1..65535).</param>
    /// <param name="cancellationToken">Токен отмены подключения.</param>
    /// <returns>Готовое соединение с кадрированием.</returns>
    /// <exception cref="ArgumentException">Пустой хост.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Порт вне диапазона.</exception>
    public static async Task<FramedTcpConnection> ConnectAsync(
        string host,
        int port,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ArgumentException("Не указан хост.", nameof(host));
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), port, "Порт должен быть в диапазоне 1..65535.");
        }

        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
            return new FramedTcpConnection(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Асинхронно отправляет JSON-объект одним кадром.</summary>
    /// <param name="json">Текст JSON-объекта.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public Task SendJsonAsync(string json, CancellationToken cancellationToken = default)
    {
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        return SendEncodedFrameAsync(frame, cancellationToken);
    }

    /// <summary>Асинхронно отправляет полезную нагрузку одним кадром.</summary>
    /// <param name="payload">Байты UTF-8 JSON.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public Task SendFrameAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        byte[] frame = NetFrameCodec.EncodeFrame(payload.Span);
        return SendEncodedFrameAsync(frame, cancellationToken);
    }

    /// <summary>Асинхронно отправляет уже собранный кадр (4 байта длины + полезная нагрузка).</summary>
    /// <param name="encodedFrame">Полный кадр, полученный из <see cref="NetFrameCodec.EncodeFrame(string)"/>.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task SendEncodedFrameAsync(byte[] encodedFrame, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encodedFrame);

        if (encodedFrame.Length < NetFrameCodec.LengthPrefixBytes)
        {
            throw new ArgumentException("Кадр короче заголовка длины.", nameof(encodedFrame));
        }

        if (_closed)
        {
            throw new ObjectDisposedException(nameof(FramedTcpConnection));
        }

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_closed)
            {
                throw new ObjectDisposedException(nameof(FramedTcpConnection));
            }

            await _stream.WriteAsync(encodedFrame, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Синхронно отправляет JSON-объект одним кадром.</summary>
    /// <param name="json">Текст JSON-объекта.</param>
    public void SendJson(string json)
    {
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        SendEncodedFrame(frame);
    }

    /// <summary>Синхронно отправляет полезную нагрузку одним кадром.</summary>
    /// <param name="payload">Байты UTF-8 JSON.</param>
    public void SendFrame(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        SendEncodedFrame(NetFrameCodec.EncodeFrame(payload));
    }

    /// <summary>Синхронно отправляет уже собранный кадр.</summary>
    /// <param name="encodedFrame">Полный кадр (префикс длины + полезная нагрузка).</param>
    public void SendEncodedFrame(byte[] encodedFrame)
    {
        ArgumentNullException.ThrowIfNull(encodedFrame);

        if (encodedFrame.Length < NetFrameCodec.LengthPrefixBytes)
        {
            throw new ArgumentException("Кадр короче заголовка длины.", nameof(encodedFrame));
        }

        if (_closed)
        {
            throw new ObjectDisposedException(nameof(FramedTcpConnection));
        }

        _sendLock.Wait();
        try
        {
            if (_closed)
            {
                throw new ObjectDisposedException(nameof(FramedTcpConnection));
            }

            _stream.Write(encodedFrame, 0, encodedFrame.Length);
            _stream.Flush();
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Асинхронно читает один кадр как UTF-8 JSON.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Текст кадра или <see langword="null"/> при чистом EOF на границе кадра.</returns>
    /// <exception cref="InvalidDataException">Нарушен формат кадра/длина/UTF-8.</exception>
    /// <exception cref="EndOfStreamException">Соединение закрыто посреди кадра.</exception>
    public async Task<string?> ReadJsonAsync(CancellationToken cancellationToken = default)
    {
        byte[]? payload = await ReadFrameAsync(cancellationToken).ConfigureAwait(false);
        return payload is null ? null : NetFrameCodec.DecodeJson(payload);
    }

    /// <summary>Асинхронно читает один кадр как массив байт полезной нагрузки.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Полезная нагрузка кадра или <see langword="null"/> при чистом EOF.</returns>
    public async Task<byte[]?> ReadFrameAsync(CancellationToken cancellationToken = default)
    {
        if (_closed)
        {
            return null;
        }

        await _readLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_closed)
            {
                return null;
            }

            byte[] header = new byte[NetFrameCodec.LengthPrefixBytes];
            int headerRead = await ReadExactAsync(header, cancellationToken).ConfigureAwait(false);
            if (headerRead == 0)
            {
                _remoteEof = true;
                return null;
            }

            if (headerRead < NetFrameCodec.LengthPrefixBytes)
            {
                throw new EndOfStreamException("Соединение закрыто внутри заголовка кадра.");
            }

            uint length = BinaryPrimitives.ReadUInt32BigEndian(header);
            int payloadLength = NetFrameCodec.ValidateLength(length);
            byte[] payload = new byte[payloadLength];
            int payloadRead = await ReadExactAsync(payload, cancellationToken).ConfigureAwait(false);
            if (payloadRead < payloadLength)
            {
                throw new EndOfStreamException("Соединение закрыто внутри полезной нагрузки кадра.");
            }

            return payload;
        }
        finally
        {
            _readLock.Release();
        }
    }

    /// <summary>Синхронно читает один кадр как UTF-8 JSON.</summary>
    /// <returns>Текст кадра или <see langword="null"/> при чистом EOF.</returns>
    public string? ReadJson()
    {
        byte[]? payload = ReadFrame();
        return payload is null ? null : NetFrameCodec.DecodeJson(payload);
    }

    /// <summary>Синхронно читает один кадр как массив байт полезной нагрузки.</summary>
    /// <returns>Полезная нагрузка кадра или <see langword="null"/> при чистом EOF.</returns>
    public byte[]? ReadFrame()
    {
        if (_closed)
        {
            return null;
        }

        _readLock.Wait();
        try
        {
            if (_closed)
            {
                return null;
            }

            byte[] header = new byte[NetFrameCodec.LengthPrefixBytes];
            int headerRead = ReadExact(header);
            if (headerRead == 0)
            {
                _remoteEof = true;
                return null;
            }

            if (headerRead < NetFrameCodec.LengthPrefixBytes)
            {
                throw new EndOfStreamException("Соединение закрыто внутри заголовка кадра.");
            }

            uint length = BinaryPrimitives.ReadUInt32BigEndian(header);
            int payloadLength = NetFrameCodec.ValidateLength(length);
            byte[] payload = new byte[payloadLength];
            int payloadRead = ReadExact(payload);
            if (payloadRead < payloadLength)
            {
                throw new EndOfStreamException("Соединение закрыто внутри полезной нагрузки кадра.");
            }

            return payload;
        }
        finally
        {
            _readLock.Release();
        }
    }

    /// <summary>Корректно закрывает соединение и освобождает сокет/поток; повторные вызовы безопасны.</summary>
    public void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        if (_ownsStream)
        {
            try
            {
                _stream.Dispose();
            }
            catch (Exception)
            {
                // Закрытие сокета не должно бросать наружу.
            }
        }

        if (_client is not null)
        {
            try
            {
                _client.Dispose();
            }
            catch (Exception)
            {
                // Закрытие сокета не должно бросать наружу.
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private async Task<int> ReadExactAsync(byte[] buffer, CancellationToken cancellationToken)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await _stream.ReadAsync(buffer.AsMemory(offset), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            offset += read;
        }

        return offset;
    }

    private int ReadExact(byte[] buffer)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = _stream.Read(buffer, offset, buffer.Length - offset);
            if (read == 0)
            {
                break;
            }

            offset += read;
        }

        return offset;
    }
}
