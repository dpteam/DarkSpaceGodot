using System;
using System.Collections.Generic;
using DarkSpace.Core.Companion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты планировщика чата «Фаната Архитектора»: детерминизм, интервалы 18–45 с, минимальный
/// зазор 8 с, очередь, затухание, заморозка при active=false, очистка ручных реплик.
/// </summary>
public sealed class CompanionChatSchedulerTests
{
    private const double Eps = 1e-3;

    [Fact]
    public void SameSeed_ProducesSameLineSequenceAndTimings()
    {
        var a = new FanCompanionChatScheduler(0x51A7UL);
        var b = new FanCompanionChatScheduler(0x51A7UL);
        List<(double Time, string Line)> linesA = Collect(a, 220.0, 0.25);
        List<(double Time, string Line)> linesB = Collect(b, 220.0, 0.25);

        Assert.True(linesA.Count >= 5, $"Слишком мало автореплик за 220 с: {linesA.Count}.");
        Assert.Equal(linesA.Count, linesB.Count);
        for (int i = 0; i < linesA.Count; i++)
        {
            Assert.Equal(linesA[i].Time, linesB[i].Time, 9);
            Assert.Equal(linesA[i].Line, linesB[i].Line);
            AssertLine(linesA[i].Line);
        }

        Assert.Equal(linesA.Count, a.LinesShownCount);
        Assert.Equal(220.0, a.Now, 6);
    }

    [Fact]
    public void AutoChatter_RespectsFirstDelayAndIntervalBounds()
    {
        var chat = new FanCompanionChatScheduler(0x777UL);
        List<(double Time, string Line)> lines = Collect(chat, 320.0, 0.25);
        Assert.True(lines.Count >= 6);

        Assert.InRange(lines[0].Time, FanCompanionChatScheduler.FirstDelayMin - Eps, FanCompanionChatScheduler.FirstDelayMax + 0.25 + Eps);
        for (int i = 1; i < lines.Count; i++)
        {
            double gap = lines[i].Time - lines[i - 1].Time;
            Assert.True(gap >= FanCompanionChatScheduler.MinGapSeconds - Eps, $"Зазор {gap} меньше 8 с.");
            Assert.InRange(gap, FanCompanionChatScheduler.MinChatterInterval - Eps, FanCompanionChatScheduler.MaxChatterInterval + 0.25 + Eps);
        }
    }

    [Fact]
    public void InactivePump_FreezesEverything_AndEmitsNothing()
    {
        var chat = new FanCompanionChatScheduler(99UL);
        List<(double Time, string Line)> lines = Collect(chat, 30.0, 0.5, active: false);
        Assert.Empty(lines);
        Assert.Equal(0.0, chat.Now, 9);
        Assert.Equal(0, chat.LinesShownCount);
        Assert.False(chat.IsLineVisible);

        chat.Pump(20.0, true);
        Assert.Equal(20.0, chat.Now, 9);
        Assert.Equal(1, chat.LinesShownCount);
        Assert.True(chat.IsLineVisible);
        Assert.Equal(1.0, chat.CurrentLineAlpha, 9);

        double age = chat.CurrentLineAge;
        string line = chat.CurrentLine;
        chat.Pump(3.0, false);
        Assert.Equal(20.0, chat.Now, 9);
        Assert.Equal(0.0, chat.CurrentLineAge, 9);
        Assert.Equal(1, chat.LinesShownCount);
        Assert.Equal(line, chat.CurrentLine);

        chat.Pump(3.0, true);
        Assert.Equal(23.0, chat.Now, 9);
        Assert.Equal(0.0 + age + 3.0, chat.CurrentLineAge, 9);
        Assert.Equal(1, chat.LinesShownCount);
    }

