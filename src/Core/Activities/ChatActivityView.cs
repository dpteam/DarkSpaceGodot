using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Activities;

/// <summary>Фаза викторины глазами игрока (совпадает с фазой хоста).</summary>
public enum ActivityPhase
{
    /// <summary>Викторина не идёт, панель скрыта.</summary>
    Idle = 0,

    /// <summary>Идёт вопрос, ответы принимаются.</summary>
    Question,

    /// <summary>Показан правильный ответ и счёт (пауза перед следующим вопросом).</summary>
    Reveal,

    /// <summary>Показаны итоги викторины (до скрытия или новой партии).</summary>
    Finished,
}

/// <summary>Вид строки, добавляемой активностями в ленту чата.</summary>
public enum ActivityFeedKind
{
    /// <summary>Обычное информационное сообщение.</summary>
    Info = 0,

    /// <summary>Начало вопроса.</summary>
    Question,

    /// <summary>Ответ игрока принят.</summary>
    Ack,

    /// <summary>Раскрытие правильного ответа.</summary>
    Reveal,

    /// <summary>Финал викторины.</summary>
    Finished,

    /// <summary>Таблица счёта.</summary>
    Score,

    /// <summary>Кости/монета.</summary>
    Fun,

    /// <summary>Системное уведомление (отказ/подсказка).</summary>
    Notice,
}

/// <summary>Готовая строка для ленты чата, которую возвращают движок/представление активностей.</summary>
/// <param name="Kind">Вид строки (влияет на цвет).</param>
/// <param name="Text">Текст строки.</param>
/// <param name="PlayerId">Связанный игрок (0 — общая строка).</param>
public sealed record ActivityFeedLine(ActivityFeedKind Kind, string Text, int PlayerId = 0);

/// <summary>
/// Состояние викторины на стороне игрока (и хоста, и клиента): применяет протокольные пакеты
/// <c>~A~</c>, ведёт локальный таймер и формирует строки ленты. Чистый C# без Godot.
/// </summary>
public sealed class ChatActivityView
{
    /// <summary>Максимальная длина отображаемого имени игрока.</summary>
    public const int MaxNameLength = 24;

    private readonly Dictionary<int, string> _names = new();
    private readonly List<int> _rosterIds = new();
    private readonly Dictionary<int, int> _scores = new();
    private readonly List<int> _answered = new();

    /// <summary>Текущая фаза.</summary>
    public ActivityPhase Phase { get; private set; } = ActivityPhase.Idle;

    /// <summary>Номер текущего вопроса (1-based; 0 в Idle).</summary>
    public int QuestionNumber { get; private set; }

    /// <summary>Всего вопросов в партии.</summary>
    public int QuestionTotal { get; private set; }

    /// <summary>Индекс текущего вопроса в <see cref="QuizCatalog.All"/> (-1 в Idle).</summary>
    public int QuestionId { get; private set; } = -1;

    /// <summary>Оставшееся время текущей фазы (вопрос/раскрытие/итоги), секунды.</summary>
    public double TimeRemaining { get; private set; }

    /// <summary>Длительность текущей фазы для прогресс-бара, секунды.</summary>
    public double PhaseDuration { get; private set; }

    /// <summary>Индекс правильного варианта 0..3 во время Reveal (-1 в остальных фазах).</summary>
    public int CorrectIndex { get; private set; } = -1;

    /// <summary>Была ли викторина остановлена досрочно (для Finished).</summary>
    public bool Aborted { get; private set; }

    /// <summary>Счёт игроков (PlayerId → очки).</summary>
    public IReadOnlyDictionary<int, int> Scores => _scores;

    /// <summary>Игроки, чьи ответы на текущий вопрос уже приняты.</summary>
    public IReadOnlyList<int> AnsweredPlayerIds => _answered;

    /// <summary>Идентификаторы игроков комнаты.</summary>
    public IReadOnlyList<int> RosterIds => _rosterIds;

    /// <summary>Текущий вопрос из каталога или <see langword="null"/>, если вопроса нет.</summary>
    public QuizQuestion? CurrentQuestion
        => QuestionId >= 0 && QuestionId < QuizCatalog.All.Count ? QuizCatalog.All[QuestionId] : null;

    /// <summary>Обновляет ростер комнаты (имена и порядок игроков), сохраняя имена из чата.</summary>
    /// <param name="players">Пары PlayerId → имя.</param>
    public void SetRoster(IEnumerable<KeyValuePair<int, string>> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        _rosterIds.Clear();
        foreach (KeyValuePair<int, string> pair in players)
        {
            if (pair.Key < 1 || _rosterIds.Contains(pair.Key))
            {
                continue;
            }

            _rosterIds.Add(pair.Key);
            string clean = CleanName(pair.Value);
            if (clean.Length > 0)
            {
                _names[pair.Key] = clean;
            }
        }
    }

