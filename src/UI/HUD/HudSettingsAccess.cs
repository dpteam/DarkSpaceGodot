using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Hud;

/// <summary>
/// Тонкий мост UI ↔ Core для настроек HUD: отдаёт текущий раздел <c>hud</c> из
/// <c>user://settings.json</c> и применяет прозрачность к рисованным оверлеям.
/// </summary>
/// <remarks>
/// <para>
/// Оверлеи читают настройку каждый кадр (это O(1) без аллокаций), поэтому изменения из панели
/// «Графика и эффекты → HUD» применяются живьём — без перезапуска, новых сцен и загрузочных
/// экранов. Политика видимости остаётся чистой в <see cref="HudVisibilityPolicy"/>; здесь только
/// доступ к файлу настроек и <see cref="CanvasItem.Modulate"/>.
/// </para>
/// <para>
/// Один и тот же доступ используют полёт, поверхность и хаб станции — HUD остаётся частью одного
/// бесшовного мира, а не отдельного экрана.
/// </para>
/// </remarks>
public static class HudSettingsAccess
{
    /// <summary>Текущие настройки HUD (с ленивой загрузкой файла настроек).</summary>
    public static HudSettings Current
    {
        get
        {
            SettingsStore.EnsureLoaded();
            return SettingsStore.Current.Hud;
        }
    }

    /// <summary>Текущий множитель непрозрачности HUD (0.6..1.0).</summary>
    public static float Opacity => HudVisibilityPolicy.Opacity(Current);

    /// <summary>
    /// Применяет непрозрачность HUD к узлу: меняет только альфу <see cref="CanvasItem.Modulate"/>,
    /// не трогая цвета и вёрстку оверлея.
    /// </summary>
    /// <param name="item">Оверлей/слой HUD; <see langword="null"/> игнорируется.</param>
    public static void ApplyOpacity(CanvasItem? item)
    {
        if (item is null || !GodotObject.IsInstanceValid(item))
        {
            return;
        }

        float alpha = Opacity;
        Color modulate = item.Modulate;
        if (Mathf.IsEqualApprox(modulate.A, alpha))
        {
            return;
        }

        item.Modulate = new Color(modulate.R, modulate.G, modulate.B, alpha);
    }

    /// <summary>Масштаб HUD в процентах (75..150) — для диагностики и подсказок интерфейса.</summary>
    /// <returns>Нормализованный процент масштаба.</returns>
    public static int ScalePercent => Current.ScalePercent;

    /// <summary>Раздел HUD из переданных настроек (без обращения к файлу).</summary>
    /// <param name="settings">Настройки игры.</param>
    /// <returns>Секция HUD (создаётся при отсутствии).</returns>
    public static HudSettings Of(GameSettings settings) => settings.Hud;
}