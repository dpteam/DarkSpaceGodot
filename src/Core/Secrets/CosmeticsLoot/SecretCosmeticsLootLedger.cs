using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>
/// Журнал исследования мест секретных находок: какие места уже обысканы и сколько фрагментов
/// собрано по каждому предмету. Хранится отдельным аддитивным блоком профиля
/// <c>secretCosmeticsLoot</c> и не меняет схему внешности или коллекции находок.
/// </summary>
/// <remarks>
/// <para>
/// Класс чистый (без зависимостей от движка) и детерминирован: посещения и фрагменты — это
/// результат действий игрока, а раскладка мест считается от мирового сида. Повторное посещение
/// места ничего не выдаёт (защита от фарма), а повторная находка предмета в другом мире уходит в
/// осколки через <see cref="SecretCosmeticsState.TryAcquire"/>.
/// </para>
/// <para>
/// Журнал привязан к одному мировому сиду: первый вызов на пустом журнале привязывает его, а
/// попытка работать с другим миром возвращает <see cref="SecretCosmeticsLootDiscoveryKind.WrongWorld"/>
/// до явного <see cref="Rebind"/>. Битый JSON не ломает профиль: возвращается пустой журнал.
/// </para>
/// </remarks>
public sealed class SecretCosmeticsLootLedger
{
    /// <summary>Текущая версия схемы JSON журнала находок.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Имя аддитивного корневого поля журнала в JSON профиля пилота.</summary>
    public const string ProfilePropertyName = "secretCosmeticsLoot";

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private readonly HashSet<int> _visited = new();
    private readonly Dictionary<string, int> _fragments = new(StringComparer.Ordinal);

    /// <summary>Версия схемы журнала (сейчас <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид, к которому привязан журнал (0 — журнал ещё не привязан).</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Сколько мест уже обследовано (включая пустые).</summary>
    public int VisitedCount => _visited.Count;

    /// <summary>Сколько фрагментов собрано суммарно по всем предметам.</summary>
    public int TotalFragments
    {
        get
        {
            int total = 0;
            foreach (KeyValuePair<string, int> pair in _fragments)
            {
                total += pair.Value;
            }

            return total;
        }
    }

    /// <summary>Обследованные места в возрастающем порядке (стабильный JSON и список интерфейса).</summary>
    public IReadOnlyList<int> VisitedSites
    {
        get
        {
            var list = new List<int>(_visited);
            list.Sort();
            return list;
        }
    }

    /// <summary>Ключи предметов с ненулевыми фрагментами в порядке каталога.</summary>
    public IReadOnlyList<string> FragmentKeys
    {
        get
        {
            var list = new List<string>(_fragments.Count);
            foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
            {
                if (_fragments.ContainsKey(item.Key))
                {
                    list.Add(item.Key);
                }
            }

            return list;
        }
    }

    /// <summary>Сколько фрагментов собрано по предмету (0..требуемого числа).</summary>
    /// <param name="key">Ключ предмета (может быть <see langword="null"/>).</param>
    /// <returns>Число фрагментов; 0 для неизвестного ключа.</returns>
    public int FragmentCount(string? key)
    {
        string normalized = SecretCosmeticsCatalog.NormalizeKey(key);
        return normalized.Length > 0 && _fragments.TryGetValue(normalized, out int count) ? count : 0;
    }

    /// <summary>Обследовано ли место.</summary>
    /// <param name="siteIndex">Глобальный индекс места.</param>
    /// <returns><see langword="true"/>, если место уже посещено.</returns>
    public bool IsVisited(int siteIndex) => _visited.Contains(siteIndex);

    /// <summary>
    /// Перепривязывает журнал к другому мировому сиду и очищает посещения и фрагменты.
    /// Для того же сида ничего не меняет.
    /// </summary>
    /// <param name="worldSeed">Новый мировой сид.</param>
    public void Rebind(ulong worldSeed)
    {
        if (WorldSeed == worldSeed)
        {
            return;
        }

        WorldSeed = worldSeed;
        _visited.Clear();
        _fragments.Clear();
    }

