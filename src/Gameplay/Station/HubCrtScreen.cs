using System;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Содержимое процедурного CRT-экрана станции для <see cref="SubViewport"/> 320×180: табло рейсов,
/// доска контрактов, меню буфета или терминал заправки.
/// </summary>
/// <remarks>
/// Рисуется кодом в текстуру, которая натягивается на 3D-экран в зале/комнатах. Стиль — фосфорный CRT
/// с скан-линиями, бликами стекла и мигающим индикатором записи; данные задаются детерминированно из
/// мирового сида через <c>Configure*</c>-методы. Внешних текстур нет.
/// </remarks>
public partial class HubCrtScreen : Control
{
    /// <summary>Режим отображения экрана.</summary>
    public enum ScreenMode
    {
        /// <summary>Табло рейсов в зале ожидания.</summary>
        Departure,

        /// <summary>Доска контрактов в канцелярии.</summary>
        Contracts,

        /// <summary>Меню буфета.</summary>
        BarMenu,

        /// <summary>Терминал заправки и снаряжения.</summary>
        Kiosk,
    }

    private const float BoardWidth = 320.0f;
    private const float BoardHeight = 180.0f;
    private const float TextX = 14.0f;
    private const float JokePeriod = 2.2f;

    private static readonly Color Phosphor = new(0.49f, 0.99f, 0.0f);
    private static readonly Color PhosphorSoft = new(0.42f, 0.95f, 0.52f);
    private static readonly Color Amber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color Cyan = new(0.74f, 0.99f, 1.0f);
    private static readonly Color Red = new(1.0f, 0.30f, 0.28f);

    private ScreenMode _mode = ScreenMode.Departure;
    private string _registry = "000";
    private string _targetLine = "ЦЕЛЬ  НЕИЗВЕСТНА";
    private string[] _jokes = { "КАЛИБРОВКА ДУШИ: 10:00" };
    private string[] _rows = Array.Empty<string>();
    private string _footer = string.Empty;
    private float _time;

    /// <summary>Задаёт текст табло рейсов (режим <see cref="ScreenMode.Departure"/>).</summary>
    /// <param name="registry">Код борта, например «7K2».</param>
    /// <param name="targetLine">Строка цели, например «ЦЕЛЬ  ПУСТЫННАЯ X-47».</param>
    /// <param name="jokes">Короткие шутки для бегущей строки.</param>
    public void ConfigureDeparture(string registry, string targetLine, string[] jokes)
    {
        _mode = ScreenMode.Departure;
        _registry = string.IsNullOrEmpty(registry) ? "000" : registry;
        _targetLine = string.IsNullOrEmpty(targetLine) ? "ЦЕЛЬ  НЕИЗВЕСТНА" : targetLine;
        if (jokes is { Length: > 0 })
        {
            _jokes = jokes;
        }

        _time = 0.0f;
        QueueRedraw();
    }

    /// <summary>Задаёт строки доски контрактов (режим <see cref="ScreenMode.Contracts"/>).</summary>
    /// <param name="rows">До трёх строк вида «1 ДОСТАВКА  РУДА → X-47   520 кр.».</param>
    public void ConfigureContracts(string[] rows)
    {
        _mode = ScreenMode.Contracts;
        _rows = rows is { Length: > 0 } ? rows : new[] { "1 ДОСТАВКА  520 кр.", "2 РАЗВЕДКА  480 кр.", "3 СНАБЖЕНИЕ  700 кр." };
        _footer = "ВЗЯЛ КОНТРАКТ — ВЫПОЛНИ. ИЛИ НЕТ. НО ЛУЧШЕ ВЫПОЛНИ.";
        _time = 0.0f;
        QueueRedraw();
    }

    /// <summary>Задаёт меню буфета (режим <see cref="ScreenMode.BarMenu"/>).</summary>
    /// <param name="items">Позиции меню с ценами.</param>
    /// <param name="footer">Нижняя строка-шутка.</param>
    public void ConfigureMenu(string[] items, string footer)
    {
        _mode = ScreenMode.BarMenu;
        _rows = items is { Length: > 0 } ? items : new[] { "ЧАЙ «ТИХАЯ ПРИСТАНЬ» — 6 кр." };
        _footer = footer;
        _time = 0.0f;
        QueueRedraw();
    }

