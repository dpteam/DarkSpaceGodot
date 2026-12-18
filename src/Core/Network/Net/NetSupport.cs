using System;
using System.Text;

namespace DarkSpace.Core.Network.Net;

/// <summary>Исключение протокола relay (регистрация/вход отклонены или соединение закрыто).</summary>
public sealed class RelayException : Exception
{
    /// <summary>Создаёт исключение с текстом ошибки relay.</summary>
    /// <param name="message">Текст ошибки.</param>
    public RelayException(string message) : base(message)
    {
    }
}

/// <summary>Исключение клиента комнаты (обрыв/отказ/ошибка подключения).</summary>
public class RoomClientException : Exception
{
    /// <summary>Создаёт исключение с текстом.</summary>
    /// <param name="message">Текст ошибки.</param>
    public RoomClientException(string message) : base(message)
    {
    }
}

/// <summary>Отказ хоста после <c>hello</c> (сообщение <c>reject</c>).</summary>
public sealed class RoomRejectedException : RoomClientException
{
    /// <summary>Создаёт исключение с кодом причины отказа.</summary>
    /// <param name="reason">Причина: <c>full</c>, <c>version</c>, <c>lobby_full</c> или <c>name</c>.</param>
    public RoomRejectedException(string reason) : base($"Хост отклонил подключение: {reason}.")
    {
        Reason = reason;
    }

    /// <summary>Код причины отказа из сообщения <c>reject</c>.</summary>
    public string Reason { get; }
}

/// <summary>Санитизация пользовательского текста (имена, чат) для сетевого слоя.</summary>
public static class NetTextSanitizer
{
    /// <summary>
    /// Очищает имя игрока: удаляет управляющие символы, схлопывает пробелы, обрезает до
    /// <see cref="NetDefaults.MaxNameLength"/> символов и обрезает края.
    /// </summary>
    /// <param name="raw">Исходная строка (может быть <see langword="null"/>).</param>
    /// <returns>Очищенное имя (возможно, пустое).</returns>
    public static string SanitizeName(string? raw)
        => SanitizeCore(raw, NetDefaults.MaxNameLength, controlBecomesSpace: false);

    /// <summary>
    /// Очищает текст чата: удаляет управляющие символы/переводы строк, схлопывает пробелы,
    /// обрезает до <see cref="NetDefaults.MaxChatLength"/> символов и обрезает края.
    /// </summary>
    /// <param name="raw">Исходная строка (может быть <see langword="null"/>).</param>
    /// <returns>Очищенный текст (возможно, пустой).</returns>
    public static string SanitizeChat(string? raw)
        => SanitizeCore(raw, NetDefaults.MaxChatLength, controlBecomesSpace: true);

    /// <summary>
    /// Общая нормализация пользовательского текста для сетевого слоя.
    /// </summary>
    /// <remarks>
    /// Суррогатная пара (эмодзи и прочая астральная плоскость) — один видимый символ: она
    /// добавляется только целиком, поэтому обрезка по лимиту не оставляет «половину» символа.
    /// Непарный суррогат отбрасывается: такой текст нельзя закодировать в UTF-8, и раньше он
    /// ронял кодирование кадра у всего лобби (<c>EncoderFallbackException</c>).
    /// Длина результата не превышает <paramref name="maxLength"/> UTF-16 единиц — UI-лимиты
    /// и лимиты протокола остаются в силе.
    /// </remarks>
    private static string SanitizeCore(string? raw, int maxLength, bool controlBecomesSpace)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(raw.Length, maxLength));
        bool lastSpace = false;
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];

            if (char.IsHighSurrogate(c) && i + 1 < raw.Length && char.IsLowSurrogate(raw[i + 1]))
            {
                if (builder.Length + 2 > maxLength)
                {
                    break;
                }

                builder.Append(c).Append(raw[i + 1]);
                lastSpace = false;
                i++;
                continue;
            }

            if (char.IsSurrogate(c))
            {
                // Непарный суррогат: битый символ из чужого JSON, в UTF-8 он не кодируется.
                continue;
            }

            if (char.IsControl(c))
            {
                if (controlBecomesSpace && builder.Length > 0 && !lastSpace)
                {
                    builder.Append(' ');
                    lastSpace = true;
                }

                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (builder.Length > 0 && !lastSpace)
                {
                    builder.Append(' ');
                    lastSpace = true;
                }

                continue;
            }

            if (builder.Length >= maxLength)
            {
                break;
            }

            builder.Append(c);
            lastSpace = false;
        }

        // Trim срезает только пробелы по краям, поэтому не может разорвать суррогатную пару.
        return builder.ToString().Trim();
    }
}
