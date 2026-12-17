using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Уникальный лут секретной системы: артефакт, редкий ресурс, инструмент, реликвия или данные.
/// </summary>
/// <remarks>
/// Лут — чистые данные. Он не выдаётся сам по себе: <see cref="SecretRewardResolver"/> решает,
/// что именно найдёт игрок на конкретном теле, а выдача в трюм остаётся делом мира.
/// </remarks>
public sealed record SecretLootDefinition
{
    /// <summary>Максимальная стоимость находки, кредиты.</summary>
    public const int MaxValueCredits = 1_000_000;

    /// <summary>Максимальное количество экземпляров в источнике.</summary>
    public const int MaxStackCount = 99;

    /// <summary>Стабильный идентификатор находки.</summary>
    public required string Id { get; init; }

    /// <summary>Название на русском.</summary>
    public required string Name { get; init; }

    /// <summary>Вид находки.</summary>
    public required SecretLootKind Kind { get; init; }

    /// <summary>Оценочная стоимость, кредиты.</summary>
    public int ValueCredits { get; init; }

    /// <summary>Единственная в мире находка: повторно не выпадает.</summary>
    public bool IsUnique { get; init; }

    /// <summary>Максимум экземпляров за визит, 1..99.</summary>
    public int MaxCount { get; init; } = 1;

    /// <summary>Идентификатор тела-источника или пустая строка для системы в целом.</summary>
    public string SourceBodyId { get; init; } = string.Empty;

    /// <summary>Лорное описание находки.</summary>
    public required string Description { get; init; }

    /// <summary>Проверяет инварианты находки; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если стоимость или количество вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если строки пусты или вид неизвестен.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64)
        {
            throw new ArgumentException("Идентификатор находки не может быть пустым или длиннее 64 символов.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64)
        {
            throw new ArgumentException("Название находки не может быть пустым или длиннее 64 символов.", nameof(Name));
        }

        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentException("Неизвестный вид находки.", nameof(Kind));
        }

        if (ValueCredits is < 0 or > MaxValueCredits)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ValueCredits),
                ValueCredits,
                $"Стоимость должна быть 0..{MaxValueCredits}.");
        }

        if (MaxCount is < 1 or > MaxStackCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxCount),
                MaxCount,
                $"Количество должно быть 1..{MaxStackCount}.");
        }

        if (IsUnique && MaxCount != 1)
        {
            throw new ArgumentException("Уникальная находка не может иметь больше одного экземпляра.", nameof(MaxCount));
        }

        if (SourceBodyId.Length > 64)
        {
            throw new ArgumentException("Идентификатор тела-источника длиннее 64 символов.", nameof(SourceBodyId));
        }

        if (string.IsNullOrWhiteSpace(Description) || Description.Length > 400)
        {
            throw new ArgumentException("Описание находки обязательно и не длиннее 400 символов.", nameof(Description));
        }
    }
}