    /// <summary>
    /// Пытается забрать фрагмент или находку из ячейки система × тело.
    /// </summary>
    /// <param name="cosmetics">Коллекция находок, в которую выдаётся предмет.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <param name="result">Событие: фрагмент, предмет, дубликат, пусто или ошибка.</param>
    /// <returns><see langword="true"/>, если журнал или коллекция изменились.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="cosmetics"/> равен <see langword="null"/>.</exception>
    public bool TryLoot(
        SecretCosmeticsState cosmetics,
        ulong worldSeed,
        int systemIndex,
        int bodyIndex,
        out SecretCosmeticsLootEvent result)
    {
        ArgumentNullException.ThrowIfNull(cosmetics);
        if (!TryBindWorld(worldSeed))
        {
            result = SecretCosmeticsLootEvent.Error(SecretCosmeticsLootDiscoveryKind.WrongWorld);
            return false;
        }

        if (systemIndex < 0 || systemIndex >= SecretCosmeticsLootCatalog.SystemSpan
            || bodyIndex < 0 || bodyIndex >= SecretCosmeticsLootCatalog.BodySpan)
        {
            result = SecretCosmeticsLootEvent.Error(SecretCosmeticsLootDiscoveryKind.OutOfBounds);
            return false;
        }

        SecretCosmeticsLootSite? maybeSite = SecretCosmeticsLootCatalog.SiteAt(worldSeed, systemIndex, bodyIndex);
        if (!maybeSite.HasValue)
        {
            result = SecretCosmeticsLootEvent.Error(SecretCosmeticsLootDiscoveryKind.OutOfBounds);
            return false;
        }

        SecretCosmeticsLootSite site = maybeSite.Value;
        if (!site.HasItem)
        {
            // Пустое место тоже отмечается как обследованное: так работает прогресс сканера.
            bool firstScan = _visited.Add(site.SiteIndex);
            result = new SecretCosmeticsLootEvent(
                SecretCosmeticsLootDiscoveryKind.Nothing,
                site,
                null,
                0,
                0,
                0);
            return firstScan;
        }

        SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(site.ItemKey);
        if (item is null)
        {
            result = new SecretCosmeticsLootEvent(
                SecretCosmeticsLootDiscoveryKind.Nothing,
                site,
                null,
                0,
                0,
                0);
            return false;
        }

        int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
        if (_visited.Contains(site.SiteIndex))
        {
            result = new SecretCosmeticsLootEvent(
                SecretCosmeticsLootDiscoveryKind.AlreadyLooted,
                site,
                item,
                FragmentCount(item.Key),
                required,
                0);
            return false;
        }

        _visited.Add(site.SiteIndex);

        int collected = Math.Min(required, FragmentCount(item.Key) + 1);
        _fragments[item.Key] = collected;
        if (collected < required)
        {
            result = new SecretCosmeticsLootEvent(
                SecretCosmeticsLootDiscoveryKind.Fragment,
                site,
                item,
                collected,
                required,
                0);
            return true;
        }

        SecretAcquireResult acquire = cosmetics.TryAcquire(item.Key);
        SecretCosmeticsLootDiscoveryKind kind = acquire switch
        {
            SecretAcquireResult.Acquired => SecretCosmeticsLootDiscoveryKind.Acquired,
            SecretAcquireResult.Duplicate => SecretCosmeticsLootDiscoveryKind.Duplicate,
            _ => SecretCosmeticsLootDiscoveryKind.Nothing,
        };
        int shards = kind == SecretCosmeticsLootDiscoveryKind.Duplicate ? item.ShardValue : 0;
        result = new SecretCosmeticsLootEvent(
            kind,
            site,
            item,
            collected,
            required,
            shards);
        return kind != SecretCosmeticsLootDiscoveryKind.Nothing;
    }

    /// <summary>
    /// Пытается забрать лут по глобальному индексу места (удобно для панели и тестов).
    /// </summary>
    /// <param name="cosmetics">Коллекция находок.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="siteIndex">Глобальный индекс места.</param>
    /// <param name="result">Событие лута.</param>
    /// <returns><see langword="true"/>, если журнал или коллекция изменились.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="cosmetics"/> равен <see langword="null"/>.</exception>
    public bool TryLootAt(
        SecretCosmeticsState cosmetics,
        ulong worldSeed,
        int siteIndex,
        out SecretCosmeticsLootEvent result)
    {
        ArgumentNullException.ThrowIfNull(cosmetics);
        if (siteIndex < 0 || siteIndex >= SecretCosmeticsLootCatalog.SiteSpan)
        {
            result = SecretCosmeticsLootEvent.Error(SecretCosmeticsLootDiscoveryKind.OutOfBounds);
            return false;
        }

        return TryLoot(
            cosmetics,
            worldSeed,
            siteIndex / SecretCosmeticsLootCatalog.BodySpan,
            siteIndex % SecretCosmeticsLootCatalog.BodySpan,
            out result);
    }

    /// <summary>
    /// Приводит журнал к каталогу: выкидывает посещения вне диапазона, неизвестные предметы и
    /// зажимает фрагменты в 0..требуемого числа.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;

        var validVisits = new List<int>(_visited.Count);
        foreach (int siteIndex in _visited)
        {
            if (siteIndex >= 0 && siteIndex < SecretCosmeticsLootCatalog.SiteSpan)
            {
                validVisits.Add(siteIndex);
            }
        }

        _visited.Clear();
        foreach (int siteIndex in validVisits)
        {
            _visited.Add(siteIndex);
        }

        var validFragments = new List<KeyValuePair<string, int>>(_fragments.Count);
        foreach (KeyValuePair<string, int> pair in _fragments)
        {
            SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(pair.Key);
            if (item is null)
            {
                continue;
            }

            int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
            int clamped = Math.Clamp(pair.Value, 0, required);
            if (clamped > 0)
            {
                validFragments.Add(new KeyValuePair<string, int>(item.Key, clamped));
            }
        }

