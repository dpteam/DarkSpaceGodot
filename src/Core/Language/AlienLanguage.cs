using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>
/// Полный процедурный инопланетный язык: фонология, грамматика, лексикон, фразы,
/// письменность и голосовой профиль, выведенные из одного сида.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Generate(ulong,ulong)"/> трактует второй аргумент как финальный сид языка;
/// <see cref="GenerateForRace(ulong,RaceArchetype,int)"/> и <see cref="SeedFor"/> дают
/// согласованный с <c>RaceGenerator</c> сид расы. Один и тот же сид и архетип всегда дают
/// одинаковый язык; <see cref="Script"/> и числовые параметры <see cref="Voice"/> зависят
/// только от сида, чтобы шрифт и голос совпадали при повторной генерации.
/// </para>
/// <para>
/// Модуль автономен: без Godot, UI, сети, снимков и сохранений мира.
/// </para>
/// </remarks>
/// <param name="WorldSeed">Мировой сид вселенной (контекст).</param>
/// <param name="Seed">Финальный сид языка.</param>
/// <param name="Archetype">Архетип расы.</param>
/// <param name="RaceIndex">Индекс расы в галактике.</param>
/// <param name="Name">Alien-название языка.</param>
/// <param name="RussianName">Русское название наречия.</param>
/// <param name="Description">Русское описание языка.</param>
/// <param name="Phonology">Фонология.</param>
/// <param name="Grammar">Грамматика.</param>
/// <param name="Lexicon">Лексикон.</param>
/// <param name="Phrases">Базовые фразы с фонемными строками.</param>
/// <param name="Script">Письменность.</param>
/// <param name="Voice">Голосовой профиль.</param>
public sealed record AlienLanguage(
    ulong WorldSeed,
    ulong Seed,
    RaceArchetype Archetype,
    int RaceIndex,
    string Name,
    string RussianName,
    string Description,
    AlienPhonology Phonology,
    AlienGrammar Grammar,
    AlienLexicon Lexicon,
    IReadOnlyList<AlienPhrase> Phrases,
    AlienScript Script,
    AlienVoiceProfile Voice)
{
    /// <summary>Число обязательных фраз языка.</summary>
    public const int PhraseCount = 5;

    /// <summary>Генерирует язык по мировому и финальному сиду; архетип выводится из сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="languageSeed">Финальный сид языка.</param>
    public static AlienLanguage Generate(ulong worldSeed, ulong languageSeed)
    {
        RaceArchetype archetype = AlienLanguageCatalog.PickArchetype(
            AlienLanguageSeeds.For(languageSeed, AlienSeedPurpose.ArchetypePick, 0UL, 0L, 0));
        int raceIndex = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(languageSeed, AlienSeedPurpose.ArchetypePick, 1UL, 0L, 0),
            0,
            64);
        return Generate(worldSeed, languageSeed, archetype, raceIndex);
    }

    /// <summary>Генерирует язык по мировому сиду, финальному сиду и архетипу расы.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="languageSeed">Финальный сид языка.</param>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы в галактике.</param>
    public static AlienLanguage Generate(
        ulong worldSeed,
        ulong languageSeed,
        RaceArchetype archetype,
        int raceIndex = 0)
    {
        int safeIndex = raceIndex < 0 ? 0 : raceIndex;
        AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(archetype);
        AlienPhonology phonology = AlienPhonology.Generate(languageSeed, archetype);
        AlienGrammar grammar = AlienGrammar.Generate(languageSeed, phonology, archetype);
        AlienLexicon lexicon = AlienLexicon.Generate(languageSeed, phonology, archetype);
        IReadOnlyList<AlienPhrase> phrases = AlienPhraseGenerator.Generate(lexicon, grammar);
        AlienScript script = AlienScript.Generate(languageSeed);
        AlienVoiceProfile voice = AlienVoiceProfile.Generate(languageSeed) with
        {
            Phonology = phonology,
            Articulation = profile.Articulation,
        };

        var withPhonemes = new List<AlienPhrase>(phrases.Count);
        foreach (AlienPhrase phrase in phrases)
        {
            withPhonemes.Add(phrase with { Phonemes = voice.SpeakableText(phrase.Alien) });
        }

        AlienName languageName = lexicon.Name(
            AlienNameKind.Language,
            AlienLanguageSeeds.Range(
                AlienLanguageSeeds.For(languageSeed, AlienSeedPurpose.NamePick, 0UL, 0L, 0),
                0,
                Math.Max(1, lexicon.NamesOf(AlienNameKind.Language).Count)));
        string russianName = profile.RussianNameTemplate + " «" + languageName.Alien + "»";
        string description =
            $"{profile.RussianLabel}: {DescribeWordOrder(grammar.WordOrder)}, " +
            $"{DescribeCases(grammar.Cases)}, {phonology.Consonants.Count} согласных и " +
            $"{phonology.Vowels.Count} гласных.";

        var language = new AlienLanguage(
            worldSeed,
            languageSeed,
            archetype,
            safeIndex,
            languageName.Alien,
            russianName,
            description,
            phonology,
            grammar,
            lexicon,
            withPhonemes.AsReadOnly(),
            script,
            voice);
        language.Validate();
        return language;
    }

    /// <summary>Генерирует язык для расы по её архетипу и индексу.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы в галактике.</param>
    public static AlienLanguage GenerateForRace(ulong worldSeed, RaceArchetype archetype, int raceIndex)
        => Generate(worldSeed, SeedFor(worldSeed, archetype, raceIndex), archetype, raceIndex);

    /// <summary>Генерирует язык для расы из <c>RaceGenerator</c> (сид расы уже известен).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="race">Данные расы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="race"/> равен <see langword="null"/>.</exception>
    public static AlienLanguage Generate(ulong worldSeed, RaceData race)
    {
        ArgumentNullException.ThrowIfNull(race);
        ulong seed = SeedHelper.Combine(race.Seed, SeedHelper.FromString("language"));
        return Generate(worldSeed, seed, race.Archetype, 0);
    }

    /// <summary>Вычисляет согласованный с <c>RaceGenerator</c> финальный сид языка расы.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы в галактике.</param>
    public static ulong SeedFor(ulong worldSeed, RaceArchetype archetype, int raceIndex)
        => AlienLanguageSeeds.ForRace(worldSeed, archetype, raceIndex);

    /// <summary>Проверяет инварианты языка.</summary>
    /// <exception cref="AlienLanguageException">Если язык некорректен.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(RussianName))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Название языка не должно быть пустым.");
        }

        Phonology.Validate();
        Grammar.Validate();
        Lexicon.Validate();
        Script.Validate();
        Voice.Validate();

        if (Script.Seed != Seed)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Сид письменности не совпадает с сидом языка.");
        }

        if (Voice.Seed != Seed)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Сид голоса не совпадает с сидом языка.");
        }

        if (Phrases.Count != PhraseCount)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Ожидалось {PhraseCount} фраз, найдено {Phrases.Count}.");
        }

        var kinds = new HashSet<AlienPhraseKind>();
        foreach (AlienPhrase phrase in Phrases)
        {
            if (!kinds.Add(phrase.Kind) || string.IsNullOrWhiteSpace(phrase.Alien))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Повторная или пустая фраза: {phrase.Kind}.");
            }
        }

        foreach (AlienRoot root in Lexicon.Roots)
        {
            if (!Phonology.IsValidWord(root.Form))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidWord,
                    $"Корень «{root.Form}» не соответствует фонологии языка.");
            }
        }
    }

    /// <summary>Возвращает фразу по виду.</summary>
    /// <param name="kind">Вид фразы.</param>
    /// <exception cref="AlienLanguageException">Если фразы нет.</exception>
    public AlienPhrase Phrase(AlienPhraseKind kind)
    {
        foreach (AlienPhrase phrase in Phrases)
        {
            if (phrase.Kind == kind)
            {
                return phrase;
            }
        }

        throw AlienLanguageMessages.Exception(
            AlienErrorCode.InvalidParameter,
            $"Фраза {kind} отсутствует в языке.");
    }

    /// <summary>Транскрибирует фразу в глифы письменности.</summary>
    /// <param name="kind">Вид фразы.</param>
    /// <param name="variantIndex">Индекс варианта начертания.</param>
    public AlienTranscription Transcribe(AlienPhraseKind kind, int variantIndex = 0)
        => Script.Transcribe(Phrase(kind).Alien, variantIndex);

    /// <summary>Возвращает стабильную подпись языка для тестов детерминизма.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(512);
        builder.Append(Seed);
        builder.Append('|');
        builder.Append((int)Archetype);
        builder.Append('|');
        builder.Append(Name);
        builder.Append('|');
        builder.Append(Phonology.Signature());
        builder.Append('|');
        builder.Append((int)Grammar.WordOrder);
        builder.Append('|');
        builder.Append((int)Grammar.Cases);
        builder.Append('|');
        foreach (AlienRoot root in Lexicon.Roots)
        {
            builder.Append(root.Form);
            builder.Append(',');
        }

        builder.Append('|');
        foreach (AlienPhrase phrase in Phrases)
        {
            builder.Append(phrase.Alien);
            builder.Append(';');
        }

        builder.Append('|');
        builder.Append(Script.Signature());
        builder.Append('|');
        builder.Append(Voice.PitchHz.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(Voice.Speed.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    private static string DescribeWordOrder(AlienWordOrder order) => order switch
    {
        AlienWordOrder.SubjectVerbObject => "порядок S-V-O",
        AlienWordOrder.SubjectObjectVerb => "порядок S-O-V",
        AlienWordOrder.VerbSubjectObject => "порядок V-S-O",
        AlienWordOrder.VerbObjectSubject => "порядок V-O-S",
        AlienWordOrder.ObjectSubjectVerb => "порядок O-S-V",
        AlienWordOrder.ObjectVerbSubject => "порядок O-V-S",
        _ => "порядок слов неизвестен",
    };

    private static string DescribeCases(AlienCaseSystem cases) => cases switch
    {
        AlienCaseSystem.None => "без падежей",
        AlienCaseSystem.NominativeAccusative => "номинатив-аккузатив",
        AlienCaseSystem.ErgativeAbsolutive => "эргатив-абсолютив",
        AlienCaseSystem.ActiveStative => "актив-статив",
        AlienCaseSystem.SuffixChain => "цепочка суффиксов",
        _ => "падежная система неизвестна",
    };
}