using System.Linq;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Интеграция бортового ПК «Архитектор-16» в детерминированную симуляцию мира.</summary>
public sealed class WorldComputerTests
{
    private const ulong Seed = 0x51A7UL;
    private const double Dt = 1.0 / 60.0;

    [Fact]
    public void NewWorld_LoadsChargeFirmwareAndChargesJumpOverTicks()
    {
        var simulation = new WorldSimulation(Seed);

        Archi16Snapshot initial = simulation.CaptureSnapshot().Computer;
        Assert.Equal(WorldSimulation.DefaultComputerProgramId, initial.LoadedProgramId);
        Assert.Equal(Archi16Programs.GetName(WorldSimulation.DefaultComputerProgramId), initial.LoadedProgramName);
        Assert.Equal(0, initial.JumpCharge);

        for (int tick = 0; tick < 120; tick++)
        {
            simulation.Advance(Dt);
        }

        Archi16Snapshot after = simulation.CaptureSnapshot().Computer;
        Assert.Equal(120, after.JumpCharge);
        Assert.Equal(120, simulation.Computer.JumpCharge);
        Assert.True(after.ChargeEnabled);
        Assert.False(after.Faulted);
        Assert.True(after.Cycles > 0);
        Assert.True(after.Cycles <= 120UL * Archi16Machine.CyclesPerTick);
        Assert.Contains(after.ScreenLines, line => line.Length == Archi16Machine.ScreenColumns);
        Assert.Equal(Archi16Machine.ScreenRows, after.ScreenLines.Length);
        Assert.Equal(Archi16Machine.ScreenCellCount, after.ScreenAttributes.Length);
    }

    [Fact]
    public void LoadRunStopCommands_ChangeComputerStateAndScreen()
    {
        var simulation = new WorldSimulation(Seed);
        simulation.Enqueue(new ComputerLoadCommand(1, 1, 1));
        simulation.Advance(Dt);

        Archi16Snapshot loaded = simulation.CaptureSnapshot().Computer;
        Assert.Equal(1, loaded.LoadedProgramId);
        Assert.Equal(Archi16Programs.GetName(1), loaded.LoadedProgramName);
        string screen = string.Join("\n", loaded.ScreenLines);
        Assert.Contains("ARCHITECTOR-16", screen);

        simulation.Enqueue(new ComputerStopCommand(1, 2));
        simulation.Advance(Dt);
        Archi16Snapshot stopped = simulation.CaptureSnapshot().Computer;
        Assert.True(stopped.Halted);
        ulong cyclesAtStop = stopped.Cycles;

        simulation.Advance(Dt);
        Assert.Equal(cyclesAtStop, simulation.CaptureSnapshot().Computer.Cycles);

        simulation.Enqueue(new ComputerRunCommand(1, 3));
        simulation.Advance(Dt);
        Archi16Snapshot restarted = simulation.CaptureSnapshot().Computer;
        Assert.True(restarted.Cycles > cyclesAtStop);

        // Неизвестная прошивка игнорируется, текущая остаётся на месте.
        simulation.Enqueue(new ComputerLoadCommand(1, 4, 999));
        simulation.Advance(Dt);
        Assert.Equal(1, simulation.CaptureSnapshot().Computer.LoadedProgramId);
    }

    [Fact]
    public void ComputerCommands_AreDeterministicAndChangeSnapshotDigest()
    {
        ReplayCommand[] withComputer =
        {
            new(0, new ComputerLoadCommand(1, 1, 2)),
            new(5, new ComputerStopCommand(1, 2)),
            new(10, new ComputerRunCommand(1, 3)),
        };
        ReplayResult first = SimulationReplay.Run(Seed, Dt, 20, withComputer);
        ReplayResult second = SimulationReplay.Run(Seed, Dt, 20, withComputer);
        ReplayResult baseline = SimulationReplay.Run(Seed, Dt, 20, System.Array.Empty<ReplayCommand>());

        Assert.Equal(first.SnapshotHash, second.SnapshotHash);
        Assert.NotEqual(baseline.SnapshotHash, first.SnapshotHash);
        Assert.Equal(2, first.Snapshot.Computer.LoadedProgramId);
        Assert.False(first.Snapshot.Computer.Faulted);
    }

