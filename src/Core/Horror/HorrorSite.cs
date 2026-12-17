using System;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Описание места, где может проявиться хоррорная раса: тело/объект, тип места, биом и условия.
/// </summary>
/// <remarks>
/// Ключ места (<see cref="SiteKey"/>) выводится интегратором из
/// <see cref="HorrorSeeds.PackSite"/> и вместе с мировым сидом и временем определяет редкость.
/// Нулевой ключ считается недопустимым.
/// </remarks>
public sealed class HorrorSiteDescriptor
{
    /// <summary>Недопустимый ключ места.</summary>
    public const ulong InvalidSiteKey = 0UL;

    /// <summary>Ключ места: стабильный идентификатор тела/объекта.</summary>
    public ulong SiteKey { get; init; }

    /// <summary>Тип места.</summary>
    public HorrorSiteKind Kind { get; init; } = HorrorSiteKind.PlanetSurface;

    /// <summary>Биом места.</summary>
    public HorrorBiome Biome { get; init; } = HorrorBiome.Rocky;

    /// <summary>Ночное время суток.</summary>
    public bool Night { get; init; }

    /// <summary>Буря/шторм на поверхности.</summary>
    public bool Storm { get; init; }

    /// <summary>На месте есть заброшенные руины.</summary>
    public bool Ruins { get; init; }

    /// <summary>Безопасная зона (станция, поселение, стартовый лагерь).</summary>
    public bool SafeZone { get; init; }

    /// <summary>Понятная метка для лога/UI (необязательно).</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Является ли описание допустимым.</summary>
    public bool IsValid
    {
        get
        {
            if (SiteKey == InvalidSiteKey)
            {
                return false;
            }

            return Enum.IsDefined(typeof(HorrorSiteKind), Kind)
                && Enum.IsDefined(typeof(HorrorBiome), Biome)
                && Label.Length <= 80;
        }
    }

    /// <summary>
    /// Проверяет описание места и бросает исключение при некорректных данных.
    /// </summary>
    /// <exception cref="ArgumentException">Если ключ места нулевой, перечисление неизвестно или метка слишком длинная.</exception>
    public void Validate()
    {
        if (SiteKey == InvalidSiteKey)
        {
            throw new ArgumentException("Ключ места не может быть нулевым.", nameof(SiteKey));
        }

        if (!Enum.IsDefined(typeof(HorrorSiteKind), Kind))
        {
            throw new ArgumentException($"Неизвестный тип места: {Kind}.", nameof(Kind));
        }

        if (!Enum.IsDefined(typeof(HorrorBiome), Biome))
        {
            throw new ArgumentException($"Неизвестный биом: {Biome}.", nameof(Biome));
        }

        if (Label.Length > 80)
        {
            throw new ArgumentException("Метка места длиннее 80 символов.", nameof(Label));
        }
    }

    /// <summary>Возвращает культуронезависимое описание места для лога.</summary>
    public string Describe()
    {
        string label = Label.Length > 0 ? Label : $"site:{SiteKey}";
        string night = Night ? ", ночь" : string.Empty;
        string storm = Storm ? ", буря" : string.Empty;
        string ruins = Ruins ? ", руины" : string.Empty;
        string safe = SafeZone ? ", безопасная зона" : string.Empty;
        return $"{label} ({Kind}/{Biome}{night}{storm}{ruins}{safe})";
    }
}