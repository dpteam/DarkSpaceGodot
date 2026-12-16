using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Menus;

namespace DarkSpace.Gameplay.Ship;

// Phase 1A: адаптер бесшовного мира (DarkSpace.Core.Seamless) в полёте SystemFlightView.
// Владеет графом якорей системы (звезда, планеты, станция, корабль; док/отстыковка),
// floating origin по полосам масштаба O/P/L, LOD-политикой, планировщиком стриминга и
// качеством мира из SettingsStore.Current.WorldQuality (с безопасным фолбэком).
// Golden, SimulationSnapshot, сеть и физика не меняются: входные данные берутся из готового
// SimulationSnapshot и StarSystemModel, а наружу отдаются только позиции/видимость для рендера.
public partial class SystemFlightView
{
    private const string SeamlessLogCategory = "SeamlessFlight";

    private SeamlessQualityBinding? _seamlessQuality;
    private SeamlessFlightRig? _seamlessWorld;
    private Vector3D[] _seamlessBodyPositions = Array.Empty<Vector3D>();
    private Vector3D _seamlessFocusShipAu;

    /// <summary>Привязка качества мира; до <see cref="SetupSeamlessWorld"/> — безопасный фолбэк.</summary>
    private SeamlessQualityBinding SeamlessQuality => _seamlessQuality ?? LoadSeamlessQuality();

    /// <summary>
    /// Создаёт адаптер бесшовного мира для текущей системы: читает качество мира (с фолбэком),
    /// строит якоря звезды/планет/станции/корабля и планировщик стриминга. Вызывается из <c>_Ready</c>
    /// до <see cref="BuildScene"/>, чтобы шейдер неба и пыль уже использовали эффективные настройки.
    /// </summary>
    private void SetupSeamlessWorld()
    {
        SeamlessQualityBinding quality = SeamlessQuality;
        _seamlessQuality = quality;
        int bodyCount = _model.BodyCount;
        _seamlessBodyPositions = new Vector3D[bodyCount];
        var radii = new double[bodyCount];
        for (int i = 0; i < bodyCount; i++)
        {
            radii[i] = _model.BodyRadius(i);
        }

        _seamlessWorld = new SeamlessFlightRig(new SeamlessFlightRigOptions
        {
            StarRadiusAu = _model.StarRadius,
            StationRadiusAu = _model.StationRadius,
            HasStation = _model.HasStation,
            StationHostBodyIndex = _model.Station?.HostBodyIndex ?? -1,
            BodyRadiiAu = radii,
            // Радиус корабля для LOD/стриминга — половина физической длины корпуса (10 м), а не 50 м.
            ShipRadiusAu = SeamlessUnits.KilometersToAu(CosmicScale.ShipLengthKm * 0.5),
            Quality = quality,
        });

        Log.Info(
            SeamlessLogCategory,
            $"Phase 1A: пресет {quality.Preset} ({(quality.SettingsAvailable ? "настройки" : "фолбэк")}), "
            + $"LowSpec={quality.LowSpec}, пыль={quality.DustParticleCount(PlatformProfile.LowSpec)}, "
            + $"звёзды={quality.StarDensity(PlatformProfile.LowSpec):0.0000}, LOD={quality.LodDetailScale:0.00}, "
            + $"дальность объектов={quality.ObjectCullDistanceAu(100.0):0.#} а.е., якорей={_seamlessWorld.Graph.AnchorCount}.");
    }

    /// <summary>Читает <c>SettingsStore.Current.WorldQuality</c> с безопасным фолбэком при недоступности.</summary>
    private static SeamlessQualityBinding LoadSeamlessQuality()
    {
        try
        {
            WorldQualitySettings? settings = SettingsStore.Current.WorldQuality;
            return SeamlessQualityBinding.Get(settings, PlatformProfile.LowSpec);
        }
        catch (Exception ex)
        {
            Log.Warning(
                SeamlessLogCategory,
                $"Настройки качества мира недоступны ({ex.GetType().Name}: {ex.Message}); используется пресет по умолчанию.");
            return SeamlessQualityBinding.Fallback(PlatformProfile.LowSpec);
        }
    }

