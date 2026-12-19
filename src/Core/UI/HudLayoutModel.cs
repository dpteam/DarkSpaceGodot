using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>
/// Прямоугольник в логической сетке HUD 640×480 (без зависимости от Godot).
/// </summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина (неотрицательная).</param>
/// <param name="Height">Высота (неотрицательная).</param>
public readonly record struct HudRect(float X, float Y, float Width, float Height)
{
    /// <summary>Левый край прямоугольника.</summary>
    public float Left => X;

    /// <summary>Верхний край прямоугольника.</summary>
    public float Top => Y;

    /// <summary>Правый край прямоугольника.</summary>
    public float Right => X + Width;

    /// <summary>Нижний край прямоугольника.</summary>
    public float Bottom => Y + Height;

    /// <summary>Пустой ли прямоугольник (нулевая или отрицательная ширина/высота).</summary>
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    /// <summary>Центр прямоугольника по X.</summary>
    public float CenterX => X + (Width * 0.5f);

    /// <summary>Центр прямоугольника по Y.</summary>
    public float CenterY => Y + (Height * 0.5f);

    /// <summary>Лежит ли точка внутри прямоугольника (включая границы).</summary>
    /// <param name="x">X в логической сетке.</param>
    /// <param name="y">Y в логической сетке.</param>
    /// <returns><see langword="true"/>, если точка внутри.</returns>
    public bool Contains(float x, float y)
        => x >= Left && x <= Right && y >= Top && y <= Bottom;

    /// <summary>Пересекаются ли прямоугольники с ненулевой площадью пересечения.</summary>
    /// <param name="other">Второй прямоугольник.</param>
    /// <returns><see langword="true"/>, если площади пересекаются (касание краями не считается).</returns>
    public bool Intersects(HudRect other)
    {
        if (IsEmpty || other.IsEmpty)
        {
            return false;
        }

        return Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
    }

    /// <summary>Отступ внутрь со всех сторон.</summary>
    /// <param name="horizontal">Отступ слева и справа.</param>
    /// <param name="vertical">Отступ сверху и снизу.</param>
    /// <returns>Вложенный прямоугольник (не меньше нуля).</returns>
    public HudRect Inset(float horizontal, float vertical)
        => new(
            X + horizontal,
            Y + vertical,
            Math.Max(0f, Width - (horizontal * 2f)),
            Math.Max(0f, Height - (vertical * 2f)));

    /// <summary>Прямоугольник с обрезанными до [0, 640]×[0, 480] краями (для логической сетки).</summary>
    /// <returns>Пересечение с логическим кадром.</returns>
    public HudRect ClampToScreen()
    {
        float left = Math.Clamp(X, 0f, HudLayoutZones.DesignWidth);
        float top = Math.Clamp(Y, 0f, HudLayoutZones.DesignHeight);
        float right = Math.Clamp(Right, 0f, HudLayoutZones.DesignWidth);
        float bottom = Math.Clamp(Bottom, 0f, HudLayoutZones.DesignHeight);
        return new HudRect(left, top, Math.Max(0f, right - left), Math.Max(0f, bottom - top));
    }
}

/// <summary>
/// Именованные безопасные зоны HUD в логической сетке 640×480. Зоны одного экранного
/// состояния не пересекаются, поэтому оверлеи, посаженные в свою зону, не перекрывают
/// соседние подписи и панели.
/// </summary>
/// <remarks>
/// <para>
/// Раньше координаты были рассыпаны по константам каждого оверлея: строка навигации
/// (y=58) ложилась на статус/розыск/компас, карточка онбординга (y=150) — на панель систем,
/// тост достижения — на строку цели и трекер, а компактный чат — на строку помощи. Модель
/// собирает раскладку в одном месте и используется и UI-оверлеями, и unit-тестами.
/// </para>
/// <para>
/// Верхняя полоса <see cref="TopBar"/> занята строкой смены; под ней три колонки
/// (<see cref="LeftStatus"/>, <see cref="TopToast"/>, <see cref="RightTarget"/>). Средняя часть
/// делится на левую колонку (розыск/компас/системы/онбординг) и правую (трекер/лента).
/// Нижняя полоса над приборной панелью — один главный контекстный промпт
/// (<see cref="BottomCenterPrompt"/>) и три непересекающиеся колонки чата/субтитров/заметок.
/// </para>
/// <para>
/// Минимализм: постоянная строка держит только режим и скорость, а розыск, компас, трекер,
/// онбординг и лента рисуются лишь когда для них есть данные. Все полные списки клавиш и
/// объяснения живут в «Путеводителе» (H/F1), а краткие подсказки — временные
/// (<see cref="HudHintLifetime"/>): 4–6 секунд и без повторного показа в той же ситуации.
/// </para>
/// </remarks>
public static class HudLayoutZones
{
    /// <summary>Логическая ширина кадра HUD.</summary>
    public const float DesignWidth = 640f;

