using System;
using System.Globalization;

namespace DarkSpace.Core.Clans;

/// <summary>Правила нормализации и проверки тега клана.</summary>
/// <remarks>
/// Тег состоит из 2–5 символов: латинские или кириллические буквы и цифры. Нормализуется
/// в верхний регистр инвариантной культуры; пробелы и знаки препинания запрещены.
/// </remarks>
public static class ClanTagRules
{
    /// <summary>Минимальная длина тега.</summary>
    public const int MinLength = 2;

    /// <summary>Максимальная длина тега.</summary>
    public const int MaxLength = 5;

    /// <summary>Проверяет и нормализует тег клана.</summary>
    /// <param name="input">Исходная строка тега.</param>
    /// <param name="normalized">Нормализованный тег в верхнем регистре или пустая строка.</param>
    /// <returns><see langword="true"/>, если тег валиден.</returns>
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string trimmed = input.Trim();
        if (trimmed.Length < MinLength || trimmed.Length > MaxLength)
        {
            return false;
        }

        Span<char> buffer = stackalloc char[trimmed.Length];
        for (int i = 0; i < trimmed.Length; i++)
        {
            char upper = char.ToUpperInvariant(trimmed[i]);
            if (!IsAllowedTagChar(upper))
            {
                return false;
            }

            buffer[i] = upper;
        }

        normalized = new string(buffer);
        return true;
    }

    /// <summary>Проверяет, валиден ли тег клана.</summary>
    /// <param name="input">Проверяемая строка.</param>
    public static bool IsValid(string? input) => TryNormalize(input, out _);

    /// <summary>Проверяет допустимость нормализованного символа тега.</summary>
    private static bool IsAllowedTagChar(char c)
        => (c >= 'A' && c <= 'Z')
            || (c >= 'А' && c <= 'Я')
            || c == 'Ё'
            || (c >= '0' && c <= '9');
}

/// <summary>Нормализация hex-цветов эмблемы клана.</summary>
public static class ClanColorRules
{
    /// <summary>Цвет по умолчанию для основного цвета эмблемы.</summary>
    public const string DefaultPrimaryColor = "#C8A24A";

    /// <summary>Цвет по умолчанию для дополнительного цвета эмблемы.</summary>
    public const string DefaultSecondaryColor = "#1E2430";

    /// <summary>
    /// Нормализует цвет к виду <c>#RRGGBB</c> в верхнем регистре. Принимает <c>#RGB</c>,
    /// <c>#RRGGBB</c> и варианты без ведущего <c>#</c>.
    /// </summary>
    /// <param name="input">Исходная строка цвета.</param>
    /// <param name="normalized">Нормализованный цвет или пустая строка.</param>
    /// <returns><see langword="true"/>, если цвет корректен.</returns>
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string value = input.Trim();
        if (value.StartsWith('#'))
        {
            value = value.Substring(1);
        }

        if (value.Length != 3 && value.Length != 6)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            if (!Uri.IsHexDigit(value[i]))
            {
                return false;
            }
        }

        if (value.Length == 3)
        {
            char r = char.ToUpperInvariant(value[0]);
            char g = char.ToUpperInvariant(value[1]);
            char b = char.ToUpperInvariant(value[2]);
            normalized = string.Create(CultureInfo.InvariantCulture, $"#{r}{r}{g}{g}{b}{b}");
            return true;
        }

        normalized = "#" + value.ToUpperInvariant();
        return true;
    }

    /// <summary>Проверяет корректность hex-цвета.</summary>
    /// <param name="input">Проверяемая строка.</param>
    public static bool IsValid(string? input) => TryNormalize(input, out _);
}

/// <summary>Эмблема клана: глиф, основные и дополнительные цвета, девиз.</summary>
public sealed class ClanEmblem
{
    /// <summary>Создаёт эмблему по умолчанию (звезда, золото и тёмно-синий).</summary>
    public ClanEmblem()
    {
    }

    /// <summary>Создаёт эмблему с заданными полями.</summary>
    /// <param name="glyph">Глиф эмблемы.</param>
    /// <param name="primaryColor">Основной цвет.</param>
    /// <param name="secondaryColor">Дополнительный цвет.</param>
    /// <param name="motto">Девиз клана.</param>
    public ClanEmblem(string glyph, string primaryColor, string secondaryColor, string motto = "")
    {
        Glyph = glyph;
        PrimaryColor = primaryColor;
        SecondaryColor = secondaryColor;
        Motto = motto;
    }

