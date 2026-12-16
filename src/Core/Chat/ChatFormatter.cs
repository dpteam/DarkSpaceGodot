using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Chat;

/// <summary>Одна отрисованная строка чата (после переноса по ширине).</summary>
/// <param name="Text">Готовая строка.</param>
/// <param name="Channel">Канал записи.</param>
/// <param name="Kind">Тип записи (для цвета).</param>
/// <param name="MessageId">Номер исходной записи.</param>
/// <param name="FromPlayerId">PlayerId отправителя (для цвета игрока).</param>
/// <param name="Tag">Служебная метка стиля/активности.</param>
/// <param name="Continuation">Продолжение перенесённого сообщения.</param>
/// <param name="Filtered">Запись была отцензурирована.</param>
/// <param name="TimeSeconds">Время записи (для затухания компактной ленты).</param>
public readonly record struct ChatDisplayLine(
    string Text,
    ChatChannel Channel,
    ChatMessageKind Kind,
    long MessageId,
    int FromPlayerId,
    string Tag,
    bool Continuation,
    bool Filtered,
    double TimeSeconds);

/// <summary>Форматирование чата: подписи каналов/типов, префиксы, перенос строк, справка и быстрые фразы.</summary>
public static class ChatFormatter
{
    /// <summary>Короткие быстрые фразы для геймпада/тача (4 кнопки в панели).</summary>
    public static readonly IReadOnlyList<string> QuickPhrases = new[]
    {
        "Привет!",
        "Спасибо!",
        "Помогите!",
        "Готов!",
    };

    /// <summary>Русское название канала (заглавными, для вкладок).</summary>
    /// <param name="channel">Канал.</param>
    public static string ChannelLabel(ChatChannel channel) => channel switch
    {
        ChatChannel.General => "ОБЩИЙ",
        ChatChannel.Crew => "ЭКИПАЖ",
        ChatChannel.Local => "РЯДОМ",
        ChatChannel.Onboard => "ВЕСТНИК",
        ChatChannel.Direct => "ЛИЧКА",
        ChatChannel.System => "СИСТЕМА",
        _ => "ОБЩИЙ",
    };

    /// <summary>Короткая подпись канала для вкладок 640×480.</summary>
    /// <param name="channel">Канал.</param>
    public static string ChannelShort(ChatChannel channel) => channel switch
    {
        ChatChannel.General => "ОБЩ",
        ChatChannel.Crew => "ЭКИП",
        ChatChannel.Local => "РЯД",
        ChatChannel.Onboard => "ВЕСТН",
        ChatChannel.Direct => "ЛС",
        ChatChannel.System => "СИСТ",
        _ => "ОБЩ",
    };

    /// <summary>Русское название типа записи (для фильтров/подсказок).</summary>
    /// <param name="kind">Тип записи.</param>
    public static string KindLabel(ChatMessageKind kind) => kind switch
    {
        ChatMessageKind.Player => "игрок",
        ChatMessageKind.Crew => "экипаж",
        ChatMessageKind.System => "система",
        ChatMessageKind.Ai => "ИИ",
        ChatMessageKind.News => "новости",
        ChatMessageKind.Private => "личка",
        ChatMessageKind.Activity => "активность",
        _ => "чат",
    };

    /// <summary>Формирует логическую строку сообщения без переносов.</summary>
    /// <param name="message">Запись чата.</param>
    public static string FormatMessage(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        string text = message.Text ?? string.Empty;
        switch (message.Kind)
        {
            case ChatMessageKind.Activity:
                return text;

            case ChatMessageKind.System:
                return "• " + text;

            case ChatMessageKind.Ai:
                return "ВЕСТНИК: " + text;

            case ChatMessageKind.News:
                return "ВЕСТНИК · НОВОСТИ: " + text;

            case ChatMessageKind.Private:
            {
                string from = DisplayName(message.FromName, message.FromPlayerId);
                string to = message.ToName.Length > 0
                    ? message.ToName
                    : message.ToPlayerId > 0
                        ? "#" + message.ToPlayerId.ToString(CultureInfo.InvariantCulture)
                        : "?";
                return message.Emote
                    ? $"* {from} → {to}: {text}"
                    : $"{from} → {to} [ЛС]: {text}";
            }

            default:
            {
                string from = DisplayName(message.FromName, message.FromPlayerId);
                return message.Emote ? $"* {from} {text}" : $"{from}: {text}";
            }
        }
    }

    /// <summary>Разбивает одну запись на строки по ширине в символах (первая строка — с префиксом).</summary>
    /// <param name="message">Запись.</param>
    /// <param name="width">Максимум символов в строке (не меньше 8).</param>
    public static IReadOnlyList<ChatDisplayLine> WrapMessage(ChatMessage message, int width)
    {
        ArgumentNullException.ThrowIfNull(message);
        string logical = FormatMessage(message);
        IReadOnlyList<string> lines = Wrap(logical, width, "  ");
        if (lines.Count == 0)
        {
            return Array.Empty<ChatDisplayLine>();
        }

        var result = new ChatDisplayLine[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            result[i] = new ChatDisplayLine(
                lines[i],
                message.Channel,
                message.Kind,
                message.Id,
                message.FromPlayerId,
                message.Tag,
                i > 0,
                message.Filtered,
                message.TimeSeconds);
        }

        return result;
    }

