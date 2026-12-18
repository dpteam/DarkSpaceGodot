using System;
using System.Text;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Секретный код включения TTS-профиля: набор букв «азбука» (латиницей — «azbuka»).
/// </summary>
/// <remarks>
/// <para>
/// Класс — чистый автомат без движка, времени и случайности: <see cref="Feed"/> получает по одной
/// букве, хранит скользящее окно последних символов и сообщает, когда набрано слово целиком.
/// Латинские <c>a z b u k</c> приводятся к кириллическим <c>а з б у к</c>, поэтому код набирается
/// в любой раскладке. Любой не-буквенный ввод сбрасывает набор, как и смена фокуса
/// (<see cref="Reset"/>).
/// </para>
/// <para>
/// Код не раскрывается в UI: он только переключает профиль, а выйти из секретного профиля можно
/// обычной кнопкой (следующий профиль — «Классика»). Это делает состояние безопасным и обратимым.
/// </para>
/// </remarks>
public sealed class SoundProfileSecretCode
{
    /// <summary>Код кириллицей.</summary>
    public const string CyrillicCode = "азбука";

    /// <summary>Тот же код в латинской раскладке.</summary>
    public const string LatinCode = "azbuka";

    private readonly StringBuilder _typed = new(CyrillicCode.Length);
    private readonly char[] _normalized = new char[CyrillicCode.Length];

    /// <summary>Сколько символов набрано в текущем окне (для диагностики/тестов).</summary>
    public int Length => _typed.Length;

    /// <summary>Набранный хвост в нормализованном виде (для диагностики/тестов).</summary>
    public string Typed => _typed.ToString();

    /// <summary>Очищает набор (закрытие панели, смена вкладки, Esc).</summary>
    public void Reset() => _typed.Clear();

    /// <summary>
    /// Добавляет введённый символ. Не-буквы и пустые символы сбрасывают набор.
    /// </summary>
    /// <param name="typed">Символ с клавиатуры.</param>
    /// <returns><see langword="true"/>, если последний символ завершил код (набор очищается).</returns>
    public bool Feed(char typed)
    {
        char normalized = Normalize(typed);
        if (normalized == '\0')
        {
            _typed.Clear();
            return false;
        }

        _typed.Append(normalized);
        int overflow = _typed.Length - CyrillicCode.Length;
        if (overflow > 0)
        {
            _typed.Remove(0, overflow);
        }

        if (!MatchesCode())
        {
            return false;
        }

        _typed.Clear();
        return true;
    }

    /// <summary>
    /// Приводит символ к нижнему регистру кириллицы; латинские буквы кода получают кириллический
    /// эквивалент. Не-буквы дают <c>'\0'</c>.
    /// </summary>
    /// <param name="typed">Символ с клавиатуры.</param>
    public static char Normalize(char typed)
    {
        if (!char.IsLetter(typed))
        {
            return '\0';
        }

        char lower = char.ToLowerInvariant(typed);
        return lower switch
        {
            'a' => 'а',
            'z' => 'з',
            'b' => 'б',
            'u' => 'у',
            'k' => 'к',
            _ => lower,
        };
    }

    private bool MatchesCode()
    {
        if (_typed.Length != CyrillicCode.Length)
        {
            return false;
        }

        for (int i = 0; i < CyrillicCode.Length; i++)
        {
            _normalized[i] = _typed[i];
        }

        return _normalized.AsSpan().SequenceEqual(CyrillicCode.AsSpan());
    }
}