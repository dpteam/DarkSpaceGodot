using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// TPT State Variable Filter (Zavalishin): устойчив при модуляции среза, даёт LP/BP/HP за один проход.
/// </summary>
/// <remarks>
/// BP в этой форме имеет пик Q на частоте среза; для единичного BP домножьте на <c>k = 1/Q</c>.
/// Состояние хранится в double; экземпляр не потокобезопасен.
/// </remarks>
public struct Svf
{
    private double _ic1;
    private double _ic2;

    /// <summary>Сбрасывает состояние фильтра в ноль.</summary>
    public void Reset()
    {
        _ic1 = 0.0;
        _ic2 = 0.0;
    }

    /// <summary>Вычисляет коэффициент <c>g = tan(π·fc/fs)</c> с ограничением среза ниже 0.45·fs.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="cutoffHz">Желаемый срез, Гц.</param>
    public static double G(double sampleRate, double cutoffHz)
    {
        double fc = Math.Clamp(cutoffHz, 10.0, sampleRate * 0.45);
        return Math.Tan(Math.PI * fc / sampleRate);
    }

    /// <summary>Вычисляет коэффициенты фильтра для фиксированного сэмпла (для блочной модуляции среза).</summary>
    /// <param name="g">Коэффициент <see cref="G"/>.</param>
    /// <param name="k">1/Q (демпфирование).</param>
    /// <param name="a1">Коэффициент a1.</param>
    /// <param name="a2">Коэффициент a2.</param>
    /// <param name="a3">Коэффициент a3.</param>
    public static void Prepare(double g, double k, out double a1, out double a2, out double a3)
    {
        a1 = 1.0 / (1.0 + (g * (g + k)));
        a2 = g * a1;
        a3 = g * a2;
    }

    /// <summary>Обрабатывает один сэмпл, возвращая LP, BP (с пиком Q) и HP.</summary>
    /// <param name="input">Входной сэмпл.</param>
    /// <param name="g">Коэффициент <see cref="G"/>.</param>
    /// <param name="k">1/Q (демпфирование).</param>
    /// <param name="lowPass">Выход ФНЧ.</param>
    /// <param name="bandPass">Выход ПФ (с усилением Q на срезе).</param>
    /// <param name="highPass">Выход ФВЧ.</param>
    public void Process(float input, double g, double k, out float lowPass, out float bandPass, out float highPass)
    {
        Prepare(g, k, out double a1, out double a2, out double a3);
        ProcessPrecomputed(input, a1, a2, a3, k, out lowPass, out bandPass, out highPass);
    }

    /// <summary>Обрабатывает сэмпл с заранее посчитанными коэффициентами (без деления на каждом сэмпле).</summary>
    /// <param name="input">Входной сэмпл.</param>
    /// <param name="a1">Коэффициент <see cref="Prepare"/>.</param>
    /// <param name="a2">Коэффициент <see cref="Prepare"/>.</param>
    /// <param name="a3">Коэффициент <see cref="Prepare"/>.</param>
    /// <param name="k">1/Q (демпфирование).</param>
    /// <param name="lowPass">Выход ФНЧ.</param>
    /// <param name="bandPass">Выход ПФ (с усилением Q на срезе).</param>
    /// <param name="highPass">Выход ФВЧ.</param>
    public void ProcessPrecomputed(
        float input,
        double a1,
        double a2,
        double a3,
        double k,
        out float lowPass,
        out float bandPass,
        out float highPass)
    {
        double v3 = input - _ic2;
        double v1 = (a1 * _ic1) + (a2 * v3);
        double v2 = _ic2 + (a2 * _ic1) + (a3 * v3);
        _ic1 = (2.0 * v1) - _ic1;
        _ic2 = (2.0 * v2) - _ic2;
        lowPass = (float)v2;
        bandPass = (float)v1;
        highPass = (float)(input - (k * v1) - v2);
    }
}

/// <summary>Однополюсный ФНЧ/ФВЧ с экспоненциальным коэффициентом.</summary>
public struct OnePole
{
    private float _state;

    /// <summary>Сбрасывает состояние.</summary>
    public void Reset() => _state = 0f;

    /// <summary>Коэффициент сглаживания <c>a = 1 − exp(−2π·fc/fs)</c>.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="cutoffHz">Частота среза, Гц.</param>
    public static float Coefficient(float sampleRate, float cutoffHz)
    {
        float fc = Math.Clamp(cutoffHz, 0.1f, sampleRate * 0.49f);
        return 1f - MathF.Exp(-2f * MathF.PI * fc / sampleRate);
    }