    [Fact]
    public void Notify_EmitsImmediately_ThenEnforcesMinGap()
    {
        var chat = new FanCompanionChatScheduler(7UL);
        chat.Pump(0.0, true);
        var emitted = new List<(double Time, string Line)>();
        chat.LineEmitted += line => emitted.Add((chat.Now, line));

        chat.Notify("fuel_low");
        Assert.Single(emitted);
        Assert.Equal(0.0, emitted[0].Time, 9);
        Assert.Equal(0, chat.QueuedCount);
        AssertLine(emitted[0].Line);
        Assert.Equal(MarkovTextGenerator.ReactToAt("fuel_low", 7UL, 0), emitted[0].Line);

        chat.Notify("join");
        Assert.Single(emitted);
        Assert.Equal(1, chat.QueuedCount);

        chat.Pump(4.0, true);
        Assert.Single(emitted);
        Assert.Equal(1, chat.QueuedCount);
        Assert.Equal(4.0, chat.CurrentLineAge, 9);

        chat.Pump(3.9, true);
        Assert.Single(emitted);
        Assert.Equal(1, chat.QueuedCount);

        chat.Pump(0.2, true);
        Assert.Equal(2, emitted.Count);
        Assert.True(emitted[1].Time - emitted[0].Time >= FanCompanionChatScheduler.MinGapSeconds - Eps);
        Assert.Equal(0, chat.QueuedCount);
        Assert.Equal(emitted[1].Line, chat.CurrentLine);
        AssertLine(emitted[1].Line);
    }

    [Fact]
    public void Queue_IsCapped_AndDrainsOneLinePerGap()
    {
        var chat = new FanCompanionChatScheduler(31337UL);
        chat.Pump(0.0, true);
        var emitted = new List<(double Time, string Line)>();
        chat.LineEmitted += line => emitted.Add((chat.Now, line));

        chat.Notify("found");
        Assert.Single(emitted);
        chat.Notify("join");
        chat.Notify("follow");
        chat.Notify("combat");
        chat.Notify("quiz");
        Assert.Equal(FanCompanionChatScheduler.MaxQueue, chat.QueuedCount);

        int maxQueueSeen = chat.QueuedCount;
        for (int i = 0; i < 400; i++)
        {
            chat.Pump(0.25, true);
            maxQueueSeen = Math.Max(maxQueueSeen, chat.QueuedCount);
            Assert.True(chat.QueuedCount <= FanCompanionChatScheduler.MaxQueue);
        }

        Assert.True(maxQueueSeen <= FanCompanionChatScheduler.MaxQueue);
        Assert.True(emitted.Count >= 4, $"Ожидалось минимум 4 реплики (1 сразу + 3 из очереди), получено {emitted.Count}.");
        for (int i = 1; i < emitted.Count; i++)
        {
            Assert.True(emitted[i].Time - emitted[i - 1].Time >= FanCompanionChatScheduler.MinGapSeconds - Eps);
        }

        foreach ((double _, string line) in emitted)
        {
            AssertLine(line);
        }
    }

