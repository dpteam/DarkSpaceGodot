using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Audio;

/// <summary>Идентификаторы звуковых профилей (тембр/диапазон/артефакты UI и мира).</summary>
/// <remarks>
/// Профиль — это не громкость микса, а характер синтеза: сдвиг высоты, полосовые фильтры,
/// насыщение, бит-крушер и режим «все звуки — TTS-буквы». Значения enum стабильны: они попадают
/// в <c>settings.json</c> только через строковый ключ (<see cref="SoundProfile.Key"/>), поэтому
/// перестановка членов не ломает сохранённые настройки.
/// </remarks>
public enum SoundProfileId
{
    /// <summary>Классика: исходный процедурный звук без обработки.</summary>
    Classic = 0,

    /// <summary>Ретро: мягкая «лента», ниже верх, чуть медленнее и глуше.</summary>
    Retro = 1,

    /// <summary>8-бит: грубый шаг, мало бит, узкий диапазон.</summary>
    EightBit = 2,

    /// <summary>Тихий: тише и глуше, для ночной игры и наушников.</summary>
    Quiet = 3,

    /// <summary>Секретный: все короткие звуки — синтезированные TTS-буквы вместо тонов.</summary>
    SecretTts = 4,
}

/// <summary>
/// Один звуковой профиль: чистые параметры синтеза, применяемые к PCM-рецептам
/// (<see cref="SoundProfileShaper"/>), и признак «буквенного» голоса.
/// </summary>
/// <param name="Id">Идентификатор профиля.</param>
/// <param name="Key">Строковый ключ для <c>settings.json</c> (camelCase, стабильный).</param>
/// <param name="Title">Название на кнопке настроек.</param>
/// <param name="Hint">Короткое пояснение для подсказки.</param>
/// <param name="Secret">Секретный профиль: не участвует в обычном переключении.</param>
/// <param name="LetterVoice">Все короткие звуки синтезируются как TTS-буквы.</param>
/// <param name="PitchRatio">
/// Отношение скорости воспроизведения (&gt;1 — выше и короче, &lt;1 — ниже и длиннее).
/// Ресемплинг детерминированный, без внешних ассетов.
/// </param>
/// <param name="LowPassHz">Частота среза ФНЧ, Гц (0 — выключен).</param>
/// <param name="HighPassHz">Частота среза ФВЧ, Гц (0 — выключен).</param>
/// <param name="Drive">Коэффициент насыщения (&lt;=1 — без насыщения).</param>
/// <param name="BitDepth">Битность квантования (16 — без квантования).</param>
/// <param name="BitHold">Удержание отсчёта (1 — без прореживания).</param>
/// <param name="GainDb">Усиление/ослабление профиля, дБ.</param>
public sealed record SoundProfile(
    SoundProfileId Id,
    string Key,
    string Title,
    string Hint,
    bool Secret,
    bool LetterVoice,
    float PitchRatio,
    float LowPassHz,
    float HighPassHz,
    float Drive,
    int BitDepth,
    int BitHold,
    float GainDb)
{
    /// <summary>
    /// <see langword="true"/>, если профиль ничего не меняет в PCM (классика):
    /// шейпер возвращает исходный буфер без копирования.
    /// </summary>
    public bool IsIdentity => !LetterVoice
        && MathF.Abs(PitchRatio - 1f) < 1e-4f
        && LowPassHz <= 0f
        && HighPassHz <= 0f
        && Drive <= 1.0001f
        && BitDepth >= 16
        && BitHold <= 1
        && MathF.Abs(GainDb) < 1e-4f;
}

/// <summary>
/// Каталог звуковых профилей: «Классика», «Ретро», «8-бит», «Тихий» и секретный TTS-профиль.
/// </summary>
/// <remarks>
/// <para>
/// Чистая константная таблица без движка, времени и случайности: одинаковая последовательность
/// вызовов даёт одинаковый профиль. Настройка хранится в <c>settings.json</c> строкой
/// (<c>soundProfile</c>), поэтому старые файлы без поля получают «Классику» без миграции чисел.
/// </para>
/// <para>
/// Секретный профиль не входит в <see cref="Selectable"/>: обычная кнопка настроек его не
/// показывает. Включается секретным кодом (см. <see cref="SoundProfileSecretCode"/>) или вручную
/// правкой ключа <c>"secretTts"</c> в файле настроек; отключается любым другим профилем.
/// </para>
/// </remarks>
public static class SoundProfileCatalog
{
    /// <summary>Ключ профиля по умолчанию («Классика»).</summary>
    public const string DefaultKey = "classic";

    /// <summary>Ключ секретного профиля «все звуки — TTS-буквы».</summary>
    public const string SecretKey = "secretTts";

