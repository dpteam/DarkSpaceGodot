using System.Globalization;

namespace DarkSpace.Core.Computers;

/// <summary>Входные сигналы, защёлкиваемые БЦВМ «Архитектор-16» на один вызов <see cref="Archi16Machine.Step"/>.</summary>
/// <param name="Tick">Номер такта симуляции (порт 0).</param>
/// <param name="Speed">Скорость корабля в игровых единицах (порт 1).</param>
/// <param name="FuelPermille">Запас топлива в промилле, 0..1000 (порт 2); значения вне диапазона ограничиваются.</param>
/// <param name="Docked">Признак стыковки (порт 3): 0 — в полёте, любое ненулевое значение — стыковка.</param>
public readonly record struct Archi16Inputs(ushort Tick, ushort Speed, ushort FuelPermille, ushort Docked);

/// <summary>
/// Детерминированная 16-разрядная бортовая ЭВМ «Архитектор-16» с фиксированной 4-словной инструкцией.
/// </summary>
/// <remarks>
/// Машина не зависит от движка и реального времени: каждый вызов <see cref="Step"/> выполняет
/// не больше заданного бюджета тактов, а единственный источник изменений — защёлкнутые входные
/// сигналы и содержимое RAM. Экран отображается в окно RAM [<see cref="ScreenBase"/>; <see cref="ScreenEnd"/>).
/// </remarks>
public sealed class Archi16Machine
{
    /// <summary>Количество регистров общего назначения (A, B, C, X, Y, Z, I, J).</summary>
    public const int RegistersCount = 8;

    /// <summary>Размер оперативной памяти в 16-разрядных словах.</summary>
    public const int RamSize = 4096;

    /// <summary>Начальный адрес окна экрана в RAM (32x12 знаковых клеток).</summary>
    public const int ScreenBase = 0x0E00;

    /// <summary>Число столбцов экрана.</summary>
    public const int ScreenColumns = 32;

    /// <summary>Число строк экрана.</summary>
    public const int ScreenRows = 12;

    /// <summary>Число клеток экрана (32 * 12).</summary>
    public const int ScreenCellCount = ScreenColumns * ScreenRows;

    /// <summary>Адрес сразу после окна экрана в RAM.</summary>
    public const int ScreenEnd = ScreenBase + ScreenCellCount;

    /// <summary>Бюджет тактов CPU на один такт симуляции по умолчанию.</summary>
    public const int CyclesPerTick = 1600;

    /// <summary>Максимальный заряд прыжкового конденсатора.</summary>
    public const int MaxJumpCharge = 1000;

    /// <summary>Максимальная глубина внутреннего стека вызовов CALL/RET.</summary>
    public const int CallStackDepth = 16;

    /// <summary>Порт 0: защёлкнутый номер такта симуляции (только чтение).</summary>
    public const ushort TickPort = 0;

    /// <summary>Порт 1: защёлкнутая скорость корабля (только чтение).</summary>
    public const ushort SpeedPort = 1;

    /// <summary>Порт 2: защёлкнутый запас топлива в промилле, 0..1000 (только чтение).</summary>
    public const ushort FuelPort = 2;

    /// <summary>Порт 3: защёлкнутый признак стыковки 0/1 (только чтение).</summary>
    public const ushort DockedPort = 3;

    /// <summary>Порт 4: текущий заряд прыжкового конденсатора, 0..1000 (только чтение).</summary>
    public const ushort JumpChargePort = 4;

    /// <summary>Порт 5: разрешение зарядки конденсатора (чтение/запись).</summary>
    public const ushort ChargeEnablePort = 5;

    /// <summary>Порт 6: уровень тревоги 0..3 (чтение/запись).</summary>
    public const ushort AlarmPort = 6;

    /// <summary>Порт 7: отладочный регистр для тестов и UI (чтение/запись).</summary>
    public const ushort DebugPort = 7;

    /// <summary>Код операции NOP.</summary>
    public const ushort OpcodeNop = 0;

