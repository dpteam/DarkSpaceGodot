using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Состояние и навигация экрана карты мироздания: зум (масштаб ↔ уровень LOD), фокус, панорама,
/// поворот, выбор узла, слои и поиск.
/// </summary>
/// <remarks>
/// <para>
/// Класс — чистое ядро представления: он ничего не рисует, не знает про движок и не мутирует мир.
/// Панель карты получает отсюда детерминированный список видимых узлов, строит проекцию и передаёт
/// сюда экранные координаты для выбора. Любое состояние (радиус, фокус, слои) — обычные свойства,
/// поэтому поведение зуму, поиска и выбора проверяется unit-тестами без запуска игры.
/// </para>
/// <para>
/// Кэш видимых узлов сбрасывается при смене фокуса, радиуса или слоёв; результат не зависит от
/// порядка запросов, истории навигации и культуры.
/// </para>
/// </remarks>
public sealed class UniverseMapNavigator
{
    /// <summary>Шаг зуму: каждый «щелчок» меняет видимый радиус в это число раз.</summary>
    public const double ZoomStepFactor = 1.6;

    /// <summary>Ограничение наклона камеры, градусы.</summary>
    public const double PitchLimitDegrees = 84.0;

    /// <summary>Поворот карты по умолчанию, градусы (объёмный вид, а не плоская сетка).</summary>
    public const double DefaultYawDegrees = 35.0;

    /// <summary>Наклон карты по умолчанию, градусы.</summary>
    public const double DefaultPitchDegrees = 26.0;

    /// <summary>Максимальное число результатов поиска по умолчанию.</summary>
    public const int DefaultSearchLimit = 8;

    /// <summary>Глубина обхода иерархии при поиске (фокус → дети → внуки → правнуки).</summary>
    public const int SearchDepth = 3;

    /// <summary>Предел числа узлов, просматриваемых при поиске (защита от полного обхода карты).</summary>
    public const int SearchNodeLimit = 384;

    /// <summary>
    /// Максимальная панорама по модулю, логические пиксели (половина области карты 372 px):
    /// фокус не уезжает за край карты ни колесом, ни drag-ом, ни WASD.
    /// </summary>
    public const double DefaultMaxPanPixels = 186.0;

    private const int UniverseBudget = 256;
    private const int LocalStarsBudget = 96;
    private const int SystemBudget = 24;

    private readonly UniverseMap _map;
    private IReadOnlyList<UniverseNode>? _visibleCache;
    private string _visibleKey = string.Empty;

