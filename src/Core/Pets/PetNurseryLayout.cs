using System;

namespace DarkSpace.Core.Pets;

/// <summary>Прямоугольник в логической сетке панели 640×480 (чистые числа без движка).</summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина.</param>
/// <param name="Height">Высота.</param>
public readonly record struct PetLayoutRect(float X, float Y, float Width, float Height)
{
    /// <summary>Правый край (X + Width).</summary>
    public float Right => X + Width;

    /// <summary>Нижний край (Y + Height).</summary>
    public float Bottom => Y + Height;

    /// <summary>Пересекается ли прямоугольник с другим (площадь пересечения больше точки).</summary>
    /// <param name="other">Другой прямоугольник.</param>
    public bool Intersects(PetLayoutRect other)
        => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>Целиком ли прямоугольник лежит внутри другого.</summary>
    /// <param name="other">Содержащий прямоугольник.</param>
    public bool IsInside(PetLayoutRect other)
        => X >= other.X && Y >= other.Y && Right <= other.Right && Bottom <= other.Bottom;
}

/// <summary>
/// Геометрия карточки питомника в логической сетке 640×480: карточка, блок потребностей и
/// чипы действий. Вынесена в ядро, чтобы раскладку можно было проверить тестом без движка.
/// </summary>
/// <remarks>
/// Панель <c>PetNurseryPanel</c> рисует и обрабатывает клики по этим прямоугольникам, поэтому
/// пересечение чипов (например, «призвать/убрать» поверх первого ряда команд) ловится юнит-тестом.
/// </remarks>
public static class PetNurseryLayout
{
    /// <summary>Левый край карточки питомца.</summary>
    public const float CardX = 272.0f;

    /// <summary>Верхний край карточки питомца.</summary>
    public const float CardY = 66.0f;

    /// <summary>Ширина карточки питомца.</summary>
    public const float CardW = 348.0f;

    /// <summary>Высота карточки питомца.</summary>
    public const float CardH = 356.0f;

    /// <summary>Внутренний отступ чипов/текста карточки.</summary>
    public const float CardPadding = 10.0f;

    /// <summary>Ширина чипа команды.</summary>
    public const float ActionChipW = 78.0f;

    /// <summary>Высота чипа.</summary>
    public const float ChipH = 18.0f;

    /// <summary>Число чипов команд в сетке (слот «призвать/убрать» рисуется отдельно).</summary>
    public const int ActionChipCount = 8;

    /// <summary>Колонок в сетке команд.</summary>
    public const int ActionColumns = 4;

    /// <summary>Горизонтальный шаг сетки команд.</summary>
    public const float ActionPitchX = 82.0f;

    /// <summary>Вертикальный шаг сетки команд.</summary>
    public const float ActionPitchY = 20.0f;

    /// <summary>Смещение сетки команд от верхнего края карточки.</summary>
    public const float ActionTopOffset = 310.0f;

    /// <summary>Смещение ряда чипов «активный/призвать» от верхнего края карточки.</summary>
    public const float ChipRowOffset = 288.0f;

    /// <summary>Ширина чипа «сделать активным».</summary>
    public const float ActivateChipW = 160.0f;

    /// <summary>Ширина чипа «призвать/убрать».</summary>
    public const float SummonChipW = 164.0f;

    /// <summary>Зазор между чипами в одном ряду.</summary>
    public const float ChipGap = 4.0f;

    /// <summary>Нижняя граница блока потребностей (последний бар «привязанность»).</summary>
    public const float NeedsBlockBottom = CardY + 286.0f;

    /// <summary>Прямоугольник карточки питомца.</summary>
    public static PetLayoutRect Card => new(CardX, CardY, CardW, CardH);

    /// <summary>Чип «сделать активным» (левый в ряду над сеткой команд).</summary>
    public static PetLayoutRect ActivateChip
        => new(CardX + CardPadding, CardY + ChipRowOffset, ActivateChipW, ChipH);

    /// <summary>Чип «призвать/убрать» (правый в ряду над сеткой команд, не перекрывает команды).</summary>
    public static PetLayoutRect SummonChip
        => new(CardX + CardPadding + ActivateChipW + ChipGap, CardY + ChipRowOffset, SummonChipW, ChipH);

    /// <summary>Чип команды по индексу 0…<see cref="ActionChipCount"/>−1.</summary>
    /// <param name="index">Индекс команды.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона сетки.</exception>
    public static PetLayoutRect ActionChip(int index)
    {
        if (index < 0 || index >= ActionChipCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс чипа команды вне сетки.");
        }

        int column = index % ActionColumns;
        int row = index / ActionColumns;
        return new PetLayoutRect(
            CardX + CardPadding + (column * ActionPitchX),
            CardY + ActionTopOffset + (row * ActionPitchY),
            ActionChipW,
            ChipH);
    }
}