        _fragments.Clear();
        foreach (KeyValuePair<string, int> pair in validFragments)
        {
            _fragments[pair.Key] = pair.Value;
        }
    }

    /// <summary>Возвращает глубокую копию журнала.</summary>
    /// <returns>Новый экземпляр с теми же посещениями и фрагментами.</returns>
    public SecretCosmeticsLootLedger Clone()
    {
        var copy = new SecretCosmeticsLootLedger
        {
            SchemaVersion = SchemaVersion,
            WorldSeed = WorldSeed,
        };
        foreach (int siteIndex in _visited)
        {
            copy._visited.Add(siteIndex);
        }

        foreach (KeyValuePair<string, int> pair in _fragments)
        {
            copy._fragments[pair.Key] = pair.Value;
        }

        return copy;
    }

    /// <summary>Сериализует журнал в отформатированный camelCase JSON.</summary>
    /// <returns>Текст JSON блока <c>secretCosmeticsLoot</c>.</returns>
    public string ToJson()
    {
        Normalize();
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", CurrentSchemaVersion);
            writer.WriteString("worldSeed", WorldSeed.ToString(CultureInfo.InvariantCulture));
            writer.WriteStartArray("visited");
            foreach (int siteIndex in VisitedSites)
            {
                writer.WriteNumberValue(siteIndex);
            }

            writer.WriteEndArray();
            writer.WriteStartObject("fragments");
            foreach (string key in FragmentKeys)
            {
                writer.WriteNumber(key, _fragments[key]);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Разбирает JSON журнала. Битый JSON, не объект или неподдерживаемая версия схемы возвращают
    /// <see langword="false"/> и пустой журнал; мусорные поля тихо отбрасываются и зажимаются.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="ledger">Разобранный нормализованный журнал (при ошибке — пустой).</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out SecretCosmeticsLootLedger ledger)
    {
        ledger = new SecretCosmeticsLootLedger();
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

            var parsed = new SecretCosmeticsLootLedger
            {
                SchemaVersion = CurrentSchemaVersion,
                WorldSeed = ReadWorldSeed(root),
            };

            if (root.TryGetProperty("visited", out JsonElement visited) && visited.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement entry in visited.EnumerateArray())
                {
                    if (TryReadInt(entry, out int siteIndex)
                        && siteIndex >= 0
                        && siteIndex < SecretCosmeticsLootCatalog.SiteSpan)
                    {
                        parsed._visited.Add(siteIndex);
                    }
                }
            }

            if (root.TryGetProperty("fragments", out JsonElement fragments)
                && fragments.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in fragments.EnumerateObject())
                {
                    SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(property.Name);
                    if (item is null || !TryReadInt(property.Value, out int count))
                    {
                        continue;
                    }

                    int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
                    int clamped = Math.Clamp(count, 0, required);
                    if (clamped > 0)
                    {
                        parsed._fragments[item.Key] = clamped;
                    }
                }
            }

            parsed.Normalize();
            ledger = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Извлекает журнал из полного JSON профиля пилота. Отсутствие блока — не ошибка: возвращается
    /// пустой журнал (старые профили читаются как раньше).
    /// </summary>
    /// <param name="profileJson">JSON профиля <c>player_profile.json</c>.</param>
    /// <returns>Журнал находок (пустой, если блока нет или он повреждён).</returns>
    public static SecretCosmeticsLootLedger FromProfileJson(string? profileJson)
    {
        string? block = PlayerProfileJson.ExtractProperty(profileJson, ProfilePropertyName);
        if (block is null)
        {
            return new SecretCosmeticsLootLedger();
        }

        return TryFromJson(block, out SecretCosmeticsLootLedger ledger) ? ledger : new SecretCosmeticsLootLedger();
    }

    private bool TryBindWorld(ulong worldSeed)
    {
        if (WorldSeed == worldSeed)
        {
            return true;
        }

        if (_visited.Count == 0 && _fragments.Count == 0)
        {
            WorldSeed = worldSeed;
            return true;
        }

        return false;
    }

    private static bool TryReadSchemaVersion(JsonElement root, out int version)
    {
        version = CurrentSchemaVersion;
        if (!root.TryGetProperty("schemaVersion", out JsonElement element))
        {
            return true;
        }

        if (!TryReadInt(element, out int parsed))
        {
            return false;
        }

        version = parsed;
        return true;
    }

    private static ulong ReadWorldSeed(JsonElement root)
    {
        if (!root.TryGetProperty("worldSeed", out JsonElement element))
        {
            return 0UL;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return ulong.TryParse(
                    element.GetString(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out ulong parsedString)
                    ? parsedString
                    : 0UL;
            case JsonValueKind.Number when element.TryGetUInt64(out ulong parsedNumber):
                return parsedNumber;
            default:
                return 0UL;
        }
    }

    private static bool TryReadInt(JsonElement element, out int value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetInt32(out int number):
                value = number;
                return true;
            case JsonValueKind.String when int.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int parsed):
                value = parsed;
                return true;
            default:
                value = 0;
                return false;
        }
    }
}