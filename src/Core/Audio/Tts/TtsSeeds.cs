using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Именованные сиды и соли процедурного TTS.</summary>
/// <remarks>
/// Синтез не использует встроенный ГПСЧ и время: весь «аналоговый» разброс
/// (микропросодия, джиттер, шум) выводится из сида через <see cref="SeedHelper"/> и
/// <see cref="DeterministicRandom"/>.
/// </remarks>
public static class TtsSeeds
{
    /// <summary>Корневой сид TTS.</summary>
    public const ulong Root = 0x5454_5300UL;

    /// <summary>Сик корневого голоса (0 заменяется на <see cref="Root"/>).</summary>
    /// <param name="seed">Сильный/мировой сид.</param>
    public static ulong Voice(ulong seed)
        => SeedHelper.Combine(seed == 0UL ? Root : seed, "tts.voice");

    /// <summary>Сид процедурного профиля голоса по строковому идентификатору.</summary>
    /// <param name="seed">Корневой сид.</param>
    /// <param name="profileId">Идентификатор профиля.</param>
    public static ulong Profile(ulong seed, string profileId)
        => SeedHelper.Combine(Voice(seed), "tts.profile." + profileId);

    /// <summary>Сид микропросодии фразы.</summary>
    /// <param name="seed">Корневой сид.</param>
    public static ulong Prosody(ulong seed) => SeedHelper.Combine(Voice(seed), "tts.prosody");

    /// <summary>Сид генератора шума для сегмента.</summary>
    /// <param name="seed">Корневой сид.</param>
    /// <param name="index">Индекс сегмента.</param>
    public static ulong Noise(ulong seed, ulong index)
        => SeedHelper.Combine(Voice(seed), "tts.noise", index);

    /// <summary>Сид процедурного набора пресетов (для тестов/каталога).</summary>
    /// <param name="seed">Корневой сид.</param>
    public static ulong Catalog(ulong seed) => SeedHelper.Combine(Voice(seed), "tts.catalog");
}