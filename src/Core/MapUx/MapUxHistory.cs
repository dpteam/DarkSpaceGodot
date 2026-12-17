using System;
using System.Collections.Generic;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MapUx;

/// <summary>Снимок состояния просмотра карты для истории переходов «назад/вперёд».</summary>
/// <param name="Level">Уровень LOD.</param>
/// <param name="VisibleRadiusLy">Видимый радиус, св. лет.</param>
/// <param name="PanXPixels">Панорама по X, пиксели.</param>
/// <param name="PanYPixels">Панорама по Y, пиксели.</param>
/// <param name="FocusId">Фокусный узел.</param>
/// <param name="SelectedId">Выбранный узел или <see langword="null"/>.</param>
public readonly record struct MapUxViewState(
    UniverseMapLevel Level,
    double VisibleRadiusLy,
    double PanXPixels,
    double PanYPixels,
    string? FocusId,
    string? SelectedId);

/// <summary>
/// Детерминированная история просмотра карты: запись состояний, шаг назад/вперёд,
/// обрезка будущего при новом переходе и ограничение глубины.
/// </summary>
public sealed class MapUxHistory
{
    /// <summary>Максимальная глубина истории.</summary>
    public const int MaxEntries = 32;

    private readonly List<MapUxViewState> _entries = new();
    private int _index = -1;

    /// <summary>Текущее число записей в истории.</summary>
    public int Count => _entries.Count;

    /// <summary>Индекс текущей записи (−1, если история пуста).</summary>
    public int Index => _index;

    /// <summary>Можно ли шагнуть назад.</summary>
    public bool CanGoBack => _index > 0;

    /// <summary>Можно ли шагнуть вперёд.</summary>
    public bool CanGoForward => _index >= 0 && _index < _entries.Count - 1;

    /// <summary>Текущая запись или <see langword="null"/>.</summary>
    public MapUxViewState? Current => _index >= 0 && _index < _entries.Count ? _entries[_index] : null;

    /// <summary>
    /// Записывает состояние, если оно отличается от текущего; обрезает ветку «вперёд»
    /// и при переполнении удаляет самую старую запись.
    /// </summary>
    /// <param name="state">Новое состояние просмотра.</param>
    /// <returns><see langword="true"/>, если история изменилась.</returns>
    public bool Record(MapUxViewState state)
    {
        if (_index >= 0 && _index < _entries.Count && Same(_entries[_index], state))
        {
            return false;
        }

        if (_index < _entries.Count - 1)
        {
            _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        }

        _entries.Add(state);
        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(0);
        }

        _index = _entries.Count - 1;
        return true;
    }

    /// <summary>Шагает на предыдущее состояние.</summary>
    /// <param name="state">Состояние, на которое перешли.</param>
    /// <returns><see langword="true"/>, если шаг выполнен.</returns>
    public bool Back(out MapUxViewState state)
    {
        if (!CanGoBack)
        {
            state = default;
            return false;
        }

        _index--;
        state = _entries[_index];
        return true;
    }

    /// <summary>Шагает на следующее состояние (после шага назад).</summary>
    /// <param name="state">Состояние, на которое перешли.</param>
    /// <returns><see langword="true"/>, если шаг выполнен.</returns>
    public bool Forward(out MapUxViewState state)
    {
        if (!CanGoForward)
        {
            state = default;
            return false;
        }

        _index++;
        state = _entries[_index];
        return true;
    }

    /// <summary>Очищает историю.</summary>
    public void Reset()
    {
        _entries.Clear();
        _index = -1;
    }

    /// <summary>Копия записей истории в порядке добавления (для отладки и тестов).</summary>
    /// <returns>Список состояний.</returns>
    public IReadOnlyList<MapUxViewState> Snapshot() => _entries.ToArray();

    private static bool Same(in MapUxViewState a, in MapUxViewState b)
        => a.Level == b.Level
           && string.Equals(a.FocusId, b.FocusId, StringComparison.Ordinal)
           && string.Equals(a.SelectedId, b.SelectedId, StringComparison.Ordinal)
           && Math.Abs(a.VisibleRadiusLy - b.VisibleRadiusLy) <= 1e-9
           && Math.Abs(a.PanXPixels - b.PanXPixels) <= 1e-6
           && Math.Abs(a.PanYPixels - b.PanYPixels) <= 1e-6;
}

