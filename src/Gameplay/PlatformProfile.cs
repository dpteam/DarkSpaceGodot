using System;
using System.Runtime.InteropServices;

namespace DarkSpace.Gameplay;

/// <summary>
/// Профиль возможностей устройства. На слабых ARM-консолях (Anbernic H700 / Mali-G31, PortMaster)
/// включается щадящий режим: небо/планеты считаются с меньшим числом октав, меню рисуется в 320×240.
/// Переопределяется переменной окружения <c>DARKSPACE_LOW_SPEC=1</c> (включить) или <c>=0</c> (выключить).
/// </summary>
public static class PlatformProfile
{
    /// <summary>Щадящий режим рендера для слабых ARM-устройств (Linux arm64) или при <c>DARKSPACE_LOW_SPEC=1</c>.</summary>
    public static bool LowSpec { get; } = DetectLowSpec();

    private static bool DetectLowSpec()
    {
        string? env = Environment.GetEnvironmentVariable("DARKSPACE_LOW_SPEC");
        if (!string.IsNullOrEmpty(env))
        {
            return env == "1"
                || string.Equals(env, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(env, "on", StringComparison.OrdinalIgnoreCase)
                || string.Equals(env, "yes", StringComparison.OrdinalIgnoreCase);
        }

        return OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
    }
}
