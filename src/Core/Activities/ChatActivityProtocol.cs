using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Activities;

/// <summary>Тип служебного сообщения активностей поверх обычного чата.</summary>
public enum ChatActivityProtocolKind
{
    /// <summary>Неизвестное/некорректное сообщение.</summary>
    Unknown = 0,

    /// <summary><c>Q</c> — новый вопрос викторины.</summary>
    Question,

    /// <summary><c>K</c> — подтверждение принятого ответа игрока.</summary>
    AnswerAck,

    /// <summary><c>V</c> — правильный ответ и обновлённый счёт.</summary>
    Reveal,

    /// <summary><c>R</c> — финал викторины (победитель/счёт).</summary>
    Finished,

    /// <summary><c>B</c> — таблица счёта по запросу <c>/score</c>.</summary>
    Scoreboard,

    /// <summary><c>D</c> (кости) — результат броска.</summary>
    Dice,

    /// <summary><c>D</c> (монета) — результат подбрасывания.</summary>
    Coin,

    /// <summary><c>N</c> — короткое системное уведомление активностей.</summary>
    Notice,
}

/// <summary>Разобранный пакет протокола активностей поверх чата.</summary>
public sealed class ChatActivityPacket
{
    /// <summary>Тип пакета.</summary>
    public ChatActivityProtocolKind Kind { get; init; } = ChatActivityProtocolKind.Unknown;

    /// <summary>Номер вопроса (1-based) для <c>Q</c>/<c>K</c>/<c>V</c>.</summary>
    public int Number { get; init; }

    /// <summary>Всего вопросов в партии.</summary>
    public int Total { get; init; }

    /// <summary>Индекс вопроса в <see cref="QuizCatalog.All"/>.</summary>
    public int QuestionId { get; init; }

    /// <summary>Время на ответ в секундах.</summary>
    public int Seconds { get; init; }

    /// <summary>PlayerId игрока (для <c>K</c>, <c>D</c>).</summary>
    public int PlayerId { get; init; }

    /// <summary>Индекс правильного варианта 0..3 (для <c>V</c>).</summary>
    public int CorrectIndex { get; init; }

    /// <summary>Число костей (для <c>Dice</c>).</summary>
    public int DiceCount { get; init; }

    /// <summary>Число граней (для <c>Dice</c>).</summary>
    public int DiceSides { get; init; }

    /// <summary>Выпавшие значения костей (для <c>Dice</c>).</summary>
    public IReadOnlyList<int> DiceRolls { get; init; } = Array.Empty<int>();

    /// <summary>Выпал ли орёл (для <c>Coin</c>).</summary>
    public bool Heads { get; init; }

    /// <summary>Была ли викторина остановлена досрочно (для <c>R</c>).</summary>
    public bool Aborted { get; init; }

    /// <summary>Идёт ли викторина сейчас (для <c>B</c>).</summary>
    public bool Running { get; init; }

    /// <summary>Код уведомления (для <c>N</c>).</summary>
    public string NoticeCode { get; init; } = string.Empty;

    /// <summary>Счёт игроков: PlayerId → очки.</summary>
    public IReadOnlyDictionary<int, int> Scores { get; init; } = new Dictionary<int, int>();
}

/// <summary>
/// Текстовый протокол активностей, упакованный в обычные сообщения чата с префиксом <c>~A~</c>.
/// </summary>
/// <remarks>
/// Новые сетевые типы сообщений не вводятся: <c>RoomHost</c>/<c>RoomClient</c> пересылают текст как
/// обычный чат (до 200 символов), а UI скрывает служебные строки из общей ленты. Хост (PlayerId 1)
/// — единственный источник протокольных сообщений; клиентские служебные строки игнорируются.
/// Все числа кодируются/разбираются в инвариантной культуре.
/// </remarks>
public static class ChatActivityProtocol
{
    /// <summary>Префикс служебных сообщений активностей.</summary>
    public const string Prefix = "~A~";

