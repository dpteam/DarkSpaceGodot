using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Companion;

/// <summary>
/// Чистый планировщик реплик «Фаната Архитектора» в чате: периодическая болтовня раз в
/// 18–45 секунд, события через <see cref="Notify"/>, ручные реплики через <see cref="OnLine"/>,
/// очередь (не более <see cref="MaxQueue"/>), минимальный интервал <see cref="MinGapSeconds"/>
/// между любыми репликами и время жизни строки <see cref="LineLifeSeconds"/> с плавным затуханием.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от Godot: хост (HUD, <c>CrewOverlay</c>, <c>FanCompanionOverlay</c>) вызывает
/// <see cref="Pump"/> каждый кадр, подписывается на <see cref="LineEmitted"/> и/или читает
/// <see cref="CurrentLine"/> / <see cref="CurrentLineAlpha"/>. Пока <c>active = false</c>,
/// планировщик полностью заморожен (время, таймеры и затухание не идут, реплики не выдаются).
/// </para>
/// <para>
/// Детерминизм: интервалы и тексты выводятся из <c>seed</c> через
/// <see cref="DeterministicRandom"/>; при одинаковой последовательности вызовов
/// <see cref="Pump"/>, <see cref="Notify"/> и <see cref="OnLine"/> результат совпадает.
/// Экземпляр не потокобезопасен (рассчитан на главный поток).
/// </para>
/// </remarks>
public class FanCompanionChatScheduler
{
    /// <summary>Минимальный интервал между автоматическими репликами, секунды.</summary>
    public const double MinChatterInterval = 18.0;

    /// <summary>Максимальный интервал между автоматическими репликами, секунды.</summary>
    public const double MaxChatterInterval = 45.0;

    /// <summary>Минимальный промежуток между любыми двумя показанными репликами, секунды.</summary>
    public const double MinGapSeconds = 8.0;

    /// <summary>Время жизни реплики на экране, секунды.</summary>
    public const double LineLifeSeconds = 8.0;

    /// <summary>Длительность плавного затухания в конце жизни реплики, секунды.</summary>
    public const double FadeSeconds = 2.0;

    /// <summary>Минимальная задержка до первой автоматической реплики, секунды.</summary>
    public const double FirstDelayMin = 6.0;

    /// <summary>Максимальная задержка до первой автоматической реплики, секунды.</summary>
    public const double FirstDelayMax = 14.0;

    /// <summary>Максимальная длина очереди отложенных реплик.</summary>
    public const int MaxQueue = 3;

    private const double TimeEpsilon = 1e-6;

    private readonly MarkovTextGenerator? _generatorOverride;
    private readonly Queue<QueuedItem> _queue = new(MaxQueue + 1);

    private ulong _seed;
    private bool _configured;
    private MarkovTextGenerator _generator = null!;
    private DeterministicRandom _scheduleRandom = null!;
    private double _now;
    private bool _active;
    private double _nextChatterAt;
    private double _lastShownAt = double.NegativeInfinity;
    private string _currentLine = string.Empty;
    private double _currentLineAge;
    private bool _hasCurrentLine;

    /// <summary>
    /// Создаёт планировщик с сидом 0 и встроенным генератором реплик.
    /// </summary>
    public FanCompanionChatScheduler()
        : this(0UL, null)
    {
    }

    /// <summary>
    /// Создаёт планировщик с заданным сидом и (необязательно) своим генератором реплик.
    /// </summary>
    /// <param name="seed">Сид сессии/станции для расписания и текстов.</param>
    /// <param name="generator">
    /// Генератор реплик; <see langword="null"/> — создать встроенный <see cref="MarkovTextGenerator"/>.
    /// Переданный генератор сбрасывается в <see cref="Configure"/>.
    /// </param>
    public FanCompanionChatScheduler(ulong seed, MarkovTextGenerator? generator = null)
    {
        _generatorOverride = generator;
        Configure(seed);
    }

    /// <summary>Выданная реплика (для показа в чате/оверлее); аргумент — готовый текст.</summary>
    public event Action<string>? LineEmitted;

    /// <summary>Текущий сид планировщика.</summary>
    public ulong Seed => _seed;

    /// <summary>Настроен ли планировщик (всегда <see langword="true"/> после конструктора/<see cref="Configure"/>).</summary>
    public bool IsConfigured => _configured;

    /// <summary>Логическое время планировщика, секунды (растёт только при <c>active = true</c>).</summary>
    public double Now => _now;

    /// <summary>Сколько реплик ожидает в очереди (0..<see cref="MaxQueue"/>).</summary>
    public int QueuedCount => _queue.Count;

    /// <summary>Текущая показываемая реплика (пустая строка, если ничего не показывается).</summary>
    public string CurrentLine => _hasCurrentLine ? _currentLine : string.Empty;

    /// <summary>Возраст текущей реплики в секундах (0, если реплики нет).</summary>
    public double CurrentLineAge => _hasCurrentLine ? _currentLineAge : 0.0;

    /// <summary>Показывается ли сейчас реплика (возраст меньше <see cref="LineLifeSeconds"/>).</summary>
    public bool IsLineVisible => _hasCurrentLine && _currentLineAge < LineLifeSeconds;

    /// <summary>
    /// Прозрачность текущей реплики 0..1: 1 почти всю жизнь, плавно убывает до 0 за
    /// последние <see cref="FadeSeconds"/> секунды.
    /// </summary>
    public double CurrentLineAlpha
    {
        get
        {
            if (!_hasCurrentLine || _currentLineAge >= LineLifeSeconds)
            {
                return 0.0;
            }

            double remaining = LineLifeSeconds - _currentLineAge;
            if (remaining >= FadeSeconds)
            {
                return 1.0;
            }

            return Math.Clamp(remaining / FadeSeconds, 0.0, 1.0);
        }
    }

