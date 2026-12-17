using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cooking;

/// <summary>Эффект блюда: лечение, бафф, дебафф, отравление или настроение.</summary>
/// <param name="Kind">Вид эффекта.</param>
/// <param name="Magnitude">Сила эффекта (единицы здоровья/настроения/секунды).</param>
/// <param name="DurationHours">Длительность в игровых часах (0 — мгновенно).</param>
/// <param name="Text">Короткое описание с юмором.</param>
public sealed record CookingEffect(CookingEffectKind Kind, double Magnitude, double DurationHours, string Text)
{
    /// <summary>Проверяет, что эффект имеет смысл и безопасные числа.</summary>
    public bool IsValid
        => Kind != CookingEffectKind.None
            && double.IsFinite(Magnitude)
            && double.IsFinite(DurationHours)
            && Magnitude >= 0.0
            && DurationHours >= 0.0;
}

/// <summary>Набор эффектов для конкретного качества блюда.</summary>
/// <param name="Name">Название блюда этого качества.</param>
/// <param name="Description">Описание с юмором.</param>
/// <param name="Effects">Эффекты.</param>
public sealed record CookingQualityProfile(
    string Name,
    string Description,
    IReadOnlyList<CookingEffect> Effects);

/// <summary>Три профиля качества: шедевр, нормально и полная срань.</summary>
/// <param name="Masterpiece">Профиль шедевра.</param>
/// <param name="Normal">Обычный профиль.</param>
/// <param name="Disaster">Профиль провала.</param>
public sealed record CookingQualityProfiles(
    CookingQualityProfile Masterpiece,
    CookingQualityProfile Normal,
    CookingQualityProfile Disaster)
{
    /// <summary>Возвращает профиль для качества.</summary>
    /// <param name="quality">Качество.</param>
    public CookingQualityProfile For(CookingQuality quality) => quality switch
    {
        CookingQuality.Masterpiece => Masterpiece,
        CookingQuality.Disaster => Disaster,
        _ => Normal,
    };
}