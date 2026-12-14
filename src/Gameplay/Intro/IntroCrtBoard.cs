using System;
using Godot;

namespace DarkSpace.Gameplay.Intro;

/// <summary>
/// Содержимое CRT-табло рейсов для <see cref="SubViewport"/>: рисуется кодом в текстуру 320×180,
/// которая натягивается на 3D-экран подвесного табло в зале станции.
/// </summary>
/// <remarks>
/// Стиль — зелёный фосфорный CRT с янтарными заголовками, скан-линиями и бегущей строкой-шуткой
/// на тему «Вселенского Православия». Данные (<see cref="Configure"/>) детерминированно задаёт
/// <see cref="StationIntroView"/> из мирового сида.
/// </remarks>
public partial class IntroCrtBoard : Control
{
    private const float BoardWidth = 320.0f;
    private const float BoardHeight = 180.0f;
    private const float LineHeight = 25.0f;
    private const float TextX = 14.0f;
    private const float JokePeriod = 2.2f;

    private static readonly Color Phosphor = new(0.49f, 0.99f, 0.0f);
    private static readonly Color PhosphorSoft = new(0.42f, 0.95f, 0.52f);
    private static readonly Color Amber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color Cyan = new(0.74f, 0.99f, 1.0f);

    private string _registry = "7K2";
    private string _targetLine = "ЦЕЛЬ  ПУСТЫННАЯ X-47";
    private string[] _jokes = { "КАЛИБРОВКА ДУШИ: 10:00" };
    private float _time;

    /// <summary>Задаёт тексты табло (вызывается при старте интро).</summary>
    /// <param name="registry">Код борта, например «7K2».</param>
    /// <param name="targetLine">Строка цели, например «ЦЕЛЬ  ПУСТЫННАЯ X-47».</param>
    /// <param name="jokes">Список коротких шуток для бегущей строки.</param>
    public void Configure(string registry, string targetLine, string[] jokes)
    {
        _registry = string.IsNullOrEmpty(registry) ? "000" : registry;
        _targetLine = string.IsNullOrEmpty(targetLine) ? "ЦЕЛЬ  НЕИЗВЕСТНА" : targetLine;
        if (jokes is { Length: > 0 })
        {
            _jokes = jokes;
        }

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
            float y = 25.0f;
            DrawString(font, new Vector2(TextX, y), "ТАБЛО РЕЙСОВ · СМЕНА", HorizontalAlignment.Left, -1.0f, 15, Amber);

            y += LineHeight;
            string flight = $"РЕЙС  СМЕНА-{_registry}";
            DrawString(font, new Vector2(TextX, y), flight, HorizontalAlignment.Left, -1.0f, 15, Phosphor);
            if (Mathf.Sin(_time * 7.0f) > -0.2f)
            {
                float fw = font.GetStringSize(flight, HorizontalAlignment.Left, -1.0f, 15).X;
                DrawRect(new Rect2(TextX + fw + 4.0f, y - 12.0f, 8.0f, 12.0f), Phosphor);
            }

            y += LineHeight;
            DrawString(font, new Vector2(TextX, y), _targetLine, HorizontalAlignment.Left, -1.0f, 15, Cyan);

            y += LineHeight;
            DrawString(font, new Vector2(TextX, y), "ШЛЮЗ  3 · ПОСАДКА", HorizontalAlignment.Left, -1.0f, 15, Phosphor);

            y += LineHeight;
            DrawString(font, new Vector2(TextX, y), "СТАТУС  ПО РАСПИСАНИЮ", HorizontalAlignment.Left, -1.0f, 15, Amber);
            if (Mathf.Sin(_time * 4.0f) > 0.0f)
            {
                float sw = font.GetStringSize("СТАТУС  ПО РАСПИСАНИЮ", HorizontalAlignment.Left, -1.0f, 15).X;
                DrawRect(new Rect2(TextX + sw + 6.0f, y - 11.0f, 7.0f, 7.0f), Amber);
            }

            // Бегущая строка-шутка: печатается по буквам, затем сменяется.
            y += LineHeight;
            int jokeIndex = ((int)(_time / JokePeriod)) % _jokes.Length;
            float jokeLocal = _time - (((int)(_time / JokePeriod)) * JokePeriod);
            string joke = "> " + _jokes[jokeIndex];
            int chars = Mathf.Clamp((int)(jokeLocal * 46.0f) + 2, 0, joke.Length);
            string shown = joke[..chars];
            DrawString(font, new Vector2(TextX, y), shown, HorizontalAlignment.Left, -1.0f, 15, PhosphorSoft);
            if (chars < joke.Length && Mathf.Sin(_time * 20.0f) > 0.0f)
            {
                float tw = font.GetStringSize(shown, HorizontalAlignment.Left, -1.0f, 15).X;
                DrawRect(new Rect2(TextX + tw + 3.0f, y - 12.0f, 7.0f, 11.0f), PhosphorSoft);
            }
        }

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
        DrawRect(new Rect2(BoardWidth - 20.0f, 9.0f, 8.0f, 8.0f), new Color(1.0f, 0.30f, 0.28f, rec));
    }
}
