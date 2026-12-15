using System;

namespace DarkSpace.Core.Emotes;

/// <summary>
/// Чистая геометрия колеса эмоций: выбор сектора по направлению «мыши/стика»
/// (0 — верх, далее по часовой стрелке), без зависимости от Godot и культуры.
/// </summary>
public static class EmoteWheelMath
{
    /// <summary>Минимальная длина вектора направления, чтобы считать выбор осознанным.</summary>
    public const float Deadzone = 0.35f;

    /// <summary>
    /// Возвращает индекс сектора по вектору направления (<paramref name="dx"/>, <paramref name="dy"/>)
    /// в экранных координатах (Y вниз) или <see langword="null"/>, если вектор короче мёртвой зоны.
    /// </summary>
    /// <param name="dx">Горизонтальная компонента направления (вправо &gt; 0).</param>
    /// <param name="dy">Вертикальная компонента направления (вниз &gt; 0).</param>
    /// <param name="count">Число секторов (обычно 8).</param>
    public static int? SelectSlot(float dx, float dy, int count)
    {
        if (count <= 0 || !float.IsFinite(dx) || !float.IsFinite(dy))
        {
            return null;
        }

        if ((dx * dx) + (dy * dy) < Deadzone * Deadzone)
        {
            return null;
        }

        // Экранные координаты: верх = (0, -1). Атан2 даёт -90° для верха; сдвигаем +90°,
        // чтобы верх стал нулём и сектора шли по часовой стрелке (верх → право → низ → лево).
        float angle = MathF.Atan2(dy, dx) * (180f / MathF.PI);
        float relative = angle + 90f;
        relative = ((relative % 360f) + 360f) % 360f;
        float sector = 360f / count;
        int index = (int)MathF.Floor((relative + (sector * 0.5f)) / sector) % count;
        return index;
    }

    /// <summary>Угол центра сектора в радианах для отрисовки (0 — вправо, -π/2 — верх).</summary>
    public static float SlotCenterAngle(int index, int count)
    {
        if (count <= 0)
        {
            return 0f;
        }

        float step = MathF.PI * 2f / count;
        int normalized = ((index % count) + count) % count;
        return (-MathF.PI * 0.5f) + (normalized * step);
    }
}
