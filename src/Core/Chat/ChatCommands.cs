using System;

namespace DarkSpace.Core.Chat;

/// <summary>Вид слэш-команды текстового чата.</summary>
public enum ChatCommandKind
{
    /// <summary>Обычное сообщение (в том числе неизвестная команда — уходит как текст).</summary>
    Message = 0,

    /// <summary><c>/me текст</c> — действие от третьего лица.</summary>
    Me,

    /// <summary><c>/w имя текст</c> — личное сообщение.</summary>
    Whisper,

    /// <summary><c>/help</c> — справка по чату.</summary>
    Help,

    /// <summary><c>/channel имя</c> — переключение канала.</summary>
    Channel,

    /// <summary><c>/news</c> — запросить новость «Вестника» (в одиночной игре).</summary>
    News,

    /// <summary><c>/ai вопрос</c> — спросить бортового ИИ «Вестника».</summary>
    Ai,

    /// <summary><c>/echo текст</c> — локальная проверка эхо-ответа.</summary>
    Echo,

    /// <summary><c>/clear</c> — очистить историю активного канала.</summary>
    Clear,

    /// <summary><c>/filter on|off</c> — включить/выключить фильтр мата.</summary>
    Filter,

    /// <summary><c>/who</c> — состав текущего канала.</summary>
    Who,

    /// <summary><c>/ping</c> — проверка бортовой шины связи.</summary>
    Ping,
}

/// <summary>Разобранная команда чата.</summary>
/// <param name="Kind">Вид команды.</param>
/// <param name="Text">Основной текст (сообщение, вопрос, аргумент).</param>
/// <param name="TargetName">Имя получателя для <c>/w</c>.</param>
/// <param name="Channel">Канал для <c>/channel</c>.</param>
/// <param name="ToggleOn">Значение переключателя для <c>/filter</c>.</param>
/// <param name="IsValid">Корректны ли аргументы команды.</param>
public readonly record struct ChatCommand(
    ChatCommandKind Kind,
    string Text,
    string TargetName,
    ChatChannel Channel,
    bool ToggleOn,
    bool IsValid);

/// <summary>Культурно-независимый разбор слэш-команд чата (<c>/me</c>, <c>/w</c>, <c>/help</c> и др.).</summary>
public static class ChatCommands
{
    /// <summary>Разбирает введённую строку в команду; неизвестная команда возвращается как обычное сообщение.</summary>
    /// <param name="raw">Введённый текст (может быть <see langword="null"/>).</param>
    public static ChatCommand Parse(string? raw)
    {
        string clean = ChatTextSanitizer.Sanitize(raw);
        if (clean.Length == 0)
        {
            return new ChatCommand(ChatCommandKind.Message, string.Empty, string.Empty, ChatChannel.General, false, true);
        }

        if (clean[0] != '/')
        {
            return new ChatCommand(ChatCommandKind.Message, clean, string.Empty, ChatChannel.General, false, true);
        }

        int space = clean.IndexOf(' ');
        string verb = (space < 0 ? clean[1..] : clean[1..space]).ToLowerInvariant();
        string rest = space < 0 ? string.Empty : clean[(space + 1)..].Trim();

        switch (verb)
        {
            case "me":
            case "я":
                return new ChatCommand(ChatCommandKind.Me, rest, string.Empty, ChatChannel.General, false, rest.Length > 0);

            case "w":
            case "whisper":
            case "лс":
                return ParseWhisper(rest);

            case "help":
            case "help?":
            case "помощь":
            case "?":
                return new ChatCommand(ChatCommandKind.Help, rest, string.Empty, ChatChannel.General, false, true);

            case "channel":
            case "ch":
            case "канал":
                return ParseChannel(rest);

            case "news":
            case "новости":
                return new ChatCommand(ChatCommandKind.News, rest, string.Empty, ChatChannel.General, false, true);

            case "ai":
            case "вестник":
            case "ии":
                return new ChatCommand(ChatCommandKind.Ai, rest, string.Empty, ChatChannel.General, false, rest.Length > 0);

            case "echo":
            case "эхо":
                return new ChatCommand(ChatCommandKind.Echo, rest, string.Empty, ChatChannel.General, false, rest.Length > 0);

            case "clear":
            case "cls":
            case "очистить":
                return new ChatCommand(ChatCommandKind.Clear, rest, string.Empty, ChatChannel.General, false, true);

            case "filter":
            case "фильтр":
                return ParseFilter(rest);

            case "who":
            case "кто":
                return new ChatCommand(ChatCommandKind.Who, rest, string.Empty, ChatChannel.General, false, true);

            case "ping":
            case "пинг":
                return new ChatCommand(ChatCommandKind.Ping, rest, string.Empty, ChatChannel.General, false, true);

            default:
                return new ChatCommand(ChatCommandKind.Message, clean, string.Empty, ChatChannel.General, false, true);
        }
    }

