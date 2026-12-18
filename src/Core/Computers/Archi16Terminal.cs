using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Computers;

/// <summary>Режим работы телетерминала бортовой ЭВМ «Архитектор-16».</summary>
public enum Archi16TerminalMode
{
    /// <summary>Детерминированная загрузка (BIOS): строки проявляются по такту.</summary>
    Boot = 0,

    /// <summary>Телетерминал с приглашением, страницами и историей команд.</summary>
    Shell = 1,

    /// <summary>Экран принадлежит запущенной прошивке; терминал рисует только строку статуса.</summary>
    Program = 2,
}

/// <summary>Звуковые события терминала (необязательный хук для UI/звука).</summary>
public enum Archi16SoundCue
{
    /// <summary>События нет.</summary>
    None = 0,

    /// <summary>Строка загрузки или завершение загрузки.</summary>
    Boot = 1,

    /// <summary>Нажатие печатной клавиши или Backspace.</summary>
    Key = 2,

    /// <summary>Выполнение команды (Enter).</summary>
    Enter = 3,

    /// <summary>Ошибка команды или ввода.</summary>
    Error = 4,

    /// <summary>Переключение страницы.</summary>
    Page = 5,

    /// <summary>Запуск прошивки (переход в режим программы).</summary>
    Program = 6,

    /// <summary>Проверка звукового хука (команда BEEP).</summary>
    Beep = 7,
}

/// <summary>Коды клавиш, которые UI отправляет в терминал (печатные ASCII передаются как есть).</summary>
/// <remarks>
/// Значения 8/13/27 совпадают с ASCII (Backspace, Enter, Escape), служебные коды начинаются с 1001,
/// чтобы их нельзя было спутать с печатным символом. UI передаёт их командой <c>ComputerKeyCommand</c>.
/// </remarks>
public static class Archi16Keys
{
    /// <summary>Удалить последний символ ввода.</summary>
    public const int Backspace = 8;

    /// <summary>Выполнить введённую команду.</summary>
    public const int Enter = 13;

    /// <summary>Очистить строку ввода (первое нажатие) или выйти из терминала (UI).</summary>
    public const int Escape = 27;

    /// <summary>Предыдущая страница прокрутки.</summary>
    public const int PageUp = 1001;

    /// <summary>Следующая страница прокрутки.</summary>
    public const int PageDown = 1002;

    /// <summary>Показать справку (эквивалент команды <c>HELP</c>).</summary>
    public const int Help = 1003;

    /// <summary>Повторить загрузочную последовательность (эквивалент команды <c>BOOT</c>).</summary>
    public const int Boot = 1004;

    /// <summary>Предыдущая команда из истории.</summary>
    public const int HistoryPrevious = 1005;

    /// <summary>Следующая команда из истории.</summary>
    public const int HistoryNext = 1006;
}

/// <summary>Защёлкнутое состояние корабля и процессора для отрисовки строки статуса терминала.</summary>
/// <param name="Tick">Номер такта симуляции (младшие 16 бит).</param>
/// <param name="Speed">Скорость корабля в порту SPEED (0..1000).</param>
/// <param name="FuelPermille">Топливо в промилле (0..1000).</param>
/// <param name="Docked">Признак стыковки.</param>
/// <param name="ProgramId">Идентификатор загруженной прошивки или -1.</param>
/// <param name="Halted">Остановлен ли процессор.</param>
/// <param name="Faulted">Зафиксирован ли аппаратный сбой.</param>
/// <param name="JumpCharge">Заряд прыжкового конденсатора 0..1000.</param>
/// <param name="Alarm">Уровень тревоги 0..3.</param>
/// <param name="Cycles">Суммарные такты процессора.</param>
public readonly record struct Archi16TerminalStatus(
    ushort Tick,
    ushort Speed,
    ushort FuelPermille,
    bool Docked,
    int ProgramId,
    bool Halted,
    bool Faulted,
    int JumpCharge,
    int Alarm,
    ulong Cycles);

/// <summary>Результат обработки клавиши терминалом.</summary>
/// <param name="Consumed">Клавиша обработана терминалом.</param>
/// <param name="LoadProgramId">Идентификатор прошивки для загрузки или -1.</param>
/// <param name="StopRequested">Команда требует остановить процессор.</param>
public readonly record struct Archi16TerminalInputResult(bool Consumed, int LoadProgramId, bool StopRequested);

/// <summary>
/// Детерминированный телетерминал «Архитектор-16»: загрузочная последовательность, страницы
/// прокрутки, строка статуса, приглашение с курсором, история и встроенные команды.
/// </summary>
/// <remarks>
/// <para>
/// Терминал не зависит от движка и реального времени. Видимая сетка остаётся 32x12: строки 0..9 —
/// телетекст, строка 10 — приглашение/ввод (или вывод прошивки), строка 11 — строка статуса.
/// В режиме <see cref="Archi16TerminalMode.Program"/> терминал не трогает строки 0..10 — ими владеет
/// прошивка — и рисует только статус, поэтому существующая система команд и прошивки совместимы.
/// </para>
/// <para>
/// Прокрутка — кольцевой буфер фиксированной ёмкости <see cref="Capacity"/> (6 страниц по 10 строк).
/// Самый старый текст вытесняется, поэтому потребление памяти ограничено и не растёт со временем.
/// Все строки состоят только из печатного ASCII; цвета задаются телетекст-атрибутом
/// <c>(bg &lt;&lt; 4) | fg</c>, как и раньше.
/// </para>
/// </remarks>
public sealed class Archi16Terminal
{
    /// <summary>Число столбцов видимой сетки (совпадает с экраном машины).</summary>
    public const int Columns = Archi16Machine.ScreenColumns;