    /// <summary>Запоминает имя игрока (из чата/ростера); пустые имена игнорируются.</summary>
    /// <param name="playerId">PlayerId (≥1).</param>
    /// <param name="name">Имя.</param>
    public void RegisterName(int playerId, string? name)
    {
        if (playerId < 1)
        {
            return;
        }

        string clean = CleanName(name);
        if (clean.Length > 0)
        {
            _names[playerId] = clean;
        }
    }

    /// <summary>Возвращает имя игрока или «Игрок N», если имя ещё неизвестно.</summary>
    /// <param name="playerId">PlayerId.</param>
    public string ResolveName(int playerId)
    {
        if (_names.TryGetValue(playerId, out string? name) && name.Length > 0)
        {
            return name;
        }

        return "Игрок " + playerId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Применяет протокольный пакет хоста и возвращает строку для ленты (или <see langword="null"/>).</summary>
    /// <param name="packet">Разобранный пакет <c>~A~</c>.</param>
    /// <returns>Строка ленты либо <see langword="null"/>, если пакет устарел/неприменим.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="packet"/> равен <see langword="null"/>.</exception>
    public ActivityFeedLine? Apply(ChatActivityPacket packet)
    {
        IReadOnlyList<ActivityFeedLine> lines = ApplyPacket(packet);
        return lines.Count > 0 ? lines[0] : null;
    }

    /// <summary>
    /// Применяет протокольный пакет хоста и возвращает все строки ленты (0–2: финал может
    /// состоять из двух коротких строк).
    /// </summary>
    /// <param name="packet">Разобранный пакет <c>~A~</c>.</param>
    /// <returns>Строки ленты; пустой список, если пакет устарел/неприменим.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="packet"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<ActivityFeedLine> ApplyPacket(ChatActivityPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        switch (packet.Kind)
        {
            case ChatActivityProtocolKind.Question:
                return ApplyQuestion(packet);
            case ChatActivityProtocolKind.AnswerAck:
                return ApplyAck(packet);
            case ChatActivityProtocolKind.Reveal:
                return ApplyReveal(packet);
            case ChatActivityProtocolKind.Finished:
                return ApplyFinished(packet);
            case ChatActivityProtocolKind.Scoreboard:
                return ApplyScoreboard(packet);
            case ChatActivityProtocolKind.Dice:
                return new[]
                {
                    new ActivityFeedLine(
                        ActivityFeedKind.Fun,
                        ChatActivityText.FormatDiceLine(ResolveName(packet.PlayerId), packet.DiceCount, packet.DiceSides, packet.DiceRolls),
                        packet.PlayerId),
                };
            case ChatActivityProtocolKind.Coin:
                return new[]
                {
                    new ActivityFeedLine(
                        ActivityFeedKind.Fun,
                        ChatActivityText.FormatCoinLine(ResolveName(packet.PlayerId), packet.Heads),
                        packet.PlayerId),
                };
            case ChatActivityProtocolKind.Notice:
                return new[] { new ActivityFeedLine(ActivityFeedKind.Notice, ChatActivityText.FormatNotice(packet.NoticeCode)) };
            default:
                return Array.Empty<ActivityFeedLine>();
        }
    }

    /// <summary>Продвигает локальные таймеры фаз (вызывается каждый кадр).</summary>
    /// <param name="delta">Прошедшее время, секунды; неположительные/NaN игнорируются.</param>
    public void Tick(double delta)
    {
        if (double.IsNaN(delta) || double.IsInfinity(delta) || delta <= 0.0)
        {
            return;
        }

        if (Phase == ActivityPhase.Idle)
        {
            return;
        }

        TimeRemaining = Math.Max(0.0, TimeRemaining - delta);
        if (Phase == ActivityPhase.Finished && TimeRemaining <= 0.0)
        {
            Reset();
        }
    }

    /// <summary>Сбрасывает представление в <see cref="ActivityPhase.Idle"/> (имена и ростер сохраняются).</summary>
    public void Reset()
    {
        Phase = ActivityPhase.Idle;
        QuestionNumber = 0;
        QuestionTotal = 0;
        QuestionId = -1;
        TimeRemaining = 0.0;
        PhaseDuration = 0.0;
        CorrectIndex = -1;
        Aborted = false;
        _answered.Clear();
        _scores.Clear();
    }