/// <summary>
/// Детерминированная туманность/звёздное поле для фона карты (только визуальный слой,
/// генерируется по сиду без движка и системного генератора случайных чисел).
/// </summary>
public static class MapUxBackdrop
{
    private const int MaxStars = 512;
    private const int MaxBlobs = 12;

    /// <summary>Звезда фона карты в нормированных координатах [0; 1].</summary>
    /// <param name="X">Координата X в [0; 1].</param>
    /// <param name="Y">Координата Y в [0; 1].</param>
    /// <param name="Size">Размер точки, пиксели (0.6–2.2).</param>
    /// <param name="Brightness">Яркость в [0; 1].</param>
    /// <param name="DepthLayer">Слой параллакса 0–2 (дальше — меньше сдвиг).</param>
    public readonly record struct MapUxBackdropStar(double X, double Y, double Size, double Brightness, int DepthLayer);

    /// <summary>Цветное пятно туманности в нормированных координатах [0; 1].</summary>
    /// <param name="X">Координата X в [0; 1].</param>
    /// <param name="Y">Координата Y в [0; 1].</param>
    /// <param name="Radius">Радиус в долях стороны карты (0.12–0.38).</param>
    /// <param name="Hue">Условный оттенок 0–3 (бирюза, синий, фиолетовый, зелёный).</param>
    /// <param name="Alpha">Базовая прозрачность (0.03–0.08).</param>
    public readonly record struct MapUxBackdropBlob(double X, double Y, double Radius, int Hue, double Alpha);

    /// <summary>Звёздное поле и туманности карты.</summary>
    /// <param name="Stars">Звёзды фона.</param>
    /// <param name="Blobs">Пятна туманности.</param>
    public sealed record MapUxBackdropField(
        IReadOnlyList<MapUxBackdropStar> Stars,
        IReadOnlyList<MapUxBackdropBlob> Blobs);

    /// <summary>Генерирует детерминированное звёздное поле по мировому сиду.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="starCount">Число звёзд (0…512).</param>
    /// <param name="blobCount">Число пятен туманности (0…12).</param>
    /// <returns>Звёзды и пятна в нормированных координатах.</returns>
    public static MapUxBackdropField Generate(ulong worldSeed, int starCount = 140, int blobCount = 5)
    {
        var random = new DeterministicRandom(SeedHelper.Combine(worldSeed, "map-ux-backdrop"));
        int stars = Math.Clamp(starCount, 0, MaxStars);
        int blobs = Math.Clamp(blobCount, 0, MaxBlobs);
        var starList = new List<MapUxBackdropStar>(stars);
        for (int i = 0; i < stars; i++)
        {
            double x = random.NextDouble();
            double y = random.NextDouble();
            double size = 0.6 + (random.NextDouble() * 1.6);
            double brightness = 0.25 + (random.NextDouble() * 0.75);
            int layer = random.NextInt(0, 3);
            starList.Add(new MapUxBackdropStar(x, y, size, brightness, layer));
        }

        var blobList = new List<MapUxBackdropBlob>(blobs);
        for (int i = 0; i < blobs; i++)
        {
            double x = 0.08 + (random.NextDouble() * 0.84);
            double y = 0.08 + (random.NextDouble() * 0.84);
            double radius = 0.12 + (random.NextDouble() * 0.26);
            int hue = random.NextInt(0, 4);
            double alpha = 0.03 + (random.NextDouble() * 0.05);
            blobList.Add(new MapUxBackdropBlob(x, y, radius, hue, alpha));
        }

        return new MapUxBackdropField(starList.ToArray(), blobList.ToArray());
    }
}