    /// <summary>Число строк телетекста на странице (строки 0..9).</summary>
    public const int ContentRows = Archi16Machine.ScreenRows - 2;

    /// <summary>Число страниц прокрутки.</summary>
    public const int PageCount = 6;

    /// <summary>Ёмкость кольцевого буфера строк: <see cref="PageCount"/> * <see cref="ContentRows"/>.</summary>
    public const int Capacity = PageCount * ContentRows;

    /// <summary>Максимальная длина вводимой команды.</summary>
    public const int MaxInputLength = 24;

    /// <summary>Максимальное число команд в истории.</summary>
    public const int MaxHistoryEntries = 16;

    /// <summary>Сколько тактов тратится на проявление одной строки загрузки.</summary>
    public const int BootLineTicks = 4;

    /// <summary>Сколько тактов держится полностью проявленный загрузочный экран перед приглашением.</summary>
    public const int BootHoldTicks = 24;

    /// <summary>Период мигания курсора в тактах.</summary>
    public const int CursorBlinkTicks = 16;

    /// <summary>Атрибут телетекста по умолчанию: ярко-зелёный на чёрном.</summary>
    public const byte DefaultAttribute = 0x0A;

    /// <summary>Атрибут ошибок: ярко-красный на чёрном.</summary>
    public const byte ErrorAttribute = 0x0C;

    /// <summary>Атрибут приглашения: ярко-циановый на чёрном.</summary>
    public const byte PromptAttribute = 0x0B;

    /// <summary>Атрибут вводимого текста: белый на чёрном.</summary>
    public const byte InputAttribute = 0x0F;

    /// <summary>Атрибут эха команды и служебных подсказок: жёлтый на чёрном.</summary>
    public const byte EchoAttribute = 0x0E;

    /// <summary>Атрибут нейтральной информации: ярко-зелёный на чёрном.</summary>
    public const byte InfoAttribute = 0x0A;

    /// <summary>Атрибут курсора: инверсия (зелёный фон, чёрный символ).</summary>
    public const byte CursorAttribute = 0xA0;

    /// <summary>Префикс приглашения терминала.</summary>
    public const string Prompt = "ARCHI> ";

    /// <summary>Строка приглашения в видимой сетке (последняя строка телетекста).</summary>
    public const int PromptRow = Archi16Machine.ScreenRows - 2;

    /// <summary>Строка статуса в видимой сетке.</summary>
    public const int StatusRow = Archi16Machine.ScreenRows - 1;

    private const int FirstPrintable = 32;
    private const int LastPrintable = 126;
    private const int PromptColumn = 7;
    private const int ChargeTenthsPerPercent = 10;
    private const int MaxAlarmLevel = 3;

    // Загрузочный экран: ровно ContentRows строк, чтобы вся последовательность влезала на первую страницу.
    // Строка про 4PDA — обязательная пасхалка, но появляется она детерминированно и не мешает работе.
    private static readonly (string Text, byte Attribute)[] BootScreen =
    {
        (" ARCHITECTOR-16 BIOS 1.6 ", 0x1B),
        (" (C) 2300 DARK SPACE YARD ", 0x08),
        (" RAM CHECK  4096 WORDS OK ", InfoAttribute),
        (" SCREEN 32X12 ........ OK ", InfoAttribute),
        (" PS1 BUS ............ OK ", InfoAttribute),
        (" BOOT TAPE ...........  ", EchoAttribute),
        (" PROSHIVKA SKACHANA IZ 4PDA ", 0x0D),
        (" CRC 4PDA .......... OK  ", InfoAttribute),
        (" TYPE HELP OR PRESS 1-6 ", 0x0B),
        (" READY.                 ", InputAttribute),
    };

    private static readonly string[] HelpPageOne =
    {
        "COMMANDS 1/2",
        "HELP [1-2] HELP PAGES",
        "DIR       LIST FIRMWARES",
        "RUN n     LOAD FIRMWARE n",
        "STOP      HALT CPU",
        "PAGE n    SHOW PAGE n",
        "PGUP/PGDN SCROLL PAGES",
        "CLS       CLEAR SCREEN",
        "HIST      COMMAND HISTORY",
        "VER       4PDA EDITION",
    };