    /// <summary>Создаёт навигатор карты для заданного фокуса и видимого радиуса.</summary>
    /// <param name="map">Карта мироздания (не изменяется навигатором).</param>
    /// <param name="focusId">Начальный фокус; <see langword="null"/> или пустая строка — корень (вселенная).</param>
    /// <param name="visibleRadiusLy">Начальный видимый радиус, св. лет; <see langword="null"/> — радиус уровня «галактика».</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/> равен <see langword="null"/>.</exception>
    public UniverseMapNavigator(UniverseMap map, string? focusId = null, double? visibleRadiusLy = null)
    {
        _map = map ?? throw new ArgumentNullException(nameof(map));
        UniverseNode? focus = string.IsNullOrEmpty(focusId) ? map.Root : map.GetNode(focusId!);
        FocusId = focus?.Id ?? map.Root.Id;
        SelectedId = FocusId;
        VisibleRadiusLy = UniverseMapLod.SanitizeRadius(
            visibleRadiusLy ?? UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy));
        YawDegrees = DefaultYawDegrees;
        PitchDegrees = DefaultPitchDegrees;
        ViewMode = UniverseMapViewMode.Volumetric3D;
        Layers = UniverseMapLayers.Default;
        Query = string.Empty;
    }

    /// <summary>Карта мироздания, по которой работает навигатор.</summary>
    public UniverseMap Map => _map;

    /// <summary>Идентификатор фокусного узла (центра карты).</summary>
    public string FocusId { get; private set; }

    /// <summary>Фокусный узел или <see langword="null"/>, если идентификатор перестал существовать.</summary>
    public UniverseNode? Focus => _map.GetNode(FocusId);

    /// <summary>
    /// Центр карты на текущем масштабе: ближайший предок фокуса, который не мельче уровня LOD.
    /// </summary>
    /// <remarks>
    /// Если фокус — звезда, а масштаб — «местные группы», карта центрируется на группе: иначе вся
    /// выборка уходила бы на близкие системы и внешние уровни оставались бы за кадром. Для уровня
    /// «окрестности звёзд» центром остаётся сама звезда.
    /// </remarks>
    public UniverseNode ViewFocus
    {
        get
        {
            UniverseNode? node = Focus;
            if (node is null)
            {
                return _map.Root;
            }

            if (Level == UniverseMapLevel.LocalStars && node.Kind == UniverseNodeKind.Star)
            {
                return node;
            }

            int guard = 0;
            while (node.Level > Level && node.ParentId is not null && guard < 16)
            {
                UniverseNode? parent = _map.GetNode(node.ParentId);
                if (parent is null)
                {
                    break;
                }

                node = parent;
                guard++;
            }

            return node;
        }
    }

    /// <summary>Позиция центра карты в абсолютных координатах (для проекции и hit-test).</summary>
    public Vector3D ViewFocusPosition => ViewFocus.PositionLy;

    /// <summary>Идентификатор выбранного узла (может совпадать с фокусом).</summary>
    public string? SelectedId { get; private set; }

    /// <summary>Выбранный узел или <see langword="null"/>.</summary>
    public UniverseNode? Selected => string.IsNullOrEmpty(SelectedId) ? null : _map.GetNode(SelectedId!);

    /// <summary>Видимый радиус вокруг фокуса, св. лет.</summary>
    public double VisibleRadiusLy { get; private set; }

    /// <summary>Текущий уровень детализации, производный от <see cref="VisibleRadiusLy"/>.</summary>
    public UniverseMapLevel Level => UniverseMapLod.SelectLevel(VisibleRadiusLy);

    /// <summary>Активный набор слоёв.</summary>
    public UniverseMapLayer Layers { get; private set; }

    /// <summary>Поворот карты вокруг оси Z, градусы.</summary>
    public double YawDegrees { get; private set; }

    /// <summary>Наклон карты, градусы; ограничен ±<see cref="PitchLimitDegrees"/>.</summary>
    public double PitchDegrees { get; private set; }

    /// <summary>Режим карты: объёмный 3D (по умолчанию) или плоский 2D.</summary>
    public UniverseMapViewMode ViewMode { get; private set; }

    /// <summary>Поворот, реально применяемый проекцией (в 2D — плоский вид сверху).</summary>
    public double ProjectionYawDegrees
        => ViewMode == UniverseMapViewMode.Planar2D ? UniverseMapViewModes.PlanarYawDegrees : YawDegrees;

    /// <summary>Наклон, реально применяемый проекцией (в 2D — 90°, вид строго сверху).</summary>
    public double ProjectionPitchDegrees
        => ViewMode == UniverseMapViewMode.Planar2D ? UniverseMapViewModes.PlanarPitchDegrees : PitchDegrees;

    /// <summary>Глубина камеры для перспективы, св. лет; 0 в 2D-режиме.</summary>
    public double PerspectiveDepthLy
        => ViewMode == UniverseMapViewMode.Planar2D
            ? 0.0
            : VisibleRadiusLy * UniverseMapViewModes.DefaultPerspectiveDepthFactor;

    /// <summary>Включена ли объёмная перспектива.</summary>
    public bool IsPerspective3D => ViewMode == UniverseMapViewMode.Volumetric3D;

    /// <summary>Панорама по X, логические пиксели (сбрасывается при смене фокуса).</summary>
    public double PanXPixels { get; private set; }

    /// <summary>Панорама по Y, логические пиксели (сбрасывается при смене фокуса).</summary>
    public double PanYPixels { get; private set; }

    /// <summary>Текущая строка поиска (может быть пустой).</summary>
    public string Query { get; private set; }

    /// <summary>Меняет видимый радиус на заданное число шагов зуму (положительное — приближение).</summary>
    /// <param name="steps">Число шагов; 0 — без изменений.</param>
    /// <returns><see langword="true"/>, если радиус изменился.</returns>
    /// <remarks>
    /// Панорама масштабируется вместе с радиусом: точка мира, смещённая от центра панорамой,
    /// остаётся на том же месте экрана (иначе после колеса «уезжал» выбранный объект).
    /// </remarks>
    public bool Zoom(int steps)
    {
        if (steps == 0)
        {
            return false;
        }

        // Приближение уменьшает видимый радиус: карта «приближается», детализация растёт.
        double target = VisibleRadiusLy / Math.Pow(ZoomStepFactor, steps);
        return SetVisibleRadius(target);
    }

    /// <summary>
    /// Зум с якорем под указателем: точка мира под экранной точкой остаётся под ней.
    /// </summary>
    /// <param name="steps">Число шагов зуму (положительное — приближение).</param>
    /// <param name="anchorX">Координата указателя X в логическом кадре, пиксели.</param>
    /// <param name="anchorY">Координата указателя Y в логическом кадре, пиксели.</param>
    /// <param name="centerX">Центр области карты X, пиксели.</param>
    /// <param name="centerY">Центр области карты Y, пиксели.</param>
    /// <returns><see langword="true"/>, если радиус или панорама изменились.</returns>
    /// <remarks>
    /// Колесо над конкретной звездой не «сбрасывает» её из-под курсора: панорама пересчитывается
    /// так, чтобы расстояние в световых годах до точки под указателем сохранилось, затем
    /// прижимается к <see cref="DefaultMaxPanPixels"/>.
    /// </remarks>
    public bool ZoomAt(int steps, double anchorX, double anchorY, double centerX, double centerY)
    {
        if (steps == 0)
        {
            return false;
        }

        double before = VisibleRadiusLy;
        double after = UniverseMapLod.SanitizeRadius(before / Math.Pow(ZoomStepFactor, steps));
        if (Math.Abs(after - before) <= 1e-9)
        {
            return false;
        }

        double panX = PanXPixels;
        double panY = PanYPixels;
        ApplyRadius(after, scalePan: false);

        // Масштаб экрана растёт во столько же раз, во сколько уменьшается радиус.
        double scale = before / after;
        SetPan(
            AnchoredPan(panX, anchorX - centerX, scale),
            AnchoredPan(panY, anchorY - centerY, scale));
        return true;
    }

    /// <summary>
    /// Панорама после зуму с якорем: экранное смещение <paramref name="anchorOffsetPixels"/>
    /// остаётся на месте при росте масштаба в <paramref name="scaleFactor"/> раз.
    /// </summary>
    /// <param name="panPixels">Панорама до зуму, пиксели.</param>
    /// <param name="anchorOffsetPixels">Смещение указателя от центра карты, пиксели.</param>
    /// <param name="scaleFactor">Отношение нового масштаба (пикселей на св. год) к старому.</param>
    /// <returns>Панорама после зуму, пиксели.</returns>
    public static double AnchoredPan(double panPixels, double anchorOffsetPixels, double scaleFactor)
    {
        if (double.IsNaN(panPixels) || double.IsNaN(anchorOffsetPixels) || double.IsNaN(scaleFactor))
        {
            return 0.0;
        }

        return anchorOffsetPixels - ((anchorOffsetPixels - panPixels) * scaleFactor);
    }

    /// <summary>Задаёт видимый радиус с прижатием к допустимому диапазону.</summary>
    /// <param name="visibleRadiusLy">Новый видимый радиус, св. лет.</param>
    /// <returns><see langword="true"/>, если радиус изменился.</returns>
    /// <remarks>Панорама масштабируется пропорционально, чтобы выбранный объект не «уезжал» на зуме.</remarks>
    public bool SetVisibleRadius(double visibleRadiusLy)
        => ApplyRadius(UniverseMapLod.SanitizeRadius(visibleRadiusLy), scalePan: true);

    private bool ApplyRadius(double radius, bool scalePan)
    {
        if (Math.Abs(radius - VisibleRadiusLy) <= 1e-9)
        {
            return false;
        }

        double previous = VisibleRadiusLy;
        VisibleRadiusLy = radius;
        if (scalePan && previous > 0.0)
        {
            // Пикселей на св. год становится в (previous / radius) раз больше: старый сдвиг
            // панорамы показывал бы уже другую точку мира, поэтому сдвиг масштабируется.
            double scale = previous / radius;
            PanXPixels = ClampPan(PanXPixels * scale);
            PanYPixels = ClampPan(PanYPixels * scale);
        }

        InvalidateVisible();
        return true;
    }

    /// <summary>Переходит к типовому радиусу уровня детализации (прыжок между масштабами).</summary>
    /// <param name="level">Целевой уровень.</param>
    /// <returns><see langword="true"/>, если радиус изменился.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень неизвестен.</exception>
    public bool ZoomToLevel(UniverseMapLevel level) => SetVisibleRadius(UniverseMapLod.RadiusForLevel(level));

    /// <summary>Ставит фокус на узел; панорама сбрасывается.</summary>
    /// <param name="nodeId">Канонический идентификатор узла.</param>
    /// <returns><see langword="true"/>, если фокус изменился.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    public bool FocusOn(string nodeId)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        UniverseNode? node = _map.GetNode(nodeId);
        if (node is null || string.Equals(node.Id, FocusId, StringComparison.Ordinal))
        {
            return false;
        }

        FocusId = node.Id;
        PanXPixels = 0.0;
        PanYPixels = 0.0;
        InvalidateVisible();
        return true;
    }

    /// <summary>Переводит фокус на родителя текущего узла (шаг «назад» по иерархии).</summary>
    /// <returns><see langword="true"/>, если фокус изменился.</returns>
    public bool FocusOnParent()
    {
        UniverseNode? focus = Focus;
        return focus?.ParentId is { } parentId && FocusOn(parentId);
    }

    /// <summary>Переводит фокус на выбранный узел.</summary>
    /// <returns><see langword="true"/>, если фокус изменился.</returns>
    public bool FocusSelected() => SelectedId is { } id && FocusOn(id);

    /// <summary>Сдвигает панораму карты.</summary>
    /// <param name="deltaXPixels">Смещение по X, логические пиксели.</param>
    /// <param name="deltaYPixels">Смещение по Y, логические пиксели.</param>
    /// <remarks>Панорама прижимается к ±<see cref="DefaultMaxPanPixels"/>: карта не уезжает из вида.</remarks>
    public void PanBy(double deltaXPixels, double deltaYPixels)
    {
        if (double.IsNaN(deltaXPixels) || double.IsNaN(deltaYPixels))
        {
            return;
        }

        SetPan(PanXPixels + deltaXPixels, PanYPixels + deltaYPixels);
    }

    /// <summary>Задаёт панораму с прижатием к границам карты.</summary>
    /// <param name="panXPixels">Смещение по X, логические пиксели.</param>
    /// <param name="panYPixels">Смещение по Y, логические пиксели.</param>
    /// <returns><see langword="true"/>, если панорама изменилась.</returns>
    public bool SetPan(double panXPixels, double panYPixels)
    {
        double x = ClampPan(panXPixels);
        double y = ClampPan(panYPixels);
        if (Math.Abs(x - PanXPixels) <= 1e-9 && Math.Abs(y - PanYPixels) <= 1e-9)
        {
            return false;
        }

        PanXPixels = x;
        PanYPixels = y;
        return true;
    }

    /// <summary>Прижимает значение панорамы к ±<see cref="DefaultMaxPanPixels"/>.</summary>
    /// <param name="pixels">Смещение, логические пиксели.</param>
    /// <returns>Значение в допустимом диапазоне.</returns>
    public static double ClampPan(double pixels)
        => double.IsNaN(pixels) ? 0.0 : Math.Clamp(pixels, -DefaultMaxPanPixels, DefaultMaxPanPixels);

    /// <summary>Сбрасывает панораму (фокус снова в центре карты).</summary>
    public void ResetPan()
    {
        PanXPixels = 0.0;
        PanYPixels = 0.0;
    }

    /// <summary>Поворачивает карту (yaw без ограничений, pitch прижимается к ±<see cref="PitchLimitDegrees"/>).</summary>
    /// <param name="deltaYawDegrees">Приращение поворота, градусы.</param>
    /// <param name="deltaPitchDegrees">Приращение наклона, градусы.</param>
    public void RotateBy(double deltaYawDegrees, double deltaPitchDegrees)
    {
        if (double.IsNaN(deltaYawDegrees) || double.IsNaN(deltaPitchDegrees))
        {
            return;
        }

        // Вращение из плоского вида означает «хочу объём»: возвращаемся в 3D и
        // применяем приращение к сохранённым углам, а не к 90° плоской проекции.
        ViewMode = UniverseMapViewMode.Volumetric3D;
        double yaw = (YawDegrees + deltaYawDegrees) % 360.0;
        YawDegrees = yaw < 0.0 ? yaw + 360.0 : yaw;
        PitchDegrees = Math.Clamp(PitchDegrees + deltaPitchDegrees, -PitchLimitDegrees, PitchLimitDegrees);
    }

    /// <summary>Переключает режим карты 3D ↔ 2D, сохраняя углы объёмного вида.</summary>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool ToggleViewMode()
    {
        UniverseMapViewMode next = UniverseMapViewModes.Toggle(ViewMode);
        if (next == ViewMode)
        {
            return false;
        }

        ViewMode = next;
        return true;
    }

    /// <summary>Задаёт режим карты; неизвестное значение трактуется как 3D.</summary>
    /// <param name="mode">Целевой режим.</param>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool SetViewMode(UniverseMapViewMode mode)
    {
        UniverseMapViewMode next = UniverseMapViewModes.Sanitize(mode);
        if (next == ViewMode)
        {
            return false;
        }

        ViewMode = next;
        return true;
    }

    /// <summary>Задаёт углы объёмного вида (для загрузки сохранённых настроек).</summary>
    /// <param name="yawDegrees">Поворот, градусы; нормализуется в [0; 360).</param>
    /// <param name="pitchDegrees">Наклон, градусы; прижимается к ±<see cref="PitchLimitDegrees"/>.</param>
    public void SetOrientation(double yawDegrees, double pitchDegrees)
    {
        YawDegrees = UniverseMapViewModes.NormalizeYaw(yawDegrees, DefaultYawDegrees);
        PitchDegrees = UniverseMapViewModes.ClampPitch(pitchDegrees, DefaultPitchDegrees);
    }

    /// <summary>
    /// Переключает слой. Последний структурный слой и корень не отключаются —
    /// в этом случае набор остаётся прежним.
    /// </summary>
    /// <param name="layer">Переключаемый слой.</param>
    /// <returns><see langword="true"/>, если набор слоёв изменился.</returns>
    public bool ToggleLayer(UniverseMapLayer layer)
    {
        UniverseMapLayer updated = UniverseMapLayers.Toggle(Layers, layer);
        if (updated == Layers)
        {
            return false;
        }

        Layers = updated;
        InvalidateVisible();
        return true;
    }

    /// <summary>Задаёт набор слоёв целиком (корень включается всегда).</summary>
    /// <param name="layers">Новый набор слоёв.</param>
    public void SetLayers(UniverseMapLayer layers)
    {
        UniverseMapLayer updated = layers | UniverseMapLayer.Universe;
        if (updated == Layers)
        {
            return;
        }

        Layers = updated;
        InvalidateVisible();
    }

    /// <summary>Обновляет строку поиска (без выполнения поиска).</summary>
    /// <param name="query">Новая строка; <see langword="null"/> трактуется как пустая.</param>
    public void SetQuery(string? query)
    {
        Query = query?.Trim() ?? string.Empty;
    }

    /// <summary>Видимые узлы вокруг фокуса для текущего радиуса и слоёв (кэшируется).</summary>
    /// <returns>
    /// Узлы, отсортированные по расстоянию от <see cref="ViewFocusPosition"/>, затем по идентификатору.
    /// Фокус всегда входит в список, если разрешён слоями.
    /// </returns>
    public IReadOnlyList<UniverseNode> VisibleNodes()
    {
        string key = FocusId + "|" + VisibleRadiusLy.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
            + "|" + ((int)Layers).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (_visibleCache is not null && string.Equals(_visibleKey, key, StringComparison.Ordinal))
        {
            return _visibleCache;
        }

        UniverseNode viewFocus = ViewFocus;
        IReadOnlyList<UniverseNode> raw = Level <= UniverseMapLevel.LocalGroup
            ? CollectCoarseNodes(viewFocus)
            : _map.CollectVisible(new UniverseMapView(Level, VisibleRadiusLy, BudgetForLevel(Level)), viewFocus.Id);

        var result = new List<UniverseNode>(raw.Count + 1);
        bool hasFocus = false;
        for (int i = 0; i < raw.Count; i++)
        {
            if (!UniverseMapLayers.IsNodeVisible(Layers, raw[i]))
            {
                continue;
            }

            hasFocus |= string.Equals(raw[i].Id, viewFocus.Id, StringComparison.Ordinal);
            result.Add(raw[i]);
        }

        if (!hasFocus && UniverseMapLayers.IsNodeVisible(Layers, viewFocus))
        {
            result.Insert(0, viewFocus);
        }

        _visibleCache = result;
        _visibleKey = key;
        return result;
    }

    /// <summary>
    /// Набор узлов для крупных масштабов (вселенная, скопления, местные группы): окно карты
    /// строится от центра масштаба вниз на 1–2 уровня иерархии, а не «пятном» вокруг далёкого фокуса.
    /// </summary>
    private IReadOnlyList<UniverseNode> CollectCoarseNodes(UniverseNode viewFocus)
    {
        int depth = Level switch
        {
            UniverseMapLevel.Universe => 3,
            UniverseMapLevel.Clusters => 2,
            _ => 1,
        };

        var result = new List<UniverseNode>(64);
        int limit = Math.Max(1, BudgetForLevel(Level) - 1);
        var seen = new HashSet<string>(StringComparer.Ordinal) { viewFocus.Id };
        var frontier = new List<UniverseNode> { viewFocus };
        Vector3D origin = viewFocus.PositionLy;
        for (int level = 0; level < depth && frontier.Count > 0; level++)
        {
            var next = new List<UniverseNode>();
            for (int i = 0; i < frontier.Count; i++)
            {
                IReadOnlyList<UniverseNode> children = _map.GetChildren(frontier[i]);
                for (int j = 0; j < children.Count; j++)
                {
                    UniverseNode child = children[j];
                    if (!seen.Add(child.Id))
                    {
                        continue;
                    }

                    if (child.Level < Level || child.DistanceTo(origin) > VisibleRadiusLy)
                    {
                        continue;
                    }

                    result.Add(child);
                    next.Add(child);
                    if (result.Count >= limit)
                    {
                        break;
                    }
                }

                if (result.Count >= limit)
                {
                    break;
                }
            }

            frontier = next;
        }

        result.Sort((a, b) =>
        {
            int byDistance = a.DistanceTo(origin).CompareTo(b.DistanceTo(origin));
            return byDistance != 0 ? byDistance : string.CompareOrdinal(a.Id, b.Id);
        });
        return result;
    }

    /// <summary>Сдвигает выбор по списку видимых узлов с закольцовыванием.</summary>
    /// <param name="delta">Шаг: +1 — следующий, −1 — предыдущий.</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectNext(int delta)
    {
        IReadOnlyList<UniverseNode> visible = VisibleNodes();
        if (visible.Count == 0 || delta == 0)
        {
            return false;
        }

        int current = IndexOfSelected(visible);
        int next = current < 0
            ? (delta > 0 ? 0 : visible.Count - 1)
            : ((current + delta) % visible.Count + visible.Count) % visible.Count;
        string id = visible[next].Id;
        if (string.Equals(id, SelectedId, StringComparison.Ordinal))
        {
            return false;
        }

        SelectedId = id;
        return true;
    }

    /// <summary>
    /// Сдвигает выбор по экранному порядку видимых узлов (сверху вниз, слева направо).
    /// </summary>
    /// <param name="delta">Шаг: +1 — следующий, −1 — предыдущий.</param>
    /// <param name="frame">Текущая проекция карты (учитывает поворот, наклон и перспективу).</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    /// <remarks>
    /// Порядок не зависит от порядка обхода карты: сортировка идёт по экранной Y, затем X,
    /// затем ordinal-идентификатору. Поэтому клавиатурный обход одинаков на 3D и 2D и не
    /// «прыгает» между кадрами.
    /// </remarks>
    public bool SelectNextOnScreen(int delta, in UniverseMapFrame frame)
    {
        if (delta == 0)
        {
            return false;
        }

        IReadOnlyList<UniverseNode> visible = VisibleNodes();
        if (visible.Count == 0)
        {
            return false;
        }

        UniverseNode viewFocus = ViewFocus;
        var ordered = new List<(string Id, double X, double Y, double Depth)>(visible.Count);
        for (int i = 0; i < visible.Count; i++)
        {
            UniverseNode node = visible[i];
            (double x, double y, double depth) = frame.Project(node.PositionLy, viewFocus.PositionLy);
            ordered.Add((node.Id, x, y, depth));
        }

        ordered.Sort((a, b) =>
        {
            int byY = a.Y.CompareTo(b.Y);
            if (byY != 0)
            {
                return byY;
            }

            int byX = a.X.CompareTo(b.X);
            if (byX != 0)
            {
                return byX;
            }

            int byDepth = a.Depth.CompareTo(b.Depth);
            return byDepth != 0 ? byDepth : string.CompareOrdinal(a.Id, b.Id);
        });

        int current = -1;
        for (int i = 0; i < ordered.Count; i++)
        {
            if (string.Equals(ordered[i].Id, SelectedId, StringComparison.Ordinal))
            {
                current = i;
                break;
            }
        }

        int next = current < 0
            ? (delta > 0 ? 0 : ordered.Count - 1)
            : ((current + delta) % ordered.Count + ordered.Count) % ordered.Count;
        return Select(ordered[next].Id);
    }

    /// <summary>Выбирает узел по идентификатору, если он существует на карте.</summary>
    /// <param name="nodeId">Идентификатор узла или <see langword="null"/> (снять выбор).</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool Select(string? nodeId)
    {
        string? target = string.IsNullOrEmpty(nodeId) ? null : nodeId;
        if (target is not null && _map.GetNode(target) is null)
        {
            return false;
        }

        if (string.Equals(target, SelectedId, StringComparison.Ordinal))
        {
            return false;
        }

        SelectedId = target;
        return true;
    }

    /// <summary>
    /// Выбирает узел по экранной точке карты (hit-test маркеров). Ничья разрешается детерминированно:
    /// ближайший маркер, затем ближний по глубине, затем ordinal-идентификатор.
    /// </summary>
    /// <param name="x">Координата X в логическом кадре, пиксели.</param>
    /// <param name="y">Координата Y в логическом кадре, пиксели.</param>
    /// <param name="frame">Текущая проекция карты.</param>
    /// <param name="slackPixels">Запас попадания вокруг маркера, пиксели.</param>
    /// <returns><see langword="true"/>, если под указателем есть узел и выбор изменился.</returns>
    public bool SelectAt(double x, double y, in UniverseMapFrame frame, double slackPixels = UniverseMapHitTest.HitSlackPixels)
        => HitTestAt(x, y, frame, slackPixels) is { } id && Select(id);

    /// <summary>
    /// Находит узел под экранной точкой без изменения выбора (например, для подсветки наведения).
    /// </summary>
    /// <param name="x">Координата X в логическом кадре, пиксели.</param>
    /// <param name="y">Координата Y в логическом кадре, пиксели.</param>
    /// <param name="frame">Текущая проекция карты.</param>
    /// <param name="slackPixels">Запас попадания вокруг маркера, пиксели.</param>
    /// <returns>Идентификатор узла или <see langword="null"/>, если под указателем пусто.</returns>
    public string? HitTestAt(double x, double y, in UniverseMapFrame frame, double slackPixels = UniverseMapHitTest.HitSlackPixels)
    {
        UniverseNode viewFocus = ViewFocus;
        IReadOnlyList<UniverseNode> visible = VisibleNodes();
        var points = new List<UniverseMapScreenPoint>(visible.Count);
        for (int i = 0; i < visible.Count; i++)
        {
            UniverseNode node = visible[i];
            (double sx, double sy, double depth) = frame.Project(node.PositionLy, viewFocus.PositionLy);
            points.Add(new UniverseMapScreenPoint(
                node.Id,
                sx,
                sy,
                UniverseMapMarkers.RadiusPixels(node, frame, depth),
                depth));
        }

        int index = UniverseMapHitTest.Pick(points, x, y, slackPixels);
        return index >= 0 ? points[index].NodeId : null;
    }

    /// <summary>
    /// Ищет узлы по имени или каноническому идентификатору среди видимых узлов, детей и соседей фокуса.
    /// </summary>
    /// <param name="query">Строка поиска; пустая даёт пустой результат.</param>
    /// <param name="maxCount">Максимальное число результатов (не меньше 1).</param>
    /// <returns>
    /// Совпадения: точное имя, затем имя с начала, затем вхождение; при равенстве — более крупный
    /// уровень, затем ordinal-идентификатор. Поиск по всей карте (полный индекс) — отдельная фаза.
    /// </returns>
    public IReadOnlyList<UniverseNode> Search(string? query, int maxCount = DefaultSearchLimit)
    {
        string text = query?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return Array.Empty<UniverseNode>();
        }

        var candidates = new List<UniverseNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void AddCandidate(UniverseNode? node)
        {
            if (node is not null && seen.Add(node.Id))
            {
                candidates.Add(node);
            }
        }

        if (UniverseNodeId.TryParse(text, out UniverseNodeAddress? address) && address is not null)
        {
            AddCandidate(_map.GetNode(text));
        }

        IReadOnlyList<UniverseNode> visible = VisibleNodes();
        for (int i = 0; i < visible.Count; i++)
        {
            AddCandidate(visible[i]);
        }

        if (Focus is { } focus)
        {
            // Обход иерархии вниз от фокуса: поиск должен находить не только видимые узлы,
            // но и то, что лежит на 2–3 уровня ниже (например, галактики из корня вселенной).
            var queue = new Queue<UniverseNode>();
            var expanded = new HashSet<string>(StringComparer.Ordinal) { focus.Id };
            queue.Enqueue(focus);
            int depth = 0;
            int guard = 0;
            while (queue.Count > 0 && depth < SearchDepth && guard < SearchNodeLimit)
            {
                int layer = queue.Count;
                for (int i = 0; i < layer && guard < SearchNodeLimit; i++)
                {
                    UniverseNode current = queue.Dequeue();
                    IReadOnlyList<UniverseNode> children = _map.GetChildren(current);
                    for (int j = 0; j < children.Count && guard < SearchNodeLimit; j++)
                    {
                        UniverseNode child = children[j];
                        guard++;
                        AddCandidate(child);
                        if (expanded.Add(child.Id))
                        {
                            queue.Enqueue(child);
                        }
                    }
                }

                depth++;
            }

            IReadOnlyList<UniverseNode> neighbors = _map.GetNeighbors(focus);
            for (int i = 0; i < neighbors.Count; i++)
            {
                AddCandidate(neighbors[i]);
            }
        }

        var matches = new List<(UniverseNode Node, int Rank)>();
        for (int i = 0; i < candidates.Count; i++)
        {
            UniverseNode node = candidates[i];
            int rank;
            if (string.Equals(node.Name, text, StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.Id, text, StringComparison.OrdinalIgnoreCase))
            {
                rank = 0;
            }
            else if (node.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            {
                rank = 1;
            }
            else if (node.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            {
                rank = 2;
            }
            else
            {
                continue;
            }

            matches.Add((node, rank));
        }

        matches.Sort((a, b) =>
        {
            int byRank = a.Rank.CompareTo(b.Rank);
            if (byRank != 0)
            {
                return byRank;
            }

            int byLevel = a.Node.Level.CompareTo(b.Node.Level);
            return byLevel != 0 ? byLevel : string.CompareOrdinal(a.Node.Id, b.Node.Id);
        });

        int limit = maxCount < 1 ? 1 : maxCount;
        if (matches.Count > limit)
        {
            matches.RemoveRange(limit, matches.Count - limit);
        }

        var result = new UniverseNode[matches.Count];
        for (int i = 0; i < matches.Count; i++)
        {
            result[i] = matches[i].Node;
        }

        return result;
    }

    /// <summary>Строит проекцию для квадратной области карты в логическом кадре.</summary>
    /// <param name="centerX">Центр области по X, пиксели.</param>
    /// <param name="centerY">Центр области по Y, пиксели.</param>
    /// <param name="sizePixels">Сторона области, пиксели.</param>
    /// <returns>Проекция с текущими углами, радиусом и панорамой.</returns>
    public UniverseMapFrame CreateFrame(double centerX, double centerY, double sizePixels) => new(
        centerX,
        centerY,
        sizePixels,
        VisibleRadiusLy,
        ProjectionYawDegrees,
        ProjectionPitchDegrees,
        PanXPixels,
        PanYPixels,
        PerspectiveDepthLy);

    /// <summary>Типовой бюджет узлов для уровня (ограничение отрисовки и выборки).</summary>
    /// <param name="level">Уровень детализации.</param>
    /// <returns>Максимальное число узлов в выборке.</returns>
    public static int BudgetForLevel(UniverseMapLevel level) => level switch
    {
        UniverseMapLevel.Universe => UniverseBudget,
        UniverseMapLevel.Clusters => UniverseBudget,
        UniverseMapLevel.LocalGroup => UniverseBudget,
        UniverseMapLevel.Galaxy => UniverseBudget,
        UniverseMapLevel.LocalStars => LocalStarsBudget,
        UniverseMapLevel.System => SystemBudget,
        _ => UniverseBudget,
    };

    /// <summary>Возвращает позицию фокуса в абсолютных координатах карты или нулевую точку.</summary>
    /// <returns>Позиция фокусного узла, св. лет.</returns>
    public Vector3D FocusPosition => Focus?.PositionLy ?? Vector3D.Zero;

    private int IndexOfSelected(IReadOnlyList<UniverseNode> visible)
    {
        if (string.IsNullOrEmpty(SelectedId))
        {
            return -1;
        }

        for (int i = 0; i < visible.Count; i++)
        {
            if (string.Equals(visible[i].Id, SelectedId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private void InvalidateVisible()
    {
        _visibleCache = null;
        _visibleKey = string.Empty;
    }
}