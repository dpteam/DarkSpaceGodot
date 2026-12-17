using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Каталог фонем: английский базовый набор, расширенные русские гласные/согласные,
/// шипящие/свистящие и мягкие (палатализованные) варианты.
/// </summary>
/// <remarks>
/// Коды — IPA-подобные, но для удобства текстового ввода добавлены ASCII-алиасы
/// (<c>sh</c> = <c>ʃ</c>, <c>ch</c> = <c>tʃ</c>, <c>I</c> = <c>ɪ</c> и т. п.). Каталог неизменяем:
/// экземпляры <see cref="Phoneme"/> общие и только читаются. Все таблицы — константы,
/// поэтому результат не зависит от порядка вызовов.
/// </remarks>
public static class PhonemeSet
{
    private static readonly Dictionary<string, Phoneme> Map = new(StringComparer.Ordinal);
    private static readonly List<Phoneme> Definitions = new();

    /// <summary>Короткая пауза между словами (обозначается пробелом или <c>_</c>).</summary>
    public static readonly Phoneme WordGap = Pause("_", 0.06f);

    /// <summary>Пауза на запятой/точке с запятой.</summary>
    public static readonly Phoneme ShortPause = Pause(",", 0.18f);

    /// <summary>Пауза на конце предложения (точка, восклицание, вопрос).</summary>
    public static readonly Phoneme SentencePause = Pause(".", 0.32f);

    /// <summary>Длинная пауза (явный маркер <c>|</c>).</summary>
    public static readonly Phoneme LongPause = Pause("|", 0.50f);

    static PhonemeSet()
    {
        AddVowels();
        AddSonorants();
        AddFricatives();
        AddStops();
        AddAffricates();
        AddAliases();
        AddSoftVariants();
    }

    /// <summary>Все базовые фонемы каталога (без ASCII-алиасов) в стабильном порядке.</summary>
    public static IReadOnlyList<Phoneme> All => Definitions;

    /// <summary>Количество базовых фонем.</summary>
    public static int Count => Definitions.Count;

    /// <summary>Пробует найти фонему по коду или алиасу.</summary>
    /// <param name="code">Код фонемы (например, <c>a</c>, <c>ʃ</c>, <c>sh</c>).</param>
    /// <param name="phoneme">Найденная фонема или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если код известен.</returns>
    public static bool TryGet(string? code, out Phoneme phoneme)
    {
        phoneme = null!;
        if (string.IsNullOrEmpty(code))
        {
            return false;
        }

        if (Map.TryGetValue(code, out Phoneme? exact))
        {
            phoneme = exact;
            return true;
        }

        string lower = code.ToLowerInvariant();
        if (!string.Equals(lower, code, StringComparison.Ordinal) && Map.TryGetValue(lower, out Phoneme? folded))
        {
            phoneme = folded;
            return true;
        }

        return false;
    }

    /// <summary>Возвращает фонему по коду.</summary>
    /// <param name="code">Код фонемы.</param>
    /// <exception cref="KeyNotFoundException">Код отсутствует в каталоге.</exception>
    public static Phoneme Get(string code)
    {
        if (TryGet(code, out Phoneme phoneme))
        {
            return phoneme;
        }

        throw new KeyNotFoundException($"Фонема «{code}» отсутствует в каталоге.");
    }

    /// <summary>Проверяет, есть ли код в каталоге.</summary>
    /// <param name="code">Код фонемы.</param>
    public static bool Contains(string? code) => TryGet(code, out _);

    private static Phoneme Pause(string code, float duration)
    {
        var phoneme = new Phoneme(
            code,
            PhonemeKind.Pause,
            PhonemePlace.None,
            0f,
            0f,
            0f,
            0f,
            durationSeconds: duration,
            amplitude: 0f,
            voiced: false);
        Register(phoneme);
        return phoneme;
    }

