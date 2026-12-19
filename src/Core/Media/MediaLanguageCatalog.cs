using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Media;

/// <summary>
/// Профиль инопланетного языка: начертание, самоназвание, сложность перевода и образец речи.
/// </summary>
/// <remarks>
/// Профиль нужен и газете, и переводчику: он не содержит текстов статей, не зависит от культуры
/// и не меняет симуляцию. Сложность <see cref="TranslatorTier"/> задаёт, какой уровень
/// переводчика нужен игроку для уверенного чтения оригинала.
/// </remarks>
public sealed record MediaLanguageProfile
{
    /// <summary>Язык.</summary>
    public required MediaLanguage Language { get; init; }

    /// <summary>Название письменности и способа передачи.</summary>
    public required string ScriptName { get; init; }

    /// <summary>Самоназвание языка.</summary>
    public required string NativeName { get; init; }

    /// <summary>Минимальный уровень переводчика 1..3.</summary>
    public required int TranslatorTier { get; init; }

    /// <summary>Образец фразы для справочника переводчика.</summary>
    public required string SamplePhrase { get; init; }

    /// <summary>Короткая пометка о происхождении языка.</summary>
    public required string OriginNote { get; init; }

    /// <summary>Проверяет инварианты профиля.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень переводчика вне 1..3.</exception>
    public void Validate()
    {
        if (TranslatorTier is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(TranslatorTier), TranslatorTier, "Уровень переводчика должен быть 1..3.");
        }
    }
}

/// <summary>
/// Каталог профилей инопланетных языков: письменность, самоназвание и требуемый переводчик.
/// </summary>
public static class MediaLanguageCatalog
{
    private static readonly Dictionary<MediaLanguage, MediaLanguageProfile> Profiles = Build();

    /// <summary>Все профили в порядке перечисления.</summary>
    public static IReadOnlyList<MediaLanguageProfile> All { get; } =
        new ReadOnlyCollection<MediaLanguageProfile>(BuildList());

    /// <summary>Возвращает профиль языка.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если язык неизвестен.</exception>
    public static MediaLanguageProfile Find(MediaLanguage language)
    {
        if (!Profiles.TryGetValue(language, out MediaLanguageProfile? profile))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Неизвестный язык СМИ.");
        }

        return profile;
    }

    /// <summary>Минимальный уровень переводчика для языка.</summary>
    /// <param name="language">Язык.</param>
    public static int TranslatorTierOf(MediaLanguage language) => Find(language).TranslatorTier;

    /// <summary>Проверяет, что каталог покрывает все значения перечисления.</summary>
    public static bool Validate()
    {
        foreach (MediaLanguage language in Enum.GetValues<MediaLanguage>())
        {
            if (!Profiles.ContainsKey(language))
            {
                return false;
            }
        }

        return true;
    }

    private static List<MediaLanguageProfile> BuildList()
    {
        var list = new List<MediaLanguageProfile>(Profiles.Count);
        foreach (MediaLanguage language in Enum.GetValues<MediaLanguage>())
        {
            list.Add(Profiles[language]);
        }

        return list;
    }

    private static Dictionary<MediaLanguage, MediaLanguageProfile> Build()
    {
        return new Dictionary<MediaLanguage, MediaLanguageProfile>
        {
            [MediaLanguage.Imperial] = new()
            {
                Language = MediaLanguage.Imperial,
                ScriptName = "стандартная имперская латиница",
                NativeName = "общий",
                TranslatorTier = 1,
                SamplePhrase = "Свет зари над сектором",
                OriginNote = "Официальный язык Империи Зари и торговых коридоров.",
            },
            [MediaLanguage.KeeperCant] = new()
            {
                Language = MediaLanguage.KeeperCant,
                ScriptName = "канцелярские лигатуры",
                NativeName = "уставный говор",
                TranslatorTier = 2,
                SamplePhrase = "Протокол наблюдения не нарушен",
                OriginNote = "Сухой язык орденских архивов и приказов.",
            },
            [MediaLanguage.SyndicateCode] = new()
            {
                Language = MediaLanguage.SyndicateCode,
                ScriptName = "кодовая азбука сделок",
                NativeName = "шепот",
                TranslatorTier = 2,
                SamplePhrase = "Цена названа, долг записан",
                OriginNote = "Жаргон Синдиката Пустоты с обилием сокращений.",
            },
            [MediaLanguage.ArchitectLiturgical] = new()
            {
                Language = MediaLanguage.ArchitectLiturgical,
                ScriptName = "литургические витражи",
                NativeName = "слово зодчего",
                TranslatorTier = 3,
                SamplePhrase = "Камень помнит руку",
                OriginNote = "Язык Прихода Великого Архитектора, полный метафор.",
            },
            [MediaLanguage.TradePidgin] = new()
            {
                Language = MediaLanguage.TradePidgin,
                ScriptName = "фрахтовая скоропись",
                NativeName = "курс",
                TranslatorTier = 1,
                SamplePhrase = "Груз принят, трюм закрыт",
                OriginNote = "Упрощённый пиджин вольных торговцев.",
            },
            [MediaLanguage.ClanPidgin] = new()
            {
                Language = MediaLanguage.ClanPidgin,
                ScriptName = "грубые руны кланов",
                NativeName = "рык",
                TranslatorTier = 2,
                SamplePhrase = "Чужак платит или уходит",
                OriginNote = "Говор Ржавых и Свободных Кланов.",
            },
            [MediaLanguage.MachineBinary] = new()
            {
                Language = MediaLanguage.MachineBinary,
                ScriptName = "машинный протокол",
                NativeName = "поток",
                TranslatorTier = 3,
                SamplePhrase = "Пакет принят, контрольная сумма сходится",
                OriginNote = "Служебный язык дроидов, архивов и бухгалтерии.",
            },
            [MediaLanguage.AlienChoir] = new()
            {
                Language = MediaLanguage.AlienChoir,
                ScriptName = "хоровые созвучия",
                NativeName = "многослойный хор",
                TranslatorTier = 3,
                SamplePhrase = "Мы слышим свет между звёзд",
                OriginNote = "Язык далёких рас, где смысл несут созвучия.",
            },
        };
    }
}