using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Ranks;

/// <summary>Сохранённое значение счётчика одного события рангов.</summary>
public sealed class RankCounterEntry
{
    /// <summary>Событие.</summary>
    public RankEventKind Event { get; set; }

    /// <summary>Накопленное значение счётчика.</summary>
    public long Value { get; set; }
}

/// <summary>Сохранённая степень одного знака отличия.</summary>
public sealed class RankBadgeEntry
{
    /// <summary>Идентификатор знака.</summary>
    public string BadgeId { get; set; } = string.Empty;

    /// <summary>Достигнутая степень (1…максимум).</summary>
    public int Degree { get; set; }

    /// <summary>Игровая секунда первого получения степени.</summary>
    public long UnlockedAtSecond { get; set; }
}

/// <summary>
/// Сериализуемое состояние модуля знаков отличия и рангов (JSON schema 1, camelCase).
/// </summary>
/// <remarks>
/// <para>
/// Сохраняются счётчики событий, степени знаков (с секундой получения), мировой сид,
/// игровая секунда, метка изоляции песочницы и активный косметический титул. Баллы отличия
/// и ранг не хранятся отдельно — они детерминированно выводятся из степеней, поэтому
/// повреждение или правка баллов в JSON невозможны.
/// </para>
/// <para>
/// <see cref="Validate"/> строго отвергает структурные повреждения (<see cref="InvalidDataException"/>):
/// неизвестную версию схемы или контента, <c>null</c>-списки/элементы, неизвестные события и знаки,
/// дубликаты, степени вне диапазона и отрицательные значения. <see cref="Normalize"/> дополнительно
/// прижимает превышения лимитов, сортирует записи в порядке каталога и сбрасывает недоступный
/// активный титул. Схема 0 (legacy) мигрирует в 1 при чтении: степени сохраняются, счётчики
/// создаются пустыми, недостающие поля заполняются значениями по умолчанию.
/// </para>
/// </remarks>
public sealed class RankSaveState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия legacy-схемы, мигрируемая в <see cref="CurrentSchemaVersion"/>.</summary>
    public const int LegacySchemaVersion = 0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; } = RankBadgeCatalog.ContentVersion;

    /// <summary>Мировой сид состояния.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Состояние принадлежит изолированной песочной сессии.</summary>
    public bool SandboxIsolated { get; set; }

    /// <summary>Последняя обработанная игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Счётчики событий в порядке перечисления (обязательный массив в JSON schema 1).</summary>
    public List<RankCounterEntry>? Counters { get; set; }

    /// <summary>Степени знаков в порядке каталога (обязательный массив в JSON schema 1).</summary>
    public List<RankBadgeEntry>? Badges { get; set; }

    /// <summary>Идентификатор активного косметического титула или пустая строка.</summary>
    public string ActiveTitleId { get; set; } = string.Empty;

    /// <summary>Сериализует нормализованную копию состояния в отформатированный JSON camelCase.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public string ToJson()
    {
        RankSaveState normalized = CloneNormalized();
        return JsonSerializer.Serialize(normalized, JsonOptions);
    }

    /// <summary>
    /// Разбирает JSON состояния рангов; при ошибке, пустом вводе или несовместимой версии схемы
    /// возвращает <see langword="false"/> и <see langword="null"/>.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="state">Разобранное нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран, мигрирован и прошёл проверку.</returns>
    public static bool TryFromJson(string? json, out RankSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Разбирает JSON состояния рангов, мигрирует legacy-схему и нормализует данные.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <returns>Восстановленное нормализованное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или несовместим по версии.</exception>
    public static RankSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Сохранение рангов пусто.");
        }

        RankSaveState? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<RankSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение рангов повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение рангов имеет неподдерживаемый формат.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Сохранение рангов не содержит состояния.");
        }

        if (parsed.SchemaVersion < LegacySchemaVersion || parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы сохранения рангов: {parsed.SchemaVersion}.");
        }

        if (parsed.SchemaVersion == LegacySchemaVersion)
        {
            MigrateFromV0(parsed);
        }

        parsed.Validate();
        parsed.Normalize();
        return parsed;
    }

    /// <summary>Проверяет состояние, нормализует копию и возвращает её.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public RankSaveState CloneNormalized()
    {
        Validate();
        var copy = new RankSaveState
        {
            SchemaVersion = SchemaVersion,
            ContentVersion = ContentVersion,
            WorldSeed = WorldSeed,
            SandboxIsolated = SandboxIsolated,
            CurrentSecond = CurrentSecond,
            Counters = new List<RankCounterEntry>(),
            Badges = new List<RankBadgeEntry>(),
            ActiveTitleId = ActiveTitleId ?? string.Empty,
        };

        if (Counters is not null)
        {
            foreach (RankCounterEntry entry in Counters)
            {
                copy.Counters.Add(new RankCounterEntry { Event = entry.Event, Value = entry.Value });
            }
        }

        if (Badges is not null)
        {
            foreach (RankBadgeEntry entry in Badges)
            {
                copy.Badges.Add(new RankBadgeEntry
                {
                    BadgeId = entry.BadgeId,
                    Degree = entry.Degree,
                    UnlockedAtSecond = entry.UnlockedAtSecond,
                });
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Проверяет структурную целостность состояния.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы сохранения рангов: {SchemaVersion}.");
        }

        if (ContentVersion < 1 || ContentVersion > RankBadgeCatalog.ContentVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия контента сохранения рангов: {ContentVersion}.");
        }

        if (Counters is null || Badges is null)
        {
            throw new InvalidDataException(
                "Сохранение рангов должно содержать массивы counters и badges.");
        }

        var events = new HashSet<RankEventKind>();
        for (int i = 0; i < Counters.Count; i++)
        {
            RankCounterEntry? entry = Counters[i];
            if (entry is null)
            {
                throw new InvalidDataException("Пустая запись счётчика в сохранении рангов.");
            }

            if (!Enum.IsDefined(entry.Event) || entry.Event == 0)
            {
                throw new InvalidDataException("Неизвестное событие в сохранении рангов.");
            }

            if (!events.Add(entry.Event))
            {
                throw new InvalidDataException($"Дублирующийся счётчик события: {entry.Event}.");
            }

            if (entry.Value < 0)
            {
                throw new InvalidDataException($"Отрицательный счётчик события: {entry.Event}.");
            }
        }

        var badgeIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Badges.Count; i++)
        {
            RankBadgeEntry? entry = Badges[i];
            if (entry is null)
            {
                throw new InvalidDataException("Пустая запись знака в сохранении рангов.");
            }

            if (string.IsNullOrEmpty(entry.BadgeId))
            {
                throw new InvalidDataException("Пустой идентификатор знака в сохранении рангов.");
            }

            RankBadgeDefinition? definition = RankBadgeCatalog.Find(entry.BadgeId);
            if (definition is null)
            {
                throw new InvalidDataException($"Неизвестный знак в сохранении рангов: {entry.BadgeId}.");
            }

            if (!badgeIds.Add(entry.BadgeId))
            {
                throw new InvalidDataException($"Дублирующийся знак в сохранении рангов: {entry.BadgeId}.");
            }

            if (entry.Degree < 1 || entry.Degree > definition.MaxDegree)
            {
                throw new InvalidDataException(
                    $"Степень знака {entry.BadgeId} вне диапазона 1…{definition.MaxDegree}.");
            }

            if (entry.UnlockedAtSecond < 0)
            {
                throw new InvalidDataException($"Отрицательная секунда получения знака: {entry.BadgeId}.");
            }
        }
    }

    /// <summary>
    /// Приводит состояние к допустимому виду: чинит null-списки, прижимает превышения лимитов,
    /// убирает дубликаты и неизвестные записи, сортирует по каталогу и сбрасывает недоступный
    /// активный титул.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ContentVersion = RankBadgeCatalog.ContentVersion;
        CurrentSecond = CurrentSecond < 0 ? 0 : CurrentSecond;

        var counterMap = new Dictionary<RankEventKind, long>();
        if (Counters is not null)
        {
            foreach (RankCounterEntry? entry in Counters)
            {
                if (entry is null || !Enum.IsDefined(entry.Event) || entry.Event == 0 || entry.Value <= 0)
                {
                    continue;
                }

                long value = entry.Value > RankLimits.MaxCounter ? RankLimits.MaxCounter : entry.Value;
                if (!counterMap.TryGetValue(entry.Event, out long existing) || value > existing)
                {
                    counterMap[entry.Event] = value;
                }
            }
        }

        var normalizedCounters = new List<RankCounterEntry>(counterMap.Count);
        for (int i = 0; i < RankBadgeCatalog.EventOrder.Count; i++)
        {
            RankEventKind kind = RankBadgeCatalog.EventOrder[i];
            if (counterMap.TryGetValue(kind, out long value))
            {
                normalizedCounters.Add(new RankCounterEntry { Event = kind, Value = value });
            }
        }

        Counters = normalizedCounters;

        var degreeMap = new Dictionary<string, int>(StringComparer.Ordinal);
        var secondMap = new Dictionary<string, long>(StringComparer.Ordinal);
        if (Badges is not null)
        {
            foreach (RankBadgeEntry? entry in Badges)
            {
                if (entry is null || string.IsNullOrEmpty(entry.BadgeId))
                {
                    continue;
                }

                RankBadgeDefinition? definition = RankBadgeCatalog.Find(entry.BadgeId);
                if (definition is null || entry.Degree < 1)
                {
                    continue;
                }

                int degree = entry.Degree > definition.MaxDegree ? definition.MaxDegree : entry.Degree;
                long second = entry.UnlockedAtSecond < 0 ? 0 : entry.UnlockedAtSecond;
                if (!degreeMap.TryGetValue(definition.Id, out int existingDegree) || degree > existingDegree)
                {
                    degreeMap[definition.Id] = degree;
                }

                if (!secondMap.TryGetValue(definition.Id, out long existingSecond) || second < existingSecond)
                {
                    secondMap[definition.Id] = second;
                }
            }
        }

        var normalizedBadges = new List<RankBadgeEntry>(degreeMap.Count);
        for (int i = 0; i < RankBadgeCatalog.Count; i++)
        {
            RankBadgeDefinition definition = RankBadgeCatalog.All[i];
            if (degreeMap.TryGetValue(definition.Id, out int degree))
            {
                normalizedBadges.Add(new RankBadgeEntry
                {
                    BadgeId = definition.Id,
                    Degree = degree,
                    UnlockedAtSecond = secondMap.TryGetValue(definition.Id, out long second) ? second : 0,
                });
            }
        }

        Badges = normalizedBadges;

        ActiveTitleId = string.IsNullOrWhiteSpace(ActiveTitleId) ? string.Empty : ActiveTitleId.Trim();
        if (ActiveTitleId.Length > 0 && !IsTitleUnlocked(ActiveTitleId, degreeMap))
        {
            ActiveTitleId = string.Empty;
        }
    }

    private static void MigrateFromV0(RankSaveState state)
    {
        state.SchemaVersion = CurrentSchemaVersion;
        state.ContentVersion = RankBadgeCatalog.ContentVersion;
        state.Counters ??= new List<RankCounterEntry>();
        state.Badges ??= new List<RankBadgeEntry>();
        state.ActiveTitleId ??= string.Empty;
        if (state.CurrentSecond < 0)
        {
            state.CurrentSecond = 0;
        }
    }

    private static bool IsTitleUnlocked(string titleId, Dictionary<string, int> degrees)
    {
        RankRewardDefinition? reward = RankRewardCatalog.Find(titleId);
        if (reward is null)
        {
            return false;
        }

        if (reward.Kind == RankRewardKind.BadgeTitle)
        {
            RankBadgeDefinition? definition = RankBadgeCatalog.Find(reward.SourceId);
            return definition is not null
                && degrees.TryGetValue(definition.Id, out int degree)
                && degree >= definition.MaxDegree;
        }

        if (reward.Kind == RankRewardKind.RankTitle)
        {
            long points = 0;
            foreach (RankBadgeDefinition definition in RankBadgeCatalog.All)
            {
                if (degrees.TryGetValue(definition.Id, out int degree))
                {
                    for (int d = 1; d <= degree && d <= definition.MaxDegree; d++)
                    {
                        points += definition.PointsForDegree(d);
                    }
                }
            }

            int rank = RankTiers.ForPoints(points > int.MaxValue ? int.MaxValue : (int)points).Rank;
            return rank >= reward.RequiredRank;
        }

        return false;
    }
}