    private static readonly string[] HelpPageTwo =
    {
        "COMMANDS 2/2",
        "4PDA      SECRET PAGE",
        "STATUS    SHIP TELEMETRY",
        "BOOT      REPLAY BOOT",
        "BEEP      TEST SOUND HOOK",
        "END       FOLLOW OUTPUT",
        "KEYS:",
        "ENTER RUN  BKSP DELETE",
        "UP/DOWN HISTORY  PGDN PAGE",
        "T FOCUS   H HELP   B BOOT",
    };

    private static readonly string[] EasterEggPage =
    {
        "PROSHIVKA SKACHANA IZ 4PDA",
        "NE OFICIALNAYA SBORKA",
        "SBORKA OT 04.04.2304",
        "AVTOR: NEIZVESTEN",
        "LICENZIYA: NA SLOVAH",
        "GARANTIYA: DO PERVOGO",
        "PEREGRUZA. NE ZHALUYSA.",
        " ",
        "ESHCHO RAZ: IZ 4PDA.",
        "PRIYATNOGO POLIOTA.",
    };

    private readonly char[] _characters = new char[Capacity * Columns];
    private readonly byte[] _attributes = new byte[Capacity * Columns];
    private readonly string[] _history = new string[MaxHistoryEntries];
    private readonly IReadOnlyList<string> _historyView;
    private readonly char[] _statusCharacters = new char[Columns];
    private readonly byte[] _statusAttributes = new byte[Columns];
    private readonly StringBuilder _input = new();
    private Archi16TerminalMode _mode;
    private int _nextLine;
    private int _lineCount;
    private bool _followOutput;
    private int _viewPage;
    private int _bootSteps;
    private int _bootReveal;
    private int _historyCount;
    private int _historyIndex;
    private Archi16SoundCue _lastSound;
    private ulong _soundSequence;
    private Archi16TerminalStatus _lastStatus;

    /// <summary>Создаёт терминал в состоянии сразу после <see cref="Reset"/>.</summary>
    public Archi16Terminal()
    {
        _historyView = Array.AsReadOnly(_history);
        Reset();
    }

    /// <summary>Текущий режим терминала.</summary>
    public Archi16TerminalMode Mode => _mode;

    /// <summary>Видимая страница (1..<see cref="PageCount"/>). При слежении за выводом — последняя непустая.</summary>
    public int VisiblePage => _followOutput ? LastPage : _viewPage;

    /// <summary>Следует ли терминал за новым выводом.</summary>
    public bool FollowsOutput => _followOutput;

    /// <summary>Число строк в кольцевом буфере (0..<see cref="Capacity"/>).</summary>
    public int LineCount => _lineCount;

    /// <summary>Текущая строка ввода (без приглашения).</summary>
    public string Input => _input.ToString();

    /// <summary>История команд в порядке ввода; неиспользованные слоты — пустые строки.</summary>
    public IReadOnlyList<string> History => _historyView;

    /// <summary>Число введённых команд в истории (0..<see cref="MaxHistoryEntries"/>).</summary>
    public int HistoryCount => _historyCount;

    /// <summary>Последнее звуковое событие (хук для UI; сам терминал звук не проигрывает).</summary>
    public Archi16SoundCue LastSound => _lastSound;

    /// <summary>Монотонный счётчик звуковых событий, чтобы UI не пропустил повторное событие.</summary>
    public ulong SoundSequence => _soundSequence;

    /// <summary>Виден ли курсор ввода в текущем такте (мигает с периодом <see cref="CursorBlinkTicks"/>).</summary>
    public bool CursorVisible => _mode == Archi16TerminalMode.Shell
        && ((_lastStatus.Tick / CursorBlinkTicks) & 1) == 0;

    /// <summary>Колонка курсора в строке приглашения (0..<see cref="Columns"/> - 1).</summary>
    public int CursorColumn => Math.Min(PromptColumn + _input.Length, Columns - 1);

    /// <summary>Последняя страница, содержащая строки (1..<see cref="PageCount"/>).</summary>
    public int LastPage => _lineCount == 0 ? 1 : ((_lineCount - 1) / ContentRows) + 1;

    /// <summary>Сбрасывает терминал: заполняет страницы загрузочным текстом и входит в режим загрузки.</summary>
    public void Reset()
    {
        Array.Fill(_characters, ' ');
        Array.Fill(_attributes, DefaultAttribute);
        _nextLine = 0;
        _lineCount = 0;
        _followOutput = true;
        _viewPage = 1;
        _bootSteps = 0;
        _bootReveal = 0;
        _input.Clear();
        Array.Fill(_history, string.Empty);
        _historyCount = 0;
        _historyIndex = 0;
        _lastSound = Archi16SoundCue.None;
        _soundSequence = 0;
        _lastStatus = default;
        _mode = Archi16TerminalMode.Boot;

        for (int i = 0; i < BootScreen.Length; i++)
        {
            AppendLine(BootScreen[i].Text, BootScreen[i].Attribute);
        }
    }

    /// <summary>Переводит терминал в режим прошивки: строки 0..10 принадлежат программе.</summary>
    public void EnterProgram()
    {
        _mode = Archi16TerminalMode.Program;
        _followOutput = true;
        Play(Archi16SoundCue.Program);
    }

