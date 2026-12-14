using System.Collections.Generic;

namespace DarkSpace.Core.Computers;

/// <summary>
/// Встроенные прошивки БЦВМ «Архитектор-16», собираемые ассемблером при статической инициализации.
/// </summary>
public static class Archi16Programs
{
    /// <summary>Количество встроенных прошивок.</summary>
    public const int Count = 3;

    private const string ChargeName = "ПРП-1 Заряд";
    private const string ScreenTestName = "Тест экрана";
    private const string WatchdogName = "Сторож";

    private static readonly Archi16Program[] Programs = BuildPrograms();

    private static readonly IReadOnlyList<string> ProgramNames = Array.AsReadOnly(
        new[] { Programs[0].Name, Programs[1].Name, Programs[2].Name });

    /// <summary>Имена встроенных прошивок в порядке идентификаторов.</summary>
    public static IReadOnlyList<string> Names => ProgramNames;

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
}
