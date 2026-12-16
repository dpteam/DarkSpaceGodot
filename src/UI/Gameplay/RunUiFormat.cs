using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Economy;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Общие форматирование, палитра и текстовые хелперы для M0-панелей «Смены» (HUD, доска, «Полётный лист»).
/// </summary>
/// <remarks>
/// Чисто презентационный слой: никаких правил игры здесь нет, все строки формируются из данных
/// снимка в инвариантной культуре, чтобы отображение не зависело от локали ОС.
/// </remarks>
internal static class RunUiFormat
{
    /// <summary>Неоново-зелёный акцент (успех, активные элементы).</summary>
    public static readonly Color Green = new(0.49f, 0.99f, 0.0f);

    /// <summary>Неоново-голубой акцент (информация, рамки).</summary>
    public static readonly Color Cyan = new(0.0f, 0.9f, 0.9f);

    /// <summary>Основной цвет текста.</summary>
    public static readonly Color TextMain = new(0.86f, 0.91f, 0.96f);

    /// <summary>Приглушённый цвет текста.</summary>
    public static readonly Color TextDim = new(0.5f, 0.6f, 0.75f);

    /// <summary>Предупреждение (жёлтый).</summary>
    public static readonly Color Yellow = new(1.0f, 0.82f, 0.28f);

    /// <summary>Опасность/провал (красный).</summary>
    public static readonly Color Red = new(1.0f, 0.32f, 0.28f);

