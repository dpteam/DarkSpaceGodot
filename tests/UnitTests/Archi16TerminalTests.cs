using System;
using System.Linq;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты телетерминала «Архитектор-16»: загрузка, страницы, команды, цвета, лимиты и детерминизм.</summary>
public sealed class Archi16TerminalTests
{
    private const string EasterEgg = "PROSHIVKA SKACHANA IZ 4PDA";
    private const int BootTotalSteps =
        Archi16Terminal.BootHoldTicks + (Archi16Terminal.ContentRows * Archi16Terminal.BootLineTicks) + 2;

    [Fact]
    public void Boot_RevealsLinesProgressively_AndContainsEasterEgg()
    {
        var machine = new Archi16Machine();

        Assert.Equal(Archi16TerminalMode.Boot, machine.Terminal.Mode);
        Assert.Equal(
            EasterEgg,
            machine.Terminal.GetPageLine(1, 6).Trim());
        Assert.Equal((byte)0x0D, machine.Terminal.GetPageAttribute(1, 6, 1));

        Archi16Snapshot beforeFirstStep = machine.CaptureSnapshot();
        Assert.Equal(new string(' ', Archi16Machine.ScreenColumns), beforeFirstStep.ScreenLines[0]);

        machine.Step(new Archi16Inputs(1, 0, 1000, 0));
        Archi16Snapshot early = machine.CaptureSnapshot();
        Assert.Contains("BIOS", early.ScreenLines[0]);
        Assert.DoesNotContain(EasterEgg, string.Join("\n", early.ScreenLines));
        Assert.Contains("BOOT [", early.ScreenLines[Archi16Terminal.PromptRow]);
        Assert.Contains("ARCH-16", early.ScreenLines[Archi16Terminal.StatusRow]);
        Assert.Contains("BOOT", early.ScreenLines[Archi16Terminal.StatusRow]);

        // Строки проявляются по BootLineTicks: пасхалка на 7-й строке появляется после ~24 тактов.
        for (int tick = 2; tick <= 26; tick++)
        {
            machine.Step(new Archi16Inputs((ushort)tick, 0, 1000, 0));
        }

        Archi16Snapshot withEgg = machine.CaptureSnapshot();
        Assert.Contains(EasterEgg, string.Join("\n", withEgg.ScreenLines));
        Assert.Equal(Archi16TerminalMode.Boot, machine.Terminal.Mode);

        // После показа всех строк и удержания терминал переходит в оболочку с приглашением.
        for (int tick = 27; tick <= BootTotalSteps; tick++)
        {
            machine.Step(new Archi16Inputs((ushort)tick, 0, 1000, 0));
        }

        Assert.Equal(Archi16TerminalMode.Shell, machine.Terminal.Mode);
        Archi16Snapshot shell = machine.CaptureSnapshot();
        Assert.StartsWith(Archi16Terminal.Prompt, shell.ScreenLines[Archi16Terminal.PromptRow]);
        Assert.Contains("TERM", shell.ScreenLines[Archi16Terminal.StatusRow]);
        Assert.Equal(Archi16SoundCue.Boot, machine.Terminal.LastSound);
        Assert.True(machine.Terminal.SoundSequence > 0);
    }

    [Fact]
    public void Boot_AnyKeySkipsToShell_AndReplayBootReturnsToBoot()
    {
        var machine = new Archi16Machine();
        machine.Step(default);
        Assert.Equal(Archi16TerminalMode.Boot, machine.Terminal.Mode);

        Assert.True(machine.HandleTerminalKey('X'));
        Assert.Equal(Archi16TerminalMode.Shell, machine.Terminal.Mode);
        machine.Step(default);
        Assert.StartsWith(Archi16Terminal.Prompt, machine.CaptureSnapshot().ScreenLines[Archi16Terminal.PromptRow]);

        TypeLine(machine, "BOOT");
        machine.Step(default);
        Assert.Equal(Archi16TerminalMode.Boot, machine.Terminal.Mode);
        Assert.StartsWith("BOOT [", machine.CaptureSnapshot().ScreenLines[Archi16Terminal.PromptRow]);

        // Любая клавиша снова пропускает загрузку.
        machine.HandleTerminalKey(Archi16Keys.Enter);
        Assert.Equal(Archi16TerminalMode.Shell, machine.Terminal.Mode);
    }

