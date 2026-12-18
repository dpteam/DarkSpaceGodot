using System.Collections.Generic;

namespace DarkSpace.Core.Computers;

/// <summary>
/// Встроенные прошивки БЦВМ «Архитектор-16», собираемые ассемблером при статической инициализации.
/// </summary>
public static class Archi16Programs
{
    /// <summary>Количество встроенных прошивок.</summary>
    public const int Count = 6;

    private const string ChargeName = "ПРП-1 Заряд";
    private const string ScreenTestName = "Тест экрана";
    private const string WatchdogName = "Сторож";
    private const string DiagnosticName = "Диагностика";
    private const string TimerName = "Секундомер";
    private const string ScopeName = "Осциллограф";

    private static readonly Archi16Program[] Programs = BuildPrograms();

    private static readonly IReadOnlyList<string> ProgramNames = BuildNames();

    // Телетекст-имена только из печатного ASCII: экран 32x12 не умеет кириллицу,
    // поэтому DIR/справка терминала показывают эти строки, а Names — человеческие имена для UI.
    private static readonly IReadOnlyList<string> AsciiNames = Array.AsReadOnly(new[]
    {
        "PRP-1 CHARGE",
        "SCREEN TEST",
        "WATCHDOG",
        "DIAG-16",
        "TIMER-16",
        "SCOPE-16",
    });

    /// <summary>Имена встроенных прошивок в порядке идентификаторов.</summary>
    public static IReadOnlyList<string> Names => ProgramNames;

    /// <summary>ASCII-имена прошивок для телетекста (экран поддерживает только печатный ASCII).</summary>
    public static IReadOnlyList<string> TeletextNames => AsciiNames;

    /// <summary>Возвращает ASCII-имя прошивки для телетекста или пустую строку.</summary>
    /// <param name="programId">Идентификатор прошивки.</param>
    /// <returns>Имя из печатного ASCII либо пустая строка.</returns>
    public static string GetAsciiName(int programId)
    {
        return programId >= 0 && programId < AsciiNames.Count ? AsciiNames[programId] : string.Empty;
    }

    private static IReadOnlyList<string> BuildNames()
    {
        var names = new string[Programs.Length];
        for (int i = 0; i < Programs.Length; i++)
        {
            names[i] = Programs[i].Name;
        }

        return Array.AsReadOnly(names);
    }

    /// <summary>Возвращает встроенную прошивку по идентификатору.</summary>
    /// <param name="programId">Идентификатор прошивки (0..<see cref="Count"/> - 1).</param>
    /// <param name="program">Найденная программа или null при отсутствии (для не-nullable контракта — null!).</param>
    /// <returns><c>true</c>, если прошивка с таким идентификатором существует.</returns>
    public static bool TryGet(int programId, out Archi16Program program)
    {
        if (programId >= 0 && programId < Programs.Length)
        {
            program = Programs[programId];
            return true;
        }

        program = null!;
        return false;
    }

    /// <summary>Возвращает имя встроенной прошивки по идентификатору или пустую строку, если прошивка не найдена.</summary>
    /// <param name="programId">Идентификатор прошивки.</param>
    /// <returns>Имя прошивки либо пустая строка.</returns>
    public static string GetName(int programId)
    {
        if (programId >= 0 && programId < Programs.Length)
        {
            return Programs[programId].Name;
        }

        return string.Empty;
    }

    private static Archi16Program[] BuildPrograms()
    {
        return new[]
        {
            Archi16Assembler.Assemble(ChargeName, ChargeSource),
            Archi16Assembler.Assemble(ScreenTestName, ScreenTestSource),
            Archi16Assembler.Assemble(WatchdogName, WatchdogSource),
            Archi16Assembler.Assemble(DiagnosticName, DiagnosticSource),
            Archi16Assembler.Assemble(TimerName, TimerSource),
            Archi16Assembler.Assemble(ScopeName, ScopeSource),
        };
    }