    /// <summary>Склеивает перенесённые строки для набора сообщений.</summary>
    /// <param name="messages">Сообщения в хронологическом порядке.</param>
    /// <param name="width">Ширина в символах.</param>
    public static IReadOnlyList<ChatDisplayLine> BuildLines(IEnumerable<ChatMessage> messages, int width)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var result = new List<ChatDisplayLine>();
        foreach (ChatMessage message in messages)
        {
            IReadOnlyList<ChatDisplayLine> lines = WrapMessage(message, width);
            for (int i = 0; i < lines.Count; i++)
            {
                result.Add(lines[i]);
            }
        }

        return result;
    }

    /// <summary>Переносит текст по словам на строки не шире <paramref name="width"/> символов.</summary>
    /// <param name="text">Исходный текст (пробелы/переводы строк уже схлопнуты санитайзером).</param>
    /// <param name="width">Максимум символов в строке (не меньше 4).</param>
    /// <param name="continuationPrefix">Префикс строк-продолжений (например, два пробела).</param>
    public static IReadOnlyList<string> Wrap(string? text, int width, string continuationPrefix = "")
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<string>();
        }

        int maxWidth = Math.Max(4, width);
        string prefix = continuationPrefix ?? string.Empty;
        if (prefix.Length > maxWidth - 4)
        {
            prefix = string.Empty;
        }

        var lines = new List<string>();
        var current = new StringBuilder();
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool firstLine = true;
        string linePrefix = string.Empty;

        void FlushLine()
        {
            lines.Add(current.ToString());
            firstLine = false;
            linePrefix = prefix;
            current.Clear();
            if (prefix.Length > 0)
            {
                current.Append(prefix);
            }
        }

        int index = 0;
        while (index < words.Length)
        {
            string word = words[index];
            int contentLength = current.Length - linePrefix.Length;
            if (contentLength == 0 && word.Length <= maxWidth - current.Length)
            {
                current.Append(word);
                index++;
                continue;
            }

            if (contentLength > 0 && current.Length + 1 + word.Length <= maxWidth)
            {
                current.Append(' ');
                current.Append(word);
                index++;
                continue;
            }

            if (contentLength > 0)
            {
                FlushLine();
                continue;
            }

            // Слишком длинное слово (URL/ник) режем принудительно по ширине строки.
            int space = maxWidth - current.Length;
            if (space <= 0)
            {
                FlushLine();
                continue;
            }

            int take = Math.Min(space, word.Length);
            current.Append(word, 0, take);
            if (take < word.Length)
            {
                words[index] = word[take..];
                FlushLine();
            }
            else
            {
                index++;
            }
        }

        if (current.Length > linePrefix.Length)
        {
            lines.Add(current.ToString());
        }

        if (firstLine && lines.Count == 0 && current.Length > 0)
        {
            lines.Add(current.ToString());
        }

        return lines;
    }

    /// <summary>Форматирует время в <c>мм:сс</c> (детерминированно, без культуры).</summary>
    /// <param name="seconds">Секунды (отрицательные → 0).</param>
    public static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0.0)
        {
            seconds = 0.0;
        }

        long total = (long)Math.Floor(seconds);
        long minutes = total / 60;
        long secs = total % 60;
        return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + secs.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Обрезает строку до <paramref name="maxChars"/> символов с многоточием.</summary>
    /// <param name="text">Текст.</param>
    /// <param name="maxChars">Максимум символов (не меньше 1).</param>
    public static string FitText(string? text, int maxChars)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        int limit = Math.Max(1, maxChars);
        if (text.Length <= limit)
        {
            return text;
        }

        return limit == 1 ? "…" : text[..(limit - 1)] + "…";
    }

    /// <summary>Строки справки <c>/help</c> для одиночного и сетевого чата.</summary>
    public static IReadOnlyList<string> HelpLines()
    {
        return new[]
        {
            "ЧАТ: Y/R3 — открыть · Tab — канал · ↑↓ — история ввода · PgUp/PgDn — прокрутка.",
            "Enter — отправить · Esc — закрыть · /me текст — действие · /w имя текст — личное сообщение.",
            "Каналы: /channel общий|экипаж|рядом|вестник|личка. /clear — очистить · /filter on|off — фильтр.",
            "Одиночный рейс: /news — новость Галнета · /ai вопрос — бортовой ИИ «Вестник» · /echo текст — эхо-тест.",
            "Сетевой рейс: общий, экипаж, рядом, личка; системные сообщения идут в канал «Система».",
        };
    }

    private static string DisplayName(string name, int playerId)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        return playerId > 0 ? "Игрок #" + playerId.ToString(CultureInfo.InvariantCulture) : "Игрок";
    }
}