    /// <summary>Глиф эмблемы (например, «★» или «⚔»).</summary>
    public string Glyph { get; set; } = "★";

    /// <summary>Основной цвет в формате <c>#RRGGBB</c>.</summary>
    public string PrimaryColor { get; set; } = ClanColorRules.DefaultPrimaryColor;

    /// <summary>Дополнительный цвет в формате <c>#RRGGBB</c>.</summary>
    public string SecondaryColor { get; set; } = ClanColorRules.DefaultSecondaryColor;

    /// <summary>Девиз клана (необязателен).</summary>
    public string Motto { get; set; } = string.Empty;

    /// <summary>Создаёт нормализованную копию эмблемы или возвращает ошибку.</summary>
    /// <param name="glyph">Глиф эмблемы.</param>
    /// <param name="primaryColor">Основной цвет.</param>
    /// <param name="secondaryColor">Дополнительный цвет.</param>
    /// <param name="motto">Девиз (может быть пустым).</param>
    /// <param name="emblem">Нормализованная эмблема или <see langword="null"/>.</param>
    /// <param name="error">Код ошибки при отказе.</param>
    /// <returns><see langword="true"/>, если эмблема корректна.</returns>
    public static bool TryCreate(
        string? glyph,
        string? primaryColor,
        string? secondaryColor,
        string? motto,
        out ClanEmblem? emblem,
        out ClanErrorCode error)
    {
        emblem = null;
        error = ClanErrorCode.None;

        string normalizedGlyph = glyph?.Trim() ?? string.Empty;
        if (normalizedGlyph.Length == 0 || normalizedGlyph.Length > 4 || ContainsControlOrWhitespace(normalizedGlyph))
        {
            error = ClanErrorCode.EmblemInvalid;
            return false;
        }

        if (!ClanColorRules.TryNormalize(primaryColor, out string primary)
            || !ClanColorRules.TryNormalize(secondaryColor, out string secondary))
        {
            error = ClanErrorCode.EmblemInvalid;
            return false;
        }

        string normalizedMotto = motto?.Trim() ?? string.Empty;
        if (normalizedMotto.Length > ClanRules.MaxMottoLength || ContainsControl(normalizedMotto))
        {
            error = ClanErrorCode.MottoInvalid;
            return false;
        }

        emblem = new ClanEmblem(normalizedGlyph, primary, secondary, normalizedMotto);
        return true;
    }

    /// <summary>Проверяет и нормализует текущие поля эмблемы на месте.</summary>
    /// <param name="error">Код ошибки при отказе.</param>
    /// <returns><see langword="true"/>, если эмблема корректна и нормализована.</returns>
    public bool TryNormalize(out ClanErrorCode error)
    {
        if (!TryCreate(Glyph, PrimaryColor, SecondaryColor, Motto, out ClanEmblem? normalized, out error)
            || normalized is null)
        {
            return false;
        }

        Glyph = normalized.Glyph;
        PrimaryColor = normalized.PrimaryColor;
        SecondaryColor = normalized.SecondaryColor;
        Motto = normalized.Motto;
        return true;
    }

    /// <summary>Создаёт глубокую копию эмблемы.</summary>
    public ClanEmblem Clone() => new(Glyph, PrimaryColor, SecondaryColor, Motto);

