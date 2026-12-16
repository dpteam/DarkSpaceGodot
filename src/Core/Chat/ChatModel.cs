using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chat;

/// <summary>
/// Чистая модель текстового чата: каналы, история, непрочитанное, прокрутка, фильтр и сводный лог.
/// </summary>
/// <remarks>
/// Не зависит от движка, сети и системного времени: все отметки времени передаёт вызывающая
/// сторона. Модель детерминирована — одинаковые входы дают одинаковые сообщения и номера.
/// </remarks>
public sealed class ChatModel
{
    /// <summary>Максимум сообщений в сводном логе последних сообщений.</summary>
    public const int MaxLogMessages = 500;

    private readonly Dictionary<ChatChannel, ChatChannelModel> _channels = new();
    private readonly List<ChatMessage> _log = new();
    private long _nextId = 1;

    /// <summary>Создаёт модель чата.</summary>
    /// <param name="localPlayerId">PlayerId локального игрока (для локальных сообщений; 0 — одиночная игра).</param>
    /// <param name="channelCapacity">Максимум сообщений на канал.</param>
    public ChatModel(int localPlayerId = 0, int channelCapacity = ChatChannelModel.DefaultCapacity)
    {
        LocalPlayerId = localPlayerId;
        ChannelCapacity = Math.Max(1, channelCapacity);
        foreach (ChatChannel channel in ChatChannels.Order)
        {
            _channels[channel] = new ChatChannelModel(channel, ChannelCapacity);
        }
    }

    /// <summary>PlayerId локального игрока.</summary>
    public int LocalPlayerId { get; }

    /// <summary>Ёмкость истории одного канала.</summary>
    public int ChannelCapacity { get; }

    /// <summary>Открыт ли чат в UI (влияет на счётчик непрочитанного).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Активный (просматриваемый) канал.</summary>
    public ChatChannel ActiveChannel { get; private set; } = ChatChannel.General;

    /// <summary>Смещение прокрутки истории активного канала в строках (0 — у последних сообщений).</summary>
    public int ScrollOffset { get; private set; }

    /// <summary>Включён ли фильтр нецензурной лексики (по умолчанию включён).</summary>
    public bool FilterEnabled { get; set; } = true;

    /// <summary>Последнее добавленное сообщение (или <see langword="null"/>).</summary>
    public ChatMessage? LastMessage => _log.Count > 0 ? _log[^1] : null;

    /// <summary>Суммарное количество непрочитанных сообщений по всем каналам.</summary>
    public int UnreadTotal
    {
        get
        {
            int total = 0;
            foreach (ChatChannel channel in ChatChannels.Order)
            {
                total += _channels[channel].Unread;
            }

            return total;
        }
    }

    /// <summary>Событие добавления новой записи (для звука/лога/UI).</summary>
    public event Action<ChatMessage>? MessageAdded;

    /// <summary>Возвращает модель канала.</summary>
    /// <param name="channel">Канал.</param>
    public ChatChannelModel Channel(ChatChannel channel) => _channels[channel];

    /// <summary>Количество непрочитанных сообщений канала.</summary>
    /// <param name="channel">Канал.</param>
    public int Unread(ChatChannel channel) => _channels[channel].Unread;

    /// <summary>Открывает/закрывает чат; при открытии активный канал помечается прочитанным.</summary>
    /// <param name="open">Открыт ли чат.</param>
    public void SetOpen(bool open)
    {
        IsOpen = open;
        if (open)
        {
            _channels[ActiveChannel].MarkRead();
        }

        ResetScroll();
    }

    /// <summary>Переключает активный канал и помечает его прочитанным.</summary>
    /// <param name="channel">Новый активный канал.</param>
    public void SetActiveChannel(ChatChannel channel)
    {
        if (!_channels.ContainsKey(channel))
        {
            channel = ChatChannel.General;
        }

        ActiveChannel = channel;
        _channels[channel].MarkRead();
        ResetScroll();
    }

    /// <summary>Переключает активный канал по кругу (Tab / кнопки).</summary>
    /// <param name="direction">+1 — следующий, −1 — предыдущий.</param>
    public void CycleChannel(int direction) => SetActiveChannel(ChatChannels.Cycle(ActiveChannel, direction));

