using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Достижение секретной системы: идентификатор для модуля наград, название, описание и критерий.
/// </summary>
/// <remarks>
/// Phase 0 только описывает достижения; регистрация в <c>DarkSpace.Core.Rewards</c> и выдача
/// происходят на фазе интеграции. Названия вроде «Явное предначертание» и «О человечество!»
/// живут здесь как данные каталога, а не как строки UI.
/// </remarks>
public sealed record SecretAchievementDefinition
{
    /// <summary>Стабильный идентификатор достижения.</summary>
    public required string Id { get; init; }

    /// <summary>Название достижения на русском.</summary>
    public required string Title { get; init; }

    /// <summary>Описание достижения.</summary>
    public required string Description { get; init; }

    /// <summary>Краткий критерий для UI.</summary>
    public required string Criterion { get; init; }

    /// <summary>Проверяет инварианты достижения; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentException">Если строки пусты или слишком длинны.</exception>
    public void Validate()
    {
        Require(Id, nameof(Id), 64);
        Require(Title, nameof(Title), 64);
        Require(Description, nameof(Description), 400);
        Require(Criterion, nameof(Criterion), 200);
    }

    private static void Require(string? value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw new ArgumentException(
                $"Поле «{parameterName}» обязательно и не длиннее {maxLength} символов.",
                parameterName);
        }
    }
}