    private static void AddVowels()
    {
        Add(Vowel("i", 270f, 2290f, 3010f, 3500f));
        Add(Vowel("ɪ", 390f, 1990f, 2550f, 3400f));
        Add(Vowel("e", 400f, 2000f, 2600f, 3400f));
        Add(Vowel("ɛ", 550f, 1800f, 2500f, 3400f));
        Add(Vowel("æ", 660f, 1720f, 2410f, 3400f));
        Add(Vowel("a", 720f, 1300f, 2600f, 3400f));
        Add(Vowel("ɑ", 750f, 1100f, 2600f, 3400f));
        Add(Vowel("ʌ", 620f, 1200f, 2550f, 3400f));
        Add(Vowel("ɔ", 570f, 840f, 2410f, 3400f));
        Add(Vowel("o", 450f, 800f, 2600f, 3400f));
        Add(Vowel("ʊ", 440f, 1020f, 2240f, 3300f));
        Add(Vowel("u", 300f, 870f, 2240f, 3300f));
        Add(Vowel("ə", 500f, 1500f, 2500f, 3400f));
        Add(Vowel("ɜ", 500f, 1350f, 2500f, 3400f));
        Add(Vowel("ɐ", 650f, 1300f, 2500f, 3400f));
        Add(Vowel("ɨ", 350f, 1400f, 2500f, 3400f));
        Add(Vowel("ʉ", 350f, 1200f, 2400f, 3300f));
        Add(Vowel("y", 280f, 1800f, 2300f, 3300f));
        Add(Vowel("ø", 400f, 1600f, 2300f, 3300f));
        Add(Vowel("ɯ", 350f, 1100f, 2400f, 3300f));
        Add(Vowel("eɪ", 450f, 1900f, 2700f, 3400f, 0.18f));
        Add(Vowel("aɪ", 650f, 1500f, 2600f, 3400f, 0.18f));
        Add(Vowel("aʊ", 650f, 1100f, 2500f, 3400f, 0.18f));
        Add(Vowel("ɔɪ", 550f, 1100f, 2500f, 3400f, 0.18f));
        Add(Vowel("oʊ", 450f, 900f, 2500f, 3400f, 0.18f));
    }

    private static void AddSonorants()
    {
        Add(Sonorant("m", PhonemeKind.Nasal, PhonemePlace.Bilabial, 280f, 1000f, 2200f, 3200f, 0.55f));
        Add(Sonorant("n", PhonemeKind.Nasal, PhonemePlace.Alveolar, 280f, 1600f, 2600f, 3300f, 0.55f));
        Add(Sonorant("ŋ", PhonemeKind.Nasal, PhonemePlace.Velar, 280f, 1900f, 2600f, 3300f, 0.55f));
        Add(Sonorant("ɲ", PhonemeKind.Nasal, PhonemePlace.Palatal, 280f, 2100f, 2800f, 3400f, 0.55f));
        Add(Sonorant("l", PhonemeKind.Liquid, PhonemePlace.Alveolar, 360f, 1300f, 2700f, 3400f, 0.60f));
        Add(Sonorant("ɫ", PhonemeKind.Liquid, PhonemePlace.Velar, 360f, 800f, 2600f, 3300f, 0.60f));
        Add(Sonorant("r", PhonemeKind.Liquid, PhonemePlace.Alveolar, 420f, 1300f, 1700f, 3000f, 0.55f));
        Add(Sonorant("ɾ", PhonemeKind.Liquid, PhonemePlace.Alveolar, 400f, 1300f, 1800f, 3000f, 0.55f));
        Add(Sonorant("j", PhonemeKind.Glide, PhonemePlace.Palatal, 280f, 2200f, 3000f, 3500f, 0.50f, 0.08f));
        Add(Sonorant("w", PhonemeKind.Glide, PhonemePlace.Velar, 300f, 650f, 2200f, 3300f, 0.50f, 0.08f));
        Add(Sonorant("ʋ", PhonemeKind.Glide, PhonemePlace.Labiodental, 300f, 1000f, 2200f, 3200f, 0.50f, 0.08f));
    }