    /// <summary>Тёмный фон панелей.</summary>
    public static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.94f);

    /// <summary>Полупрозрачный тёмный фон HUD-плашек.</summary>
    public static readonly Color HudBg = new(0.012f, 0.017f, 0.032f, 0.86f);

    /// <summary>Затемнение фона под модальными панелями.</summary>
    public static readonly Color Backdrop = new(0.0f, 0.0f, 0.0f, 0.72f);

    /// <summary>Подсветка выбранной карточки.</summary>
    public static readonly Color Highlight = new(0.10f, 0.20f, 0.11f, 0.92f);

    /// <summary>Приглушённая рамка панелей.</summary>
    public static readonly Color DimBorder = new(0.22f, 0.38f, 0.26f, 0.85f);

    /// <summary>Возвращает тот же цвет с заданной прозрачностью.</summary>
    public static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    /// <summary>Форматирует время в мм:сс (округление вверх до целой секунды, как в ядре).</summary>
    public static string Time(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(seconds - 1e-9));
        int minutes = total / 60;
        int remainder = total % 60;
        return minutes.ToString("00", CultureInfo.InvariantCulture)
            + ":"
            + remainder.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Форматирует целое число без разделителей групп (кредиты, очки).</summary>
    public static string Integer(double value)
        => Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>Срок контракта в формате мм:сс (округление вверх до секунды).</summary>
    /// <param name="seconds">Длительность, с.</param>
    public static string Deadline(double seconds) => MissionDeadline.Format(seconds);

    /// <summary>Длительность словами: «5 мин» для длинных, «45 с» для коротких.</summary>
    /// <param name="seconds">Длительность, с.</param>
    public static string DeadlineSpan(double seconds) => MissionDeadline.FormatSpan(seconds);

    /// <summary>Подпись срока предложения: «срок 04:26 (≈5 мин)».</summary>
    /// <param name="deadlineSeconds">Полный срок контракта, с.</param>
    public static string DeadlineLabel(double deadlineSeconds) => MissionDeadline.Describe(deadlineSeconds);

    /// <summary>Подпись остатка активного контракта: «осталось 04:26 (≈5 мин)».</summary>
    /// <param name="remainingSeconds">Остаток срока, с.</param>
    public static string RemainingLabel(double remainingSeconds) => MissionDeadline.DescribeRemaining(remainingSeconds);

    /// <summary>Форматирует число с одним знаком после запятой (прогресс разведки).</summary>
    public static string Decimal1(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Русский заголовок типа контракта для карточек и трекера.</summary>
    public static string TypeTitle(MissionType type) => type switch
    {
        MissionType.Delivery => "ДОСТАВКА",
        MissionType.Survey => "РАЗВЕДКА",
        MissionType.Supply => "СНАБЖЕНИЕ",
        _ => type.ToString().ToUpperInvariant(),
    };

    /// <summary>Короткое описание статуса активного контракта.</summary>
    public static string StatusLabel(MissionStatus status) => status switch
    {
        MissionStatus.Accepted => "принят (на станции)",
        MissionStatus.InTransit => "в пути",
        MissionStatus.ReadyToReport => "готово к сдаче",
        MissionStatus.Completed => "выполнен",
        MissionStatus.Failed => "провален",
        MissionStatus.Expired => "просрочен",
        MissionStatus.Abandoned => "расторгнут",
        _ => "предложение",
    };

    /// <summary>Русское название типа планеты (совпадает со стилем брифингов ядра).</summary>
    public static string PlanetTypeName(PlanetType type) => type switch
    {
        PlanetType.Rocky => "каменистая",
        PlanetType.GasGiant => "газовый гигант",
        PlanetType.Ice => "ледяная",
        PlanetType.Oceanic => "океаническая",
        PlanetType.Volcanic => "вулканическая",
        PlanetType.Toxic => "токсичная",
        PlanetType.Radioactive => "радиоактивная",
        PlanetType.Desert => "пустынная",
        PlanetType.Jungle => "джунглевая",
        PlanetType.Exotic => "экзотическая",
        _ => "неизвестная",
    };

    /// <summary>Название товара по id из каталога (детерминированно, без обращения к рынку).</summary>
    public static string CommodityName(int commodityId)
    {
        if (commodityId < 0 || commodityId >= CommodityCatalog.Count)
        {
            return "—";
        }

        return CommodityCatalog.GetById(commodityId).Name;
    }

    /// <summary>Цвет уведомления по его важности.</summary>
    public static Color NoticeColor(NoticeKind kind) => kind switch
    {
        NoticeKind.Success => Green,
        NoticeKind.Warning => Yellow,
        NoticeKind.Danger => Red,
        _ => Cyan,
    };

    /// <summary>Цвет статуса смены для «Полётного листа».</summary>
    public static Color StatusColor(Core.Simulation.Run.RunStatus status) => status switch
    {
        Core.Simulation.Run.RunStatus.QuotaMet => Green,
        Core.Simulation.Run.RunStatus.TimeExpired => Red,
        Core.Simulation.Run.RunStatus.ShipDestroyed => Red,
        Core.Simulation.Run.RunStatus.Abandoned => Yellow,
        _ => Cyan,
    };

    /// <summary>Обрезает однострочный текст с многоточием, если он не помещается в ширину.</summary>
    public static string FitSingleLine(Font font, string text, float maxWidth, int fontSize)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "…";
        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            string candidate = text[..mid].TrimEnd() + ellipsis;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low <= 0 ? ellipsis : text[..low].TrimEnd() + ellipsis;
    }

    /// <summary>
    /// Подготавливает многострочный текст не длиннее <paramref name="maxLines"/> строк и возвращает
    /// фактическое число строк (нужно для расчёта высоты плашки).
    /// </summary>
    public static string FitMultiline(Font font, string text, float width, int fontSize, int maxLines, out int lineCount)
    {
        lineCount = 1;
        if (string.IsNullOrEmpty(text) || width <= 0f)
        {
            return string.Empty;
        }

        float lineHeight = Math.Max(1f, font.GetHeight(fontSize));
        Vector2 full = font.GetMultilineStringSize(text, HorizontalAlignment.Left, width, fontSize);
        lineCount = Math.Max(1, (int)Math.Round(full.Y / lineHeight));
        if (lineCount <= maxLines)
        {
            return text;
        }

        const string ellipsis = "…";
        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            string candidate = text[..mid].TrimEnd() + ellipsis;
            Vector2 size = font.GetMultilineStringSize(candidate, HorizontalAlignment.Left, width, fontSize);
            if (size.Y <= lineHeight * maxLines + 0.5f)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        lineCount = maxLines;
        return low <= 0 ? ellipsis : text[..low].TrimEnd() + ellipsis;
    }
}
