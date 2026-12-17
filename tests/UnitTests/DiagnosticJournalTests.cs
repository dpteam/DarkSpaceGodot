using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DarkSpace.Core.Diagnostics;
using DarkSpace.Core.Utils.Logging;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты ядра диагностического журнала: кольцевой буфер, лимиты, фильтры, поиск,
/// координаты, маскирование и адаптер <see cref="Log"/>.
/// </summary>
public sealed class DiagnosticJournalTests
{
    private static DiagnosticJournal CreateJournal(int capacity = 64, double time = 5.0)
        => new(capacity, () => time);

    [Fact]
    public void Capacity_ClampsToSupportedRange()
    {
        Assert.Equal(DiagnosticJournal.MinCapacity, new DiagnosticJournal(1).Capacity);
        Assert.Equal(DiagnosticJournal.MaxCapacity, new DiagnosticJournal(99999).Capacity);
        Assert.Equal(600, new DiagnosticJournal().Capacity);
    }

    [Fact]
    public void RingBuffer_KeepsNewestAndCountsDropped()
    {
        var journal = CreateJournal(capacity: 32);
        for (int i = 0; i < 40; i++)
        {
            journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "запись " + i);
        }

        Assert.Equal(32, journal.Count);
        Assert.Equal(8, journal.DroppedCount);
        Assert.Equal(40, journal.TotalAppended);
        IReadOnlyList<DiagnosticEntry> snapshot = journal.Snapshot();
        Assert.Equal("запись 8", snapshot[0].Message);
        Assert.Equal("запись 39", snapshot[^1].Message);
        Assert.Equal(40, snapshot[^1].Sequence);
    }

    [Fact]
    public void Append_UsesInjectedClockAndCoordinates()
    {
        var journal = new DiagnosticJournal(64, () => 12.5)
        {
            CurrentCoordinates = new DiagnosticCoordinates("2", "7", "Сол", "Земля"),
        };

        DiagnosticEntry entry = journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "старт");

        Assert.Equal(12.5, entry.TimeSeconds, 3);
        Assert.Equal("Сол", entry.Coordinates.System);
        Assert.Equal(1, entry.Sequence);
    }

    [Fact]
    public void Append_ExplicitTimeWinsAndInvalidTimeClampsToZero()
    {
        var journal = CreateJournal(time: 99.0);
        DiagnosticEntry explicitTime = journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, "явное", timeSeconds: 3.25);
        DiagnosticEntry negative = journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, "минус", timeSeconds: -4.0);
        DiagnosticEntry nan = journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, "nan", timeSeconds: double.NaN);

        Assert.Equal(3.25, explicitTime.TimeSeconds, 3);
        Assert.Equal(0.0, negative.TimeSeconds, 3);
        Assert.Equal(0.0, nan.TimeSeconds, 3);
    }

    [Fact]
    public void Append_MasksPrivatePathsTokensAndControlChars()
    {
        var journal = CreateJournal();
        DiagnosticEntry entry = journal.Append(
            DiagnosticCategory.Save,
            DiagnosticLevel.Warning,
            "C:\\Users\\Alice\\saves\\slot1.dat token=abc123\nвторая строка",
            context: new[]
            {
                new KeyValuePair<string, string>("room code", "XYZ-42"),
            });

        Assert.DoesNotContain("Alice", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", entry.Message, StringComparison.Ordinal);
        Assert.Contains(DiagnosticMasking.HiddenValue, entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', entry.Message);
        Assert.DoesNotContain("XYZ-42", entry.Context[0].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Append_EmptyMessageBecomesPlaceholderAndNullThrows()
    {
        var journal = CreateJournal();
        DiagnosticEntry entry = journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, "   \n  ");

        Assert.Equal("(пусто)", entry.Message);
        Assert.Throws<ArgumentNullException>(() => journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, null!));
    }

    [Fact]
    public void Query_ReturnsNewestFirst()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "первая");
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "вторая");

        IReadOnlyList<DiagnosticEntry> result = journal.Query();

        Assert.Equal(2, result.Count);
        Assert.Equal("вторая", result[0].Message);
        Assert.Equal("первая", result[1].Message);
    }

    [Fact]
    public void Query_FiltersByCategory()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "игра");
        journal.Append(DiagnosticCategory.Save, DiagnosticLevel.Info, "сейв");
        journal.Append(DiagnosticCategory.Network, DiagnosticLevel.Info, "сеть");

        IReadOnlyList<DiagnosticEntry> result = journal.Query(new DiagnosticQuery
        {
            Category = DiagnosticCategory.Save,
        });

        Assert.Single(result);
        Assert.Equal("сейв", result[0].Message);
    }

    [Fact]
    public void Query_FiltersByMinimumLevel()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "info");
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Warning, "warn");
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Error, "err");

        IReadOnlyList<DiagnosticEntry> result = journal.Query(new DiagnosticQuery
        {
            MinLevel = DiagnosticLevel.Warning,
        });

        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, entry => entry.Level == DiagnosticLevel.Info);
    }

    [Fact]
    public void Query_SearchIsCaseInsensitiveAndCoversMessage()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "Стыковка со Станцией");
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "полёт");

        IReadOnlyList<DiagnosticEntry> result = journal.Query(new DiagnosticQuery
        {
            Search = "стыковка",
        });

        Assert.Single(result);
    }

    [Fact]
    public void Query_SearchCoversCoordinatesContextAndException()
    {
        var journal = CreateJournal();
        journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "переход",
            new DiagnosticCoordinates("4", "9", "Вега", "Луна"),
            new[] { new KeyValuePair<string, string>("слот", "quick") });
        journal.Append(
            DiagnosticCategory.Error,
            DiagnosticLevel.Error,
            "сбой",
            exception: "NullReferenceException в SaveManager");

        Assert.Single(journal.Query(new DiagnosticQuery { Search = "вега" }));
        Assert.Single(journal.Query(new DiagnosticQuery { Search = "quick" }));
        Assert.Single(journal.Query(new DiagnosticQuery { Search = "savemanager" }));
    }

    [Fact]
    public void Query_LimitAndZeroMeansAll()
    {
        var journal = CreateJournal();
        for (int i = 0; i < 10; i++)
        {
            journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "запись " + i);
        }

        Assert.Equal(3, journal.Query(new DiagnosticQuery { Limit = 3 }).Count);
        Assert.Equal(10, journal.Query(new DiagnosticQuery { Limit = 0 }).Count);
        Assert.Equal(10, journal.Query(new DiagnosticQuery { Limit = -5 }).Count);
    }

    [Fact]
    public void Counts_ByLevelAndCategory()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Save, DiagnosticLevel.Info, "a");
        journal.Append(DiagnosticCategory.Save, DiagnosticLevel.Warning, "b");
        journal.Append(DiagnosticCategory.Network, DiagnosticLevel.Error, "c");

        Assert.Equal(1, journal.CountOf(DiagnosticLevel.Info));
        Assert.Equal(1, journal.CountOf(DiagnosticLevel.Warning));
        Assert.Equal(1, journal.CountOf(DiagnosticLevel.Error));
        Assert.Equal(2, journal.CountOf(DiagnosticCategory.Save));
        Assert.Equal(1, journal.CountOf(DiagnosticCategory.Network));
    }

    [Fact]
    public void Clear_ResetsBufferAndCountersButSequenceKeepsGrowing()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "a");
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "b");
        journal.Clear();

        DiagnosticEntry next = journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, "c");

        Assert.Equal(1, journal.Count);
        Assert.Equal(0, journal.DroppedCount);
        Assert.Equal(1, journal.TotalAppended);
        Assert.Equal(3, next.Sequence);
    }

    [Fact]
    public void Restore_ClampsOldEntriesAndPreservesOrder()
    {
        var journal = CreateJournal(capacity: 32);
        var entries = new List<DiagnosticEntry>();
        for (int i = 1; i <= 35; i++)
        {
            entries.Add(new DiagnosticEntry
            {
                Sequence = i,
                TimeSeconds = i,
                Category = DiagnosticCategory.Game,
                Level = DiagnosticLevel.Info,
                Message = "импорт " + i,
            });
        }

        journal.Restore(entries, droppedCount: 4);

        Assert.Equal(32, journal.Count);
        Assert.Equal(7, journal.DroppedCount);
        IReadOnlyList<DiagnosticEntry> snapshot = journal.Snapshot();
        Assert.Equal("импорт 4", snapshot[0].Message);
        Assert.Equal("импорт 35", snapshot[^1].Message);
        Assert.Equal(36, journal.Append(
            DiagnosticCategory.Game, DiagnosticLevel.Info, "после").Sequence);
    }

    [Fact]
    public void ParallelAppends_KeepUniqueSequencesAndAllEntries()
    {
        var journal = CreateJournal(capacity: 1024, time: 1.0);

        Parallel.For(0, 400, i =>
        {
            journal.Append(
                DiagnosticCategory.Game,
                DiagnosticLevel.Info,
                "параллельно " + i);
        });

        IReadOnlyList<DiagnosticEntry> snapshot = journal.Snapshot();
        Assert.Equal(400, snapshot.Count);
        Assert.Equal(400, snapshot.Select(entry => entry.Sequence).Distinct().Count());
    }

    [Fact]
    public void LogSink_SkipsDebugAndWritesInfoWarningError()
    {
        var journal = CreateJournal();
        var sink = new DiagnosticLogSink(journal);

        sink.Write(LogLevel.Debug, "Подсистема", "подробность");
        sink.Write(LogLevel.Info, "SystemFlightView", "полёт");
        sink.Write(LogLevel.Warning, "NetSession", "потеря пакета");
        sink.Write(LogLevel.Error, "SaveManager", "не удалось записать");

        Assert.Equal(3, journal.Count);
        Assert.Equal(1, journal.CountOf(DiagnosticLevel.Error));
        Assert.Equal(1, journal.CountOf(DiagnosticLevel.Warning));
        Assert.Equal(2, journal.CountOf(DiagnosticCategory.Network)
            + journal.CountOf(DiagnosticCategory.Game));
    }

    [Theory]
    [InlineData("SaveManager", "запись", DiagnosticCategory.Save)]
    [InlineData("SystemFlightView", "быстрое сохранение (F5)", DiagnosticCategory.Save)]
    [InlineData("NetSession", "дисконнект клиента", DiagnosticCategory.Network)]
    [InlineData("FlightQuality", "профиль качества", DiagnosticCategory.Render)]
    [InlineData("SkyEvents", "событие на небе", DiagnosticCategory.Events)]
    [InlineData("SystemFlightView", "обычный кадр", DiagnosticCategory.Game)]
    public void LogMapper_MapsSourceAndMessage(
        string source,
        string message,
        DiagnosticCategory expected)
    {
        Assert.Equal(expected, DiagnosticLogMapper.CategoryFor(source, message, LogLevel.Info));
    }

    [Fact]
    public void LogMapper_ErrorLevelAlwaysGoesToErrorCategory()
    {
        Assert.Equal(
            DiagnosticCategory.Error,
            DiagnosticLogMapper.CategoryFor("SaveManager", "сохранение", LogLevel.Error));
        Assert.Equal(DiagnosticLevel.Error, DiagnosticLogMapper.LevelFor(LogLevel.Error));
        Assert.Equal(DiagnosticLevel.Warning, DiagnosticLogMapper.LevelFor(LogLevel.Warning));
        Assert.Equal(DiagnosticLevel.Info, DiagnosticLogMapper.LevelFor(LogLevel.Debug));
    }
}