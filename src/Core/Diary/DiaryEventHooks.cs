using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>Тип сущности мира, к которой привязывается автозапись дневника.</summary>
public enum DiaryEntityKind
{
    /// <summary>Друг или знакомый NPC.</summary>
    Friend = 0,

    /// <summary>Планета.</summary>
    Planet = 1,

    /// <summary>Контракт или задание.</summary>
    Contract = 2,

    /// <summary>Посещение места/системы.</summary>
    Visit = 3,

    /// <summary>Достижение или значок.</summary>
    Achievement = 4,

    /// <summary>Кооперативное событие.</summary>
    Coop = 5,

    /// <summary>Спутник или питомец.</summary>
    Companion = 6,
}

/// <summary>Каталог префиксов и подписей сущностей дневника.</summary>
public static class DiaryHookCatalog
{
    /// <summary>Префикс ключа источника для сущности.</summary>
    /// <param name="kind">Тип сущности.</param>
    public static string Prefix(DiaryEntityKind kind) => kind switch
    {
        DiaryEntityKind.Friend => "friend",
        DiaryEntityKind.Planet => "planet",
        DiaryEntityKind.Contract => "contract",
        DiaryEntityKind.Visit => "visit",
        DiaryEntityKind.Achievement => "achievement",
        DiaryEntityKind.Coop => "coop",
        DiaryEntityKind.Companion => "companion",
        _ => "world",
    };

    /// <summary>Тег, которым помечаются записи сущности.</summary>
    /// <param name="kind">Тип сущности.</param>
    public static string Tag(DiaryEntityKind kind) => kind switch
    {
        DiaryEntityKind.Friend => "друг",
        DiaryEntityKind.Planet => "планета",
        DiaryEntityKind.Contract => "контракт",
        DiaryEntityKind.Visit => "визит",
        DiaryEntityKind.Achievement => "достижение",
        DiaryEntityKind.Coop => "кооператив",
        DiaryEntityKind.Companion => "спутник",
        _ => "событие",
    };

    /// <summary>Источник события по умолчанию для сущности.</summary>
    /// <param name="kind">Тип сущности.</param>
    public static DiaryEventSource Source(DiaryEntityKind kind) => kind switch
    {
        DiaryEntityKind.Friend => DiaryEventSource.Npc,
        DiaryEntityKind.Planet => DiaryEventSource.Exploration,
        DiaryEntityKind.Contract => DiaryEventSource.Contract,
        DiaryEntityKind.Visit => DiaryEventSource.Exploration,
        DiaryEntityKind.Achievement => DiaryEventSource.Rewards,
        DiaryEntityKind.Coop => DiaryEventSource.Coop,
        DiaryEntityKind.Companion => DiaryEventSource.Companion,
        _ => DiaryEventSource.World,
    };

    /// <summary>Название сущности для карточки/фильтра.</summary>
    /// <param name="kind">Тип сущности.</param>
    public static string Label(DiaryEntityKind kind) => kind switch
    {
        DiaryEntityKind.Friend => "друг",
        DiaryEntityKind.Planet => "планета",
        DiaryEntityKind.Contract => "контракт",
        DiaryEntityKind.Visit => "посещение",
        DiaryEntityKind.Achievement => "достижение",
        DiaryEntityKind.Coop => "кооператив",
        DiaryEntityKind.Companion => "спутник",
        _ => "событие",
    };

    /// <summary>Строит детерминированный ключ источника вида <c>prefix:id</c> или <c>prefix:id:action</c>.</summary>
    /// <param name="kind">Тип сущности.</param>
    /// <param name="entityId">Идентификатор сущности.</param>
    /// <param name="action">Действие (необязательно).</param>
    public static string SourceKey(DiaryEntityKind kind, string? entityId, string? action = null)
    {
        string id = CleanId(entityId);
        string key = Prefix(kind) + ":" + id;
        if (!string.IsNullOrWhiteSpace(action))
        {
            key += ":" + CleanId(action);
        }

        return key;
    }

