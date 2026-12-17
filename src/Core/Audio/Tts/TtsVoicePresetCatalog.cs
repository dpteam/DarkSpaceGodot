using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Каталог базовых профилей голоса и генератор процедурных голосов по сиду.</summary>
/// <remarks>
/// Пресеты — это прототипы; <see cref="All"/> и <see cref="Find"/> возвращают независимые копии,
/// поэтому вызывающий код может менять их без влияния на каталог. Процедурный голос строится
/// детерминированно из сида и может использоваться для рас/бортовых компьютеров.
/// </remarks>
public static class VoicePresetCatalog
{
    private static readonly VoiceProfile NeutralProfile = new()
    {
        Id = "neutral",
        Name = "Нейтральный",
        BasePitchHz = 132f,
        Speed = 1f,
        Mouth = 0.5f,
        Throat = 0.5f,
        Sibilance = 0.5f,
        GainDb = 0f,
    };

    private static readonly VoiceProfile ShipAiProfile = new()
    {
        Id = "ship_ai",
        Name = "Бортовой ИИ",
        BasePitchHz = 168f,
        Speed = 1.08f,
        Mouth = 0.56f,
        Throat = 0.42f,
        Vibrato = 0.12f,
        VibratoRateHz = 5.4f,
        Breathiness = 0.04f,
        Nasality = 0.08f,
        Sibilance = 0.6f,
        StressBoost = 2.4f,
        QuestionRise = 6f,
        GainDb = -1f,
    };

    private static readonly VoiceProfile DispatcherProfile = new()
    {
        Id = "dispatcher",
        Name = "Диспетчер",
        BasePitchHz = 116f,
        Speed = 1.05f,
        Mouth = 0.48f,
        Throat = 0.58f,
        Vibrato = 0.05f,
        Breathiness = 0.03f,
        Sibilance = 0.45f,
        StressBoost = 3.2f,
        GainDb = -0.5f,
    };

    private static readonly VoiceProfile OldRobotProfile = new()
    {
        Id = "old_robot",
        Name = "Старый робот",
        BasePitchHz = 92f,
        Speed = 0.82f,
        Mouth = 0.42f,
        Throat = 0.7f,
        Vibrato = 0.05f,
        VibratoRateHz = 3.6f,
        Roughness = 0.35f,
        Growl = 0.15f,
        Nasality = 0.05f,
        Sibilance = 0.4f,
        PauseScale = 1.25f,
        StressBoost = 2f,
        GainDb = -2f,
    };

    private static readonly VoiceProfile AlienDeepProfile = new()
    {
        Id = "alien_deep",
        Name = "Инопланетный (низкий)",
        BasePitchHz = 74f,
        Speed = 0.9f,
        Mouth = 0.32f,
        Throat = 0.82f,
        Vibrato = 0.3f,
        VibratoRateHz = 4.3f,
        Growl = 0.55f,
        Roughness = 0.4f,
        Nasality = 0.2f,
        Sibilance = 0.65f,
        PauseScale = 1.35f,
        StressBoost = 4f,
        QuestionRise = 7f,
        GainDb = -1.5f,
    };

    private static readonly VoiceProfile AlienHighProfile = new()
    {
        Id = "alien_high",
        Name = "Инопланетный (высокий)",
        BasePitchHz = 232f,
        Speed = 1.15f,
        Mouth = 0.72f,
        Throat = 0.28f,
        Vibrato = 0.5f,
        VibratoRateHz = 6.5f,
        Breathiness = 0.25f,
        Roughness = 0.18f,
        Nasality = 0.12f,
        Sibilance = 0.78f,
        PauseScale = 0.8f,
        StressBoost = 5f,
        QuestionRise = 8f,
        GainDb = -2f,
    };

    private static readonly VoiceProfile WhisperProfile = new()
    {
        Id = "whisper",
        Name = "Шёпот",
        BasePitchHz = 140f,
        Speed = 0.95f,
        Mouth = 0.5f,
        Throat = 0.5f,
        Breathiness = 0.9f,
        Sibilance = 0.8f,
        PauseScale = 1.1f,
        StressBoost = 1.5f,
        GainDb = 1f,
    };

