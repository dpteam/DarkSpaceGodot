using System;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Настройки генерации мега-станции с валидацией и клампами к поддерживаемым пределам.
/// </summary>
public sealed class MegaStationConfig
{
    /// <summary>Минимально поддерживаемое число комнат (включая скрытые).</summary>
    public const int MinRoomsSupported = 30;

    /// <summary>Максимально поддерживаемое число комнат (включая скрытые).</summary>
    public const int MaxRoomsSupported = 420;

    /// <summary>Минимально поддерживаемое число палуб.</summary>
    public const int MinDecksSupported = 3;

    /// <summary>Максимально поддерживаемое число палуб (мегаструктуры — до 20).</summary>
    public const int MaxDecksSupported = 20;

    /// <summary>Максимум тайн на станцию.</summary>
    public const int MaxSecretsSupported = 16;

    /// <summary>Максимум комнат на одной палубе (широкие палубы крупных станций).</summary>
    public const int MaxRoomsPerDeck = 36;

    /// <summary>Максимум населения станции (кламп при генерации и загрузке).</summary>
    public const int MaxPopulationSupported = 2000000;

    private static readonly MegaStationConfig DefaultValue = new();

    /// <summary>Настройки по умолчанию: 30–420 комнат, 3–20 палуб, до 16 тайн, профиль Balanced.</summary>
    public static MegaStationConfig Default => DefaultValue;

    /// <summary>Минимальное число комнат (включая скрытые).</summary>
    public int MinRooms { get; init; } = MinRoomsSupported;

    /// <summary>Максимальное число комнат (включая скрытые).</summary>
    public int MaxRooms { get; init; } = MaxRoomsSupported;

    /// <summary>Минимальное число палуб.</summary>
    public int MinDecks { get; init; } = MinDecksSupported;

    /// <summary>Максимальное число палуб.</summary>
    public int MaxDecks { get; init; } = MaxDecksSupported;

    /// <summary>Максимум тайн на станцию (3..16).</summary>
    public int MaxSecrets { get; init; } = MaxSecretsSupported;

    /// <summary>Профиль качества для плана стриминга.</summary>
    public StationQualityProfile Quality { get; init; } = StationQualityProfile.Balanced;

    /// <summary>Проверяет корректность настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если поле вне допустимого диапазона или Max &lt; Min.</exception>
    public void Validate()
    {
        RequireRange(MinRooms, MinRoomsSupported, MaxRoomsSupported, nameof(MinRooms));
        RequireRange(MaxRooms, MinRoomsSupported, MaxRoomsSupported, nameof(MaxRooms));
        if (MaxRooms < MinRooms)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxRooms), MaxRooms, "MaxRooms не может быть меньше MinRooms.");
        }

        RequireRange(MinDecks, MinDecksSupported, MaxDecksSupported, nameof(MinDecks));
        RequireRange(MaxDecks, MinDecksSupported, MaxDecksSupported, nameof(MaxDecks));
        if (MaxDecks < MinDecks)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxDecks), MaxDecks, "MaxDecks не может быть меньше MinDecks.");
        }

        RequireRange(MaxSecrets, 3, MaxSecretsSupported, nameof(MaxSecrets));
        if (!Enum.IsDefined(typeof(StationQualityProfile), Quality))
        {
            throw new ArgumentOutOfRangeException(nameof(Quality), Quality, "Неизвестный профиль качества.");
        }
    }

    /// <summary>Возвращает копию настроек, прижатую к поддерживаемым пределам (идемпотентно).</summary>
    public MegaStationConfig Clamped()
    {
        int minRooms = Math.Clamp(MinRooms, MinRoomsSupported, MaxRoomsSupported);
        int maxRooms = Math.Clamp(MaxRooms, minRooms, MaxRoomsSupported);
        int minDecks = Math.Clamp(MinDecks, MinDecksSupported, MaxDecksSupported);
        int maxDecks = Math.Clamp(MaxDecks, minDecks, MaxDecksSupported);
        StationQualityProfile quality = Enum.IsDefined(typeof(StationQualityProfile), Quality)
            ? Quality
            : StationQualityProfile.Balanced;
        return new MegaStationConfig
        {
            MinRooms = minRooms,
            MaxRooms = maxRooms,
            MinDecks = minDecks,
            MaxDecks = maxDecks,
            MaxSecrets = Math.Clamp(MaxSecrets, 3, MaxSecretsSupported),
            Quality = quality,
        };
    }

    private static void RequireRange(int value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Значение должно быть в диапазоне {min}–{max}.");
        }
    }
}
