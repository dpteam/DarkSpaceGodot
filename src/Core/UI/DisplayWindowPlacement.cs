using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>Прямоугольник монитора в экранных (виртуальных) координатах, px.</summary>
/// <remarks>
/// Координаты глобальные: у монитора слева от основного <see cref="X"/> отрицательный. DTO нужен,
/// чтобы проверять положение окна без зависимости от Godot (тесты не запускают движок).
/// </remarks>
/// <param name="X">Левая граница, px.</param>
/// <param name="Y">Верхняя граница, px.</param>
/// <param name="Width">Ширина, px.</param>
/// <param name="Height">Высота, px.</param>
public readonly record struct DisplayScreenRect(int X, int Y, int Width, int Height)
{
    /// <summary>Правая граница, px.</summary>
    public int Right => X + Width;

    /// <summary>Нижняя граница, px.</summary>
    public int Bottom => Y + Height;

    /// <summary>true, если прямоугольник вырожден (монитор не сообщил размер).</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Площадь пересечения с прямоугольником окна (0, если не пересекаются).</summary>
    /// <param name="windowX">Левая граница окна, px.</param>
    /// <param name="windowY">Верхняя граница окна, px.</param>
    /// <param name="windowWidth">Ширина окна, px.</param>
    /// <param name="windowHeight">Высота окна, px.</param>
    public long OverlapArea(int windowX, int windowY, int windowWidth, int windowHeight)
    {
        int left = Math.Max(X, windowX);
        int top = Math.Max(Y, windowY);
        int right = Math.Min(Right, windowX + windowWidth);
        int bottom = Math.Min(Bottom, windowY + windowHeight);
        if (right <= left || bottom <= top)
        {
            return 0;
        }

        return (long)(right - left) * (bottom - top);
    }
}

/// <summary>
/// Чистая логика восстановления позиции окна: сохранить место игрока, если оно ещё существует,
/// и «спасти» окно на видимом мониторе, если сохранённая позиция уехала за пределы всех экранов
/// (отключили монитор, поменяли раскладку, битые координаты).
/// </summary>
/// <remarks>
/// <para>
/// Минимум видимой площади — <see cref="MinVisibleWidth"/>×<see cref="MinVisibleHeight"/>:
/// этого хватает, чтобы ухватить заголовок мышью и перетащить окно. Пока окно видно сильнее,
/// позиция не меняется вообще — multi-monitor раскладки и «окно на стыке» не ломаются.
/// </para>
/// <para>
/// Функции детерминированы, не зависят от времени/ГСЧ и не трогают Godot: при равном
/// пересечении выбирается первый монитор в списке (обычно основной), поэтому результат
/// воспроизводим в тестах и между запусками.
/// </para>
/// </remarks>
public static class DisplayWindowPlacement
{
    /// <summary>Минимальная видимая ширина окна, px (заголовок можно ухватить мышью).</summary>
    public const int MinVisibleWidth = 96;

    /// <summary>Минимальная видимая высота окна, px.</summary>
    public const int MinVisibleHeight = 48;

    /// <summary>
    /// Разрешает сохранённую позицию окна под текущую раскладку мониторов.
    /// </summary>
    /// <param name="savedX">Сохранённая левая граница окна, px.</param>
    /// <param name="savedY">Сохранённая верхняя граница окна, px.</param>
    /// <param name="windowWidth">Ширина окна, px (значение не больше 0 трактуется как 1).</param>
    /// <param name="windowHeight">Высота окна, px (значение не больше 0 трактуется как 1).</param>
    /// <param name="screens">Прямоугольники мониторов в экранных координатах (может быть пустым).</param>
    /// <param name="x">Итоговая левая граница окна, px.</param>
    /// <param name="y">Итоговая верхняя граница окна, px.</param>
    /// <returns>
    /// <see langword="true"/>, если позиция выбрана (сохранённая или «спасённая»);
    /// <see langword="false"/>, если списка мониторов нет — тогда окно лучше не трогать.
    /// </returns>
    public static bool TryResolve(
        int savedX,
        int savedY,
        int windowWidth,
        int windowHeight,
        IReadOnlyList<DisplayScreenRect>? screens,
        out int x,
        out int y)
    {
        x = savedX;
        y = savedY;
        if (screens is null || screens.Count == 0)
        {
            return false;
        }

        int width = Math.Max(1, windowWidth);
        int height = Math.Max(1, windowHeight);

        // Порог видимости не может превышать само окно: маленькое окно считается видимым целиком.
        long minVisibleArea = (long)Math.Min(MinVisibleWidth, width) * Math.Min(MinVisibleHeight, height);

        long visibleArea = 0;
        int bestIndex = -1;
        int firstIndex = -1;
        long bestOverlap = 0;
        for (int i = 0; i < screens.Count; i++)
        {
            DisplayScreenRect screen = screens[i];
            if (screen.IsEmpty)
            {
                continue;
            }

            if (firstIndex < 0)
            {
                firstIndex = i;
            }

            long overlap = screen.OverlapArea(savedX, savedY, width, height);
            visibleArea += overlap;
            if (overlap > bestOverlap)
            {
                bestOverlap = overlap;
                bestIndex = i;
            }
        }

        if (visibleArea >= minVisibleArea)
        {
            // Место игрока ещё существует — возвращаем его без изменений.
            return true;
        }

        // Все мониторы пустые: раскладку не знаем, позицию не выдумываем.
        if (firstIndex < 0)
        {
            return false;
        }

        // Окно уехало за пределы экранов: центр монитора, с которым было наибольшее пересечение
        // (обычно тот, где игрок окно оставил); если пересечения нет вовсе — первый монитор
        // (обычно основной). Окно больше монитора выравниваем по левому верхнему краю, чтобы
        // заголовок остался доступен.
        DisplayScreenRect host = screens[bestIndex >= 0 ? bestIndex : firstIndex];
        x = width > host.Width ? host.X : host.X + ((host.Width - width) / 2);
        y = height > host.Height ? host.Y : host.Y + ((host.Height - height) / 2);
        return true;
    }
}