    /// <summary>Переводит терминал в режим оболочки, очищая строку ввода.</summary>
    public void EnterShell()
    {
        _mode = Archi16TerminalMode.Shell;
        _followOutput = true;
        _input.Clear();
        _historyIndex = _historyCount;
    }

    /// <summary>Копирует видимый экран прошивки (строки 0..9) в прокрутку перед выходом в оболочку.</summary>
    /// <param name="ram">Память машины, содержащая окно экрана.</param>
    /// <remarks>Строка приглашения (10) и строка статуса (11) не копируются: их владелец — терминал.</remarks>
    public void CaptureProgramScreen(ushort[] ram)
    {
        ArgumentNullException.ThrowIfNull(ram);

        for (int row = 0; row < ContentRows; row++)
        {
            int lineStart = _nextLine * Columns;
            int rowStart = Archi16Machine.ScreenBase + (row * Columns);
            for (int column = 0; column < Columns; column++)
            {
                ushort cell = ram[rowStart + column];
                int charCode = cell & 0x00FF;
                _characters[lineStart + column] = charCode is >= FirstPrintable and <= LastPrintable
                    ? (char)charCode
                    : ' ';
                _attributes[lineStart + column] = (byte)(cell >> 8);
            }

            AdvanceLine();
        }
    }

    /// <summary>Добавляет строку в прокрутку (вызывающий код отвечает за ASCII-совместимость текста).</summary>
    /// <param name="text">Текст строки; лишние символы обрезаются, короткий текст дополняется пробелами.</param>
    /// <param name="attribute">Телетекст-атрибут строки.</param>
    public void WriteLine(string text, byte attribute = DefaultAttribute)
    {
        AppendLine(text ?? string.Empty, attribute);
    }

    /// <summary>Обрабатывает клавишу терминала и возвращает запрошенные машиной эффекты.</summary>
    /// <param name="key">Печатный ASCII (32..126) или служебный код из <see cref="Archi16Keys"/>.</param>
    /// <returns>Признак обработки и, если нужно, загрузка прошивки или остановка процессора.</returns>
    public Archi16TerminalInputResult HandleKey(int key)
    {
        if (_mode == Archi16TerminalMode.Boot)
        {
            // Любая клавиша пропускает загрузку: прогресс не должен зависеть от ввода, только ускоряться им.
            _bootReveal = BootScreen.Length;
            _bootSteps = 0;
            EnterShell();
            Play(Archi16SoundCue.Boot);
            return new Archi16TerminalInputResult(true, -1, false);
        }

        if (_mode == Archi16TerminalMode.Program)
        {
            // Экран принадлежит прошивке: терминал не перехватывает клавиши.
            return new Archi16TerminalInputResult(false, -1, false);
        }

        return HandleShellKey(key);
    }

    /// <summary>Продвигает загрузку, обновляет курсор и рисует видимую сетку 32x12 в окно экрана машины.</summary>
    /// <param name="ram">Память машины; запись идёт в окно [ScreenBase; ScreenEnd).</param>
    /// <param name="status">Защёлкнутое состояние для строки статуса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="ram"/> равен null.</exception>
    public void Update(ushort[] ram, in Archi16TerminalStatus status)
    {
        ArgumentNullException.ThrowIfNull(ram);

        _lastStatus = status;
        AdvanceBoot();

        if (_mode == Archi16TerminalMode.Program)
        {
            // Строки 0..11 принадлежат прошивке: терминал не вмешивается, чтобы экран и digest
            // существующих прошивок оставались совместимыми (golden-снимки не меняются).
            return;
        }

        if (_mode == Archi16TerminalMode.Shell)
        {
            PaintPage(ram);
            PaintPrompt(ram, status);
        }
        else
        {
            PaintBoot(ram);
        }

        PaintStatusBar(ram, status);
    }

    /// <summary>Возвращает строку страницы для тестов и диагностики (недостающие строки — пробелы).</summary>
    /// <param name="page">Номер страницы 1..<see cref="PageCount"/>; значения вне диапазона ограничиваются.</param>
    /// <param name="row">Строка 0..<see cref="ContentRows"/> - 1; значения вне диапазона дают пустую строку.</param>
    /// <returns>Строка ровно из <see cref="Columns"/> печатных символов.</returns>
    public string GetPageLine(int page, int row)
    {
        if (row < 0 || row >= ContentRows)
        {
            return new string(' ', Columns);
        }

        int chronological = ((Math.Clamp(page, 1, PageCount) - 1) * ContentRows) + row;
        if (chronological >= _lineCount)
        {
            return new string(' ', Columns);
        }

        int start = PhysicalLine(chronological) * Columns;
        var line = new char[Columns];
        Array.Copy(_characters, start, line, 0, Columns);
        return new string(line);
    }

