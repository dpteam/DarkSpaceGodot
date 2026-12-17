using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Награда за секретную систему: кредиты, артефакт, инструмент, реликвия, лор, достижение,
/// координаты, репутация или разблокировка.
/// </summary>
public sealed record SecretRewardDefinition
{
    /// <summary>Максимальный размер денежной награды, кредиты.</summary>
    public const int MaxCredits = 5_000_000;

    /// <summary>Стабильный идентификатор награды.</summary>
    public required string Id { get; init; }

    /// <summary>Вид награды.</summary>
    public required SecretRewardKind Kind { get; init; }

    /// <summary>Название награды на русском.</summary>
    public required string Title { get; init; }

    /// <summary>Описание награды и её смысла.</summary>
    public required string Description { get; init; }

    /// <summary>Кредиты для <see cref="SecretRewardKind.Credits"/>.</summary>
    public int Credits { get; init; }

    /// <summary>Идентификатор находки для артефакта, инструмента или реликвии.</summary>
    public string LootId { get; init; } = string.Empty;

    /// <summary>Идентификатор достижения для <see cref="SecretRewardKind.Achievement"/>.</summary>
    public string AchievementId { get; init; } = string.Empty;

    /// <summary>Тело, к которому привязана награда, или −1 для системы в целом.</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Проверяет инварианты награды; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если кредиты или тело вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если обязательные для вида поля не заполнены.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64)
        {
            throw new ArgumentException("Идентификатор награды не может быть пустым или длиннее 64 символов.", nameof(Id));
        }

        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentException("Неизвестный вид награды.", nameof(Kind));
        }

        if (string.IsNullOrWhiteSpace(Title) || Title.Length > 64)
        {
            throw new ArgumentException("Название награды обязательно и не длиннее 64 символов.", nameof(Title));
        }

        if (string.IsNullOrWhiteSpace(Description) || Description.Length > 400)
        {
            throw new ArgumentException("Описание награды обязательно и не длиннее 400 символов.", nameof(Description));
        }

        if (Credits is < 0 or > MaxCredits)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Credits),
                Credits,
                $"Кредиты должны быть 0..{MaxCredits}.");
        }

        if (BodyIndex is < -1 or > SecretBodyDefinition.MaxBodyIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(BodyIndex),
                BodyIndex,
                $"Индекс тела должен быть −1..{SecretBodyDefinition.MaxBodyIndex}.");
        }

        if (Kind is SecretRewardKind.Artifact or SecretRewardKind.Tool or SecretRewardKind.Relic
            && string.IsNullOrWhiteSpace(LootId))
        {
            throw new ArgumentException("Награде-предмету нужен идентификатор находки.", nameof(LootId));
        }

        if (Kind == SecretRewardKind.Achievement && string.IsNullOrWhiteSpace(AchievementId))
        {
            throw new ArgumentException("Награде-достижению нужен идентификатор достижения.", nameof(AchievementId));
        }

        if (Kind == SecretRewardKind.Credits && Credits <= 0)
        {
            throw new ArgumentException("Денежная награда должна быть больше нуля.", nameof(Credits));
        }
    }
}
