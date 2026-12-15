using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Activities;

/// <summary>
/// Русские тексты активностей экипажа: строки ленты чата, разбор ответов, итоги викторины,
/// броски костей/монеты и справка <c>/games</c>. Числа форматируются в инвариантной культуре.
/// </summary>
public static class ChatActivityText
{
    /// <summary>Заголовок викторины.</summary>
    public const string QuizTitle = "КАТЕХИЗИС АРХИТЕКТОРА";

    /// <summary>Заголовок справки по играм.</summary>
    public const string HelpTitle = "ИГРЫ ЭКИПАЖА";

    /// <summary>Строки справки <c>/games</c> (без заголовка и подвала).</summary>
    public static IReadOnlyList<string> HelpLines { get; } = new[]
    {
        "/quiz — «Катехизис Архитектора» (хост)",
        "/quiz next · /quiz stop — вести викторину (хост)",
        "/1 … /4 или клавиши 1–4 — ответ на вопрос",
        "/score — показать счёт экипажа",
        "/dice или /dice 2d6 — кости; /coin — монета",
        "/games — эта справка",
        "8 вопросов, 15 с на вопрос. Верно: 100, быстро (≤5 с): +50.",
    };

    /// <summary>Строка ленты о начале вопроса.</summary>
    public static string FormatQuestionFeed(int number, int total, int seconds)
        => "ВИКТОРИНА: вопрос " + Int(number) + "/" + Int(total) + " — " + Int(seconds) + " с на ответ (/1–/4)";

    /// <summary>Строка ленты о принятом ответе игрока (без раскрытия выбора).</summary>
    public static string FormatAckFeed(string name)
        => name + " ответил(а) — ответ принят!";

    /// <summary>Строка ленты с правильным ответом и счётом после вопроса.</summary>
    public static string FormatRevealFeed(QuizQuestion question, int correctIndex, IReadOnlyList<ActivityScoreEntry> entries)
    {
        int index = Math.Clamp(correctIndex, 0, question.Choices.Count - 1);
        return "Ответ: " + Int(index + 1) + ") " + question.Choices[index] + " · Счёт: " + FormatScoreList(entries);
    }