    // Прошивка 0: «ПРП-1 Заряд» — приборная панель и контроллер зарядки прыжкового конденсатора.
    // Порты: 1 — скорость, 2 — топливо (промилле), 3 — стыковка, 4 — заряд, 5 — разрешение зарядки, 6 — тревога.
    private const string ChargeSource = """
        start:
            JMP main_loop
        ; PrintNum: печатает Y (0..65535) в Z знакомест с адреса X; атрибут клеток — в [_numAttr].
        ; Ведущие нули заменяются пробелами. Портит A, B, I, J, X, Y, Z.
        PrintNum:
            CMP Z, 0
            JZ _print_num_ret
            MOV J, Z
            MOV I, X
            ADD I, Z
            SUB I, 1
        _print_num_fill:
            MOV A, Y
            MOD A, 10
            DIV Y, 10
            ADD A, 48
            OR A, [_numAttr]
            MOV [I], A
            SUB I, 1
            SUB Z, 1
            CMP Z, 0
            JNZ _print_num_fill
            MOV B, X
        _print_num_trim:
            CMP J, 1
            JZ _print_num_ret
            MOV A, [B]
            AND A, 0x00FF
            CMP A, 48
            JNZ _print_num_ret
            MOV A, 32
            OR A, [_numAttr]
            MOV [B], A
            ADD B, 1
            SUB J, 1
            JMP _print_num_trim
        _print_num_ret:
            RET
        ; CopyStr: копирует строку с нулевым терминатором из RAM[Y] в RAM[X] вместе с атрибутами.
        ; Портит A, X, Y.
        CopyStr:
            MOV A, [Y]
            CMP A, 0
            JZ _copy_str_ret
            MOV [X], A
            ADD X, 1
            ADD Y, 1
            JMP CopyStr
        _copy_str_ret:
            RET
        ; DrawBar: рисует 10 клеток с адреса X: Y штук '#' и остальные '.'.
        ; Портит A, B, X; Y сохраняет.
        DrawBar:
            MOV A, 0
        _draw_bar_loop:
            CMP A, Y
            JB _draw_bar_fill
            MOV B, 46
            JMP _draw_bar_write
        _draw_bar_fill:
            MOV B, 35
        _draw_bar_write:
            OR B, [_numAttr]
            MOV [X], B
            ADD X, 1
            ADD A, 1
            CMP A, 10
            JB _draw_bar_loop
            RET
        main_loop:
            IN A, 2
            DIV A, 10
            MOV [_numAttr], 0x0F00
            MOV X, row2
            ADD X, 6
            MOV Y, A
            MOV Z, 3
            CALL PrintNum
            IN A, 1
            MOV [_numAttr], 0x0F00
            MOV X, row2
            ADD X, 19
            MOV Y, A
            MOV Z, 5
            CALL PrintNum
            IN A, 3
            CMP A, 0
            JZ _docked_no
            MOV Y, str_yes
            JMP _docked_copy
        _docked_no:
            MOV Y, str_no
        _docked_copy:
            MOV X, row3
            ADD X, 8
            CALL CopyStr
            IN A, 4
            MOV Y, A
            DIV Y, 100
            MOV [_numAttr], 0x0E00
            MOV X, row4
            ADD X, 14
            CALL DrawBar
            IN A, 4
            DIV A, 10
            MOV [_numAttr], 0x0E00
            MOV X, row4
            ADD X, 26
            MOV Y, A
            MOV Z, 3
            CALL PrintNum
            IN A, 4
            CMP A, 1000
            JB _charge_active
            OUT 5, 0
            OUT 6, 0
            MOV Y, str_ready
            JMP _set_status
        _charge_active:
            OUT 5, 1
            MOV Y, str_charging
        _set_status:
            MOV X, row5
            ADD X, 8
            CALL CopyStr
            WAIT
            JMP main_loop
        _numAttr:
            .word 0
        str_yes:
            .str "YES", 15
            .word 0
        str_no:
            .str "NO ", 15
            .word 0
        str_charging:
            .str "CHARGING            ", 15
            .word 0
        str_ready:
            .str "READY TO JUMP       ", 15
            .word 0
        .org 0x0E00
        row0:
            .str "ARCHITECTOR-16 // PRP-1 CHARGE  ", 14, 1
        row1:
            .str "--------------------------------", 8
        row2:
            .str "FUEL:    %  SPEED:              ", 10
        row3:
            .str "DOCKED:                         ", 10
        row4:
            .str "JUMP CHARGE: [..........]    %  ", 14
        row5:
            .str "STATUS:                         ", 10
        row6:
            .str "                                ", 10
        row7:
            .str "MEM 4096 WORDS  CPU ARCH-16 CORE", 11
        row8:
            .str "PRP-1 CHARGE CONTROLLER REV 1.0 ", 11
        row9:
            .str "--------------------------------", 8
        row10:
            .str "1 TICK = 1 UPDATE   WAIT LOOP   ", 7
        row11:
            .str "                                ", 10
        """;