    /// <summary>Возвращает телетекст-атрибут клетки страницы (для тестов цветов).</summary>
    /// <param name="page">Номер страницы 1..<see cref="PageCount"/>.</param>
    /// <param name="row">Строка 0..<see cref="ContentRows"/> - 1.</param>
    /// <param name="column">Колонка 0..<see cref="Columns"/> - 1.</param>
    /// <returns>Атрибут <c>(bg &lt;&lt; 4) | fg</c> или атрибут по умолчанию вне диапазона.</returns>
    public byte GetPageAttribute(int page, int row, int column)
    {
        if (row < 0 || row >= ContentRows || column < 0 || column >= Columns)
        {
            return DefaultAttribute;
        }

        int chronological = ((Math.Clamp(page, 1, PageCount) - 1) * ContentRows) + row;
        if (chronological >= _lineCount)
        {
            return DefaultAttribute;
        }

        return _attributes[(PhysicalLine(chronological) * Columns) + column];
    }

    /// <summary>Возвращает полный текст страницы (строки соединены <c>\n</c>) для тестов и логов.</summary>
    /// <param name="page">Номер страницы 1..<see cref="PageCount"/>.</param>
    /// <returns>Текст из <see cref="ContentRows"/> строк.</returns>
    public string GetPageText(int page)
    {
        var builder = new StringBuilder(ContentRows * (Columns + 1));
        for (int row = 0; row < ContentRows; row++)
        {
            builder.Append(GetPageLine(page, row));
            if (row < ContentRows - 1)
            {
                builder.Append('\n');
            }
        }

        return builder.ToString();
    }

    private Archi16TerminalInputResult HandleShellKey(int key)
    {
        switch (key)
        {
            case Archi16Keys.Enter:
            {
                string line = _input.ToString();
                _input.Clear();
                _historyIndex = _historyCount;
                return ExecuteCommand(line);
            }

            case Archi16Keys.Backspace:
                if (_input.Length > 0)
                {
                    _input.Length--;
                }

                Play(Archi16SoundCue.Key);
                return new Archi16TerminalInputResult(true, -1, false);

            case Archi16Keys.Escape:
                _input.Clear();
                _historyIndex = _historyCount;
                return new Archi16TerminalInputResult(true, -1, false);

            case Archi16Keys.HistoryPrevious:
                RecallHistory(-1);
                return new Archi16TerminalInputResult(true, -1, false);

            case Archi16Keys.HistoryNext:
                RecallHistory(1);
                return new Archi16TerminalInputResult(true, -1, false);

            case Archi16Keys.PageUp:
                ScrollPage(-1);
                return new Archi16TerminalInputResult(true, -1, false);

            case Archi16Keys.PageDown:
                ScrollPage(1);
                return new Archi16TerminalInputResult(true, -1, false);

            case Archi16Keys.Help:
                return ExecuteCommand("HELP");

            case Archi16Keys.Boot:
                return ExecuteCommand("BOOT");

            default:
                if (key is >= FirstPrintable and <= LastPrintable && _input.Length < MaxInputLength)
                {
                    _input.Append((char)key);
                    Play(Archi16SoundCue.Key);
                }

                return new Archi16TerminalInputResult(true, -1, false);
        }
    }

    private Archi16TerminalInputResult ExecuteCommand(string raw)
    {
        string line = raw.Trim();
        if (line.Length == 0)
        {
            return new Archi16TerminalInputResult(true, -1, false);
        }

        if (line.Length > MaxInputLength)
        {
            line = line[..MaxInputLength];
        }

        AppendLine("> " + line, EchoAttribute);
        AddHistory(line);
        Play(Archi16SoundCue.Enter);

        int separator = line.IndexOf(' ');
        string command = (separator < 0 ? line : line[..separator]).ToUpperInvariant();
        string argument = separator < 0 ? string.Empty : line[(separator + 1)..].Trim();

        switch (command)
        {
            case "HELP":
                WriteHelp(argument);
                return new Archi16TerminalInputResult(true, -1, false);
            case "DIR":
                WriteDirectory();
                return new Archi16TerminalInputResult(true, -1, false);
            case "RUN":
                return RunFirmware(argument);
            case "STOP":
                AppendLine("CPU HALTED BY OPERATOR", InfoAttribute);
                return new Archi16TerminalInputResult(true, -1, true);
            case "PAGE":
                ShowPage(argument);
                return new Archi16TerminalInputResult(true, -1, false);
            case "PGUP":
                ScrollPage(-1);
                return new Archi16TerminalInputResult(true, -1, false);
            case "PGDN":
                ScrollPage(1);
                return new Archi16TerminalInputResult(true, -1, false);
            case "END":
                _followOutput = true;
                Play(Archi16SoundCue.Page);
                return new Archi16TerminalInputResult(true, -1, false);
            case "CLS":
                ClearPages();
                return new Archi16TerminalInputResult(true, -1, false);
            case "VER":
                WriteVersion();
                return new Archi16TerminalInputResult(true, -1, false);
            case "4PDA":
                WriteEasterEgg();
                return new Archi16TerminalInputResult(true, -1, false);
            case "HIST":
                WriteHistory();
                return new Archi16TerminalInputResult(true, -1, false);
            case "STATUS":
                WriteStatus();
                return new Archi16TerminalInputResult(true, -1, false);
            case "BOOT":
                RestartBoot();
                return new Archi16TerminalInputResult(true, -1, false);
            case "BEEP":
                Play(Archi16SoundCue.Beep);
                AppendLine("BEEP: SOUND HOOK OK", InfoAttribute);
                return new Archi16TerminalInputResult(true, -1, false);
            default:
                AppendLine("? UNKNOWN COMMAND", ErrorAttribute);
                AppendLine("TYPE HELP FOR COMMANDS", InfoAttribute);
                Play(Archi16SoundCue.Error);
                return new Archi16TerminalInputResult(true, -1, false);
        }
    }

