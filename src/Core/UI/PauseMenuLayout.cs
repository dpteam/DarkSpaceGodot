using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Геометрия списка пунктов меню паузы в логической сетке 640×480: высота панели, шаг строк,
/// высота прямоугольника пункта, базовая линия подписи и место строки описания.
/// </summary>
/// <param name="PanelHeight">Итоговая высота панели, px (не больше <see cref="PauseMenuLayout.MaxPanelHeight"/>).</param>
/// <param name="ItemStride">Шаг между верхними краями соседних пунктов, px.</param>
/// <param name="ItemBoxHeight">Высота прямоугольника пункта, px (меньше шага, чтобы рамки не слипались).</param>
/// <param name="ItemBaseline">Смещение базовой линии подписи от верхнего края пункта, px.</param>
/// <param name="ShowDescription">Помещается ли строка описания выбранного пункта над футером.</param>
/// <param name="DescriptionBaseline">Базовая линия описания от верха панели, px (0, если строка не рисуется).</param>
/// <param name="FooterLineY">Y разделительной линии футера от верха панели, px.</param>
public readonly record struct PauseMenuMetrics(
    float PanelHeight,
    float ItemStride,
    float ItemBoxHeight,
    float ItemBaseline,
    bool ShowDescription,
    float DescriptionBaseline,
    float FooterLineY)
{
    /// <summary>Нижний край прямоугольника пункта с индексом <paramref name="index"/> от верха панели, px.</summary>
    /// <param name="index">Индекс пункта (0 — первый).</param>
    /// <returns>Y нижнего края пункта; для отрицательного индекса — верх списка.</returns>
    public float ItemBottom(int index)
        => PauseMenuLayout.ItemsTopOffset + (Math.Max(0, index) * ItemStride) + ItemBoxHeight;
}

/// <summary>
/// Чистая сетка меню паузы: сколько места занимает список пунктов, влезает ли строка описания
/// выбранного пункта и где проходит линия футера. Без Godot и без состояния, поэтому «описание
/// не наезжает на футер» проверяется unit-тестами для любого числа пунктов.
/// </summary>
/// <remarks>
/// <para>
/// Зачем отдельная модель: раньше шаг строк выбирался двумя хардкодными порогами (10 и 11
/// пунктов), а высота панели просто зажималась до 460 px. При полном списке из 13 пунктов
/// (полёт: сохранить, загрузить, настройки, путеводитель, дневник, достижения, ранги, розыск,
/// журнал, завершение смены, выход, выход из игры) строка описания уезжала на 11 px ниже линии
/// футера и накладывалась на строку подсказок. Теперь шаг считается из доступного места, а если
/// описание всё равно не помещается — оно честно не рисуется, а не лезет на футер.
/// </para>
/// <para>
/// Все координаты — от верхнего края панели, ширина панели задаётся вызывающим видом
/// (<c>PauseMenuPanel.PanelWidth</c>) и здесь не участвует.
/// </para>
/// </remarks>
public static class PauseMenuLayout
{
    /// <summary>Отступ списка пунктов от верха панели, px (шапка с заголовком и сессией).</summary>
    public const float ItemsTopOffset = 94f;

    /// <summary>Высота прямоугольника пункта в просторной сетке, px.</summary>
    public const float ItemHeight = 30f;

    /// <summary>Зазор между прямоугольниками пунктов, px.</summary>
    public const float ItemGap = 4f;

    /// <summary>Отступ строки описания от низа списка пунктов, px.</summary>
    public const float DescriptionGap = 16f;

    /// <summary>Высота строки описания (шрифт 9), px.</summary>
    public const float DescriptionTextHeight = 12f;

    /// <summary>Резерв под линию и текст футера под строкой описания, px.</summary>
    public const float FooterReserve = 70f;

    /// <summary>Отступ линии футера от низа панели, px.</summary>
    public const float FooterLineFromBottom = 36f;

    /// <summary>Максимальная высота панели, px: панель должна влезать в кадр 480 с полями.</summary>
    public const float MaxPanelHeight = 460f;

    /// <summary>Минимальная высота прямоугольника пункта, px (ниже подпись 12 px уже не читается).</summary>
    public const float MinItemBoxHeight = 16f;

