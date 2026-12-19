using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Media.Reader;

/// <summary>Словарная пара переводчика: исходное слово, инопланетная форма и помета.</summary>
/// <param name="Source">Русское слово.</param>
/// <param name="Alien">Инопланетная форма.</param>
/// <param name="Meaning">Помета переводчика.</param>
public sealed record MediaTranslationTerm(string Source, string Alien, string Meaning);

/// <summary>Результат перевода заголовка или короткой строки на инопланетный язык.</summary>
public sealed record MediaTranslationResult
{
    /// <summary>Исходный русский текст.</summary>
    public required string SourceText { get; init; }

    /// <summary>Инопланетное начертание с сохранением пунктуации и чисел.</summary>
    public required string AlienText { get; init; }

    /// <summary>Подстрочник по словарю (может быть пустым).</summary>
    public required string LiteralLine { get; init; }

    /// <summary>Название письменности.</summary>
    public required string ScriptName { get; init; }

    /// <summary>Минимальный уровень переводчика.</summary>
    public required int TranslatorTier { get; init; }

    /// <summary>Нужен ли игроку модуль-переводчик.</summary>
    public required bool NeedsTranslator { get; init; }

    /// <summary>Уверенность перевода 0..1.</summary>
    public required double Confidence01 { get; init; }

    /// <summary>Словарь встреченных слов (до 12).</summary>
    public required IReadOnlyList<MediaTranslationTerm> Glossary { get; init; }

    /// <summary>Готовая строка для карточки статьи.</summary>
    public required string SummaryLine { get; init; }
}

/// <summary>
/// Детерминированный переводчик инопланетных заголовков: словарь, транслитерация неизвестных
/// слов и оценка уверенности.
/// </summary>
/// <remarks>
/// <para>
/// Переводчик не претендует на настоящую лингвистику: он даёт устойчивое начертание, словарь
/// и честную оценку уверенности. Известные слова берутся из словаря языка, неизвестные —
/// транслитерируются тем же движком, что и режим оригинала, поэтому результат воспроизводим.
/// </para>
/// <para>
/// Внешних ассетов нет: только ASCII-графемы штатного шрифта. Системные часы, ГПСЧ, строковые
/// хеши и текущая культура не используются.
/// </para>
/// </remarks>
public static class MediaReaderTranslation
{
    /// <summary>Максимальное число словарных пар в результате.</summary>
    public const int MaxGlossary = 12;

    private static readonly Dictionary<MediaLanguage, Dictionary<string, string>> Lexicons = BuildLexicons();

    /// <summary>Переводит текст на инопланетный язык.</summary>
    /// <param name="text">Русский текст (может быть <see langword="null"/>).</param>
    /// <param name="seed">Сид статьи или издания.</param>
    /// <param name="language">Язык издания.</param>
    public static MediaTranslationResult Translate(string? text, ulong seed, MediaLanguage language)
    {
        MediaLanguageProfile profile = MediaLanguageCatalog.Find(language);
        string source = text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(source))
        {
            return new MediaTranslationResult
            {
                SourceText = string.Empty,
                AlienText = string.Empty,
                LiteralLine = string.Empty,
                ScriptName = profile.ScriptName,
                TranslatorTier = profile.TranslatorTier,
                NeedsTranslator = profile.TranslatorTier > 1,
                Confidence01 = 0.0,
                Glossary = Array.Empty<MediaTranslationTerm>(),
                SummaryLine = BuildSummary(profile, 0.0),
            };
        }

        Dictionary<string, string> lexicon = Lexicons[language];
        var alien = new StringBuilder(source.Length + 8);
        var glossary = new List<MediaTranslationTerm>(MaxGlossary);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int known = 0;
        int words = 0;
        int index = 0;
        int position = 0;
        while (position < source.Length)
        {
            char symbol = source[position];
            if (!char.IsLetterOrDigit(symbol))
            {
                alien.Append(symbol);
                position++;
                continue;
            }

            int start = position;
            while (position < source.Length)
            {
                char current = source[position];
                if (!char.IsLetterOrDigit(current) && current != '\'' && current != '-')
                {
                    break;
                }

                position++;
            }

            string word = source[start..position];
            string lower = word.ToLowerInvariant();
            string translated;
            if (lexicon.TryGetValue(lower, out string? knownForm))
            {
                known++;
                translated = knownForm;
            }
            else
            {
                translated = MediaReaderAlienText.Render(word, seed ^ ((ulong)(uint)index * 0x9E37_79B9_7F4A_7C15UL), language);
            }

            words++;
            if (translated.Length == 0)
            {
                translated = word;
            }

            if (char.IsUpper(word[0]))
            {
                translated = char.ToUpperInvariant(translated[0]) + translated[1..];
            }

            alien.Append(translated);
            if (glossary.Count < MaxGlossary && seen.Add(lower))
            {
                glossary.Add(new MediaTranslationTerm(
                    word,
                    translated,
                    knownForm != null ? "словарь" : "транслитерация"));
            }

            index++;
        }