    /// <summary>Задаёт терминал заправки/снаряжения (режим <see cref="ScreenMode.Kiosk"/>).</summary>
    /// <param name="rows">Строки состояния терминала.</param>
    /// <param name="notes">Короткие примечания для бегущей строки.</param>
    public void ConfigureKiosk(string[] rows, string[] notes)
    {
        _mode = ScreenMode.Kiosk;
        _rows = rows is { Length: > 0 } ? rows : new[] { "ТОПЛИВО: 87%", "РЕМОНТ: 100%" };
        _jokes = notes is { Length: > 0 } ? notes : new[] { "СКИДКА ДЛЯ ЭКИПАЖА: ДА ХРАНИТ ВАС АРХИТЕКТОР" };
        _footer = string.Empty;
        _time = 0.0f;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;

        // Корпус экрана и лёгкая «фосфорная» подсветка в центре.
        DrawRect(new Rect2(0.0f, 0.0f, BoardWidth, BoardHeight), new Color(0.012f, 0.036f, 0.030f));
        DrawRect(new Rect2(0.0f, 22.0f, BoardWidth, 138.0f), new Color(0.018f, 0.055f, 0.042f));
        DrawRect(new Rect2(0.0f, 0.0f, BoardWidth, 4.0f), new Color(0.10f, 0.26f, 0.16f));
        DrawRect(new Rect2(0.0f, BoardHeight - 4.0f, BoardWidth, 4.0f), new Color(0.05f, 0.14f, 0.10f));

        if (font != null)
        {
            switch (_mode)
            {
                case ScreenMode.Departure:
                    DrawDeparture(font);
                    break;
                case ScreenMode.Contracts:
                    DrawContracts(font);
                    break;
                case ScreenMode.BarMenu:
                    DrawBarMenu(font);
                    break;
                case ScreenMode.Kiosk:
                    DrawKiosk(font);
                    break;
            }
        }

        DrawCrtOverlay();
    }

    private void DrawDeparture(Font font)
    {
        const float lineHeight = 25.0f;
        float y = 25.0f;
        DrawString(font, new Vector2(TextX, y), "ТАБЛО РЕЙСОВ · СМЕНА", HorizontalAlignment.Left, -1.0f, 15, Amber);

        y += lineHeight;
        string flight = $"РЕЙС  СМЕНА-{_registry}";
        DrawString(font, new Vector2(TextX, y), flight, HorizontalAlignment.Left, -1.0f, 15, Phosphor);
        if (Mathf.Sin(_time * 7.0f) > -0.2f)
        {
            float fw = font.GetStringSize(flight, HorizontalAlignment.Left, -1.0f, 15).X;
            DrawRect(new Rect2(TextX + fw + 4.0f, y - 12.0f, 8.0f, 12.0f), Phosphor);
        }

        y += lineHeight;
        DrawString(font, new Vector2(TextX, y), _targetLine, HorizontalAlignment.Left, -1.0f, 15, Cyan);

        y += lineHeight;
        DrawString(font, new Vector2(TextX, y), "ШЛЮЗ  3 · ПОСАДКА", HorizontalAlignment.Left, -1.0f, 15, Phosphor);

        y += lineHeight;
        DrawString(font, new Vector2(TextX, y), "СТАТУС  ПО РАСПИСАНИЮ", HorizontalAlignment.Left, -1.0f, 15, Amber);
        if (Mathf.Sin(_time * 4.0f) > 0.0f)
        {
            float sw = font.GetStringSize("СТАТУС  ПО РАСПИСАНИЮ", HorizontalAlignment.Left, -1.0f, 15).X;
            DrawRect(new Rect2(TextX + sw + 6.0f, y - 11.0f, 7.0f, 7.0f), Amber);
        }

        y += lineHeight;
        DrawTypedFooter(font, y, 15, PhosphorSoft);
    }

    private void DrawContracts(Font font)
    {
        DrawHeader(font, "ДОСКА КОНТРАКТОВ · СМЕНА", "L-3");
        DrawString(font, new Vector2(TextX, 42.0f), "АКТУАЛЬНЫЕ ЗАЯВКИ:", HorizontalAlignment.Left, -1.0f, 11, Amber);

        int active = ((int)(_time / 1.9f)) % Math.Max(1, _rows.Length);
        for (int i = 0; i < _rows.Length && i < 3; i++)
        {
            float y = 64.0f + (i * 26.0f);
            bool sel = i == active;
            Color col = sel ? Cyan : PhosphorSoft;
            if (sel)
            {
                DrawRect(new Rect2(8.0f, y - 15.0f, 304.0f, 21.0f), new Color(0.10f, 0.28f, 0.22f, 0.65f));
                DrawString(font, new Vector2(10.0f, y), ">", HorizontalAlignment.Left, -1.0f, 13, Phosphor);
            }

            DrawString(font, new Vector2(20.0f, y), _rows[i], HorizontalAlignment.Left, -1.0f, 13, col);
        }

        DrawTypedFooter(font, 152.0f, 12, Phosphor);
    }