    private static void AddFricatives()
    {
        Add(Fricative("f", PhonemePlace.Labiodental, 300f, 1100f, 2200f, 3200f, 1800f, false));
        Add(Fricative("v", PhonemePlace.Labiodental, 300f, 1100f, 2200f, 3200f, 1800f, true));
        Add(Fricative("θ", PhonemePlace.Dental, 300f, 1400f, 2600f, 3400f, 6200f, false));
        Add(Fricative("ð", PhonemePlace.Dental, 300f, 1400f, 2600f, 3400f, 6200f, true));
        Add(Fricative("s", PhonemePlace.Alveolar, 320f, 1400f, 2600f, 3400f, 5500f, false, sibilant: true));
        Add(Fricative("z", PhonemePlace.Alveolar, 320f, 1400f, 2600f, 3400f, 5500f, true, sibilant: true));
        Add(Fricative("ʃ", PhonemePlace.Postalveolar, 320f, 1800f, 2600f, 3400f, 3000f, false, sibilant: true));
        Add(Fricative("ʒ", PhonemePlace.Postalveolar, 320f, 1800f, 2600f, 3400f, 3000f, true, sibilant: true));
        Add(Fricative("ʂ", PhonemePlace.Retroflex, 320f, 1700f, 2500f, 3300f, 2800f, false, sibilant: true));
        Add(Fricative("ʐ", PhonemePlace.Retroflex, 320f, 1700f, 2500f, 3300f, 2800f, true, sibilant: true));
        Add(Fricative("ɕ", PhonemePlace.Palatal, 320f, 2000f, 2800f, 3500f, 3800f, false, sibilant: true));
        Add(Fricative("ʑ", PhonemePlace.Palatal, 320f, 2000f, 2800f, 3500f, 3800f, true, sibilant: true));
        Add(Fricative("x", PhonemePlace.Velar, 300f, 1000f, 2300f, 3300f, 1700f, false));
        Add(Fricative("ɣ", PhonemePlace.Velar, 300f, 1000f, 2300f, 3300f, 1700f, true));
        Add(Fricative("h", PhonemePlace.Glottal, 300f, 1000f, 2400f, 3300f, 1200f, false));
        Add(Fricative("ç", PhonemePlace.Palatal, 300f, 1600f, 2600f, 3400f, 3000f, false));
    }

    private static void AddStops()
    {
        Add(Stop("p", PhonemePlace.Bilabial, 300f, 1100f, 2200f, 3200f, 900f, false, aspirated: true));
        Add(Stop("b", PhonemePlace.Bilabial, 300f, 1100f, 2200f, 3200f, 900f, true));
        Add(Stop("t", PhonemePlace.Alveolar, 300f, 1800f, 2600f, 3400f, 3500f, false, aspirated: true));
        Add(Stop("d", PhonemePlace.Alveolar, 300f, 1800f, 2600f, 3400f, 3500f, true));
        Add(Stop("k", PhonemePlace.Velar, 300f, 1900f, 2400f, 3300f, 2200f, false, aspirated: true));
        Add(Stop("ɡ", PhonemePlace.Velar, 300f, 1900f, 2400f, 3300f, 2200f, true));
        Add(Stop("ʔ", PhonemePlace.Glottal, 300f, 1000f, 2400f, 3300f, 1200f, false));
    }

    private static void AddAffricates()
    {
        Add(Affricate("ts", PhonemePlace.Alveolar, 300f, 1800f, 2600f, 3400f, 5000f, false, sibilant: true));
        Add(Affricate("tʃ", PhonemePlace.Postalveolar, 300f, 1900f, 2600f, 3400f, 3000f, false, sibilant: true));
        Add(Affricate("dʒ", PhonemePlace.Postalveolar, 300f, 1900f, 2600f, 3400f, 3000f, true, sibilant: true));
        Add(Affricate("tɕ", PhonemePlace.Palatal, 300f, 2100f, 2800f, 3500f, 3800f, false, sibilant: true));
    }

    private static void AddAliases()
    {
        Alias("ae", "æ");
        Alias("A", "ɑ");
        Alias("O", "ɔ");
        Alias("U", "ʊ");
        Alias("E", "ɛ");
        Alias("I", "ɪ");
        Alias("V", "ʌ");
        Alias("N", "ŋ");
        Alias("S", "ʃ");
        Alias("Z", "ʒ");
        Alias("T", "θ");
        Alias("D", "ð");
        Alias("L", "ɫ");
        Alias("G", "ɣ");
        Alias("g", "ɡ");
        Alias("sh", "ʃ");
        Alias("zh", "ʒ");
        Alias("ch", "tʃ");
        Alias("ei", "eɪ");
        Alias("ai", "aɪ");
        Alias("au", "aʊ");
        Alias("oi", "ɔɪ");
        Alias("ou", "oʊ");
        Alias("tch", "tɕ");
        Alias("tS", "tʃ");
        Alias("dZ", "dʒ");
        Alias("th", "θ");
        Alias("dh", "ð");
        Alias("ng", "ŋ");
        Alias("ph", "f");
        Alias("c", "ts");
        Alias("sch", "ɕ");
        Alias("nj", "ɲ");
        Alias("kh", "x");
        Alias("R", "r");
    }