    [Fact]
    public void Shell_EchoHistoryAndCursor_RenderInPromptRow()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');
        machine.Step(new Archi16Inputs(0, 0, 1000, 0));

        foreach (char symbol in "help")
        {
            Assert.True(machine.HandleTerminalKey(symbol));
        }

        machine.Step(new Archi16Inputs(0, 0, 1000, 0));
        Archi16Snapshot typing = machine.CaptureSnapshot();
        Assert.Equal("ARCHI> help", typing.ScreenLines[Archi16Terminal.PromptRow][..11]);
        int promptOffset = Archi16Terminal.PromptRow * Archi16Machine.ScreenColumns;
        Assert.Equal(Archi16Terminal.InputAttribute, typing.ScreenAttributes[promptOffset + 7]);
        Assert.Equal(Archi16Terminal.CursorAttribute, typing.ScreenAttributes[promptOffset + 11]);
        Assert.Equal(Archi16SoundCue.Key, machine.Terminal.LastSound);

        machine.HandleTerminalKey(Archi16Keys.Backspace);
        Assert.Equal("hel", machine.Terminal.Input);
        machine.HandleTerminalKey(Archi16Keys.Escape);
        Assert.Equal(string.Empty, machine.Terminal.Input);

        TypeLine(machine, "help");
        Assert.Equal(1, machine.Terminal.HistoryCount);
        Assert.Equal("help", machine.Terminal.History[0]);
        Assert.Equal(Archi16SoundCue.Enter, machine.Terminal.LastSound);

        // История: Up возвращает последнюю команду, Up ещё раз — предыдущую, Down — вперёд.
        TypeLine(machine, "VER");
        Assert.Equal(2, machine.Terminal.HistoryCount);
        machine.HandleTerminalKey(Archi16Keys.HistoryPrevious);
        Assert.Equal("VER", machine.Terminal.Input);
        machine.HandleTerminalKey(Archi16Keys.HistoryPrevious);
        Assert.Equal("help", machine.Terminal.Input);
        machine.HandleTerminalKey(Archi16Keys.HistoryNext);
        Assert.Equal("VER", machine.Terminal.Input);
        machine.HandleTerminalKey(Archi16Keys.HistoryNext);
        Assert.Equal(string.Empty, machine.Terminal.Input);

