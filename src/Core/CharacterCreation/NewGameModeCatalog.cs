using System;
using System.Collections.Generic;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>Описание режима новой игры для экрана создания персонажа.</summary>
/// <param name="Mode">Режим.</param>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="Title">Название режима.</param>
/// <param name="Subtitle">Короткий подзаголовок.</param>
/// <param name="Glyph">Процедурный глиф.</param>
/// <param name="AccentHex">Акцентный цвет <c>#RRGGBB</c>.</param>
/// <param name="Description">Краткое описание режима.</param>
/// <param name="Consequences">Последствия выбора для игрока.</param>
/// <param name="IsSandbox">Включает ли режим песочницу.</param>
/// <param name="SaveSlotPrefix">Префикс файлов сейвов режима (пусто — обычные слоты).</param>
/// <param name="SaveNamespace">Пространство имён сейвов (пусто — обычное).</param>
/// <param name="CountsAchievements">Учитываются ли достижения и прогресс.</param>
/// <param name="Warning">Предупреждение для креатива (пусто для дефолта).</param>
public sealed record NewGameModeInfo(
    NewGameMode Mode,
    string Id,
    string Title,
    string Subtitle,
    string Glyph,
    string AccentHex,
    string Description,
    IReadOnlyList<string> Consequences,
    bool IsSandbox,
    string SaveSlotPrefix,
    string SaveNamespace,
    bool CountsAchievements,
    string Warning);

/// <summary>
/// Каталог режимов новой игры: «Дефолт» и «Креатив» (песочница). Контракты изоляции сейвов
/// берутся из <see cref="SandboxSaveSpace"/> и <see cref="SandboxProgressIsolation"/>, чтобы
/// экран создания не расходился с ядром песочницы.
/// </summary>
public static class NewGameModeCatalog
{
    private static readonly NewGameModeInfo[] Entries =
    [
        new NewGameModeInfo(
            NewGameMode.Default,
            "default",
            "Дефолт",
            "Обычная игра",
            "DF",
            "#49FC00",
            "Классический рейс: профессия растёт, достижения и сюжет учитываются, сейвы идут в обычные слоты.",
            [
                "Опыт и уровни профессии начисляются.",
                "Достижения, рейтинги и сюжетные вехи учитываются.",
                "Сохранения пишутся в обычные слоты (ручные, быстрый, авто).",
                "Песочница выключена.",
            ],
            false,
            string.Empty,
            string.Empty,
            true,
            string.Empty),
        new NewGameModeInfo(
            NewGameMode.Creative,
            "creative",
            "Креатив",
            "Песочница",
            "CR",
            "#FFB347",
            "Свободная песочница: правила песочницы включены, но прогресс изолирован от обычной игры.",
            [
                $"Правила песочницы по умолчанию: свободные покупки, крафт, выдача и телепорт (по мере подключения).",
                "Опыт профессии не начисляется.",
                "Достижения, рейтинги, награды и сюжетные вехи не учитываются.",
                $"Сейвы живут отдельно: {SandboxSaveSpace.SlotPrefix}1…{SandboxSaveSpace.MaxSlots}{SandboxSaveSpace.SlotExtension}.",
            ],
            true,
            SandboxSaveSpace.SlotPrefix,
            SandboxSaveSpace.Namespace,
            false,
            "Креатив — песочница: достижения и прогресс не учитываются, сейвы изолированы от обычных."),
    ];

    /// <summary>Все режимы в порядке показа.</summary>
    public static IReadOnlyList<NewGameModeInfo> All => Entries;

    /// <summary>Количество режимов.</summary>
    public static int Count => Entries.Length;

    /// <summary>Возвращает описание режима.</summary>
    /// <param name="mode">Режим.</param>
    /// <exception cref="ArgumentOutOfRangeException">Режим неизвестен.</exception>
    public static NewGameModeInfo Get(NewGameMode mode)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Mode == mode)
            {
                return Entries[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(mode), mode, "Режим новой игры отсутствует в каталоге.");
    }

    /// <summary>Ищет режим по идентификатору.</summary>
    /// <param name="id">Идентификатор (<c>default</c> или <c>creative</c>).</param>
    public static NewGameModeInfo? Find(string? id)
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

    /// <summary>Проверяет согласованность каталога режимов; пустой список — всё корректно.</summary>
    public static IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (Entries.Length != 2)
        {
            issues.Add($"Ожидалось 2 режима, найдено {Entries.Length}.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        SandboxProgressIsolation sandboxIsolation = SandboxProgressIsolation.Sandbox;
        for (int i = 0; i < Entries.Length; i++)
        {
            NewGameModeInfo info = Entries[i];
            if (!ids.Add(info.Id))
            {
                issues.Add($"Повторяющийся id режима: {info.Id}.");
            }

            if (string.IsNullOrWhiteSpace(info.Title) || string.IsNullOrWhiteSpace(info.Description))
            {
                issues.Add($"У режима {info.Id} пустое название или описание.");
            }

            if (info.Consequences.Count < 3)
            {
                issues.Add($"У режима {info.Id} слишком мало описанных последствий.");
            }

            if (info.IsSandbox)
            {
                if (!string.Equals(info.SaveSlotPrefix, SandboxSaveSpace.SlotPrefix, StringComparison.Ordinal)
                    || !string.Equals(info.SaveNamespace, SandboxSaveSpace.Namespace, StringComparison.Ordinal))
                {
                    issues.Add($"Режим {info.Id} не совпадает с пространством имён песочницы.");
                }

                if (info.CountsAchievements || sandboxIsolation.CountsAchievements)
                {
                    issues.Add($"Режим {info.Id} не должен учитывать достижения.");
                }
            }
            else if (info.SaveSlotPrefix.Length > 0 || info.SaveNamespace.Length > 0 || !info.CountsAchievements)
            {
                issues.Add($"Обычный режим {info.Id} имеет некорректные флаги сейвов/прогресса.");
            }
        }

        return issues;
    }
}