    /// <summary>Логическая высота кадра HUD.</summary>
    public const float DesignHeight = 480f;

    /// <summary>Верхняя полоса смены (0..26).</summary>
    public static HudRect TopBar { get; } = new(0f, 0f, 640f, 26f);

    /// <summary>Компактный статус полёта слева под верхней полосой (одна строка: режим и скорость).</summary>
    public static HudRect LeftStatus { get; } = new(8f, 30f, 172f, 24f);

    /// <summary>Статус автопосадки/взлёта слева: три строки вместо компактной строки полёта.</summary>
    /// <remarks>Используется только в режиме посадки, когда остальные панели левой колонки скрыты.</remarks>
    public static HudRect LeftLandingStatus { get; } = new(8f, 30f, 172f, 52f);

    /// <summary>Верхний центральный тост достижения.</summary>
    public static HudRect TopToast { get; } = new(184f, 30f, 272f, 46f);

    /// <summary>Строка цели/сообщения справа под верхней полосой.</summary>
    public static HudRect RightTarget { get; } = new(460f, 30f, 172f, 54f);

    /// <summary>Компактный индикатор розыска в левой колонке (только при ненулевом розыске).</summary>
    public static HudRect LeftWanted { get; } = new(8f, 60f, 176f, 24f);

    /// <summary>Компас цели контракта в левой колонке (только при активном контракте).</summary>
    public static HudRect LeftCompass { get; } = new(8f, 88f, 280f, 38f);

    /// <summary>Панель режима скорости/топлива/автонавигации/«Каскадёра».</summary>
    public static HudRect LeftSystems { get; } = new(8f, 130f, 280f, 88f);

    /// <summary>Компактная карточка онбординга «Что дальше?» в полёте (показывается кратко).</summary>
    public static HudRect LeftOnboarding { get; } = new(8f, 222f, 280f, 48f);

    /// <summary>Трекер активного контракта в правой колонке.</summary>
    public static HudRect RightTracker { get; } = new(326f, 86f, 306f, 80f);

    /// <summary>Лента уведомлений смены в правой колонке.</summary>
    public static HudRect RightFeed { get; } = new(326f, 170f, 306f, 126f);

    /// <summary>Единственный главный контекстный промпт/подсказка над нижней полосой.</summary>
    public static HudRect BottomCenterPrompt { get; } = new(96f, 300f, 448f, 34f);

    /// <summary>Компактный чат/экипаж в левом нижнем углу.</summary>
    public static HudRect BottomLeftChat { get; } = new(8f, 338f, 196f, 36f);

    /// <summary>Субтитры TTS в нижней центральной части.</summary>
    public static HudRect BottomCenterSubtitles { get; } = new(208f, 338f, 288f, 36f);

    /// <summary>Короткая строка событий неба в правом нижнем углу.</summary>
    public static HudRect BottomRightInfo { get; } = new(500f, 338f, 132f, 36f);

    /// <summary>Приборная панель ShipHud внизу кадра.</summary>
    public static HudRect Dashboard { get; } = new(0f, 376f, 640f, 104f);

    /// <summary>Безопасное поле для пространственных маркеров (между верхними и нижними зонами).</summary>
    public static HudRect FlightMarkerField { get; } = new(24f, 86f, 592f, 210f);

    // Поверхность планеты (SurfaceHudOverlay / SurfaceWorldView).
    /// <summary>Статус планеты/координат на поверхности.</summary>
    public static HudRect SurfaceStatus { get; } = new(8f, 10f, 300f, 52f);

    /// <summary>Строка скрытности/обзора на поверхности.</summary>
    public static HudRect SurfaceStealth { get; } = new(8f, 66f, 300f, 18f);

