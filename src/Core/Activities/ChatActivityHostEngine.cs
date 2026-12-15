using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Activities;

/// <summary>Результат обработки реплики чата хост-движком активностей.</summary>
/// <param name="Outbound">Протокольные сообщения <c>~A~</c> для отправки в чат.</param>
/// <param name="Consumed">Реплика распознана как активность и не должна попадать в общую ленту.</param>
public readonly record struct ChatActivityHostResult(IReadOnlyList<string> Outbound, bool Consumed)
{
    /// <summary>Пустой результат (ничего не отправлять, реплика — обычный чат).</summary>
    public static ChatActivityHostResult NotConsumed { get; } = new(Array.Empty<string>(), false);
}

/// <summary>
/// Авторитарный хост-движок чат-активностей: викторина «Катехизис Архитектора», кости, монета,
/// таблица счёта. Чистый детерминированный C# без Godot и сети.
/// </summary>
/// <remarks>
/// <para>
/// Хост получает все реплики чата (включая свои) и возвращает протокольные строки <c>~A~</c>,
/// которые отправляются обычным <c>SendChat</c>. Клиенты только отображают их через
/// <see cref="ChatActivityView"/>. Управлять викториной (<c>/quiz</c>, <c>/quiz next</c>,
/// <c>/quiz stop</c>) может только <c>hostPlayerId</c>; отвечать и бросать кости — все.
/// </para>
/// <para>
/// Викторина: 8 вопросов из <see cref="QuizCatalog"/> (сид — мировой сид комнаты + номер партии),
/// 15 с на вопрос, 4 с на раскрытие ответа; правильный ответ — 100 очков, быстрый (≤5 с) — ещё 50.
/// Кости и монета используют отдельный <see cref="DeterministicRandom"/>, производный от сида мира.
/// </para>
/// </remarks>
public sealed class ChatActivityHostEngine
{
    private const string FunSeedSalt = "activity-chat-fun";

    private readonly ulong _worldSeed;
    private readonly int _hostPlayerId;
    private readonly Dictionary<int, int> _scores = new();
    private readonly Dictionary<int, AnswerRecord> _answers = new();
    private readonly DeterministicRandom _funRng;

    private IReadOnlyList<QuizQuestion> _deck = Array.Empty<QuizQuestion>();
    private int _questionIndex = -1;
    private int _quizSerial;
    private double _elapsed;
    private ActivityPhase _phase = ActivityPhase.Idle;

    /// <summary>Создаёт хост-движок для комнаты с указанным сидом.</summary>
    /// <param name="worldSeed">Мировой сид комнаты.</param>
    /// <param name="hostPlayerId">PlayerId хоста (по умолчанию 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="hostPlayerId"/> меньше 1.</exception>
    public ChatActivityHostEngine(ulong worldSeed, int hostPlayerId = 1)
    {
        if (hostPlayerId < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(hostPlayerId), hostPlayerId, "PlayerId хоста должен быть ≥ 1.");
        }

