using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Language;

/// <summary>Архетипный профиль языка: связывает расу с фонологией, письмом и голосом.</summary>
/// <param name="Archetype">Архетип расы.</param>
/// <param name="RussianLabel">Русская подпись для UI и документации.</param>
/// <param name="MinConsonants">Минимум согласных в инвентаре.</param>
/// <param name="MaxConsonants">Максимум согласных в инвентаре.</param>
/// <param name="MinVowels">Минимум гласных в инвентаре.</param>
/// <param name="MaxVowels">Максимум гласных в инвентаре.</param>
/// <param name="PreferredKinds">Предпочитаемые артикуляционные классы (получают дополнительный вес).</param>
/// <param name="AvoidedKinds">Избегаемые классы (исключаются из кандидатов, если возможно).</param>
/// <param name="Tones">Допустимые тональные системы.</param>
/// <param name="Stresses">Допустимые системы ударения.</param>
/// <param name="Styles">Предпочитаемые стили письменности.</param>
/// <param name="MinSyllables">Минимум слогов в корне.</param>
/// <param name="MaxSyllables">Максимум слогов в корне.</param>
/// <param name="ClusterChance">Вероятность разрешить кластеры согласных (0…1).</param>
/// <param name="VowelLengthChance">Вероятность долгих гласных (0…1).</param>
/// <param name="VoiceCharacters">Допустимые характеры голоса.</param>
/// <param name="Articulation">Тип артикуляции для формантного синтеза.</param>
/// <param name="WordOrders">Допустимые порядки слов.</param>
/// <param name="CaseSystems">Допустимые падежные системы.</param>
/// <param name="AdjectiveOrders">Допустимый порядок прилагательных.</param>
/// <param name="RussianNameTemplate">Русский шаблон названия наречия (без названия).</param>
public sealed record AlienArchetypeProfile(
    RaceArchetype Archetype,
    string RussianLabel,
    int MinConsonants,
    int MaxConsonants,
    int MinVowels,
    int MaxVowels,
    IReadOnlyList<AlienPhonemeKind> PreferredKinds,
    IReadOnlyList<AlienPhonemeKind> AvoidedKinds,
    IReadOnlyList<AlienToneSystem> Tones,
    IReadOnlyList<AlienStressSystem> Stresses,
    IReadOnlyList<AlienGlyphStyle> Styles,
    int MinSyllables,
    int MaxSyllables,
    float ClusterChance,
    float VowelLengthChance,
    IReadOnlyList<AlienVoiceCharacter> VoiceCharacters,
    AlienVoiceArticulation Articulation,
    IReadOnlyList<AlienWordOrder> WordOrders,
    IReadOnlyList<AlienCaseSystem> CaseSystems,
    IReadOnlyList<AlienAdjectiveOrder> AdjectiveOrders,
    string RussianNameTemplate);

