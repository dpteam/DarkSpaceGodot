using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Прямой TCP-listener хоста: принимает клиентов, оборачивает их в <see cref="TcpPeerLink"/>
/// и передаёт в <see cref="RoomHost"/>.
/// </summary>
/// <remarks>
/// Порт по умолчанию — <see cref="NetDefaults.DirectPort"/> (27502, эксклюзивный для Dark Space;
/// переопределяется параметром конструктора). Для тестов можно передать порт 0 и узнать
/// фактический порт из <see cref="Port"/> после <see cref="Start"/>.
/// Relay по умолчанию — <see cref="NetDefaults.RelayPort"/> (27501), мастер HTTP — 27500.
/// </remarks>
public sealed class DirectHostListener : IDisposable
{
    private readonly RoomHost _host;
    private readonly string _bindAddress;
    private readonly int _requestedPort;
    private readonly object _sync = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;
    private int _nextPeerId;
    private bool _closed;

    /// <summary>Создаёт listener для комнаты.</summary>
    /// <param name="host">Комната-хост, принимающая peer-соединения.</param>
    /// <param name="port">TCP-порт (0 — эфемерный; по умолчанию <see cref="NetDefaults.DirectPort"/> = 27502).</param>
    /// <param name="bindAddress">Адрес привязки (по умолчанию <c>0.0.0.0</c>; для тестов — <c>127.0.0.1</c>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="host"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Порт вне диапазона 0..65535.</exception>
    public DirectHostListener(
        RoomHost host,
        int port = NetDefaults.DirectPort,
        string bindAddress = "0.0.0.0")
    {
        ArgumentNullException.ThrowIfNull(host);
        if (port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), port, "Порт должен быть в диапазоне 0..65535.");
        }

        _host = host;
        _requestedPort = port;
        _bindAddress = bindAddress ?? "0.0.0.0";
        _host.Closed += OnHostClosed;
    }

    /// <summary>Фактический TCP-порт listener (доступен после <see cref="Start"/>).</summary>
    public int Port { get; private set; }

    /// <summary>Слушает ли listener соединения.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Запускает приём TCP-соединений (синхронный bind, accept идёт в фоне).</summary>
    /// <exception cref="ObjectDisposedException">Listener уже закрыт.</exception>
    public void Start()
    {
        lock (_sync)
        {
            if (_closed)
            {
                throw new ObjectDisposedException(nameof(DirectHostListener));
            }

            if (_listener is not null)
            {
                return;
            }

            IPAddress address = ParseBindAddress(_bindAddress);
            var listener = new TcpListener(address, _requestedPort);
            try
            {
                listener.Start();
            }
            catch
            {
                listener.Stop();
                throw;
            }

            _listener = listener;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _cts = new CancellationTokenSource();
            IsRunning = true;
            _acceptTask = Task.Run(() => AcceptLoopAsync(listener, _cts.Token));
        }
    }

    /// <summary>
    /// Останавливает приём, закрывает комнату (<see cref="RoomHost.Close"/>, клиенты получают
    /// <c>host_closed</c>) и все соединения. Повторные вызовы безопасны.
    /// </summary>
    public void Close()
    {
        TcpListener? listener;
        CancellationTokenSource? cts;
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            IsRunning = false;
            listener = _listener;
            _listener = null;
            cts = _cts;
            _cts = null;
        }

        _host.Closed -= OnHostClosed;
        StopListener(listener, cts);
        _host.Close();
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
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
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                continue;
            }

            var link = new TcpPeerLink(new FramedTcpConnection(client), Interlocked.Increment(ref _nextPeerId));
            // Сначала подписываем RoomHost на события, затем запускаем чтение: иначе первый кадр (hello)
            // может прийти до подписки и потеряться.
            _host.AddPeer(link);
            link.Start();
        }
    }

    private void OnHostClosed()
    {
        TcpListener? listener;
        CancellationTokenSource? cts;
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            IsRunning = false;
            listener = _listener;
            _listener = null;
            cts = _cts;
            _cts = null;
        }

        _host.Closed -= OnHostClosed;
        StopListener(listener, cts);
    }

    private static void StopListener(TcpListener? listener, CancellationTokenSource? cts)
    {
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
    }

    private static IPAddress ParseBindAddress(string bindAddress)
    {
        string value = bindAddress.Trim();
        if (value.Length == 0 || value is "*" or "0.0.0.0" or "any")
        {
            return IPAddress.Any;
        }

        if (string.Equals(value, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return IPAddress.Loopback;
        }

        if (IPAddress.TryParse(value, out IPAddress? address))
        {
            return address;
        }

        throw new ArgumentException($"Некорректный адрес привязки: {bindAddress}.", nameof(bindAddress));
    }
}
