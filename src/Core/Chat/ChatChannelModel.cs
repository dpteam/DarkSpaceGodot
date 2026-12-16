using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chat;

/// <summary>
/// История одного канала чата: ограниченный буфер сообщений и счётчик непрочитанного.
/// </summary>
public sealed class ChatChannelModel
{
    /// <summary>Максимум сообщений, хранимых в одном канале по умолчанию.</summary>
    public const int DefaultCapacity = 120;

    private readonly List<ChatMessage> _messages = new();

    /// <summary>Создаёт модель канала.</summary>
    /// <param name="channel">Канал.</param>
    /// <param name="capacity">Максимум хранимых сообщений (не меньше 1).</param>
    public ChatChannelModel(ChatChannel channel, int capacity = DefaultCapacity)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Ёмкость канала должна быть не меньше 1.");
        }

        Channel = channel;
        Capacity = capacity;
    }

    /// <summary>Канал.</summary>
    public ChatChannel Channel { get; }

    /// <summary>Максимум хранимых сообщений.</summary>
    public int Capacity { get; }

    /// <summary>Текущее количество сообщений в истории.</summary>
    public int Count => _messages.Count;

    /// <summary>Количество непрочитанных сообщений канала.</summary>
    public int Unread { get; private set; }

    /// <summary>Сообщения канала в хронологическом порядке (старые в начале).</summary>
    public IReadOnlyList<ChatMessage> Messages => _messages;

    /// <summary>Добавляет сообщение в конец истории, вытесняя самые старые сверх ёмкости.</summary>
    /// <param name="message">Сообщение (не может быть <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="message"/> равен <see langword="null"/>.</exception>
    public void Add(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _messages.Add(message);
        while (_messages.Count > Capacity)
        {
            _messages.RemoveAt(0);
        }
    }

    /// <summary>Увеличивает счётчик непрочитанного.</summary>
    /// <param name="count">Приращение (по умолчанию 1).</param>
    public void IncrementUnread(int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        Unread += count;
    }

    /// <summary>Сбрасывает счётчик непрочитанного канала.</summary>
    public void MarkRead() => Unread = 0;

    /// <summary>Очищает историю и счётчик непрочитанного.</summary>
    public void Clear()
    {
        _messages.Clear();
        Unread = 0;
    }

    /// <summary>Возвращает до <paramref name="max"/> последних сообщений (старые в начале).</summary>
    /// <param name="max">Максимум сообщений (≤ 0 — пустой список).</param>
    public IReadOnlyList<ChatMessage> Tail(int max)
    {
        if (max <= 0 || _messages.Count == 0)
        {
            return Array.Empty<ChatMessage>();
        }

        if (max >= _messages.Count)
        {
            return _messages.ToArray();
        }

        var result = new ChatMessage[max];
        int start = _messages.Count - max;
        for (int i = 0; i < max; i++)
        {
            result[i] = _messages[start + i];
        }

        return result;
    }
}
