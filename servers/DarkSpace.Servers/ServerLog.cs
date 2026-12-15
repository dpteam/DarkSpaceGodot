namespace DarkSpace.Servers;

/// <summary>Потокобезопасный журнал серверов (единая точка вывода в консоль).</summary>
public sealed class ServerLog
{
    private readonly bool _verbose;
    private readonly object _sync = new();

    /// <summary>Создаёт журнал.</summary>
    /// <param name="verbose">Включить ли DEBUG-строки.</param>
    public ServerLog(bool verbose)
    {
        _verbose = verbose;
    }

    /// <summary>Включён ли подробный режим.</summary>
    public bool VerboseEnabled => _verbose;

    /// <summary>Пишет информационное сообщение.</summary>
    /// <param name="message">Текст.</param>
    public void Info(string message) => Write("INFO", message);

    /// <summary>Пишет предупреждение.</summary>
    /// <param name="message">Текст.</param>
    public void Warn(string message) => Write("WARN", message);

    /// <summary>Пишет ошибку.</summary>
    /// <param name="message">Текст.</param>
    public void Error(string message) => Write("ERROR", message);

    /// <summary>Пишет отладочное сообщение (только при <c>--verbose</c>).</summary>
    /// <param name="message">Текст.</param>
    public void Verbose(string message)
    {
        if (_verbose)
        {
            Write("DEBUG", message);
        }
    }

    /// <summary>Пишет строку без префикса (баннер, справка, selftest).</summary>
    /// <param name="message">Текст.</param>
    public void Raw(string message)
    {
        lock (_sync)
        {
            Console.Out.WriteLine(message);
        }
    }

    private void Write(string level, string message)
    {
        lock (_sync)
        {
            Console.Out.WriteLine($"{DateTimeOffset.Now:HH:mm:ss.fff} [{level}] {message}");
        }
    }
}