    [Fact]
    public void OnLine_CleansInput_IgnoresEmptyAndBanned_AndTruncatesLong()
    {
        var chat = new FanCompanionChatScheduler(11UL);
        chat.Pump(0.0, true);
        var emitted = new List<(double Time, string Line)>();
        chat.LineEmitted += line => emitted.Add((chat.Now, line));

        chat.OnLine("  Привет,\t капитан!  ");
        Assert.Single(emitted);
        Assert.Equal("Привет, капитан!", emitted[0].Line);

        string bad = "это " + "б" + "лядь" + " слово";
        chat.OnLine(null!);
        chat.OnLine(string.Empty);
        chat.OnLine("   \r\n\t ");
        chat.OnLine(bad);
        Assert.Single(emitted);
        Assert.Equal(0, chat.QueuedCount);

        // Пока действует зазор 8 с — ручная реплика ждёт в очереди.
        chat.OnLine("капитан, вторая реплика!");
        Assert.Single(emitted);
        Assert.Equal(1, chat.QueuedCount);
        chat.Pump(8.0, true);
        Assert.Equal(2, emitted.Count);
        Assert.Equal("капитан, вторая реплика!", emitted[1].Line);

        chat.Pump(8.0, true);
        string longText = string.Join(' ', System.Linq.Enumerable.Repeat("капитан", 60));
        chat.OnLine(longText);
        Assert.Equal(3, emitted.Count);
        Assert.InRange(emitted[2].Line.Length, MarkovTextGenerator.MinLineLength, MarkovTextGenerator.MaxLineLength);
        Assert.EndsWith("…", emitted[2].Line, StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentLine_FadesInLastTwoSeconds_AndExpiresAfterEight()
    {
        var chat = new FanCompanionChatScheduler(5UL);
        chat.Pump(0.0, true);
        chat.OnLine("капитан, это тестовая реплика фаната!");
        Assert.True(chat.IsLineVisible);
        Assert.Equal(1.0, chat.CurrentLineAlpha, 9);
        Assert.Equal(0.0, chat.CurrentLineAge, 9);

        chat.Pump(5.9, true);
        Assert.Equal(1.0, chat.CurrentLineAlpha, 9);

        chat.Pump(0.3, true);
        Assert.True(chat.IsLineVisible);
        Assert.InRange(chat.CurrentLineAge, 6.2 - 1e-6, 6.2 + 1e-6);
        Assert.InRange(chat.CurrentLineAlpha, 0.85, 0.95);

        chat.Pump(1.0, true);
        Assert.True(chat.IsLineVisible);
        Assert.InRange(chat.CurrentLineAlpha, 0.35, 0.45);

        chat.Pump(1.0, true);
        Assert.False(chat.IsLineVisible);
        Assert.Equal(0.0, chat.CurrentLineAlpha, 9);
        Assert.Equal(string.Empty, chat.CurrentLine);
        Assert.Equal(1, chat.LinesShownCount);
    }

    [Fact]
    public void HeavyNotify_NeverSpams_FasterThanMinGap()
    {
        var chat = new FanCompanionChatScheduler(123UL);
        var emitted = new List<(double Time, string Line)>();
        chat.LineEmitted += line => emitted.Add((chat.Now, line));
        string[] tags = { "found", "join", "follow", "combat", "fuel_low", "supercruise", "cascade", "landing", "docked", "quiz", "random", "unknown" };

        int maxQueueSeen = 0;
        for (int step = 0; step < 1500; step++)
        {
            chat.Pump(0.1, true);
            if (step % 10 == 0)
            {
                chat.Notify(tags[(step / 10) % tags.Length]);
            }

            maxQueueSeen = Math.Max(maxQueueSeen, chat.QueuedCount);
            Assert.True(chat.QueuedCount <= FanCompanionChatScheduler.MaxQueue);
        }

        Assert.True(maxQueueSeen <= FanCompanionChatScheduler.MaxQueue);
        Assert.True(emitted.Count >= 8, $"Слишком мало реплик: {emitted.Count}.");
        Assert.True(emitted.Count <= 19, $"Слишком много реплик за 150 с: {emitted.Count}.");
        for (int i = 1; i < emitted.Count; i++)
        {
            double gap = emitted[i].Time - emitted[i - 1].Time;
            Assert.True(gap >= FanCompanionChatScheduler.MinGapSeconds - Eps, $"Спам: зазор {gap:F3} с между репликами.");
        }

        foreach ((double _, string line) in emitted)
        {
            AssertLine(line);
        }
    }

    [Fact]
    public void Configure_ResetsState_AndMatchesFreshScheduler()
    {
        var chat = new FanCompanionChatScheduler(5UL);
        chat.Pump(0.0, true);
        chat.Notify("found");
        _ = Collect(chat, 80.0, 0.25);
        chat.Notify("follow");
        Assert.True(chat.LinesShownCount > 0);

        chat.Configure(777UL);
        Assert.Equal(777UL, chat.Seed);
        Assert.True(chat.IsConfigured);
        Assert.Equal(0.0, chat.Now, 9);
        Assert.Equal(0, chat.LinesShownCount);
        Assert.Equal(0, chat.QueuedCount);
        Assert.Equal(string.Empty, chat.CurrentLine);
        Assert.False(chat.IsLineVisible);
        Assert.InRange(chat.NextChatterAt, FanCompanionChatScheduler.FirstDelayMin - Eps, FanCompanionChatScheduler.FirstDelayMax + Eps);

        List<(double Time, string Line)> reconfigured = Collect(chat, 140.0, 0.25);
        var fresh = new FanCompanionChatScheduler(777UL);
        List<(double Time, string Line)> expected = Collect(fresh, 140.0, 0.25);
        Assert.Equal(expected.Count, reconfigured.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Time, reconfigured[i].Time, 9);
            Assert.Equal(expected[i].Line, reconfigured[i].Line);
        }
    }

    [Fact]
    public void InvalidDelta_AndUnknownTag_AreSafeAndDeterministic()
    {
        var chat = new FanCompanionChatScheduler(321UL);
        chat.Pump(double.NaN, true);
        chat.Pump(-5.0, true);
        chat.Pump(double.PositiveInfinity, true);
        chat.Pump(double.NegativeInfinity, true);
        Assert.Equal(0.0, chat.Now, 9);
        Assert.Equal(0, chat.LinesShownCount);

        string? unknownLine = null;
        chat.LineEmitted += line => unknownLine = line;
        chat.Notify("??? неизвестный ???");
        Assert.NotNull(unknownLine);
        Assert.Equal(MarkovTextGenerator.ReactToAt("random", 321UL, 0), unknownLine);
        AssertLine(unknownLine!);

        var expected = new FanCompanionChatScheduler(321UL);
        var expectedLines = new List<string>();
        expected.LineEmitted += line => expectedLines.Add(line);
        expected.Pump(0.0, true);
        expected.Notify("random");
        Assert.Single(expectedLines);
        Assert.Equal(expectedLines[0], unknownLine);
    }

    [Fact]
    public void Constructor_ConfiguresDefaults_AndAcceptsCustomGenerator()
    {
        var defaultChat = new FanCompanionChatScheduler();
        Assert.True(defaultChat.IsConfigured);
        Assert.Equal(0UL, defaultChat.Seed);
        Assert.NotNull(defaultChat.Generator);

        var corpus = new MarkovCorpus(new[]
        {
            "капитан я твой самый преданный фанат",
            "капитан я твой фанат навсегда",
            "я твой фанат и это навсегда",
        });
        var generator = new MarkovTextGenerator(corpus);
        var custom = new FanCompanionChatScheduler(1UL, generator);
        Assert.Same(generator, custom.Generator);
        string? line = null;
        custom.LineEmitted += emittedLine => line = emittedLine;
        custom.Pump(0.0, true);
        custom.Notify("found");
        Assert.NotNull(line);
        Assert.Equal(new MarkovTextGenerator(corpus).ReactTo("found", 1UL), line);
        AssertLine(line!);
    }

    private static List<(double Time, string Line)> Collect(FanCompanionChatScheduler chat, double seconds, double step, bool active = true)
    {
        var events = new List<(double Time, string Line)>();
        void Handler(string line) => events.Add((chat.Now, line));
        chat.LineEmitted += Handler;
        int steps = (int)Math.Round(seconds / step);
        for (int i = 0; i < steps; i++)
        {
            chat.Pump(step, active);
        }

        chat.LineEmitted -= Handler;
        return events;
    }

    private static void AssertLine(string line)
    {
        Assert.False(string.IsNullOrWhiteSpace(line));
        Assert.InRange(line.Length, 1, MarkovTextGenerator.MaxLineLength);
        Assert.Equal(line.Trim(), line);
        Assert.DoesNotContain("  ", line, StringComparison.Ordinal);
        Assert.False(FanLineSanitizer.ContainsBannedWord(line));
        for (int i = 0; i < line.Length; i++)
        {
            Assert.False(char.IsControl(line[i]));
        }
    }
}