    /// <summary>
    /// Абсолютный минимум высоты плашки для вырожденно длинных списков (больше 14 пунктов в
    /// меню паузы не бывает): пункт обязан остаться внутри панели, даже если подпись тесновата.
    /// </summary>
    public const float AbsoluteMinItemBoxHeight = 10f;

    /// <summary>Минимальный зазор между уплотнёнными пунктами, px.</summary>
    public const float CompactGap = 2f;

    /// <summary>Абсолютный минимум шага строки для вырожденно длинных списков, px.</summary>
    public const float AbsoluteMinStride = AbsoluteMinItemBoxHeight + CompactGap;

    /// <summary>Отступ базовой линии подписи от низа прямоугольника, px.</summary>
    private const float BaselineInset = 6f;

    /// <summary>Доля высоты прямоугольника для базовой линии подписи (просторная сетка: 20 из 30).</summary>
    private const float BaselineRatio = 2f / 3f;

    /// <summary>Минимальный зазор между описанием и линией футера, px.</summary>
    private const float DescriptionClearance = 2f;

    /// <summary>Высота слоя описания вместе с отступом, px.</summary>
    public const float DescriptionSpan = DescriptionGap + DescriptionTextHeight;

    /// <summary>Шаг строк по умолчанию (просторная сетка), px.</summary>
    public const float DefaultStride = ItemHeight + ItemGap;

    /// <summary>Минимальный шаг уплотнённой строки, px.</summary>
    public const float MinStride = MinItemBoxHeight + CompactGap;

    /// <summary>Считает сетку для заданного числа пунктов.</summary>
    /// <param name="itemCount">Сколько пунктов в списке (отрицательное значение — ноль).</param>
    /// <returns>Метрики, у которых список и строка описания не пересекают футер.</returns>
    public static PauseMenuMetrics Compute(int itemCount)
    {
        int count = Math.Max(0, itemCount);
        float stride = DefaultStride;
        float box = ItemHeight;
        bool showDescription = true;

        // Просторная сетка годится, только если описание встаёт над футером.
        if (count > 0 && !DescriptionFits(count, stride))
        {
            float available = MaxPanelHeight - ItemsTopOffset - FooterReserve - DescriptionSpan;
            float fitted = available / count;
            if (fitted < MinStride)
            {
                // Совсем длинный список: описание — необязательная строка, убираем её, но пункты
                // остаются в кадре и не режутся футером.
                showDescription = false;
                available = MaxPanelHeight - ItemsTopOffset - FooterReserve;
                fitted = available / count;
            }

            stride = Math.Clamp(fitted, AbsoluteMinStride, DefaultStride);
            box = Math.Clamp(stride - CompactGap, AbsoluteMinItemBoxHeight, ItemHeight);
        }

        float contentHeight = (count * stride)
            + (showDescription ? DescriptionSpan : 0f);
        float panelHeight = Math.Min(MaxPanelHeight, ItemsTopOffset + contentHeight + FooterReserve);
        float descriptionBaseline = showDescription ? ItemsTopOffset + (count * stride) + DescriptionGap : 0f;
        float footerLineY = panelHeight - FooterLineFromBottom;
        float baseline = Math.Min(box - BaselineInset, box * BaselineRatio);

        return new PauseMenuMetrics(
            panelHeight,
            stride,
            box,
            Math.Max(1f, baseline),
            showDescription,
            descriptionBaseline,
            footerLineY);
    }

    /// <summary>Влезает ли строка описания над линией футера при заданном шаге строк.</summary>
    /// <param name="count">Число пунктов (&gt; 0).</param>
    /// <param name="stride">Шаг строк, px.</param>
    /// <returns><see langword="true"/>, если описание можно рисовать.</returns>
    private static bool DescriptionFits(int count, float stride)
    {
        float contentHeight = (count * stride) + DescriptionSpan;
        float panelHeight = Math.Min(MaxPanelHeight, ItemsTopOffset + contentHeight + FooterReserve);
        float footerLineY = panelHeight - FooterLineFromBottom;
        float descriptionBaseline = ItemsTopOffset + (count * stride) + DescriptionGap;
        return descriptionBaseline <= footerLineY - DescriptionClearance;
    }
}