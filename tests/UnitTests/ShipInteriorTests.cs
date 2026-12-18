using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Input;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.ShipInterior;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты чистой логики прогулки внутри корабля: каталог, панели, модель и ввод.</summary>
public sealed class ShipInteriorTests
{
    [Fact]
    public void Catalog_RoomsAndInteractables_AreStableAndUnique()
    {
        Assert.Equal(6, ShipInteriorCatalog.Rooms.Count);
        Assert.Equal(
            new[] { "cockpit", "corridor", "crew_quarters", "cargo_hold", "engineering", "airlock" },
            ShipInteriorCatalog.Rooms.Select(r => r.Id).ToArray());
        Assert.Equal(6, ShipInteriorCatalog.Rooms.Select(r => r.Title).Distinct().Count());

        Assert.Equal(6, ShipInteriorCatalog.Interactables.Count);
        Assert.Equal(6, ShipInteriorCatalog.Interactables.Select(i => i.Id).Distinct().Count());
        Assert.Equal(6, ShipInteriorCatalog.Interactables.Select(i => i.Kind).Distinct().Count());

        foreach (ShipInteriorInteractable item in ShipInteriorCatalog.Interactables)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Label));
            Assert.True(item.Radius > 0.5f && item.Radius < 3.0f);
            Assert.NotNull(ShipInteriorCatalog.RoomAt(item.X, item.Z));
            Assert.Same(item, ShipInteriorCatalog.Find(item.Id));
            Assert.Contains(item.Label, item.Prompt);
            Assert.StartsWith("[E] ", item.Prompt);
        }
    }

    [Theory]
    [InlineData(-0.0f, -6.5f, "cockpit")]
    [InlineData(0.0f, 0.0f, "corridor")]
    [InlineData(-3.1f, -2.0f, "crew_quarters")]
    [InlineData(3.3f, -2.3f, "cargo_hold")]
    [InlineData(3.3f, 1.8f, "engineering")]
    [InlineData(0.0f, 5.6f, "airlock")]
    public void RoomAt_ReturnsExpectedZone(float x, float z, string expectedId)
    {
        ShipInteriorRoom? room = ShipInteriorCatalog.RoomAt(x, z);
        Assert.NotNull(room);
        Assert.Equal(expectedId, room!.Value.Id);
    }

    [Fact]
    public void RoomAt_ReturnsNullOutsideShip()
    {
        Assert.Null(ShipInteriorCatalog.RoomAt(50.0f, 50.0f));
        Assert.Null(ShipInteriorCatalog.RoomAt(0.0f, -20.0f));
    }

    [Fact]
    public void Spawn_StartsInCockpitNearPilotSeat()
    {
        ShipInteriorRoom? room = ShipInteriorCatalog.RoomAt(ShipInteriorCatalog.SpawnX, ShipInteriorCatalog.SpawnZ);
        Assert.NotNull(room);
        Assert.Equal("cockpit", room!.Value.Id);

        ShipInteriorInteractable? nearest = ShipInteriorCatalog.FindNearest(
            ShipInteriorCatalog.SpawnX, ShipInteriorCatalog.SpawnY, ShipInteriorCatalog.SpawnZ);
        Assert.NotNull(nearest);
        Assert.Equal("pilot_seat", nearest!.Id);
    }

    [Fact]
    public void FindNearest_PicksPointInsideRadius_AndRejectsHighAltitude()
    {
        foreach (ShipInteriorInteractable item in ShipInteriorCatalog.Interactables)
        {
            ShipInteriorInteractable? found = ShipInteriorCatalog.FindNearest(item.X, 0.0f, item.Z);
            Assert.NotNull(found);
            Assert.Equal(item.Id, found!.Id);
        }

        Assert.Null(ShipInteriorCatalog.FindNearest(4.85f, 2.5f, -2.1f));
        Assert.Null(ShipInteriorCatalog.FindNearest(100.0f, 0.0f, 100.0f));
        Assert.Null(ShipInteriorCatalog.FindNearest(float.NaN, 0.0f, float.NaN));
    }

    [Fact]
    public void CanEnter_IsTrueOnlyWhenAllGuardsPass()
    {
        Assert.True(ShipInteriorCatalog.CanEnter(
            leaving: false,
            transitioning: false,
            dockedHubOpen: false,
            photoOpen: false,
            pauseOpen: false,
            summaryOpen: false,
            netDisconnected: false,
            modalOpen: false,
            runActive: true,
            landingActive: false,
            destroyed: false,
            wheelGuardActive: false));

        Assert.False(ShipInteriorCatalog.CanEnter(true, false, false, false, false, false, false, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, true, false, false, false, false, false, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, true, false, false, false, false, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, true, false, false, false, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, true, false, false, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, true, false, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, true, false, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, false, true, true, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, false, false, false, false, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, false, false, true, true, false, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, false, false, true, false, true, false));
        Assert.False(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, false, false, true, false, false, true));

        // Стыковка со станцией (DockedStation) сама по себе не запрещает прогулку: шлюз ведёт в док-хаб.
        Assert.True(ShipInteriorCatalog.CanEnter(false, false, false, false, false, false, false, false, true, false, false, false));
    }

    [Fact]
    public void AirlockLabel_DependsOnDockState()
    {
        Assert.Equal("Шлюз заперт в полёте", ShipInteriorCatalog.AirlockLabel(false, "Тихая Пристань"));
        Assert.Equal("Выйти на станцию", ShipInteriorCatalog.AirlockLabel(true, null));
        Assert.Equal("Выйти на станцию", ShipInteriorCatalog.AirlockLabel(true, "   "));
        Assert.Equal("Выйти на станцию «Тихая Пристань»", ShipInteriorCatalog.AirlockLabel(true, "  Тихая Пристань "));
        string longLabel = ShipInteriorCatalog.AirlockLabel(true, "Очень-длинное-название-станции-без-конца");
        Assert.Contains("…", longLabel);
        Assert.True(longLabel.Length < 45, $"Слишком длинная подпись шлюза: {longLabel}");
        Assert.False(string.IsNullOrWhiteSpace(ShipInteriorCatalog.AirlockDeniedMessage));
    }

    [Fact]
    public void CargoInfo_SortsSkipsEmptyAndFallsBackForUnknownIds()
    {
        var trade = new Dictionary<int, int> { [4] = 3, [0] = 10, [2] = 0 };
        var items = new Dictionary<int, int> { [0] = 2, [99999] = 1, [1] = 0 };
        ShipInteriorCargoInfo info = ShipInteriorCatalog.BuildCargoInfo(trade, items, 50, 42.5);

        Assert.Equal(2, info.TradeCargo.Count);
        Assert.Equal(2, info.Items.Count);
        Assert.Equal(info.TradeCargo.OrderBy(l => l.Name, StringComparer.Ordinal).Select(l => l.Name), info.TradeCargo.Select(l => l.Name));
        Assert.Contains(info.TradeCargo, l => l.Name == CommodityCatalog.GetById(0).Name && l.Quantity == 10);
        Assert.Contains(info.Items, l => l.Name == "Предмет #99999" && l.Quantity == 1);
        Assert.Contains(info.Items, l => l.Quantity == 2);
    }

    [Fact]
    public void CargoPanel_FormatsLoadedAndEmptyHold()
    {
        ShipInteriorCargoInfo loaded = new(
            50,
            42.5,
            new[] { new ShipInteriorCargoLine("Золото", 4) },
            new[] { new ShipInteriorCargoLine(ItemDefs.TryGet(0, out ItemDef? def) && def is not null ? def.Name : "Предмет", 1) });
        ShipInteriorPanel panel = ShipInteriorCatalog.BuildCargoPanel(loaded);
        string text = ShipInteriorPanelFormatter.ToText(panel);
        Assert.Equal("ТЕРМИНАЛ ТРЮМА · СВОДКА ГРУЗА", panel.Title);
        Assert.Contains("ЗАНЯТО 4 / 50", text);
        Assert.Contains("Золото × 4", text);
        Assert.Contains("42.5", text);

        ShipInteriorPanel empty = ShipInteriorCatalog.BuildCargoPanel(ShipInteriorCatalog.BuildCargoInfo(null, null, 50, 35.0));
        string emptyText = ShipInteriorPanelFormatter.ToText(empty);
        Assert.Contains("ЗАНЯТО 0 / 50", emptyText);
        Assert.Contains("крысы не завелись", emptyText);
    }

    [Fact]
    public void EngineeringPanel_ReflectsModeProfileAndDock()
    {
        ShipInteriorEngineeringInfo info = new(
            Fuel: 88.5,
            ShipMass: 35.0,
            RemainingDeltaV: 4200.0,
            Speed: 0.02,
            Supercruise: false,
            DockedStation: true,
            StationName: "Тихая Пристань",
            Destroyed: false,
            AutoNavActive: true,
            Newtonian: true,
            RunIndex: 1,
            RunTimeRemainingSeconds: 754.0);
        ShipInteriorPanel panel = ShipInteriorCatalog.BuildEngineeringPanel(info);
        string text = ShipInteriorPanelFormatter.ToText(panel);
        Assert.Contains("КОРПУС: В НОРМЕ", text);
        Assert.Contains("FRONTIER 6DOF", text);
        Assert.Contains("СТЫКОВКА «Тихая Пристань»", text);
        Assert.Contains("ТОПЛИВО: 88.5", text);
        Assert.Contains("ЗАПАС Δv: 4200.0 м/с", text);
        Assert.Contains("АВТОПИЛОТ: ВЕДЁТ К ЦЕЛИ", text);
        Assert.Contains("СМЕНА #2", text);
        Assert.Contains("12:34", text);

        ShipInteriorEngineeringInfo impulse = info with
        {
            DockedStation = false,
            Supercruise = true,
            AutoNavActive = false,
            Newtonian = false,
            Destroyed = true,
        };
        string impulseText = ShipInteriorPanelFormatter.ToText(ShipInteriorCatalog.BuildEngineeringPanel(impulse));
        Assert.Contains("CLASSIC ELITE", impulseText);
        Assert.Contains("РЕЖИМ: СУПЕРКРУИЗ", impulseText);
        Assert.Contains("АВТОПИЛОТ: ОТКЛЮЧЁН", impulseText);
        Assert.Contains("РАЗРУШЕН", impulseText);
    }

    [Fact]
    public void BunkAndLorePanels_AreDeterministicFromSeed()
    {
        ShipInteriorPanel bunkA = ShipInteriorCatalog.BuildBunkPanel(12345UL);
        ShipInteriorPanel bunkB = ShipInteriorCatalog.BuildBunkPanel(12345UL);
        Assert.Equal(ShipInteriorPanelFormatter.ToText(bunkA), ShipInteriorPanelFormatter.ToText(bunkB));
        Assert.Contains("Таймер смены не остановился", ShipInteriorPanelFormatter.ToText(bunkA));

        ShipInteriorPanel loreA = ShipInteriorCatalog.BuildLorePanel(777UL);
        ShipInteriorPanel loreB = ShipInteriorCatalog.BuildLorePanel(777UL);
        Assert.Equal(ShipInteriorPanelFormatter.ToText(loreA), ShipInteriorPanelFormatter.ToText(loreB));
        Assert.Contains(loreA.Lines, l => l.StartsWith("ЗАПИСКА", StringComparison.Ordinal)
            || l.StartsWith("НАКЛЕЙКА", StringComparison.Ordinal)
            || l.StartsWith("ГРАВИРОВКА", StringComparison.Ordinal)
            || l.StartsWith("КАРТОЧКА", StringComparison.Ordinal)
            || l.StartsWith("ЗАПИСКА", StringComparison.Ordinal));

        var lines = new HashSet<string>();
        for (ulong seed = 0; seed < 40; seed++)
        {
            lines.Add(ShipInteriorCatalog.BunkLine(seed));
        }

        Assert.True(lines.Count >= 3, "Койка должна давать разные реплики от сида.");
        Assert.NotNull(ShipInteriorCatalog.BuildAirlockDeniedPanel());
        Assert.Contains("Состыкуйтесь", ShipInteriorPanelFormatter.ToText(ShipInteriorCatalog.BuildAirlockDeniedPanel()));
    }

    [Fact]
    public void Model_OpenCloseToastAndPanelScroll_AreSafe()
    {
        var model = new ShipInteriorModel();
        Assert.False(model.IsOpen);
        model.Open();
        Assert.True(model.IsOpen);
        Assert.False(model.PanelOpen);

        model.ShowToast("ПРИВЕТ", 1.0);
        Assert.Equal("ПРИВЕТ", model.Toast);
        model.Tick(0.4);
        Assert.Equal("ПРИВЕТ", model.Toast);
        model.Tick(double.NaN);
        model.Tick(-5.0);
        Assert.Equal(0.4, model.Elapsed, 6);
        model.Tick(0.7);
        Assert.Equal(string.Empty, model.Toast);
        Assert.Equal(0.0, model.ToastRemaining, 6);

        var lines = Enumerable.Range(0, 15).Select(i => $"строка {i}").ToArray();
        var panel = new ShipInteriorPanel("ПАНЕЛЬ", lines);
        Assert.Equal(4, panel.MaxScroll);
        model.OpenPanel(panel);
        Assert.True(model.PanelOpen);
        Assert.Equal(11, model.VisibleLineCount);
        Assert.Equal("строка 0", ShipInteriorPanelFormatter.VisibleLines(model)[0]);

        model.ScrollPanel(3);
        Assert.Equal(3, model.PanelScroll);
        Assert.Equal("строка 3", ShipInteriorPanelFormatter.VisibleLines(model)[0]);
        model.ScrollPanel(100);
        Assert.Equal(4, model.PanelScroll);
        Assert.Equal(11, model.VisibleLineCount);
        model.ScrollPanel(-100);
        Assert.Equal(0, model.PanelScroll);

        model.ClosePanel();
        Assert.False(model.PanelOpen);
        Assert.Null(model.Panel);
        Assert.Empty(ShipInteriorPanelFormatter.VisibleLines(model));
        model.ScrollPanel(2);
        Assert.Equal(0, model.PanelScroll);

        model.Close();
        Assert.False(model.IsOpen);
    }

    [Fact]
    public void Model_RestFade_RisesAndFallsBackToZero()
    {
        var model = new ShipInteriorModel();
        model.Open();
        model.StartRest(2.0);
        Assert.True(model.RestActive);
        Assert.Equal(0.0, model.RestFade, 6);
        model.Tick(0.5);
        Assert.Equal(0.5, model.RestFade, 6);
        model.Tick(0.5);
        Assert.Equal(1.0, model.RestFade, 6);
        model.Tick(0.5);
        Assert.Equal(0.5, model.RestFade, 6);
        model.Tick(0.5);
        Assert.Equal(0.0, model.RestFade, 6);
        Assert.False(model.RestActive);
        model.Tick(1.0);
        Assert.Equal(0.0, model.RestFade, 6);

        model.Close();
        Assert.Equal(0.0, model.RestFade, 6);
        Assert.False(model.RestActive);
    }

    [Fact]
    public void InputAction_HasKAndL3Bindings_AndContextRules()
    {
        Assert.Equal("ship_interior", InputAction.ShipInterior.ToActionName());
        Assert.True(InputActionNames.TryParseActionName("ship_interior", out InputAction parsed));
        Assert.Equal(InputAction.ShipInterior, parsed);

        IReadOnlyList<Binding> keyboard = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.ShipInterior);
        Assert.Contains(keyboard, b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.K && b.IsPhysical);
        Assert.Null(BindingTable.FindConflict(InputAction.ShipInterior, Binding.Key(KeyId.K)));

        foreach (InputDeviceKind device in new[] { InputDeviceKind.GamepadXbox, InputDeviceKind.GamepadPlayStation, InputDeviceKind.GamepadGeneric })
        {
            IReadOnlyList<Binding> pad = BindingTable.GetDeviceDefaults(device, InputAction.ShipInterior);
            Assert.Contains(pad, b => b.Device == BindingDevice.JoyButton && b.Code == (int)JoyButtonId.LeftStick);
        }

        Assert.Equal("[K]", PromptFormatter.Prompt(InputAction.ShipInterior, InputDeviceKind.KeyboardMouse));
        Assert.Contains("L3", PromptFormatter.Prompt(InputAction.ShipInterior, InputDeviceKind.GamepadXbox));
        Assert.Contains("L3", PromptFormatter.Prompt(InputAction.ShipInterior, InputDeviceKind.GamepadPlayStation));
        Assert.False(string.IsNullOrWhiteSpace(PromptFormatter.ActionName(InputAction.ShipInterior)));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.ShipInterior));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.MoveForward));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.Jump));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.Sprint));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.UiInteract));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.UiBack));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.UiPause));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.FlightSupercruise));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.FlightCascade));
        // Фоторежим доступен и вне полёта (станция/поверхность/интерьер): тот же F10 и общий альбом.
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.PhotoMode));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.PhotoMode));
        Assert.Equal(PointerMode.Captured, InputContext.ShipInterior.PointerModeFor());
        Assert.False(InputContext.ShipInterior.IsModal());

        foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
        {
            string hint = PromptFormatter.ShipInteriorHint(device);
            Assert.False(string.IsNullOrWhiteSpace(hint));
            Assert.DoesNotContain("{", hint);
            Assert.Contains("пауза", hint);
            string panelHint = PromptFormatter.ShipInteriorPanelHint(device);
            Assert.False(string.IsNullOrWhiteSpace(panelHint));
            Assert.DoesNotContain("{", panelHint);
        }
    }

    [Fact]
    public void Model_Pause_BlocksDoubleOpenAndClosesPanel_AndResetsOnClose()
    {
        var model = new ShipInteriorModel();
        Assert.False(model.OpenPause());
        Assert.False(model.PauseOpen);

        model.Open();
        Assert.False(model.PauseOpen);
        Assert.True(model.OpenPause());
        Assert.True(model.PauseOpen);
        Assert.False(model.OpenPause());

        model.ClosePause();
        Assert.False(model.PauseOpen);
        model.OpenPanel(new ShipInteriorPanel("ПАНЕЛЬ", new[] { "строка" }));
        Assert.True(model.PanelOpen);
        Assert.True(model.OpenPause());
        Assert.True(model.PauseOpen);
        Assert.False(model.PanelOpen);
        Assert.Null(model.Panel);

        model.Close();
        Assert.False(model.PauseOpen);
        Assert.False(model.IsOpen);
    }

    [Fact]
    public void InputPolicy_EscAndBackOpenPause_KExits_AndPanelClosesFirst()
    {
        Assert.Equal(
            ShipInteriorInputCommand.OpenPause,
            ShipInteriorInputPolicy.Resolve(false, false, uiPausePressed: true, uiBackPressed: false, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: false));
        Assert.Equal(
            ShipInteriorInputCommand.OpenPause,
            ShipInteriorInputPolicy.Resolve(false, false, uiPausePressed: false, uiBackPressed: true, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: false));

        // K/L3 выходит в кокпит, а Esc/Back в том же кадре всё равно важнее выхода.
        Assert.Equal(
            ShipInteriorInputCommand.ExitCockpit,
            ShipInteriorInputPolicy.Resolve(false, false, uiPausePressed: false, uiBackPressed: false, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: true));
        Assert.Equal(
            ShipInteriorInputCommand.OpenPause,
            ShipInteriorInputPolicy.Resolve(false, false, uiPausePressed: true, uiBackPressed: false, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: true));

        // Открытая панель первым Esc/подтверждением закрывается, а не открывает паузу и не выкидывает из корабля.
        Assert.Equal(
            ShipInteriorInputCommand.ClosePanel,
            ShipInteriorInputPolicy.Resolve(true, false, uiPausePressed: true, uiBackPressed: false, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: false));
        Assert.Equal(
            ShipInteriorInputCommand.ClosePanel,
            ShipInteriorInputPolicy.Resolve(true, false, uiPausePressed: false, uiBackPressed: false, uiConfirmPressed: true, uiInteractPressed: false, shipInteriorPressed: false));
        Assert.Equal(
            ShipInteriorInputCommand.None,
            ShipInteriorInputPolicy.Resolve(true, false, uiPausePressed: false, uiBackPressed: false, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: true));

        // Под паузой интерьерный ввод не срабатывает.
        Assert.Equal(
            ShipInteriorInputCommand.None,
            ShipInteriorInputPolicy.Resolve(false, true, uiPausePressed: true, uiBackPressed: true, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: true));
        Assert.Equal(
            ShipInteriorInputCommand.None,
            ShipInteriorInputPolicy.Resolve(false, false, uiPausePressed: false, uiBackPressed: false, uiConfirmPressed: false, uiInteractPressed: false, shipInteriorPressed: false));
    }

    [Fact]
    public void Decor_LayoutHasCleanSignsAndDoorsForEveryRoom()
    {
        IReadOnlyList<string> errors = ShipInteriorDecorCatalog.ValidateLayout();
        Assert.True(errors.Count == 0, string.Join("; ", errors));

        Assert.Equal(5, ShipInteriorDecorCatalog.Doorways.Count);
        Assert.Equal(5, ShipInteriorDecorCatalog.Doorways.Select(d => d.Id).Distinct().Count());
        foreach (ShipInteriorRoom room in ShipInteriorCatalog.Rooms)
        {
            Assert.NotEmpty(ShipInteriorDecorCatalog.DoorwaysForRoom(room.Id));
        }

        Assert.Equal(5, ShipInteriorDecorCatalog.DoorwaysForRoom("corridor").Count);
        foreach (string roomId in new[] { "cockpit", "crew_quarters", "cargo_hold", "engineering", "airlock" })
        {
            Assert.Contains(ShipInteriorDecorCatalog.Doorways, d => d.FromRoomId == roomId || d.ToRoomId == roomId);
        }

        foreach (ShipInteriorDoorway doorway in ShipInteriorDecorCatalog.Doorways)
        {
            Assert.True(doorway.OpeningMax > doorway.OpeningMin + 1.2f, doorway.Id);
            Assert.True(doorway.OpeningTop >= 2.0f, doorway.Id);
            Assert.True(doorway.LeafWidth > 0.2f, doorway.Id);
            Assert.Equal(3, ShipInteriorDecorCatalog.FrameBounds(doorway).Count);
            ShipInteriorBounds leafA = ShipInteriorDecorCatalog.LeafBounds(doorway, positiveSide: false);
            ShipInteriorBounds leafB = ShipInteriorDecorCatalog.LeafBounds(doorway, positiveSide: true);
            Assert.False(leafA.Intersects(leafB));
        }

        Assert.NotEmpty(ShipInteriorDecorCatalog.Labels);
        Assert.NotEmpty(ShipInteriorDecorCatalog.Lines);
        foreach (ShipInteriorLabel label in ShipInteriorDecorCatalog.Labels)
        {
            ShipInteriorBounds labelBounds = ShipInteriorDecorCatalog.LabelBounds(label);
            foreach (ShipInteriorLine line in ShipInteriorDecorCatalog.Lines)
            {
                Assert.False(labelBounds.Intersects(ShipInteriorDecorCatalog.LineBounds(line)), $"{label.Id} × {line.Id}");
            }
        }

        Assert.Contains(ShipInteriorDecorCatalog.Labels, l => l.Text == "КОКПИТ");
        Assert.Contains(ShipInteriorDecorCatalog.Labels, l => l.Text == "КУБРИК");
        Assert.Contains(ShipInteriorDecorCatalog.Labels, l => l.Text == "ТРЮМ");
        Assert.Contains(ShipInteriorDecorCatalog.Labels, l => l.Text.Contains("РЕАКТОР", StringComparison.Ordinal));
        Assert.Contains(ShipInteriorDecorCatalog.Labels, l => l.Text == "ШЛЮЗ");
    }

    private static StarSystemModel FindSystem(ulong worldSeed, Func<StarSystemModel, bool> predicate)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        for (int s = 0; s < galaxy.StarCount; s++)
        {
            StarSystemModel model = StarSystemModel.Create(galaxy, s);
            if (predicate(model))
            {
                return model;
            }
        }

        throw new InvalidOperationException("Подходящая система не найдена.");
    }

    [Fact]
    public void BackdropBuilder_ContextDependsOnShipPosition_DifferentPlanetAndDeepSpace()
    {
        StarSystemModel model = FindSystem(0x1A2B3CUL, m => m.BodyCount >= 2);
        SystemBody bodyA = model.Body(0);
        SystemBody bodyB = model.Body(1);
        const double time = 0.0;

        // Корабль в локальной зоне планеты A: главное тело — A, направление на неё из позиции корабля.
        Vector3D posA = model.BodyPosition(0, time) + new Vector3D(bodyA.Radius * 2.5, 0.0, 0.0);
        ShipInteriorBackdrop contextA = ShipInteriorBackdropBuilder.Build(model, posA, Quaternion.Identity, time, dockedStation: false, stationName: null);
        Assert.Equal(ShipInteriorBackdropMode.OrbitingPlanet, contextA.Mode);
        Assert.NotNull(contextA.PrimaryBody);
        Assert.Equal(0, contextA.PrimaryBody!.BodyIndex);
        Assert.Equal(bodyA.Planet.Type, contextA.PrimaryBody.Type);
        Assert.Equal(bodyA.Planet.Seed, contextA.PrimaryBody.Seed);
        Assert.True(contextA.PrimaryBody.AngularRadiusRadians > 0.05);
        Assert.True(contextA.PrimaryBody.Direction.Right < -0.9);
        Assert.True(Math.Abs(contextA.PrimaryBody.Direction.Length - 1.0) < 1e-9);

        // Та же система, но корабль у планеты B (с другой стороны/осью): видна именно B, диск/сид/тип другие.
        Vector3D posB = model.BodyPosition(1, time) + new Vector3D(0.0, 0.0, bodyB.Radius * 2.5);
        ShipInteriorBackdrop contextB = ShipInteriorBackdropBuilder.Build(model, posB, Quaternion.Identity, time, dockedStation: false, stationName: null);
        Assert.Equal(ShipInteriorBackdropMode.OrbitingPlanet, contextB.Mode);
        Assert.NotNull(contextB.PrimaryBody);
        Assert.Equal(1, contextB.PrimaryBody!.BodyIndex);
        Assert.Equal(bodyB.Planet.Type, contextB.PrimaryBody.Type);
        Assert.Equal(bodyB.Planet.Seed, contextB.PrimaryBody.Seed);
        Assert.True(contextB.PrimaryBody.AngularRadiusRadians > 0.05);

        // Вдали от всех тел (пустота): нет крупной планеты, режим DeepSpace, звёзды/далёкие тела не подменяются A.
        Vector3D far = new(45.0, 30.0, 20.0);
        ShipInteriorBackdrop deep = ShipInteriorBackdropBuilder.Build(model, far, Quaternion.Identity, time, dockedStation: false, stationName: null);
        Assert.Equal(ShipInteriorBackdropMode.DeepSpace, deep.Mode);
        Assert.Null(deep.PrimaryBody);
        Assert.Equal(-1, deep.PrimaryBodyIndex);
        Assert.True(deep.SecondaryBodies.Count <= ShipInteriorBackdropBuilder.MaxSecondaryBodies);
        Assert.NotEqual(contextA.PrimaryBody.Direction, contextB.PrimaryBody.Direction);
        Assert.True(contextA.StarVisible);
    }

    [Fact]
    public void BackdropBuilder_DockedStation_ShowsStationAndHostPlanet()
    {
        StarSystemModel model = FindSystem(0x1A2B3CUL, m => m.HasStation && m.BodyCount >= 1);
        StationData station = model.Station!;
        const double time = 0.0;
        Vector3D stationPos = model.StationPosition(time);
        Vector3D outward = new Vector3D(1.0, 0.0, 0.0);
        Vector3D shipPos = stationPos + (outward * model.StationDockRadius);
        Quaternion orientation = Quaternion.FromToRotation(ShipAxes.Forward, outward);

        ShipInteriorBackdrop docked = ShipInteriorBackdropBuilder.Build(model, shipPos, orientation, time, dockedStation: true, stationName: "Тихая Пристань");
        Assert.Equal(ShipInteriorBackdropMode.DockedStation, docked.Mode);
        Assert.True(docked.StationVisible);
        Assert.Equal("Тихая Пристань", docked.StationName);
        Assert.True(docked.StationDistanceKm > 2.0 && docked.StationDistanceKm < 2.5);
        Assert.True(docked.StationAngularRadiusRadians > 0.5);
        Assert.NotNull(docked.PrimaryBody);
        Assert.Equal(station.HostBodyIndex, docked.PrimaryBody!.BodyIndex);
        SystemBody host = model.Body(station.HostBodyIndex);
        Assert.Equal(host.Planet.Type, docked.PrimaryBody.Type);
        Assert.Equal(host.Planet.Seed, docked.PrimaryBody.Seed);
        Assert.True(docked.PrimaryBody.IsPrimary);
        Assert.True(Math.Abs(docked.StationDirection.Length - 1.0) < 1e-9);

        // Без дока у той же точки станция не считается доком (но остаётся видимой вплотную).
        ShipInteriorBackdrop near = ShipInteriorBackdropBuilder.Build(model, shipPos, orientation, time, dockedStation: false, stationName: null);
        Assert.NotEqual(ShipInteriorBackdropMode.DockedStation, near.Mode);
        Assert.True(near.StationVisible);
    }

    [Fact]
    public void BackdropDirection_FromWorld_MapsCoreAxesToInteriorAxes()
    {
        ShipInteriorDirection forward = ShipInteriorDirection.FromWorld(Quaternion.Identity, new Vector3D(0.0, -1.0, 0.0));
        Assert.Equal(0.0, forward.Right, 9);
        Assert.Equal(0.0, forward.Up, 9);
        Assert.Equal(1.0, forward.Forward, 9);

        ShipInteriorDirection up = ShipInteriorDirection.FromWorld(Quaternion.Identity, new Vector3D(0.0, 0.0, 1.0));
        Assert.Equal(1.0, up.Up, 9);

        ShipInteriorDirection right = ShipInteriorDirection.FromWorld(Quaternion.Identity, new Vector3D(1.0, 0.0, 0.0));
        Assert.Equal(1.0, right.Right, 9);

        // Поворот корабля на 90° вокруг мировой вертикали меняет локальное направление на планету.
        Quaternion yaw = Quaternion.FromAxisAngle(ShipAxes.Up, Math.PI * 0.5);
        ShipInteriorDirection rotated = ShipInteriorDirection.FromWorld(yaw, new Vector3D(0.0, -1.0, 0.0));
        Assert.True(Math.Abs(rotated.Length - 1.0) < 1e-9);
        Assert.True(Math.Abs(rotated.Forward) < 1e-6);
        Assert.True(Math.Abs(Math.Abs(rotated.Right) - 1.0) < 1e-6);
    }
}
