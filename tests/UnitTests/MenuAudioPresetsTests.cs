using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты пресетов громкости меню: значения в [0; 1], «Стандарт» совпадает с дефолтами
/// микса, применение/определение активного пресета, сброс при ручном изменении и клампы.
/// </summary>
public sealed class MenuAudioPresetsTests
{
    [Fact]
    public void AllPresets_HaveUniqueIdsTitlesAndVolumesInRange()
    {
        IReadOnlyList<MenuAudioPreset> all = MenuAudioPresets.All;
        Assert.Equal(4, all.Count);

        var ids = new HashSet<MenuAudioPresetId>();
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (MenuAudioPreset preset in all)
        {
            Assert.True(ids.Add(preset.Id), $"дубликат id: {preset.Id}");
            Assert.True(titles.Add(preset.Title), $"дубликат названия: {preset.Title}");
            Assert.False(string.IsNullOrWhiteSpace(preset.Hint));
            foreach (AudioGroup group in Enum.GetValues<AudioGroup>())
            {
                float value = preset.GetVolume(group);
                Assert.True(float.IsFinite(value));
                Assert.InRange(value, 0f, 1f);
            }
        }

        // Кнопки интерфейса перебирают идентификаторы по порядку значений enum.
        for (int i = 0; i < all.Count; i++)
        {
            Assert.Equal((MenuAudioPresetId)i, all[i].Id);
            Assert.Same(all[i], MenuAudioPresets.Get((MenuAudioPresetId)i));
        }
    }

    [Fact]
    public void StandardPreset_MatchesAudioMixDefaults()
    {
        MenuAudioPreset standard = MenuAudioPresets.Get(MenuAudioPresetId.Standard);
        Assert.Equal(AudioMixMath.DefaultMasterVolume, standard.Master);
        Assert.Equal(AudioMixMath.DefaultMusicVolume, standard.Music);
        Assert.Equal(AudioMixMath.DefaultAmbienceVolume, standard.Ambience);
        Assert.Equal(AudioMixMath.DefaultEffectsVolume, standard.Effects);
        Assert.Equal(AudioMixMath.DefaultUiVolume, standard.Ui);
        Assert.Equal(MenuAudioPresetId.Standard, MenuAudioPresets.Detect(new GameSettings())?.Id);
    }

    [Theory]
    [InlineData(MenuAudioPresetId.Standard)]
    [InlineData(MenuAudioPresetId.Quiet)]
    [InlineData(MenuAudioPresetId.Headphones)]
    [InlineData(MenuAudioPresetId.Loud)]
    public void Apply_SetsAllGroupsAndDetectFindsPreset(MenuAudioPresetId id)
    {
        var settings = new GameSettings
        {
            MasterVolume = 0.01f,
            MusicVolume = 0.99f,
            AmbienceVolume = 0.33f,
            EffectsVolume = 0.12f,
            UiVolume = 0.5f,
        };

        MenuAudioPreset applied = MenuAudioPresets.Apply(settings, id);
        Assert.Equal(id, applied.Id);
        foreach (AudioGroup group in Enum.GetValues<AudioGroup>())
        {
            Assert.Equal(applied.GetVolume(group), settings.GetVolume(group), 5);
        }

        Assert.Equal(id, MenuAudioPresets.Detect(settings)?.Id);
        Assert.Equal(id, MenuAudioPresets.DetectId(settings));
    }

    [Fact]
    public void Detect_ReturnsNullAfterManualVolumeChange()
    {
        var settings = new GameSettings();
        MenuAudioPresets.Apply(settings, MenuAudioPresetId.Quiet);
        Assert.NotNull(MenuAudioPresets.Detect(settings));

        // Ручной слайдер идёт шагом 1% — сдвиг на один шаг сбрасывает активный пресет.
        settings.SetVolume(AudioGroup.Music, settings.MusicVolume + 0.01f);
        Assert.Null(MenuAudioPresets.Detect(settings));
        Assert.Null(MenuAudioPresets.DetectId(settings));
    }

    [Fact]
    public void Detect_ToleratesRoundingWithinHalfPercent()
    {
        var settings = new GameSettings();
        MenuAudioPresets.Apply(settings, MenuAudioPresetId.Headphones);
        settings.SetVolume(AudioGroup.Ui, settings.UiVolume + 0.004f);

        Assert.Equal(MenuAudioPresetId.Headphones, MenuAudioPresets.Detect(settings)?.Id);
    }

    [Fact]
    public void Detect_IgnoresNonFiniteSettingsValues()
    {
        var settings = new GameSettings { MasterVolume = float.NaN };
        Assert.Null(MenuAudioPresets.Detect(settings));
    }

    [Fact]
    public void ClampVolume_HandlesOutOfRangeAndNonFiniteValues()
    {
        Assert.Equal(0f, MenuAudioPresets.ClampVolume(-5f, 0.8f));
        Assert.Equal(1f, MenuAudioPresets.ClampVolume(5f, 0.8f));
        Assert.Equal(0.42f, MenuAudioPresets.ClampVolume(0.42f, 0.8f));
        Assert.Equal(0.8f, MenuAudioPresets.ClampVolume(float.NaN, 0.8f));
        Assert.Equal(0.8f, MenuAudioPresets.ClampVolume(float.PositiveInfinity, 0.8f));
        Assert.Equal(0f, MenuAudioPresets.ClampVolume(float.NaN, float.NaN));
    }

    [Fact]
    public void Apply_ClampsSettingsValuesFromAlreadyCorruptedState()
    {
        var settings = new GameSettings
        {
            MasterVolume = float.NaN,
            MusicVolume = 10f,
            AmbienceVolume = -3f,
            EffectsVolume = float.PositiveInfinity,
            UiVolume = 0.5f,
        };

        foreach (MenuAudioPresetId id in Enum.GetValues<MenuAudioPresetId>())
        {
            MenuAudioPresets.Apply(settings, id);
            foreach (AudioGroup group in Enum.GetValues<AudioGroup>())
            {
                float value = settings.GetVolume(group);
                Assert.True(float.IsFinite(value));
                Assert.InRange(value, 0f, 1f);
            }
        }
    }

    [Fact]
    public void NextIndex_WrapsAroundInBothDirections()
    {
        Assert.Equal(1, MenuAudioPresets.NextIndex(0, 1));
        Assert.Equal(0, MenuAudioPresets.NextIndex(3, 1));
        Assert.Equal(3, MenuAudioPresets.NextIndex(0, -1));
        Assert.Equal(0, MenuAudioPresets.NextIndex(1, -1));
        Assert.Equal(2, MenuAudioPresets.NextIndex(2, 4));
    }

    [Fact]
    public void UnknownPresetId_FallsBackToStandard()
    {
        Assert.Same(MenuAudioPresets.Get(MenuAudioPresetId.Standard), MenuAudioPresets.Get((MenuAudioPresetId)999));
    }

    [Fact]
    public void Presets_HaveNoSideEffectsOnJsonFormat()
    {
        // Пресеты — обычные значения GameSettings: формат settings.json не меняется.
        var settings = new GameSettings();
        MenuAudioPresets.Apply(settings, MenuAudioPresetId.Loud);
        string json = settings.ToJson();
        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.Equal(MenuAudioPresetId.Loud, MenuAudioPresets.Detect(parsed)?.Id);
        Assert.DoesNotContain("preset", json, StringComparison.OrdinalIgnoreCase);
    }
}
