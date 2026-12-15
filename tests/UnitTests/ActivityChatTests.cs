using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Activities;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты чат-активностей экипажа: команды, викторина, протокол, счёт и представление.</summary>
public sealed class ActivityChatTests
{
    // ------------------------------------------------------------------ Команды

    [Theory]
    [InlineData("/games", ChatActivityCommandKind.Games)]
    [InlineData("/QUIZ", ChatActivityCommandKind.QuizStart)]
    [InlineData("/quiz start", ChatActivityCommandKind.QuizStart)]
    [InlineData("/quiz next", ChatActivityCommandKind.QuizNext)]
    [InlineData("/Quiz STOP", ChatActivityCommandKind.QuizStop)]
    [InlineData("/score", ChatActivityCommandKind.Score)]
    [InlineData("/coin", ChatActivityCommandKind.Coin)]
    [InlineData("/dice", ChatActivityCommandKind.Dice)]
    [InlineData("/dice 2d6", ChatActivityCommandKind.Dice)]
    [InlineData("  /dice   d20  ", ChatActivityCommandKind.Dice)]
    [InlineData("/1", ChatActivityCommandKind.Answer)]
    [InlineData("/4", ChatActivityCommandKind.Answer)]
    public void Commands_ParseKnownCommands(string raw, ChatActivityCommandKind expected)
    {
        Assert.True(ChatActivityCommands.TryParse(raw, out ChatActivityCommand command));
        Assert.Equal(expected, command.Kind);
        Assert.True(command.IsValid);
    }

    [Fact]
    public void Commands_ParseAnswerIndexAndDiceSpec()
    {
        Assert.True(ChatActivityCommands.TryParse("/3", out ChatActivityCommand answer));
        Assert.Equal(3, answer.Answer);

        Assert.True(ChatActivityCommands.TryParse("/dice", out ChatActivityCommand defaultDice));
        Assert.Equal(ChatActivityCommands.DefaultDiceCount, defaultDice.DiceCount);
        Assert.Equal(ChatActivityCommands.DefaultDiceSides, defaultDice.DiceSides);

        Assert.True(ChatActivityCommands.TryParse("/dice 3D8", out ChatActivityCommand dice));
        Assert.Equal(3, dice.DiceCount);
        Assert.Equal(8, dice.DiceSides);

        Assert.True(ChatActivityCommands.TryParse("/dice d20", out ChatActivityCommand d20));
        Assert.Equal(1, d20.DiceCount);
        Assert.Equal(20, d20.DiceSides);
    }

    [Theory]
    [InlineData("/dice 0d6")]
    [InlineData("/dice 11d6")]
    [InlineData("/dice 2d1")]
    [InlineData("/dice 2d1001")]
    [InlineData("/dice abc")]
    [InlineData("/dice 2d6 extra")]
    [InlineData("/dice 2d6d6")]
    public void Commands_MarkInvalidDiceAsRecognizedButInvalid(string raw)
    {
        Assert.True(ChatActivityCommands.TryParse(raw, out ChatActivityCommand command));
        Assert.Equal(ChatActivityCommandKind.Dice, command.Kind);
        Assert.False(command.IsValid);
    }

