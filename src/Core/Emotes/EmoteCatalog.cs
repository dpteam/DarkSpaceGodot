using System;

namespace DarkSpace.Core.Emotes;

/// <summary>Вид процедурной анимации эмоции (ключ для 3D-позы/оверлея).</summary>
public enum EmoteAnimationKind
{
    Wave,
    Bow,
    Dance,
    Salute,
    Pray,
    Laugh,
    Point,
    Facepalm,
}

/// <summary>
/// Описание эмоции из колеса эмоций: стабильный id, подписи, цвет для PS1-колеса,
/// длительность анимации и реплика для чата/баннера.
/// </summary>
/// <param name="Index">Позиция на колесе (0 — верх, далее по часовой стрелке).</param>
/// <param name="Id">Стабильный строковый id (не зависит от локали).</param>
/// <param name="Title">Короткое название эмоции для колеса и баннера.</param>
/// <param name="ShortLabel">Подпись в секторе колеса (до 8 символов).</param>
/// <param name="Description">Пояснение для центра колеса/баннера.</param>
/// <param name="ChatAction">Реплика-действие для чата/лога («приветствует экипаж»).</param>
/// <param name="Kind">Вид анимации.</param>
/// <param name="DurationSeconds">Длительность анимации в секундах.</param>
/// <param name="Rgb">Цвет сектора в формате 0xRRGGBB.</param>
public sealed record EmoteDefinition(
    int Index,
    string Id,
    string Title,
    string ShortLabel,
    string Description,
    string ChatAction,
    EmoteAnimationKind Kind,
    double DurationSeconds,
    uint Rgb);

/// <summary>Детерминированный каталог эмоций колеса (8 секторов, порядок фиксирован).</summary>
public static class EmoteCatalog
{
    /// <summary>Все эмоции колеса в порядке секторов (сверху по часовой стрелке).</summary>
    public static readonly EmoteDefinition[] Items =
    {
        new(0, "wave", "Привет", "ПРИВЕТ", "Машет рукой экипажу и Архитектору", "приветствует экипаж и машет рукой", EmoteAnimationKind.Wave, 2.4, 0x46E0FF),
        new(1, "bow", "Поклон", "ПОКЛОН", "Отвешивает почтительный поклон", "отвешивает почтительный поклон", EmoteAnimationKind.Bow, 2.0, 0x7CE05A),
        new(2, "dance", "Танец", "ТАНЕЦ", "Пускается в пляс колобка", "пускается в пляс — колобок доволен", EmoteAnimationKind.Dance, 3.8, 0xFFC83C),
        new(3, "salute", "Честь", "ЧЕСТЬ", "Отдаёт честь по уставу смены", "отдаёт честь: «Смена принята, Архитектор!»", EmoteAnimationKind.Salute, 2.4, 0x66B8FF),
        new(4, "pray", "Молитва", "МОЛИТВА", "Осеняет себя знамением Вселенского Православия", "творит краткую молитву Вселенскому Православию", EmoteAnimationKind.Pray, 2.8, 0xB48CFF),
        new(5, "laugh", "Смех", "СМЕХ", "Заливается над шуткой бармена", "заливается смехом над байками бармена", EmoteAnimationKind.Laugh, 2.4, 0xFF9A3C),
        new(6, "point", "Указать", "УКАЗ", "Тычет пальцем в сторону цели", "тычет пальцем в сторону цели — «вон туда!»", EmoteAnimationKind.Point, 2.2, 0xFF6E8A),
        new(7, "facepalm", "Фейспалм", "ФЕЙСП", "Хватается за голову от логики смены", "бьёт себя по лбу: «Ну конечно, опять не тот товар…»", EmoteAnimationKind.Facepalm, 2.6, 0xB0B8C8),
    };

    /// <summary>Количество эмоций на колесе.</summary>
    public static int Count => Items.Length;

    /// <summary>Возвращает эмоцию по индексу сектора (с нормализацией по кругу) или <see langword="null"/>.</summary>
    public static EmoteDefinition? Get(int index)
    {
        if (Items.Length == 0)
        {
            return null;
        }

        int normalized = ((index % Items.Length) + Items.Length) % Items.Length;
        return Items[normalized];
    }

    /// <summary>Нормализует индекс сектора в диапазон [0, Count).</summary>
    public static int NormalizeIndex(int index)
    {
        if (Items.Length == 0)
        {
            return 0;
        }

        return ((index % Items.Length) + Items.Length) % Items.Length;
    }

    /// <summary>Ищет эмоцию по стабильному id (ординарное сравнение, без культуры).</summary>
    public static EmoteDefinition? FindById(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Items.Length; i++)
        {
            if (string.Equals(Items[i].Id, id, StringComparison.Ordinal))
            {
                return Items[i];
            }
        }

        return null;
    }

    /// <summary>Строка для чата/лога: «Иван приветствует экипаж и машет рукой».</summary>
    public static string CompanionLine(string playerName, EmoteDefinition emote)
    {
        string name = string.IsNullOrWhiteSpace(playerName) ? "Пилот" : playerName.Trim();
        return $"{name} {emote.ChatAction}";
    }

    /// <summary>Короткая строка для чата без имени отправителя (имя подставляет чат).</summary>
    public static string NetChatLine(EmoteDefinition emote) => $"[ЭМОТА] {char.ToUpperInvariant(emote.ChatAction[0])}{emote.ChatAction[1..]}";

    /// <summary>Текст баннера: «ПРИВЕТ · Машет рукой экипажу и Архитектору».</summary>
    public static string BannerText(EmoteDefinition emote)
    {
        string title = emote.Title.ToUpperInvariant();
        return $"{title} · {emote.Description}";
    }
}
