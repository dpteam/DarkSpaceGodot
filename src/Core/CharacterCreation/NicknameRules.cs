using System;
using System.Text;
using DarkSpace.Core.Professions;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>Результат нормализации и проверки ника.</summary>
/// <param name="Raw">Исходная строка (может быть пустой).</param>
/// <param name="Normalized">Итоговый ник (никогда не пустой).</param>
/// <param name="UsedDefault">Был ли подставлен ник по умолчанию из-за пустого ввода.</param>
/// <param name="WasTrimmed">Были ли обрезаны/схлопнуты пробелы по краям.</param>
/// <param name="WasTruncated">Был ли ник обрезан по максимальной длине.</param>
/// <param name="HadForbiddenCharacters">Были ли удалены запрещённые символы.</param>
/// <param name="Message">Понятное игроку пояснение.</param>
public sealed record NicknameNormalization(
    string Raw,
    string Normalized,
    bool UsedDefault,
    bool WasTrimmed,
    bool WasTruncated,
    bool HadForbiddenCharacters,
    string Message);

/// <summary>
/// Правила ника для экрана создания персонажа: тримминг, схлопывание пробелов, удаление
/// запрещённых символов, ограничение длины и подстановка ника по умолчанию для пустого ввода.
/// </summary>
/// <remarks>
/// Особое предложение профессий по нику <c>DartPower</c> берётся из
/// <see cref="NicknameEasterEgg"/> и остаётся только подсказкой: оно никогда не выбирает
/// профессию автоматически. Если из ника удалялись запрещённые символы, подсказка не выдаётся,
/// чтобы случайная «очистка» не превращала обычный ник в особый.
/// </remarks>
public static class NicknameRules
{
    /// <summary>Максимальная длина ника.</summary>
    public const int MaxLength = 20;

    /// <summary>Ник по умолчанию для пустого или состоящего только из мусора ввода.</summary>
    public const string DefaultNickname = "Пилот";

    /// <summary>Человекочитаемый список запрещённых символов для подсказки.</summary>
    public const string ForbiddenCharactersHint = "разрешены буквы, цифры, пробел, дефис, подчёркивание, точка и апостроф";

    /// <summary>Нормализует ник и возвращает подробный результат.</summary>
    /// <param name="raw">Исходный ввод (может быть <see langword="null"/>).</param>
    public static NicknameNormalization Normalize(string? raw)
    {
        string source = raw ?? string.Empty;
        string trimmed = source.Trim();
        bool wasTrimmed = !string.Equals(source, trimmed, StringComparison.Ordinal);
        bool hadForbidden = false;
        bool wasTruncated = false;
        var builder = new StringBuilder(MaxLength);
        bool lastWasSpace = false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            char ch = trimmed[i];
            if (char.IsWhiteSpace(ch))
            {
                if (builder.Length == 0 || lastWasSpace)
                {
                    wasTrimmed = true;
                    continue;
                }

                if (builder.Length >= MaxLength)
                {
                    wasTruncated = true;
                    break;
                }

                builder.Append(' ');
                lastWasSpace = true;
                continue;
            }

            if (!IsAllowedCharacter(ch))
            {
                hadForbidden = true;
                continue;
            }

            if (builder.Length >= MaxLength)
            {
                wasTruncated = true;
                break;
            }

            builder.Append(ch);
            lastWasSpace = false;
        }

        string normalized = builder.ToString().TrimEnd(' ');
        bool usedDefault = normalized.Length == 0;
        if (usedDefault)
        {
            normalized = DefaultNickname;
        }

        string message;
        if (usedDefault)
        {
            message = $"Ник пуст — будет использовано имя «{DefaultNickname}».";
        }
        else if (hadForbidden)
        {
            message = $"Запрещённые символы удалены ({ForbiddenCharactersHint}).";
        }
        else if (wasTruncated)
        {
            message = $"Ник обрезан до {MaxLength} символов.";
        }
        else if (wasTrimmed)
        {
            message = "Лишние пробелы убраны.";
        }
        else
        {
            message = "ОК";
        }

        return new NicknameNormalization(
            source,
            normalized,
            usedDefault,
            wasTrimmed,
            wasTruncated,
            hadForbidden,
            message);
    }

    /// <summary>Возвращает нормализованный ник (никогда не пустой).</summary>
    /// <param name="raw">Исходный ввод.</param>
    public static string NormalizeNickname(string? raw) => Normalize(raw).Normalized;

    /// <summary>
    /// Возвращает особое предложение профессий для ника или <see langword="null"/>.
    /// Если в вводе были запрещённые символы или пустой ввод, подсказка не выдаётся.
    /// </summary>
    /// <param name="raw">Исходный ввод ника.</param>
    public static NicknameSuggestion? SuggestionFor(string? raw)
    {
        NicknameNormalization result = Normalize(raw);
        if (result.UsedDefault || result.HadForbiddenCharacters)
        {
            return null;
        }

        return NicknameEasterEgg.Suggest(result.Normalized);
    }

    /// <summary>Проверяет, совпадает ли нормализованный ник с особым ником <c>DartPower</c>.</summary>
    /// <param name="raw">Исходный ввод ника.</param>
    public static bool IsSpecialNickname(string? raw) => SuggestionFor(raw) is not null;

    private static bool IsAllowedCharacter(char ch)
        => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' or '\'';
}
