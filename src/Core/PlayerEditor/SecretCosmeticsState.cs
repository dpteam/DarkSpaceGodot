using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Результат попытки получить секретный предмет.</summary>
public enum SecretAcquireResult
{
    /// <summary>Ключ неизвестен каталогу — ничего не произошло.</summary>
    Unknown = 0,

    /// <summary>Предмет найден впервые и добавлен в коллекцию.</summary>
    Acquired = 1,

    /// <summary>Предмет уже был: вместо дубликата начислены осколки.</summary>
    Duplicate = 2,
}

/// <summary>
/// Коллекция найденных секретных предметов и надетые экземпляры. Хранится в локальном профиле
/// пилота отдельным аддитивным блоком <c>secretCosmetics</c>.
/// </summary>
/// <remarks>
/// <para>
/// Класс чистый (без зависимостей от движка) и переживает сериализацию: <see cref="ToJson"/> / <see cref="TryFromJson"/>.
/// Старые профили без блока находок загружаются как пустая коллекция — внешность и остальные поля
/// профиля читаются как раньше, схема <see cref="PilotAppearance"/> не меняется.
/// </para>
/// <para>
/// Дубликаты не создают второй экземпляр: за повторную находку начисляются осколки
/// (<see cref="Shards"/>), которые в будущем пойдут на обмен. Надеть можно только найденный предмет
/// своего слота; мусор, чужие ключи и предметы из другого слота тихо отбрасываются в
/// <see cref="Normalize"/>.
/// </para>
/// </remarks>
public sealed class SecretCosmeticsState
{
    /// <summary>Текущая версия схемы JSON блока находок.</summary>
    public const int CurrentSchemaVersion = 1;

    private const string LogCategory = "SecretCosmetics";

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private readonly HashSet<string> _owned = new(StringComparer.Ordinal);

    /// <summary>Версия схемы блока находок (сейчас <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Надетый шлем/корона (ключ каталога либо пустая строка).</summary>
    public string Helmet { get; private set; } = string.Empty;

    /// <summary>Надетый визор/очки (ключ каталога либо пустая строка).</summary>
    public string Glasses { get; private set; } = string.Empty;

    /// <summary>Надетый патч на груди (ключ каталога либо пустая строка).</summary>
    public string Patch { get; private set; } = string.Empty;

    /// <summary>Надетый набор цветов (ключ каталога либо пустая строка).</summary>
    public string Palette { get; private set; } = string.Empty;

    /// <summary>Накопленные осколки за повторные находки (0..<see cref="SecretCosmeticsCatalog.MaxShards"/>).</summary>
    public int Shards { get; private set; }

    /// <summary>Сколько предметов найдено.</summary>
    public int FoundCount => _owned.Count;

    /// <summary>Сколько всего предметов в каталоге находок.</summary>
    public int TotalCount => SecretCosmeticsCatalog.Count;

    /// <summary>Сколько предметов надето сейчас (0..4).</summary>
    public int WornCount
        => (Helmet.Length > 0 ? 1 : 0) + (Glasses.Length > 0 ? 1 : 0) + (Patch.Length > 0 ? 1 : 0)
            + (Palette.Length > 0 ? 1 : 0);

    /// <summary>Найденные ключи в порядке каталога (для стабильного JSON и списков интерфейса).</summary>
    public IReadOnlyList<string> OwnedKeys
    {
        get
        {
            var list = new List<string>(_owned.Count);
            foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
            {
                if (_owned.Contains(item.Key))
                {
                    list.Add(item.Key);
                }
            }

            return list;
        }
    }

    /// <summary>Подпись надетого набора: меняется при любом надевании/снятии (для сравнения в UI).</summary>
    public string WornSignature => Helmet + "|" + Glasses + "|" + Patch + "|" + Palette;

    /// <summary>Найден ли предмет.</summary>
    /// <param name="key">Ключ предмета (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если предмет есть в коллекции.</returns>
    public bool IsOwned(string? key)
    {
        string normalized = SecretCosmeticsCatalog.NormalizeKey(key);
        return normalized.Length > 0 && _owned.Contains(normalized);
    }

    /// <summary>Найденные предметы указанного слота в порядке каталога.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns>Список найденных предметов слота (может быть пустым).</returns>
    public IReadOnlyList<SecretCosmeticItem> OwnedItemsFor(SecretCosmeticSlot slot)
    {
        var list = new List<SecretCosmeticItem>();
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.ItemsFor(slot))
        {
            if (_owned.Contains(item.Key))
            {
                list.Add(item);
            }
        }