        machine.Step(new Archi16Inputs(0, 0, 1000, 0));
        string pages = AllPagesText(machine);
        Assert.Contains("> help", pages);
        Assert.Contains("> VER", pages);
        Assert.Contains("COMMANDS 1/2", pages);
        Assert.Contains("PROSHIVKA: 4PDA EDITION", pages);
    }

    [Fact]
    public void Shell_CursorBlinksDeterministically_AndDisappearsOnOddTick()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');

        machine.Step(new Archi16Inputs(0, 0, 1000, 0));
        Assert.True(machine.Terminal.CursorVisible);
        Assert.Equal(Archi16Terminal.CursorAttribute, CursorCellAttribute(machine));

        machine.Step(new Archi16Inputs(Archi16Terminal.CursorBlinkTicks, 0, 1000, 0));
        Assert.False(machine.Terminal.CursorVisible);
        Assert.NotEqual(Archi16Terminal.CursorAttribute, CursorCellAttribute(machine));

        machine.Step(new Archi16Inputs(Archi16Terminal.CursorBlinkTicks * 2, 0, 1000, 0));
        Assert.True(machine.Terminal.CursorVisible);
        Assert.Equal(Archi16Terminal.CursorAttribute, CursorCellAttribute(machine));
        Assert.Equal(Archi16Terminal.Prompt.Length, machine.Terminal.CursorColumn);
    }

    [Fact]
    public void Shell_UnknownCommand_SetsErrorCueAndReports()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');

        TypeLine(machine, "XYZZY");
        Assert.Equal(Archi16SoundCue.Error, machine.Terminal.LastSound);
        machine.Step(default);
        string pages = AllPagesText(machine);
        Assert.Contains("? UNKNOWN COMMAND", pages);
        Assert.Contains("TYPE HELP FOR COMMANDS", pages);
    }

    [Fact]
    public void Shell_BeepStatusAnd4PdaCommands_Work()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');

        TypeLine(machine, "BEEP");
        Assert.Equal(Archi16SoundCue.Beep, machine.Terminal.LastSound);
        TypeLine(machine, "4PDA");
        TypeLine(machine, "STATUS");
        TypeLine(machine, "PAGE 1");
        machine.Step(default);

        string pages = AllPagesText(machine);
        Assert.Contains("PROSHIVKA SKACHANA IZ 4PDA", pages);
        Assert.Contains("BEEP: SOUND HOOK OK", pages);
        Assert.Contains("STATUS: TICK", pages);
    }

    [Fact]
    public void Shell_HelpIsPaged_AndPageNavigationFollowsOrHolds()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');

        TypeLine(machine, "CLS");
        TypeLine(machine, "HELP 1");
        machine.Step(default);
        Assert.Equal(2, machine.Terminal.LastPage);
        Assert.Equal("COMMANDS 1/2", machine.Terminal.GetPageLine(1, 2).TrimEnd());
        Assert.Equal(Archi16TerminalMode.Shell, machine.Terminal.Mode);
        Assert.True(machine.Terminal.FollowsOutput);
        Assert.Contains("PG2/6", machine.CaptureSnapshot().ScreenLines[Archi16Terminal.StatusRow]);

        TypeLine(machine, "HELP 2");
        TypeLine(machine, "HELP 2");
        machine.Step(default);
        int followPage = machine.Terminal.LastPage;
        Assert.True(followPage >= 4);
        Assert.Equal(followPage, machine.Terminal.VisiblePage);
        Assert.Contains("COMMANDS 2/2", AllPagesText(machine));

        // Прокрутка вверх удерживает страницу, новый вывод её не сдвигает.
        machine.HandleTerminalKey(Archi16Keys.PageUp);
        Assert.False(machine.Terminal.FollowsOutput);
        Assert.Equal(followPage - 1, machine.Terminal.VisiblePage);
        machine.Step(default);
        Assert.Contains($"PG{followPage - 1}/6", machine.CaptureSnapshot().ScreenLines[Archi16Terminal.StatusRow]);
        Assert.Equal(Archi16SoundCue.Page, machine.Terminal.LastSound);

        // PGDN возвращает к последней странице и возобновляет слежение.
        machine.HandleTerminalKey(Archi16Keys.PageDown);
        Assert.True(machine.Terminal.FollowsOutput);
        Assert.Equal(followPage, machine.Terminal.VisiblePage);
        Assert.Equal(followPage, machine.Terminal.LastPage);

        TypeLine(machine, "HELP 9");
        machine.Step(default);
        Assert.Contains("? HELP 1 OR HELP 2", AllPagesText(machine));

        // Клавиша Help эквивалентна команде HELP и показывает обе страницы справки.
        Assert.True(machine.HandleTerminalKey(Archi16Keys.Help));
        Assert.Equal(Archi16SoundCue.Enter, machine.Terminal.LastSound);
        string pages = AllPagesText(machine);
        Assert.Contains("COMMANDS 1/2", pages);
        Assert.Contains("COMMANDS 2/2", pages);
    }

    [Fact]
    public void Shell_PageCommandAndEnd_ControlScrolling()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');
        TypeLine(machine, "CLS");
        TypeLine(machine, "HELP");
        machine.Step(default);
        int lastPage = machine.Terminal.LastPage;
        Assert.Equal(3, lastPage);
        Assert.True(machine.Terminal.FollowsOutput);
        string followedFirstLine = machine.CaptureSnapshot().ScreenLines[0];

        TypeLine(machine, "PAGE 1");
        machine.Step(default);
        Assert.Equal(1, machine.Terminal.VisiblePage);
        Assert.False(machine.Terminal.FollowsOutput);
        Assert.Contains("PG1/6", machine.CaptureSnapshot().ScreenLines[Archi16Terminal.StatusRow]);
        Assert.StartsWith("SCREEN CLEARED", machine.CaptureSnapshot().ScreenLines[0]);
        Assert.NotEqual(followedFirstLine, machine.CaptureSnapshot().ScreenLines[0]);

        TypeLine(machine, "PAGE 99");
        Assert.Contains("? PAGE 1..6", AllPagesText(machine));

        TypeLine(machine, "END");
        machine.Step(default);
        Assert.True(machine.Terminal.FollowsOutput);
        Assert.Equal(lastPage, machine.Terminal.VisiblePage);
        Assert.Equal(machine.Terminal.LastPage, machine.Terminal.VisiblePage);
        Assert.Contains($"PG{lastPage}/6", machine.CaptureSnapshot().ScreenLines[Archi16Terminal.StatusRow]);
    }

    [Fact]
    public void BufferLimits_InputHistoryAndRingCapacityAreBounded()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');

        // Ввод длиннее MaxInputLength обрезается.
        for (int i = 0; i < 60; i++)
        {
            machine.HandleTerminalKey('A' + (i % 26));
        }

        Assert.Equal(Archi16Terminal.MaxInputLength, machine.Terminal.Input.Length);
        machine.HandleTerminalKey(Archi16Keys.Enter);
        Assert.True(machine.Terminal.HistoryCount <= Archi16Terminal.MaxHistoryEntries);

        // История хранит только последние MaxHistoryEntries команд (соседние повторы не дублируются).
        for (int i = 0; i < 40; i++)
        {
            TypeLine(machine, i % 2 == 0 ? "VER" : "DIR");
        }

        Assert.Equal(Archi16Terminal.MaxHistoryEntries, machine.Terminal.HistoryCount);
        Assert.All(machine.Terminal.History, entry => Assert.True(entry is "VER" or "DIR"));
        Assert.Equal("VER", machine.Terminal.History[0]);
        Assert.Equal("DIR", machine.Terminal.History[Archi16Terminal.MaxHistoryEntries - 1]);
        Assert.Equal("VER", machine.Terminal.History[Archi16Terminal.MaxHistoryEntries - 2]);

        // Повтор подряд не добавляет запись в историю.
        int historyBefore = machine.Terminal.HistoryCount;
        TypeLine(machine, "DIR");
        Assert.Equal(historyBefore, machine.Terminal.HistoryCount);

        // Кольцевой буфер страниц: ёмкость фиксирована, старые строки вытесняются, память не растёт.
        TypeLine(machine, "CLS");
        Assert.Equal(1, machine.Terminal.LineCount);

        for (int i = 0; i < 80; i++)
        {
            TypeLine(machine, "HELP");
            Assert.True(machine.Terminal.LineCount <= Archi16Terminal.Capacity);
        }

        Assert.Equal(Archi16Terminal.Capacity, machine.Terminal.LineCount);
        Assert.Equal(Archi16Terminal.PageCount, Archi16Terminal.Capacity / Archi16Terminal.ContentRows);
        string all = AllPagesText(machine);
        Assert.DoesNotContain("SCREEN CLEARED", all);
        Assert.Contains("COMMANDS 2/2", machine.Terminal.GetPageText(Archi16Terminal.PageCount));
        int expectedPageTextLength =
            (Archi16Terminal.ContentRows * Archi16Terminal.Columns) + Archi16Terminal.ContentRows - 1;
        for (int page = 1; page <= Archi16Terminal.PageCount; page++)
        {
            string text = machine.Terminal.GetPageText(page);
            Assert.Equal(expectedPageTextLength, text.Length);
            Assert.All(text.Split('\n'), line => Assert.Equal(Archi16Terminal.Columns, line.Length));
        }

        machine.Step(default);
        Archi16Snapshot snapshot = machine.CaptureSnapshot();
        Assert.Equal(Archi16Machine.ScreenRows, snapshot.ScreenLines.Length);
        Assert.All(snapshot.ScreenLines, line => Assert.Equal(Archi16Machine.ScreenColumns, line.Length));
        Assert.Equal(Archi16Machine.ScreenCellCount, snapshot.ScreenAttributes.Length);
    }

    [Fact]
    public void Shell_DirectoryRunAndStop_PreserveCompatibilityWithFirmwares()
    {
        var machine = new Archi16Machine();
        machine.HandleTerminalKey('X');

        TypeLine(machine, "DIR");
        machine.Step(default);
        string directory = AllPagesText(machine);
        Assert.Contains("FIRMWARE DIRECTORY", directory);
        Assert.Contains("0 PRP-1 CHARGE", directory);
        Assert.Contains("3 DIAG-16", directory);
        Assert.Contains("4 TIMER-16", directory);
        Assert.Contains("5 SCOPE-16", directory);

        TypeLine(machine, "RUN 3");
        Assert.Equal(3, machine.LoadedProgramId);
        Assert.Equal(Archi16TerminalMode.Program, machine.Terminal.Mode);
        Assert.Equal(Archi16SoundCue.Program, machine.Terminal.LastSound);

        // В режиме прошивки терминал не перехватывает клавиши и не рисует поверх экрана программы.
        Assert.False(machine.HandleTerminalKey('H'));
        Assert.Equal(Archi16TerminalMode.Program, machine.Terminal.Mode);

        var inputs = new Archi16Inputs(1, 120, 500, 0);
        for (int i = 0; i < 80 && !machine.Halted; i++)
        {
            machine.Step(inputs);
        }

        Archi16Snapshot diag = machine.CaptureSnapshot();
        Assert.True(diag.Halted);
        Assert.Contains("RESULT: PASS", diag.ScreenLines[2]);
        Assert.Contains("ERRORS:          0", diag.ScreenLines[3]);
        Assert.DoesNotContain("ARCH-16", diag.ScreenLines[Archi16Terminal.StatusRow]);

        // История и прокрутка пережили загрузку прошивки.
        Assert.True(machine.Terminal.HistoryCount > 0);
        Assert.Equal("RUN 3", machine.Terminal.History[machine.Terminal.HistoryCount - 1]);

        // Остановка копирует экран прошивки в прокрутку и возвращает приглашение терминала.
        machine.Stop();
        Assert.Equal(Archi16TerminalMode.Shell, machine.Terminal.Mode);
        machine.Step(new Archi16Inputs(1, 0, 500, 0));
        Archi16Snapshot stopped = machine.CaptureSnapshot();
        Assert.StartsWith(Archi16Terminal.Prompt, stopped.ScreenLines[Archi16Terminal.PromptRow]);
        Assert.Contains("TERM", stopped.ScreenLines[Archi16Terminal.StatusRow]);
        Assert.Contains("ARCHITECTOR-16 // DIAG-16", AllPagesText(machine));
        Assert.Contains("> RUN 3", AllPagesText(machine));

        TypeLine(machine, "RUN 99");
        Assert.Equal(Archi16TerminalMode.Shell, machine.Terminal.Mode);
        Assert.Equal(3, machine.LoadedProgramId);
        machine.Step(default);
        Assert.Contains("? NO SUCH FIRMWARE", AllPagesText(machine));
    }

    [Fact]
    public void ProgramMode_TerminalDoesNotTouchProgramScreen()
    {
        var machine = new Archi16Machine();
        Assert.True(machine.TryLoadBuiltIn(1));
        machine.Step(default);

        Archi16Snapshot snapshot = machine.CaptureSnapshot();
        Assert.StartsWith("****", snapshot.ScreenLines[0]);
        Assert.StartsWith("---", snapshot.ScreenLines[11]);
        Assert.DoesNotContain("ARCH-16", string.Join("\n", snapshot.ScreenLines));
    }

    [Fact]
    public void NewFirmwares_DiagnosticTimerAndScope_ProduceExpectedTeletext()
    {
        // DIAG-16: проходит RAM-тест и останавливается с PASS.
        var diagnostic = new Archi16Machine();
        Assert.True(diagnostic.TryLoadBuiltIn(3));
        for (int tick = 1; tick <= 80 && !diagnostic.Halted; tick++)
        {
            diagnostic.Step(new Archi16Inputs((ushort)tick, 0, 1000, 0));
        }

        Archi16Snapshot diag = diagnostic.CaptureSnapshot();
        Assert.True(diag.Halted);
        Assert.False(diag.Faulted);
        Assert.Contains("RESULT: PASS", diag.ScreenLines[2]);
        Assert.Contains("ERRORS:          0", diag.ScreenLines[3]);

        // TIMER-16: 60 тактов = 1 секунда, 3661 такт = 00:01:01.
        var timer = new Archi16Machine();
        Assert.True(timer.TryLoadBuiltIn(4));
        timer.Step(new Archi16Inputs(3661, 0, 1000, 0));
        Archi16Snapshot clock = timer.CaptureSnapshot();
        Assert.False(clock.Faulted);
        Assert.Contains("TIME 00:01:01  TICK 03661", clock.ScreenLines[3]);

        // SCOPE-16: столбцы высоты speed/100, цвет зависит от высоты, старые отметки стираются.
        var scope = new Archi16Machine();
        Assert.True(scope.TryLoadBuiltIn(5));
        // 16 выборок истории + запас тактов (кадр прошивки занимает несколько бюджетов Step).
        for (int i = 0; i < 80; i++)
        {
            scope.Step(new Archi16Inputs((ushort)i, 900, 1000, 0));
        }

        Archi16Snapshot high = scope.CaptureSnapshot();
        Assert.False(high.Faulted);
        Assert.Contains("SPEED:  900 UNITS", high.ScreenLines[1]);
        Assert.Contains('*', high.ScreenLines[2]);
        int starColumn = high.ScreenLines[2].IndexOf('*');
        Assert.InRange(starColumn, 8, 23);
        Assert.Equal((byte)0x0C, high.ScreenAttributes[(2 * Archi16Machine.ScreenColumns) + starColumn]);
        Assert.DoesNotContain('*', high.ScreenLines[10]);

        for (int i = 0; i < 80; i++)
        {
            scope.Step(new Archi16Inputs((ushort)(i + 10), 350, 1000, 0));
        }

        Archi16Snapshot low = scope.CaptureSnapshot();
        Assert.False(low.Faulted);
        Assert.DoesNotContain('*', low.ScreenLines[2]);
        Assert.Contains('*', low.ScreenLines[7]);
        Assert.DoesNotContain('*', low.ScreenLines[10]);
    }

    [Fact]
    public void Determinism_TerminalSession_ProducesIdenticalSnapshotsAndPages()
    {
        Archi16Machine first = RunScriptedSession();
        Archi16Machine second = RunScriptedSession();

        Archi16Snapshot firstSnapshot = first.CaptureSnapshot();
        Archi16Snapshot secondSnapshot = second.CaptureSnapshot();
        Assert.Equal(firstSnapshot.ScreenLines, secondSnapshot.ScreenLines);
        Assert.Equal(firstSnapshot.ScreenAttributes, secondSnapshot.ScreenAttributes);
        Assert.Equal(firstSnapshot.Cycles, secondSnapshot.Cycles);
        Assert.Equal(first.Terminal.Mode, second.Terminal.Mode);
        Assert.Equal(first.Terminal.LineCount, second.Terminal.LineCount);
        Assert.Equal(first.Terminal.VisiblePage, second.Terminal.VisiblePage);
        Assert.Equal(first.Terminal.HistoryCount, second.Terminal.HistoryCount);
        Assert.Equal(first.Terminal.LastSound, second.Terminal.LastSound);
        Assert.Equal(first.Terminal.SoundSequence, second.Terminal.SoundSequence);
        for (int page = 1; page <= Archi16Terminal.PageCount; page++)
        {
            Assert.Equal(first.Terminal.GetPageText(page), second.Terminal.GetPageText(page));
        }
    }

    [Fact]
    public void MachineReset_RestoresBootTerminalState()
    {
        Archi16Machine dirty = RunScriptedSession();

        dirty.Reset();

        Archi16Machine untouched = new Archi16Machine();
        Archi16Snapshot untouchedSnapshot = untouched.CaptureSnapshot();
        Archi16Snapshot resetSnapshot = dirty.CaptureSnapshot();
        Assert.Equal(untouchedSnapshot.ScreenLines, resetSnapshot.ScreenLines);
        Assert.Equal(untouchedSnapshot.ScreenAttributes, resetSnapshot.ScreenAttributes);
        Assert.Equal(Archi16TerminalMode.Boot, dirty.Terminal.Mode);
        Assert.Equal(0, dirty.Terminal.HistoryCount);
        Assert.Equal(string.Empty, dirty.Terminal.Input);
        Assert.Equal(Archi16SoundCue.None, dirty.Terminal.LastSound);
        Assert.Equal(untouched.Terminal.GetPageText(1), dirty.Terminal.GetPageText(1));
    }

    private static Archi16Machine RunScriptedSession()
    {
        var machine = new Archi16Machine();
        for (int tick = 1; tick <= 62; tick++)
        {
            machine.Step(new Archi16Inputs((ushort)tick, (ushort)(tick * 20), 700, 0));
        }

        TypeLine(machine, "VER");
        TypeLine(machine, "DIR");
        TypeLine(machine, "4PDA");
        TypeLine(machine, "STATUS");
        machine.HandleTerminalKey(Archi16Keys.PageUp);
        machine.Step(new Archi16Inputs(63, 100, 700, 0));
        machine.HandleTerminalKey(Archi16Keys.PageDown);
        TypeLine(machine, "RUN 4");
        for (int tick = 64; tick <= 70; tick++)
        {
            machine.Step(new Archi16Inputs((ushort)tick, 300, 700, 0));
        }

        machine.Stop();
        machine.Step(new Archi16Inputs(71, 0, 700, 0));
        return machine;
    }

    private static void TypeLine(Archi16Machine machine, string line)
    {
        foreach (char symbol in line)
        {
            Assert.True(machine.HandleTerminalKey(symbol));
        }

        Assert.True(machine.HandleTerminalKey(Archi16Keys.Enter));
    }

    private static string AllPagesText(Archi16Machine machine)
    {
        return string.Join("\n", Enumerable.Range(1, Archi16Terminal.PageCount).Select(machine.Terminal.GetPageText));
    }

    private static byte CursorCellAttribute(Archi16Machine machine)
    {
        Archi16Snapshot snapshot = machine.CaptureSnapshot();
        int column = machine.Terminal.CursorColumn;
        return snapshot.ScreenAttributes[(Archi16Terminal.PromptRow * Archi16Machine.ScreenColumns) + column];
    }
}
