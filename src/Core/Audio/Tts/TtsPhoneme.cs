using System;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Класс фонемы по способу артикуляции.</summary>
public enum PhonemeKind
{
    /// <summary>Гласный звук.</summary>
    Vowel,

    /// <summary>Взрывной согласный (смычка + импульс).</summary>
    Plosive,

    /// <summary>Щелевой (фрикативный) согласный.</summary>
    Fricative,

    /// <summary>Аффриката (смычка + щелевая фаза).</summary>
    Affricate,

    /// <summary>Носовой сонорный.</summary>
    Nasal,

    /// <summary>Боковой/дрожащий сонорный.</summary>
    Liquid,

    /// <summary>Полугласный (скользящий) звук.</summary>
    Glide,

    /// <summary>Пауза (тишина).</summary>
    Pause,
}

/// <summary>Место артикуляции фонемы (используется для шума и переходов).</summary>
public enum PhonemePlace
{
    /// <summary>Место не определено (гласные, паузы).</summary>
    None,

    /// <summary>Губно-губное.</summary>
    Bilabial,

    /// <summary>Губно-зубное.</summary>
    Labiodental,

    /// <summary>Зубное.</summary>
    Dental,

    /// <summary>Альвеолярное.</summary>
    Alveolar,

    /// <summary>Постальвеолярное.</summary>
    Postalveolar,

    /// <summary>Ретрофлексное.</summary>
    Retroflex,

    /// <summary>Палатальное.</summary>
    Palatal,

    /// <summary>Велярное.</summary>
    Velar,

    /// <summary>Увулярное.</summary>
    Uvular,

    /// <summary>Глоттальное.</summary>
    Glottal,
}

