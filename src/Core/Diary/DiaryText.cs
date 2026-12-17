using System;
using System.Globalization;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Русские подписи и форматирование для дневника: тона, типы событий, важность, настроение,
/// статусы и игровые даты.
/// </summary>
/// <remarks>
/// Все числа и даты форматируются в <see cref="CultureInfo.InvariantCulture"/>: HUD, тесты и
/// сохранения показывают одинаковый текст независимо от языка системы. Методы чистые и не
/// зависят от движка.
/// </remarks>
public static class DiaryText
{
    /// <summary>Секунд в игровых сутках.</summary>
    public const long SecondsPerDay = 86_400L;

    /// <summary>Название тона для меню и панели дневника.</summary>
    /// <param name="tone">Тон.</param>
    public static string ToneLabel(DiaryTone tone) => tone switch
    {
        DiaryTone.DryLog => "Сухой бортовой журнал",
        DiaryTone.TiredPilot => "Дневник уставшего пилота",
        DiaryTone.Tabloid => "Жёлтая газета",
        DiaryTone.Propaganda => "Пропаганда",
        DiaryTone.Architect => "Дневник Архитектора",
        DiaryTone.Pirate => "Пиратский базар",
        _ => "Дневник",
    };

    /// <summary>Короткая подпись тона для чипов HUD.</summary>
    /// <param name="tone">Тон.</param>
    public static string ToneShortLabel(DiaryTone tone) => tone switch
    {
        DiaryTone.DryLog => "ЖУРНАЛ",
        DiaryTone.TiredPilot => "ПИЛОТ",
        DiaryTone.Tabloid => "ГАЗЕТА",
        DiaryTone.Propaganda => "ПРОПАГАНДА",
        DiaryTone.Architect => "АРХИТЕКТОР",
        DiaryTone.Pirate => "ПИРАТ",
        _ => "ДНЕВНИК",
    };

    /// <summary>Название типа события.</summary>
    /// <param name="kind">Тип события.</param>
    public static string EventKindLabel(DiaryEventKind kind) => kind switch
    {
        DiaryEventKind.Meeting => "знакомство",
        DiaryEventKind.AllyDeath => "гибель союзника",
        DiaryEventKind.PetDeath => "гибель питомца",
        DiaryEventKind.CrewDeath => "гибель члена экипажа",
        DiaryEventKind.RareFind => "редкая находка",
        DiaryEventKind.Artifact => "артефакт",
        DiaryEventKind.Danger => "опасность",
        DiaryEventKind.Rescue => "чудесное спасение",
        DiaryEventKind.ContractSigned => "контракт",
        DiaryEventKind.ContractFailed => "провал контракта",
        DiaryEventKind.WarDeclared => "война",
        DiaryEventKind.PeaceSigned => "мир",
        DiaryEventKind.Alliance => "союз",
        DiaryEventKind.Betrayal => "предательство",
        DiaryEventKind.Achievement => "достижение",
        DiaryEventKind.SecretSystem => "секретная система",
        DiaryEventKind.FunnyIncident => "забавный случай",
        DiaryEventKind.ShipPurchase => "покупка корабля",
        DiaryEventKind.ShipLoss => "потеря корабля",
        DiaryEventKind.PersonalRecord => "личный рекорд",
        DiaryEventKind.CoopEvent => "кооператив",
        DiaryEventKind.Trade => "торговая сделка",
        DiaryEventKind.Discovery => "открытие",
        DiaryEventKind.Anomaly => "аномалия",
        _ => "событие",
    };

    /// <summary>Название важности.</summary>
    /// <param name="importance">Важность.</param>
    public static string ImportanceLabel(DiaryImportance importance) => importance switch
    {
        DiaryImportance.Trivial => "мелочь",
        DiaryImportance.Minor => "заметка",
        DiaryImportance.Notable => "важное",
        DiaryImportance.Major => "крупное",
        DiaryImportance.Historic => "история",
        _ => "запись",
    };

    /// <summary>Название настроения.</summary>
    /// <param name="mood">Настроение.</param>
    public static string MoodLabel(DiaryMood mood) => mood switch
    {
        DiaryMood.Neutral => "ровно",
        DiaryMood.Amused => "весело",
        DiaryMood.Tense => "напряжённо",
        DiaryMood.Grim => "мрачно",
        DiaryMood.Awe => "благоговейно",
        DiaryMood.Grateful => "с благодарностью",
        DiaryMood.Proud => "с гордостью",
        DiaryMood.Embarrassed => "неловко",
        _ => "ровно",
    };

