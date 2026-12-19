using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>
/// Чистая раскладка модальной панели диалога NPC в хабе станции (логическая сетка 640×480).
/// </summary>
/// <remarks>
/// <para>
/// Раньше геометрия панели жила константами внутри <c>StationDialoguePanel</c>, а строки
/// обрезались «бинарным поиском по символам» (<c>RunUiFormat.FitSingleLine</c>): статус
/// «Кредиты … · Топливо …» резался посреди слова и упирался в правый край рамки, а имя/роль/
/// варианты могли вылезти за панель. Здесь собраны бюджеты ширины и высоты, перенос по словам
/// (<see cref="HudTextLayout"/>) и безопасные зоны; вид только измеряет шрифт и рисует.
/// </para>
/// <para>
/// Статус занимает отдельную правую колонку шапки: сначала резервируется она, затем имя
/// получает остаток и переносится/обрывается по словам. Поэтому длинный статус не наезжает
/// на заголовок и не выходит за рамку ни при какой длине строки.
/// </para>
/// </remarks>
public static class DialoguePanelLayout
{
    /// <summary>Левый край панели, логические пиксели.</summary>
    public const float PanelX = 18f;

    /// <summary>Верхний край панели, логические пиксели.</summary>
    public const float PanelY = 208f;

    /// <summary>Ширина панели, логические пиксели.</summary>
    public const float PanelWidth = 604f;

    /// <summary>Высота панели, логические пиксели.</summary>
    public const float PanelHeight = 258f;

    /// <summary>Безопасное поле 640×480, в которое обязана влезать панель.</summary>
    public const float SafeMargin = 14f;

    /// <summary>Горизонтальный отступ текста шапки от левого края панели (место портрета).</summary>
    public const float HeaderInsetX = 90f;

    /// <summary>Отступ правого края текста шапки от правого края панели.</summary>
    public const float HeaderInsetRight = 14f;

    /// <summary>Зазор между колонкой имени и колонкой статуса.</summary>
    public const float HeaderColumnGap = 8f;

    /// <summary>Желаемая ширина колонки статуса, логические пиксели.</summary>
    public const float PreferredStatusWidth = 210f;

    /// <summary>Минимальная ширина колонки статуса, при которой он ещё читается.</summary>
    public const float MinStatusWidth = 120f;

    /// <summary>Минимальная ширина колонки имени/роли, которую статус обязан оставить.</summary>
    public const float MinHeaderTextWidth = 170f;

    /// <summary>Сколько строк максимум занимает статус в шапке.</summary>
    public const int StatusMaxLines = 2;

    /// <summary>Базовая линия первой строки статуса относительно верха панели.</summary>
    public const float StatusFirstBaselineY = 20f;

    /// <summary>Высота строки статуса, логические пиксели.</summary>
    public const float StatusLineHeight = 12f;

    /// <summary>Боковой отступ печатающегося текста, логические пиксели.</summary>
    public const float BodyInsetX = 14f;

    /// <summary>Сколько строк максимум занимает тело диалога.</summary>
    public const int BodyMaxLines = 3;

    /// <summary>Боковой отступ нижней подсказки, логические пиксели.</summary>
    public const float FooterInset = 14f;

    /// <summary>Боковой отступ строк выбора от края панели, логические пиксели.</summary>
    public const float ChoiceInsetX = 12f;

    /// <summary>Внутренний отступ текста строки выбора, логические пиксели.</summary>
    public const float ChoiceTextInset = 18f;

    /// <summary>Высота шага строки выбора, логические пиксели.</summary>
    public const float ChoiceRowHeight = 19f;

    /// <summary>Высота подсветки строки выбора, логические пиксели.</summary>
    public const float ChoiceRectHeight = 18f;

    /// <summary>Отступ блока выбора от нижнего края панели, логические пиксели.</summary>
    public const float ChoiceBottomInset = 24f;

    /// <summary>Прямоугольник панели в логической сетке 640×480.</summary>
    public static HudRect Panel { get; } = new(PanelX, PanelY, PanelWidth, PanelHeight);

    /// <summary>Ширина текста тела диалога с учётом отступов.</summary>
    public static float BodyTextWidth => Math.Max(0f, PanelWidth - (BodyInsetX * 2f));

    /// <summary>Ширина текста строки выбора с учётом отступов и маркера.</summary>
    public static float ChoiceTextWidth => Math.Max(0f, PanelWidth - (ChoiceInsetX * 2f) - ChoiceTextInset);

    /// <summary>Ширина текста нижней подсказки с учётом отступов.</summary>
    public static float FooterTextWidth => Math.Max(0f, PanelWidth - (FooterInset * 2f));

    /// <summary>Лежит ли прямоугольник целиком в безопасном поле кадра 640×480.</summary>
    /// <param name="box">Проверяемый прямоугольник.</param>
    /// <param name="margin">Требуемое поле от краёв кадра.</param>
    /// <returns><see langword="true"/>, если панель не выходит за безопасную зону.</returns>
    public static bool IsInsideSafeArea(HudRect box, float margin = SafeMargin)
    {
        if (!float.IsFinite(box.X) || !float.IsFinite(box.Y)
            || !float.IsFinite(box.Width) || !float.IsFinite(box.Height)
            || !float.IsFinite(margin))
        {
            return false;
        }

        float edge = Math.Max(0f, margin);
        return box.Width > 0f
            && box.Height > 0f
            && box.X >= edge
            && box.Y >= edge
            && box.Right <= HudLayoutZones.DesignWidth - edge
            && box.Bottom <= HudLayoutZones.DesignHeight - edge;
    }

