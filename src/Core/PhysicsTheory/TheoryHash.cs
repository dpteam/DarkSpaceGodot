using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Детерминированный хеш для рисков, аварий и лабораторных проверок.</summary>
/// <remarks>
/// FNV-1a 64 бита по UTF-16 коду строки. Не зависит от хеш-кода объекта, рантайма,
/// культуры и времени: одинаковые входные данные всегда дают одинаковый результат.
/// </remarks>
public static class TheoryHash
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;
    private const double UnitDivisor = 9007199254740992.0;

    /// <summary>Вычисляет FNV-1a 64-битный хеш строки.</summary>
    /// <param name="text">Входная строка.</param>
    /// <returns>Хеш.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static ulong Fnv1a64(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ulong hash = OffsetBasis;
        foreach (char symbol in text)
        {
            hash ^= (byte)(symbol & 0xFF);
            hash *= Prime;
            hash ^= (byte)(symbol >> 8);
            hash *= Prime;
        }

        return hash;
    }

    /// <summary>Превращает строку и номер попытки в число в диапазоне [0; 1).</summary>
    /// <param name="text">Соль: идентификатор узла или лаборатории.</param>
    /// <param name="attemptIndex">Номер попытки; отрицательный приводится к нулю.</param>
    /// <returns>Детерминированное число в диапазоне [0; 1).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static double Unit(string text, int attemptIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(text);
        string salted = text + "#" + Math.Max(0, attemptIndex).ToString(CultureInfo.InvariantCulture);
        ulong hash = Fnv1a64(salted);
        return (hash >> 11) * (1.0 / UnitDivisor);
    }

    /// <summary>Детерминированно проверяет, сработал ли риск.</summary>
    /// <param name="text">Соль: идентификатор узла или лаборатории.</param>
    /// <param name="attemptIndex">Номер попытки.</param>
    /// <param name="chance">Вероятность в диапазоне [0; 1]; значения вне диапазона прижимаются.</param>
    /// <returns><see langword="true"/>, если риск сработал.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static bool Roll(string text, int attemptIndex, double chance)
    {
        if (double.IsNaN(chance) || chance <= 0.0)
        {
            return false;
        }

        if (chance >= 1.0)
        {
            return true;
        }

        return Unit(text, attemptIndex) < chance;
    }
}