    // Прошивка 1: «Тест экрана» — цветная тестовая карта 32x12 с палитрой атрибутов.
    private const string ScreenTestSource = """
        start:
            WAIT
            JMP start
        .org 0x0E00
        row0:
            .str "********************************", 14, 4
        row1:
            .str "      ARCHITECTOR-16 READY      ", 15, 1
        row2:
            .str "                                ", 15, 1
        row3:
            .str "  (C) 1971 INTEL 4004 INSIDE :) ", 14, 1
        row4:
            .str "                                ", 15, 1
        row5:
            .str "       RAM 4096 WORDS OK        ", 15, 2
        row6:
            .str "        SCREEN 32x12 OK         ", 15, 3
        row7:
            .str "       PRESS R TO RESTART       ", 15, 5
        row8:
            .str "                                ", 10
        row9:
            .str "####", 1
            .str "####", 2
            .str "####", 3
            .str "####", 4
            .str "####", 5
            .str "####", 6
            .str "####", 7
            .str "####", 15
        row10:
            .str "                                ", 10
        row11:
            .str "--------------------------------", 8
        """;

    // Прошивка 2: «Сторож» — контроль скорости, тревога при Speed > 500, зарядка запрещена.
    // Порты: 1 — скорость, 2 — топливо (промилле), 5 — разрешение зарядки, 6 — тревога.
    private const string WatchdogSource = """
        start:
            JMP main_loop
        ; PrintNum: печатает Y (0..65535) в Z знакомест с адреса X; атрибут клеток — в [_numAttr].
        ; Ведущие нули заменяются пробелами. Портит A, B, I, J, X, Y, Z.
        PrintNum:
            CMP Z, 0
            JZ _print_num_ret
            MOV J, Z
            MOV I, X
            ADD I, Z
            SUB I, 1
        _print_num_fill:
            MOV A, Y
            MOD A, 10
            DIV Y, 10
            ADD A, 48
            OR A, [_numAttr]
            MOV [I], A
            SUB I, 1
            SUB Z, 1
            CMP Z, 0
            JNZ _print_num_fill
            MOV B, X
        _print_num_trim:
            CMP J, 1
            JZ _print_num_ret
            MOV A, [B]
            AND A, 0x00FF
            CMP A, 48
            JNZ _print_num_ret
            MOV A, 32
            OR A, [_numAttr]
            MOV [B], A
            ADD B, 1
            SUB J, 1
            JMP _print_num_trim
        _print_num_ret:
            RET
        ; CopyStr: копирует строку с нулевым терминатором из RAM[Y] в RAM[X] вместе с атрибутами.
        ; Портит A, X, Y.
        CopyStr:
            MOV A, [Y]
            CMP A, 0
            JZ _copy_str_ret
            MOV [X], A
            ADD X, 1
            ADD Y, 1
            JMP CopyStr
        _copy_str_ret:
            RET
        main_loop:
            IN A, 1
            MOV [_speed], A
            MOV [_numAttr], 0x0F00
            MOV X, row3
            ADD X, 7
            MOV Y, A
            MOV Z, 5
            CALL PrintNum
            IN A, 2
            DIV A, 10
            MOV [_numAttr], 0x0F00
            MOV X, row3
            ADD X, 19
            MOV Y, A
            MOV Z, 3
            CALL PrintNum
            MOV A, [_speed]
            CMP A, 500
            JA _over_limit
            OUT 6, 0
            MOV Y, str_ok
            JMP _set_status
        _over_limit:
            OUT 6, 2
            MOV Y, str_alarm
        _set_status:
            OUT 5, 0
            MOV X, row2
            ADD X, 8
            CALL CopyStr
            WAIT
            JMP main_loop
        _numAttr:
            .word 0
        _speed:
            .word 0
        str_ok:
            .str "OK                ", 10
            .word 0
        str_alarm:
            .str "ALARM: SPEED LIMIT", 15, 4
            .word 0
        .org 0x0E00
        row0:
            .str "ARCHITECTOR-16 // WATCHDOG      ", 14, 1
        row1:
            .str "--------------------------------", 8
        row2:
            .str "STATUS:                         ", 10
        row3:
            .str "SPEED:       FUEL:    %         ", 10
        row4:
            .str "                                ", 10
        row5:
            .str "LIMIT: 500 UNITS   WATCHDOG ON  ", 11
        row6:
            .str "CHARGE: DISABLED BY WATCHDOG    ", 14
        row7:
            .str "                                ", 10
        row8:
            .str "SPEED > 500 -> ALARM 2          ", 10
        row9:
            .str "ALARM PORT: 0 = OK, 2 = LIMIT   ", 8
        row10:
            .str "1 TICK = 1 CHECK   WAIT LOOP    ", 8
        row11:
            .str "                                ", 10
        """;

