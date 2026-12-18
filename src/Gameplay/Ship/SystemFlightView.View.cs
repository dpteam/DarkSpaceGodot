using System;
using DarkSpace.Core.Cameras;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay.Cameras;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Вид корабля в полёте (issue #3): Z/Share переключает кабину и внешнюю камеру. Мир, симуляция
// и снимки не меняются — это только представление в той же непрерывной сцене: камера плавно
// отъезжает за корму, процедурная модель «Утренней Звезды» проявляется, рама кокпита гаснет.
public partial class SystemFlightView
{
    // Ambient-подъём внешней модели: штатные 0.14 превращают корабль на фоне космоса в чёрный
    // силуэт, поэтому витринный корпус светится чуть сильнее (максимум шейдера — 0.35).
    private const float ChaseShipAmbientFill = 0.34f;

    // Внешняя модель — та же «Утренняя Звезда», что стоит у станции и в интерьере: один корабль
    // во всех видах, без отдельных ассетов и сцен.
    private FlightViewCameraModel _flightView = new();
    private Node3D? _flightChaseShip;
    private DockedShipModel? _flightChaseShipModel;
    // База FOV без добавки внешнего вида: хранится отдельно, чтобы не суммировать kick каждый кадр.
    private float _flightViewBaseFov = BaseFov;

    /// <summary>
    /// Готовит внешний вид корабля: читает сохранённый выбор из настроек и создаёт процедурную
    /// модель под камерой. Вызывается после <c>BuildScene</c>, когда камера уже в дереве.
    /// </summary>
    private void SetupFlightView()
    {
        _flightView = new FlightViewCameraModel();
        _flightView.SetMode(FlightViewPreferences.Recall());
        _flightView.SnapToMode();

        var holder = new Node3D { Name = "FlightChaseShip", Visible = false };
        AddChild(holder);
        DockedShipModel model = DockedShipModel.Create(includeNameLabel: false);
        // Нос модели направлен вдоль -X; поворачиваем в -Z (вперёд корабля в полёте).
        model.Root.RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f);
        holder.AddChild(model.Root);
        // Корпус — тот же пресет Base+Specular, что у станции и пристыкованного корабля.
        FlightMaterialTheme.ApplyToNamed(
            model.Root,
            DockedShipHullParts,
            FlightSurfaceKind.ShipHull,
            FlightQuality.LowSpecShaders,
            _worldSeed);
        // Корпус получает собственный ambient-подъём: стандартный 0.14 для внешней модели на
        // фоне чёрного космоса читается как «чёрный силуэт», а копия материала не трогает
        // пристыкованный корабль у станции.
        BrightenChaseShip(model.Root);
        _flightChaseShip = holder;
        _flightChaseShipModel = model;
        Log.Info("SystemFlightView", $"Вид корабля готов: {_flightView.Mode} (из настроек).");
    }

    /// <summary>
    /// Переключает вид корабля в полёте и запоминает выбор в настройках. Камера поедет плавно:
    /// сама смена режима лишь задаёт цель, кадр догоняет её в <see cref="FlightViewCameraModel.Advance"/>.
    /// </summary>
    private void ToggleFlightView()
    {
        _flightView.Toggle();
        FlightViewPreferences.Remember(_flightView.Mode);
        bool external = _flightView.Mode == FlightViewMode.External;
        ShowMessage(
            (external ? "ВИД СНАРУЖИ" : "ВИД ИЗ КАБИНЫ")
            + Controls.Format(external ? " · {ship_view} — в кабину" : " · {ship_view} — снаружи"));
        Controls.Vibrate(0.12f, 0.06f, 0.06f);
        Log.Info("SystemFlightView", $"Вид корабля переключён: {_flightView.Mode}.");
    }

    /// <summary>
    /// Обрабатывает нажатие вида в полёте: в посадке/доке внешняя камера недоступна, поэтому
    /// показываем причину, а режим не трогаем (симуляция и снимок остаются прежними).
    /// </summary>
    /// <param name="latest">Последний снимок мира (может быть <see langword="null"/> на старте).</param>
    /// <param name="landingActive">Идёт ли посадка/взлёт.</param>
    private void HandleFlightViewInput(SimulationSnapshot? latest, bool landingActive)
    {
        if (!Controls.PressedOnce(InputAction.FlightView))
        {
            return;
        }

        if (landingActive)
        {
            ShowMessage("ВИД КОРАБЛЯ НЕДОСТУПЕН В ПОСАДКЕ");
            return;
        }

        if (latest?.DockedStation == true)
        {
            ShowMessage("ВИД КОРАБЛЯ НЕДОСТУПЕН В ДОКЕ");
            return;
        }

        ToggleFlightView();
    }

    /// <summary>
    /// Прячет внешнюю модель корабля (интерьер, хаб станции, фото, поверхность, кабина).
    /// </summary>
    private void HideFlightChaseShip()
    {
        if (_flightChaseShip is not null)
        {
            _flightChaseShip.Visible = false;
        }
    }

    /// <summary>
    /// Поднимает ambient-подъём шейдеров корпуса у витринной модели (копии материалов, чтобы не
    /// менять пристыкованный корабль у станции и интерьер).
    /// </summary>
    /// <param name="node">Корень модели.</param>
    private static void BrightenChaseShip(Node node)
    {
        if (node is MeshInstance3D mesh && mesh.MaterialOverride is ShaderMaterial shader)
        {
            var copy = (ShaderMaterial)shader.Duplicate();
            copy.SetShaderParameter("ambient_fill", ChaseShipAmbientFill);
            mesh.MaterialOverride = copy;
        }

        foreach (Node child in node.GetChildren())
        {
            BrightenChaseShip(child);
        }
    }

    /// <summary>
    /// Шаг перехода вида. Камера/модель обновляются в <see cref="UpdateCamera"/>, но сам переход
    /// живёт по кадровому времени и не зависит от тиков симуляции: снимок мира не меняется.
    /// </summary>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void AdvanceFlightView(double delta)
    {
        _flightView.Advance(delta);
    }

    /// <summary>
    /// Применяет камеру внешнего вида поверх кабинной: смещает глаз за корму и вверх, наклоняет
    /// взгляд к кораблю и возвращает кадр перехода. Для посадки/дока возвращает кабинный кадр.
    /// </summary>
    /// <param name="snapshot">Снимок мира (нужен для фазы посадки и дока).</param>
    /// <param name="nearUnits">Ближняя плоскость камеры в единицах текущей полосы.</param>
    /// <param name="dockedView">Камера сейчас смотрит на станцию с отходом.</param>
    private FlightViewPose ResolveFlightViewPose(SimulationSnapshot snapshot, double nearUnits, bool dockedView)
    {
        bool allowExternal = !dockedView
            && snapshot.Landing.Phase == LandingPhase.None
            && !snapshot.Destroyed
            && !_surfaceWalking
            && !_interiorOpen
            && !_dockedHubOpen
            && !_photoOpen
            && _currentBand != FlightRenderBand.Landing;
        if (!allowExternal)
        {
            return default;
        }

        // В O-полосе 1 единица = 1 а.е., в P/L — 1 км: длина корпуса переводится в единицы полосы.
        double unitsPerKm = _currentBand == FlightRenderBand.Orbit ? 1.0 / FlightScaleBands.AuKm : 1.0;
        double shipLengthUnits = CosmicScale.ShipLengthKm * unitsPerKm;
        double distance = FlightViewCameraModel.ExternalDistance(shipLengthUnits, nearUnits);
        return _flightView.Pose(distance);
    }

    /// <summary>
    /// Ставит процедурную «Утреннюю Звезду» в центр сцены (корабль — начало координат полёта)
    /// и масштабирует её так, чтобы силуэт читался в любой полосе масштаба. Скрыта в кабине,
    /// в посадке, доке, интерьере и фоторежиме.
    /// </summary>
    /// <param name="snapshot">Снимок мира (для мигания ходовых огней по времени).</param>
    /// <param name="shipForward">Направление носа в осях сцены.</param>
    /// <param name="up">Верх корабля в осях сцены.</param>
    /// <param name="pose">Текущий кадр перехода вида.</param>
    /// <param name="nearUnits">Ближняя плоскость камеры в единицах полосы.</param>
    /// <param name="enabled">Разрешён ли внешний вид в этой ситуации.</param>
    private void UpdateFlightChaseShip(
        SimulationSnapshot snapshot,
        Vector3 shipForward,
        Vector3 up,
        FlightViewPose pose,
        double nearUnits,
        bool enabled)
    {
        if (_flightChaseShip is null)
        {
            return;
        }

        if (!enabled || !pose.ShowHull || _currentBand == FlightRenderBand.Landing)
        {
            HideFlightChaseShip();
            return;
        }

        double unitsPerKm = _currentBand == FlightRenderBand.Orbit ? 1.0 / FlightScaleBands.AuKm : 1.0;
        double shipLengthUnits = CosmicScale.ShipLengthKm * unitsPerKm;
        double distance = FlightViewCameraModel.ExternalDistance(shipLengthUnits, nearUnits);
        float physicalScale = (float)(CosmicScale.DockedShipModelScaleKmPerUnit * unitsPerKm);
        float scale = (float)FlightViewCameraModel.HullScale(
            distance,
            physicalScale,
            CosmicScale.DockedShipModelLengthUnits);
        Vector3 forward = shipForward.LengthSquared() > 1e-10f ? shipForward.Normalized() : Vector3.Forward;
        Basis basis = Basis.LookingAt(forward, up.LengthSquared() > 1e-10f ? up.Normalized() : Vector3.Up);
        _flightChaseShip.Transform = new Transform3D(basis.Scaled(Vector3.One * scale), Vector3.Zero);
        _flightChaseShip.Visible = true;

        if (_flightChaseShipModel is not null)
        {
            // Ходовые огни мигают по игровым секундам: детерминированно и без Random.
            double time = snapshot.SimTime;
            var lights = _flightChaseShipModel.BlinkLights;
            for (int i = 0; i < lights.Count; i++)
            {
                float pulse = Math.Sin((time * 2.6) + (i * 1.7)) > -0.1 ? 1.0f : 0.35f;
                lights[i].Scale = Vector3.One * pulse;
            }
        }
    }
}