    /// <summary>
    /// Синхронизирует адаптер с текущим снимком мира: якоря, floating origin полосы, LOD,
    /// план стриминга. Вызывается в начале <see cref="UpdateScene"/> до расстановки узлов.
    /// </summary>
    /// <param name="s">Интерполированный снимок мира (как и раньше — источник позиций тел).</param>
    /// <param name="band">Полоса масштаба текущего кадра (O/P/L).</param>
    private void StepSeamlessWorld(SimulationSnapshot s, FlightRenderBand band)
    {
        SeamlessFlightRig? rig = _seamlessWorld;
        _seamlessFocusShipAu = s.Position;
        if (rig is null)
        {
            return;
        }

        int bodyCount = _model.BodyCount;
        if (_seamlessBodyPositions.Length != bodyCount)
        {
            _seamlessBodyPositions = new Vector3D[bodyCount];
        }

        double time = s.SimTime;
        for (int i = 0; i < bodyCount; i++)
        {
            _seamlessBodyPositions[i] = _model.BodyPosition(i, time);
        }

        bool hasStation = _model.HasStation;
        var input = new SeamlessFlightFrameInput(
            TimeSeconds: time,
            ShipPositionAu: s.Position,
            ShipVelocityAuPerSec: s.Velocity,
            ShipOrientation: s.Orientation,
            StarPositionAu: Vector3D.Zero,
            BodyPositionsAu: _seamlessBodyPositions,
            StationPositionAu: hasStation ? _model.StationPosition(time) : Vector3D.Zero,
            StationPresent: hasStation,
            Docked: s.DockedStation,
            Band: ToSeamlessBand(band));
        rig.Update(in input);
    }

    /// <summary>Переводит полосу рендера полёта в полосу масштаба бесшовного мира.</summary>
    private static SeamlessScaleBand ToSeamlessBand(FlightRenderBand band) => band switch
    {
        FlightRenderBand.Orbit => SeamlessScaleBand.System,
        FlightRenderBand.Planet => SeamlessScaleBand.Planetary,
        _ => SeamlessScaleBand.Local,
    };

    /// <summary>
    /// Позиция объекта в системе отсчёта камеры-в-фокусе (корабль в начале координат), а.е.:
    /// <c>AbsoluteRenderAu(pos) − FocusRenderAu</c> из перебазированного floating origin адаптера.
    /// </summary>
    /// <param name="systemPositionAu">Системная позиция объекта (double, а.е.).</param>
    private Vector3D SeamlessRenderAu(Vector3D systemPositionAu)
        => _seamlessWorld is { HasState: true } rig
            ? rig.FocusRelativeAu(systemPositionAu)
            : systemPositionAu - _seamlessFocusShipAu;

    /// <summary>Единиц рендера на 1 а.е. текущей полосы (из адаптера; совпадает с <see cref="FlightScaleBands"/>).</summary>
    /// <param name="band">Полоса масштаба кадра.</param>
    private double SeamlessUnitsPerAu(FlightRenderBand band)
        => _seamlessWorld is { HasState: true } rig && rig.CurrentBand == ToSeamlessBand(band)
            ? rig.UnitsPerAu
            : FlightScaleBands.UnitsPerAu(band);

    /// <summary>Видимость планеты/луны по LOD-политике и дальности объектов адаптера.</summary>
    /// <param name="bodyIndex">Индекс тела в модели системы.</param>
    private bool SeamlessBodyVisible(int bodyIndex)
        => _seamlessWorld is not { HasState: true } rig || rig.IsBodyVisible(bodyIndex);

    /// <summary>Видимость станции по LOD-политике и дальности объектов адаптера.</summary>
    private bool SeamlessStationVisible
        => _seamlessWorld is not { HasState: true } rig || rig.IsStationVisible;
}
