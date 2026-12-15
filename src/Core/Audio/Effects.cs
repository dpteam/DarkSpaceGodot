using System;

namespace DarkSpace.Core.Audio;

/// <summary>Небольшие эффекты: насыщение, биткраш, дилей, реверб, панорама.</summary>
public static class Waveshaper
{
    /// <summary>Мягкое насыщение <c>tanh(drive·x)/tanh(drive)</c>.</summary>
    /// <param name="x">Вход.</param>
    /// <param name="drive">Степень перегруза (&gt; 0).</param>
    public static float Saturate(float x, float drive)
    {
        if (drive <= 0.0001f)
        {
            return x;
        }

        return MathF.Tanh(drive * x) / MathF.Tanh(drive);
    }

    /// <summary>Квантование с удержанием (PS1-лоу-фай): <paramref name="bits"/> бит, шаг <paramref name="hold"/>.</summary>
    /// <param name="x">Вход.</param>
    /// <param name="bits">Разрядность (2..16).</param>
    /// <param name="hold">Удержание в сэмплах (&gt;= 1).</param>
    public static float CrushSample(float x, int bits, int hold)
    {
        _ = hold;
        int levels = (1 << Math.Clamp(bits - 1, 1, 15)) - 1;
        float clamped = Math.Clamp(x, -1f, 1f);
        return MathF.Round(clamped * levels) / levels;
    }
}

/// <summary>Биткрашер с удержанием сэмплов (stateful).</summary>
public sealed class BitCrusher
{
    private readonly int _bits;
    private readonly int _hold;
    private float _held;
    private int _counter;

    /// <summary>Создаёт биткрашер.</summary>
    /// <param name="bits">Разрядность квантования (2..16).</param>
    /// <param name="hold">Удержание сэмплов (&gt;= 1).</param>
    public BitCrusher(int bits, int hold)
    {
        _bits = Math.Clamp(bits, 2, 16);
        _hold = Math.Max(1, hold);
    }

    /// <summary>Обрабатывает один сэмпл.</summary>
    /// <param name="input">Вход.</param>
    public float Process(float input)
    {
        if (_counter <= 0)
        {
            _held = Waveshaper.CrushSample(input, _bits, _hold);
            _counter = _hold;
        }

        _counter--;
        return _held;
    }
}

/// <summary>Дилей с обратной связью и ФНЧ в петле; выход — только влажный сигнал.</summary>
public sealed class FeedbackDelay
{
    private readonly float[] _buffer;
    private readonly float _damp;
    private int _position;
    private float _lowPassed;

    /// <summary>Уровень влажного сигнала (линейный).</summary>
    public float Wet { get; set; }

    /// <summary>Коэффициент обратной связи (0..0.95).</summary>
    public float Feedback { get; set; }

    /// <summary>Создаёт дилей.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="delaySeconds">Задержка, с.</param>
    /// <param name="feedback">Обратная связь.</param>
    /// <param name="wet">Влажный уровень.</param>
    /// <param name="dampHz">Срез ФНЧ в петле, Гц.</param>
    public FeedbackDelay(int sampleRate, float delaySeconds, float feedback, float wet, float dampHz = 3000f)
    {
        int length = Math.Max(1, (int)MathF.Round(delaySeconds * sampleRate));
        _buffer = new float[length];
        _damp = OnePole.Coefficient(sampleRate, dampHz);
        Feedback = feedback;
        Wet = wet;
    }

    /// <summary>Обрабатывает один сэмпл, возвращая влажную часть.</summary>
    /// <param name="input">Вход.</param>
    public float Process(float input)
    {
        float delayed = _buffer[_position];
        _lowPassed += _damp * (delayed - _lowPassed);
        _buffer[_position] = input + (_lowPassed * Feedback);
        _position++;
        if (_position >= _buffer.Length)
        {
            _position = 0;
        }

        return delayed * Wet;
    }

    /// <summary>Сбрасывает состояние линии задержки.</summary>
    public void Reset()
    {
        Array.Clear(_buffer);
        _position = 0;
        _lowPassed = 0f;
    }
}

/// <summary>
/// Упрощённый реверб Шрёдера—Фриверба (4 комба + 2 всепроходных), моно-канал.
/// </summary>
/// <remarks>Для стерео создаются два экземпляра с разными задержками; выход — только влажный сигнал.</remarks>
public sealed class SchroederReverb
{
    private static readonly int[] CombDelays = { 1557, 1617, 1491, 1422 };
    private static readonly int[] AllPassDelays = { 225, 556 };
    private const float AllPassGain = 0.5f;

