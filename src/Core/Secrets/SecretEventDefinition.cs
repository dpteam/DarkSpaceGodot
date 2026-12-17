using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Особое событие секретной системы: откровение, суд, испытание, цветение сада или разговор
/// в центре галактики. Одноразовые события после срабатывания закрываются навсегда.
/// </summary>
public sealed record SecretEventDefinition
{
    /// <summary>Стабильный идентификатор события.</summary>
    public required string Id { get; init; }

    /// <summary>Вид события.</summary>
    public required SecretEventKind Kind { get; init; }

    /// <summary>Название события на русском.</summary>
    public required string Title { get; init; }

    /// <summary>Текст события для журнала и диалога.</summary>
    public required string Text { get; init; }

    /// <summary>Событие срабатывает один раз за мир.</summary>
    public bool OneShot { get; init; } = true;

    /// <summary>Тело, на котором происходит событие, или −1 для системы.</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Награда, выдаваемая за событие, или пустая строка.</summary>
    public string RewardId { get; init; } = string.Empty;

    /// <summary>Предмет, без которого событие не начинается, или пустая строка.</summary>
    public string RequiredItemId { get; init; } = string.Empty;

    /// <summary>Проверяет инварианты события; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если тело вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если строки пусты или вид неизвестен.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64)
        {
            throw new ArgumentException("Идентификатор события не может быть пустым или длиннее 64 символов.", nameof(Id));
        }

        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentException("Неизвестный вид события секретной системы.", nameof(Kind));
        }

        if (string.IsNullOrWhiteSpace(Title) || Title.Length > 64)
        {
            throw new ArgumentException("Название события обязательно и не длиннее 64 символов.", nameof(Title));
        }

        if (string.IsNullOrWhiteSpace(Text) || Text.Length > 600)
        {
            throw new ArgumentException("Текст события обязателен и не длиннее 600 символов.", nameof(Text));
        }

        if (BodyIndex is < -1 or > SecretBodyDefinition.MaxBodyIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(BodyIndex),
                BodyIndex,
                $"Индекс тела должен быть −1..{SecretBodyDefinition.MaxBodyIndex}.");
        }

        if (RewardId.Length > 64 || RequiredItemId.Length > 64)
        {
            throw new ArgumentException("Идентификаторы награды и предмета не длиннее 64 символов.", nameof(RewardId));
        }
    }
}

/// <summary>
/// Миссия секретной системы: что нужно сделать, на каком теле и какое достижение это даёт.
/// </summary>
public sealed record SecretMissionDefinition
{
    /// <summary>Стабильный идентификатор миссии.</summary>
    public required string Id { get; init; }

    /// <summary>Название миссии на русском.</summary>
    public required string Title { get; init; }

    /// <summary>Описание задачи.</summary>
    public required string Description { get; init; }

    /// <summary>Тело, к которому привязана миссия, или −1 для системы.</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Достижение, которое выдаётся за миссию, или пустая строка.</summary>
    public string AchievementId { get; init; } = string.Empty;

    /// <summary>Миссию можно повторять (например, добычу ресурса).</summary>
    public bool IsRepeatable { get; init; }

    /// <summary>Проверяет инварианты миссии; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если тело вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если строки пусты.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64)
        {
            throw new ArgumentException("Идентификатор миссии не может быть пустым или длиннее 64 символов.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Title) || Title.Length > 64)
        {
            throw new ArgumentException("Название миссии обязательно и не длиннее 64 символов.", nameof(Title));
        }

        if (string.IsNullOrWhiteSpace(Description) || Description.Length > 400)
        {
            throw new ArgumentException("Описание миссии обязательно и не длиннее 400 символов.", nameof(Description));
        }

        if (BodyIndex is < -1 or > SecretBodyDefinition.MaxBodyIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(BodyIndex),
                BodyIndex,
                $"Индекс тела должен быть −1..{SecretBodyDefinition.MaxBodyIndex}.");
        }

        if (AchievementId.Length > 64)
        {
            throw new ArgumentException("Идентификатор достижения длиннее 64 символов.", nameof(AchievementId));
        }
    }
}