    /// <summary>Разбирает имя канала (английское или русское, без учёта регистра).</summary>
    /// <param name="raw">Строка имени канала.</param>
    /// <param name="channel">Результат.</param>
    public static bool TryParseChannel(string? raw, out ChatChannel channel)
    {
        channel = ChatChannel.General;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string value = raw.Trim().ToLowerInvariant();
        switch (value)
        {
            case "general":
            case "общий":
            case "общ":
                channel = ChatChannel.General;
                return true;
            case "crew":
            case "экипаж":
            case "экип":
                channel = ChatChannel.Crew;
                return true;
            case "local":
            case "рядом":
            case "локальный":
            case "ряд":
                channel = ChatChannel.Local;
                return true;
            case "onboard":
            case "вестник":
            case "борт":
            case "ии":
            case "ai":
                channel = ChatChannel.Onboard;
                return true;
            case "direct":
            case "pm":
            case "личка":
            case "лс":
                channel = ChatChannel.Direct;
                return true;
            case "system":
            case "система":
            case "сист":
                channel = ChatChannel.System;
                return true;
            default:
                return false;
        }
    }

    private static ChatCommand ParseWhisper(string rest)
    {
        if (rest.Length == 0)
        {
            return new ChatCommand(ChatCommandKind.Whisper, string.Empty, string.Empty, ChatChannel.Direct, false, false);
        }

        string target;
        string text;
        if (rest[0] == '"')
        {
            int endQuote = rest.IndexOf('"', 1);
            if (endQuote < 0)
            {
                return new ChatCommand(ChatCommandKind.Whisper, string.Empty, string.Empty, ChatChannel.Direct, false, false);
            }

            target = rest[1..endQuote].Trim();
            text = rest[(endQuote + 1)..].Trim();
        }
        else
        {
            int space = rest.IndexOf(' ');
            target = space < 0 ? rest : rest[..space];
            text = space < 0 ? string.Empty : rest[(space + 1)..].Trim();
        }

        return new ChatCommand(
            ChatCommandKind.Whisper,
            text,
            target,
            ChatChannel.Direct,
            false,
            target.Length > 0 && text.Length > 0);
    }

    private static ChatCommand ParseChannel(string rest)
    {
        bool ok = TryParseChannel(rest, out ChatChannel channel) && channel != ChatChannel.System;
        return new ChatCommand(ChatCommandKind.Channel, rest, string.Empty, channel, false, ok);
    }

    private static ChatCommand ParseFilter(string rest)
    {
        string value = rest.Trim().ToLowerInvariant();
        bool ok = true;
        bool on;
        switch (value)
        {
            case "on":
            case "1":
            case "вкл":
            case "да":
                on = true;
                break;
            case "off":
            case "0":
            case "выкл":
            case "нет":
                on = false;
                break;
            default:
                on = false;
                ok = false;
                break;
        }

        return new ChatCommand(ChatCommandKind.Filter, rest, string.Empty, ChatChannel.General, on, ok);
    }
}