        double ratio = words == 0 ? 0.0 : known / (double)words;
        double confidence = Math.Clamp(ratio * (profile.TranslatorTier > 1 ? 0.55 : 0.9), 0.0, 1.0);
        return new MediaTranslationResult
        {
            SourceText = source,
            AlienText = alien.ToString(),
            LiteralLine = BuildLiteral(glossary),
            ScriptName = profile.ScriptName,
            TranslatorTier = profile.TranslatorTier,
            NeedsTranslator = profile.TranslatorTier > 1,
            Confidence01 = confidence,
            Glossary = glossary.ToArray(),
            SummaryLine = BuildSummary(profile, confidence),
        };
    }

    /// <summary>Переводит строку и возвращает только начертание.</summary>
    /// <param name="text">Текст.</param>
    /// <param name="seed">Сид.</param>
    /// <param name="language">Язык.</param>
    public static string TranslateText(string? text, ulong seed, MediaLanguage language)
        => Translate(text, seed, language).AlienText;

    private static string BuildSummary(MediaLanguageProfile profile, double confidence)
    {
        int percent = (int)Math.Round(confidence * 100.0, MidpointRounding.AwayFromZero);
        string translator = profile.TranslatorTier > 1
            ? "переводчик ур. " + profile.TranslatorTier.ToString(CultureInfo.InvariantCulture) + " (нужен модуль)"
            : "переводчик ур. 1";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{profile.NativeName} · {profile.ScriptName} · {translator} · уверенность {percent}%");
    }

    private static string BuildLiteral(IReadOnlyList<MediaTranslationTerm> glossary)
    {
        if (glossary.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(128);
        for (int i = 0; i < glossary.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(glossary[i].Source).Append(" → ").Append(glossary[i].Alien);
            if (builder.Length > 240)
            {
                break;
            }
        }

        string line = builder.ToString();
        return line.Length <= 300 ? line : line[..299] + "…";
    }

    private static Dictionary<MediaLanguage, Dictionary<string, string>> BuildLexicons()
    {
        return new Dictionary<MediaLanguage, Dictionary<string, string>>
        {
            [MediaLanguage.Imperial] = Lexicon(
                "supernova", "war", "wanted", "ship", "station", "system", "silence", "ether",
                "light", "rumor", "retraction", "captain", "star", "sector", "fleet", "price"),
            [MediaLanguage.KeeperCant] = Lexicon(
                "aurex", "bellum", "quaes", "navis", "statio", "systema", "tacit", "aether",
                "lux", "fama", "revoc", "praefect", "stella", "sectio", "classis", "pretium"),
            [MediaLanguage.SyndicateCode] = Lexicon(
                "nova-s", "war-k", "seek", "hull", "dock", "grid", "hush", "wave",
                "glow", "whisper", "void-call", "cap", "ember", "zone", "pack", "rate"),
            [MediaLanguage.ArchitectLiturgical] = Lexicon(
                "ash-ka", "thal-war", "vor-seek", "shal-hull", "kal-dock", "mi-grid", "sil-hush", "ai-wave",
                "lu-glow", "sha-whisper", "un-call", "ka-cap", "zi-ember", "sek-zone", "cho-pack", "pra-rate"),
            [MediaLanguage.TradePidgin] = Lexicon(
                "nova", "war", "seek", "hull", "dock", "grid", "hush", "wave",
                "glow", "tell", "take-back", "cap", "star", "zone", "pack", "rate"),
            [MediaLanguage.ClanPidgin] = Lexicon(
                "nov", "wark", "grab", "hulk", "dock", "grid", "shut", "wave",
                "glow", "yarn", "back-out", "boss", "spark", "zone", "mob", "cost"),
            [MediaLanguage.MachineBinary] = Lexicon(
                "0x4E4F56", "0x574152", "0x5345454B", "0x48554C4C", "0x444F434B", "0x47524944",
                "0x48555348", "0x57415645", "0x474C4F57", "0x52554D4F52", "0x52455452", "0x43415054",
                "0x53544152", "0x5A4F4E45", "0x464C4545", "0x50524943"),
            [MediaLanguage.AlienChoir] = Lexicon(
                "oovah", "khara", "sehn", "vell", "dohm", "sira", "nhai", "aeth",
                "luma", "shae", "rhae", "kael", "issa", "zena", "chor", "pry"),
        };
    }

    private static Dictionary<string, string> Lexicon(
        string supernova,
        string war,
        string wanted,
        string ship,
        string station,
        string system,
        string silence,
        string ether,
        string light,
        string rumor,
        string retraction,
        string captain,
        string star,
        string sector,
        string fleet,
        string price)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["сверхновая"] = supernova,
            ["война"] = war,
            ["розыск"] = wanted,
            ["корабль"] = ship,
            ["станция"] = station,
            ["система"] = system,
            ["тишина"] = silence,
            ["эфир"] = ether,
            ["свет"] = light,
            ["слух"] = rumor,
            ["опровержение"] = retraction,
            ["капитан"] = captain,
            ["звезда"] = star,
            ["сектор"] = sector,
            ["флот"] = fleet,
            ["цена"] = price,
        };
    }
}