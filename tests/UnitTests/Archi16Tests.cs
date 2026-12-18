using DarkSpace.Core.Computers;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной бортовой ЭВМ «Архитектор-16».</summary>
public sealed class Archi16Tests
{
    [Fact]
    public void Assembler_LabelsDirectivesAndEncodings()
    {
        Archi16Program program = Archi16Assembler.Assemble("demo", """
            ; комментарий игнорируется
            start:
                MOV A, 0x2A
                JMP end
            data: .word 1, -1, 'A'
                .org 0x20
            end: HLT
                .org 0x100
            text: .str "A\"B\\C", 12, 3
            """);

        Assert.Equal("demo", program.Name);
        Assert.Equal(0x100 + 5, program.Words.Length);

        Assert.Equal(Archi16Machine.OpcodeMov, program.Words[0]);
        Assert.Equal(1, program.Words[1]);
        Assert.Equal(0, program.Words[2]);
        Assert.Equal(42, program.Words[3]);

        Assert.Equal(Archi16Machine.OpcodeJmp, program.Words[4]);
        Assert.Equal(0, program.Words[5]);
        Assert.Equal(0x20, program.Words[6]);
        Assert.Equal(0, program.Words[7]);

        Assert.Equal(1, program.Words[8]);
        Assert.Equal(0xFFFF, program.Words[9]);
        Assert.Equal((ushort)'A', program.Words[10]);

        Assert.Equal(Archi16Machine.OpcodeHlt, program.Words[0x20]);
        Assert.Equal(0, program.Words[0x21]);
        Assert.Equal(0, program.Words[0x22]);
        Assert.Equal(0, program.Words[0x23]);

        // "A\"B\\C" с fg=12, bg=3 -> атрибут 0x3C.
        Assert.Equal(0x3C41, program.Words[0x100]);
        Assert.Equal(0x3C22, program.Words[0x101]);
        Assert.Equal(0x3C42, program.Words[0x102]);
        Assert.Equal(0x3C5C, program.Words[0x103]);
        Assert.Equal(0x3C43, program.Words[0x104]);
    }

    [Fact]
    public void Assembler_IsCaseInsensitive_ForMnemonicsRegistersAndLabels()
    {
        Archi16Program program = Archi16Assembler.Assemble("case", """
            Loop:
                mov a, 'X'
                jmp loop
            """);

        Assert.Equal(8, program.Words.Length);
        Assert.Equal(Archi16Machine.OpcodeMov, program.Words[0]);
        Assert.Equal(1, program.Words[1]);
        Assert.Equal(Archi16Machine.RegisterA, program.Words[2]);
        Assert.Equal((ushort)'X', program.Words[3]);
        Assert.Equal(Archi16Machine.OpcodeJmp, program.Words[4]);
        Assert.Equal(0, program.Words[5]);
        Assert.Equal(0, program.Words[6]);
    }

    [Fact]
    public void Assembler_ReportsErrorsWithLineNumbers()
    {
        AssertAssembleError("NOP\nFOO A, B", 2);
        AssertAssembleError("start:\n    NOP\nstart:\n    NOP", 3);
        AssertAssembleError("JMP nowhere", 1);
        AssertAssembleError("MOV A, 65536", 1);
        AssertAssembleError("MOV A, -32769", 1);
        AssertAssembleError(".org 4096", 1);
        AssertAssembleError(".org 4095\nNOP", 2);
        AssertAssembleError("MOV A", 1);
        AssertAssembleError("MOV A, [0x10", 1);
        AssertAssembleError("NOP\nMOV A, 1, 2", 2);
        AssertAssembleError(".str \"ABC\", 16", 1);
        AssertAssembleError("MOV A, 1\n.str \"ABC\\q\"", 2);
    }