    /// <summary>Уведомление: викторина уже идёт.</summary>
    public const string NoticeRunning = "running";

    /// <summary>Уведомление: активной викторины нет.</summary>
    public const string NoticeIdle = "idle";

    /// <summary>Уведомление: управлять викториной может только хост.</summary>
    public const string NoticeHostOnly = "hostonly";

    /// <summary>Уведомление: подсказка по формату <c>/dice</c>.</summary>
    public const string NoticeDiceHelp = "dicehelp";

    private const char FieldSeparator = '|';
    private const char ScoreSeparator = ',';
    private const char ScorePairSeparator = '=';
    private const int MaxScores = 16;
    private const int MaxScoreValue = 1_000_000_000;

    /// <summary>Проверяет, начинается ли текст с префикса протокола активностей.</summary>
    /// <param name="text">Текст сообщения чата.</param>
    public static bool IsProtocol(string? text)
        => !string.IsNullOrEmpty(text) && text.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>Кодирует сообщение о новом вопросе.</summary>
    /// <param name="number">Номер вопроса (1-based).</param>
    /// <param name="total">Всего вопросов в партии.</param>
    /// <param name="questionId">Индекс вопроса в <see cref="QuizCatalog.All"/>.</param>
    /// <param name="seconds">Время на ответ, секунды.</param>
    public static string EncodeQuestion(int number, int total, int questionId, int seconds)
        => Prefix + "Q" + FieldSeparator
            + Int(number) + FieldSeparator
            + Int(total) + FieldSeparator
            + Int(questionId) + FieldSeparator
            + Int(seconds);

    /// <summary>Кодирует подтверждение принятого ответа игрока.</summary>
    /// <param name="number">Номер вопроса.</param>
    /// <param name="playerId">PlayerId ответившего.</param>
    public static string EncodeAnswerAck(int number, int playerId)
        => Prefix + "K" + FieldSeparator + Int(number) + FieldSeparator + Int(playerId);

    /// <summary>Кодирует правильный ответ и обновлённый счёт.</summary>
    /// <param name="number">Номер вопроса.</param>
    /// <param name="correctIndex">Индекс правильного варианта 0..3.</param>
    /// <param name="scores">Текущий счёт.</param>
    public static string EncodeReveal(int number, int correctIndex, IReadOnlyDictionary<int, int> scores)
        => Prefix + "V" + FieldSeparator + Int(number) + FieldSeparator + Int(correctIndex) + FieldSeparator + FormatScores(scores);

    /// <summary>Кодирует финал викторины.</summary>
    /// <param name="aborted">Остановлена ли викторина досрочно.</param>
    /// <param name="scores">Итоговый счёт.</param>
    public static string EncodeFinished(bool aborted, IReadOnlyDictionary<int, int> scores)
        => Prefix + "R" + FieldSeparator + (aborted ? "1" : "0") + FieldSeparator + FormatScores(scores);

    /// <summary>Кодирует таблицу счёта по запросу <c>/score</c>.</summary>
    /// <param name="running">Идёт ли викторина в данный момент.</param>
    /// <param name="scores">Текущий счёт.</param>
    public static string EncodeScoreboard(bool running, IReadOnlyDictionary<int, int> scores)
        => Prefix + "B" + FieldSeparator + (running ? "1" : "0") + FieldSeparator + FormatScores(scores);

    /// <summary>Кодирует результат броска костей.</summary>
    /// <param name="playerId">Кто бросил.</param>
    /// <param name="count">Число костей.</param>
    /// <param name="sides">Число граней.</param>
    /// <param name="rolls">Выпавшие значения.</param>
    public static string EncodeDice(int playerId, int count, int sides, IReadOnlyList<int> rolls)
    {
        var builder = new StringBuilder(Prefix)
            .Append('D').Append(FieldSeparator)
            .Append(Int(playerId)).Append(FieldSeparator)
            .Append('d').Append(FieldSeparator)
            .Append(Int(count)).Append(FieldSeparator)
            .Append(Int(sides)).Append(FieldSeparator);
        for (int i = 0; i < rolls.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            builder.Append(Int(rolls[i]));
        }

        return builder.ToString();
    }

