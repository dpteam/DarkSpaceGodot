using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Запрос к журналу посещённых мест: поиск, фильтры, группировка, сортировка и лимит.</summary>
public sealed record VisitedPlacesQuery
{
    /// <summary>Строка поиска (имя, заметка, регион, тип, содержимое).</summary>
    public string Search { get; init; } = string.Empty;

    /// <summary>Фильтр по типу места.</summary>
    public VisitedPlaceKind? Kind { get; init; }

    /// <summary>Только место, отмеченное как «куда вернуться».</summary>
    public bool ReturnOnly { get; init; }

    /// <summary>Только места с булавкой/пином.</summary>
    public bool PinnedOnly { get; init; }

    /// <summary>Только места с активными/незавершёнными записями.</summary>
    public bool WithOffersOnly { get; init; }

    /// <summary>Группировка.</summary>
    public VisitedPlacesGroupBy GroupBy { get; init; } = VisitedPlacesGroupBy.None;

    /// <summary>Сортировка.</summary>
    public VisitedPlacesSort Sort { get; init; } = VisitedPlacesSort.LastVisitDesc;

    /// <summary>Максимальное число мест в результате (1…<see cref="PlaceVisitRules.MaxPlaces"/>).</summary>
    public int MaxResults { get; init; } = 100;
}

/// <summary>Группа мест в результате запроса.</summary>
/// <param name="Key">Ключ группы.</param>
/// <param name="Title">Заголовок группы.</param>
/// <param name="Places">Места группы.</param>
public sealed record VisitedPlaceGroup(string Key, string Title, IReadOnlyList<VisitedPlace> Places);

/// <summary>Результат запроса к журналу посещённых мест.</summary>
/// <param name="Places">Плоский отфильтрованный список (после лимита).</param>
/// <param name="Groups">Группы (если запрошена группировка).</param>
/// <param name="TotalCount">Всего мест в журнале.</param>
/// <param name="MatchedCount">Сколько мест подошло под фильтр (до лимита).</param>
/// <param name="Summary">Готовая строка-сводка.</param>
public sealed record VisitedPlacesResult(
    IReadOnlyList<VisitedPlace> Places,
    IReadOnlyList<VisitedPlaceGroup> Groups,
    int TotalCount,
    int MatchedCount,
    string Summary);

/// <summary>
/// Журнал посещённых мест: автоматические метки визитов, повторы, заметки, пины,
/// «куда вернуться», поиск/фильтр/группировка/сортировка и связь с закладками карты.
/// </summary>
public sealed class VisitedPlaceLedger
{
    private readonly List<VisitedPlace> _places = new();

    /// <summary>Создаёт пустой журнал для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public VisitedPlaceLedger(ulong worldSeed = 0UL)
    {
        WorldSeed = worldSeed;
    }

    /// <summary>Мировой сид журнала.</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Места журнала (только чтение).</summary>
    public IReadOnlyList<VisitedPlace> Places => _places;

    /// <summary>Идентификатор места «куда вернуться» (пустая строка, если не задан).</summary>
    public string ReturnPinId { get; private set; } = string.Empty;

    /// <summary>Место «куда вернуться» или <see langword="null"/>.</summary>
    public VisitedPlace? ReturnPlace => string.IsNullOrEmpty(ReturnPinId) ? null : Find(ReturnPinId);

    /// <summary>Цель навигации «куда вернуться» или <see langword="null"/>.</summary>
    public NavigationTarget? ReturnTarget => ReturnPlace is { } place ? NavigationTarget.FromVisitedPlace(place) : null;

