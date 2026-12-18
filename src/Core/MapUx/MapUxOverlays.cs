namespace DarkSpace.Core.MapUx;

/// <summary>Верхний слой карты мироздания: карта и взаимоисключающие режимы поверх неё.</summary>
public enum MapUxOverlay
{
    /// <summary>Сама карта (слоёв поверх нет).</summary>
    Map = 0,

    /// <summary>Ввод строки поиска.</summary>
    Search = 1,

    /// <summary>Список слоёв и фильтров.</summary>
    Layers = 2,

    /// <summary>Экран справки и легенды.</summary>
    Help = 3,
}

/// <summary>Результат шага «назад» по слоям карты (Esc/B/кнопка «&lt;»).</summary>
/// <param name="Closed">Слой, который был закрыт (или <see cref="MapUxOverlay.Map"/>).</param>
/// <param name="Now">Слой, который стал верхним после шага.</param>
/// <param name="ClosePanel">Нужно ли закрыть саму панель карты (слоёв больше нет).</param>
public readonly record struct MapUxBackResult(MapUxOverlay Closed, MapUxOverlay Now, bool ClosePanel);

/// <summary>
/// Детерминированный стек слоёв панели карты мироздания: поиск/слои/справка → карта → закрытие.
/// </summary>
/// <remarks>
/// <para>
/// Один источник истины для Esc и кнопки «назад»: закрывается ровно один слой за нажатие, поэтому
/// серия открытий/закрытий не оставляет «залипших» режимов, а ввод панели всегда возвращается к карте.
/// </para>
/// <para>
/// Модель чистая (без движка) и детерминированная: тестируется без запуска движка.
/// </para>
/// </remarks>
public sealed class MapUxOverlayStack
{
    /// <summary>Текущий верхний слой (по умолчанию — карта).</summary>
    public MapUxOverlay Current { get; private set; } = MapUxOverlay.Map;

    /// <summary>Открыт ли ввод строки поиска.</summary>
    public bool SearchOpen => Current == MapUxOverlay.Search;

    /// <summary>Открыт ли список слоёв и фильтров.</summary>
    public bool LayersOpen => Current == MapUxOverlay.Layers;

    /// <summary>Открыт ли экран справки.</summary>
    public bool HelpOpen => Current == MapUxOverlay.Help;

    /// <summary>Нет ли слоёв поверх карты.</summary>
    public bool IsMap => Current == MapUxOverlay.Map;

    /// <summary>
    /// Открывает слой поверх карты. Режимы взаимоисключающие: предыдущий слой заменяется.
    /// </summary>
    /// <param name="overlay">Слой для открытия; <see cref="MapUxOverlay.Map"/> закрывает слои.</param>
    /// <returns><see langword="true"/>, если верхний слой изменился.</returns>
    public bool Open(MapUxOverlay overlay)
    {
        if (Current == overlay)
        {
            return false;
        }

        Current = overlay;
        return true;
    }

    /// <summary>Закрывает верхний слой (возврат к карте).</summary>
    /// <returns><see langword="true"/>, если какой-то слой был закрыт.</returns>
    public bool Close()
    {
        if (Current == MapUxOverlay.Map)
        {
            return false;
        }

        Current = MapUxOverlay.Map;
        return true;
    }

    /// <summary>
    /// Шаг «назад»: закрывает верхний слой; если слоёв нет — просит закрыть саму панель.
    /// </summary>
    /// <returns>Что было закрыто и нужно ли закрывать панель.</returns>
    public MapUxBackResult Back()
    {
        if (Current == MapUxOverlay.Map)
        {
            return new MapUxBackResult(MapUxOverlay.Map, MapUxOverlay.Map, ClosePanel: true);
        }

        MapUxOverlay closed = Current;
        Current = MapUxOverlay.Map;
        return new MapUxBackResult(closed, MapUxOverlay.Map, ClosePanel: false);
    }

    /// <summary>Сбрасывает слои к карте (открытие/закрытие панели).</summary>
    public void Reset()
    {
        Current = MapUxOverlay.Map;
    }
}