    private static readonly VoiceProfile SingerProfile = new()
    {
        Id = "singer",
        Name = "Поющий синтез",
        BasePitchHz = 196f,
        Speed = 0.85f,
        Mouth = 0.6f,
        Throat = 0.45f,
        Sing = 0.8f,
        Vibrato = 0.65f,
        VibratoRateHz = 5.8f,
        Breathiness = 0.08f,
        Sibilance = 0.55f,
        PauseScale = 1.4f,
        StressBoost = 2f,
        GainDb = -1f,
    };

    private static readonly VoiceProfile[] Prototypes =
    {
        NeutralProfile,
        ShipAiProfile,
        DispatcherProfile,
        OldRobotProfile,
        AlienDeepProfile,
        AlienHighProfile,
        WhisperProfile,
        SingerProfile,
    };

    /// <summary>Нейтральный профиль (копия).</summary>
    public static VoiceProfile Neutral => NeutralProfile.Clone();

    /// <summary>Все базовые пресеты (независимые копии) в стабильном порядке.</summary>
    public static IReadOnlyList<VoiceProfile> All
    {
        get
        {
            var result = new List<VoiceProfile>(Prototypes.Length);
            foreach (VoiceProfile profile in Prototypes)
            {
                result.Add(profile.Clone());
            }

            return result;
        }
    }

    /// <summary>Находит пресет по идентификатору (без учёта регистра).</summary>
    /// <param name="id">Идентификатор профиля.</param>
    /// <returns>Копия профиля или <see langword="null"/>.</returns>
    public static VoiceProfile? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string normalized = id.Trim();
        foreach (VoiceProfile profile in Prototypes)
        {
            if (string.Equals(profile.Id, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return profile.Clone();
            }
        }

        return null;
    }

    /// <summary>Создаёт процедурный голос, детерминированный от сида.</summary>
    /// <param name="seed">Корневой сид мира/расы.</param>
    /// <param name="id">Идентификатор профиля; по умолчанию выводится из сида.</param>
    /// <returns>Нормализованный профиль.</returns>
    public static VoiceProfile CreateProcedural(ulong seed, string? id = null)
    {
        var rng = new DeterministicRandom(TtsSeeds.Catalog(seed));
        string profileId = string.IsNullOrWhiteSpace(id) ? $"procedural_{seed:x16}" : id.Trim();
        var profile = new VoiceProfile
        {
            Id = profileId,
            Name = "Процедурный голос",
            BasePitchHz = rng.NextFloat(70f, 240f),
            PitchSemitones = rng.NextFloat(-4f, 4f),
            FormantScale = rng.NextFloat(0.86f, 1.16f),
            Speed = rng.NextFloat(0.8f, 1.3f),
            Mouth = rng.NextFloat(0.25f, 0.78f),
            Throat = rng.NextFloat(0.25f, 0.78f),
            Sing = rng.NextFloat(0f, 0.25f),
            Vibrato = rng.NextFloat(0f, 0.45f),
            VibratoRateHz = rng.NextFloat(3.5f, 7.5f),
            Breathiness = rng.NextFloat(0f, 0.35f),
            Growl = rng.NextFloat(0f, 0.4f),
            Roughness = rng.NextFloat(0f, 0.35f),
            Nasality = rng.NextFloat(0f, 0.3f),
            Sibilance = rng.NextFloat(0.35f, 0.8f),
            PauseScale = rng.NextFloat(0.8f, 1.4f),
            StressBoost = rng.NextFloat(1.5f, 5f),
            QuestionRise = rng.NextFloat(3f, 8f),
            ExclamationFall = rng.NextFloat(2f, 6f),
            GainDb = rng.NextFloat(-4f, 1f),
        };
        profile.Normalize();
        return profile;
    }
}