/// <summary>
/// Описание фонемы для формантного синтеза: артикуляционные признаки, целевые форманты,
/// длительность и параметры шумовой составляющей.
/// </summary>
/// <remarks>
/// Объекты неизменяемы и создаются один раз в <see cref="PhonemeSet"/>. Форманты заданы для
/// «взрослого» нейтрального голоса; <see cref="VoiceProfile.FormantScale"/> и параметры
/// <c>Mouth</c>/<c>Throat</c> масштабируют их при рендере. Значения детерминированы и не зависят
/// от культуры/платформы.
/// </remarks>
public sealed class Phoneme
{
    /// <summary>Создаёт описание фонемы.</summary>
    /// <param name="code">Код фонемы (IPA-подобный или ASCII-алиас каталога).</param>
    /// <param name="kind">Класс фонемы.</param>
    /// <param name="place">Место артикуляции.</param>
    /// <param name="f1">Целевая первая форманта, Гц.</param>
    /// <param name="f2">Целевая вторая форманта, Гц.</param>
    /// <param name="f3">Целевая третья форманта, Гц.</param>
    /// <param name="f4">Целевая четвёртая форманта, Гц.</param>
    /// <param name="b1">Полоса первой форманты, Гц.</param>
    /// <param name="b2">Полоса второй форманты, Гц.</param>
    /// <param name="b3">Полоса третьей форманты, Гц.</param>
    /// <param name="durationSeconds">Базовая длительность, с.</param>
    /// <param name="amplitude">Относительная амплитуда 0..1.</param>
    /// <param name="voiced">Есть ли голосовой источник.</param>
    /// <param name="sibilant">Свистящий/шипящий (усиливает шум).</param>
    /// <param name="aspirated">Придыхательный (английские p/t/k в начале слова).</param>
    /// <param name="noiseAmount">Доля шумовой составляющей 0..1.</param>
    /// <param name="noiseCenterHz">Центр шумовой полосы, Гц (0 — не использовать).</param>
    /// <param name="closureFraction">Доля смычки для взрывных/аффрикат 0..1.</param>
    /// <param name="burstFraction">Доля импульса для взрывных/аффрикат 0..1.</param>
    /// <param name="soft">Признак палатализации (мягкости).</param>
    /// <exception cref="ArgumentException"><paramref name="code"/> пуст.</exception>
    public Phoneme(
        string code,
        PhonemeKind kind,
        PhonemePlace place,
        float f1,
        float f2,
        float f3,
        float f4,
        float b1 = 80f,
        float b2 = 110f,
        float b3 = 160f,
        float durationSeconds = 0.12f,
        float amplitude = 0.8f,
        bool voiced = true,
        bool sibilant = false,
        bool aspirated = false,
        float noiseAmount = 0f,
        float noiseCenterHz = 0f,
        float closureFraction = 0f,
        float burstFraction = 0f,
        bool soft = false)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Код фонемы не может быть пустым.", nameof(code));
        }

        Code = code;
        Kind = kind;
        Place = place;
        F1 = f1;
        F2 = f2;
        F3 = f3;
        F4 = f4;
        B1 = b1;
        B2 = b2;
        B3 = b3;
        BaseDurationSeconds = durationSeconds;
        Amplitude = amplitude;
        Voiced = voiced;
        Sibilant = sibilant;
        Aspirated = aspirated;
        NoiseAmount = noiseAmount;
        NoiseCenterHz = noiseCenterHz;
        ClosureFraction = closureFraction;
        BurstFraction = burstFraction;
        Soft = soft;
    }

    /// <summary>Код фонемы (IPA-подобный или ASCII-алиас).</summary>
    public string Code { get; }

    /// <summary>Класс фонемы.</summary>
    public PhonemeKind Kind { get; }

    /// <summary>Место артикуляции.</summary>
    public PhonemePlace Place { get; }

    /// <summary>Первая форманта, Гц.</summary>
    public float F1 { get; }

    /// <summary>Вторая форманта, Гц.</summary>
    public float F2 { get; }

    /// <summary>Третья форманта, Гц.</summary>
    public float F3 { get; }

    /// <summary>Четвёртая форманта, Гц.</summary>
    public float F4 { get; }

    /// <summary>Полоса первой форманты, Гц.</summary>
    public float B1 { get; }

    /// <summary>Полоса второй форманты, Гц.</summary>
    public float B2 { get; }

    /// <summary>Полоса третьей форманты, Гц.</summary>
    public float B3 { get; }

    /// <summary>Базовая длительность, с.</summary>
    public float BaseDurationSeconds { get; }

    /// <summary>Относительная амплитуда 0..1.</summary>
    public float Amplitude { get; }

    /// <summary>Есть ли голосовой источник.</summary>
    public bool Voiced { get; }

    /// <summary>Свистящий/шипящий согласный.</summary>
    public bool Sibilant { get; }

    /// <summary>Придыхательный согласный.</summary>
    public bool Aspirated { get; }

    /// <summary>Доля шумовой составляющей 0..1.</summary>
    public float NoiseAmount { get; }

    /// <summary>Центр шумовой полосы, Гц (0 — не задан).</summary>
    public float NoiseCenterHz { get; }

    /// <summary>Доля смычки для взрывных/аффрикат 0..1.</summary>
    public float ClosureFraction { get; }

    /// <summary>Доля импульса для взрывных/аффрикат 0..1.</summary>
    public float BurstFraction { get; }

    /// <summary>Признак палатализации (мягкости).</summary>
    public bool Soft { get; }

    /// <summary>Пауза (тишина).</summary>
    public bool IsPause => Kind == PhonemeKind.Pause;

    /// <summary>Гласный.</summary>
    public bool IsVowel => Kind == PhonemeKind.Vowel;

    /// <summary>Сонорный (гласный, носовой, боковой/дрожащий, полугласный).</summary>
    public bool IsSonorant => Kind is PhonemeKind.Vowel or PhonemeKind.Nasal or PhonemeKind.Liquid or PhonemeKind.Glide;

    /// <summary>Шумный согласный (взрывной, щелевой, аффриката).</summary>
    public bool IsObstruent => Kind is PhonemeKind.Plosive or PhonemeKind.Fricative or PhonemeKind.Affricate;

    /// <summary>
    /// Возвращает палатализованную (мягкую) версию фонемы: выше F2/F3, чуть длиннее.
    /// Для пауз и гласных возвращает исходный объект.
    /// </summary>
    public Phoneme WithSoft()
    {
        if (Kind == PhonemeKind.Pause || Kind == PhonemeKind.Vowel)
        {
            return this;
        }

        return new Phoneme(
            Code + "ʲ",
            Kind,
            Place,
            MathF.Max(180f, F1 - 20f),
            F2 + 280f,
            F3 + 220f,
            F4 + 100f,
            B1,
            B2 + 15f,
            B3 + 20f,
            BaseDurationSeconds * 1.05f,
            Amplitude,
            Voiced,
            Sibilant,
            Aspirated,
            NoiseAmount,
            NoiseCenterHz > 0f ? NoiseCenterHz + 250f : 0f,
            ClosureFraction,
            BurstFraction,
            soft: true);
    }
}