/// <summary>Детерминированный каталог архетипных профилей языков (8 рас).</summary>
public static class AlienLanguageCatalog
{
    private static readonly AlienArchetypeProfile[] ProfilesValue =
    {
        new(
            RaceArchetype.Human,
            "Люди",
            12,
            16,
            4,
            6,
            new[] { AlienPhonemeKind.Plosive, AlienPhonemeKind.Fricative, AlienPhonemeKind.Liquid },
            Array.Empty<AlienPhonemeKind>(),
            new[] { AlienToneSystem.None, AlienToneSystem.Register },
            new[] { AlienStressSystem.Initial, AlienStressSystem.Penultimate, AlienStressSystem.WeightBased },
            new[] { AlienGlyphStyle.Strokes, AlienGlyphStyle.Runic, AlienGlyphStyle.Geometric },
            1,
            3,
            0.45f,
            0.45f,
            new[] { AlienVoiceCharacter.Neutral, AlienVoiceCharacter.Resonant, AlienVoiceCharacter.Growl },
            AlienVoiceArticulation.Humanlike,
            new[]
            {
                AlienWordOrder.SubjectVerbObject,
                AlienWordOrder.SubjectObjectVerb,
                AlienWordOrder.VerbSubjectObject,
            },
            new[] { AlienCaseSystem.None, AlienCaseSystem.NominativeAccusative, AlienCaseSystem.SuffixChain },
            new[] { AlienAdjectiveOrder.Before, AlienAdjectiveOrder.After },
            "Наречие"),
        new(
            RaceArchetype.Reptilian,
            "Рептилоиды",
            13,
            17,
            4,
            6,
            new[] { AlienPhonemeKind.Fricative, AlienPhonemeKind.Nasal, AlienPhonemeKind.Liquid },
            new[] { AlienPhonemeKind.Click },
            new[] { AlienToneSystem.None, AlienToneSystem.Contour },
            new[] { AlienStressSystem.Final, AlienStressSystem.WeightBased },
            new[] { AlienGlyphStyle.Cuneiform, AlienGlyphStyle.ArcWire, AlienGlyphStyle.Geometric },
            1,
            3,
            0.6f,
            0.35f,
            new[] { AlienVoiceCharacter.Growl, AlienVoiceCharacter.Resonant, AlienVoiceCharacter.Whisper },
            AlienVoiceArticulation.Wide,
            new[]
            {
                AlienWordOrder.SubjectObjectVerb,
                AlienWordOrder.ObjectVerbSubject,
                AlienWordOrder.VerbObjectSubject,
            },
            new[] { AlienCaseSystem.ErgativeAbsolutive, AlienCaseSystem.SuffixChain },
            new[] { AlienAdjectiveOrder.After },
            "Шипящее наречие"),
        new(
            RaceArchetype.Insectoid,
            "Насекомообразные",
            14,
            18,
            3,
            5,
            new[] { AlienPhonemeKind.Click, AlienPhonemeKind.Affricate, AlienPhonemeKind.Plosive },
            new[] { AlienPhonemeKind.Liquid },
            new[] { AlienToneSystem.None, AlienToneSystem.Register, AlienToneSystem.Contour },
            new[] { AlienStressSystem.Initial, AlienStressSystem.Final },
            new[] { AlienGlyphStyle.DotMatrix, AlienGlyphStyle.Geometric, AlienGlyphStyle.Cuneiform },
            1,
            2,
            0.7f,
            0.2f,
            new[] { AlienVoiceCharacter.Click, AlienVoiceCharacter.Buzz, AlienVoiceCharacter.Neutral },
            AlienVoiceArticulation.Mandible,
            new[]
            {
                AlienWordOrder.VerbSubjectObject,
                AlienWordOrder.VerbObjectSubject,
                AlienWordOrder.SubjectVerbObject,
            },
            new[] { AlienCaseSystem.ActiveStative, AlienCaseSystem.SuffixChain, AlienCaseSystem.None },
            new[] { AlienAdjectiveOrder.After },
            "Кликовое наречие"),
        new(
            RaceArchetype.EnergyBeing,
            "Энергетические сущности",
            8,
            12,
            6,
            6,
            new[] { AlienPhonemeKind.Vowel, AlienPhonemeKind.Approximant, AlienPhonemeKind.Liquid },
            new[] { AlienPhonemeKind.Plosive, AlienPhonemeKind.Click },
            new[] { AlienToneSystem.Contour, AlienToneSystem.Chant, AlienToneSystem.Register },
            new[] { AlienStressSystem.PitchAccent, AlienStressSystem.Final, AlienStressSystem.None },
            new[] { AlienGlyphStyle.Flowing, AlienGlyphStyle.ArcWire },
            1,
            3,
            0.2f,
            0.9f,
            new[] { AlienVoiceCharacter.Chant, AlienVoiceCharacter.Warble, AlienVoiceCharacter.Whisper },
            AlienVoiceArticulation.Membrane,
            new[]
            {
                AlienWordOrder.VerbSubjectObject,
                AlienWordOrder.SubjectVerbObject,
                AlienWordOrder.ObjectSubjectVerb,
            },
            new[] { AlienCaseSystem.None, AlienCaseSystem.ActiveStative },
            new[] { AlienAdjectiveOrder.Before },
            "Певучее наречие"),
        new(
            RaceArchetype.Cyborg,
            "Киборги",
            13,
            17,
            4,
            6,
            new[] { AlienPhonemeKind.Plosive, AlienPhonemeKind.Fricative, AlienPhonemeKind.Affricate },
            new[] { AlienPhonemeKind.Click },
            new[] { AlienToneSystem.None, AlienToneSystem.Register },
            new[] { AlienStressSystem.Initial, AlienStressSystem.Penultimate },
            new[] { AlienGlyphStyle.Geometric, AlienGlyphStyle.Strokes, AlienGlyphStyle.DotMatrix },
            1,
            3,
            0.65f,
            0.1f,
            new[] { AlienVoiceCharacter.Neutral, AlienVoiceCharacter.Buzz, AlienVoiceCharacter.Resonant },
            AlienVoiceArticulation.Synthetic,
            new[]
            {
                AlienWordOrder.SubjectVerbObject,
                AlienWordOrder.SubjectObjectVerb,
                AlienWordOrder.VerbSubjectObject,
            },
            new[] { AlienCaseSystem.SuffixChain, AlienCaseSystem.NominativeAccusative },
            new[] { AlienAdjectiveOrder.Before },
            "Машинное наречие"),
        new(
            RaceArchetype.Synthetic,
            "Синтетики",
            12,
            16,
            4,
            6,
            new[] { AlienPhonemeKind.Plosive, AlienPhonemeKind.Fricative, AlienPhonemeKind.Nasal },
            new[] { AlienPhonemeKind.Click, AlienPhonemeKind.Trill },
            new[] { AlienToneSystem.None, AlienToneSystem.Register },
            new[] { AlienStressSystem.Penultimate, AlienStressSystem.WeightBased },
            new[] { AlienGlyphStyle.DotMatrix, AlienGlyphStyle.Geometric },
            1,
            3,
            0.5f,
            0.15f,
            new[] { AlienVoiceCharacter.Neutral, AlienVoiceCharacter.Buzz, AlienVoiceCharacter.Whisper },
            AlienVoiceArticulation.Synthetic,
            new[]
            {
                AlienWordOrder.SubjectObjectVerb,
                AlienWordOrder.SubjectVerbObject,
                AlienWordOrder.ObjectVerbSubject,
            },
            new[] { AlienCaseSystem.SuffixChain, AlienCaseSystem.None },
            new[] { AlienAdjectiveOrder.Before, AlienAdjectiveOrder.After },
            "Дискретное наречие"),
        new(
            RaceArchetype.Amphibious,
            "Амфибии",
            12,
            16,
            5,
            6,
            new[] { AlienPhonemeKind.Nasal, AlienPhonemeKind.Liquid, AlienPhonemeKind.Vowel },
            new[] { AlienPhonemeKind.Click, AlienPhonemeKind.Affricate },
            new[] { AlienToneSystem.None, AlienToneSystem.Chant },
            new[] { AlienStressSystem.Penultimate, AlienStressSystem.PitchAccent },
            new[] { AlienGlyphStyle.Flowing, AlienGlyphStyle.ArcWire, AlienGlyphStyle.Runic },
            1,
            3,
            0.35f,
            0.7f,
            new[] { AlienVoiceCharacter.Chant, AlienVoiceCharacter.Resonant, AlienVoiceCharacter.Warble },
            AlienVoiceArticulation.Wide,
            new[]
            {
                AlienWordOrder.SubjectVerbObject,
                AlienWordOrder.VerbObjectSubject,
                AlienWordOrder.ObjectSubjectVerb,
            },
            new[] { AlienCaseSystem.NominativeAccusative, AlienCaseSystem.None },
            new[] { AlienAdjectiveOrder.After },
            "Хоровое наречие"),
        new(
            RaceArchetype.Fungoid,
            "Грибоиды",
            13,
            17,
            4,
            5,
            new[] { AlienPhonemeKind.Fricative, AlienPhonemeKind.Nasal, AlienPhonemeKind.Affricate },
            new[] { AlienPhonemeKind.Click },
            new[] { AlienToneSystem.None, AlienToneSystem.Register, AlienToneSystem.Contour },
            new[] { AlienStressSystem.Initial, AlienStressSystem.WeightBased },
            new[] { AlienGlyphStyle.Cuneiform, AlienGlyphStyle.Flowing, AlienGlyphStyle.Runic },
            1,
            3,
            0.75f,
            0.25f,
            new[] { AlienVoiceCharacter.Whisper, AlienVoiceCharacter.Resonant, AlienVoiceCharacter.Warble },
            AlienVoiceArticulation.Dual,
            new[]
            {
                AlienWordOrder.SubjectObjectVerb,
                AlienWordOrder.ObjectVerbSubject,
                AlienWordOrder.SubjectVerbObject,
            },
            new[] { AlienCaseSystem.ErgativeAbsolutive, AlienCaseSystem.ActiveStative },
            new[] { AlienAdjectiveOrder.After },
            "Мицелиальное наречие"),
    };