    /// <summary>Сбрасывает прокрутку истории к последним сообщениям.</summary>
    public void ResetScroll() => ScrollOffset = 0;

    /// <summary>Меняет смещение прокрутки с ограничением [0; <paramref name="maxOffset"/>].</summary>
    /// <param name="delta">Сдвиг в строках (положительный — вверх, к старым сообщениям).</param>
    /// <param name="maxOffset">Максимально допустимое смещение.</param>
    public void ScrollBy(int delta, int maxOffset)
    {
        int max = Math.Max(0, maxOffset);
        ScrollOffset = Math.Clamp(ScrollOffset + delta, 0, max);
    }

    /// <summary>Добавляет системное сообщение.</summary>
    /// <param name="text">Текст.</param>
    /// <param name="timeSeconds">Время модели/UI.</param>
    /// <param name="channel">Канал (по умолчанию <see cref="ChatChannel.System"/>).</param>
    /// <param name="tag">Служебная метка стиля для UI.</param>
    public ChatMessage AddSystem(
        string text,
        double timeSeconds = 0.0,
        ChatChannel? channel = null,
        string tag = "")
        => AddInternal(
            channel ?? ChatChannel.System,
            ChatMessageKind.System,
            0,
            string.Empty,
            text,
            timeSeconds,
            0,
            string.Empty,
            emote: false,
            tag: tag);

    /// <summary>Добавляет реплику бортового ИИ «Вестника» в канал <see cref="ChatChannel.Onboard"/>.</summary>
    /// <param name="text">Текст.</param>
    /// <param name="timeSeconds">Время модели/UI.</param>
    public ChatMessage AddAi(string text, double timeSeconds = 0.0)
        => AddInternal(ChatChannel.Onboard, ChatMessageKind.Ai, 0, "Вестник", text, timeSeconds, 0, string.Empty, false, string.Empty);

    /// <summary>Добавляет новость Галнета/«Вестника» в канал <see cref="ChatChannel.Onboard"/>.</summary>
    /// <param name="text">Текст новости.</param>
    /// <param name="timeSeconds">Время модели/UI.</param>
    public ChatMessage AddNews(string text, double timeSeconds = 0.0)
        => AddInternal(ChatChannel.Onboard, ChatMessageKind.News, 0, "Вестник", text, timeSeconds, 0, string.Empty, false, string.Empty);

    /// <summary>Добавляет строку чат-активностей экипажа (визуальная системная строка в общем канале).</summary>
    /// <param name="text">Текст строки.</param>
    /// <param name="timeSeconds">Время модели/UI.</param>
    /// <param name="tag">Служебная метка вида активности.</param>
    public ChatMessage AddActivity(string text, double timeSeconds, string tag)
        => AddInternal(ChatChannel.General, ChatMessageKind.Activity, 0, string.Empty, text, timeSeconds, 0, string.Empty, false, tag);

    /// <summary>Добавляет сообщение локального игрока (одиночная игра или локальная эхо-строка).</summary>
    /// <param name="text">Текст.</param>
    /// <param name="fromName">Имя отправителя.</param>
    /// <param name="timeSeconds">Время модели/UI.</param>
    /// <param name="channel">Канал (<see langword="null"/> — активный; системный заменяется на общий).</param>
    /// <param name="emote">Сообщение-действие <c>/me</c>.</param>
    public ChatMessage AddLocalPlayer(
        string text,
        string fromName,
        double timeSeconds,
        ChatChannel? channel = null,
        bool emote = false)
    {
        ChatChannel target = channel ?? ActiveChannel;
        if (!ChatChannels.IsWritable(target))
        {
            target = ChatChannel.General;
        }

        ChatMessageKind kind = target switch
        {
            ChatChannel.Crew => ChatMessageKind.Crew,
            ChatChannel.Direct => ChatMessageKind.Private,
            _ => ChatMessageKind.Player,
        };
        return AddInternal(target, kind, LocalPlayerId, fromName, text, timeSeconds, 0, string.Empty, emote, string.Empty);
    }

