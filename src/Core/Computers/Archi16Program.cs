namespace DarkSpace.Core.Computers;

/// <summary>Скомпилированная программа для БЦВМ «Архитектор-16».</summary>
/// <param name="Name">Отображаемое имя программы (прошивки).</param>
/// <param name="Words">Слова образа памяти, начиная с адреса 0; длина не больше размера RAM.</param>
public sealed record Archi16Program(string Name, ushort[] Words);