    /// <summary>Короткая строка счёта для ленты <c>/score</c>.</summary>
    public static string FormatScoreboardFeed(IReadOnlyList<ActivityScoreEntry> entries)
    {
        bool any = false;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Points > 0)
            {
                any = true;
                break;
            }
        }

        return any ? "Счёт: " + FormatScoreList(entries) : "Счёт пуст — сыграйте /quiz.";
    }

    /// <summary>Строка счёта для панели (все игроки, включая нули).</summary>
    public static string FormatScoreList(IReadOnlyList<ActivityScoreEntry> entries)
    {
        if (entries.Count == 0)
        {
            return "никто";
        }

        bool any = false;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Points > 0)
            {
                any = true;
                break;
            }
        }

        if (!any)
        {
            return "никто не набрал очков";
        }

        var builder = new StringBuilder();
        for (int i = 0; i < entries.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(entries[i].Name).Append(' ').Append(Int(entries[i].Points));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Строка ленты с финалом викторины и шутливым объявлением победителя/лузера (одной строкой).
    /// </summary>
    /// <param name="aborted">Остановлена ли викторина хостом досрочно.</param>
    /// <param name="entries">Упорядоченная таблица счёта (см. <see cref="ActivityScoreboard.Rank"/>).</param>
    public static string FormatFinalFeed(bool aborted, IReadOnlyList<ActivityScoreEntry> entries)
    {
        IReadOnlyList<string> lines = FormatFinalLines(aborted, entries);
        return lines.Count == 1 ? lines[0] : lines[0] + " " + lines[1];
    }

    /// <summary>
    /// Строки ленты с финалом викторины: 1–2 короткие строки, чтобы шутка про лузера не обрезалась
    /// в узкой ленте чата.
    /// </summary>
    /// <param name="aborted">Остановлена ли викторина хостом досрочно.</param>
    /// <param name="entries">Упорядоченная таблица счёта (см. <see cref="ActivityScoreboard.Rank"/>).</param>
    public static IReadOnlyList<string> FormatFinalLines(bool aborted, IReadOnlyList<ActivityScoreEntry> entries)
    {
        string prefix = aborted ? "Викторина остановлена. " : "Викторина окончена! ";
        var lines = new List<string>(2);
        if (entries.Count == 0)
        {
            lines.Add(prefix + "Никто не успел ответить — Архитектор выключил терминал.");
            return lines;
        }

        int top = entries[0].Points;
        if (top <= 0)
        {
            if (entries.Count == 1)
            {
                lines.Add(prefix + entries[0].Name + " набрал(а) 0 очков. Архитектор уважает стабильность.");
                return lines;
            }

            lines.Add(prefix + "Никто не набрал очков.");
            lines.Add("Архитектор поставил всему экипажу зачёт «мимо кассы».");
            return lines;
        }

        int winnerCount = 0;
        var winnerNames = new StringBuilder();
        for (int i = 0; i < entries.Count && entries[i].Points == top; i++)
        {
            if (winnerCount > 0)
            {
                winnerNames.Append(", ");
            }

            winnerNames.Append(entries[i].Name);
            winnerCount++;
        }

        if (winnerCount == entries.Count)
        {
            if (winnerCount == 1)
            {
                lines.Add(prefix + "Победитель: " + entries[0].Name + " (" + Int(entries[0].Points) + ").");
                lines.Add("Остальные не явились — Архитектор всё записал.");
                return lines;
            }

            lines.Add(prefix + "Ничья: " + winnerNames + " (" + Int(top) + ").");
            lines.Add("Архитектор не смог выбрать любимчика и записал грех каждому.");
            return lines;
        }

        ActivityScoreEntry loser = entries[^1];
        lines.Add(prefix + (winnerCount == 1 ? "Победитель: " : "Победители: ") + winnerNames + " (" + Int(top) + ").");
        lines.Add(loser.Name + " (" + Int(loser.Points) + ") получает титул «Грех против логистики».");
        return lines;
    }

    /// <summary>Строка ленты с броском костей.</summary>
    public static string FormatDiceLine(string name, int count, int sides, IReadOnlyList<int> rolls)
    {
        var builder = new StringBuilder()
            .Append(name).Append(" бросает ")
            .Append(Int(count)).Append('d').Append(Int(sides)).Append(": ");
        int total = 0;
        for (int i = 0; i < rolls.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" + ");
            }

            builder.Append(Int(rolls[i]));
            total += rolls[i];
        }

        if (rolls.Count > 1)
        {
            builder.Append(" = ").Append(Int(total));
        }

        return builder.ToString();
    }

    /// <summary>Строка ленты с подбрасыванием монеты.</summary>
    public static string FormatCoinLine(string name, bool heads)
        => name + " подбрасывает монету: " + (heads ? "Орёл Архитектора" : "Решка Каскадёра");

    /// <summary>Текст уведомления по коду протокола.</summary>
    /// <param name="code">Код из констант <see cref="ChatActivityProtocol"/>.</param>
    public static string FormatNotice(string? code) => code switch
    {
        ChatActivityProtocol.NoticeRunning => "Викторина уже идёт: /quiz next — следующий вопрос, /quiz stop — остановить.",
        ChatActivityProtocol.NoticeIdle => "Сейчас нет викторины. Хост: /quiz — запустить «Катехизис Архитектора».",
        ChatActivityProtocol.NoticeHostOnly => "Викторину запускает и останавливает только хост.",
        ChatActivityProtocol.NoticeDiceHelp => "Формат костей: /dice или /dice 2d6 (1–10 костей, 2–1000 граней).",
        _ => "Событие экипажа.",
    };

    /// <summary>Секунды для таймера панели (вверх до целого, инвариантно).</summary>
    public static int CeilSeconds(double value)
        => value <= 0.0 ? 0 : (int)Math.Ceiling(value);

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
}