    private void DrawBarMenu(Font font)
    {
        DrawHeader(font, "МЕНЮ · БУФЕТ «УСТАЛЫЙ ШТУРМАН»", "ГОР.");
        for (int i = 0; i < _rows.Length && i < 6; i++)
        {
            float y = 52.0f + (i * 19.0f);
            Color col = (i & 1) == 0 ? Phosphor : Amber;
            DrawString(font, new Vector2(TextX, y), _rows[i], HorizontalAlignment.Left, -1.0f, 12, col);
        }

        if (!string.IsNullOrEmpty(_footer))
        {
            DrawString(font, new Vector2(TextX, 166.0f), _footer, HorizontalAlignment.Left, -1.0f, 11, Cyan);
        }
    }

    private void DrawKiosk(Font font)
    {
        DrawHeader(font, "ТЕРМИНАЛ ЗАПРАВКИ · СНАРЯЖЕНИЕ", "A-1");
        for (int i = 0; i < _rows.Length && i < 3; i++)
        {
            float y = 62.0f + (i * 28.0f);
            Color col = i == 0 ? Cyan : (i == 1 ? Phosphor : Amber);
            DrawString(font, new Vector2(TextX, y), _rows[i], HorizontalAlignment.Left, -1.0f, 14, col);
        }

        DrawTypedFooter(font, 154.0f, 12, PhosphorSoft);
    }

    private void DrawHeader(Font font, string title, string tag)
    {
        DrawString(font, new Vector2(TextX, 25.0f), title, HorizontalAlignment.Left, -1.0f, 13, Amber);
        float tw = font.GetStringSize(title, HorizontalAlignment.Left, -1.0f, 13).X;
        // Если заголовок длинный, тег не рисуем, чтобы не налезал на индикатор записи.
        if (tw < 250.0f)
        {
            DrawString(font, new Vector2(TextX + tw + 8.0f, 25.0f), tag, HorizontalAlignment.Left, -1.0f, 11, PhosphorSoft);
        }

        DrawRect(new Rect2(TextX, 31.0f, 292.0f, 1.0f), new Color(0.49f, 0.99f, 0.0f, 0.35f));
    }

    private void DrawTypedFooter(Font font, float baseline, int fontSize, Color color)
    {
        if (_jokes.Length == 0)
        {
            return;
        }

        int jokeIndex = ((int)(_time / JokePeriod)) % _jokes.Length;
        float jokeLocal = _time - (((int)(_time / JokePeriod)) * JokePeriod);
        string joke = "> " + _jokes[jokeIndex];
        int chars = Mathf.Clamp((int)(jokeLocal * 46.0f) + 2, 0, joke.Length);
        string shown = joke[..chars];
        DrawString(font, new Vector2(TextX, baseline), shown, HorizontalAlignment.Left, -1.0f, fontSize, color);
        if (chars < joke.Length && Mathf.Sin(_time * 20.0f) > 0.0f)
        {
            float tw = font.GetStringSize(shown, HorizontalAlignment.Left, -1.0f, fontSize).X;
            DrawRect(new Rect2(TextX + tw + 3.0f, baseline - 11.0f, 7.0f, 11.0f), color);
        }
    }

    private void DrawCrtOverlay()
    {
        // Скан-линии CRT.
        for (float sy = 0.0f; sy < BoardHeight; sy += 3.0f)
        {
            DrawRect(new Rect2(0.0f, sy, BoardWidth, 1.0f), new Color(0.0f, 0.0f, 0.0f, 0.17f));
        }

        // Блики стекла.
        DrawColoredPolygon(
            new[]
            {
                new Vector2(4.0f, 0.0f), new Vector2(44.0f, 0.0f), new Vector2(12.0f, 62.0f),
                new Vector2(0.0f, 62.0f), new Vector2(0.0f, 26.0f),
            },
            new Color(1.0f, 1.0f, 1.0f, 0.05f));
        DrawColoredPolygon(
            new[]
            {
                new Vector2(54.0f, 0.0f), new Vector2(64.0f, 0.0f), new Vector2(34.0f, 62.0f),
                new Vector2(24.0f, 62.0f),
            },
            new Color(1.0f, 1.0f, 1.0f, 0.03f));

        // Красный огонёк записи.
        float rec = Mathf.Sin(_time * 3.2f) > 0.0f ? 1.0f : 0.3f;
        DrawRect(new Rect2(BoardWidth - 20.0f, 9.0f, 8.0f, 8.0f), new Color(Red.R, Red.G, Red.B, rec));
    }
}
