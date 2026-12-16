using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.ShipInterior;

/// <summary>Хелперы для сборки многострочного текста панелей интерьера (для консольных/тестовых проверок).</summary>
public static class ShipInteriorPanelFormatter
{
    /// <summary>Склеивает заголовок и строки панели в многострочный текст.</summary>
    /// <param name="panel">Панель.</param>
    public static string ToText(ShipInteriorPanel panel)
    {
        var builder = new StringBuilder();
        builder.Append(panel.Title);
        for (int i = 0; i < panel.Lines.Count; i++)
        {
            builder.Append('\n');
            builder.Append(panel.Lines[i]);
        }

        return builder.ToString();
    }

    /// <summary>Возвращает видимый срез строк панели с учётом прокрутки модели.</summary>
    /// <param name="model">Модель прогулки с открытой панелью.</param>
    public static IReadOnlyList<string> VisibleLines(ShipInteriorModel model)
    {
        if (!model.PanelOpen || model.Panel is null)
        {
            return System.Array.Empty<string>();
        }

        int start = model.PanelScroll;
        int count = model.VisibleLineCount;
        var result = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            result.Add(model.Panel.Lines[start + i]);
        }

        return result;
    }
}