    private readonly float[][] _combBuffers;
    private readonly int[] _combPositions;
    private readonly float[] _combLowPass;
    private readonly float _feedback;
    private readonly float _damp;
    private readonly float[][] _allPassBuffers;
    private readonly int[] _allPassPositions;
    private readonly int _channelOffset;

    /// <summary>Создаёт реверб для одного канала.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="feedback">Обратная связь комбов (0.7..0.88; больше — длиннее хвост).</param>
    /// <param name="channelOffset">Сдвиг длин линий (0 — левый, 23 — правый для стерео-разницы).</param>
    /// <param name="dampHz">Срез демпфирующего ФНЧ в петле, Гц.</param>
    public SchroederReverb(int sampleRate, float feedback = 0.82f, int channelOffset = 0, float dampHz = 3000f)
    {
        float scale = sampleRate / 44100f;
        _feedback = feedback;
        _channelOffset = channelOffset;
        _damp = OnePole.Coefficient(sampleRate, dampHz);
        _combBuffers = new float[CombDelays.Length][];
        _combPositions = new int[CombDelays.Length];
        _combLowPass = new float[CombDelays.Length];
        for (int i = 0; i < CombDelays.Length; i++)
        {
            int length = Math.Max(1, (int)MathF.Round((CombDelays[i] + channelOffset) * scale));
            _combBuffers[i] = new float[length];
        }

        _allPassBuffers = new float[AllPassDelays.Length][];
        _allPassPositions = new int[AllPassDelays.Length];
        for (int i = 0; i < AllPassDelays.Length; i++)
        {
            int length = Math.Max(1, (int)MathF.Round((AllPassDelays[i] + channelOffset) * scale));
            _allPassBuffers[i] = new float[length];
        }
    }

    /// <summary>Обрабатывает один сэмпл, возвращая влажный (только реверберированный) сигнал.</summary>
    /// <param name="input">Вход.</param>
    public float Process(float input)
    {
        float sum = 0f;
        for (int i = 0; i < _combBuffers.Length; i++)
        {
            float[] buffer = _combBuffers[i];
            int position = _combPositions[i];
            float output = buffer[position];
            _combLowPass[i] += _damp * (output - _combLowPass[i]);
            buffer[position] = input + (_combLowPass[i] * _feedback);
            position++;
            if (position >= buffer.Length)
            {
                position = 0;
            }

            _combPositions[i] = position;
            sum += output;
        }

        sum *= 0.25f;
        for (int i = 0; i < _allPassBuffers.Length; i++)
        {
            float[] buffer = _allPassBuffers[i];
            int position = _allPassPositions[i];
            float buffered = buffer[position];
            float output = (-sum) + buffered;
            buffer[position] = sum + (buffered * AllPassGain);
            position++;
            if (position >= buffer.Length)
            {
                position = 0;
            }

            _allPassPositions[i] = position;
            sum = output;
        }

        return sum;
    }

    /// <summary>Сбрасывает состояние реверба.</summary>
    public void Reset()
    {
        for (int i = 0; i < _combBuffers.Length; i++)
        {
            Array.Clear(_combBuffers[i]);
            _combPositions[i] = 0;
            _combLowPass[i] = 0f;
        }

        for (int i = 0; i < _allPassBuffers.Length; i++)
        {
            Array.Clear(_allPassBuffers[i]);
            _allPassPositions[i] = 0;
        }
    }
}

/// <summary>Панорамирование и микширование.</summary>
public static class MixUtil
{
    /// <summary>Равномощная панорама: <c>L = x·cos(θ), R = x·sin(θ), θ = (pan+1)·π/4</c>.</summary>
    /// <param name="sample">Моно-сэмпл.</param>
    /// <param name="pan">Панорама [−1; 1].</param>
    /// <param name="left">Левый выход.</param>
    /// <param name="right">Правый выход.</param>
    public static void Pan(float sample, float pan, out float left, out float right)
    {
        double angle = (Math.Clamp(pan, -1f, 1f) + 1.0) * Math.PI * 0.25;
        left = sample * (float)Math.Cos(angle);
        right = sample * (float)Math.Sin(angle);
    }
}
