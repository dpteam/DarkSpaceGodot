using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Chat;

/// <summary>Статус попытки отправить строку чата.</summary>
public enum ChatSubmitStatus
{
    /// <summary>Сообщение принято к отправке.</summary>
    Accepted = 0,

    /// <summary>Пустая строка.</summary>
    Empty = 1,

    /// <summary>Слишком частые сообщения (кулдаун).</summary>
    Cooldown = 2,

    /// <summary>Повтор того же текста подряд.</summary>
    Duplicate = 3,

    /// <summary>Превышен лимит сообщений за короткое окно.</summary>
    RateLimited = 4,
}

/// <summary>Результат проверки/отправки строки чата.</summary>
/// <param name="Status">Статус.</param>
/// <param name="Text">Очищенный текст (для <see cref="ChatSubmitStatus.Accepted"/>).</param>
/// <param name="Error">Русская причина отказа для UI (пусто при успехе).</param>
public readonly record struct ChatSubmitResult(ChatSubmitStatus Status, string Text, string Error)
{
    /// <summary>Принято ли сообщение.</summary>
    public bool Accepted => Status == ChatSubmitStatus.Accepted;
}

/// <summary>
/// Чистая модель ввода чата: лимит длины, антиспам/кулдаун и история введённых строк.
/// </summary>
/// <remarks>
/// Время передаётся вызывающей стороной (секунды монотонного таймера UI), поэтому модель
/// детерминирована и тестируется без ожиданий и системных часов.
/// </remarks>
public sealed class ChatInputModel
{
    /// <summary>Минимальный интервал между сообщениями, секунды.</summary>
    public const double CooldownSeconds = 0.4;

    /// <summary>Максимум сообщений за окно <see cref="BurstWindowSeconds"/>.</summary>
    public const int BurstLimit = 6;

    /// <summary>Окно всплеска, секунды.</summary>
    public const double BurstWindowSeconds = 10.0;

    /// <summary>Окно подавления повторов одинакового текста, секунды.</summary>
    public const double DuplicateWindowSeconds = 3.0;

    /// <summary>Максимум строк в истории ввода.</summary>
    public const int MaxHistory = 30;

    private readonly List<double> _sentTimes = new();
    private readonly List<string> _history = new();
    private string _lastText = string.Empty;
    private double _lastSentAt = double.NegativeInfinity;
    private int _historyIndex = -1;
    private string _draft = string.Empty;

    /// <summary>Количество записей в истории ввода.</summary>
    public int HistoryCount => _history.Count;

    /// <summary>Текущая позиция навигации по истории (−1 — черновик).</summary>
    public int HistoryIndex => _historyIndex;

    /// <summary>Очищает историю ввода и таймеры (например, при выходе из комнаты).</summary>
    public void Reset()
    {
        _sentTimes.Clear();
        _history.Clear();
        _lastText = string.Empty;
        _lastSentAt = double.NegativeInfinity;
        _historyIndex = -1;
        _draft = string.Empty;
    }

    /// <summary>
    /// Проверяет строку на пустоту/лимит/антиспам и при успехе фиксирует отправку.
    /// </summary>
    /// <param name="raw">Введённый текст.</param>
    /// <param name="nowSeconds">Монотонное время UI в секундах.</param>
    public ChatSubmitResult Submit(string? raw, double nowSeconds)
    {
        string clean = ChatTextSanitizer.Sanitize(raw);
        if (clean.Length == 0)
        {
            return new ChatSubmitResult(ChatSubmitStatus.Empty, string.Empty, "Пустое сообщение.");
        }

        double now = double.IsFinite(nowSeconds) ? nowSeconds : 0.0;
        if (_lastText.Length > 0
            && string.Equals(clean, _lastText, StringComparison.OrdinalIgnoreCase)
            && now - _lastSentAt < DuplicateWindowSeconds)
        {
            return new ChatSubmitResult(ChatSubmitStatus.Duplicate, string.Empty, "Не повторяйте одно и то же.");
        }

        if (now - _lastSentAt < CooldownSeconds)
        {
            double wait = Math.Max(0.0, CooldownSeconds - (now - _lastSentAt));
            string waitText = wait.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
            return new ChatSubmitResult(ChatSubmitStatus.Cooldown, string.Empty, $"Слишком часто — подождите {waitText} с.");
        }

        _sentTimes.RemoveAll(time => now - time >= BurstWindowSeconds);
        if (_sentTimes.Count >= BurstLimit)
        {
            return new ChatSubmitResult(ChatSubmitStatus.RateLimited, string.Empty, "Слишком много сообщений — переведите дух.");
        }

        _sentTimes.Add(now);
        _lastText = clean;
        _lastSentAt = now;
        RememberSent(clean);
        return new ChatSubmitResult(ChatSubmitStatus.Accepted, clean, string.Empty);
    }

    /// <summary>Запоминает строку в истории ввода (без соседних дублей, до <see cref="MaxHistory"/>).</summary>
    /// <param name="text">Отправленный текст.</param>
    public void RememberSent(string? text)
    {
        string clean = ChatTextSanitizer.Sanitize(text);
        if (clean.Length == 0)
        {
            return;
        }

        if (_history.Count == 0 || !string.Equals(_history[^1], clean, StringComparison.Ordinal))
        {
            _history.Add(clean);
            while (_history.Count > MaxHistory)
            {
                _history.RemoveAt(0);
            }
        }

        _historyIndex = -1;
        _draft = string.Empty;
    }

    /// <summary>Сбрасывает курсор навигации по истории к черновику (вызывается при ручном вводе).</summary>
    public void ResetHistoryCursor()
    {
        _historyIndex = -1;
        _draft = string.Empty;
    }

    /// <summary>Возвращает предыдущую (более старую) строку истории либо текущий черновик.</summary>
    /// <param name="current">Текущий текст поля ввода (сохраняется как черновик при первом шаге).</param>
    public string HistoryPrevious(string current)
    {
        if (_history.Count == 0)
        {
            return current ?? string.Empty;
        }

        if (_historyIndex < 0)
        {
            _draft = current ?? string.Empty;
            _historyIndex = _history.Count - 1;
            return _history[_historyIndex];
        }

        if (_historyIndex > 0)
        {
            _historyIndex--;
        }

        return _history[_historyIndex];
    }

    /// <summary>Возвращает следующую (более новую) строку истории либо сохранённый черновик.</summary>
    /// <param name="current">Текущий текст поля ввода.</param>
    public string HistoryNext(string current)
    {
        if (_historyIndex < 0)
        {
            return current ?? string.Empty;
        }

        if (_historyIndex < _history.Count - 1)
        {
            _historyIndex++;
            return _history[_historyIndex];
        }

        _historyIndex = -1;
        return _draft;
    }

    /// <summary>Копия истории ввода (старые в начале).</summary>
    public IReadOnlyList<string> GetHistory() => _history.ToArray();
}
