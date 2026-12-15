using System.Text.Encodings.Web;
using System.Text.Json;

namespace DarkSpace.Servers;

/// <summary>Общие помощники JSON для мастера и релея (camelCase, UTF-8, без лишнего экранирования).</summary>
public static class WireJson
{
    /// <summary>Настройки сериализации: имена свойств как объявлены, не-ASCII не экранируется.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Сериализует объект в UTF-8 JSON.</summary>
    /// <param name="value">Объект (обычно анонимный тип с camelCase-свойствами).</param>
    /// <returns>UTF-8 байты JSON.</returns>
    public static byte[] Serialize(object value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);

    /// <summary>Сериализует объект в строку JSON.</summary>
    /// <param name="value">Объект.</param>
    /// <returns>Строка JSON.</returns>
    public static string SerializeToString(object value) => JsonSerializer.Serialize(value, Options);

    /// <summary>Читает строковое свойство JSON-объекта.</summary>
    /// <param name="obj">JSON-объект.</param>
    /// <param name="name">Имя свойства.</param>
    /// <returns>Строка или null, если свойства нет/тип не строка.</returns>
    public static string? GetString(JsonElement obj, string name)
    {
        return obj.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    /// <summary>Читает целое свойство JSON-объекта (число; при дробном — усечение).</summary>
    /// <param name="obj">JSON-объект.</param>
    /// <param name="name">Имя свойства.</param>
    /// <returns>Значение или null.</returns>
    public static int? GetInt(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        if (property.TryGetInt32(out var value))
        {
            return value;
        }

        if (property.TryGetDouble(out var d) && double.IsFinite(d))
        {
            return (int)Math.Clamp(d, int.MinValue, int.MaxValue);
        }

        return null;
    }

    /// <summary>Читает ulong-свойство JSON-объекта.</summary>
    /// <param name="obj">JSON-объект.</param>
    /// <param name="name">Имя свойства.</param>
    /// <returns>Значение или null (в т.ч. для отрицательных/дробных).</returns>
    public static ulong? GetULong(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        if (property.TryGetUInt64(out var value))
        {
            return value;
        }

        if (property.TryGetDouble(out var d) && double.IsFinite(d) && d >= 0 && d <= ulong.MaxValue)
        {
            return (ulong)d;
        }

        return null;
    }

    /// <summary>Пытается разобрать UTF-8 JSON (любое значение).</summary>
    /// <param name="payload">Байты кадра.</param>
    /// <param name="document">Документ при успехе (нужно освободить).</param>
    /// <returns><c>true</c> при успехе.</returns>
    public static bool TryParseJson(byte[] payload, out JsonDocument? document)
    {
        try
        {
            document = JsonDocument.Parse(payload);
            return true;
        }
        catch (JsonException)
        {
            document = null;
            return false;
        }
    }

    /// <summary>Пытается разобрать UTF-8 JSON, требующий объект в корне.</summary>
    /// <param name="payload">Байты кадра.</param>
    /// <param name="document">Документ при успехе (нужно освободить).</param>
    /// <returns><c>true</c> при успехе.</returns>
    public static bool TryParseJsonObject(byte[] payload, out JsonDocument? document)
    {
        if (!TryParseJson(payload, out document))
        {
            return false;
        }

        if (document!.RootElement.ValueKind != JsonValueKind.Object)
        {
            document.Dispose();
            document = null;
            return false;
        }

        return true;
    }
}
