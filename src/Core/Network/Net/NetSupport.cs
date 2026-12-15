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
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(raw.Length, NetDefaults.MaxNameLength));
        bool lastSpace = false;
        foreach (char c in raw)
        {
            if (char.IsControl(c))
            {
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

            if (builder.Length >= NetDefaults.MaxNameLength)
            {
                break;
            }

            builder.Append(c);
            lastSpace = false;
        }

        return builder.ToString().Trim();
    }

    /// <summary>
    /// Очищает текст чата: удаляет управляющие символы/переводы строк, схлопывает пробелы,
    /// обрезает до <see cref="NetDefaults.MaxChatLength"/> символов и обрезает края.
    /// </summary>
    /// <param name="raw">Исходная строка (может быть <see langword="null"/>).</param>
    /// <returns>Очищенный текст (возможно, пустой).</returns>
    public static string SanitizeChat(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(raw.Length, NetDefaults.MaxChatLength));
        bool lastSpace = false;
        foreach (char c in raw)
        {
            if (char.IsControl(c))
            {
                if (builder.Length > 0 && !lastSpace)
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

            if (builder.Length >= NetDefaults.MaxChatLength)
            {
                break;
            }

            builder.Append(c);
            lastSpace = false;
        }

        string result = builder.ToString().Trim();
        if (result.Length > NetDefaults.MaxChatLength)
        {
            result = result.Substring(0, NetDefaults.MaxChatLength).Trim();
        }

        return result;
    }
}