    /// <summary>Код операции MOV dst, src.</summary>
    public const ushort OpcodeMov = 1;

    /// <summary>Код операции ADD dst, src.</summary>
    public const ushort OpcodeAdd = 2;

    /// <summary>Код операции SUB dst, src.</summary>
    public const ushort OpcodeSub = 3;

    /// <summary>Код операции MUL dst, src.</summary>
    public const ushort OpcodeMul = 4;

    /// <summary>Код операции DIV dst, src.</summary>
    public const ushort OpcodeDiv = 5;

    /// <summary>Код операции MOD dst, src.</summary>
    public const ushort OpcodeMod = 6;

    /// <summary>Код операции AND dst, src.</summary>
    public const ushort OpcodeAnd = 7;

    /// <summary>Код операции OR dst, src.</summary>
    public const ushort OpcodeOr = 8;

    /// <summary>Код операции XOR dst, src.</summary>
    public const ushort OpcodeXor = 9;

    /// <summary>Код операции SHL dst, src.</summary>
    public const ushort OpcodeShl = 10;

    /// <summary>Код операции SHR dst, src.</summary>
    public const ushort OpcodeShr = 11;

    /// <summary>Код операции NOT dst.</summary>
    public const ushort OpcodeNot = 12;

    /// <summary>Код операции NEG dst.</summary>
    public const ushort OpcodeNeg = 13;

    /// <summary>Код операции CMP a, b.</summary>
    public const ushort OpcodeCmp = 14;

    /// <summary>Код операции JMP addr.</summary>
    public const ushort OpcodeJmp = 15;

    /// <summary>Код операции JZ addr.</summary>
    public const ushort OpcodeJz = 16;

    /// <summary>Код операции JNZ addr.</summary>
    public const ushort OpcodeJnz = 17;

    /// <summary>Код операции JL addr.</summary>
    public const ushort OpcodeJl = 18;

    /// <summary>Код операции JG addr.</summary>
    public const ushort OpcodeJg = 19;

    /// <summary>Код операции JB addr.</summary>
    public const ushort OpcodeJb = 20;

    /// <summary>Код операции JA addr.</summary>
    public const ushort OpcodeJa = 21;

    /// <summary>Код операции IN dst, port.</summary>
    public const ushort OpcodeIn = 22;

    /// <summary>Код операции OUT port, src.</summary>
    public const ushort OpcodeOut = 23;

    /// <summary>Код операции WAIT.</summary>
    public const ushort OpcodeWait = 24;

    /// <summary>Код операции HLT.</summary>
    public const ushort OpcodeHlt = 25;

    /// <summary>Код операции CALL addr.</summary>
    public const ushort OpcodeCall = 26;

    /// <summary>Код операции RET.</summary>
    public const ushort OpcodeRet = 27;

    /// <summary>Режим операнда: непосредственное значение.</summary>
    public const int ModeImmediate = 0;

    /// <summary>Режим операнда: регистр (номер регистра в значении операнда).</summary>
    public const int ModeRegister = 1;

    /// <summary>Режим операнда: память по абсолютному адресу.</summary>
    public const int ModeMemoryAbsolute = 2;

    /// <summary>Режим операнда: память по адресу, хранящемуся в регистре с указанным номером.</summary>
    public const int ModeRegisterIndirect = 3;

    /// <summary>Индекс регистра A.</summary>
    public const int RegisterA = 0;

    /// <summary>Индекс регистра B.</summary>
    public const int RegisterB = 1;

    /// <summary>Индекс регистра C.</summary>
    public const int RegisterC = 2;

    /// <summary>Индекс регистра X.</summary>
    public const int RegisterX = 3;

    /// <summary>Индекс регистра Y.</summary>
    public const int RegisterY = 4;

    /// <summary>Индекс регистра Z.</summary>
    public const int RegisterZ = 5;

    /// <summary>Индекс регистра I.</summary>
    public const int RegisterI = 6;

    /// <summary>Индекс регистра J.</summary>
    public const int RegisterJ = 7;