    [Theory]
    [InlineData("привет")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/")]
    [InlineData("/hello")]
    [InlineData("/quiz foo")]
    [InlineData("/games extra")]
    [InlineData("/score extra")]
    [InlineData("1")]
    [InlineData("42")]
    [InlineData("/5")]
    [InlineData("/12")]
    public void Commands_RejectOrdinaryChat(string raw)
    {
        Assert.False(ChatActivityCommands.TryParse(raw, out _));
    }

    [Fact]
    public void Commands_AnswerParserAcceptsSlashAndBareDigits()
    {
        foreach (int choice in new[] { 1, 2, 3, 4 })
        {
            Assert.True(ChatActivityCommands.TryParseAnswer("/" + choice.ToString(CultureInfo.InvariantCulture), out int slash));
            Assert.Equal(choice, slash);
            Assert.True(ChatActivityCommands.TryParseAnswer(" " + choice.ToString(CultureInfo.InvariantCulture) + " ", out int bare));
            Assert.Equal(choice, bare);
        }

        Assert.False(ChatActivityCommands.TryParseAnswer("0", out _));
        Assert.False(ChatActivityCommands.TryParseAnswer("5", out _));
        Assert.False(ChatActivityCommands.TryParseAnswer("/5", out _));
        Assert.False(ChatActivityCommands.TryParseAnswer("11", out _));
        Assert.False(ChatActivityCommands.TryParseAnswer("да", out _));
    }

    [Fact]
    public void Commands_AreIndependentOfCurrentCulture()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.True(ChatActivityCommands.TryParse("/QUIZ NEXT", out ChatActivityCommand next));
            Assert.Equal(ChatActivityCommandKind.QuizNext, next.Kind);
            Assert.True(ChatActivityCommands.TryParse("/dice 12d20", out ChatActivityCommand dice));
            Assert.False(dice.IsValid); // 12 > MaxDiceCount
            Assert.True(ChatActivityCommands.TryParse("/dice 2d6", out ChatActivityCommand valid));
            Assert.Equal(2, valid.DiceCount);
            Assert.Equal(6, valid.DiceSides);
            Assert.True(ChatActivityCommands.TryParseDiceSpec(" 10d1000 ", out int count, out int sides));
            Assert.Equal(10, count);
            Assert.Equal(1000, sides);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    // ------------------------------------------------------------------ Каталог и колода

    [Fact]
    public void Catalog_IsValidAndRichEnough()
    {
        Assert.Empty(QuizCatalog.Validate());
        Assert.True(QuizCatalog.All.Count >= 24);
        foreach (QuizQuestion question in QuizCatalog.All)
        {
            Assert.Equal(QuizCatalog.ChoiceCount, question.Choices.Count);
            Assert.InRange(question.CorrectIndex, 0, QuizCatalog.ChoiceCount - 1);
        }
    }

    [Fact]
    public void Deck_IsDeterministicBySeedAndSerial()
    {
        IReadOnlyList<QuizQuestion> first = QuizCatalog.BuildDeck(0xC0FFEEUL, 8, 0);
        IReadOnlyList<QuizQuestion> second = QuizCatalog.BuildDeck(0xC0FFEEUL, 8, 0);
        Assert.Equal(8, first.Count);
        Assert.Equal(Ids(first), Ids(second));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (QuizQuestion q in first)
        {
            Assert.True(seen.Add(q.Id), "В колоде не должно быть повторов.");
        }

        Assert.NotEqual(Ids(first), Ids(QuizCatalog.BuildDeck(0xC0FFEEUL, 8, 1)));
        Assert.NotEqual(Ids(first), Ids(QuizCatalog.BuildDeck(0xC0FFEFUL, 8, 0)));
    }

    [Fact]
    public void Deck_ValidatesCountAndSerial()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuizCatalog.BuildDeck(1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuizCatalog.BuildDeck(1, QuizCatalog.MaxQuestionCount + 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuizCatalog.BuildDeck(1, 8, -1));
        Assert.Equal(QuizCatalog.MaxQuestionCount, QuizCatalog.BuildDeck(1, QuizCatalog.MaxQuestionCount, 0).Count);
    }

    // ------------------------------------------------------------------ Протокол

    [Fact]
    public void Protocol_RoundTripsAllMessages()
    {
        var scores = new Dictionary<int, int> { { 1, 150 }, { 2, 0 }, { 4, 300 } };

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeQuestion(2, 8, 7, 15), out ChatActivityPacket? q));
        Assert.NotNull(q);
        Assert.Equal(ChatActivityProtocolKind.Question, q!.Kind);
        Assert.Equal(2, q.Number);
        Assert.Equal(8, q.Total);
        Assert.Equal(7, q.QuestionId);
        Assert.Equal(15, q.Seconds);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeAnswerAck(2, 3), out ChatActivityPacket? ack));
        Assert.Equal(ChatActivityProtocolKind.AnswerAck, ack!.Kind);
        Assert.Equal(2, ack.Number);
        Assert.Equal(3, ack.PlayerId);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeReveal(2, 1, scores), out ChatActivityPacket? reveal));
        Assert.Equal(ChatActivityProtocolKind.Reveal, reveal!.Kind);
        Assert.Equal(1, reveal.CorrectIndex);
        Assert.Equal(150, reveal.Scores[1]);
        Assert.Equal(0, reveal.Scores[2]);
        Assert.Equal(300, reveal.Scores[4]);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeFinished(true, scores), out ChatActivityPacket? finished));
        Assert.Equal(ChatActivityProtocolKind.Finished, finished!.Kind);
        Assert.True(finished.Aborted);
        Assert.Equal(300, finished.Scores[4]);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeScoreboard(false, new Dictionary<int, int>()), out ChatActivityPacket? board));
        Assert.Equal(ChatActivityProtocolKind.Scoreboard, board!.Kind);
        Assert.False(board.Running);
        Assert.Empty(board.Scores);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeDice(2, 2, 6, new[] { 3, 5 }), out ChatActivityPacket? dice));
        Assert.Equal(ChatActivityProtocolKind.Dice, dice!.Kind);
        Assert.Equal(2, dice.PlayerId);
        Assert.Equal(2, dice.DiceCount);
        Assert.Equal(6, dice.DiceSides);
        Assert.Equal(new[] { 3, 5 }, dice.DiceRolls);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeCoin(3, true), out ChatActivityPacket? coin));
        Assert.Equal(ChatActivityProtocolKind.Coin, coin!.Kind);
        Assert.True(coin.Heads);
        Assert.Equal(3, coin.PlayerId);

        Assert.True(ChatActivityProtocol.TryDecode(ChatActivityProtocol.EncodeNotice(ChatActivityProtocol.NoticeIdle), out ChatActivityPacket? notice));
        Assert.Equal(ChatActivityProtocolKind.Notice, notice!.Kind);
        Assert.Equal(ChatActivityProtocol.NoticeIdle, notice.NoticeCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("обычный текст")]
    [InlineData("~A~")]
    [InlineData("~A~Z|1")]
    [InlineData("~A~Q|0|8|1|15")]
    [InlineData("~A~Q|1|8|99999|15")]
    [InlineData("~A~Q|1|8|1|0")]
    [InlineData("~A~K|1|0")]
    [InlineData("~A~V|1|4|1=100")]
    [InlineData("~A~V|1|0|abc")]
    [InlineData("~A~R|2|")]
    [InlineData("~A~B|x|")]
    [InlineData("~A~D|1|c|yes")]
    [InlineData("~A~D|1|d|2|6|3")]
    [InlineData("~A~D|1|d|2|6|3,7")]
    [InlineData("~A~D|1|d|0|6|")]
    [InlineData("~A~N|")]
    [InlineData("~A~Q|1|8|1|15|extra")]
    public void Protocol_RejectsMalformedMessages(string? raw)
    {
        Assert.False(ChatActivityProtocol.TryDecode(raw, out ChatActivityPacket? packet));
        Assert.Null(packet);
    }

    // ------------------------------------------------------------------ Хост-движок: викторина

    [Fact]
    public void Engine_StartsQuizOnlyForHost()
    {
        var engine = new ChatActivityHostEngine(1234UL);
        ChatActivityHostResult clientTry = engine.OnChat(2, "/quiz");
        Assert.True(clientTry.Consumed);
        Assert.Single(clientTry.Outbound);
        Assert.True(ChatActivityProtocol.TryDecode(clientTry.Outbound[0], out ChatActivityPacket? notice));
        Assert.Equal(ChatActivityProtocolKind.Notice, notice!.Kind);
        Assert.Equal(ChatActivityProtocol.NoticeHostOnly, notice.NoticeCode);
        Assert.Equal(ActivityPhase.Idle, engine.Phase);

        ChatActivityHostResult hostStart = engine.OnChat(1, "/quiz");
        Assert.True(hostStart.Consumed);
        Assert.Single(hostStart.Outbound);
        Assert.True(ChatActivityProtocol.TryDecode(hostStart.Outbound[0], out ChatActivityPacket? question));
        Assert.Equal(ChatActivityProtocolKind.Question, question!.Kind);
        Assert.Equal(1, question.Number);
        Assert.Equal(8, question.Total);
        Assert.Equal(15, question.Seconds);
        Assert.InRange(question.QuestionId, 0, QuizCatalog.All.Count - 1);
        Assert.Equal(ActivityPhase.Question, engine.Phase);
        Assert.Equal(1, engine.QuestionNumber);
        Assert.Equal(8, engine.TotalQuestions);

        ChatActivityHostResult again = engine.OnChat(1, "/quiz");
        Assert.True(ChatActivityProtocol.TryDecode(again.Outbound[0], out ChatActivityPacket? running));
        Assert.Equal(ChatActivityProtocol.NoticeRunning, running!.NoticeCode);
    }

    [Fact]
    public void Engine_ScoringAndAutoAdvance_FullQuiz()
    {
        const ulong seed = 77UL;
        var engine = new ChatActivityHostEngine(seed);
        var hostView = new ChatActivityView();
        var clientView = new ChatActivityView();
        hostView.SetRoster(new[]
        {
            new KeyValuePair<int, string>(1, "Хост"),
            new KeyValuePair<int, string>(2, "Напарник"),
        });
        clientView.SetRoster(new[]
        {
            new KeyValuePair<int, string>(1, "Хост"),
            new KeyValuePair<int, string>(2, "Напарник"),
        });
        hostView.RegisterName(1, "Хост");
        clientView.RegisterName(1, "Хост");
        clientView.RegisterName(2, "Напарник");

        List<string> start = new(engine.OnChat(1, "/quiz").Outbound);
        foreach (string message in start)
        {
            Deliver(message, hostView, clientView);
        }

        Assert.Equal(ActivityPhase.Question, hostView.Phase);
        Assert.Equal(ActivityPhase.Question, clientView.Phase);

        int totalQuestions = engine.TotalQuestions;
        for (int index = 0; index < totalQuestions; index++)
        {
            Assert.Equal(ActivityPhase.Question, engine.Phase);
            Assert.Equal(index + 1, engine.QuestionNumber);
            QuizQuestion question = engine.CurrentQuestion!;
            int correctChoice = question.CorrectIndex + 1;
            int wrongChoice = (question.CorrectIndex + 1) % 4 + 1;

            // Первый вопрос: хост отвечает быстро (≤5 с) — 150 очков; остальные — после 6 с (100).
            if (index > 0)
            {
                Tick(engine, 6.0, hostView, clientView);
            }
            else
            {
                Tick(engine, 1.0, hostView, clientView);
            }

            var answers = new List<string>();
            answers.AddRange(engine.OnChat(1, "/" + correctChoice.ToString(CultureInfo.InvariantCulture)).Outbound);
            answers.AddRange(engine.OnChat(2, wrongChoice.ToString(CultureInfo.InvariantCulture)).Outbound);

            // Повторный ответ игнорируется.
            ChatActivityHostResult duplicate = engine.OnChat(2, "/" + correctChoice.ToString(CultureInfo.InvariantCulture));
            Assert.True(duplicate.Consumed);
            Assert.Empty(duplicate.Outbound);
            foreach (string message in answers)
            {
                Deliver(message, hostView, clientView);
            }

            Assert.Contains(2, clientView.AnsweredPlayerIds);
            Assert.Equal(2, hostView.AnsweredPlayerIds.Count);

            // Дожидаемся конца вопроса (остаток 15 с не нужен — /quiz next завершает сразу).
            var revealMessages = new List<string>(engine.OnChat(1, "/quiz next").Outbound);
            Assert.Single(revealMessages);
            Assert.True(ChatActivityProtocol.TryDecode(revealMessages[0], out ChatActivityPacket? reveal));
            Assert.Equal(ChatActivityProtocolKind.Reveal, reveal!.Kind);
            Assert.Equal(question.CorrectIndex, reveal.CorrectIndex);
            foreach (string message in revealMessages)
            {
                Deliver(message, hostView, clientView);
            }

            int expectedHost = 150 + (index * 100);
            Assert.Equal(expectedHost, engine.Scores[1]);
            Assert.Equal(0, engine.Scores[2]);
            Assert.Equal(ActivityPhase.Reveal, clientView.Phase);
            Assert.Equal(question.CorrectIndex, clientView.CorrectIndex);
            Assert.Equal(expectedHost, clientView.Scores[1]);

            // Раскрытие → следующий вопрос или финал по таймеру.
            var advanceMessages = new List<string>(engine.Tick(ChatActivityRules.RevealSeconds));
            Assert.Single(advanceMessages);
            foreach (string message in advanceMessages)
            {
                Deliver(message, hostView, clientView);
            }
        }

        Assert.Equal(ActivityPhase.Finished, engine.Phase);
        Assert.Equal(ActivityPhase.Finished, clientView.Phase);
        Assert.Equal(ActivityPhase.Finished, hostView.Phase);
        Assert.False(clientView.Aborted);
        Assert.Equal(150 + (100 * (totalQuestions - 1)), clientView.Scores[1]);
        Assert.Equal(0, clientView.Scores[2]);

        // Итоги скрываются по таймеру и на хосте, и в представлении.
        Assert.Empty(engine.Tick(ChatActivityRules.ResultsSeconds - 0.1));
        Assert.Equal(ActivityPhase.Finished, engine.Phase);
        _ = engine.Tick(0.2);
        Assert.Equal(ActivityPhase.Idle, engine.Phase);
        clientView.Tick(ChatActivityRules.ResultsSeconds + 0.1);
        Assert.Equal(ActivityPhase.Idle, clientView.Phase);

        // Вторая партия использует следующий serial и другую колоду.
        ChatActivityHostResult secondQuiz = engine.OnChat(1, "/quiz");
        Assert.True(ChatActivityProtocol.TryDecode(secondQuiz.Outbound[0], out ChatActivityPacket? secondQuestion));
        Assert.Equal(1, secondQuestion!.Number);
        Assert.Equal(2, engine.QuizSerial);
    }

    [Fact]
    public void Engine_QuestionTimer_AutoRevealsAndAdvances()
    {
        var engine = new ChatActivityHostEngine(5UL);
        var view = new ChatActivityView();
        view.SetRoster(new[] { new KeyValuePair<int, string>(1, "Хост") });
        Deliver(engine.OnChat(1, "/quiz").Outbound[0], view);

        // Ответ за ровно 5.0 с — ещё в окне бонуса; после 15 с вопрос закрывается сам.
        _ = engine.Tick(5.0);
        var ack = engine.OnChat(1, "/" + (engine.CurrentQuestion!.CorrectIndex + 1).ToString(CultureInfo.InvariantCulture));
        Assert.Single(ack.Outbound);
        Assert.True(ChatActivityProtocol.TryDecode(ack.Outbound[0], out ChatActivityPacket? ackPacket));
        Assert.Equal(ChatActivityProtocolKind.AnswerAck, ackPacket!.Kind);

        Assert.Empty(engine.Tick(ChatActivityRules.QuestionSeconds - 5.0 - 0.01));
        Assert.Equal(ActivityPhase.Question, engine.Phase);
        IReadOnlyList<string> reveal = engine.Tick(0.02);
        Assert.Single(reveal);
        Deliver(reveal[0], view);
        Assert.Equal(150, engine.Scores[1]);
        Assert.Equal(ActivityPhase.Reveal, view.Phase);

        Assert.Empty(engine.Tick(ChatActivityRules.RevealSeconds - 0.01));
        IReadOnlyList<string> next = engine.Tick(0.02);
        Assert.Single(next);
        Assert.True(ChatActivityProtocol.TryDecode(next[0], out ChatActivityPacket? nextPacket));
        Assert.Equal(2, nextPacket!.Number);
        Deliver(next[0], view);
        Assert.Equal(ActivityPhase.Question, view.Phase);
        Assert.Equal(2, view.QuestionNumber);
    }

    [Fact]
    public void View_NewQuizClearsPreviousScores()
    {
        var view = new ChatActivityView();
        view.SetRoster(new[] { new KeyValuePair<int, string>(1, "Хост"), new KeyValuePair<int, string>(2, "Напарник") });
        _ = view.ApplyPacket(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Question, Number = 1, Total = 8, QuestionId = 0, Seconds = 15 });
        _ = view.ApplyPacket(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Reveal,
            Number = 1,
            CorrectIndex = 0,
            Scores = new Dictionary<int, int> { { 1, 150 } },
        });
        Assert.Equal(150, view.Scores[1]);

        view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Question, Number = 1, Total = 8, QuestionId = 3, Seconds = 15 });
        Assert.Empty(view.Scores);
        _ = view.ApplyPacket(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Scoreboard, Running = true });
        Assert.Empty(view.Scores);
    }

    [Fact]
    public void Engine_StopAndNotice_Behaviour()
    {
        var engine = new ChatActivityHostEngine(9UL);
        ChatActivityHostResult idleNext = engine.OnChat(1, "/quiz next");
        Assert.True(ChatActivityProtocol.TryDecode(idleNext.Outbound[0], out ChatActivityPacket? idleNotice));
        Assert.Equal(ChatActivityProtocol.NoticeIdle, idleNotice!.NoticeCode);

        ChatActivityHostResult idleStop = engine.OnChat(1, "/quiz stop");
        Assert.Equal(ChatActivityProtocol.NoticeIdle, DecodeNotice(idleStop.Outbound[0]));

        _ = engine.OnChat(1, "/quiz");
        ChatActivityHostResult stop = engine.OnChat(1, "/quiz stop");
        Assert.True(ChatActivityProtocol.TryDecode(stop.Outbound[0], out ChatActivityPacket? finished));
        Assert.Equal(ChatActivityProtocolKind.Finished, finished!.Kind);
        Assert.True(finished.Aborted);
        Assert.Equal(ActivityPhase.Finished, engine.Phase);

        ChatActivityHostResult score = engine.OnChat(2, "/score");
        Assert.True(ChatActivityProtocol.TryDecode(score.Outbound[0], out ChatActivityPacket? board));
        Assert.Equal(ChatActivityProtocolKind.Scoreboard, board!.Kind);
        Assert.False(board.Running);
    }

    [Fact]
    public void Engine_DiceAndCoin_AreDeterministicAndBounded()
    {
        var a = new ChatActivityHostEngine(0xABCDEFUL);
        var b = new ChatActivityHostEngine(0xABCDEFUL);
        var commands = new[] { "/dice", "/dice 2d6", "/dice 3d20", "/coin", "/dice 10d1000", "/coin", "/dice 1d2" };
        for (int i = 0; i < commands.Length; i++)
        {
            ChatActivityHostResult ra = a.OnChat(2, commands[i]);
            ChatActivityHostResult rb = b.OnChat(2, commands[i]);
            Assert.True(ra.Consumed);
            Assert.Single(ra.Outbound);
            Assert.Equal(rb.Outbound[0], ra.Outbound[0]);
            Assert.True(ChatActivityProtocol.TryDecode(ra.Outbound[0], out ChatActivityPacket? packet));
            Assert.NotNull(packet);
            if (packet!.Kind == ChatActivityProtocolKind.Dice)
            {
                Assert.Equal(2, packet.PlayerId);
                Assert.Equal(packet.DiceCount, packet.DiceRolls.Count);
                foreach (int roll in packet.DiceRolls)
                {
                    Assert.InRange(roll, 1, packet.DiceSides);
                }
            }
            else
            {
                Assert.Equal(ChatActivityProtocolKind.Coin, packet.Kind);
                Assert.Equal(2, packet.PlayerId);
            }
        }

        ChatActivityHostResult help = a.OnChat(1, "/dice 0d6");
        Assert.Equal(ChatActivityProtocol.NoticeDiceHelp, DecodeNotice(help.Outbound[0]));

        var differentSeed = new ChatActivityHostEngine(0xABCDEEUL);
        Assert.NotEqual(
            string.Join('|', RunFunSequence(a)),
            string.Join('|', RunFunSequence(differentSeed)));
    }

    [Fact]
    public void Engine_IgnoresProtocolAndOrdinaryChat()
    {
        var engine = new ChatActivityHostEngine(3UL);
        ChatActivityHostResult protocol = engine.OnChat(1, ChatActivityProtocol.EncodeQuestion(1, 8, 0, 15));
        Assert.False(protocol.Consumed);
        Assert.Empty(protocol.Outbound);

        ChatActivityHostResult chat = engine.OnChat(2, "привет экипажу");
        Assert.False(chat.Consumed);
        Assert.Empty(chat.Outbound);

        ChatActivityHostResult bareDigitOutsideQuiz = engine.OnChat(2, "2");
        Assert.False(bareDigitOutsideQuiz.Consumed);

        ChatActivityHostResult slashAnswerOutsideQuiz = engine.OnChat(2, "/2");
        Assert.True(slashAnswerOutsideQuiz.Consumed);
        Assert.Empty(slashAnswerOutsideQuiz.Outbound);
    }

    // ------------------------------------------------------------------ Представление и тексты

    [Fact]
    public void View_AppliesSequenceAndIgnoresStalePackets()
    {
        var view = new ChatActivityView();
        view.SetRoster(new[]
        {
            new KeyValuePair<int, string>(1, "Хост"),
            new KeyValuePair<int, string>(2, "Напарник"),
        });
        view.RegisterName(2, "Напарник");

        ActivityFeedLine? questionLine = view.Apply(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Question,
            Number = 1,
            Total = 8,
            QuestionId = 0,
            Seconds = 15,
        });
        Assert.NotNull(questionLine);
        Assert.Equal(ActivityFeedKind.Question, questionLine!.Kind);
        Assert.Contains("1/8", questionLine.Text);
        Assert.Equal(ActivityPhase.Question, view.Phase);
        Assert.Equal(15.0, view.TimeRemaining);

        ActivityFeedLine? ack = view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.AnswerAck, Number = 1, PlayerId = 2 });
        Assert.NotNull(ack);
        Assert.Contains("Напарник", ack!.Text);
        Assert.Single(view.AnsweredPlayerIds);
        Assert.Equal(2, view.AnsweredPlayerIds[0]);
        Assert.Null(view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.AnswerAck, Number = 1, PlayerId = 2 }));
        Assert.Null(view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.AnswerAck, Number = 2, PlayerId = 1 }));

        Assert.Null(view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Reveal, Number = 2, CorrectIndex = 0 }));
        ActivityFeedLine? reveal = view.Apply(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Reveal,
            Number = 1,
            CorrectIndex = 1,
            Scores = new Dictionary<int, int> { { 2, 150 } },
        });
        Assert.NotNull(reveal);
        Assert.Contains(QuizCatalog.All[0].Choices[1], reveal!.Text);
        Assert.Equal(ActivityPhase.Reveal, view.Phase);
        Assert.Equal(1, view.CorrectIndex);
        Assert.Equal(150, view.Scores[2]);

        view.Tick(ChatActivityRules.RevealSeconds + 0.5);
        Assert.Equal(0.0, view.TimeRemaining);
        Assert.Equal(ActivityPhase.Reveal, view.Phase);

        view.Apply(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Question,
            Number = 2,
            Total = 8,
            QuestionId = 1,
            Seconds = 15,
        });
        Assert.Empty(view.AnsweredPlayerIds);
        Assert.Equal(-1, view.CorrectIndex);

        IReadOnlyList<ActivityFeedLine> finishedLines = view.ApplyPacket(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Finished,
            Aborted = false,
            Scores = new Dictionary<int, int> { { 2, 150 } },
        });
        Assert.Equal(2, finishedLines.Count);
        Assert.Equal(ActivityFeedKind.Finished, finishedLines[0].Kind);
        Assert.Contains("Победитель: Напарник (150)", finishedLines[0].Text);
        Assert.Contains("Хост (0)", finishedLines[1].Text);
        Assert.Contains("Грех против логистики", finishedLines[1].Text);
        Assert.Equal(ActivityPhase.Finished, view.Phase);
        Assert.Null(view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Reveal, Number = 2, CorrectIndex = 0 }));

        view.Tick(ChatActivityRules.ResultsSeconds + 0.1);
        Assert.Equal(ActivityPhase.Idle, view.Phase);
        Assert.Equal("Напарник", view.ResolveName(2));
        Assert.Null(view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Finished, Aborted = false }));
    }

    [Fact]
    public void View_FormatsFunAndNoticesAndScoreboard()
    {
        var view = new ChatActivityView();
        view.SetRoster(new[] { new KeyValuePair<int, string>(1, "Хост"), new KeyValuePair<int, string>(2, "Боб") });

        ActivityFeedLine? dice = view.Apply(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Dice,
            PlayerId = 2,
            DiceCount = 2,
            DiceSides = 6,
            DiceRolls = new[] { 3, 4 },
        });
        Assert.Equal("Боб бросает 2d6: 3 + 4 = 7", dice!.Text);
        Assert.Equal(ActivityFeedKind.Fun, dice.Kind);

        ActivityFeedLine? coin = view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Coin, PlayerId = 1, Heads = true });
        Assert.Equal("Хост подбрасывает монету: Орёл Архитектора", coin!.Text);
        ActivityFeedLine? tails = view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Coin, PlayerId = 1, Heads = false });
        Assert.Contains("Решка Каскадёра", tails!.Text);

        ActivityFeedLine? emptyBoard = view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Scoreboard, Running = false });
        Assert.Equal("Счёт пуст — сыграйте /quiz.", emptyBoard!.Text);

        ActivityFeedLine? board = view.Apply(new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Scoreboard,
            Running = true,
            Scores = new Dictionary<int, int> { { 2, 150 }, { 1, 0 } },
        });
        Assert.Contains("Счёт: Боб 150", board!.Text);
        Assert.Contains("Хост 0", board.Text);

        foreach (string code in new[]
        {
            ChatActivityProtocol.NoticeRunning,
            ChatActivityProtocol.NoticeIdle,
            ChatActivityProtocol.NoticeHostOnly,
            ChatActivityProtocol.NoticeDiceHelp,
            "unknown",
        })
        {
            ActivityFeedLine? notice = view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Notice, NoticeCode = code });
            Assert.NotNull(notice);
            Assert.Equal(ActivityFeedKind.Notice, notice!.Kind);
            Assert.NotEmpty(notice.Text);
        }

        // Неизвестный пакет игнорируется.
        Assert.Null(view.Apply(new ChatActivityPacket { Kind = ChatActivityProtocolKind.Unknown }));
    }

    [Fact]
    public void Text_FinalFeed_CoversWinnerTieSoloAbortedAndZero()
    {
        IReadOnlyList<ActivityScoreEntry> winner = new[]
        {
            new ActivityScoreEntry(1, "Иван", 250),
            new ActivityScoreEntry(2, "Пётр", 100),
            new ActivityScoreEntry(3, "Аня", 0),
        };
        string winText = ChatActivityText.FormatFinalFeed(false, winner);
        Assert.Contains("Победитель: Иван (250)", winText);
        Assert.Contains("Аня (0)", winText);
        Assert.Contains("Грех против логистики", winText);

        IReadOnlyList<ActivityScoreEntry> tie = new[]
        {
            new ActivityScoreEntry(1, "Иван", 200),
            new ActivityScoreEntry(2, "Пётр", 200),
        };
        string tieText = ChatActivityText.FormatFinalFeed(false, tie);
        Assert.Contains("Ничья: Иван, Пётр (200)", tieText);

        IReadOnlyList<ActivityScoreEntry> solo = new[] { new ActivityScoreEntry(1, "Иван", 300) };
        string soloText = ChatActivityText.FormatFinalFeed(false, solo);
        Assert.Contains("Победитель: Иван (300)", soloText);
        Assert.Contains("Остальные не явились", soloText);

        string abortedText = ChatActivityText.FormatFinalFeed(true, winner);
        Assert.StartsWith("Викторина остановлена.", abortedText, StringComparison.Ordinal);

        string zeroText = ChatActivityText.FormatFinalFeed(false, new[]
        {
            new ActivityScoreEntry(1, "Иван", 0),
            new ActivityScoreEntry(2, "Пётр", 0),
        });
        Assert.Contains("Никто не набрал очков", zeroText);

        string emptyText = ChatActivityText.FormatFinalFeed(false, Array.Empty<ActivityScoreEntry>());
        Assert.Contains("Никто не успел ответить", emptyText);

        string soloZero = ChatActivityText.FormatFinalFeed(false, new[] { new ActivityScoreEntry(1, "Иван", 0) });
        Assert.Contains("0 очков", soloZero);
    }

    [Fact]
    public void Scoreboard_RanksByPointsThenPlayerIdAndIncludesRosterZeros()
    {
        var scores = new Dictionary<int, int> { { 3, 100 }, { 1, 100 }, { 2, 50 } };
        var roster = new[] { 1, 2, 3, 4 };
        IReadOnlyList<ActivityScoreEntry> ranked = ActivityScoreboard.Rank(scores, roster, id => id == 4 ? "  " : "P" + id.ToString(CultureInfo.InvariantCulture));

        Assert.Equal(4, ranked.Count);
        Assert.Equal(1, ranked[0].PlayerId);
        Assert.Equal(3, ranked[1].PlayerId);
        Assert.Equal(2, ranked[2].PlayerId);
        Assert.Equal(4, ranked[3].PlayerId);
        Assert.Equal(0, ranked[3].Points);
        Assert.Equal("Игрок 4", ranked[3].Name);
    }

    [Fact]
    public void Text_NumberFormatting_IsCultureIndependent()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("Иван бросает 2d6: 3 + 4 = 7", ChatActivityText.FormatDiceLine("Иван", 2, 6, new[] { 3, 4 }));
            Assert.Equal(2, ChatActivityText.CeilSeconds(1.01));
            Assert.Equal(0, ChatActivityText.CeilSeconds(-3.0));
            Assert.Equal("ВИКТОРИНА: вопрос 1/8 — 15 с на ответ (/1–/4)", ChatActivityText.FormatQuestionFeed(1, 8, 15));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Rules_HaveExpectedTimingsAndPoints()
    {
        Assert.Equal(15.0, ChatActivityRules.QuestionSeconds);
        Assert.Equal(5.0, ChatActivityRules.SpeedBonusWindowSeconds);
        Assert.Equal(4.0, ChatActivityRules.RevealSeconds);
        Assert.Equal(12.0, ChatActivityRules.ResultsSeconds);
        Assert.Equal(100, ChatActivityRules.CorrectPoints);
        Assert.Equal(50, ChatActivityRules.SpeedBonusPoints);
        Assert.Equal(8, QuizCatalog.DefaultQuestionCount);
    }

    // ------------------------------------------------------------------ Вспомогательные методы

    private static string[] Ids(IReadOnlyList<QuizQuestion> deck)
    {
        var ids = new string[deck.Count];
        for (int i = 0; i < deck.Count; i++)
        {
            ids[i] = deck[i].Id;
        }

        return ids;
    }

    private static string DecodeNotice(string protocolMessage)
    {
        Assert.True(ChatActivityProtocol.TryDecode(protocolMessage, out ChatActivityPacket? packet));
        Assert.Equal(ChatActivityProtocolKind.Notice, packet!.Kind);
        return packet.NoticeCode;
    }

    private static void Tick(ChatActivityHostEngine engine, double seconds, ChatActivityView hostView, ChatActivityView clientView)
    {
        IReadOnlyList<string> outbound = engine.Tick(seconds);
        for (int i = 0; i < outbound.Count; i++)
        {
            Deliver(outbound[i], hostView, clientView);
        }
    }

    private static void Deliver(string protocolMessage, params ChatActivityView[] views)
    {
        Assert.True(ChatActivityProtocol.TryDecode(protocolMessage, out ChatActivityPacket? packet));
        foreach (ChatActivityView view in views)
        {
            view.Apply(packet!);
        }
    }

    private static string[] RunFunSequence(ChatActivityHostEngine engine)
    {
        var result = new List<string>();
        string[] commands = { "/dice 5d100", "/coin", "/dice 3d20", "/coin", "/coin", "/dice" };
        for (int i = 0; i < commands.Length; i++)
        {
            result.AddRange(engine.OnChat(2, commands[i]).Outbound);
        }

        return result.ToArray();
    }
}