    /// <summary>Кодирует результат подбрасывания монеты.</summary>
    /// <param name="playerId">Кто подбросил.</param>
    /// <param name="heads">Выпал ли орёл.</param>
    public static string EncodeCoin(int playerId, bool heads)
        => Prefix + "D" + FieldSeparator + Int(playerId) + FieldSeparator + "c" + FieldSeparator + (heads ? "1" : "0");

    /// <summary>Кодирует короткое системное уведомление активностей.</summary>
    /// <param name="code">Код из констант <c>Notice*</c>.</param>
    public static string EncodeNotice(string code)
        => Prefix + "N" + FieldSeparator + (code ?? string.Empty);

    /// <summary>Разбирает протокольное сообщение; повреждённые и неизвестные строки отклоняются.</summary>
    /// <param name="text">Текст сообщения чата.</param>
    /// <param name="packet">Разобранный пакет при успехе.</param>
    /// <returns><see langword="true"/>, если сообщение корректно.</returns>
    public static bool TryDecode(string? text, out ChatActivityPacket? packet)
    {
        packet = null;
        if (!IsProtocol(text))
        {
            return false;
        }

        string payload = text![Prefix.Length..];
        string[] parts = payload.Split(FieldSeparator);
        if (parts.Length == 0 || parts[0].Length != 1)
        {
            return false;
        }

        switch (parts[0][0])
        {
            case 'Q':
                return TryDecodeQuestion(parts, out packet);
            case 'K':
                return TryDecodeAck(parts, out packet);
            case 'V':
                return TryDecodeReveal(parts, out packet);
            case 'R':
                return TryDecodeFinished(parts, out packet);
            case 'B':
                return TryDecodeScoreboard(parts, out packet);
            case 'D':
                return TryDecodeFun(parts, out packet);
            case 'N':
                return TryDecodeNotice(parts, out packet);
            default:
                return false;
        }
    }

    private static bool TryDecodeQuestion(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length != 5
            || !TryParseNonNegative(parts[1], out int number) || number < 1
            || !TryParseNonNegative(parts[2], out int total) || total < 1
            || !TryParseNonNegative(parts[3], out int questionId) || questionId >= QuizCatalog.All.Count
            || !TryParseNonNegative(parts[4], out int seconds) || seconds < 1)
        {
            return false;
        }

