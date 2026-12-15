using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Небольшой локальный HTTP-сервер (только <c>127.0.0.1</c>), отдающий праздничную страницу
/// с игровой статистикой хоста. Не влияет на игровой протокол и не требует прав администратора.
/// </summary>
/// <remarks>
/// <para>
/// Слушает <see cref="DefaultPort"/> на петлевом интерфейсе через <see cref="TcpListener"/>
/// (без <c>HttpListener</c>/URL ACL). Обрабатывает <c>GET</c>/<c>HEAD</c> для <c>/</c> и
/// <c>/stats</c> (200, <c>text/html; charset=utf-8</c>), для остальных путей отдаёт 404,
/// для прочих методов — 405. Запросы с ограничением размера и времени; некорректные и
/// медленные соединения просто закрываются. Любые ошибки приёма/привязки порта подавляются,
/// чтобы не влиять на работу хоста.
/// </para>
/// <para>
/// Для тестов можно передать порт 0 (эфемерный; фактический порт доступен в <see cref="Port"/>)
/// и собственные часы <see cref="Func{DateTime}"/>.
/// </para>
/// </remarks>
public sealed class CelebrationLoopbackServer : IDisposable
{
    /// <summary>Порт локального сервера по умолчанию (<c>127.0.0.1:26767</c>).</summary>
    public const int DefaultPort = 26767;

    /// <summary>Адрес привязки — только петлевой интерфейс.</summary>
    public const string LoopbackAddress = "127.0.0.1";

    private const int CelebrationMonth = 4;
    private const int CelebrationDayOfMonth = 1;
    private const int MaxRequestBytes = 8192;
    private const int MaxMethodLength = 16;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(3);

    private readonly object _sync = new();
    private readonly int _requestedPort;
    private readonly Func<DateTime> _clock;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private ConcurrentDictionary<TcpClient, byte>? _clients;
    private int _port;
    private bool _running;
    private bool _disposed;