    private static readonly IReadOnlyList<AlienArchetypeProfile> ProfilesReadOnly =
        Array.AsReadOnly(ProfilesValue);

    private static readonly IReadOnlyDictionary<RaceArchetype, AlienArchetypeProfile> ByArchetypeValue =
        BuildIndex();

    /// <summary>Все архетипные профили (8).</summary>
    public static IReadOnlyList<AlienArchetypeProfile> Profiles => ProfilesReadOnly;

    /// <summary>Индекс профилей по архетипу расы.</summary>
    public static IReadOnlyDictionary<RaceArchetype, AlienArchetypeProfile> ByArchetype => ByArchetypeValue;

    /// <summary>Возвращает профиль архетипа.</summary>
    /// <param name="archetype">Архетип расы.</param>
    /// <exception cref="AlienLanguageException">Если архетип неизвестен.</exception>
    public static AlienArchetypeProfile Profile(RaceArchetype archetype)
    {
        if (!ByArchetypeValue.TryGetValue(archetype, out AlienArchetypeProfile? profile))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Неизвестный архетип расы: {archetype}.");
        }

        return profile;
    }

    /// <summary>Детерминированно выбирает архетип по сиду.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static RaceArchetype PickArchetype(ulong hash)
        => ProfilesValue[AlienLanguageSeeds.Range(hash, 0, ProfilesValue.Length)].Archetype;

    private static IReadOnlyDictionary<RaceArchetype, AlienArchetypeProfile> BuildIndex()
    {
        var map = new Dictionary<RaceArchetype, AlienArchetypeProfile>();
        foreach (AlienArchetypeProfile profile in ProfilesValue)
        {
            map[profile.Archetype] = profile;
        }

        return map;
    }
}