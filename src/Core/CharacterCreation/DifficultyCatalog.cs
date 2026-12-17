using System;
using System.Collections.Generic;
using DarkSpace.Core.Professions;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>Описание будущей сложности (заготовка, эффекты не реализованы).</summary>
/// <param name="Difficulty">Запланированная сложность.</param>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="Title">Русское название.</param>
/// <param name="Subtitle">Короткий подзаголовок.</param>
/// <param name="Description">Описание будущего режима.</param>
/// <param name="PlannedEffects">Что планируется сделать (ещё не влияет на игру).</param>
/// <param name="PlannedProfessionDifficulty">Будущее соответствие <see cref="GameDifficulty"/> для профессий.</param>
/// <param name="AccentHex">Акцентный цвет <c>#RRGGBB</c>.</param>
public sealed record PlannedDifficultyInfo(
    PlannedDifficulty Difficulty,
    string Id,
    string Title,
    string Subtitle,
    string Description,
    IReadOnlyList<string> PlannedEffects,
    GameDifficulty? PlannedProfessionDifficulty,
    string AccentHex)
{
    /// <summary>Реализованы ли эффекты сложности в игре (сейчас всегда <see langword="false"/>).</summary>
    public bool Implemented => false;

    /// <summary>Честная пометка для интерфейса: «В ПЛАНАХ».</summary>
    public string StatusLabel => "В ПЛАНАХ";
}

/// <summary>
/// Каталог-заготовка будущих сложностей: Story / Easy / Normal / Hard / Survival.
/// </summary>
/// <remarks>
/// Это только план для интерфейса и будущих фаз. Ни один эффект не применяется:
/// <see cref="IsImplemented"/> всегда <see langword="false"/>, а старт новой игры использует
/// эталонный <see cref="GameDifficulty.Normal"/> независимо от выбранного пункта.
/// </remarks>
public static class DifficultyCatalog
{
    /// <summary>Сложность по умолчанию для заготовки.</summary>
    public const PlannedDifficulty Default = PlannedDifficulty.Normal;

    /// <summary>Заголовок блока-заглушки для интерфейса.</summary>
    public const string TeaserTitle = "СЛОЖНОСТЬ · В ПЛАНАХ";

    /// <summary>Честное пояснение для игрока: выбор пока не влияет на игру.</summary>
    public const string TeaserText =
        "Выбор сложности появится позже. Сейчас все новые игры стартуют с эталонным балансом Normal — выбранный пункт лишь отметка на будущее.";

    private static readonly PlannedDifficultyInfo[] Entries =
    [
        new PlannedDifficultyInfo(
            PlannedDifficulty.Story,
            "story",
            "Сюжетная",
            "Максимум атмосферы",
            "Мягкие штрафы и помощь новичкам: история и исследование важнее выживания.",
            ["Ошибки прощаются дольше", "Меньше урона и голода", "Подробнее подсказки и навигация"],
            GameDifficulty.Casual,
            "#5CFF8F"),
        new PlannedDifficultyInfo(
            PlannedDifficulty.Easy,
            "easy",
            "Лёгкая",
            "Спокойный старт",
            "Баланс в пользу игрока: ресурсов больше, риски ниже.",
            ["Дешевле ремонт и расходники", "Слабее опасности среды", "Больше стартовых припасов"],
            GameDifficulty.Casual,
            "#7CF2C3"),
        new PlannedDifficultyInfo(
            PlannedDifficulty.Normal,
            "normal",
            "Обычная",
            "Эталонный баланс",
            "Тот баланс, для которого игра задумана и проверяется.",
            ["Базовые цены, урон и расход ресурсов", "Стандартный опыт профессии", "Без дополнительных модификаторов"],
            GameDifficulty.Normal,
            "#26E3FF"),
        new PlannedDifficultyInfo(
            PlannedDifficulty.Hard,
            "hard",
            "Сложная",
            "Ошибки больнее",
            "Ресурсы дороже, опасности сильнее, а запас прочности меньше.",
            ["Дороже ремонт и медикаменты", "Сильнее голод и опасности среды", "Больше опыта профессии за риск"],
            GameDifficulty.Hard,
            "#FFA94D"),
        new PlannedDifficultyInfo(
            PlannedDifficulty.Survival,
            "survival",
            "Выживание",
            "Жёсткий режим",
            "Минимум поблажек: голод, опасная среда и ограниченные ресурсы.",
            ["Сохранения только в безопасных местах", "Жёсткий голод и травмы", "Максимальный опыт профессии"],
            GameDifficulty.Nightmare,
            "#FF6B5C"),
    ];

    /// <summary>Все запланированные сложности в порядке показа.</summary>
    public static IReadOnlyList<PlannedDifficultyInfo> All => Entries;

    /// <summary>Количество запланированных сложностей.</summary>
    public static int Count => Entries.Length;

    /// <summary>Реализованы ли эффекты сложности (всегда <see langword="false"/> в этой фазе).</summary>
    public static bool IsImplemented => false;

    /// <summary>Возвращает описание запланированной сложности.</summary>
    /// <param name="difficulty">Сложность.</param>
    /// <exception cref="ArgumentOutOfRangeException">Значение отсутствует в каталоге.</exception>
    public static PlannedDifficultyInfo Get(PlannedDifficulty difficulty)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Difficulty == difficulty)
            {
                return Entries[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, "Сложность отсутствует в каталоге планов.");
    }

    /// <summary>Ищет запланированную сложность по идентификатору.</summary>
    /// <param name="id">Идентификатор (<c>story</c>, <c>easy</c>, <c>normal</c>, <c>hard</c>, <c>survival</c>).</param>
    public static PlannedDifficultyInfo? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (string.Equals(Entries[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет целостность каталога-заготовки; пустой список — всё корректно.</summary>
    public static IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (Entries.Length != 5)
        {
            issues.Add($"Ожидалось 5 запланированных сложностей, найдено {Entries.Length}.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var difficulties = new HashSet<PlannedDifficulty>();
        for (int i = 0; i < Entries.Length; i++)
        {
            PlannedDifficultyInfo info = Entries[i];
            if (!ids.Add(info.Id))
            {
                issues.Add($"Повторяющийся id сложности: {info.Id}.");
            }

            if (!difficulties.Add(info.Difficulty))
            {
                issues.Add($"Повторяющаяся сложность: {info.Difficulty}.");
            }

            if (info.Implemented)
            {
                issues.Add($"Сложность {info.Id} не должна считаться реализованной в Phase 1.");
            }

            if (string.IsNullOrWhiteSpace(info.Title) || string.IsNullOrWhiteSpace(info.Description))
            {
                issues.Add($"У сложности {info.Id} пустое название или описание.");
            }

            if (info.PlannedEffects.Count == 0)
            {
                issues.Add($"У сложности {info.Id} нет описания планов.");
            }
        }

        if (!difficulties.Contains(Default))
        {
            issues.Add("Сложность по умолчанию отсутствует в каталоге.");
        }

        return issues;
    }
}
