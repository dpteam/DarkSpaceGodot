using System;
using System.IO;
using System.Threading.Tasks;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Intro;
using DarkSpace.UI.Guide;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Главное меню игры с процедурным фоном в стиле SpaceEngine.
/// </summary>
/// <remarks>
/// Фон рисуется шейдером <c>assets/shaders/planet_background.gdshader</c>. Планета, система
/// и цветовая палитра выбираются процедурно: каждый запуск/обновление берёт случайную
/// звёздную систему из вселенной и генерирует планету, а её тип определяет вид фона.
/// Никаких растровых ассетов не используется — всё считает GPU.
/// </remarks>
public partial class MainMenu : Control
{
    private const float SpinSpeed = 0.05f;
    private const string GameScene = "res://src/Gameplay/Ship/SystemFlightView.tscn";
    private const string IntroScene = "res://src/Gameplay/Intro/StationIntroView.tscn";
    private const string SettingsPanelScene = "res://src/UI/Menus/SettingsPanel.tscn";
    private const string GuidePanelScene = "res://src/UI/Guide/GuidePanel.tscn";
    private const string StatusHints = "↑↓ выбор · Enter подтвердить · H — путеводитель";

    private ColorRect _background = null!;
    private ShaderMaterial _material = null!;
    private MenuTitle _title = null!;
    private MenuStatusBar _statusBar = null!;
    private SettingsPanel _settingsPanel = null!;
    private GuidePanel _guidePanel = null!;
    private WarpOverlay _warp = null!;
    private Button _continueButton = null!;
    private StationIntroView? _intro;

    /// <summary>Сид, из которого сгенерирован текущий фон меню.</summary>
    private ulong _backgroundSeed;

    private float _aspect = 1.6f;

    /// <inheritdoc />
    public override void _Ready()
    {
        Log.AddSink(new GodotLogSink());

        // Рандомизируем глобальный ГПСЧ, чтобы фон/«новая игра» отличались между запусками.
        GD.Randomize();

        GameContext.SaveDirectory = ProjectSettings.GlobalizePath("user://saves");

        Theme = PsxMenuTheme.Create();

        _background = GetNode<ColorRect>("Background");
        _material = (ShaderMaterial)_background.Material;
        _title = GetNode<MenuTitle>("Layout/Title");
        _statusBar = GetNode<MenuStatusBar>("StatusBar");
        _continueButton = GetNode<Button>("Layout/Menu/ContinueButton");

        _settingsPanel = GD.Load<PackedScene>(SettingsPanelScene).Instantiate<SettingsPanel>();
        AddChild(_settingsPanel);

        _guidePanel = GD.Load<PackedScene>(GuidePanelScene).Instantiate<GuidePanel>();
        _guidePanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_guidePanel);

        // Постоянный autoload-оверлей перехода (переживает смену сцены под непрозрачным порталом).
        _warp = GetNode<WarpOverlay>("/root/WarpOverlay");

        WireButtons();

        _statusBar.SetHints(StatusHints);
        _statusBar.SetText(string.Empty, animate: false);
        UpdateContinueAvailability();

        _title.Title = "DARK SPACE";

        RefreshBackground();
        Log.Info("MainMenu", "Главное меню загружено.");