    /// <summary>
    /// Добавляет входящее сообщение от другого игрока/хоста сети или локального бота-игрока.
    /// </summary>
    /// <param name="channel">Канал.</param>
    /// <param name="fromPlayerId">PlayerId отправителя.</param>
    /// <param name="fromName">Имя отправителя.</param>
    /// <param name="text">Текст.</param>
    /// <param name="timeSeconds">Время модели/UI.</param>
    /// <param name="toPlayerId">PlayerId получателя (для ЛС).</param>
    /// <param name="toName">Имя получателя (для ЛС).</param>
    /// <param name="emote">Сообщение-действие <c>/me</c>.</param>
    public ChatMessage AddIncomingPlayer(
        ChatChannel channel,
        int fromPlayerId,
        string fromName,
        string text,
        double timeSeconds,
        int toPlayerId = 0,
        string toName = "",
        bool emote = false)
    {
        ChatMessageKind kind = channel switch
        {
            ChatChannel.Crew => ChatMessageKind.Crew,
            ChatChannel.Direct => ChatMessageKind.Private,
            ChatChannel.System => ChatMessageKind.System,
            _ => ChatMessageKind.Player,
        };
        if (channel == ChatChannel.System)
        {
            return AddInternal(channel, ChatMessageKind.System, 0, string.Empty, text, timeSeconds, 0, string.Empty, false, string.Empty);
        }

        return AddInternal(channel, kind, fromPlayerId, fromName, text, timeSeconds, toPlayerId, toName, emote, string.Empty);
    }

    /// <summary>Очищает историю канала и сбрасывает прокрутку, если канал активен.</summary>
    /// <param name="channel">Канал.</param>
    public void ClearChannel(ChatChannel channel)
    {
        if (!_channels.TryGetValue(channel, out ChatChannelModel? model))
        {
            return;
        }

        model.Clear();
        if (channel == ActiveChannel)
        {
            ResetScroll();
        }
    }

    /// <summary>Копия сводного лога последних <see cref="MaxLogMessages"/> сообщений (старые в начале).</summary>
    public IReadOnlyList<ChatMessage> GetAllMessages() => _log.ToArray();

    private ChatMessage AddInternal(
        ChatChannel channel,
        ChatMessageKind kind,
        int fromPlayerId,
        string fromName,
        string text,
        double timeSeconds,
        int toPlayerId,
        string toName,
        bool emote,
        string tag)
    {
        string clean = ChatTextSanitizer.Sanitize(text);
        if (clean.Length == 0)
        {
            // Пустые строки не попадают в историю, счётчики и лог.
            return new ChatMessage
            {
                Id = 0,
                Channel = channel,
                Kind = kind,
                FromPlayerId = fromPlayerId,
                FromName = ChatTextSanitizer.Sanitize(fromName, 32),
                ToPlayerId = toPlayerId,
                ToName = ChatTextSanitizer.Sanitize(toName, 32),
                Text = string.Empty,
                Emote = emote,
                TimeSeconds = double.IsFinite(timeSeconds) ? timeSeconds : 0.0,
                Tag = tag ?? string.Empty,
            };
        }

        bool filtered = false;
        if (FilterEnabled)
        {
            clean = ChatTextSanitizer.Censor(clean, out filtered);
        }

        ChatMessage message = new()
        {
            Id = _nextId++,
            Channel = channel,
            Kind = kind,
            FromPlayerId = fromPlayerId,
            FromName = ChatTextSanitizer.Sanitize(fromName, 32),
            ToPlayerId = toPlayerId,
            ToName = ChatTextSanitizer.Sanitize(toName, 32),
            Text = clean,
            Filtered = filtered,
            Emote = emote,
            TimeSeconds = double.IsFinite(timeSeconds) ? timeSeconds : 0.0,
            Tag = tag ?? string.Empty,
        };

        _channels[channel].Add(message);
        _log.Add(message);
        while (_log.Count > MaxLogMessages)
        {
            _log.RemoveAt(0);
        }

        bool activeAndOpen = IsOpen && channel == ActiveChannel;
        if (activeAndOpen)
        {
            _channels[channel].MarkRead();
        }
        else
        {
            _channels[channel].IncrementUnread();
        }

        MessageAdded?.Invoke(message);
        return message;
    }
}
