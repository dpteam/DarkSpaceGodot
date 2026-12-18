using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Перевод физической ширины 3D-вывески в пиксельную ширину переноса текста.
/// </summary>
/// <remarks>
/// <para>
/// В Godot <c>Label3D.Width</c> задаётся в <b>пикселях</b> и используется для автопереноса, а
/// физический размер вывески — это <c>Width * PixelSize</c>. Если передать в <c>Width</c>
/// метровое значение (например, 2.0 при <c>PixelSize = 0.0034</c>), перенос идёт уже одного
/// символа и строка рисуется вертикальным столбиком из букв. Здесь физическая ширина честно
/// переводится в пиксели и не опускается ниже безопасного минимума.
/// </para>
/// <para>
/// Функция чистая и детерминированная: только арифметика, без Godot и без часов, поэтому
/// покрыта unit-тестами.
/// </para>
/// </remarks>
public static class HubSignMetrics
{
    /// <summary>Минимальная ширина переноса в кеглях: шесть символов в строке — уже читаемо.</summary>
    public const float MinWrapCharacters = 6.0f;

    /// <summary>Разумный верхний предел ширины переноса, пиксели (защита от мусорных значений).</summary>
    public const float MaxWrapWidthPixels = 4096.0f;

    /// <summary>Переводит физическую ширину вывески в пиксельную ширину переноса.</summary>
    /// <param name="worldWidth">Ширина текстового блока в метрах (как у вывески в сцене).</param>
    /// <param name="pixelSize">Размер одного пикселя <c>Label3D.PixelSize</c>, метры.</param>
    /// <param name="fontSize">Кегль <c>Label3D.FontSize</c>.</param>
    /// <returns>
    /// Ширина в пикселях для <c>Label3D.Width</c>; 0, если исходные значения непригодны
    /// (нечисловые, нулевые или отрицательные) — тогда перенос отключается, а не ломается.
    /// </returns>
    public static float WrapWidthPixels(float worldWidth, float pixelSize, int fontSize)
    {
        if (!float.IsFinite(worldWidth) || worldWidth <= 0.0f
            || !float.IsFinite(pixelSize) || pixelSize <= 0.0f
            || fontSize <= 0)
        {
            return 0.0f;
        }

        float pixels = MathF.Min(worldWidth / pixelSize, MaxWrapWidthPixels);
        float minimum = fontSize * MinWrapCharacters;
        return MathF.Max(pixels, minimum);
    }
}