        GetNode<Button>("Layout/Menu/NewGameButton").CallDeferred(Control.MethodName.GrabFocus);
    }

    private void WireButtons()
    {
        GetNode<Button>("Layout/Menu/NewGameButton").Pressed += OnNewGame;
        _continueButton.Pressed += OnContinue;
        GetNode<Button>("Layout/Menu/GuideButton").Pressed += OnGuide;
        GetNode<Button>("Layout/Menu/SettingsButton").Pressed += OnSettings;
        GetNode<Button>("Layout/Menu/QuitButton").Pressed += () =>
        {
            if (!_warp.IsTransitioning)
            {
                GetTree().Quit();
            }
        };

        _settingsPanel.SpinToggled += on => _material.SetShaderParameter("spin_speed", on ? SpinSpeed : 0.0f);
        _settingsPanel.StarsToggled += on => _material.SetShaderParameter("star_amount", on ? 1.0f : 0.0f);
        _settingsPanel.RerollRequested += RefreshBackground;
    }

    private void OnSettings()
    {
        if (_warp.IsTransitioning || _intro != null)
        {
            return;
        }

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
        }
        else
        {
            _guidePanel.Close();
            _settingsPanel.Open();
        }
    }

    private void OnGuide()
    {
        if (_warp.IsTransitioning || _intro != null)
        {
            return;
        }

        if (_guidePanel.IsOpen)
        {
            _guidePanel.Close();
            return;
        }

        if (_settingsPanel.IsOpen)
        {
            _settingsPanel.Close();
        }

        _guidePanel.Open();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        // Пока играет 3D-интро, весь ввод забирает StationIntroView; меню не вмешивается.
        if (_intro != null || !_guidePanel.IsOpen || _warp.IsTransitioning)
        {
            return;
        }

        // Пока открыт путеводитель, клавиатура принадлежит ему: гасим ввод до GUI,
        // чтобы Enter/Space не нажимали кнопки меню под панелью.
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode is Key.H or Key.F1 or Key.Escape)
            {
                _guidePanel.Close();
            }
            else
            {
                _guidePanel.HandleKey(key.Keycode);
            }

            GetViewport().SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        Vector2 size = GetViewportRect().Size;
        float aspect = size.Y > 0 ? size.X / size.Y : 1.6f;
        if (Mathf.Abs(aspect - _aspect) > 0.001f)
        {
            _aspect = aspect;
            _material.SetShaderParameter("aspect", _aspect);
            _material.SetShaderParameter("planet_center", new Vector2(_aspect * 0.28f, 0.0f));
        }
    }

    private void OnNewGame()
    {
        if (_warp.IsTransitioning || _guidePanel.IsOpen || _settingsPanel.IsOpen || _intro != null)
        {
            return;
        }

        ulong seed = ((ulong)GD.Randi() << 32) ^ GD.Randi();
        GameContext.StartNew(seed);
        (string stationName, PlanetType planetType) = ResolveIntroPlace(seed);
        StartIntro(seed, stationName, planetType);
    }

    /// <summary>
    /// Определяет станцию и планету для 3D-интро детерминированно из сида новой сессии:
    /// первая система галактики 0 со станцией (та же, с которой стартует <c>SystemFlightView</c>).
    /// </summary>
    private static (string StationName, PlanetType PlanetType) ResolveIntroPlace(ulong worldSeed)
    {
        try
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            for (int s = 0; s < galaxy.StarCount; s++)
            {
                StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, s);
                if (!system.HasStation)
                {
                    continue;
                }

                var model = new StarSystemModel(system);
                if (model.Station is { } station && model.BodyCount > 0)
                {
                    int host = Math.Clamp(station.HostBodyIndex, 0, model.BodyCount - 1);
                    return (station.Name, model.Body(host).Planet.Type);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning("MainMenu", $"Не удалось подобрать место для интро: {ex.Message}");
        }

        return (StationIntroView.FallbackStationName, PlanetType.Desert);
    }

    private void StartIntro(ulong seed, string stationName, PlanetType planetType)
    {
        var scene = GD.Load<PackedScene>(IntroScene);
        _intro = scene.Instantiate<StationIntroView>();
        _intro.Name = "StationIntro";
        _intro.AutoStartOnReady = false;
        AddChild(_intro);

        // 3D-интро рисуется в корневой viewport под 2D-канвасом меню, поэтому прячем фон/меню/статус.
        SetMenuVisualsVisible(false);
        _intro.Begin(
            worldSeed: seed,
            stationName: stationName,
            planetType: planetType,
            onComplete: OnIntroComplete,
            onCancel: OnIntroCancelled,
            crewCount: 1);
        Log.Info("MainMenu", $"Запуск 3D-интро: станция «{stationName}», планета {planetType}, сид 0x{seed:X16}.");
    }

    private void OnIntroComplete()
    {
        // Интро закончилось чёрным кадром (или Skip): меню остаётся скрытым, кадр втягивается порталом,
        // под непрозрачным порталом открывается полёт.
        FreeIntro();
        if (_warp.IsTransitioning)
        {
            SetMenuVisualsVisible(true);
            return;
        }

        ChangeSceneWithWarp(GameScene);
    }

    private void OnIntroCancelled()
    {
        // Esc в интро — отмена «Новой игры»: возвращаем меню без смены сцены.
        FreeIntro();
        SetMenuVisualsVisible(true);
        GetNode<Button>("Layout/Menu/NewGameButton").CallDeferred(Control.MethodName.GrabFocus);
        Log.Info("MainMenu", "3D-интро отменено игроком.");
    }

    private void FreeIntro()
    {
        if (_intro is null)
        {
            return;
        }

        _intro.QueueFree();
        _intro = null;
    }

    private void SetMenuVisualsVisible(bool visible)
    {
        GetNode<CanvasItem>("Background").Visible = visible;
        GetNode<CanvasItem>("Layout").Visible = visible;
        GetNode<CanvasItem>("StatusBar").Visible = visible;
    }

    private void ChangeSceneWithWarp(string scenePath)
    {
        if (_warp.IsTransitioning)
        {
            return;
        }

        // Кадр меню втягивается в портал, под непрозрачным порталом меняется сцена,
        // затем портал раскрывает уже игровой экран.
        _warp.ChangeSceneAbsorb(scenePath, WarpOverlay.DefaultAbsorb, WarpOverlay.DefaultHold, WarpOverlay.DefaultRelease);
    }

    private void OnContinue()
    {
        if (_warp.IsTransitioning || _guidePanel.IsOpen || _settingsPanel.IsOpen || _intro != null)
        {
            return;
        }

        _ = ContinueAsync();
    }

    private async Task ContinueAsync()
    {
        // Сразу втягиваем меню в портал: загрузка идёт, пока портал держится непрозрачным.
        _warp.BeginAbsorb(WarpOverlay.DefaultAbsorb);

        var session = GameContext.GetOrCreate();
        SaveLoadResult result = await session.SaveManager.LoadAsync();

        if (result.Status is SaveLoadStatus.Loaded or SaveLoadStatus.Recovered && result.Save is { } save)
        {
            while (_warp.IsPlaying && !_warp.IsOpaque)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            GameContext.StartNew(save.World.WorldSeed);
            Log.Info("MainMenu", $"Продолжение игры. Игрок «{save.Metadata.PlayerName}».");
            if (!_warp.SwapSceneAndRelease(GameScene, WarpOverlay.DefaultRelease))
            {
                _warp.Release(WarpOverlay.DefaultRelease);
            }
        }
        else
        {
            Log.Warning("MainMenu", $"Не удалось продолжить игру: {result.Status} / {result.Error}");
            _warp.Release(0.2f);
        }
    }

    private void UpdateContinueAvailability()
    {
        string savePath = Path.Combine(GameContext.SaveDirectory, SaveManager.SaveFileName);
        _continueButton.Disabled = !File.Exists(savePath);
    }

    /// <summary>
    /// Заново генерирует фон: выбирает случайную звёздную систему текущей вселенной,
    /// генерирует планету и задаёт параметры шейдера.
    /// </summary>
    public void RefreshBackground()
    {
        _backgroundSeed = ((ulong)GD.Randi() << 32) ^ GD.Randi();
        var rng = new DeterministicRandom(_backgroundSeed);

        ulong worldSeed = GameContext.GetOrCreate().WorldSeed;
        int galaxyIndex = rng.NextInt(0, GalaxyGenerator.MaxGalaxyCount);
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
        int systemIndex = rng.NextInt(0, galaxy.StarCount);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
        int planetIndex = rng.NextInt(0, system.PlanetCount);
        PlanetData planet = PlanetGenerator.GeneratePlanet(system, planetIndex);

        ApplyPlanet(planet);
        _statusBar.SetText(
            $"Система «{system.Name}» · {planet.Name} · {planet.Type} · сигнал 0x{planet.Seed & 0xFFFFFF:X6}");
        Log.Info("MainMenu", $"Фон меню: {system.Name} / {planet.Name} ({planet.Type}).");
    }

    private void ApplyPlanet(PlanetData planet)
    {
        PlanetVisuals.Palette palette = PlanetVisuals.For(planet.Type);

        _material.SetShaderParameter("aspect", _aspect);
        _material.SetShaderParameter("planet_center", new Vector2(_aspect * 0.28f, 0.0f));
        _material.SetShaderParameter("planet_radius", 0.33f);
        _material.SetShaderParameter("color_deep", ToVec3(palette.Deep));
        _material.SetShaderParameter("color_land", ToVec3(palette.Land));
        _material.SetShaderParameter("color_high", ToVec3(palette.High));
        _material.SetShaderParameter("color_atmosphere", ToVec3(palette.Atmosphere));
        _material.SetShaderParameter("seed", (planet.Seed % 1000000) / 1000000.0f);
        _material.SetShaderParameter("has_water", palette.HasWater ? 1.0f : 0.0f);
        _material.SetShaderParameter("gas_bands", palette.GasBands ? 1.0f : 0.0f);
        _material.SetShaderParameter("sea_level", palette.SeaLevel);
        _material.SetShaderParameter("cloud_amount", palette.Clouds);
        _material.SetShaderParameter("emissive", palette.Emissive);
        _material.SetShaderParameter("emissive_color", ToVec3(palette.EmissiveColor));
        _material.SetShaderParameter("spin_speed", _settingsPanel.SpinEnabled ? SpinSpeed : 0.0f);
        _material.SetShaderParameter("star_amount", _settingsPanel.StarsEnabled ? 1.0f : 0.0f);
    }

    private static Vector3 ToVec3(Color c) => new(c.R, c.G, c.B);
}
