namespace DarkSpace.Core.Computers;

/// <summary>Неизменяемый снимок состояния БЦВМ «Архитектор-16» для сохранения и UI.</summary>
/// <param name="Registers">Регистры A, B, C, X, Y, Z, I, J (всегда 8 элементов).</param>
/// <param name="Pc">Текущий счётчик инструкций (адрес в словах).</param>
/// <param name="Halted">Остановлена ли машина инструкцией HLT или методом Stop.</param>
/// <param name="Faulted">Была ли зафиксирована аппаратная ошибка (недопустимый код/регистр, переполнение стека).</param>
/// <param name="Cycles">Суммарное число выполненных тактов CPU с момента последнего сброса.</param>
/// <param name="LoadedProgramId">Идентификатор загруженной программы или -1, если программа не загружена.</param>
/// <param name="LoadedProgramName">Имя загруженной программы или пустая строка.</param>
/// <param name="JumpCharge">Текущий заряд прыжкового конденсатора, 0..1000.</param>
/// <param name="ChargeEnabled">Разрешена ли зарядка конденсатора.</param>
/// <param name="Alarm">Уровень тревоги, 0..3.</param>
/// <param name="ScreenLines">Ровно 12 строк экрана по 32 печатных ASCII-символа.</param>
/// <param name="ScreenAttributes">Ровно 384 атрибута клеток экрана: индекс row*32+col, младший ниббл — fg, старший — bg.</param>
public sealed record Archi16Snapshot(
    ushort[] Registers,
    ushort Pc,
    bool Halted,
    bool Faulted,
    ulong Cycles,
    int LoadedProgramId,
    string LoadedProgramName,
    int JumpCharge,
    bool ChargeEnabled,
    int Alarm,
    string[] ScreenLines,
    byte[] ScreenAttributes);