    // Прошивка 3: «Диагностика» — прогон RAM паттернами 0x5555/0xAAAA и отчёт PASS/FAIL.
    // Экран: строки 0..10 (строка 11 — статус терминала). После проверки HLT: кадр остаётся на экране.
    private const string DiagnosticSource = """
        start:
            JMP run_diag
        ; PrintNum: печатает Y (0..65535) в Z знакомест с адреса X; атрибут клеток — в [_numAttr].
        ; Ведущие нули заменяются пробелами. Портит A, B, I, J, X, Y, Z.
        PrintNum:
            CMP Z, 0
            JZ _print_num_ret
            MOV J, Z
            MOV I, X
            ADD I, Z
            SUB I, 1
        _print_num_fill:
            MOV A, Y
            MOD A, 10
            DIV Y, 10
            ADD A, 48
            OR A, [_numAttr]
            MOV [I], A
            SUB I, 1
            SUB Z, 1
            CMP Z, 0
            JNZ _print_num_fill
            MOV B, X
        _print_num_trim:
            CMP J, 1
            JZ _print_num_ret
            MOV A, [B]
            AND A, 0x00FF
            CMP A, 48
            JNZ _print_num_ret
            MOV A, 32
            OR A, [_numAttr]
            MOV [B], A
            ADD B, 1
            SUB J, 1
            JMP _print_num_trim
        _print_num_ret:
            RET
        ; CopyStr: копирует строку с нулевым терминатором из RAM[Y] в RAM[X] вместе с атрибутами.
        CopyStr:
            MOV A, [Y]
            CMP A, 0
            JZ _copy_str_ret
            MOV [X], A
            ADD X, 1
            ADD Y, 1
            JMP CopyStr
        _copy_str_ret:
            RET
        run_diag:
            MOV I, 0x0200
            MOV J, 0
            MOV C, 0x5555
            MOV X, 0xAAAA
        test_loop:
            MOV [I], C
            MOV A, [I]
            CMP A, C
            JZ ok_one
            ADD J, 1
        ok_one:
            MOV [I], X
            MOV A, [I]
            CMP A, X
            JZ ok_two
            ADD J, 1
        ok_two:
            ADD I, 1
            MOV A, I
            CMP A, 0x0800
            JB test_loop
            MOV [_numAttr], 0x0F00
            MOV [_errors], J
            MOV X, row3
            ADD X, 13
            MOV Y, J
            MOV Z, 5
            CALL PrintNum
            MOV A, [_errors]
            CMP A, 0
            JNZ failed
            MOV Y, str_pass
            JMP set_result
        failed:
            MOV Y, str_fail
        set_result:
            MOV X, row2
            ADD X, 8
            CALL CopyStr
            IN A, 0
            MOV [_numAttr], 0x0B00
            MOV X, row4
            ADD X, 12
            MOV Y, A
            MOV Z, 5
            CALL PrintNum
            HLT
        _numAttr:
            .word 0
        _errors:
            .word 0
        str_pass:
            .str "PASS", 10
            .word 0
        str_fail:
            .str "FAIL", 12
            .word 0
        .org 0x0E00
        row0:
            .str "ARCHITECTOR-16 // DIAG-16       ", 14, 1
        row1:
            .str "--------------------------------", 8
        row2:
            .str "RESULT:                         ", 10
        row3:
            .str "ERRORS:                         ", 10
        row4:
            .str "TICKS:                          ", 11
        row5:
            .str "RAM 0x0200..0x07FF TESTED       ", 10
        row6:
            .str "PATTERNS 0x5555 / 0xAAAA        ", 10
        row7:
            .str "NO DATA LOSS. NO WARRANTY.      ", 10
        row8:
            .str "--------------------------------", 8
        row9:
            .str "HALTED AFTER DIAGNOSTIC         ", 14
        row10:
            .str "1 TICK = 1 UPDATE               ", 7
        """;