        return list;
    }

    /// <summary>Надетый ключ для слота (пустая строка, если ничего не надето).</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns>Ключ каталога либо <see cref="string.Empty"/>.</returns>
    public string WornFor(SecretCosmeticSlot slot) => slot switch
    {
        SecretCosmeticSlot.Helmet => Helmet,
        SecretCosmeticSlot.Glasses => Glasses,
        SecretCosmeticSlot.Patch => Patch,
        _ => Palette,
    };

    /// <summary>
    /// Пытается получить предмет: первый раз добавляет в коллекцию, повторно — начисляет осколки.
    /// Неизвестный ключ игнорируется.
    /// </summary>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Результат выдачи.</returns>
    public SecretAcquireResult TryAcquire(string? key)
    {
        SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(key);
        if (item is null)
        {
            return SecretAcquireResult.Unknown;
        }

        if (!_owned.Add(item.Key))
        {
            Shards = Math.Min(SecretCosmeticsCatalog.MaxShards, Shards + Math.Max(0, item.ShardValue));
            return SecretAcquireResult.Duplicate;
        }

        return SecretAcquireResult.Acquired;
    }

    /// <summary>
    /// Надевает предмет: только найденный и только в свой слот. Пустой ключ снимает предмет слота.
    /// </summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <param name="key">Ключ предмета либо пустая строка/<see langword="null"/> для снятия.</param>
    /// <returns><see langword="true"/>, если состояние слота изменилось.</returns>
    public bool SetWorn(SecretCosmeticSlot slot, string? key)
    {
        string next = SecretCosmeticsCatalog.NormalizeKey(slot, key);
        if (next.Length > 0 && !_owned.Contains(next))
        {
            return false;
        }

        if (string.Equals(WornFor(slot), next, StringComparison.Ordinal))
        {
            return false;
        }

        switch (slot)
        {
            case SecretCosmeticSlot.Helmet:
                Helmet = next;
                break;
            case SecretCosmeticSlot.Glasses:
                Glasses = next;
                break;
            case SecretCosmeticSlot.Patch:
                Patch = next;
                break;
            default:
                Palette = next;
                break;
        }

        return true;
    }

    /// <summary>Снимает предмет слота.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns><see langword="true"/>, если что-то было снято.</returns>
    public bool Unwear(SecretCosmeticSlot slot) => SetWorn(slot, string.Empty);

    /// <summary>
    /// Следующий ключ для перебора в слоте: пустая строка («снять») и только найденные предметы.
    /// </summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <param name="direction">Направление: положительное — вперёд, отрицательное — назад.</param>
    /// <returns>Следующий ключ (пустая строка — ничего не надето).</returns>
    public string NextWornKey(SecretCosmeticSlot slot, int direction)
    {
        IReadOnlyList<SecretCosmeticItem> owned = OwnedItemsFor(slot);
        int count = owned.Count + 1;
        string current = WornFor(slot);
        int index = 0;
        for (int i = 0; i < owned.Count; i++)
        {
            if (string.Equals(owned[i].Key, current, StringComparison.Ordinal))
            {
                index = i + 1;
                break;
            }
        }

        if (direction == 0 || count <= 1)
        {
            return current;
        }

        int next = ((index + direction) % count + count) % count;
        return next == 0 ? string.Empty : owned[next - 1].Key;
    }

    /// <summary>Тратит осколки (задел под обмен); при нехватке возвращает <see langword="false"/>.</summary>
    /// <param name="amount">Сколько осколков списать.</param>
    /// <returns><see langword="true"/>, если списание прошло.</returns>
    public bool TrySpendShards(int amount)
    {
        if (amount <= 0 || amount > Shards)
        {
            return false;
        }

        Shards -= amount;
        return true;
    }

    /// <summary>
    /// Приводит коллекцию и надетые предметы к каталогу: выкидывает неизвестные/дублирующиеся ключи,
    /// снимает ненайденные предметы и зажимает осколки в допустимый диапазон.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;

        var valid = new List<string>(_owned.Count);
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            if (_owned.Contains(item.Key))
            {
                valid.Add(item.Key);
            }
        }

        _owned.Clear();
        foreach (string key in valid)
        {
            _owned.Add(key);
        }

        Helmet = NormalizeWorn(SecretCosmeticSlot.Helmet, Helmet);
        Glasses = NormalizeWorn(SecretCosmeticSlot.Glasses, Glasses);
        Patch = NormalizeWorn(SecretCosmeticSlot.Patch, Patch);
        Palette = NormalizeWorn(SecretCosmeticSlot.Palette, Palette);
        Shards = Math.Clamp(Shards, 0, SecretCosmeticsCatalog.MaxShards);
    }

    /// <summary>Возвращает глубокую копию состояния.</summary>
    /// <returns>Новый экземпляр с теми же находками и надетым набором.</returns>
    public SecretCosmeticsState Clone()
    {
        var copy = new SecretCosmeticsState
        {
            SchemaVersion = SchemaVersion,
            Helmet = Helmet,
            Glasses = Glasses,
            Patch = Patch,
            Palette = Palette,
            Shards = Shards,
        };
        foreach (string key in _owned)
        {
            copy._owned.Add(key);
        }

        return copy;
    }

    /// <summary>Сериализует состояние в отформатированный camelCase JSON.</summary>
    /// <returns>Текст JSON блока находок.</returns>
    public string ToJson()
    {
        Normalize();
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", CurrentSchemaVersion);
            writer.WriteStartArray("owned");
            foreach (string key in OwnedKeys)
            {
                writer.WriteStringValue(key);
            }

            writer.WriteEndArray();
            writer.WriteString("helmet", Helmet);
            writer.WriteString("glasses", Glasses);
            writer.WriteString("patch", Patch);
            writer.WriteString("palette", Palette);
            writer.WriteNumber("shards", Shards);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Разбирает JSON блока находок. Битый JSON или несовместимая версия схемы возвращают
    /// <see langword="false"/> и пустую коллекцию. Мусорные элементы коллекции (не строки,
    /// неизвестные ключи) тихо отбрасываются.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="state">Разобранное нормализованное состояние (при ошибке — пустое).</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out SecretCosmeticsState state)
    {
        state = new SecretCosmeticsState();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json, ReadOptions);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!TryReadSchemaVersion(root, out int schemaVersion)
                || schemaVersion < 1
                || schemaVersion > CurrentSchemaVersion)
            {
                return false;
            }

            var parsed = new SecretCosmeticsState
            {
                SchemaVersion = CurrentSchemaVersion,
                Shards = ReadInt(root, "shards", 0),
            };
            if (root.TryGetProperty("owned", out JsonElement owned) && owned.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement entry in owned.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    string normalized = SecretCosmeticsCatalog.NormalizeKey(entry.GetString());
                    if (normalized.Length > 0)
                    {
                        parsed._owned.Add(normalized);
                    }
                }
            }

            parsed.Helmet = SecretCosmeticsCatalog.NormalizeKey(SecretCosmeticSlot.Helmet, ReadString(root, "helmet"));
            parsed.Glasses = SecretCosmeticsCatalog.NormalizeKey(SecretCosmeticSlot.Glasses, ReadString(root, "glasses"));
            parsed.Patch = SecretCosmeticsCatalog.NormalizeKey(SecretCosmeticSlot.Patch, ReadString(root, "patch"));
            parsed.Palette = SecretCosmeticsCatalog.NormalizeKey(SecretCosmeticSlot.Palette, ReadString(root, "palette"));
            parsed.Normalize();
            state = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            LogBroken();
            return false;
        }
    }

    /// <summary>
    /// Извлекает блок находок из полного JSON профиля пилота. Отсутствие блока — не ошибка:
    /// возвращается пустое состояние (старые профили читаются как раньше).
    /// </summary>
    /// <param name="profileJson">JSON профиля <c>player_profile.json</c>.</param>
    /// <returns>Состояние находок (пустое, если блока нет или он повреждён).</returns>
    public static SecretCosmeticsState FromProfileJson(string? profileJson)
    {
        string? block = PlayerProfileJson.ExtractProperty(profileJson, PlayerProfileJson.SecretsPropertyName);
        if (block is null)
        {
            return new SecretCosmeticsState();
        }

        return TryFromJson(block, out SecretCosmeticsState state) ? state : new SecretCosmeticsState();
    }

    private string NormalizeWorn(SecretCosmeticSlot slot, string? key)
    {
        string normalized = SecretCosmeticsCatalog.NormalizeKey(slot, key);
        return normalized.Length > 0 && _owned.Contains(normalized) ? normalized : string.Empty;
    }

    private static void LogBroken()
        => DarkSpace.Core.Utils.Logging.Log.Warning(LogCategory, "Блок находок в профиле повреждён, коллекция пуста.");

    private static bool TryReadSchemaVersion(JsonElement root, out int version)
    {
        version = CurrentSchemaVersion;
        if (!root.TryGetProperty("schemaVersion", out JsonElement element))
        {
            return true;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetInt32(out int number):
                version = number;
                return true;
            case JsonValueKind.String when int.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int parsed):
                version = parsed;
                return true;
            default:
                return false;
        }
    }

    private static string ReadString(JsonElement root, string propertyName)
        => root.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? string.Empty
            : string.Empty;

    private static int ReadInt(JsonElement root, string propertyName, int fallback)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element))
        {
            return fallback;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetInt32(out int number):
                return number;
            case JsonValueKind.String when int.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int parsed):
                return parsed;
            default:
                return fallback;
        }
    }
}