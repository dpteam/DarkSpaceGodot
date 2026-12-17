using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Navigation;

/// <summary>Отчёт нормализации сохраняемого журнала посещённых мест.</summary>
/// <param name="DroppedPlaces">Сколько мест отброшено (некорректные/лимит).</param>
/// <param name="DuplicatePlaces">Сколько дубликатов удалено.</param>
/// <param name="OffersTrimmed">Сколько записей содержимого отброшено/урезано.</param>
/// <param name="SchemaClamped">Версия схемы была прижата.</param>
/// <param name="ReturnPinCleared">Флаг «куда вернуться» снят (место не найдено).</param>
/// <param name="ClampedVisits">Сколько счётчиков визитов прижато.</param>
/// <param name="ClampedTimes">Сколько времён/историй прижато.</param>
/// <param name="SanitizedStrings">Сколько строк очищено/урезано.</param>
public readonly record struct VisitedPlacesReport(
    int DroppedPlaces,
    int DuplicatePlaces,
    int OffersTrimmed,
    bool SchemaClamped,
    bool ReturnPinCleared,
    int ClampedVisits,
    int ClampedTimes,
    int SanitizedStrings);

/// <summary>
/// Сохраняемое состояние журнала посещённых мест: JSON schema 1, camelCase, инвариантная
/// культура. Поддерживает <see cref="ToJson"/>, <see cref="FromJson"/>,
/// <see cref="TryFromJson"/>, <see cref="Clamped"/> и <see cref="Normalize"/>.
/// </summary>
public sealed class VisitedPlacesState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид, к которому относится журнал.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Идентификатор места «куда вернуться» (пустая строка — не задано).</summary>
    public string ReturnPinId { get; set; } = string.Empty;

    /// <summary>Список мест.</summary>
    public List<VisitedPlace> Places { get; set; } = new();

    /// <summary>Сериализует нормализованную копию в детерминированный JSON.</summary>
    /// <returns>JSON camelCase.</returns>
    public string ToJson()
    {
        VisitedPlacesState normalized = Normalize(WorldSeed, out _);
        return JsonConvert.SerializeObject(normalized, NavigationJson.Settings);
    }

    /// <summary>Десериализует состояние из JSON без нормализации содержимого.</summary>
    /// <param name="json">JSON.</param>
    /// <returns>Состояние как записано.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, пуст или версия схемы новее.</exception>
    public static VisitedPlacesState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые данные посещённых мест.");
        }

        VisitedPlacesState? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<VisitedPlacesState>(json, NavigationJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Данные посещённых мест повреждены.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Данные посещённых мест не содержат объекта.");
        }

        if (parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                "Версия схемы посещённых мест " + parsed.SchemaVersion.ToString(CultureInfo.InvariantCulture)
                + " новее поддерживаемой " + CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture) + ".");
        }

        return parsed;
    }

    /// <summary>Пытается разобрать JSON без исключений.</summary>
    /// <param name="json">JSON.</param>
    /// <param name="state">Разобранное состояние или <see langword="null"/>.</param>
    /// <param name="error">Ошибка или пустая строка.</param>
    /// <returns><see langword="true"/> при успехе.</returns>
    public static bool TryFromJson(string? json, out VisitedPlacesState? state, out string error)
    {
        state = null;
        error = string.Empty;
        try
        {
            state = FromJson(json ?? string.Empty);
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or FormatException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Возвращает нормализованную безопасную копию под собственный мировой сид.</summary>
    /// <returns>Безопасная копия.</returns>
    public VisitedPlacesState Clamped() => Normalize(WorldSeed, out _);

    /// <summary>
    /// Нормализует состояние: схема, мировой сид, места, дубликаты, лимиты, строки, времена,
    /// историю визитов, содержимое «что там есть/осталось» и флаг «куда вернуться».
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="report">Отчёт о правках.</param>
    /// <returns>Безопасная копия.</returns>
    public VisitedPlacesState Normalize(ulong worldSeed, out VisitedPlacesReport report)
    {
        bool schemaClamped = SchemaVersion != CurrentSchemaVersion;
        int schema = SchemaVersion < 1 ? 1 : SchemaVersion > CurrentSchemaVersion ? CurrentSchemaVersion : SchemaVersion;
        int dropped = 0;
        int duplicates = 0;
        int offersTrimmed = 0;
        int clampedVisits = 0;
        int clampedTimes = 0;
        int sanitized = 0;

        var result = new List<VisitedPlace>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (Places is not null)
        {
            for (int i = 0; i < Places.Count; i++)
            {
                VisitedPlace? raw = Places[i];
                if (raw is null || !Enum.IsDefined(typeof(VisitedPlaceKind), raw.Kind))
                {
                    dropped++;
                    continue;
                }

                string kindTitle = PlaceVisitRules.KindTitle(raw.Kind);
                string name = PlaceVisitRules.SanitizeText(raw.Name, PlaceVisitRules.MaxNameLength);
                if (name.Length == 0)
                {
                    name = kindTitle;
                    sanitized++;
                }
                else if (!string.Equals(name, raw.Name, StringComparison.Ordinal))
                {
                    sanitized++;
                }

                string key = PlaceVisitRules.SanitizeText(string.IsNullOrWhiteSpace(raw.PlaceKey) ? raw.Id : raw.PlaceKey, 160);
                string id = PlaceVisitRules.SanitizeText(raw.Id, 160);
                if (id.Length == 0)
                {
                    id = key;
                }

                if (key.Length == 0)
                {
                    key = id;
                }

                if (id.Length == 0)
                {
                    dropped++;
                    continue;
                }

                if (!seen.Add(id))
                {
                    duplicates++;
                    continue;
                }

                if (result.Count >= PlaceVisitRules.MaxPlaces)
                {
                    dropped++;
                    seen.Remove(id);
                    continue;
                }

                int visits = Math.Clamp(raw.VisitCount, 1, PlaceVisitRules.MaxVisitCount);
                if (visits != raw.VisitCount)
                {
                    clampedVisits++;
                }

                double first = PlaceVisitRules.SanitizeTime(raw.FirstVisitGameTime);
                double last = PlaceVisitRules.SanitizeTime(raw.LastVisitGameTime);
                if (!first.Equals(raw.FirstVisitGameTime) || !last.Equals(raw.LastVisitGameTime))
                {
                    clampedTimes++;
                }

                if (first > last)
                {
                    (first, last) = (last, first);
                }

                var history = new List<double>();
                if (raw.VisitHistory is not null)
                {
                    for (int h = 0; h < raw.VisitHistory.Count; h++)
                    {
                        double t = raw.VisitHistory[h];
                        if (double.IsNaN(t) || double.IsInfinity(t) || t < 0.0)
                        {
                            clampedTimes++;
                            continue;
                        }

                        double safe = PlaceVisitRules.SanitizeTime(t);
                        if (history.Count == 0 || Math.Abs(history[^1] - safe) > 1e-9)
                        {
                            history.Add(safe);
                        }
                    }

                    history.Sort();
                    if (history.Count > PlaceVisitRules.MaxHistory)
                    {
                        history.RemoveRange(0, history.Count - PlaceVisitRules.MaxHistory);
                    }
                }

                if (history.Count == 0)
                {
                    history.Add(last);
                }

                string note = PlaceVisitRules.SanitizeText(raw.Note, PlaceVisitRules.MaxNoteLength);
                if (note.Length != (raw.Note ?? string.Empty).Length)
                {
                    sanitized++;
                }

                string icon = PlaceVisitRules.SanitizeText(raw.IconKey, 24);
                if (icon.Length == 0)
                {
                    icon = PlaceVisitRules.DefaultIconKey(raw.Kind);
                }

                string color = PlaceVisitRules.SanitizeColor(raw.ColorHex, PlaceVisitRules.DefaultColorHex(raw.Kind));
                string region = PlaceVisitRules.SanitizeText(raw.RegionKey, 80);
                if (region.Length == 0)
                {
                    region = !string.IsNullOrWhiteSpace(raw.SystemNodeId)
                        ? PlaceVisitRules.SanitizeText(raw.SystemNodeId, 80)
                        : raw.AttractorIndex != 0
                            ? "attractor:" + raw.AttractorIndex.ToString(CultureInfo.InvariantCulture)
                            : raw.Kind == VisitedPlaceKind.Coordinates
                                ? "coords"
                                : "free";
                }

                string systemNodeId = PlaceVisitRules.SanitizeText(raw.SystemNodeId, 128);
                string anchor = PlaceVisitRules.SanitizeText(string.IsNullOrWhiteSpace(raw.AnchorKey) ? id : raw.AnchorKey, 160);

                var offers = new List<VisitedPlaceOffer>();
                if (raw.Offers is not null)
                {
                    for (int o = 0; o < raw.Offers.Count; o++)
                    {
                        VisitedPlaceOffer? rawOffer = raw.Offers[o];
                        if (rawOffer is null || !Enum.IsDefined(typeof(VisitedPlaceOfferKind), rawOffer.Kind))
                        {
                            offersTrimmed++;
                            continue;
                        }

                        string text = PlaceVisitRules.SanitizeText(rawOffer.Text, PlaceVisitRules.MaxOfferTextLength);
                        if (text.Length == 0)
                        {
                            offersTrimmed++;
                            continue;
                        }

                        if (offers.Count >= PlaceVisitRules.MaxOffers)
                        {
                            offersTrimmed++;
                            continue;
                        }

                        bool duplicate = false;
                        for (int e = 0; e < offers.Count; e++)
                        {
                            if (offers[e].Kind == rawOffer.Kind && string.Equals(offers[e].Text, text, StringComparison.Ordinal))
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (duplicate)
                        {
                            offersTrimmed++;
                            continue;
                        }

                        if (!string.Equals(text, rawOffer.Text, StringComparison.Ordinal))
                        {
                            sanitized++;
                        }

                        offers.Add(new VisitedPlaceOffer { Kind = rawOffer.Kind, Text = text, IsRemaining = rawOffer.IsRemaining });
                    }
                }

                result.Add(new VisitedPlace
                {
                    Id = id,
                    PlaceKey = key,
                    Kind = raw.Kind,
                    Name = name,
                    SystemNodeId = systemNodeId,
                    GalaxyIndex = raw.GalaxyIndex,
                    SystemIndex = raw.SystemIndex,
                    BodyIndex = raw.BodyIndex,
                    AttractorIndex = raw.AttractorIndex,
                    X = PlaceVisitRules.SanitizeCoordinate(raw.X),
                    Y = PlaceVisitRules.SanitizeCoordinate(raw.Y),
                    Z = PlaceVisitRules.SanitizeCoordinate(raw.Z),
                    AnchorKey = anchor,
                    RegionKey = region,
                    VisitCount = visits,
                    FirstVisitGameTime = first,
                    LastVisitGameTime = last,
                    VisitHistory = history,
                    Note = note,
                    IconKey = icon,
                    ColorHex = color,
                    IsPinned = raw.IsPinned,
                    Offers = offers,
                });
            }
        }

        string returnPin = PlaceVisitRules.SanitizeText(ReturnPinId, 160);
        bool returnCleared = false;
        if (returnPin.Length > 0 && !seen.Contains(returnPin))
        {
            returnPin = string.Empty;
            returnCleared = true;
        }

        report = new VisitedPlacesReport(dropped, duplicates, offersTrimmed, schemaClamped, returnCleared, clampedVisits, clampedTimes, sanitized);
        return new VisitedPlacesState
        {
            SchemaVersion = schema,
            WorldSeed = worldSeed,
            ReturnPinId = returnPin,
            Places = result,
        };
    }
}
