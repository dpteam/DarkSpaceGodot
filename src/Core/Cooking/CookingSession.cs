using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cooking;

/// <summary>Участник кооп-готовки.</summary>
/// <param name="ParticipantId">Стабильный идентификатор игрока.</param>
/// <param name="DisplayName">Отображаемое имя.</param>
/// <param name="Role">Роль на кухне.</param>
/// <param name="Contribution01">Вклад 0..1 (влияет на командный бонус).</param>
public sealed record CookingParticipant(string ParticipantId, string DisplayName, CookingRole Role, double Contribution01)
{
    /// <summary>Проверяет корректность участника.</summary>
    public bool IsValid
        => !string.IsNullOrWhiteSpace(ParticipantId)
            && !string.IsNullOrWhiteSpace(DisplayName)
            && double.IsFinite(Contribution01)
            && Contribution01 >= 0.0
            && Contribution01 <= 1.0;
}

/// <summary>
/// Сессия готовки: станция, рецепт/эксперимент, ингредиенты, участники, топливо и время.
/// </summary>
/// <remarks>
/// Сессия — изменяемые данные без движка и сети. Она не сама готовит: расчёт качества выполняет
/// <see cref="CookingEngine"/>, который не мутирует сессию. <see cref="SessionKey"/> входит в сид
/// броска, поэтому две разные сессии с одинаковыми ингредиентами могут дать разный результат.
/// </remarks>
public sealed class CookingSession
{
    /// <summary>Максимум порций ингредиентов в сессии.</summary>
    public const int MaxIngredients = 12;

    /// <summary>Максимум участников кооп-готовки.</summary>
    public const int MaxParticipants = 4;

    private readonly List<CookingIngredient> _ingredients = [];
    private readonly List<CookingParticipant> _participants = [];

    private CookingSession(CookingStation station, string? recipeId, string? experimentId, string sessionKey)
    {
        Station = station;
        RecipeId = recipeId;
        ExperimentId = experimentId;
        SessionKey = string.IsNullOrWhiteSpace(sessionKey) ? "local" : sessionKey.Trim();
    }

    /// <summary>Станция приготовления.</summary>
    public CookingStation Station { get; }

    /// <summary>Идентификатор рецепта или <see langword="null"/> для эксперимента.</summary>
    public string? RecipeId { get; }

    /// <summary>Идентификатор эксперимента или <see langword="null"/> для рецепта.</summary>
    public string? ExperimentId { get; }

    /// <summary>Ключ сессии для детерминированного броска.</summary>
    public string SessionKey { get; }

    /// <summary>Ингредиенты сессии.</summary>
    public IReadOnlyList<CookingIngredient> Ingredients => _ingredients;

    /// <summary>Участники сессии.</summary>
    public IReadOnlyList<CookingParticipant> Participants => _participants;

    /// <summary>Доступное топливо.</summary>
    public double FuelUnits { get; private set; }

    /// <summary>Прошедшее время приготовления, секунды.</summary>
    public double ElapsedSeconds { get; private set; }

    /// <summary>Требовать хотя бы одного участника (для кооп-сессий).</summary>
    public bool RequireParticipants { get; set; }

    /// <summary>Создаёт сессию по рецепту.</summary>
    /// <param name="station">Станция.</param>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    /// <param name="sessionKey">Ключ сессии.</param>
    public static CookingSession ForRecipe(CookingStation station, string recipeId, string sessionKey = "local")
        => new(station, recipeId, null, sessionKey);

    /// <summary>Создаёт сессию эксперимента.</summary>
    /// <param name="station">Станция.</param>
    /// <param name="experimentId">Идентификатор эксперимента.</param>
    /// <param name="sessionKey">Ключ сессии.</param>
    public static CookingSession ForExperiment(CookingStation station, string experimentId, string sessionKey = "local")
        => new(station, null, experimentId, sessionKey);

    /// <summary>Добавляет ингредиент с проверкой лимитов.</summary>
    /// <param name="ingredient">Порция ингредиента.</param>
    /// <param name="failure">Код отказа.</param>
    public bool TryAddIngredient(CookingIngredient? ingredient, out CookingFailureCode failure)
    {
        if (ingredient is null || !ingredient.IsValid)
        {
            failure = CookingFailureCode.MissingIngredients;
            return false;
        }

        if (_ingredients.Count >= MaxIngredients)
        {
            failure = CookingFailureCode.IngredientLimit;
            return false;
        }

        _ingredients.Add(ingredient);
        failure = CookingFailureCode.None;
        return true;
    }

    /// <summary>Добавляет ингредиент и бросает исключение при отказе.</summary>
    /// <param name="ingredient">Порция ингредиента.</param>
    /// <exception cref="ArgumentException">Ингредиент некорректен или достигнут лимит.</exception>
    public void AddIngredient(CookingIngredient ingredient)
    {
        if (!TryAddIngredient(ingredient, out CookingFailureCode failure))
        {
            throw new ArgumentException($"Не удалось добавить ингредиент: {failure}.", nameof(ingredient));
        }
    }

    /// <summary>Добавляет участника кооп-готовки.</summary>
    /// <param name="participant">Участник.</param>
    /// <param name="failure">Код отказа.</param>
    public bool TryAddParticipant(CookingParticipant? participant, out CookingFailureCode failure)
    {
        if (participant is null || !participant.IsValid)
        {
            failure = CookingFailureCode.InvalidSession;
            return false;
        }

        if (_participants.Count >= MaxParticipants)
        {
            failure = CookingFailureCode.TooManyParticipants;
            return false;
        }

        for (int i = 0; i < _participants.Count; i++)
        {
            if (string.Equals(_participants[i].ParticipantId, participant.ParticipantId, StringComparison.Ordinal))
            {
                failure = CookingFailureCode.InvalidSession;
                return false;
            }
        }

        _participants.Add(participant);
        failure = CookingFailureCode.None;
        return true;
    }

    /// <summary>Добавляет участника и бросает исключение при отказе.</summary>
    /// <param name="participant">Участник.</param>
    /// <exception cref="ArgumentException">Участник некорректен, повторяется или достигнут лимит.</exception>
    public void AddParticipant(CookingParticipant participant)
    {
        if (!TryAddParticipant(participant, out CookingFailureCode failure))
        {
            throw new ArgumentException($"Не удалось добавить участника: {failure}.", nameof(participant));
        }
    }

    /// <summary>Устанавливает доступное топливо (отрицательное значение считается нулём).</summary>
    /// <param name="fuelUnits">Топливо.</param>
    public void SetFuel(double fuelUnits)
        => FuelUnits = double.IsFinite(fuelUnits) ? Math.Max(0.0, fuelUnits) : 0.0;

    /// <summary>Продвигает приготовление на заданное время.</summary>
    /// <param name="seconds">Секунды (отрицательные игнорируются).</param>
    public void Advance(double seconds)
    {
        if (double.IsFinite(seconds) && seconds > 0.0)
        {
            ElapsedSeconds += seconds;
        }
    }

    /// <summary>Сбрасывает прошедшее время.</summary>
    public void ResetElapsed() => ElapsedSeconds = 0.0;
}