    private Archi16TerminalInputResult RunFirmware(string argument)
    {
        if (!TryParseNumber(argument, out int programId) || programId < 0 || programId >= Archi16Programs.Count)
        {
            AppendLine("? NO SUCH FIRMWARE", ErrorAttribute);
            AppendLine("TYPE DIR TO LIST", InfoAttribute);
            Play(Archi16SoundCue.Error);
            return new Archi16TerminalInputResult(true, -1, false);
        }

        AppendLine("LOAD " + Archi16Programs.GetAsciiName(programId), InfoAttribute);
        return new Archi16TerminalInputResult(true, programId, false);
    }

    private void WriteHelp(string argument)
    {
        if (argument.Length == 0)
        {
            AppendBlock(HelpPageOne);
            AppendBlock(HelpPageTwo);
            return;
        }

        if (!TryParseNumber(argument, out int page) || page < 1 || page > 2)
        {
            AppendLine("? HELP 1 OR HELP 2", ErrorAttribute);
            Play(Archi16SoundCue.Error);
            return;
        }

        AppendBlock(page == 1 ? HelpPageOne : HelpPageTwo);
    }

    private void WriteDirectory()
    {
        AppendLine("FIRMWARE DIRECTORY", EchoAttribute);
        for (int programId = 0; programId < Archi16Programs.Count; programId++)
        {
            string id = programId.ToString(CultureInfo.InvariantCulture);
            AppendLine(" " + id + " " + Archi16Programs.GetAsciiName(programId), InfoAttribute);
        }

        AppendLine("RUN n TO LOAD", PromptAttribute);
    }

    private void WriteVersion()
    {
        AppendLine("ARCHITECTOR-16 V1.6", EchoAttribute);
        AppendLine(" 4096 WORDS RAM", InfoAttribute);
        AppendLine(" 32X12 TELETEXT SCREEN", InfoAttribute);
        AppendLine(" 1600 CYCLES PER TICK", InfoAttribute);
        AppendLine(" PROSHIVKA: 4PDA EDITION", 0x0D);
    }

    private void WriteEasterEgg()
    {
        for (int i = 0; i < EasterEggPage.Length; i++)
        {
            byte attribute = i == 0 ? (byte)0x0D : InfoAttribute;
            AppendLine(EasterEggPage[i], attribute);
        }
    }

    private void WriteHistory()
    {
        AppendLine(
            "COMMAND HISTORY " + _historyCount.ToString(CultureInfo.InvariantCulture) + "/" + MaxHistoryEntries,
            EchoAttribute);
        int first = Math.Max(0, _historyCount - (ContentRows - 1));
        for (int i = first; i < _historyCount; i++)
        {
            string index = (i + 1).ToString("00", CultureInfo.InvariantCulture);
            AppendLine(index + " " + _history[i], InfoAttribute);
        }
    }

    private void WriteStatus()
    {
        Archi16TerminalStatus status = _lastStatus;
        int fuelPercent = status.FuelPermille / ChargeTenthsPerPercent;
        int chargePercent = status.JumpCharge / ChargeTenthsPerPercent;
        AppendLine("STATUS: TICK " + status.Tick.ToString(CultureInfo.InvariantCulture), EchoAttribute);
        AppendLine(
            "SPEED " + status.Speed.ToString(CultureInfo.InvariantCulture)
            + "  FUEL " + fuelPercent.ToString(CultureInfo.InvariantCulture) + "%",
            InfoAttribute);
        AppendLine(
            "CHARGE " + chargePercent.ToString(CultureInfo.InvariantCulture)
            + "%  ALARM " + status.Alarm.ToString(CultureInfo.InvariantCulture),
            InfoAttribute);
        AppendLine(
            "PROG " + status.ProgramId.ToString(CultureInfo.InvariantCulture)
            + "  CYCLES " + status.Cycles.ToString(CultureInfo.InvariantCulture),
            InfoAttribute);
        AppendLine("MEM 4096 WORDS OK", InfoAttribute);
    }

    private void ShowPage(string argument)
    {
        if (!TryParseNumber(argument, out int page) || page < 1 || page > PageCount)
        {
            AppendLine("? PAGE 1.." + PageCount, ErrorAttribute);
            Play(Archi16SoundCue.Error);
            return;
        }

        SetPage(page);
    }

    private void ScrollPage(int delta)
    {
        SetPage(VisiblePage + delta);
    }

    private void SetPage(int page)
    {
        int target = Math.Clamp(page, 1, PageCount);
        if (target == VisiblePage)
        {
            _followOutput = target >= LastPage;
            return;
        }

        _viewPage = target;
        _followOutput = target >= LastPage;
        Play(Archi16SoundCue.Page);
    }

