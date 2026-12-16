using System;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class AudioSettingsTests
{
    [Fact]
    public void GameSettings_DefaultsMatchMixMath()
    {
        var settings = new GameSettings();
        Assert.True(settings.SpinEnabled);
        Assert.True(settings.StarsEnabled);
        Assert.True(settings.Ps1Enabled);
        Assert.False(settings.Fullscreen);
        Assert.False(settings.Muted);
        Assert.True(settings.SpacePlasma);
        Assert.Equal(AudioMixMath.DefaultMasterVolume, settings.MasterVolume);
        Assert.Equal(AudioMixMath.DefaultMusicVolume, settings.MusicVolume);
        Assert.Equal(AudioMixMath.DefaultAmbienceVolume, settings.AmbienceVolume);
        Assert.Equal(AudioMixMath.DefaultEffectsVolume, settings.EffectsVolume);
        Assert.Equal(AudioMixMath.DefaultUiVolume, settings.UiVolume);

        Assert.InRange(settings.MasterVolume, 0.80f, 0.87f);
        Assert.InRange(settings.MusicVolume, 0.60f, 0.70f);
        Assert.InRange(settings.AmbienceVolume, 0.65f, 0.75f);
        Assert.InRange(settings.EffectsVolume, 0.80f, 0.90f);
        Assert.InRange(settings.UiVolume, 0.75f, 0.85f);
    }

    [Fact]
    public void GameSettings_SetGetVolumeClampsAndHandlesNaN()
    {
        var settings = new GameSettings();
        foreach (AudioGroup group in Enum.GetValues<AudioGroup>())
        {
            settings.SetVolume(group, 0.42f);
            Assert.Equal(0.42f, settings.GetVolume(group), 5);
        }

        settings.SetVolume(AudioGroup.Master, 5f);
        Assert.Equal(1f, settings.MasterVolume);
        settings.SetVolume(AudioGroup.Master, -3f);
        Assert.Equal(0f, settings.MasterVolume);
        settings.SetVolume(AudioGroup.Music, float.NaN);
        Assert.Equal(AudioMixMath.DefaultMusicVolume, settings.MusicVolume);
        settings.SetVolume(AudioGroup.Ui, float.PositiveInfinity);
        Assert.Equal(AudioMixMath.DefaultUiVolume, settings.UiVolume);

        settings.MasterVolume = float.NaN;
        settings.EffectsVolume = 9f;
        settings.Normalize();
        Assert.Equal(AudioMixMath.DefaultMasterVolume, settings.MasterVolume);
        Assert.Equal(1f, settings.EffectsVolume);

        GameSettings clone = settings.Clone();
        clone.Muted = true;
        clone.UiVolume = 0.1f;
        Assert.False(settings.Muted);
        Assert.NotEqual(settings.UiVolume, clone.UiVolume);
    }

    [Fact]
    public void GameSettings_JsonRoundTrip_IsCultureInvariant()
    {
        var original = new GameSettings
        {
            SpinEnabled = false,
            StarsEnabled = true,
            Ps1Enabled = false,
            Fullscreen = true,
            MasterVolume = 0.73f,
            MusicVolume = 0.37f,
            AmbienceVolume = 0.61f,
            EffectsVolume = 0.92f,
            UiVolume = 0.48f,
            Muted = true,
            SpacePlasma = false,
        };

        CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo previousUiCulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            // Культура с запятой в качестве десятичного разделителя не должна ломать JSON.
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");
            string json = original.ToJson();
            Assert.Contains("\"masterVolume\": 0.73", json);
            Assert.Contains("\"muted\": true", json);
            Assert.Contains("\"spacePlasma\": false", json);

            Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
            Assert.False(parsed.SpinEnabled);
            Assert.True(parsed.StarsEnabled);
            Assert.False(parsed.Ps1Enabled);
            Assert.True(parsed.Fullscreen);
            Assert.Equal(0.73f, parsed.MasterVolume, 5);
            Assert.Equal(0.37f, parsed.MusicVolume, 5);
            Assert.Equal(0.61f, parsed.AmbienceVolume, 5);
            Assert.Equal(0.92f, parsed.EffectsVolume, 5);
            Assert.Equal(0.48f, parsed.UiVolume, 5);
            Assert.True(parsed.Muted);
            Assert.False(parsed.SpacePlasma);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previousCulture;
            Thread.CurrentThread.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void GameSettings_InvalidOrPartialJson_FallsBackSafely()
    {
        Assert.False(GameSettings.TryFromJson(null, out GameSettings fromNull));
        Assert.True(fromNull.SpinEnabled);
        Assert.Equal(AudioMixMath.DefaultMasterVolume, fromNull.MasterVolume);

        Assert.False(GameSettings.TryFromJson("", out _));
        Assert.False(GameSettings.TryFromJson("{ not json", out GameSettings fromBroken));
        Assert.True(fromBroken.StarsEnabled);
        Assert.Equal(AudioMixMath.DefaultUiVolume, fromBroken.UiVolume);

        Assert.False(GameSettings.TryFromJson("null", out _));
        Assert.False(GameSettings.TryFromJson("[]", out _));

        // Частичный JSON: отсутствующие поля берут дефолты, выходящие за диапазон — клампятся.
        string partial = "{\"masterVolume\": 5.0, \"musicVolume\": -2, \"muted\": true, \"unknownField\": 42}";
        Assert.True(GameSettings.TryFromJson(partial, out GameSettings parsed));
        Assert.Equal(1f, parsed.MasterVolume);
        Assert.Equal(0f, parsed.MusicVolume);
        Assert.True(parsed.Muted);
        Assert.True(parsed.SpinEnabled);
        Assert.True(parsed.Ps1Enabled);
        Assert.True(parsed.SpacePlasma);
        Assert.Equal(AudioMixMath.DefaultAmbienceVolume, parsed.AmbienceVolume);

        string badNumbers = "{\"uiVolume\": \"not-a-number\"}";
        Assert.False(GameSettings.TryFromJson(badNumbers, out _));
    }

    [Fact]
    public void GameSettings_LegacyRerollFieldIsIgnored()
    {
        // Старый settings.json мог содержать поле reroll — оно больше не нужно,
        // но загрузка обязана пройти без ошибки, а новое сохранение его не пишет.
        const string legacy = "{\"rerollPlanet\": true, \"reroll\": \"abc\", \"spinEnabled\": false, \"starsEnabled\": true}";
        Assert.True(GameSettings.TryFromJson(legacy, out GameSettings parsed));
        Assert.False(parsed.SpinEnabled);
        Assert.True(parsed.StarsEnabled);

        string saved = parsed.ToJson();
        Assert.DoesNotContain("reroll", saved, StringComparison.OrdinalIgnoreCase);

        foreach (System.Reflection.PropertyInfo property in typeof(GameSettings).GetProperties())
        {
            Assert.DoesNotContain("reroll", property.Name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void AudioMixMath_LinearToDbAndBack()
    {
        Assert.Equal(0f, AudioMixMath.LinearToDb(1f), 4);
        Assert.Equal(1f, AudioMixMath.DbToLinear(0f), 4);
        Assert.Equal(-6.0206f, AudioMixMath.LinearToDb(0.5f), 3);
        Assert.Equal(0.5f, AudioMixMath.DbToLinear(-6.0206f), 3);
        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.LinearToDb(0f));
        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.LinearToDb(AudioMixMath.SilenceThreshold));
        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.LinearToDb(-1f));
        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.LinearToDb(float.NaN));
        Assert.Equal(0f, AudioMixMath.DbToLinear(-200f));
        Assert.Equal(0f, AudioMixMath.DbToLinear(float.NaN));
        Assert.Equal(0f, AudioMixMath.LinearToDb(2f), 4); // >1 клампится к 0 dB
    }

    [Fact]
    public void AudioMixMath_GroupsBusesAndTrims()
    {
        AudioBusId[] buses = AudioMixMath.GetBuses();
        Assert.Equal(9, buses.Length);
        Assert.Equal(AudioBusId.Master, buses[0]);
        Assert.NotSame(buses, AudioMixMath.GetBuses());

        var names = new System.Collections.Generic.HashSet<string>();
        foreach (AudioBusId bus in buses)
        {
            string name = AudioMixMath.BusName(bus);
            Assert.False(string.IsNullOrWhiteSpace(name));
            Assert.True(names.Add(name), $"duplicate bus name {name}");
            float trim = AudioMixMath.TrimDb(bus);
            Assert.InRange(trim, -6f, 0f);
        }

        Assert.Equal("Master", AudioMixMath.BusName(AudioBusId.Master));
        Assert.Equal("Menu", AudioMixMath.BusName(AudioBusId.Menu));
        Assert.Equal("UI", AudioMixMath.BusName(AudioBusId.Ui));
        Assert.Equal("Portal", AudioMixMath.BusName(AudioBusId.Portal));
        Assert.Equal("Flight", AudioMixMath.BusName(AudioBusId.Flight));
        Assert.Equal("Space", AudioMixMath.BusName(AudioBusId.Space));

        Assert.Equal(AudioGroup.Master, AudioMixMath.GroupOf(AudioBusId.Master));
        Assert.Equal(AudioGroup.Music, AudioMixMath.GroupOf(AudioBusId.Menu));
        Assert.Equal(AudioGroup.Ui, AudioMixMath.GroupOf(AudioBusId.Ui));
        Assert.Equal(AudioGroup.Effects, AudioMixMath.GroupOf(AudioBusId.Portal));
        Assert.Equal(AudioGroup.Effects, AudioMixMath.GroupOf(AudioBusId.Flight));
        Assert.Equal(AudioGroup.Effects, AudioMixMath.GroupOf(AudioBusId.Combat));
        Assert.Equal(AudioGroup.Ambience, AudioMixMath.GroupOf(AudioBusId.Space));
        Assert.Equal(AudioGroup.Ambience, AudioMixMath.GroupOf(AudioBusId.Biome));
        Assert.Equal(AudioGroup.Ambience, AudioMixMath.GroupOf(AudioBusId.Fauna));

        foreach (AudioGroup group in Enum.GetValues<AudioGroup>())
        {
            float volume = AudioMixMath.DefaultVolume(group);
            Assert.InRange(volume, 0.5f, 0.95f);
        }
    }

    [Fact]
    public void AudioMixMath_EffectiveDbCombinesTrimUserAndDuck()
    {
        float expectedMaster = AudioMixMath.TrimDb(AudioBusId.Master) + AudioMixMath.LinearToDb(0.85f);
        Assert.Equal(expectedMaster, AudioMixMath.EffectiveDb(AudioBusId.Master, 0.85f), 3);

        float expectedMenu = AudioMixMath.TrimDb(AudioBusId.Menu) + AudioMixMath.LinearToDb(0.65f) - 12f;
        Assert.Equal(expectedMenu, AudioMixMath.EffectiveDb(AudioBusId.Menu, 0.65f, -12f), 3);

        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.EffectiveDb(AudioBusId.Ui, 0f));
        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.EffectiveDb(AudioBusId.Ui, float.NaN));
        Assert.Equal(AudioMixMath.DbFloor, AudioMixMath.EffectiveDb(AudioBusId.Space, 0.7f, -100f));

        // Дакинг −12 дБ ровно на 12 дБ ниже недакованного значения.
        float plain = AudioMixMath.EffectiveDb(AudioBusId.Space, 0.7f);
        float ducked = AudioMixMath.EffectiveDb(AudioBusId.Space, 0.7f, -12f);
        Assert.Equal(plain - 12f, ducked, 3);

        Assert.True(AudioMixMath.IsBusSilent(AudioBusId.Menu, 0f));
        Assert.True(AudioMixMath.IsBusSilent(AudioBusId.Menu, 0.5f, -80f));
        Assert.False(AudioMixMath.IsBusSilent(AudioBusId.Menu, 0.5f, -12f));
        Assert.False(AudioMixMath.IsBusSilent(AudioBusId.Ui, 0.8f));
    }
}
