namespace DarkSpace.Core.Surface;

/// <summary>Детерминированная интерактивная точка на локальном участке поверхности.</summary>
/// <param name="Id">Стабильный идентификатор точки (например, <c>crystal-0</c>).</param>
/// <param name="Kind">Тип точки.</param>
/// <param name="X">Локальная координата X, метры (площадка в начале координат).</param>
/// <param name="Z">Локальная координата Z, метры.</param>
/// <param name="HeightMeters">Высота рельефа в точке, метры (от уровня площадки).</param>
/// <param name="CollisionRadius">Радиус коллайдера препятствия, метры (0 — без коллизии).</param>
/// <param name="InteractRadius">Радиус взаимодействия вокруг точки, метры.</param>
/// <param name="Title">Короткое название для HUD.</param>
/// <param name="Prompt">Подсказка действия без клавиши (например, «осмотреть кристаллы»).</param>
/// <param name="Message">Текст результата взаимодействия.</param>
/// <param name="Collectible">Исчезает ли точка после взаимодействия (собранный образец).</param>
public readonly record struct SurfacePointOfInterest(
    string Id,
    SurfacePoiKind Kind,
    double X,
    double Z,
    double HeightMeters,
    double CollisionRadius,
    double InteractRadius,
    string Title,
    string Prompt,
    string Message,
    bool Collectible);
