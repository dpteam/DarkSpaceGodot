using System.Threading.Tasks;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Alchemy;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Factions;
using DarkSpace.Core.Systems.Items;
using DarkSpace.Core.Systems.Travel;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Overlays;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Экран «Обзор вселенной»: показывает содержимое текущей сессии (галактика, система,
/// планеты, расы, поселения, торговля, репутация, прыжок) и служит вертикальным срезом
/// возможностей Этапов 1–2.
/// </summary>
/// <remarks>
/// Данные берутся из <see cref="GameContext.Session"/> (создаётся главным меню). Если сессия
/// отсутствует, используется сид по умолчанию. Все операции ввода-вывода — асинхронные.
/// </remarks>
public partial class UniverseOverview : Control
{
    private RichTextLabel _output = null!;
    private WarpOverlay _warp = null!;
    private UniverseMapPanel? _mapPanel;
    private bool _leaving;

    /// <inheritdoc />
    public override void _Ready()
    {
        Log.AddSink(new GodotLogSink());
        GameContext.EnsureSaveDirectory();

        _warp = GetNode<WarpOverlay>("/root/WarpOverlay");
        _output = GetNode<RichTextLabel>("Output");
        _output.Clear();

        // Фон обзора — процедурный гиперпространственный кондуит (порт conduit.hlsl).
        // Слой -1: под обычным CanvasLayer (0), затемнение Background лежит поверх туннеля.
        ConduitBackdrop backdrop = GD.Load<PackedScene>("res://src/UI/Overlays/ConduitBackdrop.tscn")
            .Instantiate<ConduitBackdrop>();
        AddChild(backdrop);
        backdrop.Layer = -1;
        backdrop.Speed = 0.8f;
        var background = GetNode<ColorRect>("Background");
        background.Color = new Color(0.015f, 0.02f, 0.035f, 0.55f);

        Button backButton = GetNode<Button>("MenuButton");
        backButton.Pressed += OnBackPressed;

        // «Карта мироздания» в демо-обзоре: безопасный просмотр без команд симуляции.
        // Панель добавляется последней, чтобы рисоваться поверх текста обзора.
        var mapScene = GD.Load<PackedScene>(UniverseMapPanel.ScenePath);
        if (mapScene is not null)
        {
            _mapPanel = mapScene.Instantiate<UniverseMapPanel>();
            AddChild(_mapPanel);
            _mapPanel.CloseRequested += OnMapCloseRequested;
        }

        var mapButton = new Button
        {
            Name = "MapButton",
            Text = "Карта мироздания",
            TooltipText = "Многоуровневая карта: вселенная → скопления → группы → галактики → звёзды",
        };
        mapButton.SetAnchorsPreset(LayoutPreset.TopRight);
        mapButton.OffsetLeft = -200;
        mapButton.OffsetTop = 60;
        mapButton.OffsetRight = -16;
        mapButton.OffsetBottom = 96;
        mapButton.Pressed += OnMapPressed;
        AddChild(mapButton);

        AppendLine("[color=#7CFC00][b]DARK SPACE[/b][/color] — обзор вселенной");
        AppendLine("------------------------------------------------------------");

        _ = InitializeAsync();
    }

    private void OnBackPressed()
    {
        if (_leaving || _warp.IsTransitioning)
        {
            return;
        }

        _leaving = true;
        _warp.ChangeSceneAbsorb(
            "res://src/UI/Menus/MainMenu.tscn",
            WarpOverlay.DefaultAbsorb,
            WarpOverlay.DefaultHold,
            WarpOverlay.DefaultRelease);
    }

    /// <summary>
    /// Открывает карту мироздания в демонстрационном режиме: домашняя галактика 0, система 0,
    /// обычный прыжок. Никаких команд симуляции не отправляется.
    /// </summary>
    private void OnMapPressed()
    {
        if (_mapPanel is null)
        {
            AppendLine("[color=red]Карта мироздания недоступна: сцена панели не загрузилась.[/color]");
            return;
        }

        GameSession session = GameContext.GetOrCreate();
        _mapPanel.Open(session.WorldSeed, 0, 0);
        // Карта — модальный верхний слой: кнопка «Карта мироздания» добавлена позже и иначе
        // перехватывала бы клики по верхнему правому углу панели (зум/слои).
        MoveChild(_mapPanel, GetChildCount() - 1);
        Log.Info("UniverseOverview", "Открыта карта мироздания (демо).");
    }

    /// <summary>Закрывает карту мироздания по её запросу (Esc, кнопка «назад»).</summary>
    private void OnMapCloseRequested()
    {
        _mapPanel?.Close();
    }

    private async Task InitializeAsync()
    {
        try
        {
            await RunAsync();
        }
        catch (Exception ex)
        {
            Log.Error("UniverseOverview", $"Сбой инициализации: {ex}");
            AppendLine($"[color=red]Сбой инициализации: {ex.Message}[/color]");
        }
    }

    private async Task RunAsync()
    {
        GameSession session = GameContext.GetOrCreate();
        Log.Info("UniverseOverview", $"Мировой сид: 0x{session.WorldSeed:X16}.");

        AppendLine($"Мировой сид: 0x{session.WorldSeed:X16}");

        // 1) Галактика.
        GalaxyData galaxy = session.GetGalaxy(0);
        AppendLine($"[color=#00E5FF]Галактика #{galaxy.Index}[/color]: «{galaxy.Name}»");
        AppendLine($"  Тип: {galaxy.Type} · Систем: {galaxy.StarCount} · Плотность: {galaxy.Density:0.00} · " +
                   $"Чёрная дыра в ядре: {(galaxy.HasCentralBlackHole ? "да" : "нет")}");

        // 2) Звёздная система и планеты.
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);
        AppendLine($"[color=#00E5FF]Система[/color]: «{system.Name}» · Звезда: {system.Star} · Планет: {system.PlanetCount}");

        for (int i = 0; i < system.PlanetCount; i++)
        {
            PlanetData planet = PlanetGenerator.GeneratePlanet(system, i);
            AppendLine($"  • {planet.Description}");
        }

        // 3) Корабль.
        ShipData ship = session.GetShip(galaxy, ShipType.Courier);
        AppendLine($"[color=#00E5FF]Корабль[/color]: {ship.Description}");

        // 4) Алхимия.
        Element hydrogen = ElementCatalog.FindByStem("Гидро")!;
        Element uranium = ElementCatalog.FindByStem("Урано")!;
        CombinationResult combo = AlchemySystem.Combine(hydrogen, uranium);
        AppendLine($"[color=#00E5FF]Алхимия[/color]: {combo.Name} — {combo.Description}");

        // 5) Расы галактики.
        var races = session.GetGalaxyRaces(galaxy);
        AppendLine($"[color=#00E5FF]Расы[/color] ({races.Count}):");
        foreach (RaceData race in races)
        {
            AppendLine($"  • {race.Name} — {race.Culture}");
        }

        // 6) Поселения (на первой планете с городами).
        AppendLine("[color=#00E5FF]Поселения[/color]:");
        bool anyCity = false;
        for (int i = 0; i < system.PlanetCount && !anyCity; i++)
        {
            PlanetData planet = PlanetGenerator.GeneratePlanet(system, i);
            foreach (CityData city in CityGenerator.GenerateCities(system, planet))
            {
                AppendLine($"  • {city.Description}");
                anyCity = true;
            }
        }

        if (!anyCity)
        {
            AppendLine("  • В этой системе пока никто не живёт. Что, возможно, к лучшему.");
        }

        // 7) Предмет и рынок.
        Item item = ItemGenerator.GenerateItem(galaxy.Seed);
        long neutralPrice = MarketSystem.GetBuyPrice(item, system.Economy, 1.0, 0);
        long honoredPrice = MarketSystem.GetBuyPrice(item, system.Economy, 1.0, 800);
        AppendLine($"[color=#00E5FF]Торговля[/color]: «{item.Name}» ({item.Rarity}) — {neutralPrice} кр. нейтрально / " +
                   $"{honoredPrice} кр. при уважении. {item.Description}");

        // 8) Репутация (реплика NPC при враждебности).
        AppendLine($"[color=#00E5FF]Репутация[/color]: „{ReputationSystem.GetGreeting(system.ControllingFaction, -500)}“");

        // 9) Прыжок через чёрную дыру.
        ShipData jumpShip = session.GetShip(galaxy, ShipType.Cruiser);
        JumpResult jump = BlackHoleTravel.ComputeJump(galaxy.Seed, jumpShip, 1);
        AppendLine($"[color=#00E5FF]Прыжок[/color]: исход «{jump.Outcome}» → галактика #{jump.TargetGalaxyIndex}. {jump.Narrative}");

        // 10) Сохранение и загрузка.
        await DemonstrationSaveLoadAsync(session, galaxy);

        AppendLine("------------------------------------------------------------");
        AppendLine("[color=#7CFC00]Космос ждёт, пилот. (F5 — обновить сцену)[/color]");
        Log.Info("UniverseOverview", "Обзор вселенной построен успешно.");
    }

    private async Task DemonstrationSaveLoadAsync(GameSession session, GalaxyData galaxy)
    {
        SaveGame save = SaveGame.CreateNew("Пилот без имени", session.WorldSeed);
        save.Metadata.GalaxyIndex = galaxy.Index;
        save.Player.Credits = 1500;
        save.Ship.Name = "«Утренняя Звезда»";

        // Демонстрационный пример не должен перезаписывать реальный рюкзак пилота.
        var demo = new SaveManager(System.IO.Path.Combine(session.SaveManager.BaseDirectory, "demo"));
        await demo.SaveAsync(save);
        SaveLoadResult result = await demo.LoadAsync();

        if (result.Status is SaveLoadStatus.Loaded or SaveLoadStatus.Recovered && result.Save is { } loaded)
        {
            AppendLine($"[color=#00E5FF]Сохранение[/color]: статус «{result.Status}», игрок «{loaded.Metadata.PlayerName}», " +
                       $"кредитов {loaded.Player.Credits:0}.");
        }
        else
        {
            AppendLine($"[color=red]Сохранение: ошибка — {result.Error}[/color]");
            Log.Error("UniverseOverview", $"Не удалось загрузить сохранение: {result.Error}");
        }
    }

    private void AppendLine(string text)
    {
        _output.AppendText(text + "\n");
    }
}
