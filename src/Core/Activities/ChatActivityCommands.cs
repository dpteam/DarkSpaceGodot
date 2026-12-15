using System;
using System.Globalization;

namespace DarkSpace.Core.Activities;

/// <summary>Вид чат-команды активности экипажа.</summary>
public enum ChatActivityCommandKind
{
    /// <summary>Не команда (обычный чат).</summary>
    None = 0,

    /// <summary><c>/games</c> — справка по играм экипажа (локальная, не уходит в сеть).</summary>
    Games,

    /// <summary><c>/quiz</c> — запустить викторину «Катехизис Архитектора» (только хост).</summary>
    QuizStart,

    /// <summary><c>/quiz next</c> — досрочно завершить вопрос/перейти к следующему (только хост).</summary>
    QuizNext,

    /// <summary><c>/quiz stop</c> — остановить викторину (только хост).</summary>
    QuizStop,

    /// <summary><c>/1</c>…<c>/4</c> (или голая цифра во время вопроса) — ответ на викторину.</summary>
    Answer,

    /// <summary><c>/score</c> — показать счёт экипажа.</summary>
    Score,

    /// <summary><c>/dice [NdM]</c> — бросок костей.</summary>
    Dice,

    /// <summary><c>/coin</c> — подбрасывание монеты.</summary>
    Coin,
}

/// <summary>Разобранная чат-команда активности.</summary>
/// <param name="Kind">Вид команды.</param>
/// <param name="Answer">Номер ответа 1..4 для <see cref="ChatActivityCommandKind.Answer"/>.</param>
/// <param name="DiceCount">Число костей для <see cref="ChatActivityCommandKind.Dice"/>.</param>
/// <param name="DiceSides">Число граней для <see cref="ChatActivityCommandKind.Dice"/>.</param>
/// <param name="IsValid">Корректны ли параметры (для <c>/dice</c> — формат и диапазоны).</param>
public readonly record struct ChatActivityCommand(
    ChatActivityCommandKind Kind,
    int Answer = 0,
    int DiceCount = 0,
    int DiceSides = 0,
    bool IsValid = true);

/// <summary>
/// Культурно-независимый разбор чат-команд активностей: <c>/games</c>, <c>/quiz [next|stop]</c>,
/// <c>/1</c>…<c>/4</c>, <c>/score</c>, <c>/dice [NdM]</c>, <c>/coin</c>.
/// </summary>
/// <remarks>
/// Чистый C# без Godot и без сети: одинаково работает на хосте и клиентах. Команды распознаются
/// только с ведущей косой чертой (кроме голых цифр 1..4, которые контроллер принимает лишь
/// во время активного вопроса). Обычный текст возвращает <see langword="false"/>.
/// </remarks>
public static class ChatActivityCommands
{
    /// <summary>Минимальное число костей в одном броске.</summary>
    public const int MinDiceCount = 1;

    /// <summary>Максимальное число костей в одном броске.</summary>
    public const int MaxDiceCount = 10;

    /// <summary>Минимальное число граней кости.</summary>
    public const int MinDiceSides = 2;

    /// <summary>Максимальное число граней кости.</summary>
    public const int MaxDiceSides = 1000;

    /// <summary>Число костей по умолчанию для <c>/dice</c>.</summary>
    public const int DefaultDiceCount = 1;

    /// <summary>Число граней по умолчанию для <c>/dice</c>.</summary>
    public const int DefaultDiceSides = 6;

    /// <summary>Разбирает слэш-команду активности (регистр букв не важен, числа — инвариантные).</summary>
    /// <param name="raw">Текст из чата.</param>
    /// <param name="command">Разобранная команда при успехе.</param>
    /// <returns><see langword="true"/>, если текст — известная слэш-команда активности.</returns>
    public static bool TryParse(string? raw, out ChatActivityCommand command)
    {
        command = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string text = raw.Trim();
        string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        string head = parts[0];
        if (head.Length < 2 || head[0] != '/')
        {
            return false;
        }

        string word = head[1..].ToLowerInvariant();
        switch (word)
        {
            case "games":
                if (parts.Length == 1)
                {
                    command = new ChatActivityCommand(ChatActivityCommandKind.Games);
                    return true;
                }

                return false;

            case "score":
                if (parts.Length == 1)
                {
                    command = new ChatActivityCommand(ChatActivityCommandKind.Score);
                    return true;
                }

                return false;

            case "coin":
                if (parts.Length == 1)
                {
                    command = new ChatActivityCommand(ChatActivityCommandKind.Coin);
                    return true;
                }

                return false;

            case "quiz":
                return TryParseQuiz(parts, out command);

            case "dice":
                return TryParseDice(parts, out command);

            case "1":
            case "2":
            case "3":
            case "4":
                if (parts.Length == 1)
                {
                    command = new ChatActivityCommand(ChatActivityCommandKind.Answer, Answer: word[0] - '0');
                    return true;
                }

                return false;

            default:
                return false;
        }
    }

