using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Один вариант нательного крестика на груди колобка-пилота.</summary>
/// <param name="Id">Стабильный идентификатор (латиница, префикс <c>cross_</c>).</param>
/// <param name="Title">Название для интерфейса.</param>
public sealed record PilotCrossItem(string Id, string Title);

/// <summary>
/// Каталог типов нательного крестика (лор «Вселенское Православие» / Архитектор).
/// </summary>
/// <remarks>
/// Варианты перечислены в порядке перебора в редакторе; последний пункт — <see cref="Atheist"/>
/// («Атеист»), при котором крестик не отрисовывается. Он же является значением по умолчанию:
/// старые JSON-профили без поля <c>crossId</c> и пресеты без креста загружаются как «Атеист»
/// и выглядят как раньше. Все варианты бесплатны и доступны сразу.
/// </remarks>
public static class PilotCrossCatalog
{
    /// <summary>Идентификатор «Атеист» — крестик отсутствует (последний пункт списка и дефолт).</summary>
    public const string Atheist = "cross_atheist";

    /// <summary>Идентификатор по умолчанию (совпадает с <see cref="Atheist"/>).</summary>
    public const string DefaultId = Atheist;

    /// <summary>Православный крест (классический четырёхконечный, золото).</summary>
    public const string Orthodox = "cross_orthodox";

    /// <summary>Старообрядческий крест (восьмиконечный, старая бронза).</summary>
    public const string OldBeliever = "cross_oldbeliever";

    /// <summary>Орденский крест (геральдика, ромб в центре).</summary>
    public const string Order = "cross_order";

    /// <summary>Архитекторский крест (механический, с шестернёй-гексом).</summary>
    public const string Architect = "cross_architect";

    /// <summary>Крест-оберег (деревянный медальон с крестом на шнурке).</summary>
    public const string Amulet = "cross_amulet";

    private static readonly PilotCrossItem[] ItemsInternal =
    {
        new(Orthodox, "Православный"),
        new(OldBeliever, "Старообрядческий"),
        new(Order, "Орденский"),
        new(Architect, "Архитекторский"),
        new(Amulet, "Крест-оберег"),
        new(Atheist, "Атеист"),
    };

    /// <summary>Все варианты крестика в порядке перебора (последний — «Атеист»).</summary>
    public static IReadOnlyList<PilotCrossItem> All => ItemsInternal;

    /// <summary>Ищет вариант по идентификатору (без учёта регистра).</summary>
    /// <param name="id">Идентификатор крестика.</param>
    /// <returns>Найденный вариант или <see langword="null"/>.</returns>
    public static PilotCrossItem? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        foreach (PilotCrossItem item in ItemsInternal)
        {
            if (string.Equals(item.Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Проверяет, существует ли вариант крестика.</summary>
    /// <param name="id">Идентификатор крестика.</param>
    /// <returns><see langword="true"/>, если вариант найден.</returns>
    public static bool IsValid(string? id) => Find(id) is not null;

    /// <summary>Возвращает канонический id варианта либо <see cref="Atheist"/> для мусора.</summary>
    /// <param name="id">Исходный идентификатор (может быть <see langword="null"/>).</param>
    /// <returns>Корректный идентификатор из каталога.</returns>
    public static string NormalizeId(string? id) => Find(id)?.Id ?? DefaultId;

    /// <summary>Индекс варианта в каталоге; для неизвестного id возвращает индекс «Атеист».</summary>
    /// <param name="id">Идентификатор крестика.</param>
    /// <returns>Индекс в <see cref="All"/>.</returns>
    public static int IndexOf(string? id)
    {
        string normalized = NormalizeId(id);
        for (int i = 0; i < ItemsInternal.Length; i++)
        {
            if (string.Equals(ItemsInternal[i].Id, normalized, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return ItemsInternal.Length - 1;
    }

    /// <summary>Переключает вариант крестика по кругу.</summary>
    /// <param name="currentId">Текущий идентификатор (мусор трактуется как «Атеист»).</param>
    /// <param name="direction">Шаг: положительный — вперёд, отрицательный — назад.</param>
    /// <returns>Идентификатор следующего варианта.</returns>
    public static string CycleId(string? currentId, int direction)
    {
        int count = ItemsInternal.Length;
        int index = IndexOf(currentId);
        int next = ((index + direction) % count + count) % count;
        return ItemsInternal[next].Id;
    }

    /// <summary>Возвращает название варианта по id (для мусора — «Атеист»).</summary>
    /// <param name="id">Идентификатор крестика.</param>
    /// <returns>Русское название для интерфейса.</returns>
    public static string TitleOf(string? id) => Find(id)?.Title ?? "Атеист";

    /// <summary>Носит ли пилот крестик (любой вариант, кроме «Атеист»).</summary>
    /// <param name="id">Идентификатор крестика (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если крестик отрисовывается.</returns>
    public static bool HasCross(string? id) => !string.Equals(NormalizeId(id), Atheist, StringComparison.Ordinal);
}
