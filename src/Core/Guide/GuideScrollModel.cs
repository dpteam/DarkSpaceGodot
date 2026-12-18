using System;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Guide;

/// <summary>
/// Состояние прокрутки статьи «Путеводителя»: смещение, всего строк и сколько влезает на экран.
/// </summary>
/// <param name="Offset">Верхняя видимая строка (0 — начало статьи).</param>
/// <param name="TotalLines">Всего визуальных строк тела.</param>
/// <param name="VisibleLines">Сколько строк влезает в область тела.</param>
/// <remarks>
/// Неизменяемая модель: все операции возвращают новое состояние и всегда зажимают смещение
/// в <c>[0, MaxOffset]</c>, поэтому прокрутка не «прыгает» и не уезжает в пустоту после
/// изменения размера окна или количества строк.
/// </remarks>
public readonly record struct GuideScrollState(int Offset, int TotalLines, int VisibleLines)
{
    /// <summary>Пустое состояние без содержимого.</summary>
    public static GuideScrollState Empty { get; } = new(0, 0, 0);

    /// <summary>Создаёт состояние с началом в первой строке.</summary>
    /// <param name="totalLines">Всего строк (отрицательные трактуются как 0).</param>
    /// <param name="visibleLines">Видимых строк (отрицательные трактуются как 0).</param>
    /// <returns>Состояние с <see cref="Offset"/> = 0.</returns>
    public static GuideScrollState Create(int totalLines, int visibleLines)
        => new(0, Math.Max(0, totalLines), Math.Max(0, visibleLines));

    /// <summary>Максимальное смещение: дальше прокручивать нечего.</summary>
    public int MaxOffset => Math.Max(0, TotalLines - VisibleLines);

    /// <summary>true, если выше есть скрытые строки.</summary>
    public bool HasAbove => Offset > 0;

    /// <summary>true, если ниже есть скрытые строки.</summary>
    public bool HasBelow => Offset < MaxOffset;

    /// <summary>Сколько строк скрыто ниже окна.</summary>
    public int LinesBelow => Math.Max(0, TotalLines - VisibleLines - Offset);

    /// <summary>Сколько строк скрыто выше окна.</summary>
    public int LinesAbove => Math.Clamp(Offset, 0, Math.Max(0, TotalLines));

    /// <summary>true, если видно начало статьи.</summary>
    public bool IsAtStart => Offset <= 0;

    /// <summary>true, если видно окончание статьи.</summary>
    public bool IsAtEnd => Offset >= MaxOffset;

    /// <summary>Меняет только видимое окно, сохраняя позицию чтения.</summary>
    /// <param name="visibleLines">Новое количество видимых строк.</param>
    /// <returns>Состояние с зажатым смещением.</returns>
    public GuideScrollState WithWindow(int visibleLines)
        => new(
            Math.Clamp(Offset, 0, Math.Max(0, TotalLines - Math.Max(0, visibleLines))),
            TotalLines,
            Math.Max(0, visibleLines));

    /// <summary>Задаёт смещение с зажимом в допустимый диапазон.</summary>
    /// <param name="offset">Желаемое смещение.</param>
    /// <returns>Новое состояние.</returns>
    public GuideScrollState WithOffset(int offset)
        => new(Math.Clamp(offset, 0, MaxOffset), TotalLines, VisibleLines);

    /// <summary>Прокручивает на <paramref name="delta"/> строк (минус — вверх).</summary>
    /// <param name="delta">Сдвиг в строках.</param>
    /// <returns>Новое состояние.</returns>
    public GuideScrollState ScrollBy(int delta)
        => WithOffset(Offset + delta);
}

/// <summary>Ползунок прокрутки: чистая геометрия для индикатора справа от текста.</summary>
public static class GuideScrollBar
{
    /// <summary>
    /// Считает прямоугольник ползунка в дорожке.
    /// </summary>
    /// <param name="track">Прямоугольник дорожки (справа от текста).</param>
    /// <param name="state">Состояние прокрутки.</param>
    /// <param name="minThumbHeight">Минимальная высота ползунка в пикселях.</param>
    /// <returns>
    /// Прямоугольник ползунка или <see langword="null"/>, если прокручивать нечего
    /// (контент помещается целиком или дорожка вырождена).
    /// </returns>
    public static HudRect? Thumb(HudRect track, GuideScrollState state, float minThumbHeight)
    {
        if (track.IsEmpty || state.TotalLines <= 0 || state.VisibleLines <= 0 || state.TotalLines <= state.VisibleLines)
        {
            return null;
        }

        float minHeight = Math.Clamp(minThumbHeight, 0f, track.Height);
        float height = track.Height * state.VisibleLines / state.TotalLines;
        height = Math.Clamp(height, minHeight, track.Height);

        float span = track.Height - height;
        float progress = state.MaxOffset <= 0 ? 0f : (float)state.Offset / state.MaxOffset;
        float top = track.Y + (span * Math.Clamp(progress, 0f, 1f));
        return new HudRect(track.X, top, track.Width, height);
    }
}

/// <summary>Окно прокрутки списка разделов/статей: видимые строки и удержание выбора в кадре.</summary>
public static class GuideListWindow
{
    /// <summary>Сколько строк помещается по высоте.</summary>
    /// <param name="top">Верхняя граница области строк.</param>
    /// <param name="bottom">Нижняя граница области строк.</param>
    /// <param name="rowHeight">Высота строки (&gt; 0).</param>
    /// <returns>Количество строк, не меньше нуля.</returns>
    public static int VisibleRows(float top, float bottom, float rowHeight)
    {
        if (rowHeight <= 0f)
        {
            return 0;
        }

        return Math.Max(0, (int)MathF.Floor((bottom - top) / rowHeight));
    }

    /// <summary>Размер страницы для PageUp/PageDown: хотя бы одна строка.</summary>
    /// <param name="visibleRows">Видимых строк.</param>
    /// <returns>Шаг страницы.</returns>
    public static int PageSize(int visibleRows) => Math.Max(1, visibleRows);

    /// <summary>Максимальное смещение списка.</summary>
    /// <param name="count">Всего строк.</param>
    /// <param name="visibleRows">Видимых строк.</param>
    /// <returns>Максимальное смещение (0, если всё помещается).</returns>
    public static int MaxScroll(int count, int visibleRows)
        => Math.Max(0, Math.Max(0, count) - Math.Max(0, visibleRows));

    /// <summary>Сдвигает окно так, чтобы выбранная строка была видна.</summary>
    /// <param name="selected">Индекс выбранной строки.</param>
    /// <param name="count">Всего строк.</param>
    /// <param name="visibleRows">Видимых строк.</param>
    /// <param name="scroll">Текущее смещение.</param>
    /// <returns>Новое смещение в допустимых границах.</returns>
    public static int EnsureVisible(int selected, int count, int visibleRows, int scroll)
    {
        if (count <= 0)
        {
            return 0;
        }

        int visible = Math.Max(1, visibleRows);
        int result = scroll;
        if (selected < result)
        {
            result = selected;
        }
        else if (selected >= result + visible)
        {
            result = selected - visible + 1;
        }

        return Math.Clamp(result, 0, MaxScroll(count, visible));
    }
}