using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Форматирование секретных кодов, буфера ввода и подсказок для интерфейса и аудита.
/// </summary>
/// <remarks>
/// Все методы чисто текстовые, используют инвариантную культуру для чисел и не зависят от
/// движка. Подсказки ещё не найденных кодов скрываются, пока игрок не найдёт
/// <see cref="SecretCodeCatalog.HintRevealThreshold"/> кодов.
/// </remarks>
public static class SecretCodeFormatter
{
    /// <summary>Текст скрытой подсказки до открытия порога.</summary>
    public const string HiddenHint = "??? — найдите ещё коды, чтобы открыть подсказки";

    /// <summary>Форматирует способ ввода кода в короткую нотацию.</summary>
    /// <param name="definition">Определение кода.</param>
    /// <returns>Нотация вроде «↑ ↑ ↓ ↓ …», «MISSINGNO», «Удерживать SELECT 2 с».</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string FormatInput(SecretCodeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        switch (definition.Kind)
        {
            case SecretCodeKind.TypedWord:
                return FormatTokenSequence(definition.Steps, compactLetters: true);
            case SecretCodeKind.Hold:
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"Удерживать {SecretInputTokens.Describe(definition.Steps[0])} {definition.HoldSeconds:0.##} с");
            case SecretCodeKind.Combo:
                var combo = new StringBuilder();
                for (int i = 0; i < definition.Steps.Count; i++)
                {
                    if (i > 0)
                    {
                        combo.Append(" + ");
                    }

                    combo.Append(SecretInputTokens.Describe(definition.Steps[i]));
                }

                combo.Append(string.Create(
                    CultureInfo.InvariantCulture,
                    $" ({definition.ComboWindowSeconds:0.##} с)"));
                return combo.ToString();
            default:
                return FormatTokenSequence(definition.Steps, compactLetters: true);
        }
    }

    /// <summary>Форматирует последовательность токенов: буквы компактно, кнопки через пробел.</summary>
    /// <param name="tokens">Токены в порядке ввода.</param>
    /// <param name="compactLetters">Склеивать ли подряд идущие буквы без пробелов.</param>
    /// <returns>Строка для интерфейса.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="tokens"/> равен <see langword="null"/>.</exception>
    public static string FormatTokenSequence(IReadOnlyList<SecretInputToken> tokens, bool compactLetters = true)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var builder = new StringBuilder(tokens.Count * 2);
        bool previousWasLetter = false;
        for (int i = 0; i < tokens.Count; i++)
        {
            SecretInputToken token = tokens[i];
            if (SecretInputTokens.IsLetter(token))
            {
                if (!compactLetters && builder.Length > 0)
                {
                    builder.Append(' ');
                }
                else if (compactLetters && !previousWasLetter && builder.Length > 0 && builder[^1] != ' ')
                {
                    builder.Append(' ');
                }

                builder.Append(SecretInputTokens.LetterChar(token));
                previousWasLetter = compactLetters;
            }
            else
            {
                if (builder.Length > 0 && builder[^1] != ' ')
                {
                    builder.Append(' ');
                }

                builder.Append(SecretInputTokens.Describe(token));
                previousWasLetter = false;
            }
        }

        return builder.ToString();
    }

    /// <summary>Форматирует текущий буфер ввода для оверлея.</summary>
    /// <param name="buffer">Записи буфера от старых к новым.</param>
    /// <returns>Компактная нотация либо «—» для пустого буфера.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="buffer"/> равен <see langword="null"/>.</exception>
    public static string FormatBuffer(IReadOnlyList<SecretInputBufferEntry> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Count == 0)
        {
            return "—";
        }

        var tokens = new List<SecretInputToken>(buffer.Count);
        for (int i = 0; i < buffer.Count; i++)
        {
            tokens.Add(buffer[i].Token);
        }

        return FormatTokenSequence(tokens, compactLetters: true);
    }

    /// <summary>Возвращает строку подсказки/карточки кода с учётом найденного и порога открытия.</summary>
    /// <param name="definition">Определение кода.</param>
    /// <param name="state">Текущее состояние (может быть <see langword="null"/> — как пустое).</param>
    /// <param name="catalog">Каталог (по умолчанию <see cref="SecretCodeCatalog.Default"/>).</param>
    /// <returns>Текст для списка подсказок/найденных кодов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string FormatHintLine(
        SecretCodeDefinition definition,
        SecretCodesState? state,
        SecretCodeCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        SecretCodeCatalog target = catalog ?? SecretCodeCatalog.Default;
        bool discovered = state?.IsDiscovered(definition.Id, target) == true;
        if (discovered)
        {
            return "✓ " + definition.Title + " — " + FormatInput(definition) + " · " + definition.Effect.Summary;
        }

        int found = state?.DiscoveredCount ?? 0;
        if (found >= SecretCodeCatalog.HintRevealThreshold)
        {
            return "? " + definition.Hint;
        }

        return HiddenHint;
    }

    /// <summary>Возвращает краткое название состояния переключателя/эффекта для интерфейса.</summary>
    /// <param name="intent">Намерение эффекта.</param>
    /// <returns>Строка для тоста.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="intent"/> равен <see langword="null"/>.</exception>
    public static string FormatEffectLine(SecretEffectIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        string state = intent.IsToggle ? (intent.ToggleEnabled ? "вкл" : "выкл") : "открыто";
        string suffix = intent.DisablesAchievements ? " · достижения: использован чит" : string.Empty;
        return intent.Summary + " [" + state + "]" + suffix;
    }
}