    private static readonly SoundProfile[] Profiles =
    {
        new(
            SoundProfileId.Classic,
            DefaultKey,
            "Классика",
            "Исходный процедурный звук без обработки",
            Secret: false,
            LetterVoice: false,
            PitchRatio: 1f,
            LowPassHz: 0f,
            HighPassHz: 0f,
            Drive: 1f,
            BitDepth: 16,
            BitHold: 1,
            GainDb: 0f),
        new(
            SoundProfileId.Retro,
            "retro",
            "Ретро",
            "Мягкая лента: ниже верх, тепло в середине",
            Secret: false,
            LetterVoice: false,
            PitchRatio: 0.97f,
            LowPassHz: 5200f,
            HighPassHz: 120f,
            Drive: 1.25f,
            BitDepth: 16,
            BitHold: 1,
            GainDb: -1.5f),
        new(
            SoundProfileId.EightBit,
            "8bit",
            "8-бит",
            "5 бит и грубый шаг: звук старой консоли",
            Secret: false,
            LetterVoice: false,
            PitchRatio: 1.05f,
            LowPassHz: 3400f,
            HighPassHz: 200f,
            Drive: 1.1f,
            BitDepth: 5,
            BitHold: 3,
            GainDb: -2.5f),
        new(
            SoundProfileId.Quiet,
            "quiet",
            "Тихий",
            "Тише и глуше: ночной режим, наушники",
            Secret: false,
            LetterVoice: false,
            PitchRatio: 1f,
            LowPassHz: 2600f,
            HighPassHz: 0f,
            Drive: 1f,
            BitDepth: 16,
            BitHold: 1,
            GainDb: -10f),
        new(
            SoundProfileId.SecretTts,
            SecretKey,
            "Секретный TTS",
            "Все короткие звуки — произнесённые буквы",
            Secret: true,
            LetterVoice: true,
            PitchRatio: 1f,
            LowPassHz: 5200f,
            HighPassHz: 0f,
            Drive: 1.1f,
            BitDepth: 8,
            BitHold: 1,
            GainDb: -3f),
    };

    private static readonly SoundProfile[] SelectableProfiles =
    {
        Profiles[0],
        Profiles[1],
        Profiles[2],
        Profiles[3],
    };

    /// <summary>Все профили, включая секретный, в порядке значений <see cref="SoundProfileId"/>.</summary>
    public static IReadOnlyList<SoundProfile> All => Profiles;

    /// <summary>Профили для обычного переключения (без секретного), в порядке кнопок.</summary>
    public static IReadOnlyList<SoundProfile> Selectable => SelectableProfiles;

    /// <summary>Профиль по умолчанию («Классика»).</summary>
    public static SoundProfile Default => Profiles[0];

    /// <summary>Секретный профиль «все звуки — TTS-буквы».</summary>
    public static SoundProfile Secret => Profiles[^1];

    /// <summary>Возвращает профиль по идентификатору; неизвестное значение — «Классика».</summary>
    /// <param name="id">Идентификатор профиля.</param>
    public static SoundProfile Get(SoundProfileId id)
    {
        foreach (SoundProfile profile in Profiles)
        {
            if (profile.Id == id)
            {
                return profile;
            }
        }

        return Default;
    }

    /// <summary>
    /// Возвращает профиль по строковому ключу (<c>"classic"</c>, <c>"8bit"</c>, <c>"secretTts"</c>…).
    /// </summary>
    /// <remarks>
    /// Разбор терпимый: регистр не важен, поддерживаются алиасы (<c>8-bit</c>, <c>eightBit</c>,
    /// <c>tts</c>, <c>secret</c>, <c>silent</c>). Неизвестный/пустой ключ даёт «Классику», поэтому
    /// битый <c>settings.json</c> не ломает звук.
    /// </remarks>
    /// <param name="key">Ключ профиля из настроек.</param>
    public static SoundProfile FromKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return Default;
        }

        string trimmed = key.Trim();
        foreach (SoundProfile profile in Profiles)
        {
            if (string.Equals(profile.Key, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return profile;
            }
        }

        return trimmed.ToLowerInvariant() switch
        {
            "0" or "default" or "standard" or "classic" => Default,
            "1" or "retro" or "tape" or "vintage" => Profiles[1],
            "2" or "8-bit" or "8_bit" or "eightbit" or "chip" or "nes" => Profiles[2],
            "3" or "quiet" or "night" or "silent" or "muted" => Profiles[3],
            "4" or "secret" or "tts" or "letters" or "secret-tts" => Secret,
            _ => Default,
        };
    }

    /// <summary>Возвращает идентификатор профиля по строковому ключу (неизвестный — «Классика»).</summary>
    /// <param name="key">Ключ профиля.</param>
    public static SoundProfileId ParseId(string? key) => FromKey(key).Id;

    /// <summary>Канонический строковый ключ профиля (для записи в настройки).</summary>
    /// <param name="id">Идентификатор профиля.</param>
    public static string KeyOf(SoundProfileId id) => Get(id).Key;

    /// <summary>Приводит произвольную строку настроек к каноническому ключу профиля.</summary>
    /// <param name="key">Ключ из файла.</param>
    public static string Canonicalize(string? key) => FromKey(key).Key;

    /// <summary>Секретный ли профиль с указанным ключом.</summary>
    /// <param name="key">Ключ профиля.</param>
    public static bool IsSecretKey(string? key) => FromKey(key).Secret;

    /// <summary>
    /// Следующий профиль для кнопки-переключателя: секретный профиль пропускается, а активный
    /// секретный переключается сразу на «Классику» (безопасный и обратимый выход).
    /// </summary>
    /// <param name="current">Текущий профиль.</param>
    /// <returns>Следующий несекретный профиль.</returns>
    public static SoundProfileId Next(SoundProfileId current)
    {
        for (int i = 0; i < SelectableProfiles.Length; i++)
        {
            if (SelectableProfiles[i].Id == current)
            {
                return SelectableProfiles[(i + 1) % SelectableProfiles.Length].Id;
            }
        }

        // Секретный профиль (или неизвестное значение) всегда выходит на «Классику».
        return SoundProfileId.Classic;
    }
}