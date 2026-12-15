using System;
using System.Globalization;

namespace DarkSpace.Core.Inventory;

/// <summary>Результат операции инвентаря: успех/отказ, код причины и русский текст.</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (для успеха — <see cref="InventoryErrorCode.None"/>).</param>
/// <param name="Message">Текст причины отказа (пустой при успехе).</param>
/// <param name="ItemId">Идентификатор затронутого предмета (если применимо).</param>
/// <param name="Count">Затронутое количество (если применимо).</param>
/// <param name="GiftId">Идентификатор подарка (если применимо).</param>
public sealed record InventoryResult(
    bool Success,
    InventoryErrorCode Code,
    string Message,
    int ItemId = -1,
    int Count = 0,
    int GiftId = 0)
{
    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество.</param>
    /// <param name="giftId">Идентификатор подарка.</param>
    public static InventoryResult Ok(int itemId = -1, int count = 0, int giftId = 0)
        => new(true, InventoryErrorCode.None, string.Empty, itemId, count, giftId);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static InventoryResult Fail(InventoryErrorCode code, string message)
        => new(false, code, message);
}

/// <summary>Русские тексты отказов и подсказок инвентаря (без зависимости от культуры).</summary>
public static class InventoryMessages
{
    /// <summary>Точный текст отказа, когда подарок не помещается в инвентарь получателя.</summary>
    public const string GiftRecipientInventoryFull = "У вас чот слишком крупный подарок, почистите инвентарь";

    /// <summary>Максимальная длина записки к подарку.</summary>
    public const int MaxGiftNoteLength = 240;

    /// <summary>Возвращает текст «в ...» для типа контейнера.</summary>
    /// <param name="kind">Тип контейнера.</param>
    public static string ContainerIn(StorageKind kind) => kind switch
    {
        StorageKind.Personal => "в инвентаре",
        StorageKind.ShipHold => "в трюме корабля",
        StorageKind.Rover => "в трюме ровера",
        _ => "в контейнере",
    };

    /// <summary>Текст отказа «нет свободного слота».</summary>
    public static string NoFreeSlot(StorageKind kind) => $"Нет свободного слота {ContainerIn(kind)}.";

    /// <summary>Текст отказа «превышен лимит веса».</summary>
    public static string TooHeavy(StorageKind kind) => $"Превышен лимит веса {ContainerIn(kind)}.";

    /// <summary>Текст отказа «неизвестный предмет».</summary>
    public static string UnknownItem(int itemId)
        => string.Create(CultureInfo.InvariantCulture, $"Неизвестный предмет id={itemId}.");

    /// <summary>Текст отказа «некорректное количество».</summary>
    public const string InvalidCount = "Некорректное количество предметов.";

    /// <summary>Текст отказа «некорректный параметр».</summary>
    public const string InvalidParameter = "Некорректный параметр операции.";

    /// <summary>Текст отказа «некорректный дополнительный вес».</summary>
    public const string InvalidExtraWeight = "Некорректный вес предмета.";

    /// <summary>Текст отказа «слот вне диапазона».</summary>
    public const string SlotOutOfRange = "Слот вне допустимого диапазона.";

    /// <summary>Текст отказа «слот пуст».</summary>
    public const string EmptySlot = "Слот пуст.";

    /// <summary>Текст отказа «недостаточно предметов в слоте».</summary>
    public const string NotEnoughItems = "В слоте недостаточно предметов.";

    /// <summary>Текст отказа «достигнут лимит стака».</summary>
    public const string StackLimitExceeded = "Достигнут лимит стака.";

    /// <summary>Текст отказа «несовместимые стаки».</summary>
    public const string IncompatibleStack = "Нельзя объединить несовместимые предметы.";

    /// <summary>Текст отказа «один и тот же слот».</summary>
    public const string SameSlot = "Исходный и целевой слоты совпадают.";

    /// <summary>Текст отказа «один и тот же контейнер».</summary>
    public const string SameContainer = "Исходный и целевой контейнеры совпадают.";

    /// <summary>Текст отказа для квестового предмета.</summary>
    public const string QuestItemRestricted = "Квестовые предметы нельзя выбросить, подарить или упаковать.";

    /// <summary>Текст отказа «предмет нельзя использовать».</summary>
    public const string ItemNotUsable = "Этот предмет нельзя использовать.";

    /// <summary>Текст отказа «нельзя положить в быстрый слот».</summary>
    public const string ItemNotEquippable = "В быстрый слот можно положить только оружие, мультитул или расходник.";

    /// <summary>Текст отказа «неверный быстрый слот».</summary>
    public const string QuickSlotOutOfRange = "Быстрый слот должен быть в диапазоне 1–4 (индексы 0–3).";

    /// <summary>Текст отказа «нет мультитула».</summary>
    public const string NoToolEquipped = "Мультитул не экипирован.";

    /// <summary>Текст отказа «нельзя подарить самому себе».</summary>
    public const string CannotGiftToSelf = "Нельзя подарить подарок самому себе.";

    /// <summary>Текст отказа «в слоте нет подарочной коробки».</summary>
    public const string NotGiftBox = "В этом слоте нет подарочной коробки.";

    /// <summary>Текст отказа «пустой подарок».</summary>
    public const string GiftEmpty = "Выберите предметы для подарка.";

    /// <summary>Текст отказа «пустая коробка».</summary>
    public const string GiftBoxIsEmpty = "Подарочная коробка пуста.";

    /// <summary>Текст отказа «слишком длинная записка».</summary>
    public static string GiftNoteTooLong(int maxLength)
        => string.Create(CultureInfo.InvariantCulture, $"Записка к подарку слишком длинная (максимум {maxLength} символов).");

    /// <summary>Текст отказа «подарок не помещается у отправителя».</summary>
    public const string GiftTooLargeForWrap = "Подарок слишком большой: не хватает места в инвентаре.";

    /// <summary>Текст отказа «не хватает места распаковать подарок».</summary>
    public const string GiftTooLargeToUnwrap = "Не хватает места, чтобы распаковать подарок.";

    /// <summary>Текст отказа «содержимое подарка недоступно».</summary>
    public const string GiftContentsMissing = "Содержимое подарочной коробки повреждено или отсутствует.";

    /// <summary>Текст отказа «уже на максимуме».</summary>
    public const string AlreadyAtMaximum = "Показатель уже на максимуме.";

    /// <summary>Текст отказа «неизвестный рецепт».</summary>
    public static string UnknownRecipe(string recipeId) => $"Неизвестный рецепт: «{recipeId}».";

    /// <summary>Текст отказа «неизвестный режим инструмента».</summary>
    public static string ToolModeUnavailable(ToolMode mode)
        => string.Create(CultureInfo.InvariantCulture, $"Режим {mode} недоступен для этого мультитула.");

    /// <summary>Текст отказа «предмет нельзя упаковать».</summary>
    public static string NotGiftable(string itemName) => $"Предмет «{itemName}» нельзя упаковать в подарок.";

    /// <summary>Текст отказа «не хватает места для результата крафта».</summary>
    public static string CraftOutputNoRoom(string recipeName, string detail)
        => $"Не хватает места для результата крафта «{recipeName}»: {detail}";

    /// <summary>Текст отказа «не хватает ингредиентов».</summary>
    public static string MissingIngredients(string recipeName, string detail)
        => $"Не хватает ресурсов для рецепта «{recipeName}»: {detail}.";

    /// <summary>Текст ошибки повреждённого сохранения.</summary>
    public const string InvalidSaveData = "Повреждённые или несовместимые данные инвентаря.";
}