    /// <summary>Название источника события.</summary>
    /// <param name="source">Источник.</param>
    public static string SourceLabel(DiaryEventSource source) => source switch
    {
        DiaryEventSource.World => "мир",
        DiaryEventSource.CosmicEvent => "космическое событие",
        DiaryEventSource.Npc => "NPC",
        DiaryEventSource.Rewards => "достижения",
        DiaryEventSource.Companion => "питомцы",
        DiaryEventSource.Contract => "контракты",
        DiaryEventSource.Trade => "торговля",
        DiaryEventSource.Coop => "кооператив",
        DiaryEventSource.Combat => "бой",
        DiaryEventSource.Exploration => "исследование",
        DiaryEventSource.System => "система",
        DiaryEventSource.Manual => "игрок",
        _ => "событие",
    };

    /// <summary>Название «болтливости».</summary>
    /// <param name="verbosity">Болтливость.</param>
    public static string VerbosityLabel(DiaryVerbosity verbosity) => verbosity switch
    {
        DiaryVerbosity.Quiet => "молчаливый",
        DiaryVerbosity.Normal => "обычный",
        DiaryVerbosity.Gossipy => "болтливый",
        _ => "обычный",
    };

    /// <summary>Название вида связи записи.</summary>
    /// <param name="kind">Вид связи.</param>
    public static string LinkKindLabel(DiaryLinkKind kind) => kind switch
    {
        DiaryLinkKind.Chat => "чат",
        DiaryLinkKind.Media => "СМИ",
        DiaryLinkKind.Achievement => "достижение",
        DiaryLinkKind.Screenshot => "скриншот",
        DiaryLinkKind.Recording => "запись",
        _ => "связь",
    };

    /// <summary>Название цвета заметки.</summary>
    /// <param name="color">Цвет.</param>
    public static string ColorLabel(DiaryNoteColor color) => DiaryNotePalette.Label(color);

    /// <summary>Название группировки поиска.</summary>
    /// <param name="groupBy">Группировка.</param>
    public static string GroupLabel(DiaryGroupBy groupBy) => groupBy switch
    {
        DiaryGroupBy.Chapter => "по главам",
        DiaryGroupBy.Day => "по дням",
        DiaryGroupBy.Place => "по местам",
        DiaryGroupBy.Importance => "по важности",
        DiaryGroupBy.Kind => "по типу",
        DiaryGroupBy.Tone => "по тону",
        DiaryGroupBy.Tag => "по тегам",
        _ => "без групп",
    };

    /// <summary>Название сущности автозаписи.</summary>
    /// <param name="kind">Тип сущности.</param>
    public static string EntityKindLabel(DiaryEntityKind kind) => DiaryHookCatalog.Label(kind);

    /// <summary>Пояснение итога автозаписи для отладки и панели.</summary>
    /// <param name="status">Итог.</param>
    public static string WriteStatusLabel(DiaryWriteStatus status) => status switch
    {
        DiaryWriteStatus.Written => "записано",
        DiaryWriteStatus.Disabled => "дневник отключён",
        DiaryWriteStatus.Duplicate => "уже записано",
        DiaryWriteStatus.Cooldown => "кулдаун",
        DiaryWriteStatus.RateLimited => "лимит записей",
        DiaryWriteStatus.NotInteresting => "скучно",
        DiaryWriteStatus.Invalid => "некорректно",
        _ => "неизвестно",
    };

    /// <summary>Пояснение статуса загрузки.</summary>
    /// <param name="status">Статус.</param>
    public static string LoadStatusLabel(DiaryLoadStatus status) => status switch
    {
        DiaryLoadStatus.Ok => "загружено",
        DiaryLoadStatus.Repaired => "загружено с исправлениями",
        DiaryLoadStatus.Empty => "пусто",
        DiaryLoadStatus.Corrupt => "повреждено",
        _ => "неизвестно",
    };

    /// <summary>Дата игрового времени: «День 12, 14:05».</summary>
    /// <param name="second">Игровые секунды (отрицательные приводятся к нулю).</param>
    public static string FormatDate(long second)
    {
        long safe = Math.Max(0L, second);
        long day = safe / SecondsPerDay;
        long rest = safe % SecondsPerDay;
        long hours = rest / 3_600L;
        long minutes = rest % 3_600L / 60L;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"День {day}, {hours:00}:{minutes:00}");
    }

    /// <summary>Короткая дата игрового времени: «Д12 14:05».</summary>
    /// <param name="second">Игровые секунды (отрицательные приводятся к нулю).</param>
    public static string FormatDateShort(long second)
    {
        long safe = Math.Max(0L, second);
        long day = safe / SecondsPerDay;
        long rest = safe % SecondsPerDay;
        long hours = rest / 3_600L;
        long minutes = rest % 3_600L / 60L;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Д{day} {hours:00}:{minutes:00}");
    }

    /// <summary>Строка «дата · место» для подзаголовка записи.</summary>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="place">Место.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="place"/> равен <see langword="null"/>.</exception>
    public static string FormatStamp(long second, DiaryPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return FormatDate(second) + " · " + place.FormatShort();
    }
}