    /// <summary>Блок атмосферы и опасностей среды слева.</summary>
    public static HudRect SurfaceAtmosphere { get; } = new(8f, 88f, 490f, 78f);

    /// <summary>Правый верхний блок смены/находок/неба.</summary>
    public static HudRect SurfaceTopRight { get; } = new(430f, 10f, 202f, 48f);

    /// <summary>Строка ближайшей руины/поселения.</summary>
    public static HudRect SurfaceFeature { get; } = new(320f, 72f, 202f, 12f);

    /// <summary>Локатор находок с подписями.</summary>
    public static HudRect SurfaceLocator { get; } = new(532f, 58f, 96f, 130f);

    /// <summary>Карточка последствий событий неба (удар/находка/помехи) над промптом поверхности.</summary>
    public static HudRect SurfaceSkyConsequence { get; } = new(8f, 244f, 624f, 62f);

    /// <summary>Карточка онбординга на поверхности.</summary>
    public static HudRect SurfaceOnboarding { get; } = new(8f, 190f, 280f, 48f);

    /// <summary>Всплывающее уведомление о находке на поверхности.</summary>
    public static HudRect SurfaceToast { get; } = new(300f, 190f, 324f, 48f);

    /// <summary>Контекстный промпт взаимодействия на поверхности.</summary>
    public static HudRect SurfacePrompt { get; } = new(100f, 326f, 440f, 30f);

    /// <summary>Полоса опасностей среды над скафандром.</summary>
    public static HudRect SurfaceHazard { get; } = new(8f, 360f, 624f, 26f);

    /// <summary>Панель скафандра (здоровье/кислород/энергия/рюкзак).</summary>
    public static HudRect SurfaceSuit { get; } = new(8f, 388f, 624f, 64f);

    /// <summary>Строка журнала находок под скафандром.</summary>
    public static HudRect SurfaceJournal { get; } = new(8f, 454f, 624f, 10f);

    /// <summary>Нижняя подсказка управления на поверхности.</summary>
    public static HudRect SurfaceHint { get; } = new(8f, 466f, 624f, 10f);

    // Хаб станции (HubHudOverlay, StationHubInfoOverlay, StationLifeOverlay, OnboardingOverlay).
    /// <summary>Верхняя строка хаба станции.</summary>
    public static HudRect StationTopBar { get; } = new(0f, 0f, 640f, 26f);

    /// <summary>Верхняя подсказка управления хаба.</summary>
    public static HudRect StationHint { get; } = new(8f, 30f, 624f, 22f);

    /// <summary>Карточка онбординга хаба слева.</summary>
    public static HudRect StationOnboarding { get; } = new(8f, 56f, 280f, 82f);

    /// <summary>Информационная карточка статуса/цели хаба справа.</summary>
    public static HudRect StationInfo { get; } = new(340f, 56f, 290f, 112f);

    /// <summary>Короткий баннер-тост хаба по центру.</summary>
    public static HudRect StationBanner { get; } = new(100f, 296f, 440f, 18f);

    /// <summary>Плашка «Пока вас не было» слева внизу.</summary>
    public static HudRect StationLife { get; } = new(8f, 316f, 392f, 62f);

    /// <summary>Компактный чат станции справа внизу (закрытая панель: канал, 2 строки, счётчик).</summary>
    public static HudRect StationChat { get; } = new(408f, 316f, 224f, 62f);

    /// <summary>
    /// Нижняя граница растущей карточки станции: карточка переносит длинные строки по словам и
    /// может стать выше <see cref="StationInfo"/>, но не заходит на баннер и чат (зазор 4 px).
    /// </summary>
    public static float StationCardBottomLimit { get; } = Math.Min(StationBanner.Y, StationChat.Y) - 4f;

    /// <summary>Максимальная высота карточки станции от её верхней границы до лимита.</summary>
    public static float StationCardMaxHeight => StationCardBottomLimit - StationInfo.Y;

    /// <summary>Полоса удержания выхода в меню.</summary>
    public static HudRect StationHold { get; } = new(200f, 382f, 240f, 20f);

    /// <summary>Контекстный промпт взаимодействия в хабе.</summary>
    public static HudRect StationPrompt { get; } = new(120f, 404f, 400f, 36f);