    // Прошивка 4: «Секундомер» — детерминированные часы от порта TICK (60 тактов = 1 секунда).
    // Порт 0 читается каждый цикл, поэтому показания совпадают на хосте и в реплее.
    private const string TimerSource = """
        start:
            JMP main_loop
        ; PrintPad: печатает Y в Z знакомест с адреса X с ведущими нулями; атрибут — в [_numAttr].
        ; Портит A, I, Y, Z.
        PrintPad:
            CMP Z, 0
            JZ _pad_ret
            MOV I, X
            ADD I, Z
            SUB I, 1
        _pad_fill:
            MOV A, Y
            MOD A, 10
            DIV Y, 10
            ADD A, 48
            OR A, [_numAttr]
            MOV [I], A
            SUB I, 1
            SUB Z, 1
            CMP Z, 0
            JNZ _pad_fill
        _pad_ret:
            RET
        main_loop:
            IN A, 0
            MOV [_tick], A
            MOV B, A
            DIV B, 60
            MOV C, B
            MOD C, 60
            MOV [_seconds], C
            MOV X, B
            DIV X, 60
            MOV [_minutes], X
            DIV X, 60
            MOV [_hours], X
            MOV [_numAttr], 0x0F00
            MOV X, row3
            ADD X, 5
            MOV Y, [_hours]
            MOV Z, 2
            CALL PrintPad
            MOV X, row3
            ADD X, 8
            MOV Y, [_minutes]
            MOV Z, 2
            CALL PrintPad
            MOV X, row3
            ADD X, 11
            MOV Y, [_seconds]
            MOV Z, 2
            CALL PrintPad
            MOV [_numAttr], 0x0E00
            MOV X, row3
            ADD X, 20
            MOV Y, [_tick]
            MOV Z, 5
            CALL PrintPad
            WAIT
            JMP main_loop
        _numAttr:
            .word 0
        _tick:
            .word 0
        _hours:
            .word 0
        _minutes:
            .word 0
        _seconds:
            .word 0
        .org 0x0E00
        row0:
            .str "ARCHITECTOR-16 // TIMER-16      ", 14, 1
        row1:
            .str "--------------------------------", 8
        row2:
            .str "SHIP TIME SINCE BOOT            ", 10
        row3:
            .str "TIME 00:00:00  TICK 00000       ", 15
        row4:
            .str "60 HZ TICKS => 1 SEC = 60 TICKS ", 10
        row5:
            .str "CLOCK IS DETERMINISTIC, NOT UTC ", 10
        row6:
            .str "NO TIMEZONES IN DEEP SPACE      ", 10
        row7:
            .str "--------------------------------", 8
        row8:
            .str "TASK: WATCH THE NUMBERS GROW    ", 10
        row9:
            .str "WARP CLOCK: STABLE              ", 11
        row10:
            .str "1 TICK = 1 UPDATE   WAIT LOOP   ", 7
        """;