    private static readonly IReadOnlyList<ActivityFeedLine> NoLines = Array.Empty<ActivityFeedLine>();

    private IReadOnlyList<ActivityFeedLine> ApplyQuestion(ChatActivityPacket packet)
    {
        if (packet.QuestionId < 0 || packet.QuestionId >= QuizCatalog.All.Count)
        {
            return NoLines;
        }

        if (packet.Number == 1)
        {
            // Новая партия: очки прошлой викторины больше не показываем до первого раскрытия.
            _scores.Clear();
        }

        Phase = ActivityPhase.Question;
        QuestionNumber = packet.Number;
        QuestionTotal = packet.Total;
        QuestionId = packet.QuestionId;
        CorrectIndex = -1;
        Aborted = false;
        TimeRemaining = packet.Seconds;
        PhaseDuration = packet.Seconds;
        _answered.Clear();
        return new[]
        {
            new ActivityFeedLine(
                ActivityFeedKind.Question,
                ChatActivityText.FormatQuestionFeed(packet.Number, packet.Total, packet.Seconds)),
        };
    }

    private IReadOnlyList<ActivityFeedLine> ApplyAck(ChatActivityPacket packet)
    {
        if (Phase != ActivityPhase.Question || packet.Number != QuestionNumber)
        {
            return NoLines;
        }

        if (_answered.Contains(packet.PlayerId))
        {
            return NoLines;
        }

        _answered.Add(packet.PlayerId);
        return new[]
        {
            new ActivityFeedLine(ActivityFeedKind.Ack, ChatActivityText.FormatAckFeed(ResolveName(packet.PlayerId)), packet.PlayerId),
        };
    }

    private IReadOnlyList<ActivityFeedLine> ApplyReveal(ChatActivityPacket packet)
    {
        if (Phase != ActivityPhase.Question || packet.Number != QuestionNumber || CurrentQuestion is not { } question)
        {
            return NoLines;
        }

        CopyScores(packet.Scores);
        CorrectIndex = Math.Clamp(packet.CorrectIndex, 0, question.Choices.Count - 1);
        Phase = ActivityPhase.Reveal;
        TimeRemaining = ChatActivityRules.RevealSeconds;
        PhaseDuration = ChatActivityRules.RevealSeconds;
        IReadOnlyList<ActivityScoreEntry> entries = RankScores();
        return new[]
        {
            new ActivityFeedLine(
                ActivityFeedKind.Reveal,
                ChatActivityText.FormatRevealFeed(question, CorrectIndex, entries)),
        };
    }

    private IReadOnlyList<ActivityFeedLine> ApplyFinished(ChatActivityPacket packet)
    {
        if (Phase == ActivityPhase.Idle)
        {
            return NoLines;
        }

        CopyScores(packet.Scores);
        Phase = ActivityPhase.Finished;
        Aborted = packet.Aborted;
        CorrectIndex = -1;
        TimeRemaining = ChatActivityRules.ResultsSeconds;
        PhaseDuration = ChatActivityRules.ResultsSeconds;
        _answered.Clear();
        IReadOnlyList<ActivityScoreEntry> entries = RankScores();
        IReadOnlyList<string> texts = ChatActivityText.FormatFinalLines(packet.Aborted, entries);
        var lines = new List<ActivityFeedLine>(texts.Count);
        for (int i = 0; i < texts.Count; i++)
        {
            lines.Add(new ActivityFeedLine(ActivityFeedKind.Finished, texts[i]));
        }

        return lines;
    }

    private IReadOnlyList<ActivityFeedLine> ApplyScoreboard(ChatActivityPacket packet)
    {
        CopyScores(packet.Scores);
        IReadOnlyList<ActivityScoreEntry> entries = RankScores();
        return new[]
        {
            new ActivityFeedLine(ActivityFeedKind.Score, ChatActivityText.FormatScoreboardFeed(entries)),
        };
    }

    /// <summary>Упорядоченная таблица счёта с учётом ростера комнаты.</summary>
    public IReadOnlyList<ActivityScoreEntry> RankScores()
        => ActivityScoreboard.Rank(_scores, _rosterIds, ResolveName);

    private void CopyScores(IReadOnlyDictionary<int, int> source)
    {
        _scores.Clear();
        foreach (KeyValuePair<int, int> pair in source)
        {
            if (pair.Key >= 1)
            {
                _scores[pair.Key] = Math.Max(0, pair.Value);
            }
        }
    }

    private static string CleanName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string trimmed = raw.Trim();
        return trimmed.Length <= MaxNameLength ? trimmed : trimmed[..MaxNameLength];
    }
}