    /// <summary>Создаёт локальный сервер для праздничной страницы.</summary>
    /// <param name="port">TCP-порт (0 — эфемерный; по умолчанию <see cref="DefaultPort"/> = 26767).</param>
    /// <param name="clock">Источник текущего времени (по умолчанию локальное <see cref="DateTime.Now"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">Порт вне диапазона 0..65535.</exception>
    public CelebrationLoopbackServer(int port = DefaultPort, Func<DateTime>? clock = null)
    {
        if (port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), port, "Порт должен быть в диапазоне 0..65535.");
        }

        _requestedPort = port;
        _port = port;
        _clock = clock ?? (() => DateTime.Now);
    }

    /// <summary>Фактический TCP-порт после успешного <see cref="Start"/> (до старта — запрошенный).</summary>
    public int Port
    {
        get
        {
            lock (_sync)
            {
                return _port;
            }
        }
    }

    /// <summary>Слушает ли сервер соединения в данный момент.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _running;
            }
        }
    }

    /// <summary>
    /// Проверяет, является ли указанная дата праздничным днём (1 апреля).
    /// </summary>
    /// <param name="now">Проверяемая дата/время (учитываются локальные месяц и число).</param>
    /// <returns><see langword="true"/> только для 1 апреля.</returns>
    public static bool IsCelebrationDay(DateTime now)
        => now.Month == CelebrationMonth && now.Day == CelebrationDayOfMonth;

    /// <summary>
    /// Запускает приём соединений на <c>127.0.0.1</c>. При занятом порте или ошибке привязки
    /// не бросает исключение, а возвращает <see langword="false"/>. Повторный вызов при уже
    /// запущенном сервере безопасен и возвращает <see langword="true"/>.
    /// </summary>
    /// <param name="statsProvider">Поставщик актуальной сводки; вызывается на каждый запрос.</param>
    /// <returns><see langword="true"/>, если сервер запущен (или уже был запущен).</returns>
    /// <exception cref="ArgumentNullException">
    /// Если <paramref name="statsProvider"/> равен <see langword="null"/>.
    /// </exception>
    public bool Start(Func<CelebrationStats> statsProvider)
    {
        ArgumentNullException.ThrowIfNull(statsProvider);
        lock (_sync)
        {
            if (_disposed)
            {
                return false;
            }

            if (_running)
            {
                return true;
            }

            var listener = new TcpListener(IPAddress.Loopback, _requestedPort);
            try
            {
                listener.Start();
            }
            catch (Exception ex)
            {
                // Занятый порт или недоступная привязка не должны мешать хостингу игры.
                try
                {
                    listener.Stop();
                }
                catch (Exception)
                {
                    // Игнорируем ошибку освобождения несостоявшегося listener.
                }

                Debug.WriteLine(
                    $"CelebrationLoopbackServer: не удалось занять {LoopbackAddress}:{_requestedPort}: {ex.Message}");
                return false;
            }

            var clients = new ConcurrentDictionary<TcpClient, byte>();
            var cts = new CancellationTokenSource();
            _listener = listener;
            _port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _cts = cts;
            _clients = clients;
            _running = true;
            _ = Task.Run(() => AcceptLoopAsync(listener, clients, statsProvider, cts.Token));
            return true;
        }
    }

    /// <summary>
    /// Останавливает приём, закрывает listener и активные соединения. Повторные вызовы безопасны;
    /// после остановки сервер можно запустить снова (если он не был освобождён).
    /// </summary>
    public void Stop()
    {
        TcpListener? listener;
        CancellationTokenSource? cts;
        ConcurrentDictionary<TcpClient, byte>? clients;
        lock (_sync)
        {
            if (!_running && _listener is null && _cts is null)
            {
                return;
            }

            _running = false;
            listener = _listener;
            _listener = null;
            cts = _cts;
            _cts = null;
            clients = _clients;
            _clients = null;
        }

        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Уже освобождён.
            }
        }

        if (listener is not null)
        {
            try
            {
                listener.Stop();
            }
            catch (SocketException)
            {
                // Listener уже остановлен.
            }
        }

        if (clients is not null)
        {
            foreach (TcpClient client in clients.Keys)
            {
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                    // Соединение уже закрыто обработчиком.
                }
            }

            clients.Clear();
        }

        cts?.Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        Stop();
    }

    private async Task AcceptLoopAsync(
        TcpListener listener,
        ConcurrentDictionary<TcpClient, byte> clients,
        Func<CelebrationStats> statsProvider,
        CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }

                continue;
            }
            catch (Exception)
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }

                continue;
            }

            if (token.IsCancellationRequested)
            {
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                    // Игнорируем.
                }

                break;
            }

            clients.TryAdd(client, 0);
            _ = Task.Run(() => HandleTrackedClientAsync(client, clients, statsProvider, token));
        }
    }

    private async Task HandleTrackedClientAsync(
        TcpClient client,
        ConcurrentDictionary<TcpClient, byte> clients,
        Func<CelebrationStats> statsProvider,
        CancellationToken token)
    {
        try
        {
            await HandleClientAsync(client, statsProvider, token).ConfigureAwait(false);
        }
        finally
        {
            clients.TryRemove(client, out _);
        }
    }

    private async Task HandleClientAsync(
        TcpClient client,
        Func<CelebrationStats> statsProvider,
        CancellationToken token)
    {
        try
        {
            client.NoDelay = true;
            using NetworkStream stream = client.GetStream();
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeoutCts.CancelAfter(RequestTimeout);
            CancellationToken requestToken = timeoutCts.Token;

            byte[] buffer = new byte[MaxRequestBytes];
            int total = 0;
            int headerEnd = -1;
            while (total < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), requestToken)
                    .ConfigureAwait(false);
                if (read <= 0)
                {
                    return;
                }

                total += read;
                headerEnd = FindHeaderEnd(buffer, total);
                if (headerEnd >= 0)
                {
                    break;
                }
            }

            if (headerEnd < 0)
            {
                return;
            }

            if (!TryParseRequestLine(buffer, headerEnd, out string method, out string target))
            {
                return;
            }

            bool headOnly = method == "HEAD";
            if (method != "GET" && !headOnly)
            {
                await WriteResponseAsync(
                        stream,
                        405,
                        "Method Not Allowed",
                        CelebrationStatsFactory.BuildNotFoundHtml(),
                        headOnly: false,
                        requestToken)
                    .ConfigureAwait(false);
                return;
            }

            string path = NormalizePath(target);
            if (path is "/" or "/stats")
            {
                string html = RenderPageSafe(statsProvider);
                await WriteResponseAsync(stream, 200, "OK", html, headOnly, requestToken).ConfigureAwait(false);
            }
            else
            {
                await WriteResponseAsync(
                        stream,
                        404,
                        "Not Found",
                        CelebrationStatsFactory.BuildNotFoundHtml(),
                        headOnly,
                        requestToken)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Таймаут медленного запроса или остановка сервера.
        }
        catch (ObjectDisposedException)
        {
            // Соединение или сервер уже закрыты.
        }
        catch (System.IO.IOException)
        {
            // Обрыв соединения клиентом.
        }
        catch (SocketException)
        {
            // Сетевая ошибка на конкретном соединении.
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"CelebrationLoopbackServer: ошибка обработки запроса: {ex.Message}");
        }
        finally
        {
            try
            {
                client.Dispose();
            }
            catch (Exception)
            {
                // Игнорируем.
            }
        }
    }

    private string RenderPageSafe(Func<CelebrationStats> statsProvider)
    {
        try
        {
            CelebrationStats? stats = statsProvider();
            if (stats is not null)
            {
                return CelebrationStatsFactory.BuildHtml(stats);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"CelebrationLoopbackServer: поставщик статистики недоступен: {ex.Message}");
        }

        DateTime now = SafeNow();
        CelebrationStats fallback = CelebrationStatsFactory.Build(
            "Хост",
            string.Empty,
            null,
            null,
            0UL,
            0,
            now,
            now);
        return CelebrationStatsFactory.BuildHtml(fallback);
    }

    private DateTime SafeNow()
    {
        try
        {
            return _clock();
        }
        catch (Exception)
        {
            return DateTime.Now;
        }
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        int statusCode,
        string reason,
        string html,
        bool headOnly,
        CancellationToken token)
    {
        byte[] body = Encoding.UTF8.GetBytes(html);
        var header = new StringBuilder(256);
        header.Append("HTTP/1.1 ")
            .Append(statusCode.ToString(CultureInfo.InvariantCulture))
            .Append(' ')
            .Append(reason)
            .Append("\r\n");
        header.Append("Content-Type: text/html; charset=utf-8\r\n");
        header.Append("Content-Length: ").Append(body.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        header.Append("Cache-Control: no-store\r\n");
        header.Append("Connection: close\r\n");
        header.Append("X-Content-Type-Options: nosniff\r\n");
        if (statusCode == 405)
        {
            header.Append("Allow: GET, HEAD\r\n");
        }

        header.Append("\r\n");
        byte[] headerBytes = Encoding.ASCII.GetBytes(header.ToString());

        using var writeCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        writeCts.CancelAfter(WriteTimeout);
        CancellationToken writeToken = writeCts.Token;
        await stream.WriteAsync(headerBytes, writeToken).ConfigureAwait(false);
        if (!headOnly)
        {
            await stream.WriteAsync(body, writeToken).ConfigureAwait(false);
        }

        await stream.FlushAsync(writeToken).ConfigureAwait(false);
    }

    private static int FindHeaderEnd(byte[] buffer, int length)
    {
        for (int i = 0; i < length; i++)
        {
            if (buffer[i] != (byte)'\n')
            {
                continue;
            }

            if (i + 1 < length && buffer[i + 1] == (byte)'\n')
            {
                return i + 2;
            }

            if (i + 2 < length && buffer[i + 1] == (byte)'\r' && buffer[i + 2] == (byte)'\n')
            {
                return i + 3;
            }
        }

        return -1;
    }

    private static bool TryParseRequestLine(byte[] buffer, int headerEnd, out string method, out string target)
    {
        method = string.Empty;
        target = string.Empty;
        int lineEnd = 0;
        while (lineEnd < headerEnd && buffer[lineEnd] != (byte)'\r' && buffer[lineEnd] != (byte)'\n')
        {
            lineEnd++;
        }

        if (lineEnd == 0)
        {
            return false;
        }

        string line = Encoding.ASCII.GetString(buffer, 0, lineEnd);
        string[] parts = line.Split(' ');
        if (parts.Length != 3)
        {
            return false;
        }

        string candidateMethod = parts[0];
        if (candidateMethod.Length is 0 or > MaxMethodLength)
        {
            return false;
        }

        for (int i = 0; i < candidateMethod.Length; i++)
        {
            char c = candidateMethod[i];
            if (c is < 'A' or > 'Z')
            {
                return false;
            }
        }

        string candidateTarget = parts[1];
        if (candidateTarget.Length == 0 || candidateTarget[0] != '/')
        {
            return false;
        }

        string version = parts[2];
        if (version is not ("HTTP/1.0" or "HTTP/1.1"))
        {
            return false;
        }

        method = candidateMethod;
        target = candidateTarget;
        return true;
    }

    private static string NormalizePath(string target)
    {
        int end = target.Length;
        int query = target.IndexOf('?');
        if (query >= 0 && query < end)
        {
            end = query;
        }

        int fragment = target.IndexOf('#');
        if (fragment >= 0 && fragment < end)
        {
            end = fragment;
        }

        return target.Substring(0, end);
    }
}
