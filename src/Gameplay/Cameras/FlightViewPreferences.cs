using DarkSpace.Core.Cameras;
using DarkSpace.Core.Input;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;

namespace DarkSpace.Gameplay.Cameras;

/// <summary>
/// Мост «вид корабля в полёте ↔ настройки»: читает выбранный режим из <c>settings.json</c> и
/// запоминает новый при переключении Z/Share.
/// </summary>
/// <remarks>
/// <para>
/// Выбор вида — настройка представления, а не прогресс мира: в снимки симуляции и golden-хеш
/// он не попадает. Хранение при этом переживает и перезапуск полёта, и перезапуск игры —
/// секция <c>controls</c> сохраняется тем же дебаунсом, что и остальные настройки.
/// </para>
/// <para>
/// Класс тонкий (аналог <see cref="WalkViewPreferences"/>): вся логика перехода и геометрии
/// камеры живёт в чистой <see cref="FlightViewCameraModel"/> и покрыта unit-тестами.
/// </para>
/// </remarks>
public static class FlightViewPreferences
{
    private const string LogCategory = "FlightView";

    /// <summary>Возвращает сохранённый вид корабля (при отсутствии секции — кабина).</summary>
    public static FlightViewMode Recall()
    {
        SettingsStore.EnsureLoaded();
        return SettingsStore.Current.Controls.FlightView;
    }

    /// <summary>Запоминает выбранный вид корабля в настройках управления.</summary>
    /// <param name="mode">Выбранный режим.</param>
    public static void Remember(FlightViewMode mode)
    {
        SettingsStore.EnsureLoaded();
        ControlsSettings controls = SettingsStore.Current.Controls;
        if (controls.FlightView == mode)
        {
            return;
        }

        controls.FlightView = mode;
        SettingsStore.MarkDirty();
        Log.Info(LogCategory, $"Вид корабля сохранён в настройках: {mode}.");
    }
}