    // Прошивка 5: «Осциллограф» — история скорости из 16 выборок, столбцы на телетекст-поле.
    // Выборки хранятся в RAM 0x0800..0x080F (выше кода и ниже экрана) и сдвигаются каждый цикл.
    private const string ScopeSource = """
        start:
            JMP main_loop
        ; CopyStr: копирует строку с нулевым терминатором из RAM[Y] в RAM[X] вместе с атрибутами.
        CopyStr:
            MOV A, [Y]
            CMP A, 0
            JZ _copy_str_ret
            MOV [X], A
            ADD X, 1
            ADD Y, 1
            JMP CopyStr
        _copy_str_ret:
            RET
        ; PrintNum: печатает Y в Z знакомест с адреса X; ведущие нули — пробелами. Портит A, B, I, J, X, Y, Z.
        PrintNum:
            CMP Z, 0
            JZ _print_num_ret
            MOV J, Z
            MOV I, X
            ADD I, Z
            SUB I, 1
        _print_num_fill:
            MOV A, Y
            MOD A, 10
            DIV Y, 10
            ADD A, 48
            OR A, [_numAttr]
            MOV [I], A
            SUB I, 1
            SUB Z, 1
            CMP Z, 0
            JNZ _print_num_fill
            MOV B, X
        _print_num_trim:
            CMP J, 1
            JZ _print_num_ret
            MOV A, [B]
            AND A, 0x00FF
            CMP A, 48
            JNZ _print_num_ret
            MOV A, 32
            OR A, [_numAttr]
            MOV [B], A
            ADD B, 1
            SUB J, 1
            JMP _print_num_trim
        _print_num_ret:
            RET
        main_loop:
            MOV X, 0x0800
            MOV I, 0x0801
            MOV J, 15
        shift_loop:
            MOV A, [I]
            MOV [X], A
            ADD X, 1
            ADD I, 1
            SUB J, 1
            CMP J, 0
            JNZ shift_loop
            IN A, 1
            DIV A, 100
            CMP A, 8
            JB store_sample
            MOV A, 8
        store_sample:
            MOV [0x080F], A
            ; CopyStr продвигает Y до терминатора, поэтому перед каждой строкой Y задаётся заново.
            MOV Y, str_blank
            MOV X, row2
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row3
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row4
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row5
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row6
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row7
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row8
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row9
            CALL CopyStr
            MOV Y, str_blank
            MOV X, row10
            CALL CopyStr
            IN A, 1
            MOV [_numAttr], 0x0F00
            MOV X, row1
            ADD X, 7
            MOV Y, A
            MOV Z, 4
            CALL PrintNum
            MOV I, 0x0800
            MOV J, 16
        draw_loop:
            MOV A, [I]
            MOV B, A
            MUL B, 32
            MOV C, row10
            SUB C, B
            MOV B, 16
            SUB B, J
            ADD C, B
            ADD C, 8
            MOV Z, 0x0A00
            CMP A, 4
            JB color_ready
            MOV Z, 0x0E00
            CMP A, 7
            JB color_ready
            MOV Z, 0x0C00
        color_ready:
            MOV B, 42
            OR B, Z
            MOV [C], B
            ADD I, 1
            SUB J, 1
            CMP J, 0
            JNZ draw_loop
            WAIT
            JMP main_loop
        _numAttr:
            .word 0
        str_blank:
            .str "                                ", 10
            .word 0
        .org 0x0E00
        row0:
            .str "ARCHITECTOR-16 // SCOPE-16      ", 14, 1
        row1:
            .str "SPEED:      UNITS 16 SAMPLES    ", 10
        row2:
            .str "                                ", 10
        row3:
            .str "                                ", 10
        row4:
            .str "                                ", 10
        row5:
            .str "                                ", 10
        row6:
            .str "                                ", 10
        row7:
            .str "                                ", 10
        row8:
            .str "                                ", 10
        row9:
            .str "                                ", 10
        row10:
            .str "                                ", 10
        """;
}
