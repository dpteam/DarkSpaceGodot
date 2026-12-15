using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Формулы сведения: перевод процентов в dB, соответствие групп и шин, тримы и дефолты.
/// </summary>
/// <remarks>
/// Чистые функции без состояния — используются <c>AudioDirector</c> и покрыты unit-тестами.
/// Громкость шины: <c>trim + LinearToDb(user) + duck</c>; при пользовательском нуле шина mute.
/// </remarks>
public static class AudioMixMath
{
    /// <summary>Нижняя граница громкости в dB (тишина).</summary>
    public const float DbFloor = -80f;

    /// <summary>Порог, ниже которого пользовательская громкость считается нулевой.</summary>
    public const float SilenceThreshold = 0.0001f;

    /// <summary>Значение по умолчанию для общей громкости (85%).</summary>
    public const float DefaultMasterVolume = 0.85f;

    /// <summary>Значение по умолчанию для музыки/меню (65%).</summary>
    public const float DefaultMusicVolume = 0.65f;

    /// <summary>Значение по умолчанию для эмбиента (70%).</summary>
    public const float DefaultAmbienceVolume = 0.70f;

    /// <summary>Значение по умолчанию для эффектов/портала (85%).</summary>
    public const float DefaultEffectsVolume = 0.85f;

    /// <summary>Значение по умолчанию для интерфейса (80%).</summary>
    public const float DefaultUiVolume = 0.80f;

    private static readonly AudioBusId[] AllBuses =
    {
        AudioBusId.Master,
        AudioBusId.Menu,
        AudioBusId.Ui,
        AudioBusId.Portal,
        AudioBusId.Flight,
        AudioBusId.Space,
        AudioBusId.Biome,
        AudioBusId.Fauna,
        AudioBusId.Combat,
    };

    /// <summary>Возвращает все шины в порядке индексов микшера.</summary>
    public static AudioBusId[] GetBuses() => (AudioBusId[])AllBuses.Clone();

    /// <summary>Имя шины в <c>AudioServer</c>.</summary>
    /// <param name="bus">Идентификатор шины.</param>
    public static string BusName(AudioBusId bus) => bus switch
    {
        AudioBusId.Master => "Master",
        AudioBusId.Menu => "Menu",
        AudioBusId.Ui => "UI",
        AudioBusId.Portal => "Portal",
        AudioBusId.Flight => "Flight",
        AudioBusId.Space => "Space",
        AudioBusId.Biome => "Biome",
        AudioBusId.Fauna => "Fauna",
        AudioBusId.Combat => "Combat",
        _ => "Master",
    };

    /// <summary>Группа пользовательской громкости, к которой относится шина.</summary>
    /// <param name="bus">Шина.</param>
    public static AudioGroup GroupOf(AudioBusId bus) => bus switch
    {
        AudioBusId.Master => AudioGroup.Master,
        AudioBusId.Menu => AudioGroup.Music,
        AudioBusId.Ui => AudioGroup.Ui,
        AudioBusId.Portal => AudioGroup.Effects,
        AudioBusId.Flight => AudioGroup.Effects,
        AudioBusId.Combat => AudioGroup.Effects,
        AudioBusId.Space => AudioGroup.Ambience,
        AudioBusId.Biome => AudioGroup.Ambience,
        AudioBusId.Fauna => AudioGroup.Ambience,
        _ => AudioGroup.Master,
    };

    /// <summary>Фиксированный трим шины (dB) — стартовая калибровка микса.</summary>
    /// <param name="bus">Шина.</param>
    public static float TrimDb(AudioBusId bus) => bus switch
    {
        AudioBusId.Menu => -1f,
        AudioBusId.Flight => -1f,
        AudioBusId.Biome => -1f,
        AudioBusId.Fauna => -2f,
        AudioBusId.Combat => -1f,
        _ => 0f,
    };

    /// <summary>Значение громкости группы по умолчанию (0..1).</summary>
    /// <param name="group">Группа.</param>
    public static float DefaultVolume(AudioGroup group) => group switch
    {
        AudioGroup.Master => DefaultMasterVolume,
        AudioGroup.Music => DefaultMusicVolume,
        AudioGroup.Ambience => DefaultAmbienceVolume,
        AudioGroup.Effects => DefaultEffectsVolume,
        AudioGroup.Ui => DefaultUiVolume,
        _ => DefaultMasterVolume,
    };

    /// <summary>Переводит линейную громкость 0..1 в dB с нижней границей <see cref="DbFloor"/>.</summary>
    /// <param name="linear">Линейная громкость.</param>
    public static float LinearToDb(float linear)
    {
        if (!float.IsFinite(linear) || linear <= SilenceThreshold)
        {
            return DbFloor;
        }

        float clamped = Math.Min(linear, 1f);
        return Math.Max(DbFloor, 20f * MathF.Log10(clamped));
    }

    /// <summary>Переводит dB в линейную громкость.</summary>
    /// <param name="db">Уровень в dB.</param>
    public static float DbToLinear(float db)
    {
        if (!float.IsFinite(db) || db <= DbFloor)
        {
            return 0f;
        }

        return MathF.Pow(10f, db / 20f);
    }

    /// <summary>Итоговая громкость шины в dB с учётом трима, пользователя и дакинга.</summary>
    /// <param name="bus">Шина.</param>
    /// <param name="userLinear">Пользовательская громкость группы (0..1).</param>
    /// <param name="duckDb">Текущий дакинг (отрицательный, dB).</param>
    public static float EffectiveDb(AudioBusId bus, float userLinear, float duckDb = 0f)
    {
        if (!float.IsFinite(userLinear) || userLinear <= SilenceThreshold)
        {
            return DbFloor;
        }

        float db = TrimDb(bus) + LinearToDb(userLinear) + (float.IsFinite(duckDb) ? duckDb : 0f);
        return Math.Max(DbFloor, Math.Min(db, 12f));
    }

    /// <summary>Должна ли шина быть заглушена (нулевая пользовательская громкость или глубокий дакинг).</summary>
    /// <param name="bus">Шина.</param>
    /// <param name="userLinear">Пользовательская громкость группы.</param>
    /// <param name="duckDb">Дакинг, dB.</param>
    public static bool IsBusSilent(AudioBusId bus, float userLinear, float duckDb = 0f)
    {
        _ = bus;
        if (!float.IsFinite(userLinear) || userLinear <= SilenceThreshold)
        {
            return true;
        }

        return float.IsFinite(duckDb) && duckDb <= DbFloor + 0.01f;
    }
}
