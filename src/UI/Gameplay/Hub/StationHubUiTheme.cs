using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Палитра и хелперы PS1-стиля для панелей станционного хаба (диалог, доска контрактов, HUD).
/// </summary>
/// <remarks>
/// Цвета и форматирование совпадают с полётными панелями M0 (<see cref="RunUiFormat"/>), чтобы хаб
/// выглядел частью той же игры; специфичные для хаба оттенки (фиолетовый, оранжевый, фон карточек)
/// заданы здесь. Внешние текстуры/шрифты не используются — только <see cref="ThemeDB.FallbackFont"/>.
/// </remarks>
internal static class StationHubUiTheme
{
    /// <summary>Неоново-зелёный акцент (успех, выбранные элементы).</summary>
    public static readonly Color Green = RunUiFormat.Green;

    /// <summary>Неоново-голубой акцент (информация, рамки).</summary>
    public static readonly Color Cyan = RunUiFormat.Cyan;

    /// <summary>Основной цвет текста.</summary>
    public static readonly Color TextMain = RunUiFormat.TextMain;

    /// <summary>Приглушённый цвет текста.</summary>
    public static readonly Color TextDim = RunUiFormat.TextDim;

    /// <summary>Предупреждение (жёлтый).</summary>
    public static readonly Color Yellow = RunUiFormat.Yellow;

    /// <summary>Опасность/провал (красный).</summary>
    public static readonly Color Red = RunUiFormat.Red;

    /// <summary>Тёмный фон модальных панелей.</summary>
    public static readonly Color PanelBg = RunUiFormat.PanelBg;

    /// <summary>Полупрозрачный тёмный фон плашек HUD.</summary>
    public static readonly Color HudBg = RunUiFormat.HudBg;

    /// <summary>Затемнение фона под модальными панелями хаба.</summary>
    public static readonly Color Backdrop = new(0.0f, 0.0f, 0.0f, 0.64f);

    /// <summary>Подсветка выбранной карточки/строки.</summary>
    public static readonly Color Highlight = RunUiFormat.Highlight;

    /// <summary>Приглушённая рамка панелей.</summary>
    public static readonly Color DimBorder = RunUiFormat.DimBorder;

    /// <summary>Фон невыбранной карточки контракта.</summary>
    public static readonly Color CardBg = new(0.025f, 0.035f, 0.055f, 0.88f);

    /// <summary>Фон невыбранной строки выбора в диалоге.</summary>
    public static readonly Color ChoiceBg = new(0.02f, 0.03f, 0.05f, 0.84f);

    /// <summary>Фон блока брифинга/активного контракта.</summary>
    public static readonly Color InsetBg = new(0.02f, 0.03f, 0.05f, 0.9f);

    /// <summary>Фон блока «принято к оформлению» (зелёный оттенок).</summary>
    public static readonly Color AcceptedBg = new(0.06f, 0.1f, 0.075f, 0.92f);

    /// <summary>Фон блока активного контракта (жёлтый оттенок).</summary>
    public static readonly Color ActiveBg = new(0.06f, 0.1f, 0.075f, 0.92f);

    /// <summary>Фиолетовый акцент (монах, «Вселенское Православие»).</summary>
    public static readonly Color Violet = new(0.70f, 0.53f, 1.0f);

    /// <summary>Оранжевый акцент (бар, пассажир).</summary>
    public static readonly Color Orange = new(1.0f, 0.60f, 0.24f);

    /// <summary>Переводит 0xRRGGBB в цвет Godot.</summary>
    public static Color ToColor(uint rgb)
    {
        float r = ((rgb >> 16) & 0xFF) / 255f;
        float g = ((rgb >> 8) & 0xFF) / 255f;
        float b = (rgb & 0xFF) / 255f;
        return new Color(r, g, b);
    }

