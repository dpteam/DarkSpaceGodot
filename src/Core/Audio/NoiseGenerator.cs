using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Детерминированные генераторы белого, розового и коричневого шума на <see cref="DeterministicRandom"/>.
/// </summary>
/// <remarks>
/// Розовый шум — трёхполюсный фильтр Пола Келлета; коэффициенты полюсов пересчитываются
/// от 44.1 кГц под фактическую частоту дискретизации. Коричневый — интегратор с утечкой.
/// </remarks>
public sealed class NoiseGenerator
{
    private const double ReferenceRate = 44100.0;
    private const double PinkPole0 = 0.99765;
    private const double PinkPole1 = 0.96300;
    private const double PinkPole2 = 0.57000;

    private readonly DeterministicRandom _rng;
    private readonly double _pole0;
    private readonly double _pole1;
    private readonly double _pole2;
    private double _pink0;
    private double _pink1;
    private double _pink2;
    private double _brown;
    private float _held;
    private int _holdCounter;

    /// <summary>Создаёт генератор с заданным сидом.</summary>
    /// <param name="seed">Детерминированный сид.</param>
    /// <param name="sampleRate">Частота дискретизации для настройки розового фильтра.</param>
    public NoiseGenerator(ulong seed, int sampleRate)
    {
        _rng = new DeterministicRandom(seed);
        double ratio = ReferenceRate / Math.Max(1, sampleRate);
        _pole0 = Math.Pow(PinkPole0, ratio);
        _pole1 = Math.Pow(PinkPole1, ratio);
        _pole2 = Math.Pow(PinkPole2, ratio);
    }

    /// <summary>Белый шум в диапазоне [−1; 1).</summary>
    public float NextWhite()
    {
        return (float)((_rng.NextDouble() * 2.0) - 1.0);
    }

    /// <summary>Розовый шум (спектр ~1/f), типичный размах около ±0.5.</summary>
    public float NextPink()
    {
        double w = (_rng.NextDouble() * 2.0) - 1.0;
        _pink0 = (_pole0 * _pink0) + (w * 0.0990460);
        _pink1 = (_pole1 * _pink1) + (w * 0.2965164);
        _pink2 = (_pole2 * _pink2) + (w * 1.0526913);
        return (float)((_pink0 + _pink1 + _pink2 + (0.1848 * w)) * 0.25);
    }

    /// <summary>Коричневый шум (интегратор с утечкой), типичный размах около ±0.7.</summary>
    public float NextBrown()
    {
        double w = (_rng.NextDouble() * 2.0) - 1.0;
        _brown = (_brown + (0.02 * w)) / 1.02;
        return (float)(_brown * 3.5);
    }

    /// <summary>Sample-and-hold белого шума с удержанием <paramref name="holdSamples"/> сэмплов.</summary>
    /// <param name="holdSamples">Длина удержания в сэмплах (&gt;= 1).</param>
    public float NextSampleAndHold(int holdSamples)
    {
        int hold = Math.Max(1, holdSamples);
        if (_holdCounter <= 0)
        {
            _held = NextWhite();
            _holdCounter = hold;
        }

        _holdCounter--;
        return _held;
    }
}
