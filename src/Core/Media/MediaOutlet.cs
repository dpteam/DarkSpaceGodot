using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Инопланетное издание или канал: архетип, название, логотип, владелец, язык, стиль,
/// предвзятость, аудитория, репутация и частота выпусков.
/// </summary>
/// <remarks>
/// Издание — производная величина от <c>(worldSeed, ownerSeed, index)</c>: оно не хранит
/// изменяемого состояния и полностью восстанавливается генератором. В JSON попадает только
/// снимок полей (см. <see cref="MediaSaveState"/>), потому что между версиями каталога
/// формула имени может измениться.
/// </remarks>
public sealed record MediaOutlet
{
    /// <summary>Максимальная длина названия, символы.</summary>
    public const int MaxNameLength = 96;

    /// <summary>Максимальная длина текстового логотипа, символы.</summary>
    public const int MaxLogoLength = 32;

    /// <summary>Максимальная длина девиза, символы.</summary>
    public const int MaxMottoLength = 160;

    /// <summary>Минимальная частота выпусков, игровые секунды.</summary>
    public const long MinIntervalSeconds = 60L;

    /// <summary>Максимальная частота выпусков, игровые секунды (30 суток).</summary>
    public const long MaxIntervalSeconds = 2_592_000L;

    /// <summary>Стабильный детерминированный идентификатор издания.</summary>
    public required ulong Id { get; init; }

    /// <summary>Архетип издания.</summary>
    public required MediaOutletKind Kind { get; init; }

    /// <summary>Название для ленты и терминала.</summary>
    public required string Name { get; init; }

    /// <summary>Текстовый логотип (без внешних ассетов).</summary>
    public required string Logo { get; init; }

    /// <summary>Короткий девиз или слоган.</summary>
    public required string Motto { get; init; }

    /// <summary>Фракция-владелец.</summary>
    public required FactionId OwnerFaction { get; init; }

    /// <summary>Человекочитаемое имя владельца.</summary>
    public required string OwnerName { get; init; }

    /// <summary>Язык публикаций.</summary>
    public required MediaLanguage Language { get; init; }

    /// <summary>Предвзятость.</summary>
    public required MediaBias Bias { get; init; }

    /// <summary>Стиль и тон.</summary>
    public required MediaTone Tone { get; init; }

    /// <summary>Аудитория.</summary>
    public required MediaAudience Audience { get; init; }

    /// <summary>Дальность распространения.</summary>
    public required MediaReach Reach { get; init; }

    /// <summary>Политика проверки фактов.</summary>
    public required MediaVerificationPolicy VerificationPolicy { get; init; }

    /// <summary>Регион-якорь издания или <see langword="null"/> для галактического канала.</summary>
    public CosmicEventAddress? Region { get; init; }

    /// <summary>Репутация 0..100.</summary>
    public required int Reputation { get; init; }

    /// <summary>Доверие аудитории 0..100.</summary>
    public required int Trust { get; init; }

    /// <summary>Сенсационность 0..100.</summary>
    public required int Sensationalism { get; init; }

    /// <summary>Частота выпусков, игровые секунды.</summary>
    public required long PublicationIntervalSeconds { get; init; }

    /// <summary>Порог важности: события ниже него издание игнорирует (0..1000).</summary>
    public required int MinimumImportance { get; init; }

    /// <summary>Сид, из которого построено издание.</summary>
    public required ulong Seed { get; init; }

    /// <summary>Проверяет инварианты издания.</summary>
    /// <exception cref="ArgumentException">Если строки пусты или слишком длинны.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числа вне диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > MaxNameLength)
        {
            throw new ArgumentException("Название издания обязательно и не должно превышать 96 символов.", nameof(Name));
        }

        if (string.IsNullOrWhiteSpace(Logo) || Logo.Length > MaxLogoLength)
        {
            throw new ArgumentException("Логотип издания обязателен и не должен превышать 32 символа.", nameof(Logo));
        }

        if (string.IsNullOrWhiteSpace(Motto) || Motto.Length > MaxMottoLength)
        {
            throw new ArgumentException("Девиз издания обязателен и не должен превышать 160 символов.", nameof(Motto));
        }

        if (string.IsNullOrWhiteSpace(OwnerName))
        {
            throw new ArgumentException("Имя владельца издания обязательно.", nameof(OwnerName));
        }

        if (!Enum.IsDefined(typeof(MediaOutletKind), Kind)
            || !Enum.IsDefined(typeof(FactionId), OwnerFaction)
            || !Enum.IsDefined(typeof(MediaLanguage), Language)
            || !Enum.IsDefined(typeof(MediaBias), Bias)
            || !Enum.IsDefined(typeof(MediaTone), Tone)
            || !Enum.IsDefined(typeof(MediaAudience), Audience)
            || !Enum.IsDefined(typeof(MediaReach), Reach)
            || !Enum.IsDefined(typeof(MediaVerificationPolicy), VerificationPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Неизвестный архетип, фракция, язык или стиль издания.");
        }

        RequireRange(Reputation, 0, 100, nameof(Reputation));
        RequireRange(Trust, 0, 100, nameof(Trust));
        RequireRange(Sensationalism, 0, 100, nameof(Sensationalism));
        RequireRange(MinimumImportance, 0, 1000, nameof(MinimumImportance));
        if (PublicationIntervalSeconds < MinIntervalSeconds || PublicationIntervalSeconds > MaxIntervalSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(PublicationIntervalSeconds),
                PublicationIntervalSeconds,
                "Частота выпусков должна быть от 60 секунд до 30 суток.");
        }
    }

    private static void RequireRange(int value, int min, int max, string parameterName)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, $"Значение должно быть в диапазоне {min}..{max}.");
        }
    }
}