    /// <summary>
    /// Разбирает ответ викторины: <c>/1</c>…<c>/4</c> или голую цифру <c>1</c>…<c>4</c>.
    /// </summary>
    /// <param name="raw">Текст из чата.</param>
    /// <param name="choice">Номер выбора 1..4.</param>
    /// <returns><see langword="true"/>, если текст является ответом.</returns>
    public static bool TryParseAnswer(string? raw, out int choice)
    {
        choice = 0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string text = raw.Trim();
        if (text.Length == 2 && text[0] == '/' && text[1] >= '1' && text[1] <= '4')
        {
            choice = text[1] - '0';
            return true;
        }

        if (text.Length == 1 && text[0] >= '1' && text[0] <= '4')
        {
            choice = text[0] - '0';
            return true;
        }

        return false;
    }

    /// <summary>
    /// Разбирает запись броска <c>NdM</c> (например, <c>2d6</c>) или <c>d20</c>; числа — инвариантные.
    /// </summary>
    /// <param name="spec">Строка броска.</param>
    /// <param name="count">Число костей 1..10.</param>
    /// <param name="sides">Число граней 2..1000.</param>
    /// <returns><see langword="true"/>, если запись корректна и в пределах лимитов.</returns>
    public static bool TryParseDiceSpec(string? spec, out int count, out int sides)
    {
        count = 0;
        sides = 0;
        if (string.IsNullOrWhiteSpace(spec))
        {
            return false;
        }

        string text = spec.Trim().ToLowerInvariant();
        int dIndex = text.IndexOf('d');
        if (dIndex < 0 || text.IndexOf('d', dIndex + 1) >= 0)
        {
            return false;
        }

        string left = text[..dIndex];
        string right = text[(dIndex + 1)..];
        if (right.Length == 0)
        {
            return false;
        }

        int parsedCount = DefaultDiceCount;
        if (left.Length > 0 && !TryParseInt(left, 1, MaxDiceCount, out parsedCount))
        {
            return false;
        }

        if (!TryParseInt(right, MinDiceSides, MaxDiceSides, out int parsedSides))
        {
            return false;
        }

        count = parsedCount;
        sides = parsedSides;
        return true;
    }

    private static bool TryParseQuiz(string[] parts, out ChatActivityCommand command)
    {
        command = default;
        if (parts.Length == 1)
        {
            command = new ChatActivityCommand(ChatActivityCommandKind.QuizStart);
            return true;
        }

        if (parts.Length != 2)
        {
            return false;
        }

        switch (parts[1].ToLowerInvariant())
        {
            case "start":
                command = new ChatActivityCommand(ChatActivityCommandKind.QuizStart);
                return true;
            case "next":
                command = new ChatActivityCommand(ChatActivityCommandKind.QuizNext);
                return true;
            case "stop":
                command = new ChatActivityCommand(ChatActivityCommandKind.QuizStop);
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseDice(string[] parts, out ChatActivityCommand command)
    {
        if (parts.Length > 2)
        {
            command = new ChatActivityCommand(ChatActivityCommandKind.Dice, IsValid: false);
            return true;
        }

        if (parts.Length == 1)
        {
            command = new ChatActivityCommand(
                ChatActivityCommandKind.Dice,
                DiceCount: DefaultDiceCount,
                DiceSides: DefaultDiceSides);
            return true;
        }

        if (TryParseDiceSpec(parts[1], out int count, out int sides))
        {
            command = new ChatActivityCommand(
                ChatActivityCommandKind.Dice,
                DiceCount: count,
                DiceSides: sides);
            return true;
        }

        command = new ChatActivityCommand(ChatActivityCommandKind.Dice, IsValid: false);
        return true;
    }

    private static bool TryParseInt(string text, int min, int max, out int value)
    {
        value = 0;
        if (text.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] < '0' || text[i] > '9')
            {
                return false;
            }
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed))
        {
            return false;
        }

        if (parsed < min || parsed > max)
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