    private static bool ContainsControlOrWhitespace(string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsControl(string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            if (char.IsControl(value[i]) && value[i] != '\n' && value[i] != '\r')
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Общие лимиты и константы кланового модуля Phase 0.</summary>
public static class ClanRules
{
    /// <summary>Базовый лимит участников клана без улучшений.</summary>
    public const int BaseMemberLimit = 16;

    /// <summary>Максимальный лимит участников с учётом всех улучшений.</summary>
    public const int MaxMemberLimit = 28;

    /// <summary>Базовое число слотов общего склада.</summary>
    public const int BaseStorageSlots = 12;

    /// <summary>Базовый лимит веса общего склада, кг.</summary>
    public const double BaseStorageWeightKg = 300.0;

    /// <summary>Минимальная длина названия клана.</summary>
    public const int MinNameLength = 2;

    /// <summary>Максимальная длина названия клана.</summary>
    public const int MaxNameLength = 40;

    /// <summary>Максимальная длина описания клана.</summary>
    public const int MaxDescriptionLength = 400;

    /// <summary>Максимальная длина девиза.</summary>
    public const int MaxMottoLength = 80;

    /// <summary>Максимальная длина имени игрока.</summary>
    public const int MaxDisplayNameLength = 32;

    /// <summary>Максимальная длина сообщения чата.</summary>
    public const int MaxChatMessageLength = 240;

    /// <summary>Максимальное число хранимых сообщений чата.</summary>
    public const int MaxChatMessages = 100;

    /// <summary>Максимальная длина примечания в журнале/резерве/заявке.</summary>
    public const int MaxNoteLength = 160;

    /// <summary>Максимальное число записей журнала казны.</summary>
    public const int MaxTreasuryJournalEntries = 200;

    /// <summary>Максимальное число ожидающих приглашений в одном клане.</summary>
    public const int MaxPendingInvites = 30;

    /// <summary>Максимальное число ожидающих заявок в одном клане.</summary>
    public const int MaxPendingApplications = 30;

    /// <summary>Максимальное число активных (незавершённых) целей в одном клане.</summary>
    public const int MaxActiveGoals = 8;

    /// <summary>Максимальное число баз (ссылок на контейнеры) в одном клане.</summary>
    public const int MaxBases = 8;

    /// <summary>Максимальное число резервов склада в одном клане.</summary>
    public const int MaxReserves = 100;

    /// <summary>Максимальное число активных (незавершённых) сходок в одном клане.</summary>
    public const int MaxActiveMeetings = 8;

    /// <summary>Длина кода приглашения.</summary>
    public const int JoinCodeLength = 6;

    /// <summary>Алфавит кода приглашения (без похожих символов 0/O, 1/I).</summary>
    public const string JoinCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Максимальная сумма кредитов в казне клана.</summary>
    public const long MaxTreasuryCredits = 1_000_000_000_000L;

    /// <summary>Максимальное количество одного ресурса в казне или на складе.</summary>
    public const long MaxResourceAmount = 1_000_000_000L;

    /// <summary>Максимальное количество очков клана.</summary>
    public const long MaxClanPoints = 1_000_000_000L;

    /// <summary>Максимальный счёт войны/сходки.</summary>
    public const long MaxScore = 1_000_000_000L;

    /// <summary>Сколько кредитов даёт одно очко клана при взносе.</summary>
    public const long CreditsPerPoint = 100L;

    /// <summary>Длительность приглашения по умолчанию (сутки при 60 тиках/с).</summary>
    public const long DefaultInviteDurationTicks = 5_184_000L;

    /// <summary>Длительность заявки по умолчанию (семь суток при 60 тиках/с).</summary>
    public const long DefaultApplicationDurationTicks = 36_288_000L;

    /// <summary>Погрешность сравнения веса склада.</summary>
    public const double WeightEpsilon = 1e-9;

    /// <summary>Ограничивает тик неотрицательным значением.</summary>
    /// <param name="tick">Игровой тик.</param>
    public static long ClampTick(long tick) => tick < 0L ? 0L : tick;

    /// <summary>Безопасно складывает тики/счётчики с насыщением к <see cref="long.MaxValue"/>.</summary>
    /// <param name="left">Первое значение.</param>
    /// <param name="right">Второе значение.</param>
    public static long SafeAdd(long left, long right)
    {
        if (left < 0L)
        {
            left = 0L;
        }

        if (right <= 0L)
        {
            return left;
        }

        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }

    /// <summary>Обрезает строку до максимальной длины без исключения.</summary>
    /// <param name="value">Исходная строка или <see langword="null"/>.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    public static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || maxLength <= 0)
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value.Substring(0, maxLength);
    }

    /// <summary>Проверяет, что строка непустая после обрезки пробелов и укладывается в лимит.</summary>
    /// <param name="value">Проверяемая строка.</param>
    /// <param name="minLength">Минимальная длина.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    /// <param name="normalized">Нормализованная строка (trim) или пустая.</param>
    public static bool TryNormalizeText(string? value, int minLength, int maxLength, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return minLength <= 0;
        }

        string trimmed = value.Trim();
        if (trimmed.Length < minLength || trimmed.Length > maxLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            if (char.IsControl(trimmed[i]))
            {
                return false;
            }
        }

        normalized = trimmed;
        return true;
    }
}