    /// <summary>Нижняя подсказка управления в хабе.</summary>
    public static HudRect StationBottomHint { get; } = new(8f, 454f, 624f, 22f);

    /// <summary>Карточка старта корабля (режим Launch, взаимоисключающий с Roam-зонами).</summary>
    public static HudRect StationLaunchCard { get; } = new(150f, 380f, 340f, 58f);

    /// <summary>Все зарезервированные зоны полёта (для проверки непересечения).</summary>
    /// <remarks>
    /// <see cref="LeftLandingStatus"/> сюда не входит: это режим-исключающая зона посадки,
    /// а не постоянная зона обычного полёта (в посадке остальные панели левой колонки скрыты).
    /// </remarks>
    public static IReadOnlyList<HudRect> AllFlight { get; } = new[]
    {
        TopBar, LeftStatus, TopToast, RightTarget, LeftWanted, LeftCompass, LeftSystems,
        LeftOnboarding, RightTracker, RightFeed, BottomCenterPrompt, BottomLeftChat,
        BottomCenterSubtitles, BottomRightInfo, Dashboard,
    };

    /// <summary>Все зарезервированные зоны поверхности (для проверки непересечения).</summary>
    public static IReadOnlyList<HudRect> AllSurface { get; } = new[]
    {
        SurfaceStatus, SurfaceStealth, SurfaceAtmosphere, SurfaceTopRight, SurfaceFeature,
        SurfaceLocator, SurfaceOnboarding, SurfaceToast, SurfaceSkyConsequence, SurfacePrompt,
        SurfaceHazard, SurfaceSuit, SurfaceJournal, SurfaceHint,
    };

    /// <summary>Все зарезервированные зоны хаба в режиме свободной прогулки.</summary>
    public static IReadOnlyList<HudRect> AllStation { get; } = new[]
    {
        StationTopBar, StationHint, StationOnboarding, StationInfo, StationBanner,
        StationLife, StationChat, StationHold, StationPrompt, StationBottomHint,
    };
}

/// <summary>
/// Преобразование логической сетки 640×480 в пиксели произвольного вьюпорта с letterbox
/// (как рисуют PS1-оверлеи): масштаб по меньшей стороне, центрирование по большей.
/// </summary>
/// <param name="Scale">Масштаб логического пикселя.</param>
/// <param name="OffsetX">Горизонтальный отступ от левого края вьюпорта.</param>
/// <param name="OffsetY">Вертикальный отступ от верхнего края вьюпорта.</param>
/// <param name="ViewportWidth">Ширина вьюпорта в пикселях.</param>
/// <param name="ViewportHeight">Высота вьюпорта в пикселях.</param>
public readonly record struct HudViewportTransform(
    float Scale,
    float OffsetX,
    float OffsetY,
    float ViewportWidth,
    float ViewportHeight)
{
    /// <summary>Логическая точка → пиксели вьюпорта.</summary>
    /// <param name="x">X в логической сетке.</param>
    /// <param name="y">Y в логической сетке.</param>
    /// <returns>Пара (X, Y) в пикселях вьюпорта.</returns>
    public (float X, float Y) ToScreen(float x, float y)
        => (OffsetX + (x * Scale), OffsetY + (y * Scale));

    /// <summary>Пиксели вьюпорта → логическая точка (обратное преобразование).</summary>
    /// <param name="x">X в пикселях вьюпорта.</param>
    /// <param name="y">Y в пикселях вьюпорта.</param>
    /// <returns>Пара (X, Y) в логической сетке.</returns>
    public (float X, float Y) ToLogical(float x, float y)
        => ((x - OffsetX) / Scale, (y - OffsetY) / Scale);
}

