using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chat;

/// <summary>Каналы/области текстового чата Dark Space.</summary>
public enum ChatChannel
{
    /// <summary>Общий канал комнаты/рейса.</summary>
    General = 0,

    /// <summary>Канал экипажа общего корабля.</summary>
    Crew = 1,

    /// <summary>Локальный канал «рядом» (те, кто рядом на станции/корабле).</summary>
    Local = 2,

    /// <summary>Бортовой ИИ и новости «Вестника»/Галнета.</summary>
    Onboard = 3,

    /// <summary>Личные сообщения (шёпот конкретному игроку).</summary>
    Direct = 4,

    /// <summary>Системные сообщения: вход/выход, стыковка, вызовы, ошибки, подсказки.</summary>
    System = 5,
}

/// <summary>Тип записи чата для фильтрации, форматирования и цветовой подсветки.</summary>
public enum ChatMessageKind
{
    /// <summary>Сообщение игрока в общем/локальном канале.</summary>
    Player = 0,

    /// <summary>Сообщение игрока в канале экипажа.</summary>
    Crew = 1,

    /// <summary>Системное сообщение/подсказка.</summary>
    System = 2,

    /// <summary>Реплика бортового ИИ «Вестника».</summary>
    Ai = 3,

    /// <summary>Новость Галнета/«Вестника».</summary>
    News = 4,

    /// <summary>Личное сообщение (ЛС).</summary>
    Private = 5,

    /// <summary>Строка чат-активностей экипажа (викторина, кости, монета).</summary>
    Activity = 6,
}

/// <summary>Неизменяемая запись текстового чата (чистые данные без движка и времени ОС).</summary>
public sealed record ChatMessage
{
    /// <summary>Монотонный номер записи внутри модели (начинается с 1).</summary>
    public long Id { get; init; }

    /// <summary>Канал, в котором показывается запись.</summary>
    public ChatChannel Channel { get; init; }

    /// <summary>Тип записи (игрок/экипаж/система/ИИ/новости/ЛС/активность).</summary>
    public ChatMessageKind Kind { get; init; }

    /// <summary>PlayerId отправителя (0 — система/ИИ/новости).</summary>
    public int FromPlayerId { get; init; }

    /// <summary>Отображаемое имя отправителя.</summary>
    public string FromName { get; init; } = string.Empty;

    /// <summary>PlayerId получателя для личного сообщения (0 — не ЛС).</summary>
    public int ToPlayerId { get; init; }

    /// <summary>Имя получателя для личного сообщения.</summary>
    public string ToName { get; init; } = string.Empty;

    /// <summary>Текст записи (уже санитизированный и, при включённом фильтре, отцензурированный).</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Была ли запись отфильтрована цензурой.</summary>
    public bool Filtered { get; init; }

    /// <summary>Является ли сообщение действием <c>/me</c> (рисуется от третьего лица).</summary>
    public bool Emote { get; init; }

    /// <summary>Время модели/интерфейса в секундах (передаётся вызывающей стороной, не системные часы).</summary>
    public double TimeSeconds { get; init; }

    /// <summary>Служебная метка стиля/источника для UI (например, вид строки активности).</summary>
    public string Tag { get; init; } = string.Empty;
}

/// <summary>Соглашения об именах каналов в сети и порядке переключения.</summary>
public static class ChatChannels
{
    /// <summary>Порядок переключения каналов по Tab/кнопкам (системный — последним).</summary>
    public static readonly IReadOnlyList<ChatChannel> Order = new[]
    {
        ChatChannel.General,
        ChatChannel.Crew,
        ChatChannel.Local,
        ChatChannel.Onboard,
        ChatChannel.Direct,
        ChatChannel.System,
    };

    /// <summary>Количество каналов в порядке переключения.</summary>
    public static int Count => Order.Count;

    /// <summary>Можно ли писать в канал (системный — только для чтения).</summary>
    /// <param name="channel">Канал.</param>
    public static bool IsWritable(ChatChannel channel) => channel != ChatChannel.System;

    /// <summary>Сетевое имя канала (строчные латинские буквы).</summary>
    /// <param name="channel">Канал.</param>
    public static string ToWire(ChatChannel channel) => channel switch
    {
        ChatChannel.General => "general",
        ChatChannel.Crew => "crew",
        ChatChannel.Local => "local",
        ChatChannel.Onboard => "onboard",
        ChatChannel.Direct => "direct",
        ChatChannel.System => "system",
        _ => "general",
    };

    /// <summary>Разбирает сетевое имя канала; неизвестное/пустое значение — <see cref="ChatChannel.General"/>.</summary>
    /// <param name="wire">Сетевое имя (может быть <see langword="null"/>).</param>
    public static ChatChannel FromWire(string? wire)
    {
        if (string.IsNullOrWhiteSpace(wire))
        {
            return ChatChannel.General;
        }

        string trimmed = wire.Trim();
        foreach (ChatChannel channel in Order)
        {
            if (string.Equals(ToWire(channel), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return channel;
            }
        }

        return ChatChannel.General;
    }

    /// <summary>Следующий/предыдущий канал по кругу в порядке <see cref="Order"/>.</summary>
    /// <param name="channel">Текущий канал.</param>
    /// <param name="direction">+1 — вперёд, −1 — назад (0 — без смены).</param>
    public static ChatChannel Cycle(ChatChannel channel, int direction)
    {
        int index = IndexOf(channel);
        int next = ((index + direction) % Count + Count) % Count;
        return Order[next];
    }

    /// <summary>Индекс канала в порядке переключения (0 для неизвестного значения).</summary>
    /// <param name="channel">Канал.</param>
    public static int IndexOf(ChatChannel channel)
    {
        for (int i = 0; i < Order.Count; i++)
        {
            if (Order[i] == channel)
            {
                return i;
            }
        }

        return 0;
    }
}