        _worldSeed = worldSeed;
        _hostPlayerId = hostPlayerId;
        _funRng = new DeterministicRandom(SeedHelper.Combine(worldSeed, FunSeedSalt));
    }

    /// <summary>Текущая фаза викторины.</summary>
    public ActivityPhase Phase => _phase;

    /// <summary>Номер текущего вопроса (1-based; 0 в Idle).</summary>
    public int QuestionNumber => _phase != ActivityPhase.Idle && _questionIndex >= 0 ? _questionIndex + 1 : 0;

    /// <summary>Всего вопросов в текущей партии (0 в Idle).</summary>
    public int TotalQuestions => _deck.Count;

    /// <summary>Текущий вопрос или <see langword="null"/>.</summary>
    public QuizQuestion? CurrentQuestion
        => _questionIndex >= 0 && _questionIndex < _deck.Count ? _deck[_questionIndex] : null;

    /// <summary>Номер следующей партии (сколько викторин уже запущено).</summary>
    public int QuizSerial => _quizSerial;

    /// <summary>Текущий счёт (PlayerId → очки); сохраняется и после финала до новой партии.</summary>
    public IReadOnlyDictionary<int, int> Scores => _scores;

    /// <summary>
    /// Обрабатывает реплику чата от игрока (включая хоста) и возвращает протокольные ответы.
    /// </summary>
    /// <param name="from">PlayerId отправителя.</param>
    /// <param name="text">Текст сообщения.</param>
    /// <returns>Исходящие сообщения <c>~A~</c> и признак «реплика поглощена активностью».</returns>
    public ChatActivityHostResult OnChat(int from, string? text)
    {
        if (from < 1 || string.IsNullOrWhiteSpace(text))
        {
            return ChatActivityHostResult.NotConsumed;
        }

        string trimmed = text.Trim();
        if (ChatActivityProtocol.IsProtocol(trimmed))
        {
            return ChatActivityHostResult.NotConsumed;
        }

        var outbound = new List<string>();
        if (ChatActivityCommands.TryParse(trimmed, out ChatActivityCommand command))
        {
            switch (command.Kind)
            {
                case ChatActivityCommandKind.Games:
                    return new ChatActivityHostResult(outbound, true);

                case ChatActivityCommandKind.QuizStart:
                case ChatActivityCommandKind.QuizNext:
                case ChatActivityCommandKind.QuizStop:
                    if (from != _hostPlayerId)
                    {
                        outbound.Add(ChatActivityProtocol.EncodeNotice(ChatActivityProtocol.NoticeHostOnly));
                    }
                    else
                    {
                        HandleQuizControl(command.Kind, outbound);
                    }

                    return new ChatActivityHostResult(outbound, true);

                case ChatActivityCommandKind.Answer:
                    HandleAnswer(from, command.Answer, outbound);
                    return new ChatActivityHostResult(outbound, true);

                case ChatActivityCommandKind.Score:
                    outbound.Add(ChatActivityProtocol.EncodeScoreboard(IsQuizActive, _scores));
                    return new ChatActivityHostResult(outbound, true);

                case ChatActivityCommandKind.Dice:
                    if (!command.IsValid)
                    {
                        outbound.Add(ChatActivityProtocol.EncodeNotice(ChatActivityProtocol.NoticeDiceHelp));
                    }
                    else
                    {
                        var rolls = new int[command.DiceCount];
                        for (int i = 0; i < rolls.Length; i++)
                        {
                            rolls[i] = _funRng.NextInt(1, command.DiceSides + 1);
                        }

                        outbound.Add(ChatActivityProtocol.EncodeDice(from, command.DiceCount, command.DiceSides, rolls));
                    }

                    return new ChatActivityHostResult(outbound, true);

                case ChatActivityCommandKind.Coin:
                    outbound.Add(ChatActivityProtocol.EncodeCoin(from, _funRng.NextInt(2) == 0));
                    return new ChatActivityHostResult(outbound, true);

                default:
                    return ChatActivityHostResult.NotConsumed;
            }
        }

        if (_phase == ActivityPhase.Question && ChatActivityCommands.TryParseAnswer(trimmed, out int choice))
        {
            HandleAnswer(from, choice, outbound);
            return new ChatActivityHostResult(outbound, true);
        }

        return ChatActivityHostResult.NotConsumed;
    }

    /// <summary>
    /// Продвигает таймеры викторины (вызывать каждый кадр): автопереход вопрос → раскрытие →
    /// следующий вопрос/финал, скрытие итогов через <see cref="ChatActivityRules.ResultsSeconds"/>.
    /// </summary>
    /// <param name="delta">Прошедшее время, секунды; неположительные/NaN игнорируются.</param>
    /// <returns>Протокольные сообщения, которые нужно отправить в чат.</returns>
    public IReadOnlyList<string> Tick(double delta)
    {
        if (double.IsNaN(delta) || double.IsInfinity(delta) || delta <= 0.0)
        {
            return Array.Empty<string>();
        }

        if (_phase == ActivityPhase.Question)
        {
            _elapsed += delta;
            if (_elapsed >= ChatActivityRules.QuestionSeconds)
            {
                var outbound = new List<string>();
                FinalizeQuestion(outbound);
                return outbound;
            }
        }
        else if (_phase == ActivityPhase.Reveal)
        {
            _elapsed += delta;
            if (_elapsed >= ChatActivityRules.RevealSeconds)
            {
                var outbound = new List<string>();
                Advance(outbound);
                return outbound;
            }
        }
        else if (_phase == ActivityPhase.Finished)
        {
            _elapsed += delta;
            if (_elapsed >= ChatActivityRules.ResultsSeconds)
            {
                _phase = ActivityPhase.Idle;
                _elapsed = 0.0;
            }
        }

        return Array.Empty<string>();
    }

    private bool IsQuizActive => _phase is ActivityPhase.Question or ActivityPhase.Reveal;

    private void HandleQuizControl(ChatActivityCommandKind kind, List<string> outbound)
    {
        switch (kind)
        {
            case ChatActivityCommandKind.QuizStart:
                if (IsQuizActive)
                {
                    outbound.Add(ChatActivityProtocol.EncodeNotice(ChatActivityProtocol.NoticeRunning));
                    return;
                }

                StartQuiz(outbound);
                return;

            case ChatActivityCommandKind.QuizNext:
                if (_phase == ActivityPhase.Question)
                {
                    FinalizeQuestion(outbound);
                }
                else if (_phase == ActivityPhase.Reveal)
                {
                    Advance(outbound);
                }
                else
                {
                    outbound.Add(ChatActivityProtocol.EncodeNotice(ChatActivityProtocol.NoticeIdle));
                }

                return;

            case ChatActivityCommandKind.QuizStop:
                if (IsQuizActive)
                {
                    _phase = ActivityPhase.Finished;
                    _elapsed = 0.0;
                    _answers.Clear();
                    outbound.Add(ChatActivityProtocol.EncodeFinished(aborted: true, _scores));
                }
                else
                {
                    outbound.Add(ChatActivityProtocol.EncodeNotice(ChatActivityProtocol.NoticeIdle));
                }

                return;
        }
    }

    private void StartQuiz(List<string> outbound)
    {
        _deck = QuizCatalog.BuildDeck(_worldSeed, QuizCatalog.DefaultQuestionCount, _quizSerial);
        _quizSerial++;
        _scores.Clear();
        _answers.Clear();
        _questionIndex = 0;
        _phase = ActivityPhase.Question;
        _elapsed = 0.0;
        QuizQuestion question = _deck[0];
        int questionId = QuizCatalog.IndexOfId(question.Id);
        outbound.Add(ChatActivityProtocol.EncodeQuestion(1, _deck.Count, questionId, (int)ChatActivityRules.QuestionSeconds));
    }

    private void HandleAnswer(int from, int choice, List<string> outbound)
    {
        if (_phase != ActivityPhase.Question || choice < 1 || choice > ChatActivityRules.AnswerChoiceCount)
        {
            return;
        }

        if (_elapsed > ChatActivityRules.QuestionSeconds || _answers.ContainsKey(from))
        {
            return;
        }

        _answers[from] = new AnswerRecord(choice, _elapsed);
        outbound.Add(ChatActivityProtocol.EncodeAnswerAck(QuestionNumber, from));
    }

    private void FinalizeQuestion(List<string> outbound)
    {
        QuizQuestion? question = CurrentQuestion;
        if (question is null)
        {
            return;
        }

        foreach (KeyValuePair<int, AnswerRecord> pair in _answers)
        {
            if (!_scores.ContainsKey(pair.Key))
            {
                _scores[pair.Key] = 0;
            }

            if (pair.Value.Choice - 1 == question.CorrectIndex)
            {
                int points = ChatActivityRules.CorrectPoints;
                if (pair.Value.Elapsed <= ChatActivityRules.SpeedBonusWindowSeconds)
                {
                    points += ChatActivityRules.SpeedBonusPoints;
                }

                _scores[pair.Key] += points;
            }
        }

        int number = QuestionNumber;
        _answers.Clear();
        _phase = ActivityPhase.Reveal;
        _elapsed = 0.0;
        outbound.Add(ChatActivityProtocol.EncodeReveal(number, question.CorrectIndex, _scores));
    }

    private void Advance(List<string> outbound)
    {
        if (_questionIndex + 1 >= _deck.Count)
        {
            _phase = ActivityPhase.Finished;
            _elapsed = 0.0;
            outbound.Add(ChatActivityProtocol.EncodeFinished(aborted: false, _scores));
            return;
        }

        _questionIndex++;
        _phase = ActivityPhase.Question;
        _elapsed = 0.0;
        _answers.Clear();
        QuizQuestion question = _deck[_questionIndex];
        int questionId = QuizCatalog.IndexOfId(question.Id);
        outbound.Add(ChatActivityProtocol.EncodeQuestion(_questionIndex + 1, _deck.Count, questionId, (int)ChatActivityRules.QuestionSeconds));
    }

    private readonly record struct AnswerRecord(int Choice, double Elapsed);
}