    [Fact]
    public void StoppedComputer_DoesNotChargeJump()
    {
        var simulation = new WorldSimulation(Seed);
        simulation.Enqueue(new ComputerStopCommand(1, 1));
        for (int tick = 0; tick < 30; tick++)
        {
            simulation.Advance(Dt);
        }

        Assert.True(simulation.CaptureSnapshot().Computer.Halted);
        Assert.Equal(0, simulation.CaptureSnapshot().Computer.JumpCharge);
        Assert.False(simulation.CaptureSnapshot().Computer.ChargeEnabled);
    }

    [Fact]
    public void ComputerKeyCommands_TypeInTerminal_DeterministicallyAndChangeDigest()
    {
        var script = new System.Collections.Generic.List<ReplayCommand>
        {
            new(0, new ComputerStopCommand(1, 1)),
        };
        long sequence = 2;
        foreach (char symbol in "DIR")
        {
            script.Add(new ReplayCommand(1, new ComputerKeyCommand(1, sequence++, symbol)));
        }

        script.Add(new ReplayCommand(1, new ComputerKeyCommand(1, sequence++, Archi16Keys.Enter)));
        script.Add(new ReplayCommand(2, new ComputerKeyCommand(1, sequence++, Archi16Keys.Help)));
        script.Add(new ReplayCommand(3, new ComputerKeyCommand(1, sequence++, Archi16Keys.PageUp)));

        ReplayCommand[] commands = script.ToArray();
        ReplayResult first = SimulationReplay.Run(Seed, Dt, 20, commands);
        ReplayResult second = SimulationReplay.Run(Seed, Dt, 20, commands);
        ReplayResult stopOnly = SimulationReplay.Run(Seed, Dt, 20, new ReplayCommand[]
        {
            new(0, new ComputerStopCommand(1, 1)),
        });

        Assert.Equal(first.SnapshotHash, second.SnapshotHash);
        Assert.NotEqual(stopOnly.SnapshotHash, first.SnapshotHash);
        Assert.True(first.Snapshot.Computer.Halted);
        Assert.Equal(WorldSimulation.DefaultComputerProgramId, first.Snapshot.Computer.LoadedProgramId);
        string screen = string.Join("\n", first.Snapshot.Computer.ScreenLines);

        // Ввод ушёл в терминал: строка статуса, эхо/справка и удержанная страница после PageUp.
        Assert.Contains("ARCH-16", screen);
        Assert.Contains("TERM", screen);
        Assert.Contains("PG", screen);
        Assert.Equal(Archi16Machine.ScreenColumns, first.Snapshot.Computer.ScreenLines[Archi16Terminal.StatusRow].Length);
        Assert.NotEqual(
            stopOnly.Snapshot.Computer.ScreenLines[Archi16Terminal.StatusRow],
            first.Snapshot.Computer.ScreenLines[Archi16Terminal.StatusRow]);
    }

    [Fact]
    public void LiveSimulation_StopThenTypeHelp_ShowsShellOnScreen()
    {
        var simulation = new WorldSimulation(Seed);
        simulation.Enqueue(new ComputerStopCommand(1, 1));
        simulation.Advance(Dt);

        long sequence = 2;
        foreach (char symbol in "HELP")
        {
            simulation.Enqueue(new ComputerKeyCommand(1, sequence++, symbol));
        }

        simulation.Enqueue(new ComputerKeyCommand(1, sequence++, Archi16Keys.Enter));
        simulation.Advance(Dt);
        simulation.Enqueue(new ComputerKeyCommand(1, sequence++, Archi16Keys.PageDown));
        simulation.Advance(Dt);

        Archi16Snapshot snapshot = simulation.CaptureSnapshot().Computer;
        string screen = string.Join("\n", snapshot.ScreenLines);
        Assert.Equal(Archi16TerminalMode.Shell, simulation.Computer.Terminal.Mode);
        Assert.StartsWith(Archi16Terminal.Prompt, snapshot.ScreenLines[Archi16Terminal.PromptRow]);
        Assert.Contains("ARCH-16", screen);
        Assert.False(snapshot.Faulted);

        // Ввод неизвестной команды поднимает звуковой хук ошибки, но не ломает мир.
        simulation.Enqueue(new ComputerKeyCommand(1, sequence++, 'Z'));
        simulation.Enqueue(new ComputerKeyCommand(1, sequence++, Archi16Keys.Enter));
        simulation.Advance(Dt);
        Assert.Equal(Archi16SoundCue.Error, simulation.Computer.Terminal.LastSound);
        Assert.False(simulation.CaptureSnapshot().Computer.Faulted);
    }
}