        packet = new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Question,
            Number = number,
            Total = total,
            QuestionId = questionId,
            Seconds = seconds,
        };
        return true;
    }

    private static bool TryDecodeAck(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length != 3
            || !TryParseNonNegative(parts[1], out int number) || number < 1
            || !TryParseNonNegative(parts[2], out int playerId) || playerId < 1)
        {
            return false;
        }

        packet = new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.AnswerAck,
            Number = number,
            PlayerId = playerId,
        };
        return true;
    }

    private static bool TryDecodeReveal(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length != 4
            || !TryParseNonNegative(parts[1], out int number) || number < 1
            || !TryParseNonNegative(parts[2], out int correctIndex) || correctIndex >= QuizCatalog.ChoiceCount
            || !TryParseScores(parts[3], out Dictionary<int, int> scores))
        {
            return false;
        }

        packet = new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Reveal,
            Number = number,
            CorrectIndex = correctIndex,
            Scores = scores,
        };
        return true;
    }

    private static bool TryDecodeFinished(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length != 3
            || !TryParseFlag(parts[1], out bool aborted)
            || !TryParseScores(parts[2], out Dictionary<int, int> scores))
        {
            return false;
        }

        packet = new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Finished,
            Aborted = aborted,
            Scores = scores,
        };
        return true;
    }

    private static bool TryDecodeScoreboard(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length != 3
            || !TryParseFlag(parts[1], out bool running)
            || !TryParseScores(parts[2], out Dictionary<int, int> scores))
        {
            return false;
        }

        packet = new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Scoreboard,
            Running = running,
            Scores = scores,
        };
        return true;
    }

    private static bool TryDecodeFun(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length < 4 || !TryParseNonNegative(parts[1], out int playerId) || playerId < 1)
        {
            return false;
        }

        if (parts[2] == "c" && parts.Length == 4)
        {
            if (!TryParseFlag(parts[3], out bool heads))
            {
                return false;
            }

            packet = new ChatActivityPacket
            {
                Kind = ChatActivityProtocolKind.Coin,
                PlayerId = playerId,
                Heads = heads,
            };
            return true;
        }

        if (parts[2] == "d" && parts.Length == 6
            && TryParseNonNegative(parts[3], out int count)
            && count >= ChatActivityCommands.MinDiceCount && count <= ChatActivityCommands.MaxDiceCount
            && TryParseNonNegative(parts[4], out int sides)
            && sides >= ChatActivityCommands.MinDiceSides && sides <= ChatActivityCommands.MaxDiceSides)
        {
            string[] rollParts = parts[5].Split(',');
            if (rollParts.Length != count)
            {
                return false;
            }

            var rolls = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (!TryParseNonNegative(rollParts[i], out int roll) || roll < 1 || roll > sides)
                {
                    return false;
                }

                rolls[i] = roll;
            }

            packet = new ChatActivityPacket
            {
                Kind = ChatActivityProtocolKind.Dice,
                PlayerId = playerId,
                DiceCount = count,
                DiceSides = sides,
                DiceRolls = rolls,
            };
            return true;
        }

        return false;
    }

    private static bool TryDecodeNotice(string[] parts, out ChatActivityPacket? packet)
    {
        packet = null;
        if (parts.Length != 2 || parts[1].Length == 0 || parts[1].Length > 32)
        {
            return false;
        }

        packet = new ChatActivityPacket
        {
            Kind = ChatActivityProtocolKind.Notice,
            NoticeCode = parts[1],
        };
        return true;
    }

    private static string FormatScores(IReadOnlyDictionary<int, int>? scores)
    {
        if (scores is null || scores.Count == 0)
        {
            return string.Empty;
        }

        var keys = new List<int>(scores.Keys);
        keys.Sort();
        var builder = new StringBuilder();
        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(ScoreSeparator);
            }

            int key = keys[i];
            int value = scores[key];
            if (value < 0)
            {
                value = 0;
            }
            else if (value > MaxScoreValue)
            {
                value = MaxScoreValue;
            }

            builder.Append(Int(key)).Append(ScorePairSeparator).Append(Int(value));
        }

        return builder.ToString();
    }

    private static bool TryParseScores(string text, out Dictionary<int, int> scores)
    {
        scores = new Dictionary<int, int>();
        if (text.Length == 0)
        {
            return true;
        }

        string[] pairs = text.Split(ScoreSeparator);
        if (pairs.Length > MaxScores)
        {
            return false;
        }

        for (int i = 0; i < pairs.Length; i++)
        {
            string[] pair = pairs[i].Split(ScorePairSeparator);
            if (pair.Length != 2
                || !TryParseNonNegative(pair[0], out int playerId) || playerId < 1
                || !TryParseNonNegative(pair[1], out int points) || points > MaxScoreValue)
            {
                scores.Clear();
                return false;
            }

            scores[playerId] = points;
        }

        return true;
    }

    private static bool TryParseFlag(string text, out bool value)
    {
        value = false;
        if (text == "0")
        {
            return true;
        }

        if (text == "1")
        {
            value = true;
            return true;
        }

        return false;
    }

    private static bool TryParseNonNegative(string text, out int value)
    {
        value = 0;
        if (text.Length == 0 || text.Length > 10)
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

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
}