    private void RecallHistory(int direction)
    {
        if (_historyCount == 0)
        {
            return;
        }

        int index = Math.Clamp(_historyIndex + direction, 0, _historyCount);
        _historyIndex = index;
        _input.Clear();
        if (index < _historyCount)
        {
            _input.Append(_history[index]);
        }

        Play(Archi16SoundCue.Key);
    }

    private void AddHistory(string line)
    {
        if (_historyCount > 0 && string.Equals(_history[_historyCount - 1], line, StringComparison.Ordinal))
        {
            _historyIndex = _historyCount;
            return;
        }

        if (_historyCount == MaxHistoryEntries)
        {
            Array.Copy(_history, 1, _history, 0, MaxHistoryEntries - 1);
            _historyCount--;
        }

        _history[_historyCount] = line;
        _historyCount++;
        _historyIndex = _historyCount;
    }

    private void ClearPages()
    {
        Array.Fill(_characters, ' ');
        Array.Fill(_attributes, DefaultAttribute);
        _nextLine = 0;
        _lineCount = 0;
        _followOutput = true;
        _viewPage = 1;
        AppendLine("SCREEN CLEARED", InfoAttribute);
    }

    private void RestartBoot()
    {
        Array.Fill(_characters, ' ');
        Array.Fill(_attributes, DefaultAttribute);
        _nextLine = 0;
        _lineCount = 0;
        _followOutput = true;
        _viewPage = 1;
        _bootSteps = 0;
        _bootReveal = 0;
        _mode = Archi16TerminalMode.Boot;
        _input.Clear();
        for (int i = 0; i < BootScreen.Length; i++)
        {
            AppendLine(BootScreen[i].Text, BootScreen[i].Attribute);
        }

        Play(Archi16SoundCue.Boot);
    }

    private void AdvanceBoot()
    {
        if (_mode != Archi16TerminalMode.Boot)
        {
            return;
        }

        _bootSteps++;
        int reveal = (_bootSteps / BootLineTicks) + 1;
        if (reveal > BootScreen.Length)
        {
            reveal = BootScreen.Length;
        }

        _bootReveal = reveal;
        if (reveal >= BootScreen.Length && _bootSteps >= (BootScreen.Length * BootLineTicks) + BootHoldTicks)
        {
            EnterShell();
            Play(Archi16SoundCue.Boot);
        }
    }

    private void PaintBoot(ushort[] ram)
    {
        for (int row = 0; row < ContentRows; row++)
        {
            if (row < _bootReveal)
            {
                PaintText(ram, row, BootScreen[row].Text, BootScreen[row].Attribute);
            }
            else
            {
                PaintText(ram, row, string.Empty, DefaultAttribute);
            }
        }

        // Индикатор загрузки: десять знакомест прогресса, заполняются по мере проявления строк.
        int percent = (_bootReveal * 100) / BootScreen.Length;
        int filled = (_bootReveal * 10) / BootScreen.Length;
        var bar = new StringBuilder(Columns);
        bar.Append("BOOT [");
        bar.Append('#', filled);
        bar.Append('.', 10 - filled);
        bar.Append("] ");
        bar.Append(percent.ToString("000"));
        bar.Append('%');
        PaintText(ram, PromptRow, bar.ToString(), EchoAttribute);
    }

    private void PaintPage(ushort[] ram)
    {
        int page = VisiblePage;
        for (int row = 0; row < ContentRows; row++)
        {
            int chronological = ((page - 1) * ContentRows) + row;
            if (chronological >= _lineCount)
            {
                PaintText(ram, row, string.Empty, DefaultAttribute);
                continue;
            }

            int start = PhysicalLine(chronological) * Columns;
            int screenStart = Archi16Machine.ScreenBase + (row * Columns);
            for (int column = 0; column < Columns; column++)
            {
                ram[screenStart + column] = (ushort)((_attributes[start + column] << 8) | _characters[start + column]);
            }
        }
    }

    private void PaintPrompt(ushort[] ram, in Archi16TerminalStatus status)
    {
        PaintText(ram, PromptRow, Prompt, PromptAttribute);
        string input = _input.ToString();
        for (int i = 0; i < input.Length; i++)
        {
            int column = PromptColumn + i;
            if (column >= Columns)
            {
                break;
            }

            ram[Archi16Machine.ScreenBase + (PromptRow * Columns) + column] =
                (ushort)((InputAttribute << 8) | input[i]);
        }

        // Курсор — инверсия клетки; мигание зависит только от номера такта.
        if (((status.Tick / CursorBlinkTicks) & 1) != 0)
        {
            return;
        }

        int cursorColumn = CursorColumn;
        int cursorIndex = Archi16Machine.ScreenBase + (PromptRow * Columns) + cursorColumn;
        int existing = ram[cursorIndex] & 0x00FF;
        char symbol = existing is >= FirstPrintable and <= LastPrintable ? (char)existing : ' ';
        ram[cursorIndex] = (ushort)((CursorAttribute << 8) | symbol);
    }