    /// <summary>
    /// Фиксирует визит: создаёт новую метку или обновляет счётчик, время, историю и содержимое.
    /// </summary>
    /// <param name="visit">Событие визита.</param>
    /// <param name="isNew">Создана ли новая метка.</param>
    /// <returns>Место или <see langword="null"/>, если событие некорректно/журнал переполнен пинами.</returns>
    public VisitedPlace? RecordVisit(PlaceVisitEvent? visit, out bool isNew)
    {
        isNew = false;
        if (visit is null || !Enum.IsDefined(typeof(VisitedPlaceKind), visit.Kind))
        {
            return null;
        }

        string name = PlaceVisitRules.SanitizeText(visit.Name, PlaceVisitRules.MaxNameLength);
        if (name.Length == 0)
        {
            return null;
        }

        string id = PlaceVisitRules.BuildPlaceId(visit);
        if (id.Length == 0)
        {
            return null;
        }

        double time = PlaceVisitRules.SanitizeTime(visit.GameTime);
        VisitedPlace? existing = Find(id);
        if (existing is not null)
        {
            ApplyVisit(existing, visit, name, time);
            return existing;
        }

        if (_places.Count >= PlaceVisitRules.MaxPlaces)
        {
            int victim = FindEvictionCandidate();
            if (victim < 0)
            {
                return null;
            }

            if (string.Equals(_places[victim].Id, ReturnPinId, StringComparison.Ordinal))
            {
                ReturnPinId = string.Empty;
            }

            _places.RemoveAt(victim);
        }

        string color = PlaceVisitRules.SanitizeColor(visit.ColorHex, PlaceVisitRules.DefaultColorHex(visit.Kind));
        string icon = PlaceVisitRules.SanitizeText(visit.IconKey, 24);
        if (icon.Length == 0)
        {
            icon = PlaceVisitRules.DefaultIconKey(visit.Kind);
        }

        var place = new VisitedPlace
        {
            Id = id,
            PlaceKey = id,
            Kind = visit.Kind,
            Name = name,
            SystemNodeId = PlaceVisitRules.SanitizeText(visit.SystemNodeId, 128),
            GalaxyIndex = visit.GalaxyIndex,
            SystemIndex = visit.SystemIndex,
            BodyIndex = visit.BodyIndex,
            AttractorIndex = visit.AttractorIndex,
            X = PlaceVisitRules.SanitizeCoordinate(visit.X),
            Y = PlaceVisitRules.SanitizeCoordinate(visit.Y),
            Z = PlaceVisitRules.SanitizeCoordinate(visit.Z),
            AnchorKey = PlaceVisitRules.SanitizeText(string.IsNullOrWhiteSpace(visit.AnchorKey) ? id : visit.AnchorKey, 160),
            RegionKey = PlaceVisitRules.DefaultRegionKey(visit),
            VisitCount = 1,
            FirstVisitGameTime = time,
            LastVisitGameTime = time,
            VisitHistory = new List<double> { time },
            Note = PlaceVisitRules.SanitizeText(visit.Note, PlaceVisitRules.MaxNoteLength),
            IconKey = icon,
            ColorHex = color,
            IsPinned = false,
            Offers = new List<VisitedPlaceOffer>(),
        };
        MergeOffers(place, visit.Offers);
        _places.Add(place);
        isNew = true;
        return place;
    }