    /// <summary>Логическое время следующей автоматической реплики (секунды).</summary>
    public double NextChatterAt => _nextChatterAt;

    /// <summary>Сколько реплик уже было выдано (для статистики/тестов).</summary>
    public int LinesShownCount { get; private set; }

    /// <summary>Используемый генератор реплик (только для чтения/интеграции).</summary>
    public MarkovTextGenerator Generator => _generator;

    /// <summary>
    /// Перенастраивает планировщик на новый сид: сбрасывает очередь, текущую реплику, время,
    /// счётчики и генератор; первая автоматическая реплика планируется через 6–14 секунд.
    /// </summary>
    /// <param name="seed">Сид сессии/станции.</param>
    public void Configure(ulong seed)
    {
        _seed = seed;
        _generator = _generatorOverride ?? new MarkovTextGenerator();
        _generator.Reset();
        _scheduleRandom = new DeterministicRandom(SeedHelper.Combine(seed, SeedHelper.FromString("fan-chat-schedule")));
        _queue.Clear();
        _now = 0.0;
        _active = false;
        _lastShownAt = double.NegativeInfinity;
        _currentLine = string.Empty;
        _currentLineAge = 0.0;
        _hasCurrentLine = false;
        LinesShownCount = 0;
        _nextChatterAt = FirstDelayMin + (_scheduleRandom.NextDouble() * (FirstDelayMax - FirstDelayMin));
        _configured = true;
    }

    /// <summary>
    /// Ставит в очередь готовую реплику (например, первую фразу при вербовке или фразу от
    /// интегратора). Текст очищается <see cref="FanLineSanitizer.Clean"/> (пробелы, длина ≤ 160,
    /// запрещённые слова → пустая строка и игнор). Если сейчас можно говорить (активен,
    /// прошло ≥ <see cref="MinGapSeconds"/>), реплика выдаётся сразу.
    /// </summary>
    /// <param name="text">Текст реплики.</param>
    public void OnLine(string? text)
    {
        string clean = FanLineSanitizer.Clean(text, MarkovTextGenerator.MaxLineLength);
        if (clean.Length == 0)
        {
            return;
        }

        Enqueue(QueuedItem.Manual(clean));
        if (_active)
        {
            TryEmitPending();
        }
    }

    /// <summary>
    /// Запрашивает контекстную реакцию на событие (<see cref="FanEventTags"/>). Реплика
    /// ставится в очередь и выдаётся, как только позволяет интервал <see cref="MinGapSeconds"/>
    /// (события имеют приоритет над автоматической болтовнёй; после любой реплики следующая
    /// автоматическая планируется через 18–45 секунд).
    /// </summary>
    /// <param name="eventTag">Тег события или его алиас.</param>
    public void Notify(string eventTag)
    {
        Enqueue(QueuedItem.Event(FanEventTags.Normalize(eventTag)));
        if (_active)
        {
            TryEmitPending();
        }
    }

    /// <summary>
    /// Продвигает планировщик на <paramref name="delta"/> секунд. При <paramref name="active"/> = false
    /// всё заморожено; при true — стареет текущая реплика, выдаются отложенные и автоматические
    /// реплики. Никогда не выдаёт больше одной реплики за вызов и не нарушает
    /// <see cref="MinGapSeconds"/>.
    /// </summary>
    /// <param name="delta">Прошедшее время в секундах (отрицательное/NaN трактуются как 0).</param>
    /// <param name="active">Активен ли чат (хаб/полёт на экране, не пауза).</param>
    public void Pump(double delta, bool active)
    {
        if (double.IsNaN(delta) || delta < 0.0)
        {
            delta = 0.0;
        }

        if (double.IsInfinity(delta))
        {
            delta = 0.0;
        }

        _active = active;
        if (!_configured || !active)
        {
            return;
        }

        _now += delta;
        if (_hasCurrentLine)
        {
            _currentLineAge += delta;
            if (_currentLineAge >= LineLifeSeconds)
            {
                _hasCurrentLine = false;
                _currentLine = string.Empty;
                _currentLineAge = 0.0;
            }
        }

        TryEmitPending();

        if (_queue.Count == 0 && _now + TimeEpsilon >= _nextChatterAt && CanEmitNow())
        {
            string line = _generator.GenerateLine(_seed, FanEventTags.Random);
            Emit(line);
        }
    }

    private void Enqueue(QueuedItem item)
    {
        while (_queue.Count >= MaxQueue)
        {
            _queue.Dequeue();
        }

        _queue.Enqueue(item);
    }

    private void TryEmitPending()
    {
        if (_queue.Count == 0 || !CanEmitNow())
        {
            return;
        }

        QueuedItem item = _queue.Dequeue();
        string line = item.IsManual ? item.Text : _generator.ReactTo(item.Tag, _seed);
        Emit(line);
    }

    private bool CanEmitNow()
        => double.IsNegativeInfinity(_lastShownAt) || _now - _lastShownAt + TimeEpsilon >= MinGapSeconds;

    private void Emit(string line)
    {
        _currentLine = line;
        _currentLineAge = 0.0;
        _hasCurrentLine = true;
        _lastShownAt = _now;
        LinesShownCount++;
        _nextChatterAt = _now + MinChatterInterval + (_scheduleRandom.NextDouble() * (MaxChatterInterval - MinChatterInterval));
        LineEmitted?.Invoke(line);
    }

    private readonly record struct QueuedItem(bool IsManual, string Text, string Tag)
    {
        public static QueuedItem Manual(string text) => new(true, text, string.Empty);

        public static QueuedItem Event(string tag) => new(false, string.Empty, tag);
    }
}