    private const int InstructionWords = 4;
    private const int MaxAlarmLevel = 3;
    private const int MaxFuelPermille = 1000;
    private const int BlankCharCode = 32;
    private const int FirstPrintableChar = 32;
    private const int LastPrintableChar = 126;
    private const int DefaultAttribute = 0x0A;
    private const int CharMask = 0x00FF;
    private const int LowNibbleMask = 15;
    private const ushort BlankScreenCell = (ushort)((DefaultAttribute << 8) | BlankCharCode);

    private readonly ushort[] _ram = new ushort[RamSize];
    private readonly ushort[] _registers = new ushort[RegistersCount];
    private readonly ushort[] _callStack = new ushort[CallStackDepth];
    private readonly Archi16Terminal _terminal = new();

    private int _stackPointer;
    private ushort _pc;
    private bool _halted;
    private bool _faulted;
    private bool _zero;
    private bool _carry;
    private bool _negative;
    private ulong _cycles;
    private int _loadedProgramId = -1;
    private string _loadedProgramName = string.Empty;
    private int _jumpCharge;
    private bool _chargeEnabled;
    private int _alarm;
    private ushort _debugPort;
    private ushort _tickInput;
    private ushort _speedInput;
    private ushort _fuelInput;
    private ushort _dockedInput;

    /// <summary>Создаёт пустую машину в состоянии после <see cref="Reset"/>.</summary>
    public Archi16Machine()
    {
        Reset();
    }

    /// <summary>Идентификатор загруженной программы или -1, если программа не загружена.</summary>
    public int LoadedProgramId => _loadedProgramId;

    /// <summary>Имя загруженной программы или пустая строка.</summary>
    public string LoadedProgramName => _loadedProgramName;

    /// <summary>Остановлена ли машина (инструкция HLT или <see cref="Stop"/>).</summary>
    public bool Halted => _halted;

    /// <summary>Зафиксирована ли аппаратная ошибка (недопустимый код операции, регистр или стек).</summary>
    public bool Faulted => _faulted;

    /// <summary>Суммарное число тактов CPU, потраченных с момента последнего сброса.</summary>
    public ulong Cycles => _cycles;

    /// <summary>Текущий счётчик инструкций (адрес в словах).</summary>
    public ushort Pc => _pc;

    /// <summary>Текущий заряд прыжкового конденсатора, 0..1000.</summary>
    public int JumpCharge => _jumpCharge;

    /// <summary>Разрешена ли зарядка прыжкового конденсатора.</summary>
    public bool ChargeEnabled => _chargeEnabled;

    /// <summary>Текущий уровень тревоги, 0..3.</summary>
    public int Alarm => _alarm;

    /// <summary>Значение отладочного порта.</summary>
    public ushort DebugRegister => _debugPort;

    /// <summary>Телетерминал с загрузкой, страницами, историей команд и строкой статуса.</summary>
    public Archi16Terminal Terminal => _terminal;

    /// <summary>Полностью сбрасывает состояние машины: регистры, флаги, PC, стек, RAM, экран, порты и счётчики.</summary>
    public void Reset()
    {
        ResetCore(resetTerminal: true);
    }

    private void ResetCore(bool resetTerminal)
    {
        Array.Clear(_registers);
        Array.Clear(_callStack);
        _stackPointer = 0;
        _pc = 0;
        _halted = false;
        _faulted = false;
        _zero = false;
        _carry = false;
        _negative = false;
        _cycles = 0;
        _loadedProgramId = -1;
        _loadedProgramName = string.Empty;
        _jumpCharge = 0;
        _chargeEnabled = false;
        _alarm = 0;
        _debugPort = 0;
        _tickInput = 0;
        _speedInput = 0;
        _fuelInput = 0;
        _dockedInput = 0;

        Array.Clear(_ram);
        for (int address = ScreenBase; address < ScreenEnd; address++)
        {
            _ram[address] = BlankScreenCell;
        }

        if (resetTerminal)
        {
            _terminal.Reset();
        }
    }