    /// <summary>Находит место по id.</summary>
    /// <param name="id">Идентификатор места.</param>
    /// <returns>Место или <see langword="null"/>.</returns>
    public VisitedPlace? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < _places.Count; i++)
        {
            if (string.Equals(_places[i].Id, id, StringComparison.Ordinal))
            {
                return _places[i];
            }
        }

        return null;
    }

    /// <summary>Находит места, привязанные к узлу системы (система, планета, станция и т. п.).</summary>
    /// <param name="systemNodeId">Узел карты.</param>
    /// <returns>Первое подходящее место или <see langword="null"/>.</returns>
    public VisitedPlace? FindBySystemNodeId(string? systemNodeId)
    {
        if (string.IsNullOrWhiteSpace(systemNodeId))
        {
            return null;
        }

        string trimmed = systemNodeId.Trim();
        for (int i = 0; i < _places.Count; i++)
        {
            if (string.Equals(_places[i].SystemNodeId, trimmed, StringComparison.Ordinal))
            {
                return _places[i];
            }
        }

        return null;
    }

    /// <summary>Находит место-Аттрактор по знаковому индексу.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Место или <see langword="null"/>.</returns>
    public VisitedPlace? FindByAttractor(int signedIndex)
    {
        for (int i = 0; i < _places.Count; i++)
        {
            if (_places[i].Kind == VisitedPlaceKind.Attractor && _places[i].AttractorIndex == signedIndex)
            {
                return _places[i];
            }
        }

        return null;
    }

    /// <summary>Задаёт или снимает место «куда вернуться».</summary>
    /// <param name="placeId">Идентификатор места или <see langword="null"/>/пусто для снятия.</param>
    /// <returns><see langword="true"/>, если место найдено и отмечено (или пин снят).</returns>
    public bool SetReturnPin(string? placeId)
    {
        if (string.IsNullOrWhiteSpace(placeId))
        {
            ReturnPinId = string.Empty;
            return true;
        }

        if (Find(placeId) is null)
        {
            return false;
        }

        ReturnPinId = placeId!.Trim();
        return true;
    }

    /// <summary>Ставит/снимает булавку (пин) на месте.</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="pinned">Новое значение.</param>
    /// <returns><see langword="true"/>, если место найдено.</returns>
    public bool SetPinned(string? placeId, bool pinned)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        place.IsPinned = pinned;
        return true;
    }

    /// <summary>Меняет заметку места (до <see cref="PlaceVisitRules.MaxNoteLength"/> символов).</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="note">Текст заметки (может быть пустым).</param>
    /// <returns><see langword="true"/>, если место найдено.</returns>
    public bool SetNote(string? placeId, string? note)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        place.Note = PlaceVisitRules.SanitizeText(note, PlaceVisitRules.MaxNoteLength);
        return true;
    }

    /// <summary>Переименовывает место (до <see cref="PlaceVisitRules.MaxNameLength"/> символов).</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="name">Новое имя (пустое игнорируется).</param>
    /// <returns><see langword="true"/>, если место найдено и имя не пустое.</returns>
    public bool Rename(string? placeId, string? name)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        string cleaned = PlaceVisitRules.SanitizeText(name, PlaceVisitRules.MaxNameLength);
        if (cleaned.Length == 0)
        {
            return false;
        }

        place.Name = cleaned;
        return true;
    }

    /// <summary>Меняет иконку и цвет места.</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="iconKey">Ключ иконки (пустой — по умолчанию для типа).</param>
    /// <param name="colorHex">Цвет <c>#RRGGBB</c> (некорректный — по умолчанию).</param>
    /// <returns><see langword="true"/>, если место найдено.</returns>
    public bool SetStyle(string? placeId, string? iconKey, string? colorHex)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        string icon = PlaceVisitRules.SanitizeText(iconKey, 24);
        place.IconKey = icon.Length == 0 ? PlaceVisitRules.DefaultIconKey(place.Kind) : icon;
        place.ColorHex = PlaceVisitRules.SanitizeColor(colorHex, PlaceVisitRules.DefaultColorHex(place.Kind));
        return true;
    }

    /// <summary>Удаляет место (и снимает «куда вернуться», если это оно).</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <returns><see langword="true"/>, если место было удалено.</returns>
    public bool Delete(string? placeId)
    {
        if (string.IsNullOrEmpty(placeId))
        {
            return false;
        }

        for (int i = 0; i < _places.Count; i++)
        {
            if (string.Equals(_places[i].Id, placeId, StringComparison.Ordinal))
            {
                if (string.Equals(ReturnPinId, placeId, StringComparison.Ordinal))
                {
                    ReturnPinId = string.Empty;
                }

                _places.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    /// <summary>Очищает журнал.</summary>
    public void Clear()
    {
        _places.Clear();
        ReturnPinId = string.Empty;
    }

    /// <summary>Добавляет/обновляет запись «что там есть/осталось».</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="offer">Запись.</param>
    /// <returns><see langword="true"/>, если запись принята.</returns>
    public bool AddOffer(string? placeId, VisitedPlaceOffer? offer)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null || offer is null)
        {
            return false;
        }

        return MergeOffer(place, offer);
    }

    /// <summary>Заменяет содержимое места нормализованным списком записей.</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="offers">Записи.</param>
    /// <returns><see langword="true"/>, если место найдено.</returns>
    public bool SetOffers(string? placeId, IEnumerable<VisitedPlaceOffer>? offers)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        place.Offers.Clear();
        if (offers is not null)
        {
            foreach (VisitedPlaceOffer offer in offers)
            {
                if (place.Offers.Count >= PlaceVisitRules.MaxOffers)
                {
                    break;
                }

                MergeOffer(place, offer);
            }
        }

        return true;
    }

    /// <summary>Отмечает запись выполненной/забранной (<see cref="VisitedPlaceOffer.IsRemaining"/> = false).</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="kind">Вид записи.</param>
    /// <param name="text">Текст записи или <see langword="null"/> — все записи этого вида.</param>
    /// <returns><see langword="true"/>, если что-то изменилось.</returns>
    public bool CompleteOffer(string? placeId, VisitedPlaceOfferKind kind, string? text = null)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        bool changed = false;
        string? cleaned = text is null ? null : PlaceVisitRules.SanitizeText(text, PlaceVisitRules.MaxOfferTextLength);
        for (int i = 0; i < place.Offers.Count; i++)
        {
            VisitedPlaceOffer offer = place.Offers[i];
            if (offer.Kind == kind && (cleaned is null || string.Equals(offer.Text, cleaned, StringComparison.Ordinal)))
            {
                if (offer.IsRemaining)
                {
                    offer.IsRemaining = false;
                    changed = true;
                }
            }
        }

        return changed;
    }

    /// <summary>Удаляет запись из содержимого места.</summary>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="kind">Вид записи.</param>
    /// <param name="text">Текст записи или <see langword="null"/> — все записи вида.</param>
    /// <returns><see langword="true"/>, если что-то удалено.</returns>
    public bool RemoveOffer(string? placeId, VisitedPlaceOfferKind kind, string? text = null)
    {
        VisitedPlace? place = Find(placeId);
        if (place is null)
        {
            return false;
        }

        string? cleaned = text is null ? null : PlaceVisitRules.SanitizeText(text, PlaceVisitRules.MaxOfferTextLength);
        int removed = 0;
        for (int i = place.Offers.Count - 1; i >= 0; i--)
        {
            VisitedPlaceOffer offer = place.Offers[i];
            if (offer.Kind == kind && (cleaned is null || string.Equals(offer.Text, cleaned, StringComparison.Ordinal)))
            {
                place.Offers.RemoveAt(i);
                removed++;
            }
        }

        return removed > 0;
    }

    /// <summary>Выполняет поиск/фильтр/группировку/сортировку по журналу.</summary>
    /// <param name="query">Запрос (или <see langword="null"/> — все места по последнему визиту).</param>
    /// <returns>Результат запроса.</returns>
    public VisitedPlacesResult Query(VisitedPlacesQuery? query = null)
    {
        VisitedPlacesQuery q = query ?? new VisitedPlacesQuery();
        string search = (q.Search ?? string.Empty).Trim();
        var matched = new List<VisitedPlace>();
        for (int i = 0; i < _places.Count; i++)
        {
            VisitedPlace place = _places[i];
            if (q.Kind is { } kind && place.Kind != kind)
            {
                continue;
            }

            if (q.ReturnOnly && !string.Equals(place.Id, ReturnPinId, StringComparison.Ordinal))
            {
                continue;
            }

            if (q.PinnedOnly && !place.IsPinned)
            {
                continue;
            }

            if (q.WithOffersOnly && !place.HasRemainingOffers)
            {
                continue;
            }

            if (search.Length > 0 && !MatchesSearch(place, search))
            {
                continue;
            }

            matched.Add(place);
        }

        int matchedCount = matched.Count;
        matched.Sort((a, b) => Compare(a, b, q.Sort));
        int limit = Math.Clamp(q.MaxResults, 1, PlaceVisitRules.MaxPlaces);
        if (matched.Count > limit)
        {
            matched.RemoveRange(limit, matched.Count - limit);
        }

        IReadOnlyList<VisitedPlace> flat = matched.AsReadOnly();
        var groups = new List<VisitedPlaceGroup>();
        if (q.GroupBy != VisitedPlacesGroupBy.None && matched.Count > 0)
        {
            var map = new Dictionary<string, List<VisitedPlace>>(StringComparer.Ordinal);
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < matched.Count; i++)
            {
                VisitedPlace place = matched[i];
                string key;
                string title;
                if (q.GroupBy == VisitedPlacesGroupBy.Kind)
                {
                    int k = (int)place.Kind;
                    key = "kind:" + k.ToString("00", CultureInfo.InvariantCulture);
                    title = PlaceVisitRules.KindTitle(place.Kind);
                }
                else
                {
                    string region = string.IsNullOrWhiteSpace(place.RegionKey) ? "free" : place.RegionKey;
                    key = "region:" + region;
                    title = region;
                }

                if (!map.TryGetValue(key, out List<VisitedPlace>? list))
                {
                    list = new List<VisitedPlace>();
                    map[key] = list;
                    titles[key] = title;
                }

                list.Add(place);
            }

            var keys = new List<string>(map.Keys);
            keys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
            {
                groups.Add(new VisitedPlaceGroup(keys[i], titles[keys[i]], map[keys[i]].AsReadOnly()));
            }
        }

        string returnLabel = ReturnPlace is { } pinned ? " · возврат: «" + pinned.Name + "»" : string.Empty;
        string summary = "мест: " + _places.Count.ToString(CultureInfo.InvariantCulture)
            + " · найдено: " + matchedCount.ToString(CultureInfo.InvariantCulture)
            + (matchedCount != matched.Count ? " · показано: " + matched.Count.ToString(CultureInfo.InvariantCulture) : string.Empty)
            + returnLabel;
        return new VisitedPlacesResult(flat, groups.AsReadOnly(), _places.Count, matchedCount, summary);
    }

    /// <summary>Строит цель навигации для возврата к месту (по id или для «куда вернуться»).</summary>
    /// <param name="placeId">Идентификатор места; <see langword="null"/> — текущее «куда вернуться».</param>
    /// <returns>Цель навигации или <see langword="null"/>.</returns>
    public NavigationTarget? BuildReturnTarget(string? placeId = null)
    {
        VisitedPlace? place = string.IsNullOrWhiteSpace(placeId) ? ReturnPlace : Find(placeId);
        return place is null ? null : NavigationTarget.FromVisitedPlace(place);
    }

    /// <summary>Вид закладки карты для типа посещённого места.</summary>
    /// <param name="kind">Тип места.</param>
    /// <returns>Вид закладки.</returns>
    public static MapUxBookmarkKind BookmarkKindFor(VisitedPlaceKind kind) => kind switch
    {
        VisitedPlaceKind.Mine or VisitedPlaceKind.Oasis or VisitedPlaceKind.PowerPlace => MapUxBookmarkKind.Resource,
        VisitedPlaceKind.Ruin or VisitedPlaceKind.Poi or VisitedPlaceKind.Attractor or VisitedPlaceKind.Coordinates => MapUxBookmarkKind.Interesting,
        VisitedPlaceKind.Planet => MapUxBookmarkKind.Interesting,
        _ => MapUxBookmarkKind.Note,
    };

    /// <summary>
    /// Связывает место с закладками карты: ставит/обновляет закладку узла системы
    /// (если у места есть узел/индексы системы).
    /// </summary>
    /// <param name="preferences">Настройки карты с закладками.</param>
    /// <param name="placeId">Идентификатор места.</param>
    /// <param name="map">Карта для проверки узла (необязательно).</param>
    /// <returns><see langword="true"/>, если закладка сохранена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public bool SyncBookmark(MapUxPreferences preferences, string? placeId, UniverseMapModel? map = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        VisitedPlace? place = Find(placeId);
        return place is not null && SyncPlaceBookmark(preferences, place, map);
    }

    /// <summary>Связывает место «куда вернуться» с закладкой карты.</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="map">Карта для проверки узла (необязательно).</param>
    /// <returns><see langword="true"/>, если закладка сохранена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public bool SyncReturnBookmark(MapUxPreferences preferences, UniverseMapModel? map = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        return ReturnPlace is { } place && SyncPlaceBookmark(preferences, place, map);
    }

    /// <summary>Снимает закладку карты, связанную с местом (если она есть).</summary>
    /// <param name="preferences">Настройки карты.</param>
    /// <param name="placeId">Идентификатор места.</param>
    /// <returns><see langword="true"/>, если закладка снята.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="preferences"/> равен <see langword="null"/>.</exception>
    public bool RemoveBookmark(MapUxPreferences preferences, string? placeId)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        string? nodeId = ResolveNodeId(Find(placeId));
        return nodeId is not null && MapUxBookmarks.Remove(preferences, nodeId);
    }

    /// <summary>Снимает сохраняемое состояние журнала (глубокая копия).</summary>
    /// <returns>DTO состояния.</returns>
    public VisitedPlacesState ToState()
    {
        var places = new List<VisitedPlace>(_places.Count);
        for (int i = 0; i < _places.Count; i++)
        {
            places.Add(_places[i].Clone());
        }

        return new VisitedPlacesState
        {
            SchemaVersion = VisitedPlacesState.CurrentSchemaVersion,
            WorldSeed = WorldSeed,
            ReturnPinId = ReturnPinId,
            Places = places,
        };
    }

    /// <summary>Загружает состояние журнала (нормализует под мировой сид).</summary>
    /// <param name="state">Состояние или <see langword="null"/> для очистки.</param>
    /// <param name="report">Отчёт нормализации.</param>
    public void LoadState(VisitedPlacesState? state, out VisitedPlacesReport report)
    {
        if (state is null)
        {
            _places.Clear();
            ReturnPinId = string.Empty;
            report = default;
            return;
        }

        VisitedPlacesState normalized = state.Normalize(WorldSeed, out report);
        WorldSeed = normalized.WorldSeed;
        _places.Clear();
        for (int i = 0; i < normalized.Places.Count; i++)
        {
            _places.Add(normalized.Places[i].Clone());
        }

        ReturnPinId = normalized.ReturnPinId ?? string.Empty;
    }

    /// <summary>Сериализует журнал в JSON schema 1 (детерминированно).</summary>
    /// <returns>JSON.</returns>
    public string ToJson() => ToState().ToJson();

    /// <summary>Загружает журнал из JSON (безопасно; при ошибке журнал очищается).</summary>
    /// <param name="json">JSON.</param>
    /// <param name="error">Ошибка или пустая строка.</param>
    /// <returns><see langword="true"/> при успехе.</returns>
    public bool TryLoadJson(string? json, out string error)
    {
        if (!VisitedPlacesState.TryFromJson(json, out VisitedPlacesState? state, out error) || state is null)
        {
            return false;
        }

        LoadState(state, out _);
        return true;
    }

    private static bool SyncPlaceBookmark(MapUxPreferences preferences, VisitedPlace place, UniverseMapModel? map)
    {
        string? nodeId = ResolveNodeId(place);
        if (nodeId is null)
        {
            return false;
        }

        string label = PlaceVisitRules.SanitizeText(place.Name, MapUxPreferences.MaxLabelLength);
        if (label.Length == 0)
        {
            label = PlaceVisitRules.KindTitle(place.Kind);
        }

        return MapUxBookmarks.Set(preferences, nodeId, label, BookmarkKindFor(place.Kind), map);
    }

    private static string? ResolveNodeId(VisitedPlace? place)
    {
        if (place is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(place.SystemNodeId) && UniverseNodeId.TryParse(place.SystemNodeId, out _))
        {
            return place.SystemNodeId;
        }

        if (place.GalaxyIndex >= 0 && place.SystemIndex >= 0 && place.GalaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            return NavigationTarget.SystemNodeId(place.GalaxyIndex, place.SystemIndex);
        }

        return null;
    }

    private static void ApplyVisit(VisitedPlace place, PlaceVisitEvent visit, string name, double time)
    {
        if (place.VisitCount < PlaceVisitRules.MaxVisitCount)
        {
            place.VisitCount++;
        }

        place.FirstVisitGameTime = Math.Min(place.FirstVisitGameTime, time);
        place.LastVisitGameTime = Math.Max(place.LastVisitGameTime, time);
        if (place.VisitHistory.Count == 0 || Math.Abs(place.VisitHistory[^1] - time) > 1e-9)
        {
            place.VisitHistory.Add(time);
            place.VisitHistory.Sort();
            while (place.VisitHistory.Count > PlaceVisitRules.MaxHistory)
            {
                place.VisitHistory.RemoveAt(0);
            }
        }

        if (!string.IsNullOrWhiteSpace(visit.Note))
        {
            string note = PlaceVisitRules.SanitizeText(visit.Note, PlaceVisitRules.MaxNoteLength);
            if (note.Length > 0)
            {
                place.Note = note;
            }
        }

        if (string.IsNullOrWhiteSpace(place.RegionKey))
        {
            place.RegionKey = PlaceVisitRules.DefaultRegionKey(visit);
        }

        if (string.IsNullOrWhiteSpace(place.AnchorKey) && !string.IsNullOrWhiteSpace(visit.AnchorKey))
        {
            place.AnchorKey = PlaceVisitRules.SanitizeText(visit.AnchorKey, 160);
        }

        MergeOffers(place, visit.Offers);
    }

    private static void MergeOffers(VisitedPlace place, IReadOnlyList<VisitedPlaceOffer>? offers)
    {
        if (offers is null)
        {
            return;
        }

        for (int i = 0; i < offers.Count; i++)
        {
            if (place.Offers.Count >= PlaceVisitRules.MaxOffers && !HasOffer(place, offers[i]))
            {
                break;
            }

            MergeOffer(place, offers[i]);
        }
    }

    private static bool HasOffer(VisitedPlace place, VisitedPlaceOffer? raw)
    {
        if (raw is null)
        {
            return false;
        }

        string text = PlaceVisitRules.SanitizeText(raw.Text, PlaceVisitRules.MaxOfferTextLength);
        for (int i = 0; i < place.Offers.Count; i++)
        {
            if (place.Offers[i].Kind == raw.Kind && string.Equals(place.Offers[i].Text, text, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MergeOffer(VisitedPlace place, VisitedPlaceOffer? raw)
    {
        if (raw is null || !Enum.IsDefined(typeof(VisitedPlaceOfferKind), raw.Kind))
        {
            return false;
        }

        string text = PlaceVisitRules.SanitizeText(raw.Text, PlaceVisitRules.MaxOfferTextLength);
        if (text.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < place.Offers.Count; i++)
        {
            VisitedPlaceOffer existing = place.Offers[i];
            if (existing.Kind == raw.Kind && string.Equals(existing.Text, text, StringComparison.Ordinal))
            {
                existing.IsRemaining = raw.IsRemaining;
                return true;
            }
        }

        if (place.Offers.Count >= PlaceVisitRules.MaxOffers)
        {
            return false;
        }

        place.Offers.Add(new VisitedPlaceOffer
        {
            Kind = raw.Kind,
            Text = text,
            IsRemaining = raw.IsRemaining,
        });
        return true;
    }

    private int FindEvictionCandidate()
    {
        int best = -1;
        for (int i = 0; i < _places.Count; i++)
        {
            VisitedPlace place = _places[i];
            if (place.IsPinned || string.Equals(place.Id, ReturnPinId, StringComparison.Ordinal))
            {
                continue;
            }

            if (best < 0)
            {
                best = i;
                continue;
            }

            VisitedPlace current = _places[best];
            if (place.LastVisitGameTime < current.LastVisitGameTime
                || (place.LastVisitGameTime == current.LastVisitGameTime
                    && string.CompareOrdinal(place.Id, current.Id) < 0))
            {
                best = i;
            }
        }

        return best;
    }

    private static bool MatchesSearch(VisitedPlace place, string search)
    {
        string haystack = place.Name + "\n" + place.Note + "\n" + place.RegionKey + "\n"
            + PlaceVisitRules.KindTitle(place.Kind) + "\n" + place.Id;
        for (int i = 0; i < place.Offers.Count; i++)
        {
            haystack += "\n" + PlaceVisitRules.OfferKindTitle(place.Offers[i].Kind) + " " + place.Offers[i].Text;
        }

        string[] tokens = search.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < tokens.Length; i++)
        {
            if (haystack.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static int Compare(VisitedPlace a, VisitedPlace b, VisitedPlacesSort sort)
    {
        switch (sort)
        {
            case VisitedPlacesSort.VisitCountDesc:
            {
                int byCount = b.VisitCount.CompareTo(a.VisitCount);
                if (byCount != 0)
                {
                    return byCount;
                }

                int byTime = b.LastVisitGameTime.CompareTo(a.LastVisitGameTime);
                return byTime != 0 ? byTime : string.CompareOrdinal(a.Id, b.Id);
            }
            case VisitedPlacesSort.NameAsc:
            {
                int byName = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : string.CompareOrdinal(a.Id, b.Id);
            }
            case VisitedPlacesSort.KindAsc:
            {
                int byKind = ((int)a.Kind).CompareTo((int)b.Kind);
                if (byKind != 0)
                {
                    return byKind;
                }

                int byName = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : string.CompareOrdinal(a.Id, b.Id);
            }
            default:
            {
                int byTime = b.LastVisitGameTime.CompareTo(a.LastVisitGameTime);
                return byTime != 0 ? byTime : string.CompareOrdinal(a.Id, b.Id);
            }
        }
    }
}