    /// <summary>
    /// Ширина правой колонки статуса: желаемая, но не в ущерб минимальной колонке имени и
    /// не шире остатка шапки после отступов и зазора.
    /// </summary>
    /// <param name="panelWidth">Ширина панели, логические пиксели.</param>
    /// <returns>Ширина колонки статуса (0, если места нет).</returns>
    public static float StatusWidth(float panelWidth)
    {
        if (!float.IsFinite(panelWidth) || panelWidth <= 0f)
        {
            return 0f;
        }

        float available = panelWidth - HeaderInsetX - HeaderInsetRight - HeaderColumnGap;
        if (available <= 0f)
        {
            return 0f;
        }

        float cap = Math.Max(0f, available - MinHeaderTextWidth);
        float width = Math.Min(PreferredStatusWidth, cap);
        return Math.Max(width, Math.Min(MinStatusWidth, available));
    }

    /// <summary>
    /// Ширина левой колонки шапки (имя, роль, «штука»): остаток после отступов, зазора и
    /// колонки статуса. Именно она не даёт имени наехать на статус.
    /// </summary>
    /// <param name="panelWidth">Ширина панели, логические пиксели.</param>
    /// <param name="hasStatus">Есть ли непустой статус (его колонка резервируется).</param>
    /// <returns>Неотрицательная ширина текста шапки.</returns>
    public static float HeaderTextWidth(float panelWidth, bool hasStatus)
    {
        if (!float.IsFinite(panelWidth) || panelWidth <= 0f)
        {
            return 0f;
        }

        float statusWidth = hasStatus ? StatusWidth(panelWidth) : 0f;
        return HudTextLayout.ReserveWidth(
            panelWidth,
            HeaderInsetX,
            HeaderInsetRight,
            statusWidth,
            HeaderColumnGap);
    }

    /// <summary>
    /// Переносит строку статуса по словам в колонку статуса. В последней строке ставится
    /// многоточие, если текст не влез целиком.
    /// </summary>
    /// <param name="status">Строка статуса (пустая — пустой список).</param>
    /// <param name="measure">Измерение ширины строки шрифтом вызывающей стороны.</param>
    /// <param name="panelWidth">Ширина панели, логические пиксели.</param>
    /// <returns>Не более <see cref="StatusMaxLines"/> строк, каждая не шире колонки статуса.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> StatusLines(string? status, Func<string, float> measure, float panelWidth)
        => HudTextLayout.WrapWordsMeasured(status, measure, StatusWidth(panelWidth), StatusMaxLines);

    /// <summary>
    /// Переносит тело диалога по словам в ширину панели с ограничением числа строк.
    /// </summary>
    /// <param name="text">Полный текст узла (переводы строк схлопываются в пробелы).</param>
    /// <param name="measure">Измерение ширины строки шрифтом вызывающей стороны.</param>
    /// <returns>Не более <see cref="BodyMaxLines"/> строк без выхода за ширину панели.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> BodyLines(string? text, Func<string, float> measure)
        => HudTextLayout.WrapWordsMeasured(text, measure, BodyTextWidth, BodyMaxLines);

    /// <summary>Обрезает строку шапки по границе слова под ширину левой колонки.</summary>
    /// <param name="text">Исходная строка.</param>
    /// <param name="measure">Измерение ширины строки шрифтом вызывающей стороны.</param>
    /// <param name="panelWidth">Ширина панели, логические пиксели.</param>
    /// <param name="hasStatus">Есть ли непустой статус.</param>
    /// <returns>Строка с многоточием, если не помещалась; иначе исходная.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static string FitHeaderLine(string? text, Func<string, float> measure, float panelWidth, bool hasStatus)
        => HudTextLayout.FitWordsMeasured(text, measure, HeaderTextWidth(panelWidth, hasStatus));

    /// <summary>Обрезает подпись варианта ответа по границе слова под ширину строки выбора.</summary>
    /// <param name="text">Подпись с маркером и номером.</param>
    /// <param name="measure">Измерение ширины строки шрифтом вызывающей стороны.</param>
    /// <returns>Строка с многоточием, если не помещалась.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static string FitChoice(string? text, Func<string, float> measure)
        => HudTextLayout.FitWordsMeasured(text, measure, ChoiceTextWidth);

    /// <summary>Обрезает нижнюю подсказку по границе слова под ширину панели.</summary>
    /// <param name="text">Подсказка управления.</param>
    /// <param name="measure">Измерение ширины строки шрифтом вызывающей стороны.</param>
    /// <returns>Строка с многоточием, если не помещалась.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static string FitFooter(string? text, Func<string, float> measure)
        => HudTextLayout.FitWordsMeasured(text, measure, FooterTextWidth);

    /// <summary>
    /// Прямоугольник строки выбора: блок прижат к низу панели над нижней подсказкой.
    /// </summary>
    /// <param name="index">Индекс строки (0 — верхняя).</param>
    /// <param name="visibleCount">Сколько строк выбора видно (0 — пустой прямоугольник).</param>
    /// <returns>Прямоугольник в логической сетке 640×480 (пустой при некорректных аргументах).</returns>
    public static HudRect ChoiceRow(int index, int visibleCount)
    {
        if (index < 0 || visibleCount <= 0 || index >= visibleCount)
        {
            return new HudRect(0f, 0f, 0f, 0f);
        }

        float rowsBottom = Panel.Bottom - ChoiceBottomInset;
        float rowsTop = rowsBottom - (visibleCount * ChoiceRowHeight);
        return new HudRect(
            PanelX + ChoiceInsetX,
            rowsTop + (index * ChoiceRowHeight),
            Math.Max(0f, PanelWidth - (ChoiceInsetX * 2f)),
            ChoiceRectHeight);
    }
}