    /// <summary>Возвращает тот же цвет с заданной прозрачностью.</summary>
    public static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    /// <summary>Затемняет цвет умножением каналов RGB (прозрачность сохраняется).</summary>
    public static Color Darken(Color color, float factor)
        => new(color.R * factor, color.G * factor, color.B * factor, color.A);

    /// <summary>Обрезает однострочный текст с многоточием, если он не помещается в ширину.</summary>
    public static string FitSingleLine(Font font, string text, float maxWidth, int fontSize)
        => RunUiFormat.FitSingleLine(font, text, maxWidth, fontSize);

    /// <summary>Ограничивает многострочный текст числом строк (с многоточием в конце).</summary>
    public static string FitMultiline(Font font, string text, float width, int fontSize, int maxLines, out int lineCount)
        => RunUiFormat.FitMultiline(font, text, width, fontSize, maxLines, out lineCount);

    /// <summary>Целое число без разделителей групп (инвариантная культура).</summary>
    public static string Integer(double value) => RunUiFormat.Integer(value);

    /// <summary>Время в мм:сс (округление вверх).</summary>
    public static string Time(double seconds) => RunUiFormat.Time(seconds);

    /// <summary>Подпись срока предложения: «срок 04:26 (≈5 мин)».</summary>
    public static string DeadlineLabel(double deadlineSeconds) => RunUiFormat.DeadlineLabel(deadlineSeconds);

    /// <summary>Длительность словами: «5 мин» или «45 с».</summary>
    public static string DeadlineSpan(double seconds) => RunUiFormat.DeadlineSpan(seconds);

    /// <summary>Число с одним знаком после точки (топливо, прогресс).</summary>
    public static string Decimal1(double value) => RunUiFormat.Decimal1(value);

    /// <summary>Русский заголовок типа контракта.</summary>
    public static string TypeTitle(MissionType type) => RunUiFormat.TypeTitle(type);

    /// <summary>Короткое описание статуса активного контракта.</summary>
    public static string StatusLabel(MissionStatus status) => RunUiFormat.StatusLabel(status);

    /// <summary>Название товара по id из каталога ядра.</summary>
    public static string CommodityName(int commodityId) => RunUiFormat.CommodityName(commodityId);

    /// <summary>Русское имя фракции для брифинга контракта.</summary>
    public static string FactionName(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => "Империя Зари",
        FactionType.VoidSyndicate => "Синдикат Пустоты",
        FactionType.OrderOfKeepers => "Орден Хранителей",
        FactionType.FreeClans => "Свободные Кланы",
        _ => faction.ToString(),
    };

    /// <summary>Русская фраза типа планеты для карточек («пустынная планета», «газовый гигант»).</summary>
    public static string PlanetTypePhrase(PlanetType type) => StationNpcCatalog.PlanetTypePhrase(type);

    /// <summary>
    /// Короткий заголовок контракта без повторного префикса типа: «Доставка: «Текстиль» → X»
    /// превращается в ««Текстиль» → X», чтобы строка «ДОСТАВКА · …» не дублировала тип.
    /// </summary>
    public static string OfferShortTitle(MissionOffer offer)
    {
        string title = offer.Title ?? string.Empty;
        string prefix = offer.Type switch
        {
            MissionType.Delivery => "Доставка:",
            MissionType.Survey => "Разведка:",
            MissionType.Supply => "Снабжение:",
            _ => string.Empty,
        };
        if (prefix.Length > 0 && title.StartsWith(prefix, StringComparison.Ordinal))
        {
            string stripped = title[prefix.Length..].TrimStart();
            if (stripped.Length > 0)
            {
                return stripped;
            }
        }

        return title;
    }

    /// <summary>Цвет строки выбора для действия (подсветка смысловых действий).</summary>
    public static Color ActionColor(StationNpcAction action) => action switch
    {
        StationNpcAction.Close => TextDim,
        StationNpcAction.OpenMissionBoard => Green,
        StationNpcAction.MonkBlessing => Violet,
        StationNpcAction.BarOrder => Orange,
        _ => TextMain,
    };
}
