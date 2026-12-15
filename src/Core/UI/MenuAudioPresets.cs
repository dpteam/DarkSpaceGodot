using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;

namespace DarkSpace.Core.UI;

/// <summary>Идентификаторы готовых пресетов громкости в настройках звука.</summary>
public enum MenuAudioPresetId
{
    /// <summary>Базовый микс по умолчанию.</summary>
    Standard = 0,

    /// <summary>Тихий ночной режим.</summary>
    Quiet = 1,

    /// <summary>Наушники: фон тише, эффекты чётче.</summary>
    Headphones = 2,

    /// <summary>Громкий режим: максимум эффектов.</summary>
    Loud = 3,
}

/// <summary>
/// Один пресет громкости: набор значений пяти групп <see cref="AudioGroup"/> (0..1).
/// </summary>
/// <param name="Id">Идентификатор пресета.</param>
/// <param name="Title">Название на кнопке.</param>
/// <param name="Hint">Короткое пояснение для подсказки.</param>
/// <param name="Master">Общая громкость.</param>
/// <param name="Music">Музыка и меню.</param>
/// <param name="Ambience">Эмбиент.</param>
/// <param name="Effects">Эффекты.</param>
/// <param name="Ui">Интерфейс.</param>
public sealed record MenuAudioPreset(
    MenuAudioPresetId Id,
    string Title,
    string Hint,
    float Master,
    float Music,
    float Ambience,
    float Effects,
    float Ui)
{
    /// <summary>Возвращает значение пресета для указанной группы громкости.</summary>
    /// <param name="group">Группа громкости.</param>
    /// <returns>Громкость 0..1.</returns>
    public float GetVolume(AudioGroup group) => group switch
    {
        AudioGroup.Master => Master,
        AudioGroup.Music => Music,
        AudioGroup.Ambience => Ambience,
        AudioGroup.Effects => Effects,
        AudioGroup.Ui => Ui,
        _ => Master,
    };
}

/// <summary>
/// Чистая логика пресетов громкости для вкладки «ЗВУК» в настройках.
/// </summary>
/// <remarks>
/// Пресеты — это обычные значения пяти групп <see cref="GameSettings"/>, без отдельного поля
/// и без изменения формата <c>settings.json</c>. Активный пресет вычисляется сравнением
/// текущих значений с эталонными; ручное изменение слайдера автоматически сбрасывает подсветку.
/// Ручки громкости применяются через <c>AudioDirector</c> на границе UI.
/// </remarks>
public static class MenuAudioPresets
{
    /// <summary>Допуск сравнения громкостей (полпроцента — шаг слайдера равен 1%).</summary>
    public const float MatchTolerance = 0.005f;

    private static readonly AudioGroup[] AllGroups =
    {
        AudioGroup.Master,
        AudioGroup.Music,
        AudioGroup.Ambience,
        AudioGroup.Effects,
        AudioGroup.Ui,
    };

    private static readonly MenuAudioPreset[] Presets =
    {
        new(
            MenuAudioPresetId.Standard,
            "Стандарт",
            "Базовый микс",
            AudioMixMath.DefaultMasterVolume,
            AudioMixMath.DefaultMusicVolume,
            AudioMixMath.DefaultAmbienceVolume,
            AudioMixMath.DefaultEffectsVolume,
            AudioMixMath.DefaultUiVolume),
        new(MenuAudioPresetId.Quiet, "Тихий", "Ночной режим", 0.55f, 0.35f, 0.40f, 0.55f, 0.50f),
        new(MenuAudioPresetId.Headphones, "Наушники", "Тише фон, чётче эффекты", 0.80f, 0.45f, 0.50f, 0.90f, 0.70f),
        new(MenuAudioPresetId.Loud, "Громкий", "Максимум эффектов", 1.00f, 0.80f, 0.85f, 1.00f, 0.90f),
    };

    /// <summary>Все пресеты в порядке кнопок интерфейса.</summary>
    public static IReadOnlyList<MenuAudioPreset> All => Presets;

    /// <summary>Возвращает пресет по идентификатору (неизвестный id даёт «Стандарт»).</summary>
    /// <param name="id">Идентификатор пресета.</param>
    /// <returns>Описание пресета.</returns>
    public static MenuAudioPreset Get(MenuAudioPresetId id)
    {
        foreach (MenuAudioPreset preset in Presets)
        {
            if (preset.Id == id)
            {
                return preset;
            }
        }

        return Presets[0];
    }

    /// <summary>
    /// Определяет активный пресет по текущим значениям настроек.
    /// </summary>
    /// <param name="settings">Настройки игры.</param>
    /// <returns>Совпавший пресет либо <see langword="null"/>, если значения изменены вручную.</returns>
    public static MenuAudioPreset? Detect(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (MenuAudioPreset preset in Presets)
        {
            if (Matches(settings, preset))
            {
                return preset;
            }
        }

        return null;
    }

    /// <summary>Определяет идентификатор активного пресета либо <see langword="null"/>.</summary>
    /// <param name="settings">Настройки игры.</param>
    /// <returns>Идентификатор активного пресета или <see langword="null"/>.</returns>
    public static MenuAudioPresetId? DetectId(GameSettings settings) => Detect(settings)?.Id;

    /// <summary>
    /// Применяет пресет к настройкам: выставляет все пять групп с клампом в [0; 1].
    /// </summary>
    /// <param name="settings">Настройки, которые нужно изменить.</param>
    /// <param name="id">Идентификатор пресета.</param>
    /// <returns>Применённый пресет.</returns>
    public static MenuAudioPreset Apply(GameSettings settings, MenuAudioPresetId id)
    {
        ArgumentNullException.ThrowIfNull(settings);
        MenuAudioPreset preset = Get(id);
        foreach (AudioGroup group in AllGroups)
        {
            settings.SetVolume(group, ClampVolume(preset.GetVolume(group), AudioMixMath.DefaultVolume(group)));
        }

        return preset;
    }

    /// <summary>
    /// Зажимает громкость в [0; 1], заменяя NaN/бесконечность значением по умолчанию.
    /// </summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="fallback">Значение при нечисловом вводе.</param>
    /// <returns>Безопасная громкость 0..1.</returns>
    public static float ClampVolume(float value, float fallback)
    {
        if (!float.IsFinite(value))
        {
            return float.IsFinite(fallback) ? Math.Clamp(fallback, 0f, 1f) : 0f;
        }

        return Math.Clamp(value, 0f, 1f);
    }

    /// <summary>Следующий индекс пресета по кругу (для кнопки-переключателя).</summary>
    /// <param name="currentIndex">Текущий индекс.</param>
    /// <param name="step">Шаг (+1/−1).</param>
    /// <returns>Индекс в диапазоне [0; All.Count).</returns>
    public static int NextIndex(int currentIndex, int step)
    {
        int count = Presets.Length;
        return ((currentIndex + step) % count + count) % count;
    }

    private static bool Matches(GameSettings settings, MenuAudioPreset preset)
    {
        foreach (AudioGroup group in AllGroups)
        {
            float current = settings.GetVolume(group);
            if (!float.IsFinite(current) || Math.Abs(current - preset.GetVolume(group)) > MatchTolerance)
            {
                return false;
            }
        }

        return true;
    }
}