    /// <summary>Очищает идентификатор сущности до безопасного ключа (буквы, цифры, точка, дефис, подчёркивание).</summary>
    /// <param name="entityId">Исходный идентификатор.</param>
    public static string CleanId(string? entityId)
    {
        if (string.IsNullOrWhiteSpace(entityId))
        {
            return "unknown";
        }

        string sanitized = DiarySafety.Sanitize(entityId, 48);
        var buffer = new char[sanitized.Length];
        int length = 0;
        for (int i = 0; i < sanitized.Length; i++)
        {
            char c = sanitized[i];
            if (char.IsLetterOrDigit(c) || c is '.' or '-' or '_')
            {
                buffer[length++] = c;
            }
            else if (c == ' ' || c == ':')
            {
                buffer[length++] = '_';
            }
        }

        return length == 0 ? "unknown" : new string(buffer, 0, length);
    }
}

/// <summary>
/// Типизированные хуки автозаписи: друзья, планеты, контракты, посещения, достижения,
/// кооператив и спутники.
/// </summary>
/// <remarks>
/// <para>
/// Хуки не создают записей напрямую: каждый собирает <see cref="DiaryEvent"/> с источником,
/// ключом сущности, тегами и участниками и передаёт его в <see cref="DiaryState.RecordEvent"/>.
/// Поэтому дедуп по отпечатку, кулдауны по типу события, лимит в час, оценка интересности на
/// марковской цепи и выбор тона работают единообразно для всех источников.
/// </para>
/// <para>
/// Ключ источника (<c>friend:42</c>, <c>achievement:first_blood</c> и т.п.) одновременно
/// служит связью записи с сущностью: <see cref="FindEntityEntries"/> находит все записи
/// сущности без отдельного индекса. Всё детерминировано от мирового сида и игрового времени.
/// </para>
/// </remarks>
public sealed class DiaryEventHooks
{
    /// <summary>Создаёт хуки для дневника.</summary>
    /// <param name="state">Дневник.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public DiaryEventHooks(DiaryState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
    }

    /// <summary>Дневник, в который пишут хуки.</summary>
    public DiaryState State { get; }

    /// <summary>Записывает событие знакомства с другом.</summary>
    /// <param name="friendId">Идентификатор друга.</param>
    /// <param name="name">Имя друга.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="note">Тема события (необязательно).</param>
    public DiaryWriteResult FriendMet(
        string friendId,
        string name,
        long gameSecond,
        DiaryPlace? place = null,
        string? note = null)
        => RecordEntity(DiaryEntityKind.Friend, friendId, "met", DiaryEventKind.Meeting, gameSecond, place, new[] { name }, note ?? ("знакомство с " + SafeName(name)), 0L, DiaryEventOutcome.Good);

    /// <summary>Записывает предательство друга.</summary>
    /// <param name="friendId">Идентификатор друга.</param>
    /// <param name="name">Имя друга.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="note">Тема события (необязательно).</param>
    public DiaryWriteResult FriendBetrayed(
        string friendId,
        string name,
        long gameSecond,
        DiaryPlace? place = null,
        string? note = null)
        => RecordEntity(DiaryEntityKind.Friend, friendId, "betrayal", DiaryEventKind.Betrayal, gameSecond, place, new[] { name }, note ?? ("предательство: " + SafeName(name)), 0L, DiaryEventOutcome.Bad, dangerLevel: 3);

    /// <summary>Записывает посещение планеты.</summary>
    /// <param name="planetKey">Ключ планеты.</param>
    /// <param name="planetName">Название планеты.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место события.</param>
    /// <param name="secret">Секретная планета/система.</param>
    /// <param name="firstVisit">Первое посещение (false — повторный визит).</param>
    /// <param name="note">Тема события (необязательно).</param>
    public DiaryWriteResult PlanetVisited(
        string planetKey,
        string planetName,
        long gameSecond,
        DiaryPlace place,
        bool secret = false,
        bool firstVisit = true,
        string? note = null)
    {
        DiaryEventKind kind = secret ? DiaryEventKind.SecretSystem : DiaryEventKind.Discovery;
        string subject = note ?? (secret
            ? "секретная планета " + SafeName(planetName)
            : firstVisit ? "первое посещение планеты " + SafeName(planetName) : "посещение планеты " + SafeName(planetName));
        string action = secret ? "secret" : firstVisit ? "first" : "visit";
        return RecordEntity(
            DiaryEntityKind.Planet,
            planetKey,
            action,
            kind,
            gameSecond,
            place,
            new[] { planetName },
            subject,
            0L,
            DiaryEventOutcome.Good,
            itemName: planetName,
            extraTags: secret ? new[] { "секрет" } : null);
    }

    /// <summary>Записывает посещение системы/места (визит).</summary>
    /// <param name="visitId">Идентификатор визита.</param>
    /// <param name="placeName">Название места.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место события.</param>
    /// <param name="secret">Секретное место.</param>
    /// <param name="note">Тема события (необязательно).</param>
    public DiaryWriteResult VisitLogged(
        string visitId,
        string placeName,
        long gameSecond,
        DiaryPlace place,
        bool secret = false,
        string? note = null)
    {
        DiaryEventKind kind = secret ? DiaryEventKind.SecretSystem : DiaryEventKind.Discovery;
        string subject = note ?? (secret ? "секретное место " + SafeName(placeName) : "посещение " + SafeName(placeName));
        return RecordEntity(
            DiaryEntityKind.Visit,
            visitId,
            secret ? "secret" : "visit",
            kind,
            gameSecond,
            place,
            new[] { placeName },
            subject,
            0L,
            DiaryEventOutcome.Neutral,
            extraTags: secret ? new[] { "секрет" } : null);
    }

    /// <summary>Записывает заключение контракта.</summary>
    /// <param name="contractId">Идентификатор контракта.</param>
    /// <param name="title">Название контракта.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="reward">Награда/сумма или 0.</param>
    /// <param name="employer">Заказчик (необязательно).</param>
    public DiaryWriteResult ContractSigned(
        string contractId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        long reward = 0L,
        string? employer = null)
        => RecordEntity(
            DiaryEntityKind.Contract,
            contractId,
            "signed",
            DiaryEventKind.ContractSigned,
            gameSecond,
            place,
            string.IsNullOrWhiteSpace(employer) ? null : new[] { employer },
            "контракт: " + SafeName(title),
            reward,
            DiaryEventOutcome.Neutral);

    /// <summary>Записывает успешное выполнение контракта.</summary>
    /// <param name="contractId">Идентификатор контракта.</param>
    /// <param name="title">Название контракта.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="reward">Награда/сумма или 0.</param>
    /// <param name="employer">Заказчик (необязательно).</param>
    public DiaryWriteResult ContractCompleted(
        string contractId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        long reward = 0L,
        string? employer = null)
        => RecordEntity(
            DiaryEntityKind.Contract,
            contractId,
            "done",
            DiaryEventKind.ContractSigned,
            gameSecond,
            place,
            string.IsNullOrWhiteSpace(employer) ? null : new[] { employer },
            "выполненный контракт: " + SafeName(title),
            reward,
            DiaryEventOutcome.Good,
            importance: DiaryImportance.Notable);

    /// <summary>Записывает провал или просрочку контракта.</summary>
    /// <param name="contractId">Идентификатор контракта.</param>
    /// <param name="title">Название контракта.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="penalty">Штраф или 0.</param>
    /// <param name="employer">Заказчик (необязательно).</param>
    public DiaryWriteResult ContractFailed(
        string contractId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        long penalty = 0L,
        string? employer = null)
        => RecordEntity(
            DiaryEntityKind.Contract,
            contractId,
            "failed",
            DiaryEventKind.ContractFailed,
            gameSecond,
            place,
            string.IsNullOrWhiteSpace(employer) ? null : new[] { employer },
            "проваленный контракт: " + SafeName(title),
            penalty,
            DiaryEventOutcome.Bad,
            dangerLevel: 1);

    /// <summary>Записывает разблокированное достижение и связывает запись с его идентификатором.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <param name="title">Название достижения.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="importance">Важность (по умолчанию <see cref="DiaryImportance.Notable"/>).</param>
    public DiaryWriteResult AchievementUnlocked(
        string achievementId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        DiaryImportance importance = DiaryImportance.Notable)
    {
        DiaryWriteResult result = RecordEntity(
            DiaryEntityKind.Achievement,
            achievementId,
            null,
            DiaryEventKind.Achievement,
            gameSecond,
            place,
            null,
            SafeName(title),
            0L,
            DiaryEventOutcome.Good,
            importance: importance);
        if (result.Written && result.Entry is { } entry)
        {
            DiaryLinks.Link(State, entry.Id, DiaryLinkKind.Achievement, achievementId, out DiaryEntry? linked);
            return new DiaryWriteResult(result.Status, linked ?? entry, result.Interest, result.Fingerprint);
        }

        return result;
    }

    /// <summary>Записывает кооперативное событие.</summary>
    /// <param name="eventId">Идентификатор события.</param>
    /// <param name="summary">Краткое описание события.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="participants">Участники-игроки (необязательно).</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="outcome">Итог события.</param>
    public DiaryWriteResult CoopEvent(
        string eventId,
        string summary,
        long gameSecond,
        IEnumerable<string>? participants = null,
        DiaryPlace? place = null,
        DiaryEventOutcome outcome = DiaryEventOutcome.Good)
        => RecordEntity(
            DiaryEntityKind.Coop,
            eventId,
            null,
            DiaryEventKind.CoopEvent,
            gameSecond,
            place,
            participants,
            summary,
            0L,
            outcome);

    /// <summary>Записывает присоединение спутника или питомца.</summary>
    /// <param name="companionId">Идентификатор спутника.</param>
    /// <param name="name">Имя спутника.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="isPet">Питомец (иначе член экипажа/союзник).</param>
    public DiaryWriteResult CompanionJoined(
        string companionId,
        string name,
        long gameSecond,
        DiaryPlace? place = null,
        bool isPet = true)
        => RecordEntity(
            DiaryEntityKind.Companion,
            companionId,
            "joined",
            DiaryEventKind.Meeting,
            gameSecond,
            place,
            new[] { name },
            (isPet ? "новый питомец: " : "новый спутник: ") + SafeName(name),
            0L,
            DiaryEventOutcome.Good,
            extraTags: isPet ? new[] { "питомец" } : null);

    /// <summary>Записывает гибель спутника или питомца.</summary>
    /// <param name="companionId">Идентификатор спутника.</param>
    /// <param name="name">Имя спутника.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="isPet">Питомец (иначе союзник).</param>
    /// <param name="dangerLevel">Опасность 0…5.</param>
    public DiaryWriteResult CompanionDied(
        string companionId,
        string name,
        long gameSecond,
        DiaryPlace? place = null,
        bool isPet = true,
        int dangerLevel = 0)
        => RecordEntity(
            DiaryEntityKind.Companion,
            companionId,
            "death",
            isPet ? DiaryEventKind.PetDeath : DiaryEventKind.AllyDeath,
            gameSecond,
            place,
            new[] { name },
            (isPet ? "гибель питомца: " : "гибель союзника: ") + SafeName(name),
            0L,
            DiaryEventOutcome.Bad,
            dangerLevel: dangerLevel,
            importance: DiaryImportance.Major,
            extraTags: isPet ? new[] { "питомец" } : null);

    /// <summary>Записывает произвольное событие спутника.</summary>
    /// <param name="companionId">Идентификатор спутника.</param>
    /// <param name="name">Имя спутника.</param>
    /// <param name="kind">Тип события.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="action">Действие для ключа источника (необязательно).</param>
    /// <param name="subject">Тема события (необязательно).</param>
    public DiaryWriteResult CompanionEvent(
        string companionId,
        string name,
        DiaryEventKind kind,
        long gameSecond,
        DiaryPlace? place = null,
        string? action = null,
        string? subject = null)
        => RecordEntity(
            DiaryEntityKind.Companion,
            companionId,
            action ?? kind.ToString(),
            kind,
            gameSecond,
            place,
            new[] { name },
            subject ?? ("событие спутника: " + SafeName(name)),
            0L,
            DiaryEventOutcome.Neutral);

    /// <summary>Передаёт готовое событие в штатный конвейер автозаписи.</summary>
    /// <param name="evt">Событие мира.</param>
    public DiaryWriteResult Record(DiaryEvent evt) => State.RecordEvent(evt);

    /// <summary>Находит записи, связанные с сущностью по ключу источника.</summary>
    /// <param name="store">Хранилище дневника.</param>
    /// <param name="kind">Тип сущности.</param>
    /// <param name="entityId">Идентификатор сущности.</param>
    /// <returns>Записи в порядке добавления (старые → новые).</returns>
    public static IReadOnlyList<DiaryEntry> FindEntityEntries(DiaryStore store, DiaryEntityKind kind, string entityId)
    {
        ArgumentNullException.ThrowIfNull(store);
        string prefix = DiaryHookCatalog.Prefix(kind) + ":" + DiaryHookCatalog.CleanId(entityId);
        IReadOnlyList<DiaryEntry> entries = store.CaptureEntries();
        var result = new List<DiaryEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            DiaryEntry entry = entries[i];
            bool match = entry.SourceNote.StartsWith(prefix, StringComparison.Ordinal)
                && (entry.SourceNote.Length == prefix.Length || entry.SourceNote[prefix.Length] == ':');
            if (!match && kind == DiaryEntityKind.Achievement)
            {
                match = string.Equals(entry.AchievementId, entityId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.AchievementId, DiaryHookCatalog.CleanId(entityId), StringComparison.OrdinalIgnoreCase);
            }

            if (match)
            {
                result.Add(entry);
            }
        }

        return result.Count == 0 ? Array.Empty<DiaryEntry>() : result.ToArray();
    }

    private DiaryWriteResult RecordEntity(
        DiaryEntityKind entityKind,
        string entityId,
        string? action,
        DiaryEventKind kind,
        long gameSecond,
        DiaryPlace? place,
        IEnumerable<string>? participants,
        string subject,
        long numberA,
        DiaryEventOutcome outcome,
        int dangerLevel = 0,
        DiaryImportance? importance = null,
        string? itemName = null,
        IEnumerable<string>? extraTags = null,
        ulong sourceEventId = 0UL)
    {
        string sourceKey = DiaryHookCatalog.SourceKey(entityKind, entityId, action);
        var tags = new List<string>(3) { DiaryHookCatalog.Tag(entityKind) };
        if (extraTags != null)
        {
            foreach (string tag in extraTags)
            {
                tags.Add(tag);
            }
        }

        int score = importance.HasValue ? DiaryEntry.ImportanceToScore(importance.Value) : -1;
        DiaryEvent evt = DiaryEvent.Create(
            kind,
            gameSecond,
            place,
            subject,
            DiaryHookCatalog.Source(entityKind),
            dangerLevel,
            outcome,
            importance,
            score,
            participants,
            tags,
            sourceKey,
            sourceEventId,
            numberA,
            0L,
            itemName);
        return State.RecordEvent(evt);
    }

    private static string SafeName(string? name)
    {
        string cleaned = DiarySafety.Sanitize(name, DiaryEntry.MaxParticipantLength);
        return cleaned.Length == 0 ? "неизвестный" : cleaned;
    }
}