    [Fact]
    public void MovAndAlu_ComputeResults()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 0xFFFF
            ADD A, 2
            MOV B, 5
            SUB B, 7
            MOV C, 6
            MUL C, 7
            MOV X, 100
            DIV X, 7
            MOV Y, 100
            MOD Y, 7
            MOV Z, 0x0F0F
            AND Z, 0x00FF
            OR Z, 0x00F0
            XOR Z, 0x0F00
            SHL Z, 4
            SHR Z, 8
            NOT Z
            NEG Z
            HLT
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(1, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0xFFFE, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal(42, machine.ReadRegister(Archi16Machine.RegisterC));
        Assert.Equal(14, machine.ReadRegister(Archi16Machine.RegisterX));
        Assert.Equal(2, machine.ReadRegister(Archi16Machine.RegisterY));
        Assert.Equal(0x0100, machine.ReadRegister(Archi16Machine.RegisterZ));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterI));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterJ));
    }

    [Fact]
    public void AddSub_SetCarryAndBorrow()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 0xFFFF
            ADD A, 2
            MOV B, 0
            JB _add_carry
            MOV B, 1
            _add_carry:
            MOV C, 5
            SUB C, 3
            MOV X, 0
            JB _sub_borrow
            MOV X, 1
            _sub_borrow:
            MOV Y, 3
            SUB Y, 5
            MOV Z, 0
            JB _sub_borrowed
            MOV Z, 1
            _sub_borrowed:
            HLT
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(1, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal(2, machine.ReadRegister(Archi16Machine.RegisterC));
        Assert.Equal(1, machine.ReadRegister(Archi16Machine.RegisterX));
        Assert.Equal(0xFFFE, machine.ReadRegister(Archi16Machine.RegisterY));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterZ));
    }

    [Fact]
    public void CmpAndConditionalJumps_UseSignedAndUnsignedFlags()
    {
        Archi16Machine machine = LoadSource("""
            MOV C, 0
            MOV A, 5
            MOV B, 3
            CMP A, B
            JZ skip_z
            ADD C, 1
            skip_z:
            JB skip_b
            ADD C, 2
            skip_b:
            JA ok_a
            JMP skip_a
            ok_a:
            ADD C, 4
            skip_a:
            JG ok_g
            JMP skip_g
            ok_g:
            ADD C, 8
            skip_g:
            JNZ ok_nz
            JMP skip_nz
            ok_nz:
            ADD C, 16
            skip_nz:
            MOV A, 0xFFFF
            MOV B, 1
            CMP A, B
            JL ok_l
            JMP skip_l
            ok_l:
            ADD C, 32
            skip_l:
            JB bad
            ADD C, 64
            bad:
            MOV A, 7
            MOV B, 7
            CMP A, B
            JZ ok_eq
            JMP skip_eq
            ok_eq:
            ADD C, 128
            skip_eq:
            HLT
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(255, machine.ReadRegister(Archi16Machine.RegisterC));
    }

    [Fact]
    public void Cmp_DoesNotWriteOperands()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 5
            MOV B, 5
            CMP A, B
            HLT
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.Equal(5, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(5, machine.ReadRegister(Archi16Machine.RegisterB));
    }

    [Fact]
    public void CallRet_PushAndPopReturnAddress()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 1
            CALL sub
            MOV C, A
            CALL sub
            MOV X, A
            HLT
            sub:
                ADD A, 10
                RET
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(21, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(11, machine.ReadRegister(Archi16Machine.RegisterC));
        Assert.Equal(21, machine.ReadRegister(Archi16Machine.RegisterX));
    }

    [Fact]
    public void CallStackOverflow_AndEmptyRet_Fault()
    {
        Archi16Machine overflow = LoadSource("""
            loop:
                CALL loop
            """);
        overflow.Step(default);

        Assert.True(overflow.Faulted);
        Assert.False(overflow.Halted);

        Archi16Machine emptyRet = LoadSource("RET");
        emptyRet.Step(default);

        Assert.True(emptyRet.Faulted);
        Assert.Equal((ushort)0, emptyRet.Pc);
    }

    [Fact]
    public void Wait_YieldsRestOfStep_AndResumesNextStep()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 1
            WAIT
            MOV B, 2
            HLT
            """);

        machine.Step(default);

        Assert.Equal(1, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal((ushort)8, machine.Pc);
        Assert.Equal(2UL, machine.Cycles);
        Assert.False(machine.Halted);
        Assert.False(machine.Faulted);

        machine.Step(default);

        Assert.Equal(2, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal((ushort)16, machine.Pc);
        Assert.Equal(4UL, machine.Cycles);
        Assert.True(machine.Halted);
    }

    [Fact]
    public void Hlt_StopsExecution_RunRestartsAndStopWorks()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 42
            HLT
            MOV B, 7
            """);

        machine.Step(default);

        Assert.True(machine.Halted);
        Assert.Equal(42, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal((ushort)8, machine.Pc);
        Assert.Equal(2UL, machine.Cycles);

        machine.Step(default);
        Assert.Equal(2UL, machine.Cycles);
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterB));

        machine.Run();

        Assert.False(machine.Halted);
        Assert.Equal((ushort)0, machine.Pc);
        Assert.Equal(2UL, machine.Cycles);

        machine.Stop();
        Assert.True(machine.Halted);
        machine.Step(default);
        Assert.Equal(2UL, machine.Cycles);

        machine.Run();
        machine.Step(default);

        Assert.True(machine.Halted);
        Assert.Equal(42, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal(4UL, machine.Cycles);
    }

    [Fact]
    public void Step_InfiniteLoop_RespectsCycleBudget()
    {
        Archi16Machine machine = LoadSource("""
            loop:
                JMP loop
            """);

        machine.Step(default);

        Assert.Equal((ulong)Archi16Machine.CyclesPerTick, machine.Cycles);
        Assert.Equal((ushort)0, machine.Pc);
        Assert.False(machine.Halted);
        Assert.False(machine.Faulted);

        machine.Step(default);

        Assert.True(machine.Cycles > Archi16Machine.CyclesPerTick);
        Assert.Equal(Archi16Machine.CyclesPerTick * 2UL, machine.Cycles);

        Archi16Machine partial = LoadSource("""
            loop:
                JMP loop
            """);
        partial.Step(default, 3);

        // Один JMP стоит 2 такта; остатка 1 такта не хватает на следующий JMP.
        Assert.Equal(2UL, partial.Cycles);
        Assert.Equal((ushort)0, partial.Pc);

        partial.Step(default, 0);
        Assert.Equal(2UL, partial.Cycles);
    }

    [Fact]
    public void Step_NegativeBudget_Throws()
    {
        Archi16Machine machine = new Archi16Machine();

        Assert.Throws<ArgumentOutOfRangeException>(() => machine.Step(default, -1));
    }

    [Fact]
    public void InvalidOpcode_Faults()
    {
        Archi16Machine machine = LoadSource("""
            .word 31, 0, 0, 0
            HLT
            """);

        machine.Step(default);

        Assert.True(machine.Faulted);
        Assert.False(machine.Halted);
        Assert.Equal(1UL, machine.Cycles);

        machine.Step(default);
        Assert.Equal(1UL, machine.Cycles);
    }

    [Fact]
    public void InvalidRegisterIndex_Faults()
    {
        // MOV A, 42; затем MOV reg[9], 0 (недопустимый индекс регистра-приёмника).
        Archi16Machine direct = LoadSource("""
            MOV A, 42
            .word 1, 1, 9, 0
            HLT
            """);
        direct.Step(default);

        Assert.True(direct.Faulted);
        Assert.Equal(42, direct.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(2UL, direct.Cycles);

        // MOV A, 1; затем MOV A, [reg[13]] (недопустимый индекс регистра-указателя).
        Archi16Machine indirect = LoadSource("""
            MOV A, 1
            .word 1, 13, 0, 13
            HLT
            """);
        indirect.Step(default);

        Assert.True(indirect.Faulted);
        Assert.Equal(1, indirect.ReadRegister(Archi16Machine.RegisterA));
    }

    [Fact]
    public void DivAndModByZero_ReturnZeroWithoutFault()
    {
        Archi16Machine machine = LoadSource("""
            MOV A, 123
            DIV A, 0
            JZ _div_ok
            HLT
            _div_ok:
            MOV B, 456
            MOD B, 0
            JZ _mod_ok
            HLT
            _mod_ok:
            HLT
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterB));
    }

    [Fact]
    public void Memory_AbsoluteAndRegisterIndirect_ReadWrite()
    {
        Archi16Machine machine = LoadSource("""
            MOV [0x100], 0x1234
            MOV A, [0x100]
            MOV X, 0x200
            MOV [X], 0xABCD
            MOV B, [X]
            MOV X, 0x2000
            MOV [X], 0x7777
            MOV C, [0x2000]
            MOV [0x3000], 1
            HLT
            """);

        RunToHalt(machine);

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(0x1234, machine.PeekRam(0x100));
        Assert.Equal(0xABCD, machine.PeekRam(0x200));
        Assert.Equal(0x1234, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(0xABCD, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterC));
    }

    [Fact]
    public void Screen_FreshMachine_IsBlankWithDefaultAttributes()
    {
        var machine = new Archi16Machine();
        Archi16Snapshot snapshot = machine.CaptureSnapshot();

        Assert.Equal(Archi16Machine.RegistersCount, snapshot.Registers.Length);
        Assert.All(snapshot.Registers, value => Assert.Equal((ushort)0, value));
        Assert.Equal((ushort)0, snapshot.Pc);
        Assert.False(snapshot.Halted);
        Assert.False(snapshot.Faulted);
        Assert.Equal(0UL, snapshot.Cycles);
        Assert.Equal(-1, snapshot.LoadedProgramId);
        Assert.Equal(string.Empty, snapshot.LoadedProgramName);
        Assert.Equal(0, snapshot.JumpCharge);
        Assert.False(snapshot.ChargeEnabled);
        Assert.Equal(0, snapshot.Alarm);
        Assert.Equal(Archi16Machine.ScreenRows, snapshot.ScreenLines.Length);
        Assert.All(snapshot.ScreenLines, line =>
        {
            Assert.Equal(Archi16Machine.ScreenColumns, line.Length);
            Assert.Equal(new string(' ', Archi16Machine.ScreenColumns), line);
        });
        Assert.Equal(Archi16Machine.ScreenCellCount, snapshot.ScreenAttributes.Length);
        Assert.All(snapshot.ScreenAttributes, attribute => Assert.Equal((byte)0x0A, attribute));
    }

    [Fact]
    public void Screen_WritesThroughRam_UpdateLinesAndAttributes()
    {
        Archi16Machine machine = LoadSource("""
            MOV [0x0E00], 0x1E41
            MOV [0x0E01], 0x0A01
            MOV [0x0E3F], 0x2F5A
            HLT
            """);

        RunToHalt(machine);
        Archi16Snapshot snapshot = machine.CaptureSnapshot();

        Assert.Equal('A', snapshot.ScreenLines[0][0]);
        Assert.Equal(' ', snapshot.ScreenLines[0][1]);
        Assert.Equal('Z', snapshot.ScreenLines[1][31]);
        Assert.Equal((byte)0x1E, snapshot.ScreenAttributes[0]);
        Assert.Equal((byte)0x0A, snapshot.ScreenAttributes[1]);
        Assert.Equal((byte)0x2F, snapshot.ScreenAttributes[32 + 31]);
        Assert.Equal((byte)0x0A, snapshot.ScreenAttributes[2]);
        Assert.Equal(0x2F5A, machine.PeekRam(0x0E3F));
    }

    [Fact]
    public void Screen_ProgramLoadedOverScreenWindow_UpdatesCells()
    {
        Archi16Machine machine = new Archi16Machine();
        Archi16Program program = Archi16Assembler.Assemble("screen", """
            .org 0x0E00
            .str "HI", 12, 3
            """);
        machine.LoadProgram(7, program);

        Archi16Snapshot snapshot = machine.CaptureSnapshot();

        Assert.Equal("HI" + new string(' ', 30), snapshot.ScreenLines[0]);
        Assert.Equal((byte)0x3C, snapshot.ScreenAttributes[0]);
        Assert.Equal((byte)0x3C, snapshot.ScreenAttributes[1]);
        Assert.Equal((byte)0x0A, snapshot.ScreenAttributes[2]);
        Assert.Equal(7, snapshot.LoadedProgramId);
        Assert.Equal("screen", snapshot.LoadedProgramName);
    }

    [Fact]
    public void Ports_LatchInputs_AndWriteOutputs()
    {
        Archi16Machine machine = LoadSource("""
            IN A, 0
            IN B, 1
            IN C, 2
            IN X, 3
            IN Y, 4
            OUT 7, 0x1234
            OUT 6, 250
            OUT 5, 1
            HLT
            """);

        machine.Step(new Archi16Inputs(Tick: 7, Speed: 123, FuelPermille: 5000, Docked: 2));

        Assert.True(machine.Halted);
        Assert.False(machine.Faulted);
        Assert.Equal(7, machine.ReadRegister(Archi16Machine.RegisterA));
        Assert.Equal(123, machine.ReadRegister(Archi16Machine.RegisterB));
        Assert.Equal(1000, machine.ReadRegister(Archi16Machine.RegisterC));
        Assert.Equal(1, machine.ReadRegister(Archi16Machine.RegisterX));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegisterY));
        Assert.Equal(0x1234, machine.DebugRegister);
        Assert.Equal(3, machine.Alarm);
        Assert.True(machine.ChargeEnabled);
        Assert.Equal(1, machine.JumpCharge);
        Assert.Equal(7, machine.ReadPort(Archi16Machine.TickPort));
        Assert.Equal(123, machine.ReadPort(Archi16Machine.SpeedPort));
        Assert.Equal(1000, machine.ReadPort(Archi16Machine.FuelPort));
        Assert.Equal(1, machine.ReadPort(Archi16Machine.DockedPort));
        Assert.Equal(1, machine.ReadPort(Archi16Machine.JumpChargePort));
        Assert.Equal(1, machine.ReadPort(Archi16Machine.ChargeEnablePort));
        Assert.Equal(3, machine.ReadPort(Archi16Machine.AlarmPort));
        Assert.Equal(0x1234, machine.ReadPort(Archi16Machine.DebugPort));
        Assert.Equal(0, machine.ReadPort(99));

        // Даже на остановленном CPU входы защёлкиваются, а устройство зарядки обновляется один раз за Step.
        machine.Step(new Archi16Inputs(Tick: 9, Speed: 55, FuelPermille: 250, Docked: 0));

        Assert.Equal(9, machine.ReadPort(Archi16Machine.TickPort));
        Assert.Equal(55, machine.ReadPort(Archi16Machine.SpeedPort));
        Assert.Equal(250, machine.ReadPort(Archi16Machine.FuelPort));
        Assert.Equal(0, machine.ReadPort(Archi16Machine.DockedPort));
        Assert.Equal(2, machine.JumpCharge);
        Assert.Equal(7, machine.ReadRegister(Archi16Machine.RegisterA));
    }

    [Fact]
    public void Charge_TicksOncePerStep_AndCapsAtMax()
    {
        Archi16Machine machine = LoadSource("""
            OUT 5, 1
            wait_loop:
                WAIT
                JMP wait_loop
            """);

        machine.Step(default);

        Assert.True(machine.ChargeEnabled);
        Assert.Equal(1, machine.JumpCharge);
        Assert.Equal(3UL, machine.Cycles);

        for (int i = 0; i < 1005; i++)
        {
            machine.Step(default);
        }

        Assert.Equal(Archi16Machine.MaxJumpCharge, machine.JumpCharge);
        Assert.True(machine.ChargeEnabled);

        for (int i = 0; i < 5; i++)
        {
            machine.Step(default);
        }

        Assert.Equal(Archi16Machine.MaxJumpCharge, machine.JumpCharge);
        Assert.False(machine.Faulted);
    }

    [Fact]
    public void Charge_Disabled_DoesNotIncrement()
    {
        Archi16Machine machine = LoadSource("""
            OUT 5, 1
            WAIT
            OUT 5, 0
            WAIT
            HLT
            """);

        machine.Step(default);
        Assert.Equal(1, machine.JumpCharge);
        Assert.True(machine.ChargeEnabled);

        machine.Step(default);
        Assert.Equal(1, machine.JumpCharge);
        Assert.False(machine.ChargeEnabled);

        machine.Step(default);
        Assert.True(machine.Halted);
        Assert.Equal(1, machine.JumpCharge);

        machine.Step(default);
        Assert.Equal(1, machine.JumpCharge);
    }

    [Fact]
    public void BuiltIn_Registry_ExposesNamesAndIds()
    {
        Assert.Equal(6, Archi16Programs.Count);
        Assert.Equal(Archi16Programs.Count, Archi16Programs.Names.Count);
        Assert.Equal(Archi16Programs.Count, Archi16Programs.TeletextNames.Count);
        Assert.Equal("ПРП-1 Заряд", Archi16Programs.Names[0]);
        Assert.Equal("Тест экрана", Archi16Programs.Names[1]);
        Assert.Equal("Сторож", Archi16Programs.Names[2]);
        Assert.Equal("Диагностика", Archi16Programs.Names[3]);
        Assert.Equal("Секундомер", Archi16Programs.Names[4]);
        Assert.Equal("Осциллограф", Archi16Programs.Names[5]);
        Assert.Equal("Сторож", Archi16Programs.GetName(2));
        Assert.Equal("DIAG-16", Archi16Programs.GetAsciiName(3));
        Assert.Equal("TIMER-16", Archi16Programs.GetAsciiName(4));
        Assert.Equal("SCOPE-16", Archi16Programs.GetAsciiName(5));
        Assert.All(Archi16Programs.TeletextNames, name =>
        {
            Assert.All(name, symbol => Assert.InRange(symbol, (char)32, (char)126));
        });
        Assert.Equal(string.Empty, Archi16Programs.GetName(42));
        Assert.Equal(string.Empty, Archi16Programs.GetAsciiName(-1));
        Assert.Equal(string.Empty, Archi16Programs.GetAsciiName(42));
        Assert.True(Archi16Programs.TryGet(0, out Archi16Program program));
        Assert.Equal("ПРП-1 Заряд", program.Name);
        Assert.False(Archi16Programs.TryGet(42, out _));
        Assert.False(Archi16Programs.TryGet(-1, out _));
    }

    [Fact]
    public void BuiltIn_Firmwares_LoadAndRunWithoutFault()
    {
        var inputs = new Archi16Inputs(Tick: 1, Speed: 100, FuelPermille: 500, Docked: 1);

        for (int programId = 0; programId < Archi16Programs.Count; programId++)
        {
            var machine = new Archi16Machine();
            Assert.True(machine.TryLoadBuiltIn(programId));
            Assert.Equal(programId, machine.LoadedProgramId);
            Assert.Equal(Archi16Programs.GetName(programId), machine.LoadedProgramName);

            machine.Run();
            machine.Step(inputs);
            machine.Step(inputs);

            Archi16Snapshot snapshot = machine.CaptureSnapshot();
            Assert.False(snapshot.Faulted);
            Assert.Equal(Archi16Machine.ScreenRows, snapshot.ScreenLines.Length);
            Assert.All(snapshot.ScreenLines, line => Assert.Equal(Archi16Machine.ScreenColumns, line.Length));
            Assert.Equal(Archi16Machine.ScreenCellCount, snapshot.ScreenAttributes.Length);

            Assert.Contains(snapshot.ScreenLines, line => line != new string(' ', Archi16Machine.ScreenColumns));
            Assert.True(machine.PeekRam(0x0E00) != 0 || machine.PeekRam(0x0E01) != 0);
        }
    }

    [Fact]
    public void BuiltIn_ChargeFirmware_ReachesFullAndDisablesCharge()
    {
        var machine = new Archi16Machine();
        Assert.True(machine.TryLoadBuiltIn(0));
        var inputs = new Archi16Inputs(Tick: 1, Speed: 12, FuelPermille: 840, Docked: 1);

        machine.Step(inputs);

        Assert.True(machine.ChargeEnabled);
        Assert.Equal(1, machine.JumpCharge);
        Assert.Equal(0, machine.Alarm);

        Archi16Snapshot first = machine.CaptureSnapshot();
        Assert.Contains("84%", first.ScreenLines[2]);
        Assert.EndsWith("12", first.ScreenLines[2].TrimEnd());
        Assert.StartsWith("DOCKED: YES", first.ScreenLines[3]);
        Assert.Contains("[..........]", first.ScreenLines[4]);
        Assert.Contains("0%", first.ScreenLines[4]);
        Assert.StartsWith("STATUS: CHARGING", first.ScreenLines[5]);

        int steps = 1;
        while (steps < 1200 && !(machine.JumpCharge >= Archi16Machine.MaxJumpCharge && !machine.ChargeEnabled))
        {
            machine.Step(inputs);
            steps++;
        }

        Assert.True(steps < 1200, $"Прошивка не завершила зарядку за {steps} шагов.");
        Archi16Snapshot full = machine.CaptureSnapshot();
        Assert.False(full.Faulted);
        Assert.Equal(Archi16Machine.MaxJumpCharge, full.JumpCharge);
        Assert.False(full.ChargeEnabled);
        Assert.Equal(0, full.Alarm);
        Assert.Contains("[##########]", full.ScreenLines[4]);
        Assert.Contains("100%", full.ScreenLines[4]);
        Assert.StartsWith("STATUS: READY TO JUMP", full.ScreenLines[5]);
        Assert.Contains("84%", full.ScreenLines[2]);
        Assert.StartsWith("DOCKED: YES", full.ScreenLines[3]);
        Assert.Contains("CHARGING", string.Join("\n", first.ScreenLines));
        Assert.DoesNotContain("READY TO JUMP", string.Join("\n", first.ScreenLines));
        Assert.Equal(Archi16Machine.MaxJumpCharge, machine.ReadPort(Archi16Machine.JumpChargePort));

        ulong cyclesBefore = machine.Cycles;
        for (int i = 0; i < 5; i++)
        {
            machine.Step(inputs);
        }

        Assert.Equal(Archi16Machine.MaxJumpCharge, machine.JumpCharge);
        Assert.False(machine.ChargeEnabled);
        Assert.True(machine.Cycles > cyclesBefore);
    }

    [Fact]
    public void BuiltIn_WatchdogFirmware_SetsAlarmAboveSpeedLimit()
    {
        var machine = new Archi16Machine();
        Assert.True(machine.TryLoadBuiltIn(2));

        machine.Step(new Archi16Inputs(Tick: 1, Speed: 600, FuelPermille: 500, Docked: 0));

        Archi16Snapshot alarm = machine.CaptureSnapshot();
        Assert.False(alarm.Faulted);
        Assert.Equal(2, alarm.Alarm);
        Assert.False(alarm.ChargeEnabled);
        Assert.Equal(0, alarm.JumpCharge);
        Assert.StartsWith("STATUS: ALARM: SPEED LIMIT", alarm.ScreenLines[2]);
        Assert.Contains("600", alarm.ScreenLines[3]);
        Assert.Contains("50%", alarm.ScreenLines[3]);
        Assert.Equal((byte)0x4F, alarm.ScreenAttributes[2 * Archi16Machine.ScreenColumns + 8]);

        machine.Step(new Archi16Inputs(Tick: 2, Speed: 500, FuelPermille: 250, Docked: 0));

        Archi16Snapshot normal = machine.CaptureSnapshot();
        Assert.False(normal.Faulted);
        Assert.Equal(0, normal.Alarm);
        Assert.False(normal.ChargeEnabled);
        Assert.Equal(0, normal.JumpCharge);
        Assert.StartsWith("STATUS: OK", normal.ScreenLines[2]);
        Assert.Contains("500", normal.ScreenLines[3]);
        Assert.Contains("25%", normal.ScreenLines[3]);
        Assert.Equal((byte)0x0A, normal.ScreenAttributes[2 * Archi16Machine.ScreenColumns + 8]);
        Assert.Contains("WATCHDOG", normal.ScreenLines[0]);
    }

    [Fact]
    public void BuiltIn_InvalidLoad_ReturnsFalseAndKeepsState()
    {
        var machine = new Archi16Machine();
        Assert.False(machine.TryLoadBuiltIn(99));
        Assert.False(machine.TryLoadBuiltIn(-1));
        Assert.Equal(-1, machine.LoadedProgramId);

        Assert.True(machine.TryLoadBuiltIn(0));
        machine.Step(new Archi16Inputs(Tick: 1, Speed: 10, FuelPermille: 500, Docked: 0));
        Archi16Snapshot before = machine.CaptureSnapshot();

        Assert.False(machine.TryLoadBuiltIn(99));

        Archi16Snapshot after = machine.CaptureSnapshot();
        Assert.Equal(0, machine.LoadedProgramId);
        AssertSnapshotsEqual(before, after);
    }

    [Fact]
    public void Determinism_RepeatRuns_ProduceIdenticalSnapshots()
    {
        var first = new Archi16Machine();
        var second = new Archi16Machine();
        Assert.True(first.TryLoadBuiltIn(0));
        Assert.True(second.TryLoadBuiltIn(0));

        const int Steps = 37;
        for (int i = 0; i < Steps; i++)
        {
            var inputs = new Archi16Inputs(
                Tick: (ushort)i,
                Speed: (ushort)(i * 7),
                FuelPermille: (ushort)((i * 37) % 1001),
                Docked: (ushort)(i % 2));
            first.Step(inputs);
            second.Step(inputs);
        }

        Archi16Snapshot firstSnapshot = first.CaptureSnapshot();
        Archi16Snapshot secondSnapshot = second.CaptureSnapshot();
        AssertSnapshotsEqual(firstSnapshot, secondSnapshot);
        Assert.False(firstSnapshot.Faulted);
        Assert.True(firstSnapshot.Cycles > 0);

        first.Reset();
        Assert.True(first.TryLoadBuiltIn(0));
        for (int i = 0; i < Steps; i++)
        {
            var inputs = new Archi16Inputs(
                Tick: (ushort)i,
                Speed: (ushort)(i * 7),
                FuelPermille: (ushort)((i * 37) % 1001),
                Docked: (ushort)(i % 2));
            first.Step(inputs);
        }

        AssertSnapshotsEqual(firstSnapshot, first.CaptureSnapshot());
    }

    [Fact]
    public void LoadProgram_TooLargeOrNull_Throws()
    {
        var machine = new Archi16Machine();

        Assert.Throws<ArgumentNullException>(() => machine.LoadProgram(0, null!));
        Assert.Throws<ArgumentException>(() => machine.LoadProgram(
            0,
            new Archi16Program("big", new ushort[Archi16Machine.RamSize + 1])));
        Assert.Equal(-1, machine.LoadedProgramId);
        Assert.Equal(0UL, machine.Cycles);

        Assert.True(machine.TryLoadBuiltIn(0));
        machine.Step(new Archi16Inputs(1, 10, 500, 0));
        Archi16Snapshot before = machine.CaptureSnapshot();

        Assert.Throws<ArgumentException>(() => machine.LoadProgram(
            3,
            new Archi16Program("big", new ushort[Archi16Machine.RamSize + 1])));

        AssertSnapshotsEqual(before, machine.CaptureSnapshot());
    }

    [Fact]
    public void Reset_ClearsAllState()
    {
        var fresh = new Archi16Machine();
        Archi16Snapshot freshSnapshot = fresh.CaptureSnapshot();

        var machine = new Archi16Machine();
        machine.LoadProgram(5, Archi16Assembler.Assemble("dirty", """
            MOV A, 42
            MOV [0x0E00], 0x1E41
            OUT 7, 0xBEEF
            OUT 6, 2
            OUT 5, 1
            HLT
            """));
        machine.Step(new Archi16Inputs(5, 100, 750, 1));
        Assert.True(machine.Halted);
        Assert.Equal(1, machine.JumpCharge);

        machine.Reset();
        Archi16Snapshot resetSnapshot = machine.CaptureSnapshot();

        AssertSnapshotsEqual(freshSnapshot, resetSnapshot);
        Assert.Equal(0, machine.PeekRam(0x100));
        Assert.Equal(0, machine.DebugRegister);
        Assert.Equal(0, machine.ReadPort(Archi16Machine.SpeedPort));
    }

    [Fact]
    public void MemoryQueries_OutOfRange_ReturnZero()
    {
        var machine = new Archi16Machine();
        machine.LoadProgram(0, Archi16Assembler.Assemble("mem", """
            MOV A, 9
            MOV [0x10], 0x4321
            HLT
            """));
        machine.Step(default);

        Assert.Equal(0, machine.PeekRam(-1));
        Assert.Equal(0, machine.PeekRam(Archi16Machine.RamSize));
        Assert.Equal(0x4321, machine.PeekRam(0x10));
        Assert.Equal(0, machine.ReadRegister(-1));
        Assert.Equal(0, machine.ReadRegister(Archi16Machine.RegistersCount));
        Assert.Equal(9, machine.ReadRegister(Archi16Machine.RegisterA));
    }

    [Fact]
    public void Run_WithoutProgram_DoesNothing()
    {
        var machine = new Archi16Machine();

        machine.Run();
        machine.Stop();

        Assert.Equal(-1, machine.LoadedProgramId);
        Assert.Equal(string.Empty, machine.LoadedProgramName);
        Assert.Equal((ushort)0, machine.Pc);

        var fresh = new Archi16Machine();
        fresh.Run();
        Assert.False(fresh.Halted);
        Assert.False(fresh.Faulted);
        fresh.Step(default, 0);
        Assert.Equal(0UL, fresh.Cycles);
        Assert.Equal(0, fresh.JumpCharge);
    }

    private static Archi16Machine LoadSource(string source)
    {
        var machine = new Archi16Machine();
        machine.LoadProgram(1, Archi16Assembler.Assemble("test", source));
        return machine;
    }

    private static void RunToHalt(Archi16Machine machine)
    {
        machine.Run();
        for (int i = 0; i < 64 && !machine.Halted && !machine.Faulted; i++)
        {
            machine.Step(default);
        }
    }

    private static void AssertAssembleError(string source, int expectedLine)
    {
        FormatException error = Assert.Throws<FormatException>(() => Archi16Assembler.Assemble("bad", source));
        Assert.Contains($"Строка {expectedLine}", error.Message);
    }

    private static void AssertSnapshotsEqual(Archi16Snapshot expected, Archi16Snapshot actual)
    {
        Assert.Equal(expected.Registers, actual.Registers);
        Assert.Equal(expected.Pc, actual.Pc);
        Assert.Equal(expected.Halted, actual.Halted);
        Assert.Equal(expected.Faulted, actual.Faulted);
        Assert.Equal(expected.Cycles, actual.Cycles);
        Assert.Equal(expected.LoadedProgramId, actual.LoadedProgramId);
        Assert.Equal(expected.LoadedProgramName, actual.LoadedProgramName);
        Assert.Equal(expected.JumpCharge, actual.JumpCharge);
        Assert.Equal(expected.ChargeEnabled, actual.ChargeEnabled);
        Assert.Equal(expected.Alarm, actual.Alarm);
        Assert.Equal(expected.ScreenLines, actual.ScreenLines);
        Assert.Equal(expected.ScreenAttributes, actual.ScreenAttributes);
    }
}
