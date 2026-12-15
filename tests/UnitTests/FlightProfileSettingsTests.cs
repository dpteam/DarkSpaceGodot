using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Проверки пользовательского выбора профиля при запуске игры.</summary>
public class FlightProfileSettingsTests
{
    /// <summary>Сохранённый профиль однозначно определяет модель движения.</summary>
    [Theory]
    [InlineData(FlightProfile.ClassicElite, FlightMode.EliteAligned)]
    [InlineData(FlightProfile.Frontier6DOF, FlightMode.Newtonian)]
    public void Profile_RoundTripsAndSelectsFlightMode(FlightProfile profile, FlightMode mode)
    {
        var settings = new GameSettings { Controls = new ControlsSettings { FlightProfile = profile } };

        Assert.True(GameSettings.TryFromJson(settings.ToJson(), out GameSettings loaded));
        Assert.Equal(profile, loaded.Controls.FlightProfile);
        Assert.Equal(mode, loaded.Controls.FlightProfile.ToFlightMode());
    }

    /// <summary>Старые настройки и неизвестный профиль сохраняют классическую физику и остальные параметры.</summary>
    [Theory]
    [InlineData("""{"controls":{"invertFlightY":true}}""")]
    [InlineData("""{"controls":{"flightProfile":99,"invertFlightY":true}}""")]
    public void MissingOrUnknownProfile_DefaultsToClassic(string json)
    {
        Assert.True(GameSettings.TryFromJson(json, out GameSettings loaded));
        Assert.Equal(FlightProfile.ClassicElite, loaded.Controls.FlightProfile);
        Assert.True(loaded.Controls.InvertFlightY);
    }

    /// <summary>Сброс управления возвращает классический профиль и не меняет копию настроек.</summary>
    [Fact]
    public void ResetControls_RestoresClassicAndPreservesCopy()
    {
        var settings = new GameSettings();
        Assert.Equal(FlightProfile.ClassicElite, settings.Controls.FlightProfile);
        settings.Controls.FlightProfile = FlightProfile.Frontier6DOF;
        GameSettings copy = settings.Clone();

        settings.Controls.ResetToDefaults();

        Assert.Equal(FlightProfile.ClassicElite, settings.Controls.FlightProfile);
        Assert.Equal(FlightProfile.Frontier6DOF, copy.Controls.FlightProfile);
    }
}