    /// <summary>Обрабатывает сэмпл как ФНЧ.</summary>
    /// <param name="input">Вход.</param>
    /// <param name="coefficient">Коэффициент <see cref="Coefficient"/>.</param>
    public float LowPass(float input, float coefficient)
    {
        _state += coefficient * (input - _state);
        return _state;
    }

    /// <summary>Обрабатывает сэмпл как ФВЧ (вход минус ФНЧ).</summary>
    /// <param name="input">Вход.</param>
    /// <param name="coefficient">Коэффициент <see cref="Coefficient"/>.</param>
    public float HighPass(float input, float coefficient)
    {
        _state += coefficient * (input - _state);
        return input - _state;
    }
}

/// <summary>
/// Полосовой (peaking) биквад RBJ в double-состоянии (DF-II transposed): усиление/ослабление полосы.
/// </summary>
/// <remarks>
/// Используется для pinna-гребней HRTF-спатиализатора и резонанса корпуса в акустической среде.
/// Коэффициенты считаются заново в <see cref="SetPeaking"/>; экземпляр не потокобезопасен.
/// </remarks>
public struct PeakingBiquad
{
    private double _b0;
    private double _b1;
    private double _b2;
    private double _a1;
    private double _a2;
    private double _z1;
    private double _z2;

    /// <summary>Настраивает полосовой фильтр с заданным центром, добротностью и усилением в dB.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="frequencyHz">Центральная частота, Гц (клампится в [20; 0.45·fs]).</param>
    /// <param name="q">Добротность (клампится в [0.1; 20]).</param>
    /// <param name="gainDb">Усиление в центре полосы, дБ (положительное — пик, отрицательное — гребень).</param>
    public void SetPeaking(int sampleRate, float frequencyHz, float q, float gainDb)
    {
        double fs = sampleRate > 0 ? sampleRate : 44100.0;
        double f0 = Math.Clamp(frequencyHz, 20.0, fs * 0.45);
        double qSafe = Math.Clamp(q, 0.1, 20.0);
        double a = Math.Pow(10.0, gainDb / 40.0);
        double w0 = 2.0 * Math.PI * f0 / fs;
        double cos = Math.Cos(w0);
        double alpha = Math.Sin(w0) / (2.0 * qSafe);
        double a0 = 1.0 + (alpha / a);
        _b0 = (1.0 + (alpha * a)) / a0;
        _b1 = (-2.0 * cos) / a0;
        _b2 = (1.0 - (alpha * a)) / a0;
        _a1 = (-2.0 * cos) / a0;
        _a2 = (1.0 - (alpha / a)) / a0;
        _z1 = 0.0;
        _z2 = 0.0;
    }

    /// <summary>Сбрасывает состояние фильтра в ноль.</summary>
    public void Reset()
    {
        _z1 = 0.0;
        _z2 = 0.0;
    }

    /// <summary>Обрабатывает один сэмпл.</summary>
    /// <param name="input">Входной сэмпл.</param>
    public double Process(double input)
    {
        double output = (_b0 * input) + _z1;
        _z1 = (_b1 * input) - (_a1 * output) + _z2;
        _z2 = (_b2 * input) - (_a2 * output);
        return output;
    }
}

/// <summary>DC-блокер: однополюсный ФВЧ с частотой среза около 20 Гц.</summary>
public struct DcBlocker
{
    private float _lastInput;
    private float _lastOutput;
    private float _r;

    /// <summary>Инициализирует коэффициент по частоте дискретизации.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="cutoffHz">Частота среза, Гц (по умолчанию 20).</param>
    public void Init(float sampleRate, float cutoffHz = 20f)
    {
        _r = MathF.Exp(-2f * MathF.PI * cutoffHz / sampleRate);
        _lastInput = 0f;
        _lastOutput = 0f;
    }

    /// <summary>Обрабатывает один сэмпл.</summary>
    /// <param name="input">Входной сэмпл.</param>
    public float Process(float input)
    {
        float output = input - _lastInput + (_r * _lastOutput);
        _lastInput = input;
        _lastOutput = output;
        return output;
    }

    /// <summary>Сбрасывает состояние.</summary>
    public void Reset()
    {
        _lastInput = 0f;
        _lastOutput = 0f;
    }
}