    private static void AddSoftVariants()
    {
        string[] bases = { "p", "b", "t", "d", "k", "ɡ", "f", "v", "s", "z", "x", "m", "n", "l", "r" };
        foreach (string baseCode in bases)
        {
            Phoneme soft = Get(baseCode).WithSoft();
            Register(soft);
            Map[baseCode + "'"] = soft;
            if (baseCode == "ɡ")
            {
                Map["gʲ"] = soft;
                Map["g'"] = soft;
            }
        }

        Map["lj"] = Get("lʲ");
        Map["rj"] = Get("rʲ");
    }

    private static void Alias(string alias, string code)
    {
        Map[alias] = Get(code);
    }

    private static void Register(Phoneme phoneme)
    {
        if (!Map.ContainsKey(phoneme.Code))
        {
            Definitions.Add(phoneme);
        }

        Map[phoneme.Code] = phoneme;
    }

    private static void Add(Phoneme phoneme) => Register(phoneme);

    private static Phoneme Vowel(string code, float f1, float f2, float f3, float f4, float duration = 0.15f)
        => new(
            code,
            PhonemeKind.Vowel,
            PhonemePlace.None,
            f1,
            f2,
            f3,
            f4,
            b1: 65f,
            b2: 95f,
            b3: 140f,
            durationSeconds: duration,
            amplitude: 0.85f);

    private static Phoneme Sonorant(
        string code,
        PhonemeKind kind,
        PhonemePlace place,
        float f1,
        float f2,
        float f3,
        float f4,
        float amplitude,
        float duration = 0.11f)
        => new(
            code,
            kind,
            place,
            f1,
            f2,
            f3,
            f4,
            b1: 90f,
            b2: 120f,
            b3: 170f,
            durationSeconds: duration,
            amplitude: amplitude);

    private static Phoneme Fricative(
        string code,
        PhonemePlace place,
        float f1,
        float f2,
        float f3,
        float f4,
        float noiseCenter,
        bool voiced,
        bool sibilant = false)
        => new(
            code,
            PhonemeKind.Fricative,
            place,
            f1,
            f2,
            f3,
            f4,
            b1: 90f,
            b2: 130f,
            b3: 180f,
            durationSeconds: 0.12f,
            amplitude: 0.62f,
            voiced: voiced,
            sibilant: sibilant,
            noiseAmount: sibilant ? 0.9f : 0.7f,
            noiseCenterHz: noiseCenter);

    private static Phoneme Stop(
        string code,
        PhonemePlace place,
        float f1,
        float f2,
        float f3,
        float f4,
        float noiseCenter,
        bool voiced,
        bool aspirated = false)
        => new(
            code,
            PhonemeKind.Plosive,
            place,
            f1,
            f2,
            f3,
            f4,
            b1: 100f,
            b2: 140f,
            b3: 190f,
            durationSeconds: 0.10f,
            amplitude: 0.8f,
            voiced: voiced,
            aspirated: aspirated,
            noiseAmount: 0.85f,
            noiseCenterHz: noiseCenter,
            closureFraction: 0.55f,
            burstFraction: 0.18f);

    private static Phoneme Affricate(
        string code,
        PhonemePlace place,
        float f1,
        float f2,
        float f3,
        float f4,
        float noiseCenter,
        bool voiced,
        bool sibilant)
        => new(
            code,
            PhonemeKind.Affricate,
            place,
            f1,
            f2,
            f3,
            f4,
            b1: 95f,
            b2: 135f,
            b3: 185f,
            durationSeconds: 0.14f,
            amplitude: 0.7f,
            voiced: voiced,
            sibilant: sibilant,
            noiseAmount: 0.8f,
            noiseCenterHz: noiseCenter,
            closureFraction: 0.25f,
            burstFraction: 0.18f);
}