/// <summary>
/// Чистые правила раскладки HUD: преобразование координат, посадка прямоугольников в
/// безопасные зоны и приоритет/подавление оверлеев (кто владеет главным промптом).
/// </summary>
/// <remarks>
/// <see cref="ComputeTransform"/> работает с <b>логическим</b> размером viewport (то, что Control
/// видит в <c>Size</c>): кадр 640×480 никогда не растягивается больше 1:1 и только ужимается,
/// если логический viewport меньше кадра (масштаб UI &gt; 100% или режим 1:1). Так панели,
/// рисующие себя в координатах кадра, остаются в центре «растянутого» (Expand) viewport и не
/// уезжают за край при обрезке — раньше здесь был letterbox-«fit», который на 16:9/21:9 ужимал
/// UI и сдвигал его вправо, имитируя чёрную полосу справа.
/// </remarks>
public static class HudLayoutModel
{
    /// <summary>Строит преобразование кадра 640×480 в логический viewport (центр, масштаб ≤ 1).</summary>
    /// <param name="viewportWidth">Логическая ширина viewport (как её видит Control).</param>
    /// <param name="viewportHeight">Логическая высота viewport.</param>
    /// <returns>Преобразование; для неположительного размера возвращает масштаб 1 без отступа.</returns>
    public static HudViewportTransform ComputeTransform(float viewportWidth, float viewportHeight)
    {
        if (!(viewportWidth > 0f) || !(viewportHeight > 0f))
        {
            return new HudViewportTransform(1f, 0f, 0f, HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        // Больше 1 не растягиваем: «лишнее» место расширенного viewport должен занимать мир,
        // а не раздутый интерфейс. Меньше 1 — только если кадр физически не влезает.
        float fitX = viewportWidth / HudLayoutZones.DesignWidth;
        float fitY = viewportHeight / HudLayoutZones.DesignHeight;
        float scale = Math.Min(1f, Math.Min(fitX, fitY));
        float offsetX = MathF.Round((viewportWidth - (HudLayoutZones.DesignWidth * scale)) * 0.5f);
        float offsetY = MathF.Round((viewportHeight - (HudLayoutZones.DesignHeight * scale)) * 0.5f);
        return new HudViewportTransform(scale, offsetX, offsetY, viewportWidth, viewportHeight);
    }

    /// <summary>Смещение кадра 640×480 внутри логического viewport (центрирование).</summary>
    /// <param name="viewportWidth">Логическая ширина viewport.</param>
    /// <param name="viewportHeight">Логическая высота viewport.</param>
    /// <returns>Пара (X, Y) левого верхнего угла кадра.</returns>
    public static (float X, float Y) DesignOffset(float viewportWidth, float viewportHeight)
    {
        HudViewportTransform transform = ComputeTransform(viewportWidth, viewportHeight);
        return (transform.OffsetX, transform.OffsetY);
    }

    /// <summary>Переводит логический прямоугольник в пиксели вьюпорта.</summary>
    /// <param name="rect">Прямоугольник в сетке 640×480.</param>
    /// <param name="viewportWidth">Ширина вьюпорта.</param>
    /// <param name="viewportHeight">Высота вьюпорта.</param>
    /// <returns>Прямоугольник в пикселях вьюпорта.</returns>
    public static HudRect ToScreenRect(HudRect rect, float viewportWidth, float viewportHeight)
    {
        HudViewportTransform transform = ComputeTransform(viewportWidth, viewportHeight);
        return new HudRect(
            transform.OffsetX + (rect.X * transform.Scale),
            transform.OffsetY + (rect.Y * transform.Scale),
            rect.Width * transform.Scale,
            rect.Height * transform.Scale);
    }

    /// <summary>Вписывает прямоугольник в зону: сдвигает внутрь и при необходимости уменьшает.</summary>
    /// <param name="rect">Желаемый прямоугольник.</param>
    /// <param name="zone">Безопасная зона.</param>
    /// <returns>Прямоугольник внутри зоны.</returns>
    public static HudRect ClampRectToZone(HudRect rect, HudRect zone)
    {
        float width = Math.Min(Math.Max(0f, rect.Width), zone.Width);
        float height = Math.Min(Math.Max(0f, rect.Height), zone.Height);
        float x = Math.Clamp(rect.X, zone.X, zone.X + zone.Width - width);
        float y = Math.Clamp(rect.Y, zone.Y, zone.Y + zone.Height - height);
        return new HudRect(x, y, width, height);
    }

    /// <summary>Размещает прямоугольник заданного размера по центру зоны (с обрезкой до зоны).</summary>
    /// <param name="zone">Безопасная зона.</param>
    /// <param name="width">Желаемая ширина.</param>
    /// <param name="height">Желаемая высота.</param>
    /// <returns>Центрированный прямоугольник внутри зоны.</returns>
    public static HudRect PlaceCentered(HudRect zone, float width, float height)
        => ClampRectToZone(
            new HudRect(
                zone.CenterX - (width * 0.5f),
                zone.CenterY - (height * 0.5f),
                width,
                height),
            zone);

    /// <summary>Размещает прямоугольник по центру зоны по X и прижимает к её низу.</summary>
    /// <param name="zone">Безопасная зона.</param>
    /// <param name="width">Желаемая ширина.</param>
    /// <param name="height">Желаемая высота.</param>
    /// <returns>Прямоугольник внутри зоны.</returns>
    public static HudRect PlaceBottomCentered(HudRect zone, float width, float height)
        => ClampRectToZone(
            new HudRect(
                zone.CenterX - (width * 0.5f),
                zone.Y + zone.Height - height,
                width,
                height),
            zone);

    /// <summary>Размещает прямоугольник по правому краю зоны по X и по центру по Y.</summary>
    /// <param name="zone">Безопасная зона.</param>
    /// <param name="width">Желаемая ширина.</param>
    /// <param name="height">Желаемая высота.</param>
    /// <returns>Прямоугольник внутри зоны.</returns>
    public static HudRect PlaceRightCentered(HudRect zone, float width, float height)
        => ClampRectToZone(
            new HudRect(
                zone.X + zone.Width - width,
                zone.CenterY - (height * 0.5f),
                width,
                height),
            zone);
}

/// <summary>Как кадр HUD 640×480 отображается в логический viewport.</summary>
public enum HudFrameFit
{
    /// <summary>
    /// Вписать кадр целиком и по центру (Keep, пиксель-перфект, «1:1»): масштаб не больше 1,
    /// лишнее место расширенного viewport остаётся миру.
    /// </summary>
    Letterbox = 0,

    /// <summary>
    /// Растянуть кадр на весь viewport без полей (Stretch/Expand/KeepHeight/KeepWidth):
    /// рама кокпита и безопасные зоны доходят до фактических краёв окна.
    /// </summary>
    Fill = 1,
}

/// <summary>
/// Преобразование логической сетки HUD 640×480 в логический viewport для полноэкранной рамы.
/// </summary>
/// <param name="ScaleX">Масштаб по X (положительный).</param>
/// <param name="ScaleY">Масштаб по Y (положительный).</param>
/// <param name="OffsetX">Смещение левого края кадра, px viewport.</param>
/// <param name="OffsetY">Смещение верхнего края кадра, px viewport.</param>
/// <remarks>
/// В режиме <see cref="HudFrameFit.Letterbox"/> масштабы равны, а кадр центрирован — это
/// прежнее поведение <see cref="HudLayoutModel.ComputeTransform"/>. В режиме
/// <see cref="HudFrameFit.Fill"/> масштабы могут различаться (растянутое окно 16:9/21:9):
/// кадр отображается на весь viewport, боковых полос без HUD не остаётся.
/// </remarks>
public readonly record struct HudFrameTransform(
    float ScaleX,
    float ScaleY,
    float OffsetX,
    float OffsetY)
{
    /// <summary>true, если преобразование не меняет координаты (кадр 1:1 в левом верхнем углу).</summary>
    public bool IsIdentity => ScaleX == 1f && ScaleY == 1f && OffsetX == 0f && OffsetY == 0f;

    /// <summary>Равны ли масштабы по осям (пропорции кадра сохранены).</summary>
    public bool IsUniform => Math.Abs(ScaleX - ScaleY) < 1e-6f;

    /// <summary>Точка кадра 640×480 → точка логического viewport.</summary>
    /// <param name="x">X в координатах кадра.</param>
    /// <param name="y">Y в координатах кадра.</param>
    /// <returns>Пара (X, Y) в пикселях viewport.</returns>
    public (float X, float Y) ToViewport(float x, float y)
        => (OffsetX + (x * ScaleX), OffsetY + (y * ScaleY));

    /// <summary>Точка логического viewport → точка кадра 640×480 (обратное преобразование).</summary>
    /// <param name="x">X в пикселях viewport.</param>
    /// <param name="y">Y в пикселях viewport.</param>
    /// <returns>Пара (X, Y) в координатах кадра.</returns>
    public (float X, float Y) ToDesign(float x, float y)
        => ((x - OffsetX) / ScaleX, (y - OffsetY) / ScaleY);

    /// <summary>Прямоугольник кадра → прямоугольник viewport.</summary>
    /// <param name="rect">Прямоугольник в сетке 640×480.</param>
    /// <returns>Прямоугольник в пикселях viewport.</returns>
    public HudRect ToViewportRect(HudRect rect)
        => new(OffsetX + (rect.X * ScaleX), OffsetY + (rect.Y * ScaleY), rect.Width * ScaleX, rect.Height * ScaleY);
}

/// <summary>
/// Чистый расчёт фактического кадра HUD: «вписать» (полосы/центр) или «растянуть» (весь viewport).
/// </summary>
/// <remarks>
/// <see cref="HudLayoutModel.ComputeTransform"/> остаётся преобразованием центрированного кадра
/// для полноэкранных панелей (меню, карты, модалки). Полётный HUD использует
/// <see cref="Compute"/> с <see cref="HudFrameFit.Fill"/>: рама кокпита и безопасные зоны должны
/// доходить до краёв растянутого окна, иначе по бокам остаются полосы мира без HUD.
/// </remarks>
public static class HudFrameLayout
{
    /// <summary>Строит преобразование кадра 640×480 в логический viewport.</summary>
    /// <param name="viewportWidth">Логическая ширина viewport (как её видит Control).</param>
    /// <param name="viewportHeight">Логическая высота viewport.</param>
    /// <param name="fit">Режим: вписать по центру или растянуть на весь viewport.</param>
    /// <returns>Преобразование; для неположительного размера возвращает единичное (640×480).</returns>
    public static HudFrameTransform Compute(float viewportWidth, float viewportHeight, HudFrameFit fit)
    {
        if (!(viewportWidth > 0f) || !(viewportHeight > 0f))
        {
            return new HudFrameTransform(1f, 1f, 0f, 0f);
        }

        if (fit == HudFrameFit.Fill)
        {
            // Кадр отображается на весь viewport: боковых/верхних полос без HUD не остаётся.
            return new HudFrameTransform(
                viewportWidth / HudLayoutZones.DesignWidth,
                viewportHeight / HudLayoutZones.DesignHeight,
                0f,
                0f);
        }

        HudViewportTransform letterbox = HudLayoutModel.ComputeTransform(viewportWidth, viewportHeight);
        return new HudFrameTransform(letterbox.Scale, letterbox.Scale, letterbox.OffsetX, letterbox.OffsetY);
    }
}

/// <summary>Кто владеет главным контекстным промптом/подсказкой «что делать дальше».</summary>
public enum HudPromptOwner
{
    /// <summary>Промпт скрыт (модалка/панель перекрывает HUD).</summary>
    None = 0,

    /// <summary>Штатная короткая подсказка полёта.</summary>
    Help = 1,

    /// <summary>Строка шага режима «СДВГ» (высший приоритет среди подсказок полёта).</summary>
    Guidance = 2,

    /// <summary>Компактная строка навигации с карты.</summary>
    Navigation = 3,

    /// <summary>Подсказка посадочного баннера.</summary>
    Landing = 4,

    /// <summary>Промпт/подсказка прогулки по поверхности.</summary>
    Surface = 5,

    /// <summary>Промпт взаимодействия в хабе станции.</summary>
    Station = 6,
}

/// <summary>Состояние экрана для выбора владельца зон и видимости вторичных оверлеев.</summary>
/// <param name="InFlight">Обычный полёт (не посадка и не прогулка).</param>
/// <param name="Landing">Активен посадочный баннер/автопилот.</param>
/// <param name="Surface">Прогулка по поверхности планеты.</param>
/// <param name="StationHub">Свободная прогулка по станции.</param>
/// <param name="GuidanceBarActive">Строка шага режима «СДВГ» непустая и видима.</param>
/// <param name="NavigationActive">Активна навигация с карты (строка курса/возврат).</param>
/// <param name="OnboardingActive">Есть что показать в компактной карточке онбординга.</param>
public readonly record struct HudLayoutContext(
    bool InFlight,
    bool Landing,
    bool Surface,
    bool StationHub,
    bool GuidanceBarActive,
    bool NavigationActive,
    bool OnboardingActive);

/// <summary>
/// Приоритетные решения для зон HUD: один главный промпт, подавление вторичных оверлеев
/// модалками/развёрнутым чатом и более приоритетным владельцем зоны.
/// </summary>
public static class HudLayoutRules
{
    /// <summary>Определяет единственного владельца главного контекстного промпта.</summary>
    /// <param name="context">Состояние экрана.</param>
    /// <param name="stack">Стек открытых оверлеев.</param>
    /// <returns>Владелец промпта; <see cref="HudPromptOwner.None"/> для модалок/развёрнутого чата.</returns>
    public static HudPromptOwner ResolvePromptOwner(HudLayoutContext context, OverlayStackModel stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        if (stack.HasModal || stack.BlocksBackgroundHud)
        {
            return HudPromptOwner.None;
        }

        if (context.Landing)
        {
            return HudPromptOwner.Landing;
        }

        if (context.Surface)
        {
            return HudPromptOwner.Surface;
        }

        if (context.StationHub)
        {
            return HudPromptOwner.Station;
        }

        if (!context.InFlight)
        {
            return HudPromptOwner.None;
        }

        if (context.GuidanceBarActive)
        {
            return HudPromptOwner.Guidance;
        }

        if (context.NavigationActive)
        {
            return HudPromptOwner.Navigation;
        }

        return HudPromptOwner.Help;
    }

    /// <summary>Показывать ли штатную нижнюю подсказку ShipHud в её зоне.</summary>
    /// <param name="owner">Владелец главного промпта.</param>
    /// <returns><see langword="true"/> для <see cref="HudPromptOwner.Help"/> и <see cref="HudPromptOwner.Landing"/>.</returns>
    public static bool ShowContextHelp(HudPromptOwner owner)
        => owner is HudPromptOwner.Help or HudPromptOwner.Landing;

    /// <summary>Показывать ли строку шага «СДВГ» в зоне главного промпта.</summary>
    /// <param name="context">Состояние экрана.</param>
    /// <param name="owner">Владелец главного промпта.</param>
    /// <returns><see langword="true"/>, если ведение владеет зоной.</returns>
    public static bool ShowGuidanceBar(HudLayoutContext context, HudPromptOwner owner)
        => context.GuidanceBarActive && owner == HudPromptOwner.Guidance;

    /// <summary>Показывать ли компактную строку/маркер навигации с карты.</summary>
    /// <param name="context">Состояние экрана.</param>
    /// <param name="owner">Владелец главного промпта.</param>
    /// <returns><see langword="true"/>, если навигация активна и не уступает ведению/модалке.</returns>
    public static bool ShowNavigationBar(HudLayoutContext context, HudPromptOwner owner)
        => context.NavigationActive && owner == HudPromptOwner.Navigation;

    /// <summary>Показывать ли компактную карточку онбординга в её зоне слева.</summary>
    /// <param name="context">Состояние экрана.</param>
    /// <param name="owner">Владелец главного промпта.</param>
    /// <returns><see langword="true"/>, если карточка не дублирует более приоритетный «следующий шаг».</returns>
    public static bool ShowOnboardingCard(HudLayoutContext context, HudPromptOwner owner)
    {
        if (!context.OnboardingActive || owner == HudPromptOwner.None || context.Landing)
        {
            return false;
        }

        // Ведение и навигация уже показывают следующий шаг — вторая карточка создаёт конкуренцию.
        if (owner is HudPromptOwner.Guidance or HudPromptOwner.Navigation)
        {
            return false;
        }

        return context.InFlight || context.Surface || context.StationHub;
    }

    /// <summary>Показывать ли субтитры TTS (они не рисуются поверх модалок/развёрнутого чата).</summary>
    /// <param name="stack">Стек открытых оверлеев.</param>
    /// <returns><see langword="true"/>, если фон не заблокирован.</returns>
    public static bool ShowSubtitles(OverlayStackModel stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return !stack.BlocksBackgroundHud;
    }

    /// <summary>Показывать ли компактную строку чата (модалка скрывает её целиком).</summary>
    /// <param name="stack">Стек открытых оверлеев.</param>
    /// <returns><see langword="true"/>, если нет модальной панели.</returns>
    public static bool ShowChatCompact(OverlayStackModel stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return !stack.HasModal;
    }
}