    /// <summary>
    /// Сбрасывает процессор и RAM и копирует слова программы с адреса 0. Прокрутка терминала
    /// (загрузочный текст, история команд) сохраняется, а экран переходит к прошивке.
    /// </summary>
    /// <param name="programId">Идентификатор программы для снимков и UI.</param>
    /// <param name="program">Загружаемая программа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="program"/> равен null.</exception>
    /// <exception cref="ArgumentException">Если массив слов программы пуст (null) или длиннее <see cref="RamSize"/>.</exception>
    public void LoadProgram(int programId, Archi16Program program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Words is null)
        {
            throw new ArgumentException("Программа не содержит массива слов.", nameof(program));
        }

        if (program.Words.Length > RamSize)
        {
            throw new ArgumentException(
                $"Размер программы {program.Words.Length} превышает объём памяти {RamSize} слов.",
                nameof(program));
        }

        ResetCore(resetTerminal: false);
        _loadedProgramId = programId;
        _loadedProgramName = program.Name ?? string.Empty;

        // Экран хранится прямо в окне RAM, поэтому копирование слов в это окно сразу обновляет клетки экрана.
        Array.Copy(program.Words, _ram, program.Words.Length);
        _terminal.EnterProgram();
    }

    /// <summary>Загружает встроенную прошивку по её идентификатору.</summary>
    /// <param name="programId">Идентификатор встроенной прошивки.</param>
    /// <returns><c>true</c>, если прошивка найдена и загружена; иначе <c>false</c> (состояние машины не меняется).</returns>
    public bool TryLoadBuiltIn(int programId)
    {
        if (!Archi16Programs.TryGet(programId, out Archi16Program program))
        {
            return false;
        }

        LoadProgram(programId, program);
        return true;
    }

    /// <summary>
    /// Перезапускает загруженную программу с адреса 0, не очищая RAM, экран, порты и счётчики тактов.
    /// </summary>
    public void Run()
    {
        if (_loadedProgramId < 0)
        {
            return;
        }

        _halted = false;
        _faulted = false;
        _pc = 0;
        _stackPointer = 0;
        Array.Clear(_callStack);
        _terminal.EnterProgram();
    }

    /// <summary>Останавливает выполнение программы до следующего вызова <see cref="Run"/>.</summary>
    /// <remarks>
    /// Видимый экран прошивки копируется в прокрутку терминала, после чего терминал показывает
    /// приглашение: так игрок видит и последний кадр прошивки, и строку ввода.
    /// </remarks>
    public void Stop()
    {
        if (_terminal.Mode == Archi16TerminalMode.Program)
        {
            _terminal.CaptureProgramScreen(_ram);
        }

        _halted = true;
        _terminal.EnterShell();
    }

    /// <summary>Передаёт клавишу телетерминалу и применяет запрошенные эффекты (загрузка прошивки, остановка).</summary>
    /// <param name="key">Печатный ASCII (32..126) или служебный код из <see cref="Archi16Keys"/>.</param>
    /// <returns><c>true</c>, если клавиша обработана терминалом.</returns>
    /// <remarks>
    /// Единственный путь ввода терминала: UI отправляет клавиши командой <c>ComputerKeyCommand</c>,
    /// поэтому состояние мира меняется только через очередь команд и остаётся детерминированным.
    /// </remarks>
    public bool HandleTerminalKey(int key)
    {
        Archi16TerminalInputResult result = _terminal.HandleKey(key);
        if (result.LoadProgramId >= 0 && !TryLoadBuiltIn(result.LoadProgramId))
        {
            string message = "? LOAD FAILED " + result.LoadProgramId.ToString(CultureInfo.InvariantCulture);
            _terminal.WriteLine(message, Archi16Terminal.ErrorAttribute);
        }

        if (result.StopRequested)
        {
            Stop();
        }

        return result.Consumed;
    }

    /// <summary>
    /// Защёлкивает входные сигналы, выполняет не больше <paramref name="cycleBudget"/> тактов CPU
    /// и обновляет устройства (заряд конденсатора) ровно один раз за вызов.
    /// </summary>
    /// <param name="inputs">Входные сигналы такта симуляции.</param>
    /// <param name="cycleBudget">Максимальное число тактов CPU за вызов; должно быть неотрицательным.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="cycleBudget"/> меньше нуля.</exception>
    public void Step(Archi16Inputs inputs, int cycleBudget = CyclesPerTick)
    {
        if (cycleBudget < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cycleBudget), cycleBudget, "Бюджет тактов не может быть отрицательным.");
        }

        _speedInput = inputs.Speed;
        _tickInput = inputs.Tick;
        _fuelInput = (ushort)Math.Clamp((int)inputs.FuelPermille, 0, MaxFuelPermille);
        _dockedInput = inputs.Docked != 0 ? (ushort)1 : (ushort)0;

        int remaining = cycleBudget;
        while (!_halted && !_faulted)
        {
            ushort opcode = PeekRam(_pc);
            ushort modes = PeekRam(unchecked((ushort)(_pc + 1)));
            ushort aValue = PeekRam(unchecked((ushort)(_pc + 2)));
            ushort bValue = PeekRam(unchecked((ushort)(_pc + 3)));

            int cost = GetCycleCost(opcode);
            if (remaining < cost)
            {
                // Инструкцию не начинаем, если бюджет исчерпан: PC и такты не меняются.
                break;
            }

            int aMode = modes & 3;
            int bMode = (modes >> 2) & 3;
            bool yielded = Execute(opcode, aMode, bMode, aValue, bValue);
            _cycles += (ulong)cost;
            remaining -= cost;

            if (yielded)
            {
                break;
            }
        }

        // Устройства обновляются после CPU ровно один раз за вызов Step, даже если CPU простаивает.
        if (_chargeEnabled && _jumpCharge < MaxJumpCharge)
        {
            _jumpCharge++;
        }

        // Терминал обновляет загрузку/курсор и в режимах Boot/Shell рисует сетку;
        // в режиме Program экран прошивки не трогается (совместимость golden-снимков).
        var status = new Archi16TerminalStatus(
            _tickInput,
            _speedInput,
            _fuelInput,
            _dockedInput != 0,
            _loadedProgramId,
            _halted,
            _faulted,
            _jumpCharge,
            _alarm,
            _cycles);
        _terminal.Update(_ram, status);
    }

    /// <summary>Создаёт глубокую копию состояния машины для сохранения и UI.</summary>
    /// <returns>Снимок с новыми массивами регистров, строк и атрибутов экрана.</returns>
    public Archi16Snapshot CaptureSnapshot()
    {
        var registers = new ushort[RegistersCount];
        Array.Copy(_registers, registers, RegistersCount);

        var lines = new string[ScreenRows];
        var attributes = new byte[ScreenCellCount];
        var lineChars = new char[ScreenColumns];

        for (int row = 0; row < ScreenRows; row++)
        {
            for (int column = 0; column < ScreenColumns; column++)
            {
                int cellIndex = row * ScreenColumns + column;
                ushort cell = _ram[ScreenBase + cellIndex];
                int charCode = cell & CharMask;
                bool printable = charCode >= FirstPrintableChar && charCode <= LastPrintableChar;
                lineChars[column] = printable ? (char)charCode : ' ';
                attributes[cellIndex] = (byte)(cell >> 8);
            }

            lines[row] = new string(lineChars);
        }

        return new Archi16Snapshot(
            registers,
            _pc,
            _halted,
            _faulted,
            _cycles,
            _loadedProgramId,
            _loadedProgramName,
            _jumpCharge,
            _chargeEnabled,
            _alarm,
            lines,
            attributes);
    }

    /// <summary>Читает слово RAM по адресу; для адреса вне диапазона возвращает 0.</summary>
    /// <param name="address">Адрес в словах.</param>
    /// <returns>Слово памяти или 0, если адрес вне [0; <see cref="RamSize"/>).</returns>
    public ushort PeekRam(int address)
    {
        if ((uint)address >= RamSize)
        {
            return 0;
        }

        return _ram[address];
    }

    /// <summary>Читает регистр по индексу; для индекса вне диапазона возвращает 0.</summary>
    /// <param name="index">Индекс регистра 0..7 (A, B, C, X, Y, Z, I, J).</param>
    /// <returns>Значение регистра или 0.</returns>
    public ushort ReadRegister(int index)
    {
        if ((uint)index >= RegistersCount)
        {
            return 0;
        }

        return _registers[index];
    }

    /// <summary>Читает порт ввода-вывода; для неизвестного порта возвращает 0.</summary>
    /// <param name="port">Номер порта.</param>
    /// <returns>Текущее значение порта.</returns>
    public ushort ReadPort(ushort port)
    {
        switch (port)
        {
            case TickPort:
                return _tickInput;
            case SpeedPort:
                return _speedInput;
            case FuelPort:
                return _fuelInput;
            case DockedPort:
                return _dockedInput;
            case JumpChargePort:
                return (ushort)_jumpCharge;
            case ChargeEnablePort:
                return _chargeEnabled ? (ushort)1 : (ushort)0;
            case AlarmPort:
                return (ushort)_alarm;
            case DebugPort:
                return _debugPort;
            default:
                return 0;
        }
    }

    /// <summary>Записывает порт ввода-вывода; запись в порты 0..4 и неизвестные порты игнорируется.</summary>
    /// <param name="port">Номер порта.</param>
    /// <param name="value">Записываемое значение.</param>
    public void WritePort(ushort port, ushort value)
    {
        switch (port)
        {
            case ChargeEnablePort:
                _chargeEnabled = value != 0;
                break;
            case AlarmPort:
                _alarm = Math.Clamp((int)value, 0, MaxAlarmLevel);
                break;
            case DebugPort:
                _debugPort = value;
                break;
            default:
                break;
        }
    }

    private static int GetCycleCost(ushort opcode)
    {
        switch (opcode)
        {
            case OpcodeMul:
            case OpcodeShl:
            case OpcodeShr:
            case OpcodeJmp:
            case OpcodeJz:
            case OpcodeJnz:
            case OpcodeJl:
            case OpcodeJg:
            case OpcodeJb:
            case OpcodeJa:
            case OpcodeIn:
            case OpcodeOut:
            case OpcodeRet:
                return 2;
            case OpcodeCall:
                return 3;
            case OpcodeDiv:
            case OpcodeMod:
                return 4;
            default:
                // NOP, MOV, ADD, SUB, AND, OR, XOR, NOT, NEG, CMP, WAIT, HLT и недопустимые коды.
                return 1;
        }
    }

    // Возвращает true, если инструкция требует досрочно завершить текущий вызов Step (WAIT/HLT).
    private bool Execute(ushort opcode, int aMode, int bMode, ushort aValue, ushort bValue)
    {
        switch (opcode)
        {
            case OpcodeNop:
                AdvancePc();
                return false;
            case OpcodeMov:
                return ExecuteMov(aMode, aValue, bMode, bValue);
            case OpcodeAdd:
            case OpcodeSub:
            case OpcodeMul:
            case OpcodeDiv:
            case OpcodeMod:
            case OpcodeAnd:
            case OpcodeOr:
            case OpcodeXor:
            case OpcodeShl:
            case OpcodeShr:
                return ExecuteBinaryAlu(opcode, aMode, aValue, bMode, bValue);
            case OpcodeNot:
            case OpcodeNeg:
                return ExecuteUnaryAlu(opcode, aMode, aValue);
            case OpcodeCmp:
                return ExecuteCmp(aMode, aValue, bMode, bValue);
            case OpcodeJmp:
            case OpcodeJz:
            case OpcodeJnz:
            case OpcodeJl:
            case OpcodeJg:
            case OpcodeJb:
            case OpcodeJa:
                return ExecuteJump(opcode, aMode, aValue);
            case OpcodeIn:
                return ExecuteIn(aMode, aValue, bMode, bValue);
            case OpcodeOut:
                return ExecuteOut(aMode, aValue, bMode, bValue);
            case OpcodeWait:
                AdvancePc();
                return true;
            case OpcodeHlt:
                _halted = true;
                AdvancePc();
                return true;
            case OpcodeCall:
                return ExecuteCall(aMode, aValue);
            case OpcodeRet:
                return ExecuteRet();
            default:
                _faulted = true;
                return false;
        }
    }

    private bool ExecuteMov(int aMode, ushort aValue, int bMode, ushort bValue)
    {
        if (!TryReadOperand(bMode, bValue, out ushort value))
        {
            _faulted = true;
            return false;
        }

        if (!TryWriteDestination(aMode, aValue, value))
        {
            _faulted = true;
            return false;
        }

        AdvancePc();
        return false;
    }

    private bool ExecuteBinaryAlu(ushort opcode, int aMode, ushort aValue, int bMode, ushort bValue)
    {
        if (!TryReadOperand(aMode, aValue, out ushort left) ||
            !TryReadOperand(bMode, bValue, out ushort right))
        {
            _faulted = true;
            return false;
        }

        ushort result;
        switch (opcode)
        {
            case OpcodeAdd:
                uint sum = (uint)left + right;
                result = (ushort)sum;
                _carry = sum > 0xFFFF;
                break;
            case OpcodeSub:
                result = unchecked((ushort)(left - right));
                _carry = left < right;
                break;
            case OpcodeMul:
                result = unchecked((ushort)((uint)left * right));
                _carry = false;
                break;
            case OpcodeDiv:
                result = right == 0 ? (ushort)0 : (ushort)(left / right);
                _carry = false;
                break;
            case OpcodeMod:
                result = right == 0 ? (ushort)0 : (ushort)(left % right);
                _carry = false;
                break;
            case OpcodeAnd:
                result = (ushort)(left & right);
                _carry = false;
                break;
            case OpcodeOr:
                result = (ushort)(left | right);
                _carry = false;
                break;
            case OpcodeXor:
                result = (ushort)(left ^ right);
                _carry = false;
                break;
            case OpcodeShl:
                result = unchecked((ushort)(left << (right & LowNibbleMask)));
                _carry = false;
                break;
            case OpcodeShr:
                result = (ushort)(left >> (right & LowNibbleMask));
                _carry = false;
                break;
            default:
                result = 0;
                break;
        }

        SetResultFlags(result);
        if (!TryWriteDestination(aMode, aValue, result))
        {
            _faulted = true;
            return false;
        }

        AdvancePc();
        return false;
    }

    private bool ExecuteUnaryAlu(ushort opcode, int aMode, ushort aValue)
    {
        if (!TryReadOperand(aMode, aValue, out ushort operand))
        {
            _faulted = true;
            return false;
        }

        ushort result = opcode == OpcodeNot
            ? unchecked((ushort)~operand)
            : unchecked((ushort)(0 - operand));
        _carry = false;
        SetResultFlags(result);

        if (!TryWriteDestination(aMode, aValue, result))
        {
            _faulted = true;
            return false;
        }

        AdvancePc();
        return false;
    }

    private bool ExecuteCmp(int aMode, ushort aValue, int bMode, ushort bValue)
    {
        if (!TryReadOperand(aMode, aValue, out ushort left) ||
            !TryReadOperand(bMode, bValue, out ushort right))
        {
            _faulted = true;
            return false;
        }

        _zero = left == right;
        _carry = left < right;
        _negative = (short)left < (short)right;
        AdvancePc();
        return false;
    }

    private bool ExecuteJump(ushort opcode, int aMode, ushort aValue)
    {
        if (!TryReadOperand(aMode, aValue, out ushort target))
        {
            _faulted = true;
            return false;
        }

        bool take;
        switch (opcode)
        {
            case OpcodeJmp:
                take = true;
                break;
            case OpcodeJz:
                take = _zero;
                break;
            case OpcodeJnz:
                take = !_zero;
                break;
            case OpcodeJl:
                take = _negative;
                break;
            case OpcodeJg:
                take = !_zero && !_negative;
                break;
            case OpcodeJb:
                take = _carry;
                break;
            case OpcodeJa:
                take = !_zero && !_carry;
                break;
            default:
                take = false;
                break;
        }

        if (take)
        {
            _pc = target;
        }
        else
        {
            AdvancePc();
        }

        return false;
    }

    private bool ExecuteIn(int aMode, ushort aValue, int bMode, ushort bValue)
    {
        if (!TryReadOperand(bMode, bValue, out ushort port))
        {
            _faulted = true;
            return false;
        }

        ushort value = ReadPort(port);
        if (!TryWriteDestination(aMode, aValue, value))
        {
            _faulted = true;
            return false;
        }

        _carry = false;
        SetResultFlags(value);
        AdvancePc();
        return false;
    }

    private bool ExecuteOut(int aMode, ushort aValue, int bMode, ushort bValue)
    {
        if (!TryReadOperand(aMode, aValue, out ushort port) ||
            !TryReadOperand(bMode, bValue, out ushort value))
        {
            _faulted = true;
            return false;
        }

        WritePort(port, value);
        AdvancePc();
        return false;
    }

    private bool ExecuteCall(int aMode, ushort aValue)
    {
        if (!TryReadOperand(aMode, aValue, out ushort target))
        {
            _faulted = true;
            return false;
        }

        if (_stackPointer >= CallStackDepth)
        {
            _faulted = true;
            return false;
        }

        _callStack[_stackPointer] = unchecked((ushort)(_pc + InstructionWords));
        _stackPointer++;
        _pc = target;
        return false;
    }

    private bool ExecuteRet()
    {
        if (_stackPointer <= 0)
        {
            _faulted = true;
            return false;
        }

        _stackPointer--;
        _pc = _callStack[_stackPointer];
        return false;
    }

    private bool TryReadOperand(int mode, ushort operand, out ushort value)
    {
        switch (mode)
        {
            case ModeImmediate:
                value = operand;
                return true;
            case ModeRegister:
                if (!TryResolveRegister(operand, out int register))
                {
                    value = 0;
                    return false;
                }

                value = _registers[register];
                return true;
            case ModeMemoryAbsolute:
                value = PeekRam(operand);
                return true;
            case ModeRegisterIndirect:
                if (!TryResolveRegister(operand, out int pointer))
                {
                    value = 0;
                    return false;
                }

                value = PeekRam(_registers[pointer]);
                return true;
            default:
                value = 0;
                return false;
        }
    }

    private bool TryWriteDestination(int mode, ushort operand, ushort value)
    {
        switch (mode)
        {
            case ModeImmediate:
                // Запись в непосредственный операнд по контракту молча игнорируется.
                return true;
            case ModeRegister:
                if (!TryResolveRegister(operand, out int register))
                {
                    return false;
                }

                _registers[register] = value;
                return true;
            case ModeMemoryAbsolute:
                WriteRam(operand, value);
                return true;
            case ModeRegisterIndirect:
                if (!TryResolveRegister(operand, out int pointer))
                {
                    return false;
                }

                WriteRam(_registers[pointer], value);
                return true;
            default:
                return false;
        }
    }

    private static bool TryResolveRegister(ushort rawIndex, out int register)
    {
        if (rawIndex >= RegistersCount)
        {
            register = 0;
            return false;
        }

        register = rawIndex;
        return true;
    }

    private void WriteRam(int address, ushort value)
    {
        if ((uint)address >= RamSize)
        {
            return;
        }

        _ram[address] = value;
    }

    private void SetResultFlags(ushort result)
    {
        _zero = result == 0;
        _negative = (short)result < 0;
    }

    private void AdvancePc()
    {
        _pc = unchecked((ushort)(_pc + InstructionWords));
    }
}