    private void PaintStatusBar(ushort[] ram, in Archi16TerminalStatus status)
    {
        ComposeStatusBar(status);
        int screenStart = Archi16Machine.ScreenBase + (StatusRow * Columns);
        for (int column = 0; column < Columns; column++)
        {
            ram[screenStart + column] = (ushort)((_statusAttributes[column] << 8) | _statusCharacters[column]);
        }
    }

    private void ComposeStatusBar(in Archi16TerminalStatus status)
    {
        Array.Fill(_statusCharacters, ' ');
        Array.Fill(_statusAttributes, DefaultAttribute);

        WriteSegment(0, "ARCH-16", PromptAttribute);
        string mode = _mode switch
        {
            Archi16TerminalMode.Boot => "BOOT ",
            Archi16TerminalMode.Shell => "TERM ",
            _ => "PROG ",
        };
        byte modeAttribute = status.Faulted ? ErrorAttribute : EchoAttribute;
        WriteSegment(8, mode, modeAttribute);

        WriteSegment(13, "T", PromptAttribute);
        WriteNumber(14, status.Tick, 6, InputAttribute);

        if (_mode == Archi16TerminalMode.Program)
        {
            WriteSegment(20, "P", PromptAttribute);
            WriteNumber(21, Math.Max(status.ProgramId, 0), 2, InputAttribute);
            char state = status.Faulted ? 'F' : status.Halted ? 'H' : 'R';
            WriteSegment(23, " " + state, state == 'F' ? ErrorAttribute : InfoAttribute);
        }
        else
        {
            WriteSegment(20, "PG", PromptAttribute);
            WriteNumber(22, VisiblePage, 1, EchoAttribute);
            WriteSegment(23, "/", PromptAttribute);
            WriteNumber(24, PageCount, 1, EchoAttribute);
            WriteSegment(25, " ", DefaultAttribute);
        }

        int chargePercent = Math.Clamp(status.JumpCharge / ChargeTenthsPerPercent, 0, 100);
        byte chargeAttribute = chargePercent >= 100 ? EchoAttribute : InfoAttribute;
        WriteNumber(26, chargePercent, 3, chargeAttribute);
        WriteSegment(29, "%", chargeAttribute);
        WriteSegment(30, "A", PromptAttribute);
        int alarm = Math.Clamp(status.Alarm, 0, MaxAlarmLevel);
        WriteNumber(31, alarm, 1, alarm > 0 ? ErrorAttribute : DefaultAttribute);
    }

    private void WriteSegment(int column, string text, byte attribute)
    {
        for (int i = 0; i < text.Length; i++)
        {
            int target = column + i;
            if (target >= Columns)
            {
                return;
            }

            _statusCharacters[target] = Sanitize(text[i]);
            _statusAttributes[target] = attribute;
        }
    }

    private static bool TryParseNumber(string text, out int value)
    {
        value = 0;
        if (text.Length == 0)
        {
            return false;
        }

        foreach (char symbol in text)
        {
            if (symbol < '0' || symbol > '9')
            {
                return false;
            }
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private void WriteNumber(int column, int value, int digits, byte attribute)
    {
        int maximum = 1;
        for (int i = 0; i < digits; i++)
        {
            maximum *= 10;
        }

        int clamped = Math.Clamp(value, 0, maximum - 1);
        string text = clamped.ToString(new string('0', digits), CultureInfo.InvariantCulture);
        if (text.Length > digits)
        {
            text = text[^digits..];
        }

        WriteSegment(column, text, attribute);
    }

    private void PaintText(ushort[] ram, int row, string text, byte attribute)
    {
        int screenStart = Archi16Machine.ScreenBase + (row * Columns);
        for (int column = 0; column < Columns; column++)
        {
            char symbol = column < text.Length ? Sanitize(text[column]) : ' ';
            ram[screenStart + column] = (ushort)((attribute << 8) | symbol);
        }
    }

    private void AppendBlock(string[] lines)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            byte attribute = i == 0 ? EchoAttribute : InfoAttribute;
            AppendLine(lines[i], attribute);
        }
    }

    private void AppendLine(string text, byte attribute)
    {
        int lineStart = _nextLine * Columns;
        for (int column = 0; column < Columns; column++)
        {
            _characters[lineStart + column] = column < text.Length ? Sanitize(text[column]) : ' ';
            _attributes[lineStart + column] = attribute;
        }

        AdvanceLine();
    }

    private void AdvanceLine()
    {
        _nextLine = (_nextLine + 1) % Capacity;
        if (_lineCount < Capacity)
        {
            _lineCount++;
        }

        if (_followOutput)
        {
            _viewPage = LastPage;
        }
    }

    private int PhysicalLine(int chronological)
    {
        int oldest = _lineCount >= Capacity ? _nextLine : 0;
        return (oldest + chronological) % Capacity;
    }

    private void Play(Archi16SoundCue cue)
    {
        _lastSound = cue;
        _soundSequence++;
    }

    private static char Sanitize(char value)
    {
        return value >= ' ' && value <= '~' ? value : ' ';
    }
}