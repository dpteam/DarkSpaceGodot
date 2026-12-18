using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Unique;

/// <summary>
/// Статический детерминированный шум срезов необычных механик: не потребляет состояние
/// <see cref="DeterministicRandom"/>, поэтому карта/цены восстанавливаются из одного сида.
/// </summary>
public static class UniqueNoise
{
    private const double UInt64ToUnit = 1.0 / 9007199254740992.0;

    /// <summary>Возвращает детерминированное равномерное число в [0; 1) по сиду, тегу и индексу.</summary>
    /// <param name="seed">Сид среза.</param>
    /// <param name="tag">Тег источника шума.</param>
    /// <param name="index">Индекс (номер клетки, тика, вопроса).</param>
    public static double Unit(ulong seed, string tag, int index)
    {
        ulong hash = SeedHelper.Combine(seed, tag, unchecked((ulong)(uint)index));
        hash = Mix(hash);
        return (hash >> 11) * UInt64ToUnit;
    }

    /// <summary>Возвращает детерминированное число в [-1; 1) по сиду, тегу и индексу.</summary>
    /// <param name="seed">Сид среза.</param>
    /// <param name="tag">Тег источника шума.</param>
    /// <param name="index">Индекс.</param>
    public static double Signed(ulong seed, string tag, int index) => (Unit(seed, tag, index) * 2.0) - 1.0;

    private static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
